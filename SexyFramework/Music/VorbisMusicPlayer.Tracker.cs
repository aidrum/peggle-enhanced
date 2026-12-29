using System;
using System.IO;
using System.Threading.Tasks;
using Microsoft.Xna.Framework.Audio;

namespace Sexy
{
    public partial class VorbisMusicPlayer
    {
        /// <summary>
        /// Port addition: a tracker module (the PC games' .mo3 music) rendered by libopenmpt. The PC games played
        /// one with BASS, starting at an order (BASS_MusicPlayEx) and, as a level's orange pegs ran out, moving
        /// on to the next section once the playing row crossed a multiple of 16 (ThunderballApp::UpdateMusic).
        /// That jump (QueueJump) is made here, between small decoded chunks, so it lands on the row where the
        /// music actually is when it's heard. The module loads on a worker thread, so starting it never stalls
        /// the game; until then the track isn't IsReady and the player waits to start it.
        /// </summary>
        internal sealed class TrackerTrack : StreamedTrack
        {
            /// <summary>Frames per submitted buffer (~23ms): with TargetBufferCount, about 140ms are queued ahead.</summary>
            private const int BUFFER_FRAMES = 1024;

            /// <summary>Frames rendered between checks of the row (~3ms), for the order jump.</summary>
            private const int CHUNK_FRAMES = 128;

            private Task<IntPtr> mLoad;

            /// <summary>The module, once mLoad has finished (IntPtr.Zero if it failed).</summary>
            private IntPtr mModule;

            private bool mLoadDone;

            private int mStartOrder = -1;

            /// <summary>The song's gain (linear), ahead of the limiter.</summary>
            private float mGain = 1f;

            /// <summary>The limiter's current gain reduction (1 = none).</summary>
            private float mLimit = 1f;

            /// <summary>The limiter's ceiling (about -0.2 dBFS).</summary>
            private const float LIMIT_CEILING = 0.977f;

            /// <summary>The limiter's recovery per frame: back to no reduction with a time constant of ~150ms.</summary>
            private static readonly float sLimitRelease = (float)(1.0 - Math.Exp(-1.0 / (0.15 * OpenMpt.SAMPLE_RATE)));

            private float[] mFloat;

            private bool mRewindPending = true;

            private int mJumpOrder = -1;

            private int mJumpRows;

            private int mJumpFromRow;

            public TrackerTrack(string path)
                : base(path)
            {
            }

            public static bool IsTrackerFile(string thePath)
            {
                string anExt = System.IO.Path.GetExtension(thePath).ToLowerInvariant();
                return anExt == ".mo3" || anExt == ".it" || anExt == ".xm" || anExt == ".s3m" || anExt == ".mod";
            }

            public override int TargetBufferCount => 6;

            public override bool EnsureLoaded()
            {
                if (mLoad == null)
                {
                    string aPath = Path;
                    mLoad = Task.Run(() => LoadModule(aPath));
                }
                if (Instance == null || Instance.IsDisposed)
                {
                    try
                    {
                        Instance = new DynamicSoundEffectInstance(OpenMpt.SAMPLE_RATE, AudioChannels.Stereo);
                    }
                    catch (Exception e)
                    {
                        Failed = true;
                        Debug.Log(DebugType.Warn, "TrackerTrack failed: " + Path + " " + e.Message);
                        return false;
                    }
                }
                return true;
            }

            private static IntPtr LoadModule(string thePath)
            {
                try
                {
                    byte[] aData;
                    using (Stream anInput = ContentFS.OpenResolved(thePath))
                    using (MemoryStream aBuffer = new MemoryStream())
                    {
                        anInput.CopyTo(aBuffer);
                        aData = aBuffer.ToArray();
                    }
                    IntPtr aModule = OpenMpt.Create(aData);
                    if (aModule == IntPtr.Zero)
                    {
                        Debug.Log(DebugType.Warn, "libopenmpt couldn't load " + thePath);
                    }
                    return aModule;
                }
                catch (Exception e)
                {
                    Debug.Log(DebugType.Warn, "TrackerTrack load failed: " + thePath + " " + e.Message);
                    return IntPtr.Zero;
                }
            }

            /// <summary>Observes a completed load and exposes failures so the game can use streamed music.</summary>
            public override bool IsReady
            {
                get
                {
                    if (!mLoadDone && mLoad != null && mLoad.IsCompleted)
                    {
                        mModule = mLoad.Status == TaskStatus.RanToCompletion ? mLoad.Result : IntPtr.Zero;
                        mLoadDone = true;
                        Failed |= mModule == IntPtr.Zero;
                    }
                    return mLoadDone;
                }
            }

            /// <summary>
            /// The song's gain in 1/100 dB. The modules are raised to the loudness of the game's streamed songs, which
            /// were limited to full scale when they were made, so a peak limiter (instant attack, ~150ms release)
            /// follows the gain, as it did there.
            /// </summary>
            public void SetGain(int theMillibel)
            {
                mGain = (float)Math.Pow(10.0, theMillibel / 2000.0);
            }

