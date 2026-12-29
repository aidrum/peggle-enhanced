using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Sexy.Net;

namespace Sexy
{
    /// <summary>Four-player star topology. Only the host assigns identities and relays guest messages.
    /// Party has a separate protocol tag, so discovery and direct joins cannot mistake Duel for Party.</summary>
    public sealed class LanPartySession : IDisposable
    {
        public const int PROTOCOL = 0x50504701;
        public const int MAX_PLAYERS = 4;
        private const byte HELLO = 1, WELCOME = 2, ROSTER = 3, BYE = 4, DATA = 5;
        public readonly bool IsHost;
        public int LocalSlot { get; private set; } = -1;
        public readonly string[] Names = new string[MAX_PLAYERS];
        public bool Connected => !Closed && LocalSlot >= 0;
        public bool Closed { get; private set; }
        public string Error { get; private set; }
        public int Revision { get; private set; }
        public bool Accepting = true;
        /// <summary>The host's lobby level, as the beacon tells browsers.</summary>
        public string BeaconLevel = "";
        public bool BeaconCustom;
        private readonly string mName;
        private readonly string mId = Guid.NewGuid().ToString("N");
        private LanHost mHost;
        private LanDiscovery.Beacon mBeacon;
        private Task<LanConnection> mConnect;
        private readonly LanConnection[] mPeers = new LanConnection[MAX_PLAYERS];
        private readonly long[] mSince = new long[MAX_PLAYERS];
        private readonly Queue<Packet> mInbox = new Queue<Packet>();
        private bool mDisposed;
        public int HostPort => mHost?.mPort ?? 0;
        private int mJoinPort;
        /// <summary>The lobby's Room IP (one address, never loopback).</summary>
        public string RoomAddress => LanDiscovery.RoomAddress(IsHost ? null : mPeers[0]?.mRemoteAddress, IsHost ? HostPort : mJoinPort);
        public int Count
        {
            get { int n = 0; foreach (string s in Names) if (s != null) n++; return n; }
        }

        public sealed class Packet
        {
            public int Slot;
            public LanMessage Message;
        }

        private LanPartySession(bool host, string name)
        {
            IsHost = host;
            mName = name ?? "Player";
        }

        public static LanPartySession Host(string name)
        {
            var s = new LanPartySession(true, name);
            s.mHost = new LanHost(3);
            if (s.mHost.mError != null) { s.Fail(s.mHost.mError); return s; }
            s.LocalSlot = 0;
            s.Names[0] = s.mName;
            s.mBeacon = new LanDiscovery.Beacon(s.HostPort, s.BeaconInfo());
            return s;
        }

        public static LanPartySession Join(string name, List<string> addresses, int port)
        {
            var s = new LanPartySession(false, name);
            s.mJoinPort = port;
            var targets = new List<string>(addresses);
            s.mConnect = Task.Run(() =>
            {
                foreach (string address in targets)
                {
                    var peer = LanConnection.Connect(address, port, LanDuelSession.CONNECT_TIMEOUT_MS, out _);
                    if (peer != null) return peer;
                }
                return null;
            });
            return s;
        }

        private byte[] BeaconInfo()
        {
            using var stream = new MemoryStream();
            using (var w = new BinaryWriter(stream, System.Text.Encoding.UTF8, true))
            {
                w.Write(PROTOCOL); w.Write(SexyUtil.GetPortVersionString()); w.Write(mName); w.Write(mId);
                w.Write(Count); w.Write(Accepting && Count < MAX_PLAYERS);
                // The lobby's level, for the browser's thumbnail (a custom one shows "?").
                w.Write(BeaconLevel ?? ""); w.Write(BeaconCustom);
            }
            return stream.ToArray();
        }

