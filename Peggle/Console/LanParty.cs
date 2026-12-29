using System;
using System.Collections.Generic;
using System.IO;
using Sexy.Net;

namespace Sexy
{
    /// <summary>LAN adaptation of PS3 PeggleParty: independent boards, simultaneous shots, fixed rounds,
    /// no free balls, a result/continue barrier after every shot. Each device owns its own physics.
    /// The host supplies the initial board so peg placement is identical even across CPU architectures.</summary>
    public static partial class LanParty
    {
        private const byte LOBBY = 16, READY = 17, START = 18, PICK = 19, INITIAL = 20,
            SCORE = 21, RESULTS = 22, CONTINUE = 23, NEXT = 24, RETURN = 25, LEVELDATA = 26, PREPARED = 27, STATUS = 28;
        public enum Phase { None, Connecting, Lobby, Starting, Characters, Playing, Results }
        public static Phase sPhase;
        public static LanPartySession Session { get; private set; }
        public static bool Active => Session != null && Session.Connected;
        public static bool IsHost => Session != null && Session.IsHost;
        public static int LocalSlot => Math.Max(0, Session?.LocalSlot ?? 0);
        public static bool OnBoard => Active && sPhase >= Phase.Characters;
        public static bool Playing => OnBoard && sPhase != Phase.Characters;
        public static readonly bool[] sReady = new bool[4];
        public static readonly int[] sWins = new int[4], sScores = new int[4], sPicks = { -1, -1, -1, -1 };
        /// <summary>PegglePartyLobbyPlayer's four tabs (0x3cb704, 0x1e237c): each player's 1st..4th place finishes this
        /// session, and the latest (it pulses). Kept per slot; a slot's record clears when its player changes.</summary>
        public static readonly int[,] sPlacings = new int[4, 4];
        public static readonly int[] sLastPlace = { -1, -1, -1, -1 };
        private static readonly string[] sPlacingNames = new string[4];
        public static readonly int[] sRoundScores = new int[4], sOrange = new int[4];
        public static readonly bool[] sFinished = new bool[4];
        private static readonly bool[] sPrepared = new bool[4], sReported = new bool[4], sContinued = new bool[4];
        private static readonly byte[][] sBoards = new byte[4][];
        private static readonly int[] sDisplayScores = new int[4], sDisplayOrange = { 25, 25, 25, 25 };
        private static readonly byte[][] sPodHits = new byte[4][];
        private static readonly int[] sPodPower = new int[4], sPodPowerCount = new int[4];
        public static readonly int[] SHOT_CLOCKS = { 5, 10, 15, 20, 25, 30 };
        public static int sShotClock = 15, sRounds = 10, sRound;
        public static bool sRandomCharacters;
        public static string sLobbyLevel;
        public static bool sLobbyRandom;
        public static bool sLobbyTransferring => false;
        public static bool HasLobbyLevelInfo => sPendingName != null;
        public static string LobbyInfoName => sPendingName;
        internal static LanPartyLobby sLobby;
        private static string sPendingName, sPendingHash;
        private static int sRevision, sRosterRevision = -1, sRosterCount, sLastClockSecond = -1;
        private static long sCountdown, sAimStart, sLastStatus;
        private static bool sInitialized, sAtFirst, sApplying, sWaiting, sEnding, sFinal;
        private static int sGate;
        private static uint[] sOwnRand;
        private static int sOwnRandIndex;
        private static byte[] sInitial;
        private static Image sInfoThumb;
        private static string sInfoThumbPath;
        private static ThunderballApp App => (ThunderballApp)GlobalStaticVars.gSexyAppBase;
        public static string GetName(int slot) => Session?.Names[slot] ?? SexyAppBase.Loc("Waiting for players...");
        public static bool Occupied(int slot) => Session?.Names[slot] != null;
        public static string ShotClockText(int seconds) => LanDuel.ShotClockText(seconds);
        public static int Countdown => sCountdown == 0 ? 0 : Math.Max(0, (int)((sCountdown - Environment.TickCount64 + 999) / 1000));
        public static bool ChoosingLevel => sLobby != null && sLobby.Choosing;
        public static Image GetLobbyInfoThumbnail(int width, int height)
        {
            if (sInfoThumbPath == null) return null;
            return sInfoThumb ??= SexyUtil.LoadSizedImage(sInfoThumbPath, width, height);
        }
        public static LevelInfo GetLobbyLevel() => sLobbyLevel == null ? null : App.mStageMgr.GetLevelInfoByName(sLobbyLevel);

        public static void ShowMenu() => App.DoConsoleSubOptions(new LanPartyMenuDialog());
        /// <summary>The lobby's Room IP.</summary>
        public static string RoomAddress => Session?.RoomAddress ?? "?";
        public static void StartHosting()
        {
            End(null, false);
            LanDuel.End(null, false);
            Session = LanPartySession.Host(App.mPlayerInfo?.mName ?? SexyAppBase.Loc("Player"));
            sPhase = Phase.Connecting;
            sRosterRevision = -1;
            // (The host goes straight into the lobby; others join it there while it's Accepting.)
        }
        public static void StartJoining(List<string> addresses, int port)
        {
            End(null, false);
            LanDuel.End(null, false);
            Session = LanPartySession.Join(App.mPlayerInfo?.mName ?? SexyAppBase.Loc("Player"), addresses, port);
            sPhase = Phase.Connecting;
            sRosterRevision = -1;
        }
        public static void StartJoining(string address, int port) => StartJoining(new List<string> { address }, port);

        private static bool Everyone(bool[] flags)
        {
            if (!Active || Session.Count < 2) return false;
            for (int i = 0; i < 4; i++) if (Occupied(i) && !flags[i]) return false;
            return true;
        }
        private static void Clear(bool[] flags) => Array.Clear(flags, 0, flags.Length);
        private static void CloseDialogs()
        {
            foreach (int id in new[] { DialogId.DIALOG_LAN_MENU, DialogId.DIALOG_LAN_HOST, DialogId.DIALOG_LAN_JOIN,
                DialogId.DIALOG_LAN_ADDRESS, DialogId.DIALOG_LAN_OPTIONS, DialogId.DIALOG_LAN_MESSAGE,
                DialogId.DIALOG_PARTY_RESULTS }) App.KillDialog(id);
        }
        private static void CloseBoardOptions()
        {
            foreach (int id in new[] { DialogId.DIALOG_OPTIONS, DialogId.DIALOG_CONSOLE_HELP_OPTIONS,
                DialogId.DIALOG_CONSOLE_SOUND_OPTIONS, DialogId.DIALOG_CONSOLE_COLOR_OPTIONS }) App.KillDialog(id);
        }

