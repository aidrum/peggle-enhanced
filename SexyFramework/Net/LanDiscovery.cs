using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace Sexy.Net
{
    /// <summary>A host heard on the LAN.</summary>
    public sealed class LanHostInfo
    {
        public string mAddress;

        public int mPort;

        /// <summary>The game's own fields (protocol, version, player name...), as the beacon carried them.</summary>
        public byte[] mInfo;

        public long mLastSeen;
    }

    /// <summary>
    /// Port addition (LAN play): finding hosts on the local network. A host broadcasts a small UDP beacon every second
    /// (to 255.255.255.255 and each interface's own broadcast address, as some networks drop the first) on
    /// BEACON_PORT: a magic tag, its TCP port and the game's own info bytes. A browser listens on that port and keeps
    /// the hosts heard in the last few seconds. Networks that block broadcast (some phone hotspots and guest Wi-Fi) need
    /// the address typed in instead.
    /// Android drops broadcast packets unless a multicast lock is held: the platform head sets sAcquireMulticast /
    /// sReleaseMulticast (WifiManager.MulticastLock).
    /// </summary>
    public static class LanDiscovery
    {
        public const int BEACON_PORT = 47475;

        public const int BEACON_INTERVAL_MS = 1000;

        /// <summary>A host not heard for this long leaves the list.</summary>
        public const int HOST_EXPIRY_MS = 4000;

        private static readonly byte[] MAGIC = Encoding.ASCII.GetBytes("PEGLAN1");

        /// <summary>Set by platform heads that need a lock to receive broadcasts (Android).</summary>
        public static Action sAcquireMulticast;

        public static Action sReleaseMulticast;

        /// <summary>Broadcasts the beacon until disposed.</summary>
        public sealed class Beacon : IDisposable
        {
            private readonly UdpClient mUdp;

            private readonly Timer mTimer;

            private byte[] mPacket;

            private int mStopped;

            public Beacon(int theTcpPort, byte[] theInfo)
            {
                SetInfo(theTcpPort, theInfo);
                try
                {
                    mUdp = new UdpClient(AddressFamily.InterNetwork) { EnableBroadcast = true };
                }
                catch (Exception)
                {
                    mUdp = null;
                }
                mTimer = new Timer(_ => Send(), null, 0, BEACON_INTERVAL_MS);
            }

            /// <summary>Changes what the beacon says (the host's level, say).</summary>
            public void SetInfo(int theTcpPort, byte[] theInfo)
            {
                MemoryStream aStream = new MemoryStream();
                using (BinaryWriter aWriter = new BinaryWriter(aStream))
                {
                    aWriter.Write(MAGIC);
                    aWriter.Write((ushort)theTcpPort);
                    aWriter.Write((ushort)theInfo.Length);
                    aWriter.Write(theInfo);
                }
                Volatile.Write(ref mPacket, aStream.ToArray());
            }

            private void Send()
            {
                if (mUdp == null || Volatile.Read(ref mStopped) != 0)
                {
                    return;
                }
                byte[] aPacket = Volatile.Read(ref mPacket);
                foreach (IPAddress anAddress in GetBroadcastAddresses())
                {
                    try
                    {
                        mUdp.Send(aPacket, aPacket.Length, new IPEndPoint(anAddress, BEACON_PORT));
                    }
                    catch (Exception)
                    {
                        // An interface that can't send (no route, permission): the others still may.
                    }
                }
            }

            public void Dispose()
            {
                if (Interlocked.Exchange(ref mStopped, 1) != 0)
                {
                    return;
                }
                mTimer.Dispose();
                mUdp?.Dispose();
            }
        }

        /// <summary>Listens for beacons until disposed.</summary>
        public sealed class Browser : IDisposable
        {
            private readonly UdpClient mUdp;

            private readonly Dictionary<string, LanHostInfo> mHosts = new Dictionary<string, LanHostInfo>();

            private int mStopped;

            /// <summary>Why it can't listen (the port is taken, no network permission...), or null.</summary>
            public readonly string mError;

            public Browser()
            {
                sAcquireMulticast?.Invoke();
                try
                {
                    mUdp = new UdpClient(AddressFamily.InterNetwork);
                    // Two games on one machine can both browse.
                    mUdp.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                    mUdp.Client.Bind(new IPEndPoint(IPAddress.Any, BEACON_PORT));
                    mUdp.EnableBroadcast = true;
                    new Thread(ReadLoop) { IsBackground = true, Name = "LanBrowser" }.Start();
                }
                catch (Exception e)
                {
                    mError = e.Message;
                    mUdp?.Dispose();
                    mUdp = null;
                }
            }

            private void ReadLoop()
            {
                IPEndPoint aFrom = new IPEndPoint(IPAddress.Any, 0);
                while (Volatile.Read(ref mStopped) == 0)
                {
                    byte[] aPacket;
                    try
                    {
                        aPacket = mUdp.Receive(ref aFrom);
                    }
                    catch (Exception)
                    {
                        if (Volatile.Read(ref mStopped) != 0)
                        {
                            return;
                        }
                        continue;
                    }
                    LanHostInfo aHost = Parse(aPacket, aFrom.Address);
                    if (aHost != null)
                    {
                        lock (mHosts)
                        {
                            mHosts[aHost.mAddress + ":" + aHost.mPort] = aHost;
                        }
                    }
                }
            }

            private static LanHostInfo Parse(byte[] thePacket, IPAddress theFrom)
            {
                try
                {
                    BinaryReader aReader = new BinaryReader(new MemoryStream(thePacket));
                    byte[] aMagic = aReader.ReadBytes(MAGIC.Length);
                    if (!aMagic.AsSpan().SequenceEqual(MAGIC))
                    {
                        return null;
                    }
                    int aPort = aReader.ReadUInt16();
                    int aLength = aReader.ReadUInt16();
                    byte[] anInfo = aReader.ReadBytes(aLength);
                    if (anInfo.Length != aLength)
                    {
                        return null;
                    }
                    IPAddress anAddress = theFrom.IsIPv4MappedToIPv6 ? theFrom.MapToIPv4() : theFrom;
                    return new LanHostInfo { mAddress = anAddress.ToString(), mPort = aPort, mInfo = anInfo, mLastSeen = Environment.TickCount64 };
                }
                catch (Exception)
                {
                    return null;
                }
            }

            /// <summary>The hosts heard lately, oldest first.</summary>
            public List<LanHostInfo> GetHosts()
            {
                List<LanHostInfo> aList = new List<LanHostInfo>();
                long aNow = Environment.TickCount64;
                lock (mHosts)
                {
                    List<string> aStale = new List<string>();
                    foreach (KeyValuePair<string, LanHostInfo> aPair in mHosts)
                    {
                        if (aNow - aPair.Value.mLastSeen > HOST_EXPIRY_MS)
                        {
                            aStale.Add(aPair.Key);
                        }
                        else
                        {
                            aList.Add(aPair.Value);
                        }
                    }
                    foreach (string aKey in aStale)
                    {
                        mHosts.Remove(aKey);
                    }
                }
                aList.Sort((a, b) => string.CompareOrdinal(a.mAddress, b.mAddress));
                return aList;
            }

            public void Dispose()
            {
                if (Interlocked.Exchange(ref mStopped, 1) != 0)
                {
                    return;
                }
                mUdp?.Dispose();
                sReleaseMulticast?.Invoke();
            }
        }

        /// <summary>255.255.255.255 and each up IPv4 interface's subnet broadcast address.</summary>
        private static List<IPAddress> GetBroadcastAddresses()
        {
            List<IPAddress> aList = new List<IPAddress> { IPAddress.Broadcast };
            try
            {
                foreach (NetworkInterface anInterface in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (anInterface.OperationalStatus != OperationalStatus.Up)
                    {
                        continue;
                    }
                    foreach (UnicastIPAddressInformation anAddress in anInterface.GetIPProperties().UnicastAddresses)
                    {
                        if (anAddress.Address.AddressFamily != AddressFamily.InterNetwork || anAddress.IPv4Mask == null)
                        {
                            continue;
                        }
                        byte[] anIp = anAddress.Address.GetAddressBytes();
                        byte[] aMask = anAddress.IPv4Mask.GetAddressBytes();
                        for (int i = 0; i < 4; i++)
                        {
                            anIp[i] |= (byte)~aMask[i];
                        }
                        IPAddress aBroadcast = new IPAddress(anIp);
                        if (!aList.Contains(aBroadcast))
                        {
                            aList.Add(aBroadcast);
                        }
                    }
                }
            }
            catch (Exception)
            {
                // Some platforms restrict the interface list (Android without permission): the global broadcast is left.
            }
            return aList;
        }

        /// <summary>
        /// How good an address of a host is to connect to, lowest best: 0 loopback (the host is this device), 1 on one of
        /// this device's own subnets, 2 anything else (a VPN or virtual adapter's, often unreachable from here).
        /// </summary>
        public static int RankAddress(string theAddress)
        {
            if (!IPAddress.TryParse(theAddress, out IPAddress anAddress))
            {
                return 2;
            }
            if (IPAddress.IsLoopback(anAddress))
            {
                return 0;
            }
            byte[] aBytes = anAddress.GetAddressBytes();
            if (aBytes.Length != 4)
            {
                return 2;
            }
            foreach ((byte[] aMine, byte[] aMask) in GetLocalSubnets())
            {
                bool aSame = true;
                for (int i = 0; i < 4; i++)
                {
                    aSame &= (aMine[i] & aMask[i]) == (aBytes[i] & aMask[i]);
                }
                if (aSame)
                {
                    return 1;
                }
            }
            return 2;
        }

        /// <summary>
        /// The up IPv4 interfaces' addresses and masks, kept for 5 seconds: listing the interfaces costs milliseconds on
        /// Windows (more with VPN and virtual adapters), and the join list ranks every host's addresses each update.
        /// </summary>
        private static List<(byte[], byte[])> sSubnets;
        private static long sSubnetsTime;

        private static List<(byte[], byte[])> GetLocalSubnets()
        {
            long aNow = Environment.TickCount64;
            List<(byte[], byte[])> aList = Volatile.Read(ref sSubnets);
            if (aList != null && aNow - Volatile.Read(ref sSubnetsTime) < 5000)
            {
                return aList;
            }
            aList = new List<(byte[], byte[])>();
            try
            {
                foreach (NetworkInterface anInterface in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (anInterface.OperationalStatus != OperationalStatus.Up)
                    {
                        continue;
                    }
                    foreach (UnicastIPAddressInformation aLocal in anInterface.GetIPProperties().UnicastAddresses)
                    {
                        if (aLocal.Address.AddressFamily != AddressFamily.InterNetwork || aLocal.IPv4Mask == null)
                        {
                            continue;
                        }
                        aList.Add((aLocal.Address.GetAddressBytes(), aLocal.IPv4Mask.GetAddressBytes()));
                    }
                }
            }
            catch (Exception)
            {
            }
            Volatile.Write(ref sSubnets, aList);
            Volatile.Write(ref sSubnetsTime, aNow);
            return aList;
        }

        /// <summary>
        /// The one LAN address others should type in (null when there's none). The address the OS routes outside
        /// traffic from (a connected UDP socket sends nothing), so VMware/Hyper-V/VPN adapters, which GetLocalAddresses
        /// also lists, don't count; failing that, the first adapter with a default gateway, then any. Never loopback or
        /// link-local (169.254.*).
        /// </summary>
        public static string GetPrimaryAddress()
        {
            try
            {
                using (Socket aSocket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp))
                {
                    aSocket.Connect(new IPEndPoint(IPAddress.Parse("8.8.8.8"), 53));
                    if (aSocket.LocalEndPoint is IPEndPoint anEnd && IsUsable(anEnd.Address))
                    {
                        return anEnd.Address.ToString();
                    }
                }
            }
            catch (Exception)
            {
            }
            // (No route outside, e.g. an offline LAN: the adapter with a gateway, then the first usable one.)
            string aFirst = null;
            try
            {
                foreach (NetworkInterface anInterface in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (anInterface.OperationalStatus != OperationalStatus.Up || anInterface.NetworkInterfaceType == NetworkInterfaceType.Loopback)
                    {
                        continue;
                    }
                    IPInterfaceProperties aProps = anInterface.GetIPProperties();
                    bool aGateway = false;
                    foreach (GatewayIPAddressInformation aGate in aProps.GatewayAddresses)
                    {
                        if (aGate.Address.AddressFamily == AddressFamily.InterNetwork && !aGate.Address.Equals(IPAddress.Any))
                        {
                            aGateway = true;
                        }
                    }
                    foreach (UnicastIPAddressInformation anAddress in aProps.UnicastAddresses)
                    {
                        if (!IsUsable(anAddress.Address))
                        {
                            continue;
                        }
                        if (aGateway)
                        {
                            return anAddress.Address.ToString();
                        }
                        aFirst ??= anAddress.Address.ToString();
                    }
                }
            }
            catch (Exception)
            {
            }
            return aFirst;
        }

        /// <summary>
        /// The lobby's Room IP: the host's address as seen by a guest (theRemote, when it's a usable LAN one) or this
        /// device's primary address; ":port" only when the room isn't on the default port. Cached for a few seconds.
        /// </summary>
        public static string RoomAddress(string theRemote, int thePort)
        {
            string anAddress = theRemote != null && IPAddress.TryParse(theRemote, out IPAddress anIp) && IsUsable(anIp) ? theRemote : null;
            if (anAddress == null)
            {
                long aNow = Environment.TickCount64;
                if (sPrimary == null || aNow - sPrimaryTime > 5000)
                {
                    sPrimary = GetPrimaryAddress() ?? "";
                    sPrimaryTime = aNow;
                }
                anAddress = sPrimary;
            }
            if (anAddress.Length == 0)
            {
                return "?";
            }
            return thePort > 0 && thePort != LanHost.DEFAULT_PORT ? anAddress + ":" + thePort : anAddress;
        }

        private static string sPrimary;
        private static long sPrimaryTime;

        private static bool IsUsable(IPAddress theAddress)
        {
            return theAddress.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(theAddress) &&
                !theAddress.Equals(IPAddress.Any) && !theAddress.ToString().StartsWith("169.254.", StringComparison.Ordinal);
        }

        /// <summary>This device's LAN addresses, to show the host so the other player can type one in.</summary>
        public static List<string> GetLocalAddresses()
        {
            List<string> aList = new List<string>();
            try
            {
                foreach (NetworkInterface anInterface in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (anInterface.OperationalStatus != OperationalStatus.Up || anInterface.NetworkInterfaceType == NetworkInterfaceType.Loopback)
                    {
                        continue;
                    }
                    foreach (UnicastIPAddressInformation anAddress in anInterface.GetIPProperties().UnicastAddresses)
                    {
                        if (anAddress.Address.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(anAddress.Address))
                        {
                            string aText = anAddress.Address.ToString();
                            if (!aText.StartsWith("169.254.", StringComparison.Ordinal) && !aList.Contains(aText))
                            {
                                aList.Add(aText);
                            }
                        }
                    }
                }
            }
            catch (Exception)
            {
            }
            return aList;
        }
    }
}
