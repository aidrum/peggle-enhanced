using System;
using System.Collections.Concurrent;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Threading;

namespace Sexy.Net
{
    /// <summary>A message from the peer: its type and payload.</summary>
    public sealed class LanMessage
    {
        public byte mType;

        public byte[] mData;

        public BinaryReader Reader() => new BinaryReader(new MemoryStream(mData ?? Array.Empty<byte>()));
    }

    /// <summary>
    /// Port addition (LAN play): one TCP connection to the other device, carrying framed messages
    /// ([int32 length][byte type][payload], little-endian). Plain .NET sockets, so it works on every platform the game
    /// runs on. A thread reads the socket into a queue that the game thread drains with Poll, and Send may be called
    /// from any thread. Type 0 is the keep-alive, sent every second and never handed to the game; if nothing arrives
    /// for TIMEOUT_MS the connection counts as lost.
    /// </summary>
    public sealed class LanConnection : IDisposable
    {
        public const int KEEPALIVE_MS = 1000;

        public const int TIMEOUT_MS = 10000;

        /// <summary>The largest message accepted (a board sync point is tens of KB; a sent level pack a few MB).</summary>
        public const int MAX_MESSAGE = 64 * 1024 * 1024;

        private const byte TYPE_KEEPALIVE = 0;

        private readonly TcpClient mClient;

        private readonly NetworkStream mStream;

        private readonly object mSendLock = new object();

        private readonly ConcurrentQueue<LanMessage> mInbox = new ConcurrentQueue<LanMessage>();

        private readonly Thread mReader;

        private readonly Timer mKeepAlive;

        private long mLastReceived;

        private int mClosedFlag;

        private bool mClosed => Volatile.Read(ref mClosedFlag) != 0;

        /// <summary>Why the connection ended (null while it is up).</summary>
        public string mCloseReason;

        /// <summary>The peer's address, for display.</summary>
        public readonly string mRemoteAddress;

        public bool IsOpen => !mClosed;

        public LanConnection(TcpClient theClient)
        {
            mClient = theClient;
            mClient.NoDelay = true;
            mStream = mClient.GetStream();
            mRemoteAddress = (mClient.Client.RemoteEndPoint as IPEndPoint)?.Address.ToString() ?? "?";
            mLastReceived = Environment.TickCount64;
            mReader = new Thread(ReadLoop) { IsBackground = true, Name = "LanConnection" };
            mKeepAlive = new Timer(_ => KeepAlive(), null, KEEPALIVE_MS, KEEPALIVE_MS);
            // A rejected/full-party connection can close immediately; Close must already own its timer.
            mReader.Start();
        }

        /// <summary>Connects to a host, or returns null (and theError) when it can't within theTimeoutMs.</summary>
        public static LanConnection Connect(string theHost, int thePort, int theTimeoutMs, out string theError)
        {
            theError = null;
            TcpClient aClient = new TcpClient();
            try
            {
                if (!aClient.ConnectAsync(theHost, thePort).Wait(theTimeoutMs))
                {
                    theError = "timed out";
                    aClient.Dispose();
                    return null;
                }
                return new LanConnection(aClient);
            }
            catch (Exception e)
            {
                theError = (e is AggregateException a && a.InnerException != null ? a.InnerException : e).Message;
                aClient.Dispose();
                return null;
            }
        }

        public void Send(byte theType, byte[] theData)
        {
            if (mClosed)
            {
                return;
            }
            int aLength = 1 + (theData?.Length ?? 0);
            byte[] aFrame = new byte[4 + aLength];
            BitConverter.TryWriteBytes(new Span<byte>(aFrame, 0, 4), aLength);
            if (!BitConverter.IsLittleEndian)
            {
                Array.Reverse(aFrame, 0, 4);
            }
            aFrame[4] = theType;
            theData?.CopyTo(aFrame, 5);
            try
            {
                lock (mSendLock)
                {
                    mStream.Write(aFrame, 0, aFrame.Length);
                }
            }
            catch (Exception e) when (e is IOException || e is ObjectDisposedException || e is SocketException)
            {
                Close("connection lost");
            }
        }

        /// <summary>Sends a message built by theWrite.</summary>
        public void Send(byte theType, Action<BinaryWriter> theWrite)
        {
            MemoryStream aStream = new MemoryStream();
            using (BinaryWriter aWriter = new BinaryWriter(aStream))
            {
                theWrite(aWriter);
            }
            Send(theType, aStream.ToArray());
        }

        /// <summary>The next message from the peer, or null. Call from the game thread.</summary>
        public LanMessage Poll()
        {
            if (!mClosed && Environment.TickCount64 - Interlocked.Read(ref mLastReceived) > TIMEOUT_MS)
            {
                Close("timed out");
            }
            return mInbox.TryDequeue(out LanMessage aMessage) ? aMessage : null;
        }

        private void KeepAlive()
        {
            Send(TYPE_KEEPALIVE, (byte[])null);
        }

        private void ReadLoop()
        {
            byte[] aHeader = new byte[4];
            try
            {
                while (!mClosed)
                {
                    ReadExactly(aHeader, 4);
                    if (!BitConverter.IsLittleEndian)
                    {
                        Array.Reverse(aHeader);
                    }
                    int aLength = BitConverter.ToInt32(aHeader, 0);
                    if (aLength < 1 || aLength > MAX_MESSAGE)
                    {
                        Close("bad message");
                        return;
                    }
                    byte[] aBody = new byte[aLength];
                    ReadExactly(aBody, aLength);
                    Interlocked.Exchange(ref mLastReceived, Environment.TickCount64);
                    if (aBody[0] == TYPE_KEEPALIVE)
                    {
                        continue;
                    }
                    byte[] aData = new byte[aLength - 1];
                    System.Buffer.BlockCopy(aBody, 1, aData, 0, aData.Length);
                    mInbox.Enqueue(new LanMessage { mType = aBody[0], mData = aData });
                }
            }
            catch (Exception)
            {
                Close("connection lost");
            }
        }

        private void ReadExactly(byte[] theBuffer, int theCount)
        {
            int aRead = 0;
            while (aRead < theCount)
            {
                int n = mStream.Read(theBuffer, aRead, theCount - aRead);
                if (n <= 0)
                {
                    throw new EndOfStreamException();
                }
                aRead += n;
            }
        }

        /// <summary>Ends the connection (the first reason given is kept).</summary>
        public void Close(string theReason)
        {
            if (Interlocked.Exchange(ref mClosedFlag, 1) != 0)
            {
                return;
            }
            mCloseReason = theReason;
            mKeepAlive.Dispose();
            try
            {
                mClient.Close();
            }
            catch (Exception)
            {
            }
        }

        public void Dispose()
        {
            Close("closed");
        }
    }
}
