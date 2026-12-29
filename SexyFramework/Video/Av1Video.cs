using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Xna.Framework.Graphics;

namespace Sexy
{
    /// <summary>
    /// Port addition: plays an AV1 video in an IVF file (the Console edition's intro, converted from the Xbox 360's
    /// WMV) through dav1d. A background thread decodes the frames in order and converts them to RGBA (BT.601, limited
    /// range: what the source is), keeping a few ready; the game thread shows the one due at the playback time in a
    /// texture (Update, then Image). Any decode error sets Failed (the caller skips the video).
    /// Only 8-bit 4:2:0 streams are taken.
    /// </summary>
    public sealed class Av1Video : IDisposable
    {
        private const int QUEUE_FRAMES = 4;

        /// <summary>Whether the decoder (dav1d) could be loaded on this platform.</summary>
        public static bool DecoderAvailable => Dav1d.Available;

        private readonly byte[] mFile;

        private readonly List<(int mOffset, int mSize)> mFrames = new List<(int, int)>();

        public int Width { get; }

        public int Height { get; }

        public double FrameRate { get; }

        public int FrameCount => mFrames.Count;

        public double Duration => FrameCount / FrameRate;

        /// <summary>A decode or format error (the thread stopped).</summary>
        public bool Failed => mFailed;

        /// <summary>The last frame has been shown.</summary>
        public bool Finished => mShownIndex >= FrameCount - 1 && FrameCount > 0;

        /// <summary>The texture of the frame shown (null until the first one is up).</summary>
        public Image Image => mImage;

        private volatile bool mFailed;

        private volatile bool mStop;

        private Thread mThread;

        private readonly Queue<(int mIndex, byte[] mPixels)> mReady = new Queue<(int, byte[])>();

        private readonly Stack<byte[]> mPool = new Stack<byte[]>();

        private readonly object mLock = new object();

        private Texture2D mTexture;

        private Image mImage;

        private int mShownIndex = -1;

        /// <summary>Reads the IVF file's header and frame index; throws on anything that isn't an AV1 IVF.</summary>
        public Av1Video(byte[] theFile)
        {
            mFile = theFile;
            if (theFile.Length < 32 || theFile[0] != 'D' || theFile[1] != 'K' || theFile[2] != 'I' || theFile[3] != 'F')
            {
                throw new InvalidDataException("Not an IVF file");
            }
            if (theFile[8] != 'A' || theFile[9] != 'V' || theFile[10] != '0' || theFile[11] != '1')
            {
                throw new InvalidDataException("Not AV1");
            }
            int aHeaderSize = BitConverter.ToUInt16(theFile, 6);
            Width = BitConverter.ToUInt16(theFile, 12);
            Height = BitConverter.ToUInt16(theFile, 14);
            uint aRate = BitConverter.ToUInt32(theFile, 16);
            uint aScale = BitConverter.ToUInt32(theFile, 20);
            if (Width <= 0 || Height <= 0 || aRate == 0 || aScale == 0)
            {
                throw new InvalidDataException("Bad IVF header");
            }
            FrameRate = aRate / (double)aScale;
            int aPos = aHeaderSize;
            while (aPos + 12 <= theFile.Length)
            {
                int aSize = (int)BitConverter.ToUInt32(theFile, aPos);
                if (aSize <= 0 || aPos + 12 + aSize > theFile.Length)
                {
                    break;
                }
                mFrames.Add((aPos + 12, aSize));
                aPos += 12 + aSize;
            }
            if (mFrames.Count == 0)
            {
                throw new InvalidDataException("No frames");
            }
        }

        public void Start()
        {
            if (mThread != null)
            {
                return;
            }
            mThread = new Thread(DecodeThread) { IsBackground = true, Name = "Av1Video" };
            mThread.Start();
        }

