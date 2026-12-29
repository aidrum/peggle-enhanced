using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Threading.Tasks;
using Sexy.Net;

namespace Sexy
{
    /// <summary>
    /// Port addition (LAN Duel, references/PeggleConsole/LAN_DUEL_PLAN.md): a link with the other player's device,
    /// over SexyFramework's LAN transport. The host listens and broadcasts a beacon; the client finds it (or is given
    /// its address) and connects. They then shake hands:
    ///   client -> HELLO   (protocol, port version, player name, the SHA-256 of each custom pack level it has)
    ///   host   -> WELCOME (accepted?, the reason if not, the host's player name)
    /// The versions must match exactly: the duel sends board sync points (DataSync), whose layout can change
    /// between versions. Built-in and bonus levels ship with every install, so only custom pack levels are compared;
    /// the host greys out the ones the client lacks (IsCustomLevelShared).
    /// Messages from TYPE_GAME up are the duel's own (lobby, characters, shots), handed to the game via Poll.
    /// Update and Poll run on the game thread.
    /// </summary>
    public sealed class LanDuelSession : IDisposable
    {
        /// <summary>Bumped whenever the messages change.</summary>
        public const int PROTOCOL = 1;

        public const byte TYPE_HELLO = 1;

        public const byte TYPE_WELCOME = 2;

        public const byte TYPE_BYE = 3;

        /// <summary>The first type that is the duel's own (see Poll).</summary>
        public const byte TYPE_GAME = 16;

        public const int CONNECT_TIMEOUT_MS = 5000;

        public enum State
        {
            /// <summary>Host: listening for the other player.</summary>
            Hosting,

            /// <summary>Client: connecting to the host.</summary>
            Connecting,

            /// <summary>Connected, the handshake under way.</summary>
            Handshaking,

            /// <summary>Ready for the duel.</summary>
            Connected,

            /// <summary>Over: see mError (null when left normally).</summary>
            Closed,
        }

        /// <summary>The session the LAN Duel screens share, or null.</summary>
        public static LanDuelSession sCurrent;

        public State mState;

        public readonly bool mIsHost;

        /// <summary>Why the session ended or failed, for the player, or null.</summary>
        public string mError;

        public readonly string mLocalName;

        /// <summary>The other player's name, once the handshake is done.</summary>
        public string mPeerName = "";

        /// <summary>Host: the hashes of the client's custom pack levels.</summary>
        private readonly HashSet<string> mPeerCustomHashes = new HashSet<string>(StringComparer.Ordinal);

        private LanHost mHost;

        private LanDiscovery.Beacon mBeacon;

        private LanConnection mConnection;

        private Task<LanConnection> mConnectTask;

        private string mConnectError;

        private LanDuelSession(bool theIsHost, string theLocalName)
        {
            mIsHost = theIsHost;
            mLocalName = theLocalName ?? "";
        }

        /// <summary>Hosts a duel: listens and broadcasts the beacon. Check mState/mError: the port may be unavailable.</summary>
        public static LanDuelSession Host(string theLocalName)
        {
            LanDuelSession aSession = new LanDuelSession(true, theLocalName);
            aSession.mHost = new LanHost();
            if (aSession.mHost.mError != null)
            {
                aSession.Fail(SexyAppBase.Loc("Can't host a duel on this network.") + "\n" + aSession.mHost.mError);
                return aSession;
            }
            aSession.mState = State.Hosting;
            aSession.mBeaconInfo = MakeBeaconInfo(theLocalName, aSession.mBeaconId, "", false);
            aSession.mBeacon = new LanDiscovery.Beacon(aSession.mHost.mPort, aSession.mBeaconInfo);
            return aSession;
        }

        /// <summary>Joins the host at theAddress (a host name or IP; thePort, or the default one).</summary>
        public static LanDuelSession Join(string theLocalName, string theAddress, int thePort = LanHost.DEFAULT_PORT)
        {
            return Join(theLocalName, new List<string> { theAddress }, thePort);
        }