            public override void Rewind(int theStartOrder)
            {
                mStartOrder = theStartOrder;
                mRewindPending = true;
                mJumpOrder = -1;
                mLimit = 1f;
                if (IsReady)
                {
                    ApplyRewind();
                }
            }

            private void ApplyRewind()
            {
                mRewindPending = false;
                if (mModule == IntPtr.Zero)
                {
                    return;
                }
                // A looping song follows the module's own jumps for ever, as BASS_MUSIC_LOOP did.
                OpenMpt.SetRepeatCount(mModule, Loop ? -1 : 0);
                int anOrder = mStartOrder;
                if (anOrder < 0 || anOrder >= OpenMpt.GetNumOrders(mModule))
                {
                    anOrder = 0;
                }
                OpenMpt.SetPosition(mModule, anOrder, 0);
            }

            /// <summary>
            /// PC ThunderballApp::SetMusicIntensity + UpdateMusic: remembers the row playing now, and moves to row 0 of
            /// theOrder once the row has crossed into another block of theBoundaryRows. A newer request replaces it.
            /// </summary>
            public void QueueJump(int theOrder, int theBoundaryRows)
            {
                if (!IsReady || mRewindPending)
                {
                    // Not started yet: it starts there.
                    mStartOrder = theOrder;
                    mRewindPending = true;
                    return;
                }
                if (mModule == IntPtr.Zero)
                {
                    return;
                }
                mJumpOrder = theOrder;
                mJumpRows = Math.Max(1, theBoundaryRows);
                mJumpFromRow = OpenMpt.GetCurrentRow(mModule);
            }

            private void CheckJump()
            {
                if (mJumpOrder < 0)
                {
                    return;
                }
                int aRow = OpenMpt.GetCurrentRow(mModule);
                if (aRow / mJumpRows != mJumpFromRow / mJumpRows)
                {
                    OpenMpt.SetPosition(mModule, mJumpOrder, 0);
                    mJumpOrder = -1;
                }
            }

            public override byte[] Decode(out int theBytes)
            {
                theBytes = 0;
                if (!IsReady)
                {
                    return null;
                }
                if (mRewindPending)
                {
                    ApplyRewind();
                }
                if (mModule == IntPtr.Zero)
                {
                    Finished = true;
                    return null;
                }
                if (mFloat == null)
                {
                    mFloat = new float[BUFFER_FRAMES * 2];
                }
                int aFrames = 0;
                while (aFrames < BUFFER_FRAMES)
                {
                    CheckJump();
                    int aRead = OpenMpt.Read(mModule, mFloat, aFrames * 2, Math.Min(CHUNK_FRAMES, BUFFER_FRAMES - aFrames));
                    if (aRead <= 0)
                    {
                        Finished = true;
                        break;
                    }
                    aFrames += aRead;
                }
                if (aFrames == 0)
                {
                    return null;
                }
                // Allocate a fresh byte array per buffer submission (as the Vorbis track does).
                byte[] aBuffer = new byte[aFrames * 4];
                for (int i = 0; i < aFrames; i++)
                {
                    float l = mFloat[i * 2] * mGain;
                    float r = mFloat[i * 2 + 1] * mGain;
                    float aPeak = Math.Max(Math.Abs(l), Math.Abs(r));
                    mLimit += (1f - mLimit) * sLimitRelease;
                    if (aPeak * mLimit > LIMIT_CEILING)
                    {
                        mLimit = LIMIT_CEILING / aPeak;
                    }
                    WriteSample(aBuffer, i * 4, l * mLimit);
                    WriteSample(aBuffer, i * 4 + 2, r * mLimit);
                }
                theBytes = aFrames * 4;
                return aBuffer;
            }

            private static void WriteSample(byte[] theBuffer, int theOffset, float theValue)
            {
                short aPcm = (short)Math.Clamp((int)(theValue * 32767f), -32768, 32767);
                theBuffer[theOffset] = (byte)(aPcm & 0xFF);
                theBuffer[theOffset + 1] = (byte)(aPcm >> 8);
            }

            public override void Dispose()
            {
                DisposeInstance();
                if (mLoad == null)
                {
                    return;
                }
                if (IsReady)
                {
                    if (mModule != IntPtr.Zero)
                    {
                        OpenMpt.Destroy(mModule);
                        mModule = IntPtr.Zero;
                    }
                }
                else
                {
                    // Still loading: free the module when it arrives.
                    mLoad.ContinueWith(t =>
                    {
                        if (t.Status == TaskStatus.RanToCompletion && t.Result != IntPtr.Zero)
                        {
                            OpenMpt.Destroy(t.Result);
                        }
                    });
                }
                mLoad = null;
                mLoadDone = false;
            }
        }
    }
}