        /// <summary>Game thread: shows the frame due at theSeconds (frames late are dropped). False when nothing new came.</summary>
        public bool Update(double theSeconds)
        {
            int aDue = Math.Min((int)(theSeconds * FrameRate), FrameCount - 1);
            byte[] aPixels = null;
            int anIndex = -1;
            lock (mLock)
            {
                while (mReady.Count > 0 && mReady.Peek().mIndex <= aDue)
                {
                    if (aPixels != null)
                    {
                        mPool.Push(aPixels);
                    }
                    (anIndex, aPixels) = mReady.Dequeue();
                }
                if (aPixels != null)
                {
                    Monitor.PulseAll(mLock);
                }
            }
            if (aPixels == null)
            {
                return false;
            }
            if (mTexture == null)
            {
                mTexture = new Texture2D(GlobalStaticVars.g.GraphicsDevice, Width, Height, false, SurfaceFormat.Color);
                mImage = new Image(mTexture);
            }
            mTexture.SetData(aPixels);
            mShownIndex = anIndex;
            lock (mLock)
            {
                mPool.Push(aPixels);
            }
            return true;
        }

        private unsafe void DecodeThread()
        {
            IntPtr aSettings = IntPtr.Zero, aData = IntPtr.Zero, aPicture = IntPtr.Zero, aContext = IntPtr.Zero;
            try
            {
                aSettings = AllocZeroed();
                aData = AllocZeroed();
                aPicture = AllocZeroed();
                Dav1d.DefaultSettings(aSettings);
                Marshal.WriteInt32(aSettings, Dav1d.SETTINGS_N_THREADS, Math.Clamp(Environment.ProcessorCount, 1, 4));
                if (Dav1d.Open(out aContext, aSettings) < 0 || aContext == IntPtr.Zero)
                {
                    throw new InvalidOperationException("dav1d_open failed");
                }
                int anOut = 0;
                foreach ((int anOffset, int aSize) in mFrames)
                {
                    if (mStop)
                    {
                        return;
                    }
                    IntPtr aBuffer = Dav1d.DataCreate(aData, (UIntPtr)aSize);
                    if (aBuffer == IntPtr.Zero)
                    {
                        throw new OutOfMemoryException("dav1d_data_create");
                    }
                    Marshal.Copy(mFile, anOffset, aBuffer, aSize);
                    while (true)
                    {
                        int aResult = Dav1d.SendData(aContext, aData);
                        if (aResult < 0 && aResult != Dav1d.EAGAIN)
                        {
                            throw new InvalidDataException("dav1d_send_data " + aResult);
                        }
                        anOut = Drain(aContext, aPicture, anOut);
                        if (mStop)
                        {
                            return;
                        }
                        if (Marshal.ReadIntPtr(aData, Dav1d.DATA_SZ) == IntPtr.Zero)
                        {
                            break;
                        }
                    }
                }
                // The frames still in flight.
                Drain(aContext, aPicture, anOut);
            }
            catch (Exception e)
            {
                Debug.Log(DebugType.Warn, "Av1Video: " + e.Message);
                mFailed = true;
            }
            finally
            {
                if (aData != IntPtr.Zero)
                {
                    if (Marshal.ReadIntPtr(aData, Dav1d.DATA_SZ) != IntPtr.Zero)
                    {
                        Dav1d.DataUnref(aData);
                    }
                    Marshal.FreeHGlobal(aData);
                }
                if (aContext != IntPtr.Zero)
                {
                    Dav1d.Close(ref aContext);
                }
                if (aPicture != IntPtr.Zero)
                {
                    Marshal.FreeHGlobal(aPicture);
                }
                if (aSettings != IntPtr.Zero)
                {
                    Marshal.FreeHGlobal(aSettings);
                }
            }
        }

        /// <summary>Takes every picture dav1d has ready, converting and queueing each; returns the next frame index.</summary>
        private unsafe int Drain(IntPtr theContext, IntPtr thePicture, int theIndex)
        {
            while (!mStop)
            {
                new Span<byte>((void*)thePicture, Dav1d.STRUCT_BYTES).Clear();
                int aResult = Dav1d.GetPicture(theContext, thePicture);
                if (aResult == Dav1d.EAGAIN)
                {
                    return theIndex;
                }
                if (aResult < 0)
                {
                    throw new InvalidDataException("dav1d_get_picture " + aResult);
                }
                try
                {
                    byte[] aPixels = TakeBuffer();
                    if (aPixels == null)
                    {
                        return theIndex;
                    }
                    Convert(thePicture, aPixels);
                    lock (mLock)
                    {
                        mReady.Enqueue((theIndex, aPixels));
                    }
                    theIndex++;
                }
                finally
                {
                    Dav1d.PictureUnref(thePicture);
                }
            }
            return theIndex;
        }