        /// <summary>Joins a host heard at several addresses (one per network it is on): each is tried in turn, best first.</summary>
        public static LanDuelSession Join(string theLocalName, List<string> theAddresses, int thePort)
        {
            LanDuelSession aSession = new LanDuelSession(false, theLocalName);
            aSession.mState = State.Connecting;
            aSession.mJoinPort = thePort;
            List<string> anAddresses = new List<string>(theAddresses);
            aSession.mConnectTask = Task.Run(() =>
            {
                foreach (string anAddress in anAddresses)
                {
                    int aTimeout = anAddresses.Count > 1 ? CONNECT_TIMEOUT_MS / 2 : CONNECT_TIMEOUT_MS;
                    LanConnection aConnection = LanConnection.Connect(anAddress, thePort, aTimeout, out string anError);
                    aSession.mConnectError = anError;
                    if (aConnection != null)
                    {
                        return aConnection;
                    }
                }
                return null;
            });
            return aSession;
        }

        /// <summary>
        /// What the host's beacon tells browsers: the protocol, the version, the host's name and an id for this match. The
        /// beacon goes out on every network the host is on, so a browser hears it from several addresses; the id
        /// gathers them into one match (FoundHost.Gather).
        /// </summary>
        private static byte[] MakeBeaconInfo(string theName, string theId, string theLevel, bool theCustom)
        {
            MemoryStream aStream = new MemoryStream();
            using (BinaryWriter aWriter = new BinaryWriter(aStream))
            {
                aWriter.Write(PROTOCOL);
                aWriter.Write(SexyUtil.GetPortVersionString());
                aWriter.Write(theName ?? "");
                aWriter.Write(theId);
                // The lobby's level, for the browser's thumbnail (a custom one shows "?": its art comes with the match).
                aWriter.Write(theLevel ?? "");
                aWriter.Write(theCustom);
            }
            return aStream.ToArray();
        }

        private readonly string mBeaconId = Guid.NewGuid().ToString("N");

        private string mBeaconLevel = "";

        private bool mBeaconCustom;

        /// <summary>The host's lobby level changed: the beacon tells browsers (the next one sent).</summary>
        public void SetBeaconLevel(string theLevel, bool theCustom)
        {
            theLevel ??= "";
            if (!mIsHost || (theLevel == mBeaconLevel && theCustom == mBeaconCustom))
            {
                return;
            }
            mBeaconLevel = theLevel;
            mBeaconCustom = theCustom;
            mBeaconInfo = MakeBeaconInfo(mLocalName, mBeaconId, mBeaconLevel, mBeaconCustom);
            mBeacon?.SetInfo(mHost.mPort, mBeaconInfo);
        }

        /// <summary>A host heard by a browser, read back from its beacon (null when it isn't a duel host we understand).</summary>
        public sealed class FoundHost
        {
            public LanHostInfo mInfo;

            public int mProtocol;

            public string mVersion;

            public string mName;

            /// <summary>The same protocol and version as this game, so it can be joined.</summary>
            public bool mCompatible;

            /// <summary>The match's id (the same from every address it is heard at).</summary>
            public string mId = "";

            /// <summary>The lobby's level (its name here, "" unknown) and whether it's a custom one (no thumbnail).</summary>
            public string mLevel = "";

            public bool mCustom;

            /// <summary>Every address the match was heard at, best first (LanDiscovery.RankAddress).</summary>
            public List<string> mAddresses = new List<string>();

            /// <summary>The beacons heard, one entry per match: the copies from the host's other networks gathered by id.</summary>
            public static List<FoundHost> Gather(List<LanHostInfo> theHeard)
            {
                List<FoundHost> aList = new List<FoundHost>();
                Dictionary<string, FoundHost> aById = new Dictionary<string, FoundHost>(StringComparer.Ordinal);
                foreach (LanHostInfo anInfo in theHeard)
                {
                    FoundHost aHost = ReadBeacon(anInfo);
                    if (aHost == null)
                    {
                        continue;
                    }
                    string aKey = aHost.mId + "/" + anInfo.mPort;
                    if (aById.TryGetValue(aKey, out FoundHost aKnown))
                    {
                        aKnown.mAddresses.Add(anInfo.mAddress);
                        continue;
                    }
                    aHost.mAddresses.Add(anInfo.mAddress);
                    aById[aKey] = aHost;
                    aList.Add(aHost);
                }
                foreach (FoundHost aHost in aList)
                {
                    aHost.mAddresses.Sort((a, b) =>
                    {
                        int aRank = LanDiscovery.RankAddress(a).CompareTo(LanDiscovery.RankAddress(b));
                        return aRank != 0 ? aRank : string.CompareOrdinal(a, b);
                    });
                }
                return aList;
            }
        }

