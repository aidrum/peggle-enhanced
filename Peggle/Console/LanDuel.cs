using System;
using System.Collections.Generic;
using System.IO;
using Sexy.Net;

namespace Sexy
{
    /// <summary>
    /// Port addition (LAN Duel, references/PeggleConsole/LAN_DUEL_PLAN.md): the flow of a duel over the LAN, around one
    /// LanDuelSession. The Multi Player page's LAN Duel opens LanDuelMenuDialog (Host / Join). The host waits in
    /// LanHostDialog; the guest picks a match in LanJoinDialog (or types an address). Once connected both are in the
    /// Duel Lobby (LanDuelLobby, the PS3's): the host sets the level (a Random one first; R1 re-rolls; DUEL OPTIONS'
    /// Choose Level opens the duel level select, its own unlocks, custom pack levels the guest lacks locked) and the
    /// Shot Clock (Off by default), sent as LOBBY; changing them unreadies both. Each player readies up (READY); when
    /// both are ready the host sends START and both go to the board.
    /// On the board both see the Duel's two-player character select, each moving only their own column (the host is
    /// player one); the other column follows CHAR messages. Every master is open to both (user, 2026-12-11). The board
    /// starts when both have pressed Done. A dropped link or a leave ends the duel everywhere: back to the Multi Player
    /// page with the reason.
    /// Called every update by ThunderballApp.UpdateFrames.
    /// </summary>
    public static partial class LanDuel
    {
        /// <summary>Host -> guest: the level to play (its name, and for a custom pack level the SHA-256 of its file).</summary>
        public const byte MSG_START = LanDuelSession.TYPE_GAME + 0;

        /// <summary>Either way: the sender's character (already resolved when Random) and whether it is final.</summary>
        public const byte MSG_CHAR = LanDuelSession.TYPE_GAME + 1;

        /// <summary>Host -> guest: the lobby's settings (level name, custom hash, whether it was a random pick, shot clock).</summary>
        public const byte MSG_LOBBY = LanDuelSession.TYPE_GAME + 2;

        /// <summary>Either way: the sender is ready (or not).</summary>
        public const byte MSG_READY = LanDuelSession.TYPE_GAME + 3;

        /// <summary>
        /// Host -> guest, before a LOBBY picking a custom level the guest lacks: the level's hash, name and thumbnail,
        /// for the lobby to show (user, 2026-12-11: only the thumbnail until the duel starts).
        /// </summary>
        public const byte MSG_LEVELINFO = LanDuelSession.TYPE_GAME + 8;

        /// <summary>
        /// Host -> guest, before START with such a level: the level itself, only what it uses (its level file,
        /// background, thumbnail and the art and effects it names; CustomLevelPacks.GetLevelFiles), loaded from memory
        /// for the session (CustomLevelPacks.AddTemporaryLevel; nothing written to disk).
        /// </summary>
        public const byte MSG_LEVELDATA = LanDuelSession.TYPE_GAME + 9;

        public enum Phase
        {
            None,

            /// <summary>Waiting for a guest, or connecting to a host.</summary>
            Connecting,

            /// <summary>Connected, in the Duel Lobby.</summary>
            Lobby,

            /// <summary>Both ready: the lobby's exit is playing before the board.</summary>
            Starting,

            /// <summary>On the board, picking characters.</summary>
            Characters,

            /// <summary>The duel is on.</summary>
            Playing,
        }

        public static Phase sPhase;

        /// <summary>The players' characters (host's first), -1 until known, and whether each is final.</summary>
        public static readonly int[] sPicks = { -1, -1 };

        public static readonly bool[] sPicksDone = new bool[2];

        /// <summary>The lobby: each player's ready state (host's first), and the duels won and points scored this session.</summary>
        public static readonly bool[] sReady = new bool[2];

        public static readonly int[] sWins = new int[2];

        public static readonly int[] sScores = new int[2];

        /// <summary>The lobby's level: this install's level name (null while unknown), and whether it was a random pick.</summary>
        public static string sLobbyLevel;

        public static bool sLobbyRandom;

        /// <summary>The guest is getting a custom level it lacks from the host.</summary>
        public static bool sLobbyTransferring;

        /// <summary>The shot clock in seconds, 0 off (the default; user, 2026-12-11).</summary>
        public static int sShotClock;

        /// <summary>The DUEL OPTIONS Shot Clock choices: Off, then the PS3's 5..30 seconds.</summary>
        public static readonly int[] SHOT_CLOCKS = { 0, 5, 10, 15, 20, 25, 30 };

        /// <summary>The lobby screen, while it is up.</summary>
        internal static LanDuelLobby sLobby;

        public static LanDuelSession Session => LanDuelSession.sCurrent;

        /// <summary>A LAN duel is connected (lobby, characters or the game).</summary>
        public static bool Active => Session != null && Session.mState == LanDuelSession.State.Connected;