        /// <summary>Debug aid: SEXY_PARTY_AUTO=host hosts once the main menu is up; =join (or join:address) joins
        /// 127.0.0.1 (or the address), retrying while nobody answers. For scripted multi-window tests.</summary>
        private static string sDebugAuto = Environment.GetEnvironmentVariable("SEXY_PARTY_AUTO");
        private static int sDebugAutoFrames;
        private static void UpdateDebugAuto()
        {
            if (string.IsNullOrEmpty(sDebugAuto) || Session != null && sPhase != Phase.None) return;
            // SEXY_SPEED=n: n updates a frame once loading is over (it would starve the loading thread before that).
            if (App.mLoadingThreadCompleted && int.TryParse(Environment.GetEnvironmentVariable("SEXY_SPEED"), out int speed))
                DebugScript.sSpeed = Math.Clamp(speed, 1, 16);
            if (App.mLoadingScreen is INavHandler loader) loader.NavAction(NavAction.Start);
            if (App.mMainMenu == null || App.mPlayerInfo == null ||
                App.GetDialogCount() != 0 && App.GetDialog(DialogId.DIALOG_LAN_MESSAGE) == null) return;
            if (++sDebugAutoFrames < 60) return;
            sDebugAutoFrames = 0;
            App.KillDialog(DialogId.DIALOG_LAN_MESSAGE);
            if (sDebugAuto == "host") { sDebugAuto = null; StartHosting(); }
            // =browse: Join a Match's list (the debug script picks from it).
            else if (sDebugAuto == "browse") { sDebugAuto = null; LanBrowserScreen.Show(true); }
            else if (sDebugAuto.StartsWith("join", StringComparison.Ordinal))
                StartJoining(sDebugAuto.Length > 5 ? sDebugAuto.Substring(5) : "127.0.0.1", LanHost.DebugPort);
        }

        /// <summary>Debug aid: SEXY_PARTY_PLAY=1 readies in the lobby, picks random masters and continues results by
        /// itself (the shot clock fires the shots); SEXY_PARTY_SHOTS=dir saves a screenshot every 50 updates of a match.</summary>
        private static readonly bool sDebugPlay = Environment.GetEnvironmentVariable("SEXY_PARTY_PLAY") == "1";
        private static readonly string sDebugShots = Environment.GetEnvironmentVariable("SEXY_PARTY_SHOTS");
        private static int sDebugFrame, sDebugPhaseFrames;
        private static Phase sDebugPhase;
        private static void UpdateDebugPlay()
        {
            sDebugFrame++;
            if (sDebugPhase != sPhase) { sDebugPhase = sPhase; sDebugPhaseFrames = 0; }
            sDebugPhaseFrames++;
            if (!string.IsNullOrEmpty(sDebugShots) && sPhase >= Phase.Lobby && sDebugFrame % (sPhase == Phase.Results ? 15 : 50) == 0)
                DebugScript.RequestShot(Path.Combine(sDebugShots, sDebugFrame.ToString("D5") + "_" + sPhase + ".png"));
            if (!sDebugPlay) return;
            if (sPhase == Phase.Lobby && sDebugPhaseFrames > 400 && !sReady[LocalSlot] && App.GetDialogCount() == 0 && sDebugPhaseFrames % 100 == 0)
                ToggleReady();
            // (The final's Winner screen is left to its own 30-second exit; SEXY_PARTY_FINALREADY=1 has the guests ready.)
            if (sPhase == Phase.Results && sFinal && sWinnerScreen && !IsHost && sDebugFinalReady) Continue();
            if (sPhase == Phase.Results && !sFinal && sDebugPhaseFrames >= 400 && sDebugPhaseFrames % 50 == 0) Continue();
            // SEXY_PARTY_VIEW=1: holds the board viewer open every other 3 seconds of play.
            if (sDebugView) sViewKey = sPhase == Phase.Playing && sDebugPhaseFrames / 300 % 2 == 1;
        }
        private static readonly bool sDebugFinalReady = Environment.GetEnvironmentVariable("SEXY_PARTY_FINALREADY") == "1";
        private static readonly bool sDebugView = Environment.GetEnvironmentVariable("SEXY_PARTY_VIEW") == "1";