        /// <summary>A free RGBA buffer, waiting while QUEUE_FRAMES are ready and unshown (null when stopping).</summary>
        private byte[] TakeBuffer()
        {
            lock (mLock)
            {
                while (mReady.Count >= QUEUE_FRAMES && !mStop)
                {
                    Monitor.Wait(mLock, 100);
                }
                if (mStop)
                {
                    return null;
                }
                return mPool.Count > 0 ? mPool.Pop() : new byte[Width * Height * 4];
            }
        }

        /// <summary>The picture's Y/U/V planes to RGBA (BT.601 limited range).</summary>
        private unsafe void Convert(IntPtr thePicture, byte[] thePixels)
        {
            int w = Marshal.ReadInt32(thePicture, Dav1d.PICTURE_W);
            int h = Marshal.ReadInt32(thePicture, Dav1d.PICTURE_H);
            if (w != Width || h != Height || Marshal.ReadInt32(thePicture, Dav1d.PICTURE_LAYOUT) != Dav1d.LAYOUT_I420
                || Marshal.ReadInt32(thePicture, Dav1d.PICTURE_BPC) != 8)
            {
                throw new InvalidDataException("Unsupported picture format");
            }
            byte* aY = (byte*)Marshal.ReadIntPtr(thePicture, Dav1d.PICTURE_DATA);
            byte* aU = (byte*)Marshal.ReadIntPtr(thePicture, Dav1d.PICTURE_DATA + IntPtr.Size);
            byte* aV = (byte*)Marshal.ReadIntPtr(thePicture, Dav1d.PICTURE_DATA + IntPtr.Size * 2);
            long aYStride = Marshal.ReadIntPtr(thePicture, Dav1d.PICTURE_STRIDE).ToInt64();
            long aUVStride = Marshal.ReadIntPtr(thePicture, Dav1d.PICTURE_STRIDE + IntPtr.Size).ToInt64();
            fixed (byte* aOut = thePixels)
            {
                byte* anOut = aOut;
                Parallel.For(0, (h + 1) / 2, aPair =>
                {
                    byte* aURow = aU + aPair * aUVStride;
                    byte* aVRow = aV + aPair * aUVStride;
                    for (int y = aPair * 2; y < Math.Min(h, aPair * 2 + 2); y++)
                    {
                        byte* aYRow = aY + y * aYStride;
                        uint* aDest = (uint*)(anOut + (long)y * w * 4);
                        for (int x = 0; x < w; x++)
                        {
                            int c = (aYRow[x] - 16) * 298;
                            int d = aURow[x >> 1] - 128;
                            int e = aVRow[x >> 1] - 128;
                            int r = (c + 409 * e + 128) >> 8;
                            int g = (c - 100 * d - 208 * e + 128) >> 8;
                            int b = (c + 516 * d + 128) >> 8;
                            r = r < 0 ? 0 : r > 255 ? 255 : r;
                            g = g < 0 ? 0 : g > 255 ? 255 : g;
                            b = b < 0 ? 0 : b > 255 ? 255 : b;
                            aDest[x] = 0xff000000u | ((uint)b << 16) | ((uint)g << 8) | (uint)r;
                        }
                    }
                });
            }
        }

        private static IntPtr AllocZeroed()
        {
            IntPtr p = Marshal.AllocHGlobal(Dav1d.STRUCT_BYTES);
            unsafe
            {
                new Span<byte>((void*)p, Dav1d.STRUCT_BYTES).Clear();
            }
            return p;
        }

        public void Dispose()
        {
            mStop = true;
            lock (mLock)
            {
                Monitor.PulseAll(mLock);
            }
            mThread?.Join(2000);
            mImage = null;
            mTexture?.Dispose();
            mTexture = null;
        }
    }
}