        public static bool IsHost => Session != null && Session.mIsHost;

        /// <summary>This device's player: 0 for the host, 1 for the guest.</summary>
        public static int LocalSlot => IsHost ? 0 : 1;

        public static int RemoteSlot => 1 - LocalSlot;

        /// <summary>The players' names, host's first.</summary>
        public static string GetName(int theSlot)
        {
            LanDuelSession aSession = Session;
            if (aSession == null)
            {
                return "";
            }
            return theSlot == LocalSlot ? aSession.mLocalName : aSession.mPeerName;
        }

        private static ThunderballApp App => (ThunderballApp)GlobalStaticVars.gSexyAppBase;

        private static string LocalName => App.mPlayerInfo != null && App.mPlayerInfo.mName.Length != 0 ? App.mPlayerInfo.mName : SexyAppBase.Loc("Player");

        // ---- Starting ----

        /// <summary>The Multi Player page's LAN Duel.</summary>
        public static void ShowMenu()
        {
            App.DoConsoleSubOptions(new LanDuelMenuDialog());
        }

        public static void StartHosting()
        {
            End(null, false);
            LanDuelSession aSession = LanDuelSession.Host(LocalName);
            if (aSession.mState == LanDuelSession.State.Closed)
            {
                ShowMessage(SexyAppBase.Loc("LAN Duel"), aSession.mError);
                return;
            }
            LanDuelSession.sCurrent = aSession;
            // Straight into the lobby: the guest joins it there (the room stays open while the host is in it).
            sPhase = Phase.Connecting;
            OnConnected();
        }

        /// <summary>The guest is in the host's lobby (always true for the guest itself).</summary>
        public static bool GuestPresent => Active;

        /// <summary>The host's lobby has its guest (the host plays the PS3's join/leave on the change).</summary>
        private static bool sGuestIn;

        /// <summary>A LAN duel's screens are up (lobby, level select, characters or the game), with or without a guest.</summary>
        public static bool InDuel => Session != null && sPhase != Phase.None && sPhase != Phase.Connecting;

        /// <summary>The lobby's Room IP.</summary>
        public static string RoomAddress => Session?.RoomAddress ?? "?";

        public static void StartJoining(string theAddress, int thePort)
        {
            StartJoining(new List<string> { theAddress }, thePort);
        }

        /// <summary>Joins a match heard at several addresses, trying them best first.</summary>
        public static void StartJoining(List<string> theAddresses, int thePort)
        {
            End(null, false);
            LanDuelSession.sCurrent = LanDuelSession.Join(LocalName, theAddresses, thePort);
            sPhase = Phase.Connecting;
        }

        // ---- Every update ----

        public static void Update()
        {
            UpdateDebugAuto();
            // The game keeps running unfocused while a duel session is up (the other player doesn't wait).
            SexyAppBase.sKeepRunningInBackground = Session != null;
            LanDuelSession aSession = Session;
            if (aSession == null)
            {
                return;
            }
            // The host's room stays open while it's in the lobby: a guest leaving it frees the slot again.
            aSession.mKeepHosting = aSession.mIsHost && sPhase == Phase.Lobby;
            aSession.Update();
            CheckGuestLeft(aSession);
            if (aSession.mState == LanDuelSession.State.Closed)
            {
                if (sPhase != Phase.Connecting)
                {
                    ConsoleUISounds.Play("player_leaves_lobby");
                }
                End(aSession.mError, true);
                return;
            }
            if (aSession.mState != LanDuelSession.State.Connected)
            {
                return;
            }
            if (sPhase == Phase.Connecting)
            {
                OnConnected();
            }
            if (IsHost && !sGuestIn)
            {
                OnGuestJoined();
            }
            if ((sPhase == Phase.Characters || sPhase == Phase.Playing) && App.mBoard == null)
            {
                // The board was left (the pause menu's Exit Game): the duel is over. This player is on the way to the
                // menu already.
                aSession.Leave(GetName(LocalSlot) + " " + SexyAppBase.Loc("has left the game."));
                End(null, false);
                return;
            }
            UpdateDebugPlay();
            LanMessage aMessage;
            while (Session == aSession && (aMessage = aSession.Poll()) != null)
            {
                try
                {
                    Handle(aMessage);
                }
                catch (EndOfStreamException)
                {
                    Leave(SexyAppBase.Loc("The other player's game sent something this one doesn't understand."));
                }
            }
            if (Session == aSession)
            {
                CheckGuestLeft(aSession);
            }
        }

        /// <summary>
        /// Debug aid: SEXY_LAN_AUTO=host hosts as soon as the main menu is up with a player; =join (or join:address) joins
        /// 127.0.0.1 (or the address) a second later, trying again while nobody answers. For scripted two-window tests.
        /// </summary>
        private static string sDebugAuto = Environment.GetEnvironmentVariable("SEXY_LAN_AUTO");