        public static void Update()
        {
            if (Session == null) UpdateDebugAuto();
            else UpdateDebugPlay();
            var session = Session;
            if (session == null) return;
            session.Update();
            if (session.Closed) { End(session.Error, true); return; }
            if (!session.Connected) return;
            if (sPhase == Phase.Connecting)
            {
                CloseDialogs();
                Array.Clear(sScores, 0, 4); Array.Clear(sWins, 0, 4);
                Array.Clear(sPlacings, 0, 16); Array.Fill(sLastPlace, -1); Array.Clear(sPlacingNames, 0, 4);
                sLobbyLevel = null; sPendingName = sPendingHash = null;
                sRounds = sDebugPlay ? 2 : 10; sShotClock = sDebugPlay ? 5 : 15; sRandomCharacters = sDebugPlay && IsHost;
                ShowLobby();
                sRosterCount = session.Count;
                ConsoleUISounds.Play("options_confirmed");
                if (IsHost) HostRandomLevel();
                // Debug aid: SEXY_LAN_LEVEL=custom hosts on the first custom pack level (to test sending packs).
                if (IsHost && Environment.GetEnvironmentVariable("SEXY_LAN_LEVEL") == "custom")
                    foreach (CustomLevelPacks.Pack pack in CustomLevelPacks.GetPacks())
                        if (pack.mStages.Count != 0 && pack.mStages[0].mLevels.Count != 0)
                        { sLobbyLevel = pack.mStages[0].mLevels[0].mName; sLobbyRandom = false; SendLobby(); break; }
            }
            // Mid-match, a guest leaving doesn't end the party (PS3: "<name> has left the game." and the sound
            // "player leaving"): their pod goes, the round's barriers skip them. With nobody left to play, it ends.
            if (sRosterRevision != session.Revision && sPhase > Phase.Lobby)
            {
                sRosterRevision = session.Revision;
                for (int i = 0; i < 4; i++)
                {
                    if (sMatchNames[i] == null || session.Names[i] != null) continue;
                    PostNotice(sMatchNames[i] + " " + SexyAppBase.Loc("has left the game."));
                    sMatchNames[i] = null;
                    if (sMirrors[i] != null) sMirrors[i] = null;
                    sMirrorQueues[i].Clear();
                }
                ConsoleUISounds.Play("player_leaves_lobby");
                if (session.Count < 2) { End(SexyAppBase.Loc("Everyone else has left the game."), true); return; }
            }
            if (sRosterRevision != session.Revision && sPhase == Phase.Lobby)
            {
                sRosterRevision = session.Revision;
                for (int i = 0; i < 4; i++)
                {
                    if (sPlacingNames[i] == session.Names[i]) continue;
                    sPlacingNames[i] = session.Names[i]; sLastPlace[i] = -1;
                    for (int k = 0; k < 4; k++) sPlacings[i, k] = 0;
                }
                if (session.Count != sRosterCount)
                    ConsoleUISounds.Play(session.Count > sRosterCount ? "player_joins_lobby" : "player_leaves_lobby");
                sRosterCount = session.Count;
                if (IsHost) SendLobby();
            }
            LanPartySession.Packet packet;
            while (Session == session && (packet = session.Poll()) != null)
            {
                try { Handle(packet.Slot, packet.Message); }
                catch (Exception e) when (e is IOException || e is ArgumentException || e is InvalidDataException)
                { End(SexyAppBase.Loc("The other player's game sent an invalid message."), true); }
            }
            if (Session != session) return;
            if (OnBoard && App.mBoard == null) { End(null, false); return; }
            if (OnBoard) { UpdateCamera(); UpdatePods(); UpdateResultsPresentation(); UpdateViewer(); }
            // Extreme Fever's Ode to Joy played out (song 0, once): the menu theme, which the final's results then
            // leave playing (PlayMenuMusic only starts it when it isn't; it cuts into the Ode: tester, 2026-12-26).
            // (Only once it has been heard playing: it can take a moment to start, as the openings', UpdateOpeningMusic.)
            if (OnBoard && App.mCurMusic == 0)
            {
                if (App.mMusicInterface.IsPlaying(0)) sOdeStarted = true;
                else if (sOdeStarted) { sOdeStarted = false; App.PlayMenuMusic(); }
            }
            else sOdeStarted = false;
            // The rounds screen holds the mouse: the launcher still follows it (only the local board, once set up).
            if (OnBoard && sInitialized && sPhase == Phase.Results && App.GetDialog(DialogId.DIALOG_PARTY_RESULTS) != null)
                App.mBoard.FollowPointerUnderDialog();
            UpdateHud();
            if (sPhase == Phase.Lobby && session.Count >= 2 && sReady[0])
            {
                if (sCountdown == 0) sCountdown = Environment.TickCount64 + 60000;
                if (IsHost && (Everyone(sReady) || Countdown == 0)) StartMatch();
            }
            else if (sPhase == Phase.Lobby) sCountdown = 0;
        }

        private static void Handle(int sender, LanMessage message)
        {
            using var r = message.Reader();
            // Settings, barriers and transitions can only originate at the host.
            if ((message.mType == LOBBY || message.mType == START || message.mType == INITIAL ||
                message.mType == RESULTS || message.mType == NEXT || message.mType == RETURN || message.mType == LEVELDATA) && sender != 0)
                throw new InvalidDataException();
            switch (message.mType)
            {
                case LOBBY:
                    if (sPhase != Phase.Lobby) return;
                    sRevision = r.ReadInt32();
                    string name = r.ReadString(), hash = r.ReadString();
                    sLobbyLevel = LanDuelSession.ResolveLevel(name, hash);
                    sPendingName = r.ReadString(); sPendingHash = hash;
                    sLobbyRandom = r.ReadBoolean();
                    sShotClock = r.ReadInt32(); sRounds = r.ReadInt32(); sRandomCharacters = r.ReadBoolean();
                    byte[] thumb = ReadBytes(r);
                    sInfoThumb = null; sInfoThumbPath = null;
                    if (thumb.Length > 0 && hash.Length > 0)
                    {
                        string ext = thumb.Length > 3 && thumb[0] == 0x89 && thumb[1] == (byte)'P' ? ".png" : ".jpg";
                        sInfoThumbPath = "lanpartylevels/" + hash + ext;
                        ContentFS.AddVirtualFile(sInfoThumbPath, () => thumb);
                    }
                    if (Array.IndexOf(SHOT_CLOCKS, sShotClock) < 0 || sRounds < 1 || sRounds > 15) throw new InvalidDataException();
                    Clear(sReady); sCountdown = 0;
                    break;
                case READY:
                    if (sPhase != Phase.Lobby || r.ReadInt32() != sRevision) return;
                    sReady[sender] = r.ReadBoolean();
                    break;
                case LEVELDATA:
                    if (sPhase != Phase.Lobby) throw new InvalidDataException();
                    ReceiveLevel(r); break;
                case START:
                    if (sPhase != Phase.Lobby) return;
                    sLobbyLevel = LanDuelSession.ResolveLevel(r.ReadString(), r.ReadString());
                    if (GetLobbyLevel() == null) throw new InvalidDataException();
                    BeginMatch(); break;
                case PICK:
                    if (sPhase < Phase.Characters || sInitialized) return;
                    int pick = r.ReadInt32();
                    if (pick < 0 || pick > 10) throw new InvalidDataException();
                    sPicks[sender] = pick; break;
                case PREPARED:
                    if (sPhase == Phase.Characters) sPrepared[sender] = true;
                    break;
                case INITIAL:
                    if (sPhase != Phase.Characters || sInitial != null) throw new InvalidDataException();
                    sInitial = ReadBytes(r);
                    if (!sAtFirst || App.mBoard == null) throw new InvalidDataException();
                    InitializeBoard(App.mBoard);
                    break;
                case SCORE:
                    if (r.ReadInt32() != sRound || sReported[sender] || sPhase != Phase.Playing) return;
                    ReceiveScore(sender, r); break;
                case STATUS:
                    if (r.ReadInt32() != sRound || sPhase != Phase.Playing) return;
                    sDisplayScores[sender] = r.ReadInt32(); sDisplayOrange[sender] = r.ReadInt32();
                    ReadPod(sender, r);
                    break;
                case AIM: case SHOT: case CLICK: case FFWD: case ZEN: case ZENDONE: case TURNSTATE: case SPIN:
                    if (sPhase == Phase.Playing && sender != LocalSlot) RecordShot(sender, message.mType, message.mData);
                    QueueMirror(sender, message); break;
                case RESULTS:
                    if (sPhase != Phase.Playing || r.ReadInt32() != sRound || !Everyone(sReported)) throw new InvalidDataException();
                    sFinal = r.ReadBoolean(); ShowResults(); break;
                case CONTINUE:
                    if (sPhase == Phase.Results && r.ReadInt32() == sRound) sContinued[sender] = true;
                    break;
                case NEXT:
                    if (sPhase != Phase.Results || r.ReadInt32() != sRound + 1) throw new InvalidDataException();
                    NextRound(); break;
                case RETURN:
                    if (sPhase != Phase.Results) throw new InvalidDataException();
                    ShowLobby(); break;
                default: throw new InvalidDataException();
            }
        }