        public sealed class FoundHost
        {
            public string Name, Id, Version, Level = "";
            public bool Custom;
            public int Port, Players;
            public bool Compatible;
            public readonly List<string> Addresses = new List<string>();
            public static List<FoundHost> Gather(List<LanHostInfo> heard)
            {
                var hosts = new Dictionary<string, FoundHost>();
                foreach (var info in heard)
                {
                    try
                    {
                        using var r = new BinaryReader(new MemoryStream(info.mInfo));
                        if (r.ReadInt32() != PROTOCOL) continue;
                        string version = r.ReadString(), name = r.ReadString(), id = r.ReadString();
                        int count = r.ReadInt32();
                        if (!r.ReadBoolean()) continue;
                        string level = "";
                        bool custom = false;
                        if (r.BaseStream.Position < r.BaseStream.Length) { level = r.ReadString(); custom = r.ReadBoolean(); }
                        if (!hosts.TryGetValue(id, out var host))
                        {
                            host = new FoundHost { Name = name, Id = id, Version = version, Port = info.mPort, Players = count,
                                Level = level, Custom = custom, Compatible = version == SexyUtil.GetPortVersionString() };
                            hosts.Add(id, host);
                        }
                        if (!host.Addresses.Contains(info.mAddress)) host.Addresses.Add(info.mAddress);
                    }
                    catch (IOException) { }
                    catch (ArgumentException) { }
                }
                var list = new List<FoundHost>(hosts.Values);
                foreach (var host in list) host.Addresses.Sort((a, b) =>
                {
                    int rank = LanDiscovery.RankAddress(a).CompareTo(LanDiscovery.RankAddress(b));
                    return rank != 0 ? rank : string.CompareOrdinal(a, b);
                });
                return list;
            }
        }

        public void Update()
        {
            if (Closed) return;
            if (mConnect != null && mConnect.IsCompleted)
            {
                var task = mConnect; mConnect = null;
                var peer = task.Status == TaskStatus.RanToCompletion ? task.Result : null;
                if (peer == null) { Fail(SexyAppBase.Loc("Can't connect to the host.")); return; }
                mPeers[0] = peer; mSince[0] = Environment.TickCount64;
                peer.Send(HELLO, w => { w.Write(PROTOCOL); w.Write(SexyUtil.GetPortVersionString()); w.Write(mName); });
            }
            if (IsHost)
            {
                LanConnection peer;
                while ((peer = mHost.Poll()) != null)
                {
                    int slot = Array.FindIndex(mPeers, 1, MAX_PLAYERS - 1, p => p == null);
                    if (peer.mRemoteAddress != null && mBanned.Contains(peer.mRemoteAddress))
                    {
                        peer.Send(BYE, w => w.Write(SexyAppBase.Loc("You've been banned from this room.")));
                        peer.Dispose(); continue;
                    }
                    if (!Accepting || slot < 0)
                    {
                        peer.Send(BYE, w => w.Write(SexyAppBase.Loc("This Peg Party is full or has already started.")));
                        peer.Dispose(); continue;
                    }
                    mPeers[slot] = peer; mSince[slot] = Environment.TickCount64;
                }
                mBeacon.SetInfo(HostPort, BeaconInfo());
            }
            for (int i = 0; i < MAX_PLAYERS && !Closed; i++)
            {
                var peer = mPeers[i];
                if (peer == null) continue;
                LanMessage message;
                while (!Closed && (message = peer.Poll()) != null)
                {
                    try { Receive(i, message); }
                    catch (Exception e) when (e is IOException || e is ArgumentException || e is InvalidDataException)
                    { Drop(i, SexyAppBase.Loc("The other player's game sent an invalid message.")); }
                }
                if (Closed) break;
                bool pending = IsHost ? Names[i] == null : LocalSlot < 0;
                if (!peer.IsOpen || pending && Environment.TickCount64 - mSince[i] > LanConnection.TIMEOUT_MS)
                    Drop(i, SexyAppBase.Loc("A player lost the connection."));
            }
        }