        private static int sDebugAutoFrames;

        /// <summary>Debug aid: SEXY_LAN_PLAY=1 sets a 3 second shot clock (host), readies in the lobby and lets the
        /// timers pick and shoot; SEXY_LAN_SHOTS=dir saves a screenshot every 50 updates once the results are up.</summary>
        private static readonly bool sDebugPlay = Environment.GetEnvironmentVariable("SEXY_LAN_PLAY") == "1";
        private static readonly string sDebugShots = Environment.GetEnvironmentVariable("SEXY_LAN_SHOTS");
        private static int sDebugFrames;

        private static void UpdateDebugPlay()
        {
            if (!sDebugPlay) return;
            if (sDebugFrames++ == 0 && int.TryParse(Environment.GetEnvironmentVariable("SEXY_SPEED"), out int aSpeed))
                DebugScript.sSpeed = Math.Clamp(aSpeed, 1, 16);
            if (sPhase == Phase.Lobby && sDebugFrames % 100 == 0 && App.GetDialogCount() == 0)
            {
                if (IsHost && sShotClock != 3) SetShotClock(3);
                else if (!sReady[LocalSlot] && (IsHost || sLobbyLevel != null)) ToggleReady();
            }
            if (!string.IsNullOrEmpty(sDebugShots) && sDebugFrames % 25 == 0 && App.mBoard?.mEndLevelDialog?.mWidgetManager != null && App.mBoard.mEndLevelDialog.mVisible)
                DebugScript.RequestShot(Path.Combine(sDebugShots, sDebugFrames.ToString("D6") + ".png"));
        }

        private static void UpdateDebugAuto()
        {
            if (string.IsNullOrEmpty(sDebugAuto) || Session != null)
            {
                return;
            }
            ThunderballApp anApp = App;
            // Press Start for the title screen, as the Party aid does, so a scripted run reaches the menu by itself.
            if (anApp.mLoadingScreen is INavHandler aLoader)
            {
                aLoader.NavAction(NavAction.Start);
            }
            if (anApp.mMainMenu == null || anApp.mPlayerInfo == null || anApp.GetDialogCount() != 0 && anApp.GetDialog(DialogId.DIALOG_LAN_MESSAGE) == null)
            {
                return;
            }
            if (++sDebugAutoFrames < 60)
            {
                return;
            }
            sDebugAutoFrames = 0;
            anApp.KillDialog(DialogId.DIALOG_LAN_MESSAGE);
            if (sDebugAuto == "host")
            {
                sDebugAuto = null;
                StartHosting();
            }
            else if (sDebugAuto == "browse")
            {
                sDebugAuto = null;
                LanBrowserScreen.Show(false);
            }
            else if (sDebugAuto.StartsWith("join", StringComparison.Ordinal))
            {
                string anAddress = sDebugAuto.Length > 5 ? sDebugAuto.Substring(5) : "127.0.0.1";
                StartJoining(anAddress, LanHost.DebugPort);
            }
        }

        /// <summary>The host: a guest has joined the lobby (they get its level and settings).</summary>
        private static void OnGuestJoined()
        {
            sGuestIn = true;
            sDebugAuto = null;
            sWins[1] = sScores[1] = 0;
            ConsoleUISounds.Play("player_joins_lobby");
            // (The host may have readied up alone: it stays ready, and the guest is told after the lobby's settings,
            // which unready both.)
            bool aHostReady = sReady[0];
            if (sLobbyLevel == null)
            {
                HostRandomLevel();
            }
            else
            {
                SendLobby();
            }
            if (aHostReady)
            {
                sReady[0] = true;
                Session?.Send(MSG_READY, w => w.Write(true));
            }
        }

        /// <summary>The host: the guest left the lobby; its panel goes and the room is open again.</summary>
        private static void CheckGuestLeft(LanDuelSession theSession)
        {
            if (theSession.mGuestLeft == null)
            {
                return;
            }
            theSession.mGuestLeft = null;
            if (!sGuestIn)
            {
                return;
            }
            sGuestIn = false;
            // (Only the guest's ready goes: the host stays as it was, as in Peg Party.)
            sReady[1] = false;
            sWins[0] = sWins[1] = 0;
            sScores[0] = sScores[1] = 0;
            ConsoleUISounds.Play("player_leaves_lobby");
        }