        private static void ShowLobby()
        {
            if (App.mBoard != null) CloseBoardOptions();
            sPhase = Phase.Lobby; Session.Accepting = true;
            sCountdown = 0; sInitialized = sAtFirst = sWaiting = sEnding = false;
            sInitial = null;
            Clear(sReady); Clear(sPrepared); Clear(sReported); Clear(sContinued); Clear(sFinished);
            Array.Clear(sBoards, 0, 4); Array.Fill(sPicks, -1); ClearMirrors();
            if (App.mBoard != null) App.mBoard.mSaveGameOnRemove = false;
            CloseDialogs();
            App.CleanupScreens(true, true);
            App.mGameMode = GameMode.GAMEMODE_QUICKPLAY;
            sLobby = new LanPartyLobby(); sLobby.Resize(0, 0, App.mWidth, App.mHeight);
            App.mWidgetManager.AddWidget(sLobby); App.mWidgetManager.SetFocus(sLobby);
            App.PlayMenuMusic();
            if (IsHost) SendLobby();
        }
        public static void RemoveLobby()
        {
            var lobby = sLobby; sLobby = null;
            if (lobby != null) { App.mWidgetManager.RemoveWidget(lobby); lobby.Dispose(); }
        }
        private static void SendLobby()
        {
            Clear(sReady); sCountdown = 0; sRevision++;
            LevelInfo level = GetLobbyLevel();
            Session.BeaconLevel = level?.mName ?? ""; Session.BeaconCustom = level != null && CustomLevelPacks.GetLevel(level.mName) != null;
            Session.Send(LOBBY, w =>
            {
                w.Write(sRevision); w.Write(level?.mName ?? "");
                w.Write(level != null && CustomLevelPacks.GetLevel(level.mName) != null ? LanDuelSession.HashLevel(level.mName) ?? "" : "");
                w.Write(level?.mDisplayName ?? level?.mName ?? "");
                w.Write(sLobbyRandom); w.Write(sShotClock); w.Write(sRounds); w.Write(sRandomCharacters);
                WriteBytes(w, level != null && CustomLevelPacks.GetLevel(level.mName) != null ?
                    CustomLevelPacks.GetThumbnailFile(level.mName) ?? Array.Empty<byte>() : Array.Empty<byte>());
            });
        }
        /// <summary>The host's Kick Player from the lobby (theName: the player the popup was for, so a seat taken by
        /// someone else since isn't kicked); a ban also turns their address away.</summary>
        public static void Kick(int slot, string name, bool ban)
        {
            if (!IsHost || sPhase != Phase.Lobby || slot == LocalSlot || Session.Names[slot] != name) return;
            Session.Kick(slot, ban);
        }
        public static void ToggleReady()
        {
            if (!Active || sPhase != Phase.Lobby) return;
            sReady[LocalSlot] = !sReady[LocalSlot];
            Session.Send(READY, w => { w.Write(sRevision); w.Write(sReady[LocalSlot]); });
            ConsoleUISounds.Play(sReady[LocalSlot] ? "options_confirmed" : "options_cancelled");
        }
        public static void HostRandomLevel()
        {
            if (!IsHost || sPhase != Phase.Lobby) return;
            int stage = -1, level = -1;
            App.mStageMgr.GetRandomLevel(App.mPlayerInfo, ref stage, ref level, true, 0, true, false, true);
            LevelInfo info = stage < 0 ? null : App.mStageMgr.GetStageInfo(stage)?.GetLevelInfo(level);
            if (info == null) return;
            sLobbyLevel = info.mName; sLobbyRandom = true; SendLobby();
            ConsoleUISounds.Play("level_change_button");
        }
        public static void SetShotClock(int seconds)
        {
            if (IsHost && sPhase == Phase.Lobby && Array.IndexOf(SHOT_CLOCKS, seconds) >= 0)
            {
                if (sShotClock == seconds) return;
                sShotClock = seconds; SendLobby(); ConsoleUISounds.Play("shot_clock_change");
            }
        }
        public static void SetOptions(int clock, int rounds, bool random)
        {
            if (!IsHost || sPhase != Phase.Lobby || Array.IndexOf(SHOT_CLOCKS, clock) < 0 || rounds < 1 || rounds > 15) return;
            if (clock == sShotClock && rounds == sRounds && random == sRandomCharacters) return;
            sShotClock = clock; sRounds = rounds; sRandomCharacters = random; SendLobby();
        }
        public static void SetRounds(int rounds)
        {
            if (IsHost && sPhase == Phase.Lobby && rounds >= 1 && rounds <= 15 && rounds != sRounds)
            { sRounds = rounds; SendLobby(); ConsoleUISounds.Play("num_rounds_change"); }
        }
        public static void ToggleRandomCharacters()
        {
            if (IsHost && sPhase == Phase.Lobby)
            {
                sRandomCharacters = !sRandomCharacters; SendLobby();
                ConsoleUISounds.Play(sRandomCharacters ? "all_random_button" : "all_random_off");
            }
        }
        public static void ShowOptions()
        {
            if (!IsHost) { ShowMessage(SexyAppBase.Loc("Only the host can change settings.")); return; }
            App.DoConsoleSubOptions(new LanPartyOptionsDialog());
        }
        public static void ChooseLevel()
        {
            if (!IsHost || sPhase != Phase.Lobby) return;
            App.KillDialog(DialogId.DIALOG_LAN_OPTIONS);
            App.KillDialog(DialogId.DIALOG_CONSOLE_HELP_OPTIONS);
            sLobby?.BeginChoose();
        }
        public static bool HostPlay()
        {
            if (!ChoosingLevel) return true;
            if (!IsHost) return false;
            var level = App.mStageMgr.GetStageInfo(App.mCurStage)?.GetLevelInfo(App.mCurLevel);
            if (level != null) { sLobbyLevel = level.mName; sLobbyRandom = false; SendLobby(); EndChooseLevel(); }
            return false;
        }
        public static void EndChooseLevel() => sLobby?.EndChoose();