        private void Receive(int slot, LanMessage message)
        {
            using var r = message.Reader();
            if (IsHost && Names[slot] == null)
            {
                if (message.mType != HELLO) throw new InvalidDataException();
                if (r.ReadInt32() != PROTOCOL || r.ReadString() != SexyUtil.GetPortVersionString())
                { Drop(slot, SexyAppBase.Loc("Both players need the same version of Peggle Enhanced.")); return; }
                string name = r.ReadString();
                if (name.Length > 128 || !Accepting) { Drop(slot, "Can't join this match."); return; }
                Names[slot] = name;
                mPeers[slot].Send(WELCOME, w => w.Write(slot));
                SendRoster(); return;
            }
            if (!IsHost && message.mType == WELCOME)
            {
                int assigned = r.ReadInt32();
                if (LocalSlot >= 0 || assigned < 1 || assigned >= MAX_PLAYERS) throw new InvalidDataException();
                LocalSlot = assigned; return;
            }
            if (!IsHost && message.mType == ROSTER)
            {
                for (int i = 0; i < MAX_PLAYERS; i++) Names[i] = r.ReadBoolean() ? r.ReadString() : null;
                Revision++; return;
            }
            if (message.mType == BYE) { Drop(slot, r.ReadString()); return; }
            if (message.mType != DATA || LocalSlot < 0) throw new InvalidDataException();
            int sender = IsHost ? slot : r.ReadInt32();
            if (sender < 0 || sender >= MAX_PLAYERS || Names[sender] == null) throw new InvalidDataException();
            byte type = r.ReadByte();
            byte[] data = r.ReadBytes((int)(r.BaseStream.Length - r.BaseStream.Position));
            if (IsHost) Relay(sender, type, data, slot);
            mInbox.Enqueue(new Packet { Slot = sender, Message = new LanMessage { mType = type, mData = data } });
        }

        private void SendRoster()
        {
            Revision++;
            for (int i = 1; i < MAX_PLAYERS; i++) if (Names[i] != null)
                mPeers[i].Send(ROSTER, w =>
                {
                    foreach (string name in Names) { w.Write(name != null); if (name != null) w.Write(name); }
                });
        }

        private void Relay(int sender, byte type, byte[] data, int except = -1)
        {
            for (int i = 1; i < MAX_PLAYERS; i++) if (i != except && Names[i] != null)
                mPeers[i].Send(DATA, w => { w.Write(sender); w.Write(type); w.Write(data); });
        }

        public void Send(byte type, Action<BinaryWriter> write)
        {
            if (!Connected) return;
            using var stream = new MemoryStream();
            using (var w = new BinaryWriter(stream, System.Text.Encoding.UTF8, true)) write(w);
            byte[] data = stream.ToArray();
            if (IsHost) Relay(0, type, data);
            else mPeers[0].Send(DATA, w => { w.Write(type); w.Write(data); });
        }

        public Packet Poll() => mInbox.Count == 0 ? null : mInbox.Dequeue();

        /// <summary>The host's: a guest leaving (or dropped) doesn't end the party, which goes on without them (PS3:
        /// "<name> has left the game."); only the host's leaving ends it for everyone.</summary>
        private void Drop(int slot, string reason)
        {
            if (!IsHost) { Fail(reason); return; }
            mPeers[slot]?.Send(BYE, w => w.Write(reason));
            mPeers[slot]?.Dispose(); mPeers[slot] = null; Names[slot] = null;
            SendRoster();
        }

        /// <summary>The addresses the host banned: turned away for the rest of this room.</summary>
        private readonly HashSet<string> mBanned = new HashSet<string>();

        /// <summary>The host's Kick Player (PS3 "You've been kicked!"); a ban also turns their address away from now on.</summary>
        public void Kick(int slot, bool ban)
        {
            if (!IsHost || slot < 1 || slot >= MAX_PLAYERS || mPeers[slot] == null) return;
            if (ban && mPeers[slot].mRemoteAddress != null) mBanned.Add(mPeers[slot].mRemoteAddress);
            Drop(slot, SexyAppBase.Loc(ban ? "You've been banned from this room." : "You've been kicked!"));
        }

        private void Fail(string reason)
        {
            Error = reason;
            Dispose();
        }

        public void Dispose()
        {
            if (mDisposed) return;
            mDisposed = true; Closed = true;
            mBeacon?.Dispose(); mHost?.Dispose();
            foreach (var peer in mPeers)
            {
                peer?.Send(BYE, w => w.Write(Error ?? SexyAppBase.Loc(IsHost ? "The host has left the game." : "A player has left the game.")));
                peer?.Dispose();
            }
            // A cancelled join may still be resolving/connecting. Its result must never outlive the session.
            if (mConnect != null) _ = mConnect.ContinueWith(t => { if (t.Status == TaskStatus.RanToCompletion) t.Result?.Dispose(); });
        }
    }
}