        private static void OnConnected()
        {
            ThunderballApp anApp = App;
            sPhase = Phase.Lobby;
            sDebugAuto = null;
            ConsoleUISounds.Play("options_confirmed");
            anApp.KillDialog(DialogId.DIALOG_LAN_HOST);
            anApp.KillDialog(DialogId.DIALOG_LAN_JOIN);
            anApp.KillDialog(DialogId.DIALOG_LAN_ADDRESS);
            anApp.KillDialog(DialogId.DIALOG_LAN_MENU);
            anApp.KillDialog(DialogId.DIALOG_LAN_MESSAGE);
            anApp.mGameMode = GameMode.GAMEMODE_DUEL;
            sReady[0] = sReady[1] = false;
            sWins[0] = sWins[1] = 0;
            sScores[0] = sScores[1] = 0;
            sLobbyLevel = null;
            sLobbyRandom = false;
            sLobbyTransferring = false;
            sShotClock = 0;
            sGuestIn = false;
            if (IsHost)
            {
                // The PS3's lobby opens on a random level.
                HostRandomLevel();
                // Debug aid: SEXY_LAN_LEVEL=custom opens on the first custom pack level (to test sending packs).
                if (Environment.GetEnvironmentVariable("SEXY_LAN_LEVEL") == "custom")
                {
                    foreach (CustomLevelPacks.Pack aPack in CustomLevelPacks.GetPacks())
                    {
                        if (aPack.mStages.Count != 0 && aPack.mStages[0].mLevels.Count != 0)
                        {
                            sLobbyLevel = aPack.mStages[0].mLevels[0].mName;
                            sLobbyRandom = false;
                            SendLobby();
                            break;
                        }
                    }
                }
            }
            ShowLobby();
            if (!IsHost)
            {
                ConsoleUISounds.Play("player_joins_lobby");
            }
        }

        private static void Handle(LanMessage theMessage)
        {
            if (IsGameMessage(theMessage.mType))
            {
                // The board's (LanDuel.Game.cs), taken in order as it updates.
                sGameQueue.Enqueue(theMessage);
                return;
            }
            BinaryReader r = theMessage.Reader();
            switch (theMessage.mType)
            {
                case MSG_START:
                    if (!IsHost)
                    {
                        string aName = r.ReadString();
                        string aHash = r.ReadString();
                        GuestStart(aName, aHash);
                    }
                    break;
                case MSG_CHAR:
                    sPicks[RemoteSlot] = r.ReadInt32();
                    sPicksDone[RemoteSlot] = r.ReadBoolean();
                    break;
                case MSG_LOBBY:
                    if (!IsHost)
                    {
                        string aName = r.ReadString();
                        string aHash = r.ReadString();
                        sLobbyRandom = r.ReadBoolean();
                        sShotClock = r.ReadInt32();
                        sLobbyLevel = LanDuelSession.ResolveLevel(aName, aHash);
                        sLobbyTransferring = sLobbyLevel == null;
                        sLobbyPendingName = aName;
                        sLobbyPendingHash = aHash;
                        // The host changed the settings: both unready (the PS3's "Host Resetting ready!").
                        sReady[0] = sReady[1] = false;
                    }
                    break;
                case MSG_READY:
                    sReady[RemoteSlot] = r.ReadBoolean();
                    TryStart();
                    break;
                case MSG_LEVELINFO:
                    if (!IsHost)
                    {
                        GuestLevelInfo(r);
                    }
                    break;
                case MSG_LEVELDATA:
                    if (!IsHost)
                    {
                        GuestLevelData(r);
                    }
                    break;
            }
        }

        // ---- The lobby ----

        /// <summary>Shows the Duel Lobby (from the menu, the level select or the board), in place of the other screens.</summary>
        public static void ShowLobby()
        {
            ThunderballApp anApp = App;
            sPhase = Phase.Lobby;
            if (sReady[LocalSlot])
            {
                // (The other player may be back already, and ready: only this one's state resets.)
                sReady[LocalSlot] = false;
                Session?.Send(MSG_READY, w => w.Write(false));
            }
            ResetGame();
            anApp.KillDialog(DialogId.DIALOG_LAN_OPTIONS);
            anApp.KillDialog(DialogId.DIALOG_END_LEVEL);
            anApp.CleanupScreens(true, true);
            RemoveLobby();
            sLobby = new LanDuelLobby();
            sLobby.Resize(0, 0, anApp.mWidth, anApp.mHeight);
            anApp.mWidgetManager.AddWidget(sLobby);
            anApp.mWidgetManager.SetFocus(sLobby);
            anApp.BringDialogsToFront();
            if (!anApp.mMenuMusicPlaying)
            {
                anApp.PlayMenuMusic();
            }
        }

        /// <summary>Takes the lobby screen away (ThunderballApp.CleanupScreens, as another screen comes up).</summary>
        public static void RemoveLobby()
        {
            LanDuelLobby aLobby = sLobby;
            sLobby = null;
            if (aLobby != null)
            {
                GlobalStaticVars.gSexyAppBase.mWidgetManager.RemoveWidget(aLobby);
                aLobby.Dispose();
            }
        }