        private static void StartMatch()
        {
            var level = GetLobbyLevel();
            if (level == null || ChoosingLevel || Session.Count < 2) return;
            try
            {
                if (CustomLevelPacks.GetLevel(level.mName) != null) SendLevel(level);
            }
            catch (Exception e) when (e is IOException || e is InvalidDataException)
            {
                SendLobby(); ShowMessage(SexyAppBase.Loc("Unable to read the selected custom level.")); return;
            }
            Session.Send(START, w => { w.Write(level.mName); w.Write(CustomLevelPacks.GetLevel(level.mName) == null ? "" : LanDuelSession.HashLevel(level.mName) ?? ""); });
            BeginMatch();
        }
        /// <summary>Who started the match, to tell who left during it.</summary>
        private static readonly string[] sMatchNames = new string[4];

        private static void BeginMatch()
        {
            Session.Accepting = false; sPhase = Phase.Starting;
            Array.Copy(Session.Names, sMatchNames, 4); sRosterRevision = Session.Revision;
            Clear(sPrepared); Clear(sReported); Clear(sContinued); Clear(sFinished);
            Array.Fill(sPicks, -1); Array.Clear(sScores, 0, 4); Array.Clear(sRoundScores, 0, 4);
            Array.Clear(sDisplayScores, 0, 4); Array.Fill(sDisplayOrange, 25);
            ClearMirrors(); ClearBestShots(); sPrevLeader = -1; Array.Clear(sWasLeader, 0, 4); ResetPodFlashes(); Array.Clear(sLeader, 0, 4);
            for (int i = 0; i < 4; i++) ClearStyles(i);
            Array.Clear(sPodHits, 0, 4); Array.Clear(sPodPowerCount, 0, 4);
            sRound = 1; sInitialized = sAtFirst = sWaiting = sFinal = false;
            ResetCamera();
            sInitial = null;
            CloseDialogs();
            if (sLobby != null) sLobby.BeginExit(); else LobbyExitDone();
        }
        public static void LobbyExitDone()
        {
            if (sPhase != Phase.Starting) return;
            var level = GetLobbyLevel();
            if (level == null) { End("The selected level is unavailable.", true); return; }
            sPhase = Phase.Characters;
            App.mGameMode = GameMode.GAMEMODE_QUICKPLAY;
            App.mCurStage = level.mStage; App.mCurLevel = level.mLevel;
            App.SetLevelPack(StageMgr.GetLevelPackForStage(level.mStage));
            App.ShowBoard(false, true, false, false);
            App.mBoard.mSaveGameOnRemove = false;
            App.mBoard.mStatsSubmitted = true;
        }

        private static readonly Random sPickRandom = new Random();
        private static bool sOdeStarted;
        public static void PickCharacter(int character)
        {
            if (!OnBoard || sInitialized) return;
            // (Random resolved here, once: its own generator, so the board's isn't rolled before the shared start.)
            if (sRandomCharacters || character == CharacterDialog.CHARACTER_RANDOM) character = sPickRandom.Next(11);
            sPicks[LocalSlot] = character;
            Session.Send(PICK, w => w.Write(character));
            // The board shows that master straight away (its own random roll for Random would show another one until
            // the start: tester, 2026-12-26).
            if (App.mBoard != null) SetCharacter(App.mBoard);
        }

        private static byte[] Snapshot(Board board)
        {
            DataWriter writer = board.GetSyncPoint();
            var data = new byte[writer.GetDataLen()]; Array.Copy(writer.GetDataPtr(), data, data.Length); return data;
        }
        private static void Restore(Board board, byte[] data)
        {
            var writer = new DataWriter(); writer.OpenMemory(data.Length); writer.WriteBytes(data);
            if (!board.SetSyncPoint(writer, false)) throw new InvalidDataException("Invalid Party board.");
        }
        private static byte[] ReadBytes(BinaryReader r)
        {
            int size = r.ReadInt32();
            if (size < 0 || size > LanConnection.MAX_MESSAGE || size > r.BaseStream.Length - r.BaseStream.Position) throw new InvalidDataException();
            return r.ReadBytes(size);
        }
        private static void WriteBytes(BinaryWriter w, byte[] data) { w.Write(data.Length); w.Write(data); }