        public static FoundHost ReadBeacon(LanHostInfo theInfo)
        {
            try
            {
                BinaryReader aReader = new BinaryReader(new MemoryStream(theInfo.mInfo));
                FoundHost aHost = new FoundHost { mInfo = theInfo, mProtocol = aReader.ReadInt32(), mVersion = aReader.ReadString(), mName = aReader.ReadString() };
                if (aHost.mProtocol == LanPartySession.PROTOCOL) return null;
                // (A beacon without an id stands alone, by its address.)
                aHost.mId = aReader.BaseStream.Position < aReader.BaseStream.Length ? aReader.ReadString() : theInfo.mAddress;
                if (aReader.BaseStream.Position < aReader.BaseStream.Length)
                {
                    aHost.mLevel = aReader.ReadString();
                    aHost.mCustom = aReader.ReadBoolean();
                }
                aHost.mCompatible = aHost.mProtocol == PROTOCOL && aHost.mVersion == SexyUtil.GetPortVersionString();
                return aHost;
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>Advances the connection and the handshake; call every update on the game thread.</summary>
        public void Update()
        {
            switch (mState)
            {
                case State.Hosting:
                    LanConnection anIncoming = mHost.Poll();
                    if (anIncoming != null && anIncoming.mRemoteAddress != null && mBanned.Contains(anIncoming.mRemoteAddress))
                    {
                        anIncoming.Send(TYPE_BYE, w => w.Write(SexyAppBase.Loc("You've been banned from this room.")));
                        anIncoming.Close("banned");
                        anIncoming = null;
                    }
                    if (anIncoming != null)
                    {
                        mConnection = anIncoming;
                        mState = State.Handshaking;
                        // One opponent: stop advertising (the listener turns others away, and takes the next guest
                        // should this one leave the lobby).
                        mBeacon?.Dispose();
                        mBeacon = null;
                    }
                    break;
                case State.Handshaking:
                case State.Connected:
                    if (mIsHost)
                    {
                        TurnAwayExtras();
                    }
                    break;
                case State.Connecting:
                    if (mConnectTask.IsCompleted)
                    {
                        mConnection = mConnectTask.Result;
                        mConnectTask = null;
                        if (mConnection == null)
                        {
                            Fail(SexyAppBase.Loc("Couldn't connect to the other player.") + "\n" + mConnectError);
                            return;
                        }
                        mState = State.Handshaking;
                        SendHello();
                    }
                    break;
            }
            if (mState == State.Handshaking)
            {
                UpdateHandshake();
            }
            if (mConnection != null && !mConnection.IsOpen && mState != State.Closed)
            {
                // A BYE that came in just before the close says why (a kick: "You've been kicked!").
                string aBye = null;
                LanMessage aLast;
                while ((aLast = mConnection.Poll()) != null)
                {
                    if (aLast.mType == TYPE_BYE)
                    {
                        try { aBye = aLast.Reader().ReadString(); }
                        catch (EndOfStreamException) { }
                    }
                }
                PeerLost(!string.IsNullOrEmpty(aBye) ? aBye :
                    SexyAppBase.Loc("The other player has left the game.") + " (" + mConnection.mCloseReason + ")");
            }
        }

        private void SendHello()
        {
            List<string> aHashes = new List<string>(GetLocalCustomLevels().Keys);
            mConnection.Send(TYPE_HELLO, w =>
            {
                w.Write(PROTOCOL);
                w.Write(SexyUtil.GetPortVersionString());
                w.Write(mLocalName);
                w.Write(aHashes.Count);
                foreach (string aHash in aHashes)
                {
                    w.Write(aHash);
                }
            });
        }

        private void UpdateHandshake()
        {
            LanMessage aMessage;
            while (mState == State.Handshaking && (aMessage = mConnection.Poll()) != null)
            {
                try
                {
                    BinaryReader r = aMessage.Reader();
                    if (mIsHost && aMessage.mType == TYPE_HELLO)
                    {
                        int aProtocol = r.ReadInt32();
                        string aVersion = r.ReadString();
                        mPeerName = r.ReadString();
                        int aCount = r.ReadInt32();
                        for (int i = 0; i < aCount; i++)
                        {
                            mPeerCustomHashes.Add(r.ReadString());
                        }
                        string aReason = CheckVersion(aProtocol, aVersion);
                        mConnection.Send(TYPE_WELCOME, w =>
                        {
                            w.Write(aReason == null);
                            w.Write(aReason ?? "");
                            w.Write(mLocalName);
                        });
                        if (aReason != null)
                        {
                            PeerLost(aReason);
                            return;
                        }
                        mState = State.Connected;
                    }
                    else if (!mIsHost && aMessage.mType == TYPE_WELCOME)
                    {
                        bool anOk = r.ReadBoolean();
                        string aReason = r.ReadString();
                        mPeerName = r.ReadString();
                        if (!anOk)
                        {
                            Fail(aReason);
                            return;
                        }
                        mState = State.Connected;
                    }
                    else if (aMessage.mType == TYPE_BYE)
                    {
                        PeerLost(r.ReadString());
                    }
                }
                catch (EndOfStreamException)
                {
                    PeerLost(SexyAppBase.Loc("The other player's game doesn't understand this one."));
                }
            }
        }

        /// <summary>Null when the client's game can duel this one, otherwise why not (said to both players).</summary>
        private static string CheckVersion(int theProtocol, string theVersion)
        {
            string aMine = SexyUtil.GetPortVersionString();
            if (theProtocol == PROTOCOL && theVersion == aMine)
            {
                return null;
            }
            return SexyAppBase.Loc("Both players need the same version of Peggle Enhanced.") + "\n" +
                SexyAppBase.Loc("Host: ") + aMine + "  " + SexyAppBase.Loc("Guest: ") + theVersion;
        }

        /// <summary>The next duel message (TYPE_GAME and up), or null. A BYE ends the session.</summary>
        public LanMessage Poll()
        {
            if (mState != State.Connected)
            {
                return null;
            }
            LanMessage aMessage;
            while ((aMessage = mConnection.Poll()) != null)
            {
                if (aMessage.mType == TYPE_BYE)
                {
                    string aReason;
                    try
                    {
                        aReason = aMessage.Reader().ReadString();
                    }
                    catch (EndOfStreamException)
                    {
                        aReason = "";
                    }
                    PeerLost(aReason.Length != 0 ? aReason : SexyAppBase.Loc("The other player has left the game."));
                    return null;
                }
                if (aMessage.mType >= TYPE_GAME)
                {
                    return aMessage;
                }
            }
            return null;
        }

        /// <summary>Sends a duel message (theType at least TYPE_GAME).</summary>
        public void Send(byte theType, Action<BinaryWriter> theWrite)
        {
            if (mState == State.Connected)
            {
                mConnection.Send(theType, theWrite);
            }
        }

        /// <summary>Leaves: tells the other player why (theReason may be null), then closes everything.</summary>
        public void Leave(string theReason = null)
        {
            if (mConnection != null && mConnection.IsOpen)
            {
                mConnection.Send(TYPE_BYE, w => w.Write(theReason ?? ""));
            }
            Close();
        }

        /// <summary>
        /// The host's lobby keeps its room open (LanDuel sets this every update while the host is in the lobby): a guest
        /// leaving it, or failing the handshake, frees the slot again instead of ending the session.
        /// </summary>
        public bool mKeepHosting;

        /// <summary>Why the lobby's guest left, once they have (LanDuel clears it), else null.</summary>
        public string mGuestLeft;

        private byte[] mBeaconInfo;

        private void PeerLost(string theReason)
        {
            if (!mIsHost || !mKeepHosting)
            {
                Fail(theReason);
                return;
            }
            mConnection?.Close("closed");
            mConnection = null;
            mPeerName = "";
            mPeerCustomHashes.Clear();
            mGuestLeft = theReason ?? "";
            mState = State.Hosting;
            OpenRoom();
        }

        /// <summary>The host advertises the room again (the listener stays open all along).</summary>
        private void OpenRoom()
        {
            if (mBeacon == null && mHost != null)
            {
                mBeacon = new LanDiscovery.Beacon(mHost.mPort, mBeaconInfo);
            }
        }

        /// <summary>The host: anyone else arriving while the slot is taken is told so and dropped.</summary>
        private void TurnAwayExtras()
        {
            LanConnection anExtra;
            while (mHost != null && (anExtra = mHost.Poll()) != null)
            {
                anExtra.Send(TYPE_BYE, w => w.Write(SexyAppBase.Loc("This duel is full or has already started.")));
                anExtra.Close("full");
            }
        }

        /// <summary>The addresses the host banned: turned away for the rest of this room.</summary>
        private readonly HashSet<string> mBanned = new HashSet<string>();

        /// <summary>The host's Kick Player from the lobby (PS3 "You've been kicked!"); a ban also turns the address away.</summary>
        public void Kick(bool theBan)
        {
            if (!mIsHost || mConnection == null || !mKeepHosting)
            {
                return;
            }
            if (theBan && mConnection.mRemoteAddress != null)
            {
                mBanned.Add(mConnection.mRemoteAddress);
            }
            string aReason = SexyAppBase.Loc(theBan ? "You've been banned from this room." : "You've been kicked!");
            mConnection.Send(TYPE_BYE, w => w.Write(aReason));
            PeerLost(aReason);
        }

        private void Fail(string theError)
        {
            mError = theError;
            Close();
        }

        private void Close()
        {
            mState = State.Closed;
            StopListening();
            mConnection?.Close("closed");
        }

        private void StopListening()
        {
            mBeacon?.Dispose();
            mBeacon = null;
            mHost?.Dispose();
            mHost = null;
        }

        public void Dispose()
        {
            Leave();
            if (sCurrent == this)
            {
                sCurrent = null;
            }
        }

        private int mJoinPort;

        /// <summary>The lobby's Room IP (one address, never loopback).</summary>
        public string RoomAddress => LanDiscovery.RoomAddress(mIsHost ? null : mConnection?.mRemoteAddress, mIsHost ? HostPort : mJoinPort);

        /// <summary>The port the host listens on (0 when not hosting).</summary>
        public int HostPort => mHost?.mPort ?? 0;

        // ---- Custom pack levels ----

        private static Dictionary<string, string> sLocalCustomLevels;

        /// <summary>This install's custom pack levels: SHA-256 of the level file (hex) -> the local level name.</summary>
        public static Dictionary<string, string> GetLocalCustomLevels()
        {
            if (sLocalCustomLevels != null)
            {
                return sLocalCustomLevels;
            }
            Dictionary<string, string> aLevels = new Dictionary<string, string>(StringComparer.Ordinal);
            // (Also the packs a host sent this session.)
            List<CustomLevelPacks.Pack> aPacks = new List<CustomLevelPacks.Pack>(CustomLevelPacks.GetPacks());
            aPacks.AddRange(CustomLevelPacks.GetTemporaryPacks());
            foreach (CustomLevelPacks.Pack aPack in aPacks)
            {
                foreach (CustomLevelPacks.CustomStage aStage in aPack.mStages)
                {
                    foreach (CustomLevelPacks.CustomLevel aLevel in aStage.mLevels)
                    {
                        string aHash = HashLevel(aLevel.mName);
                        if (aHash != null)
                        {
                            aLevels.TryAdd(aHash, aLevel.mName);
                        }
                    }
                }
            }
            sLocalCustomLevels = aLevels;
            return aLevels;
        }

        /// <summary>The custom levels changed (a pack the host sent was loaded): the hashes are worked out again.</summary>
        public static void RefreshLocalCustomLevels()
        {
            sLocalCustomLevels = null;
        }

        /// <summary>Host: the client now has these custom levels (it loaded a pack sent to it).</summary>
        public void AddPeerCustomHashes(IEnumerable<string> theHashes)
        {
            foreach (string aHash in theHashes)
            {
                mPeerCustomHashes.Add(aHash);
            }
        }

        /// <summary>The SHA-256 (hex) of a level's file, or null when it can't be read.</summary>
        public static string HashLevel(string theLevelName)
        {
            try
            {
                return Convert.ToHexString(SHA256.HashData(ContentFS.ReadAllBytes("levels/" + theLevelName + ".dat")));
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>
        /// Host: whether the client can play theLevelName. Every level but custom pack ones ships with the game; a custom
        /// one must be in the client's packs, the same file.
        /// </summary>
        public bool IsLevelShared(string theLevelName)
        {
            if (CustomLevelPacks.GetLevel(theLevelName) == null)
            {
                return true;
            }
            string aHash = HashLevel(theLevelName);
            return aHash != null && mPeerCustomHashes.Contains(aHash);
        }

        /// <summary>Client: the local level name of the host's level (by name, or for a custom one by its hash), or null.</summary>
        public static string ResolveLevel(string theHostLevelName, string theCustomHash)
        {
            if (string.IsNullOrEmpty(theCustomHash))
            {
                return theHostLevelName;
            }
            return GetLocalCustomLevels().TryGetValue(theCustomHash, out string aName) ? aName : null;
        }
    }
}