        /// <summary>The lobby's level, or null while the guest doesn't know (or have) it yet.</summary>
        public static LevelInfo GetLobbyLevel()
        {
            return sLobbyLevel != null ? App.mStageMgr.GetLevelInfoByName(sLobbyLevel) : null;
        }

        public static string ShotClockText(int theSeconds)
        {
            return theSeconds <= 0 ? SexyAppBase.Loc("Off") : theSeconds + " " + SexyAppBase.Loc("seconds");
        }

        /// <summary>Cross/A in the lobby: ready, or not.</summary>
        /// <summary>The host's Kick Player from the lobby (theName: the guest the popup was for); a ban also turns
        /// their address away.</summary>
        public static void Kick(string theName, bool theBan)
        {
            LanDuelSession aSession = Session;
            if (!IsHost || sPhase != Phase.Lobby || !GuestPresent || aSession.mPeerName != theName)
            {
                return;
            }
            aSession.Kick(theBan);
            CheckGuestLeft(aSession);
        }

        public static void ToggleReady()
        {
            // The host may ready up alone, as in Peg Party: nothing starts until a guest has joined and readied too.
            bool aHostAlone = IsHost && Session != null && Session.mState == LanDuelSession.State.Hosting;
            if (!(Active || aHostAlone) || sPhase != Phase.Lobby || (!IsHost && sLobbyLevel == null && !HasLobbyLevelInfo))
            {
                return;
            }
            bool aReady = !sReady[LocalSlot];
            sReady[LocalSlot] = aReady;
            // SOUND_PLAYER_READY (options_confirmed).
            ConsoleUISounds.Play(aReady ? "options_confirmed" : "options_cancelled");
            Session.Send(MSG_READY, w => w.Write(aReady));
            TryStart();
        }

        /// <summary>The host: both ready, so the duel starts (START, then the board).</summary>
        private static void TryStart()
        {
            if (!IsHost || sPhase != Phase.Lobby || !sReady[0] || !sReady[1])
            {
                return;
            }
            LevelInfo aLevel = GetLobbyLevel();
            if (aLevel == null)
            {
                return;
            }
            ThunderballApp anApp = App;
            if (!Session.IsLevelShared(aLevel.mName))
            {
                SendLevelData(aLevel);
            }
            string aHash = CustomLevelPacks.GetLevel(aLevel.mName) != null ? LanDuelSession.HashLevel(aLevel.mName) : "";
            Session.Send(MSG_START, w =>
            {
                w.Write(aLevel.mName);
                w.Write(aHash ?? "");
            });
            BeginLevel(aLevel);
        }

        /// <summary>The level both will play, once the lobby's exit is over (LobbyExitDone).</summary>
        private static LevelInfo sStartLevel;

        /// <summary>START (sent or received): the lobby plays its exit, then the board comes up.</summary>
        private static void BeginLevel(LevelInfo theLevel)
        {
            sStartLevel = theLevel;
            sPhase = Phase.Starting;
            if (sLobby != null)
            {
                App.KillDialog(DialogId.DIALOG_LAN_OPTIONS);
                App.KillDialog(DialogId.DIALOG_LAN_MESSAGE);
                sLobby.BeginExit();
            }
            else
            {
                LobbyExitDone();
            }
        }

        /// <summary>The lobby's exit is over: the board, with the level, for the character select.</summary>
        public static void LobbyExitDone()
        {
            LevelInfo aLevel = sStartLevel;
            sStartLevel = null;
            if (aLevel == null || sPhase != Phase.Starting)
            {
                return;
            }
            ThunderballApp anApp = App;
            anApp.mGameMode = GameMode.GAMEMODE_DUEL;
            anApp.mCurStage = aLevel.mStage;
            anApp.mCurLevel = aLevel.mLevel;
            anApp.SetLevelPack(StageMgr.GetLevelPackForStage(aLevel.mStage));
            BeginCharacters();
            anApp.ShowBoard(false, true, false, false);
        }

        /// <summary>The host changed the level or the shot clock: tell the guest, and both unready.</summary>
        private static void SendLobby()
        {
            sReady[0] = sReady[1] = false;
            LevelInfo aLevel = GetLobbyLevel();
            if (aLevel != null && !Session.IsLevelShared(aLevel.mName))
            {
                SendLevelInfo(aLevel);
            }
            string aName = aLevel?.mName ?? "";
            string aHash = aLevel != null && CustomLevelPacks.GetLevel(aLevel.mName) != null ? LanDuelSession.HashLevel(aLevel.mName) : "";
            Session?.SetBeaconLevel(aName, aLevel != null && CustomLevelPacks.GetLevel(aLevel.mName) != null);
            Session?.Send(MSG_LOBBY, w =>
            {
                w.Write(aName);
                w.Write(aHash ?? "");
                w.Write(sLobbyRandom);
                w.Write(sShotClock);
            });
        }