        /// <summary>Called at the same settled boundaries as Duel, but each board is retained independently.</summary>
        public static bool TurnGate(LogicMgr logic, int gate)
        {
            if (!OnBoard) return false;
            // A mirror stops at every turn: its player's board sends the next one (TURNSTATE) and the shot's end (SCORE).
            if (IsMirrorBoard(logic))
            {
                foreach (Mirror m in sMirrors) if (m != null && m.mBoard == logic.mBoard) m.mAtGate = true;
                if (sReplay != null && sReplay.mBoard == logic.mBoard) sReplay.mAtGate = true;
                return true;
            }
            if (sApplying) return false;
            if (!sInitialized)
            {
                if (!sAtFirst)
                {
                    sAtFirst = true; sPrepared[LocalSlot] = true;
                    if (sPicks[LocalSlot] < 0) PickCharacter(logic.mCharacters[0]);
                    Session.Send(PREPARED, w => { });
                }
                return true;
            }
            if (gate == LanDuel.TURN_FIRST) return false;
            // BeginTurn/DoLevelDone can be reached while EndShot's score captions are still flying
            // into the HUD and the Fever rainbow is fading. Keep the current logic state at its gate,
            // but let Board.Update advance its managers until that presentation has finished.
            // Only then report the round and enable the waiting/view-switch state that freezes it.
            if (!sWaiting && !ShotPresentationFinished(logic)) return true;
            if (!sWaiting)
            {
                sGate = gate; sWaiting = true; sEnding = gate == LanDuel.TURN_DONE;
                sOwnRand = (uint[])SexyUtil.gCommonMTRand.mt.Clone(); sOwnRandIndex = SexyUtil.gCommonMTRand.mti;
                logic.mBallsLeft[0] = Math.Max(0, sRounds - sRound);
                sBoards[LocalSlot] = Snapshot(logic.mBoard);
                Report(logic);
            }
            return true;
        }

        private static bool ShotPresentationFinished(LogicMgr logic)
        {
            Board board = logic.mBoard;
            InterfaceMgr hud = board.mInterfaceMgr;
            return logic.mList39c.Count == 0 && !board.mFloatingTextMgr.AnyActive() &&
                hud.mBallsSettled && hud.mScoreUpdateDelay == 0 && hud.IsScoreAccurate() &&
                board.mEffectMgr.GetEffectByType(Effect.TYPE_FEVER_RAINBOW) == null &&
                board.mEffectMgr.GetEffectByType(Effect.TYPE_FEVER_SCORE_TEXT) == null;
        }

        private static void SetCharacter(Board board) => SetCharacter(board, LocalSlot);
        private static void SetCharacter(Board board, int slot)
        {
            var logic = board.mLogicMgr;
            int pick = Math.Max(0, sPicks[slot]);
            logic.mCurPlayer = 0; logic.mDuelMode = false; logic.SetCharacters(pick, pick);
            var info = board.mCharacterMgr.GetCharacterInfoSafe(pick);
            if (info != null) logic.mPowerupTypes[0] = info.mPowerup;
            logic.mPlayerNames[0] = GetName(slot);
            board.mCharacterMgr.Resync();
#if !PEGGLE_CONSOLE
            // (Off Console the frame is the character's interface group: recoloured for the pick, as a board just
            // restored from another player's state has theirs. A mirror's is skipped: UpdateInterfaceColor.)
            board.mInterfaceMgr.UpdateInterfaceColor();
#endif
        }

        public static bool UpdateBoard(Board board)
        {
            if (!OnBoard || board.IsMirror) return false;
            var logic = board.mLogicMgr;
            // The other players' boards go on whatever this one does (the PS3 updates them all every frame).
            if (sInitialized && sPhase == Phase.Playing) UpdateMirrors();
            if (sInitialized && !sWaiting && sPhase == Phase.Playing) SendAim(logic);
            if (sInitialized && !sWaiting && sPhase == Phase.Playing && Environment.TickCount64 - sLastStatus >= 100)
            {
                sLastStatus = Environment.TickCount64;
                sDisplayScores[LocalSlot] = logic.mScore[0]; sDisplayOrange[LocalSlot] = logic.mGoalPegs.Count;
                CapturePod(logic);
                Session.Send(STATUS, w => { w.Write(sRound); w.Write(logic.mScore[0]); w.Write(logic.mGoalPegs.Count); WritePod(w, LocalSlot); });
            }
            if (!sInitialized && sAtFirst)
            {
                if (IsHost && Everyone(sPrepared) && sInitial == null)
                {
                    sInitial = Snapshot(board);
                    Session.Send(INITIAL, w => WriteBytes(w, sInitial));
                }
                if (sInitial != null)
                {
                    InitializeBoard(board);
                }
            }
            if (IsHost && sPhase == Phase.Playing && Everyone(sReported))
            {
                sFinal = sRound >= sRounds || Everyone(sFinished);
                Session.Send(RESULTS, w => { w.Write(sRound); w.Write(sFinal); });
                ShowResults();
            }
            if (IsHost && sPhase == Phase.Results && Everyone(sContinued))
            {
                if (sFinal) { Session.Send(RETURN, w => { }); ShowLobby(); return true; }
                Session.Send(NEXT, w => w.Write(sRound + 1)); NextRound();
            }
            sClock.Update();
            // The round coin (PegglePartyShotClock 0x3cd0b8) plays before the shot: the clock waits for it.
            if (sClock.IntroRunning) sAimStart = Environment.TickCount64;
            if (sInitialized && !sWaiting && sPhase == Phase.Playing && logic.mState == LogicMgr.STATE_AIMING &&
                !sClock.IntroRunning && Environment.TickCount64 - sAimStart >= sShotClock * 1000L && logic.mGuideCount == 0)
            {
                logic.MouseDown(0, 0, 1, false, false); logic.MouseUp(0, 0, 1, false);
            }
            if (sInitialized && !sWaiting && logic.mState == LogicMgr.STATE_AIMING)
            {
                // 0x3be608: the seconds left (TONESUPERHI and a ring from 3).
                int left = Math.Max(0, sShotClock - (int)((Environment.TickCount64 - sAimStart) / 1000));
                sClock.SetSeconds(left, true);
                sLastClockSecond = left;
            }
            // Only the not-yet-started board stops. After its shot it keeps running, as on the PS3 (pegs glowing,
            // the master idling): the turn gate holds its logic, and the next round restores its snapshot and generator.
            return sAtFirst && !sInitialized;
        }

