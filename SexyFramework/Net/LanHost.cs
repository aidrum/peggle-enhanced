using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Threading;

namespace Sexy.Net
{
    /// <summary>
    /// Port addition (LAN play): listens for connections, each handed over once by Poll. Duel keeps one pending
    /// connection; Party queues up to three. The port is DEFAULT_PORT when free, otherwise a free port announced by discovery.
    /// </summary>
    public sealed class LanHost : IDisposable
    {
        public const int DEFAULT_PORT = 47474;

        /// <summary>Debug aid: SEXY_LAN_PORT=n hosts on (and debug auto-joins) port n, so scripted tests don't meet a
        /// real room on the default port.</summary>
        public static readonly int DebugPort = int.TryParse(Environment.GetEnvironmentVariable("SEXY_LAN_PORT"), out int p) ? p : DEFAULT_PORT;

        private readonly TcpListener mListener;

        private readonly Queue<LanConnection> mPending = new Queue<LanConnection>();
        private readonly int mMaxPending;

        private int mStopped;

        public readonly int mPort;

        /// <summary>Why the host couldn't listen, or null.</summary>
        public readonly string mError;

        public LanHost(int theMaxPending = 1)
        {
            mMaxPending = Math.Max(1, theMaxPending);
            try
            {
                mListener = Listen(DebugPort) ?? Listen(0);
                mPort = ((IPEndPoint)mListener.LocalEndpoint).Port;
                new Thread(AcceptLoop) { IsBackground = true, Name = "LanHost" }.Start();
            }
            catch (Exception e)
            {
                mError = e.Message;
                mListener = null;
            }
        }

        private static TcpListener Listen(int thePort)
        {
            TcpListener aListener = new TcpListener(IPAddress.Any, thePort);
            try
            {
                aListener.Start(4);
                return aListener;
            }
            catch (SocketException) when (thePort != 0)
            {
                return null;
            }
        }

        private void AcceptLoop()
        {
            try
            {
                while (Volatile.Read(ref mStopped) == 0)
                {
                    TcpClient aClient = mListener.AcceptTcpClient();
                    lock (mPending)
                    {
                        if (Volatile.Read(ref mStopped) != 0 || mPending.Count >= mMaxPending)
                        {
                            aClient.Dispose();
                            continue;
                        }
                        mPending.Enqueue(new LanConnection(aClient));
                    }
                }
            }
            catch (Exception)
            {
                // Stopped.
            }
        }

        /// <summary>The connection that came in, once (then null), or null.</summary>
        public LanConnection Poll()
        {
            lock (mPending) return mPending.Count == 0 ? null : mPending.Dequeue();
        }

        public void Dispose()
        {
            if (Interlocked.Exchange(ref mStopped, 1) != 0)
            {
                return;
            }
            try
            {
                mListener?.Stop();
            }
            catch (Exception)
            {
            }
            lock (mPending) while (mPending.Count > 0) mPending.Dequeue().Dispose();
        }
    }
}