        /// <summary>The host's R1 (and DUEL OPTIONS' Random Level): a random level the guest can play too.</summary>
        public static void HostRandomLevel()
        {
            if (!IsHost || !InDuel)
            {
                return;
            }
            ThunderballApp anApp = App;
            for (int aTry = 0; aTry < 50; aTry++)
            {
                int aStage = -1;
                int aLevel = -1;
                anApp.mStageMgr.GetRandomLevel(anApp.mPlayerInfo, ref aStage, ref aLevel, true, 0, true, false, true);
                LevelInfo anInfo = aStage >= 0 ? anApp.mStageMgr.GetStageInfo(aStage)?.GetLevelInfo(aLevel) : null;
                if (anInfo != null && anInfo.mName != sLobbyLevel)
                {
                    if (sLobbyLevel != null)
                    {
                        ConsoleUISounds.Play("level_change_button");
                    }
                    sLobbyLevel = anInfo.mName;
                    sLobbyRandom = true;
                    SendLobby();
                    return;
                }
            }
        }

        /// <summary>The host picked a level on the level select (Choose Level): back to the lobby with it.</summary>
        private static void HostSetLevel(LevelInfo theLevel)
        {
            if (theLevel.mName != sLobbyLevel)
            {
                ConsoleUISounds.Play("level_change_button");
            }
            sLobbyLevel = theLevel.mName;
            sLobbyRandom = false;
            SendLobby();
            EndChooseLevel();
        }

        /// <summary>The level select's Play or Back: it fades out, straight back to the lobby (user, 2026-12-11).</summary>
        public static void EndChooseLevel()
        {
            sLobby?.EndChoose();
        }

        /// <summary>The level select is up over the lobby's curtains (Choose Level).</summary>
        public static bool ChoosingLevel => sLobby != null && sLobby.Choosing;

        /// <summary>The host's shot clock, sent to the guest (theSound: SOUND_NEW_SHOTCLOCK; the options' slider plays its
        /// own as it moves).</summary>
        public static void SetShotClock(int theSeconds, bool theSound = true)
        {
            if (IsHost && theSeconds != sShotClock)
            {
                sShotClock = theSeconds;
                if (theSound) ConsoleUISounds.Play("shot_clock_change");
                SendLobby();
            }
        }

        /// <summary>Triangle/Y: the host's DUEL OPTIONS; the guest is told only the host can change them.</summary>
        public static void ShowOptions()
        {
            if (!IsHost)
            {
                ShowMessage(SexyAppBase.Loc("DUEL OPTIONS"), SexyAppBase.Loc("Only Player 1 of this Duel match can change settings."));
                return;
            }
            App.DoConsoleSubOptions(new LanDuelOptionsDialog());
        }

        /// <summary>
        /// DUEL OPTIONS' Choose Level: the options close and the duel level select fades in over the lobby's curtains
        /// (LanDuelLobby.BeginChoose); its Play and Back fade straight back to the lobby, without the options.
        /// </summary>
        public static void ChooseLevel()
        {
            ThunderballApp anApp = App;
            anApp.KillDialog(DialogId.DIALOG_LAN_OPTIONS);
            anApp.KillDialog(DialogId.DIALOG_CONSOLE_HELP_OPTIONS);
            anApp.mGameMode = GameMode.GAMEMODE_DUEL;
            sLobby?.BeginChoose();
        }

        // ---- The level ----

        /// <summary>The host's level select: whether the guest can play this level (custom pack levels must be shared).</summary>
        public static bool CanHostPick(StageMgr theStageMgr, int theStage, int theLevel)
        {
            if (!IsHost || !InDuel)
            {
                return true;
            }
            // Every level: a custom one the guest lacks is sent to it (MSG_PACK).
            return true;
        }

        /// <summary>
        /// The level select's Play (mCurStage/mCurLevel). In a LAN duel it isn't played yet: it becomes the lobby's
        /// level, back in the lobby (a custom level the guest lacks, picked at random, buzzes). False: the caller doesn't
        /// start the level.
        /// </summary>
        public static bool HostPlay()
        {
            if (!IsHost || !InDuel)
            {
                return true;
            }
            ThunderballApp anApp = App;
            LevelInfo aLevel = anApp.mStageMgr.GetStageInfo(anApp.mCurStage)?.GetLevelInfo(anApp.mCurLevel);
            if (aLevel == null)
            {
                anApp.PlaySample(Res.SOUND_PENALTY);
                return false;
            }
            HostSetLevel(aLevel);
            return false;
        }

        private static void GuestStart(string theName, string theHash)
        {
            ThunderballApp anApp = App;
            string aLocal = LanDuelSession.ResolveLevel(theName, theHash);
            LevelInfo aLevel = aLocal != null ? anApp.mStageMgr.GetLevelInfoByName(aLocal) : null;
            if (aLevel == null)
            {
                Leave(SexyAppBase.Loc("The guest doesn't have the level the host picked."));
                return;
            }
            BeginLevel(aLevel);
        }