        private static void InitializeBoard(Board board)
        {
            // Apply before draining subsequent game packets: a fast host can finish its shot while
            // another device is processing INITIAL. Its SCORE must not be discarded in Characters.
            sApplying = true;
            try
            {
                Restore(board, sInitial); SetCharacter(board);
                var logic = board.mLogicMgr;
                logic.mBallsLeft[0] = sRounds; logic.mScore[0] = 0;
                board.mInterfaceMgr.SetNumBalls(sRounds);
                sInitialized = true; sPhase = Phase.Playing;
                CreateMirrors();
                logic.BeginTurn(false); sAimStart = Environment.TickCount64; sLastClockSecond = -1;
                StartRoundCoin();
                SendTurnState(board);
            }
            finally { sApplying = false; }
        }

        private static void Report(LogicMgr logic)
        {
            int slot = LocalSlot;
            CapturePod(logic);
            sRoundScores[slot] = logic.mScore[0] - sScores[slot];
            sScores[slot] = logic.mScore[0]; sOrange[slot] = logic.mGoalPegs.Count;
            sFinished[slot] = sEnding; sReported[slot] = true;
            sDisplayScores[slot] = sScores[slot]; sDisplayOrange[slot] = sOrange[slot];
            NoteShotScore(slot, sRoundScores[slot]);
            Session.Send(SCORE, w =>
            {
                w.Write(sRound); w.Write(sRoundScores[slot]); w.Write(sScores[slot]); w.Write(sOrange[slot]);
                w.Write(sFinished[slot]); WriteBytes(w, sBoards[slot]); WritePod(w, slot);
                WriteStyles(w, slot);
            });
        }
        private static void ReceiveScore(int slot, BinaryReader r)
        {
            int roundScore = r.ReadInt32(), total = r.ReadInt32(), orange = r.ReadInt32();
            bool finished = r.ReadBoolean(); byte[] board = ReadBytes(r);
            ReadPod(slot, r);
            ReadStyles(slot, r);
            if (roundScore < 0 || total < sScores[slot] || total - sScores[slot] != roundScore || orange < 0 || orange > 1000)
                throw new InvalidDataException();
            sRoundScores[slot] = roundScore; sScores[slot] = total; sOrange[slot] = orange;
            sFinished[slot] = finished; sBoards[slot] = board; sReported[slot] = true;
            NoteShotScore(slot, roundScore);
            sDisplayScores[slot] = total; sDisplayOrange[slot] = orange;
            // Their shot's end, as their board stood: their mirror takes it once its own run is over.
            if (slot != LocalSlot) sMirrorQueues[slot].Enqueue(new LanMessage { mType = MIRROR_END, mData = board });
        }

        private static void CapturePod(LogicMgr logic)
        {
            sPodHits[LocalSlot] = logic.mPodPegHits.ToArray();
            int power = logic.mPowerupTypes[0]; sPodPower[LocalSlot] = power;
            sPodPowerCount[LocalSlot] = power >= 0 && power < logic.mPowerupCount.Length ? logic.mPowerupCount[power][0] : 0;
        }
        private static void WritePod(BinaryWriter w, int slot)
        {
            WriteBytes(w, sPodHits[slot] ?? Array.Empty<byte>());
            w.Write(sPodPower[slot]); w.Write(sPodPowerCount[slot]);
        }
        private static void ReadPod(int slot, BinaryReader r)
        {
            sPodHits[slot] = ReadBytes(r);
            if (sPodHits[slot].Length > 10000) throw new InvalidDataException();
            sPodPower[slot] = r.ReadInt32(); sPodPowerCount[slot] = r.ReadInt32();
        }
        private static void ShowResults()
        {
            sPhase = Phase.Results; Clear(sContinued);
            CloseBoardOptions();
            if (sFinal)
            {
                int best = -1; for (int i = 0; i < 4; i++) if (Occupied(i)) best = Math.Max(best, sScores[i]);
                for (int i = 0; i < 4; i++) if (Occupied(i) && sScores[i] == best) sWins[i]++;
                for (int i = 0; i < 4; i++)
                {
                    if (!Occupied(i)) continue;
                    int place = 0;
                    for (int j = 0; j < 4; j++) if (Occupied(j) && sScores[j] > sScores[i]) place++;
                    sPlacings[i, place]++; sLastPlace[i] = place;
                }
            }
            // The pods keep the round's hit pegs and markers into the results (0x3d4ce8 gives each its share of the
            // round's points); they fade out, the last hit first, as the bar counts them (tester, 2026-12-26). The
            // turn's start (0x3d6794) empties them.
            for (int i = 0; i < 4; i++) { BeginPodFade(i, sPodHits[i]); sPodHits[i] = null; }
            BeginResultsPresentation();
            sResults = new LanPartyResultsDialog(sFinal);
            sResults.Resize(0, 0, App.mWidth, App.mHeight);
            App.AddDialog(DialogId.DIALOG_PARTY_RESULTS, sResults);
        }
        public static void Continue()
        {
            if (sPhase != Phase.Results || sContinued[LocalSlot] || !ResultsSettled) return;
            sContinued[LocalSlot] = true; Session.Send(CONTINUE, w => w.Write(sRound));
        }
        public static bool Continued => sContinued[LocalSlot];
        private static void NextRound()
        {
            CloseBoardOptions();
            RemoveResults();
            RestoreOwnBoard();
            sRound++; Clear(sReported); Clear(sContinued);
            for (int i = 0; i < 4; i++) ClearStyles(i);
            // vf81 -> 0x3d6794: the turn's start empties every pod's markers and effects (but its Extreme Fever).
            ClearPodEvents(true);
            sPhase = Phase.Playing;
            if (sFinished[LocalSlot]) { Report(App.mBoard.mLogicMgr); return; }
            sWaiting = false; sApplying = true;
            // The restored board still lists the last shot's hits until the next shot clears them; the pod
            // (captured from them every status) must not show them again.
            App.mBoard.mLogicMgr.mPegHits.Clear(); App.mBoard.mLogicMgr.mPodPegHits.Clear(); sPodHits[LocalSlot] = null;
            try { App.mBoard.mLogicMgr.BeginTurn(true); }
            finally { sApplying = false; }
            // (The restore put the launcher back where the round's shot left it: back onto the mouse.)
            App.mBoard.ReaimAtPointer();
            sAimStart = Environment.TickCount64; sLastClockSecond = -1;
            StartRoundCoin();
            SendTurnState(App.mBoard);
        }
        private static void RestoreOwnBoard()
        {
            if (sBoards[LocalSlot] != null) Restore(App.mBoard, sBoards[LocalSlot]);
            if (sOwnRand != null)
            { Array.Copy(sOwnRand, SexyUtil.gCommonMTRand.mt, sOwnRand.Length); SexyUtil.gCommonMTRand.mti = sOwnRandIndex; }
        }
        public static bool BlocksInput => OnBoard && !sInjecting && !Board.sMirrorRunning &&
            (sWaiting || sAtFirst && !sInitialized || sPhase == Phase.Results || sClock.IntroRunning);