        private static void BeginCharacters()
        {
            ResetGame();
            sPhase = Phase.Characters;
            sPicks[0] = sPicks[1] = -1;
            sPicksDone[0] = sPicksDone[1] = false;
        }

        // ---- Characters (CharacterDialog's LAN mode) ----

        /// <summary>The board's character select is a LAN one (each player moves only their own column).</summary>
        public static bool InCharacterSelect => Active && sPhase == Phase.Characters;

        /// <summary>The local player's pick changed (theDone: final), for the other side to show.</summary>
        public static void SendPick(int theCharacter, bool theDone)
        {
            sPicks[LocalSlot] = theCharacter;
            sPicksDone[LocalSlot] = theDone;
            Session?.Send(MSG_CHAR, w =>
            {
                w.Write(theCharacter);
                w.Write(theDone);
            });
        }

        public static bool BothPicked => sPicksDone[0] && sPicksDone[1] && sPicks[0] >= 0 && sPicks[1] >= 0;

        /// <summary>The characters are set: the duel is on.</summary>
        public static void BeginPlaying()
        {
            sPhase = Phase.Playing;
        }

        // ---- Ending ----

        /// <summary>This player leaves: the other is told why (theReason, or that they left).</summary>
        public static void Leave(string theReason = null)
        {
            LanDuelSession aSession = Session;
            if (aSession == null)
            {
                return;
            }
            aSession.Leave(theReason ?? (GetName(LocalSlot) + " " + SexyAppBase.Loc("has left the game.")));
            End(null, true);
        }

        /// <summary>
        /// Ends the session (theError: why, shown to this player, or null). theReturn: back to the Multi Player page
        /// when a LAN screen (level select, board) is up.
        /// </summary>
        public static void End(string theError, bool theReturn)
        {
            LanDuelSession aSession = Session;
            LanDuelSession.sCurrent = null;
            Phase aPhase = sPhase;
            sPhase = Phase.None;
            sGuestIn = false;
            aSession?.Dispose();
            RemoveSentPacks();
            if (!theReturn)
            {
                return;
            }
            ThunderballApp anApp = App;
            anApp.KillDialog(DialogId.DIALOG_LAN_HOST);
            anApp.KillDialog(DialogId.DIALOG_LAN_JOIN);
            anApp.KillDialog(DialogId.DIALOG_LAN_ADDRESS);
            anApp.KillDialog(DialogId.DIALOG_LAN_OPTIONS);
            if (aPhase == Phase.Lobby || aPhase == Phase.Starting || aPhase == Phase.Characters || aPhase == Phase.Playing || anApp.mLevelScreen != null || sLobby != null)
            {
                anApp.KillDialog(DialogId.DIALOG_CHARACTER);
                anApp.KillDialog(DialogId.DIALOG_OPTIONS);
#if PEGGLE_CONSOLE
                MainMenu.sConsoleReturnPage = MainMenu.CONSOLE_PAGE_MULTI;
                MainMenu.sConsoleReturnButton = MainMenu.MAINMENU_LAN_DUEL;
#endif
                if (anApp.mBoard != null)
                {
                    // Not a game to resume later.
                    anApp.mBoard.mSaveGameOnRemove = false;
                }
                RemoveLobby();
                anApp.DoToMenu();
            }
            if (!string.IsNullOrEmpty(theError))
            {
                ShowMessage(SexyAppBase.Loc("LAN Duel"), theError);
            }
        }

        public static void ShowMessage(string theHeader, string theText)
        {
            ThunderballApp anApp = App;
            anApp.KillDialog(DialogId.DIALOG_LAN_MESSAGE);
            anApp.DoDialogScroll(DialogId.DIALOG_LAN_MESSAGE, true, theHeader, theText, SexyAppBase.Loc("OK"), (int)Dialog.DialogButtons.BUTTONS_FOOTER);
        }
    }

    /// <summary>A line (or a few) of text in a console list dialog; theText is asked for every draw, so it can change.</summary>
    internal sealed class ConsoleTextRow : Widget
    {
        private readonly Func<string> mText;

        public ConsoleTextRow(Func<string> theText, int theHeight)
        {
            mText = theText;
            mHeight = theHeight;
            mMouseVisible = false;
            mNavIgnore = true;
        }

        public override void Update()
        {
            base.Update();
            MarkDirty();
        }

#if !PEGGLE_CONSOLE
        /// <summary>Off Console the dialogs' own body font (the iPhone's 16 outline is too big for the text).</summary>
        private static Font RowFont => Res.FONT_PLAINOUTLINE;
#else
        private static Font RowFont => Res.FONT_OVERLOAD16OUTLINE;
#endif

        /// <summary>The row grows to the wrapped text (on Console too: Peg Party's four lines didn't fit its 0x46).</summary>
        public override void Resize(int theX, int theY, int theWidth, int theHeight)
        {
            if (theWidth > 0)
            {
                Graphics aMeasure = Graphics.GetNew();
                aMeasure.SetFont(RowFont);
                theHeight = Math.Max(theHeight, aMeasure.GetWordWrappedHeight(theWidth, mText() ?? "") + 6);
                aMeasure.PrepareForReuse();
                mHeight = theHeight;
            }
            base.Resize(theX, theY, theWidth, theHeight);
        }

        public override void Draw(Graphics g)
        {
            string aText = mText() ?? "";
            g.SetFont(RowFont);
            g.SetColor(SexyUtil.MakeColor(0xffffff));
            int aWidth = 0;
            int aTextHeight = g.GetWordWrappedHeight(mWidth, aText);
            g.WriteWordWrapped(new TRect(0, Math.Max(0, (mHeight - aTextHeight) / 2), mWidth, mHeight), aText, -1, 0, ref aWidth, -1);
        }
    }

    /// <summary>LAN Duel: Host a Match, Join a Match, Back.</summary>
    internal sealed class LanDuelMenuDialog : LanListDialog
    {
        private const int ID_HOST = 0;
        private const int ID_JOIN = 1;
        private const int ID_BACK = 2;

        public LanDuelMenuDialog() : base(DialogId.DIALOG_LAN_MENU, "LAN Duel")
        {
            AddRow(new ConsoleTextRow(() => SexyAppBase.Loc("Duel a friend on the same network. Both players need the same version of Peggle Enhanced."), 0x46));
            AddRow(LanUi.Button(ID_HOST, this, "Host a Match"));
            AddRow(LanUi.Button(ID_JOIN, this, "Join a Match"));
            AddRow(LanUi.Button(ID_BACK, this, "Back"));
        }

        public override void ButtonDepress(int theId)
        {
            if (IsScrolling())
            {
                return;
            }
            switch (theId)
            {
                case ID_HOST:
                    LanDuel.StartHosting();
                    break;
                case ID_JOIN:
                    LanBrowserScreen.Show(false);
                    break;
                case ID_BACK:
                    Close();
                    break;
            }
        }
    }

    /// <summary>
    /// The host's DUEL OPTIONS, laid out as Peg Party's (user, 2026-12-27): the level selector (the lobby level's
    /// thumbnail; pressed, the duel level select), the clock slider (Off, 5..30 seconds; labelled as Peg Party's) and Done. Random
    /// Level is the lobby's own button.
    /// </summary>
    internal sealed class LanDuelOptionsDialog : LanListDialog, SliderListener
    {
        private const int ID_LEVEL = 0;
        private const int ID_CLOCK = 2;
        private const int ID_DONE = 3;

        private readonly Slider mClock;
        private bool mSetting;
        private int mDraftClock = LanDuel.sShotClock;

        private static int Steps => LanDuel.SHOT_CLOCKS.Length - 1;

        public LanDuelOptionsDialog() : base(DialogId.DIALOG_LAN_OPTIONS, "DUEL OPTIONS")
        {
            AddRow(new LanLevelOption(this, LanDuel.GetLobbyLevel));
            mClock = AddRow(LanUi.Slider(ID_CLOCK, this, Steps));
            AddRow(LanUi.OptionsDone(ID_DONE, this, "Done"));
            mSetting = true;
            mClock.SetValue(Math.Max(0, Array.IndexOf(LanDuel.SHOT_CLOCKS, LanDuel.sShotClock)) / (double)Steps);
            mSetting = false;
            UpdateClockLabel();
        }

        private void UpdateClockLabel()
        {
            LanUi.SetSliderLabel(mClock, LanUi.ClockSliderLabel(mDraftClock));
        }

        public void SliderVal(int theId, double theVal)
        {
            if (mSetting || theId != ID_CLOCK) return;
            mSetting = true;
            int anIndex = Math.Clamp((int)Math.Round(theVal * Steps), 0, Steps);
            int aClock = LanDuel.SHOT_CLOCKS[anIndex];
            if (aClock != mDraftClock) ConsoleUISounds.Play("shot_clock_change");
            mDraftClock = aClock;
            mClock.SetValue(anIndex / (double)Steps);
            UpdateClockLabel();
            mSetting = false;
        }

        /// <summary>The slider's pick goes to the guest as the dialog closes, as Peg Party's options do.</summary>
        private void Apply()
        {
            LanDuel.SetShotClock(mDraftClock, false);
        }

        public override void ButtonDepress(int theId)
        {
            if (IsScrolling())
            {
                return;
            }
            switch (theId)
            {
                case ID_LEVEL:
                    Apply();
                    LanDuel.ChooseLevel();
                    break;
                case ID_DONE:
                    Apply();
                    Close();
                    break;
            }
        }
    }
}