        /// <summary>Whether the launcher still follows the pointer while BlocksInput holds the clicks back (the round's
        /// coin, the wait once the shot is over, the rounds screen): only the local board, once it's set up, so the
        /// master's eyes and the launcher agree (tester, 2026-12-26). Only firing stays blocked; AIM isn't sent while
        /// waiting (UpdateBoard).</summary>
        public static bool BlocksAim => BlocksInput && !sInitialized;

        /// <summary>PeggleParty +0xe4: the shot clock at (430, 140), 80x80, over the board 70 right of the PC origin.</summary>
        private static readonly ConsoleShotClock sClock = new ConsoleShotClock(400, 180);

        /// <summary>0x3b05d8 / 0x3b64d4: the round and balls left on the coin, SOUND_ROUND_DISC and the coin.</summary>
        private static void StartRoundCoin()
        {
            sClock.SetRound(sRound, Math.Max(1, sRounds - sRound + 1));
            sClock.SetSeconds(sShotClock, false);
            sClock.StartIntro();
        }

        internal static void DrawShotClock(Graphics g, Board board, bool playing)
        {
            if (playing) sClock.DrawClock(g);
            sClock.DrawIntro(g);
        }
        private static void DrawShotClockOnly(Graphics g) => sClock.DrawClock(g);
        /// <summary>The pod shown as selected: the watched player's while the view is up, else this player's.</summary>
        public static int Viewing => sViewFade > 0 && sViewTarget >= 0 ? sViewTarget : LocalSlot;
        public static bool Waiting => sWaiting;
        public static void Leave() => End(null, true);
        public static void ShowMessage(string text) => LanDuel.ShowMessage(SexyAppBase.Loc("LAN Peg Party"), text);
        public static void End(string error, bool returnToMenu)
        {
            if (Session == null) return;
            var session = Session; Phase previous = sPhase; Session = null; sPhase = Phase.None;
            // (The why, for test logs: a match that ends early shows only its message.)
            Debug.Log("[party] end in " + previous + ": " + (string.IsNullOrEmpty(error) ? "(no error)" : error)
                + (session.Error != null && session.Error != error ? " / session: " + session.Error : ""));
            // A join that didn't go through stays on Join a Match's list, with the message.
            if (previous == Phase.Connecting && LanBrowserScreen.IsUp) returnToMenu = false;
            SexyAppBase.sKeepRunningInBackground = LanDuel.Session != null;
            session.Dispose(); RemoveLobby(); RemoveResults(); RemoveHud();
            if (returnToMenu || previous >= Phase.Lobby) CloseDialogs();
            if (App.mBoard != null) App.mBoard.mSaveGameOnRemove = false;
            if (returnToMenu)
            {
                CloseBoardOptions();
                App.KillDialog(DialogId.DIALOG_CHARACTER); App.KillDialog(DialogId.DIALOG_OPTIONS);
#if PEGGLE_CONSOLE
                MainMenu.sConsoleReturnPage = MainMenu.CONSOLE_PAGE_MULTI;
                MainMenu.sConsoleReturnButton = MainMenu.MAINMENU_ONLINE_PARTY;
#endif
                App.DoToMenu();
            }
            CustomLevelPacks.RemoveTemporaryPacks(App.mStageMgr); LanDuelSession.RefreshLocalCustomLevels();
            ContentFS.RemoveVirtualFiles("lanpartylevels/"); sInfoThumb = null; sInfoThumbPath = null;
            Array.Clear(sBoards, 0, 4); sInitial = null; sOwnRand = null; ClearMirrors();
            if (!string.IsNullOrEmpty(error)) ShowMessage(error);
        }

        // Same per-level, in-memory transfer as Duel. No pack installation or filesystem writes.
        private static void SendLevel(LevelInfo level)
        {
            var files = CustomLevelPacks.GetLevelFiles(level.mName, out string pack, out string display, out int ace);
            if (files == null) throw new InvalidDataException("Unable to read the selected custom level.");
            Session.Send(LEVELDATA, w =>
            {
                w.Write(level.mName); w.Write(pack); w.Write(display ?? pack); w.Write(ace);
                w.Write(StageMgr.GetStageInBonusPage(level.mStage)); w.Write(files.Count);
                foreach (var file in files) { w.Write(file.Key); WriteBytes(w, file.Value); }
            });
        }
        private static void ReceiveLevel(BinaryReader r)
        {
            string name = r.ReadString(), pack = r.ReadString(), display = r.ReadString();
            int ace = r.ReadInt32(), stage = r.ReadInt32(), count = r.ReadInt32();
            if (count < 1 || count > 4096) throw new InvalidDataException();
            var files = new List<KeyValuePair<string, byte[]>>();
            for (int i = 0; i < count; i++) files.Add(new KeyValuePair<string, byte[]>(r.ReadString(), ReadBytes(r)));
            string existing = LanDuelSession.ResolveLevel(name, sPendingHash);
            if (existing != null && App.mStageMgr.GetLevelInfoByName(existing) != null)
            {
                sLobbyLevel = existing;
                return;
            }
            if (CustomLevelPacks.AddTemporaryLevel(pack, display, ace, files, App.mStageMgr, stage, name) == null) throw new InvalidDataException();
            LanDuelSession.RefreshLocalCustomLevels();
            sLobbyLevel = LanDuelSession.ResolveLevel(name, sPendingHash);
        }
    }
}
