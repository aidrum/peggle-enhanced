using System;
using System.Collections.Generic;
using System.IO;
using Sexy.Net;

namespace Sexy
{
    /// <summary>
    /// Port addition (LAN Duel, step 3 of references/PeggleConsole/LAN_DUEL_PLAN.md): keeping the two boards together.
    /// <para>The shooter's device is the authority for its own shot. While it aims, AIM sends its gun angle, which the
    /// other board shows. When it fires (LogicMgr.BeginShot), SHOT sends the board's sync point (the replays' own
    /// snapshot, Board.GetSyncPoint) with the random generator's state, and the other board loads it and plays the shot
    /// itself. Clicks during the shot (flippers, the time bomb, skipping) go as CLICK with the shot's update count, and
    /// are fed in at that count, as replays feed theirs.</para>
    /// <para>Floating point may round differently on other processors, so a shot can end a little differently on the
    /// two boards. Every turn change therefore goes through a gate (LogicMgr.BeginTurn, DoLevelDone): the turn's
    /// authority (whoever shot last; the host for the first turn) sends TURN, the board's state just before the call
    /// with the generator's state, and goes on; the other board stops at the same call and waits for it, then loads it
    /// and makes the same call, getting the same next turn (purple peg, free ball, the result).</para>
    /// <para>On the other player's turn this board takes no input (LogicMgr's input gate). The board doesn't pause for
    /// its menu or for the window losing focus while a duel is on, and instant replay is off. The shot clock (lobby
    /// setting) fires the local player's shot when it runs out.</para>
    /// </summary>
    public static partial class LanDuel
    {
        /// <summary>The shooter's gun angle while aiming.</summary>
        public const byte MSG_AIM = LanDuelSession.TYPE_GAME + 4;

        /// <summary>A shot fired: the generator's state and the board's sync point at the shot's start.</summary>
        public const byte MSG_SHOT = LanDuelSession.TYPE_GAME + 5;

        /// <summary>A click during the shot: its update count, up or down, the button.</summary>
        public const byte MSG_CLICK = LanDuelSession.TYPE_GAME + 6;

        /// <summary>A turn change: which (TURN_*), the generator's state and the board's sync point just before it.</summary>
        public const byte MSG_TURN = LanDuelSession.TYPE_GAME + 7;

        /// <summary>The level's first turn (FinishInitLevel's BeginTurn(false)), the next player's turn (BeginTurn(true)), the level's end (DoLevelDone).</summary>
        public const int TURN_FIRST = 0;
        public const int TURN_NEXT = 1;
        public const int TURN_DONE = 2;

        /// <summary>The duel is being played (the board is up, past the character select).</summary>
        public static bool Playing => Active && sPhase == Phase.Playing;

        /// <summary>
        /// The other player is shooting. The pad's light bar (DualShock 4 / DualSense) stays white through their shot:
        /// their peg hits and Ball-o-tron free balls light only their own pad. Extreme Fever's rainbow shows for both.
        /// </summary>
        public static bool IsRemoteShot(LogicMgr theLogic)
        {
            return Playing && theLogic != null && theLogic.mCurPlayer != LocalSlot;
        }

        /// <summary>The duel's board is up (the character select too): it doesn't pause, focused or not.</summary>
        public static bool OnBoard => Active && (sPhase == Phase.Characters || sPhase == Phase.Playing);

        /// <summary>The shooter's fast-forward (the board running extra updates while held).</summary>
        public const byte MSG_FFWD = LanDuelSession.TYPE_GAME + 10;

        /// <summary>The shooter began a Zen shot (Master Hu): its gun angle; the other board shows the "thinking".</summary>
        public const byte MSG_ZEN = LanDuelSession.TYPE_GAME + 11;

        /// <summary>The shooter's Zen search is done: the result's text and the angle found.</summary>
        public const byte MSG_ZENDONE = LanDuelSession.TYPE_GAME + 12;

        private static bool sSentFFwd;

        private static bool sRemoteFFwd;

        /// <summary>Whether this board had control at the last FastForward call (a change cancels fast-forward).</summary>
        private static bool sFFwdLocalControl;

        /// <summary>
        /// Board.Update: the fast-forward to use. On the local player's turn, theLocal (sent when it changes); on the other
        /// player's, theirs: only the shooter fast-forwards, and both boards with them.
        /// </summary>
        public static bool FastForward(Board theBoard, bool theLocal)
        {
            if (!Playing)
            {
                return theLocal;
            }
            bool aLocalControl = theBoard.mLogicMgr.mCurPlayer == LocalSlot && sWaitingTurn < 0;
            if (aLocalControl != sFFwdLocalControl)
            {
                // Control changed hands: fast-forward stops at once. The board's flag held the other player's (or
                // this player's own) fast-forward over the switch, and only a new press and release cleared it.
                sFFwdLocalControl = aLocalControl;
                sRemoteFFwd = false;
                theLocal = false;
                if (sSentFFwd)
                {
                    sSentFFwd = false;
                    Session?.Send(MSG_FFWD, w => w.Write(false));
                }
            }
            if (aLocalControl)
            {
                if (theLocal != sSentFFwd)
                {
                    sSentFFwd = theLocal;
                    Session?.Send(MSG_FFWD, w => w.Write(theLocal));
                }
                return theLocal;
            }
            return sRemoteFFwd && theBoard.mLogicMgr.mState != LogicMgr.STATE_LEVEL_DONE;
        }

        /// <summary>Whose state the next turn change takes: the last shooter's (the host's for the first turn).</summary>
        private static int sTurnAuthority;

        /// <summary>The other board's game messages, in order (a TURN at the head holds the rest until it's applied).</summary>
        private static readonly Queue<LanMessage> sGameQueue = new Queue<LanMessage>();

        /// <summary>A gate is waiting for the other board's TURN, and which.</summary>
        private static int sWaitingTurn = -1;

        /// <summary>Updates the TURN at the head of the queue has waited for this board to reach its gate.</summary>
        private static int sTurnWait;

        /// <summary>Applying a TURN (its call goes through the gates), injecting a CLICK (through the input gate).</summary>
        private static bool sApplying;

        private static bool sInjecting;

        /// <summary>A TURN was sent this update (a nested gate, as DoLevelDone inside BeginTurn, doesn't send another).</summary>
        private static bool sSentTurn;

        /// <summary>The gun angle last sent, and the other player's last received.</summary>
        private static float sSentAngle = float.NaN;

        private static float sRemoteAngle = float.NaN;

        /// <summary>The shot clock: when the current aim began (Environment.TickCount64), and whose.</summary>
        private static long sAimStart;

        private static int sAimPlayer = -1;

        /// <summary>The level's result was counted (wins and points), once a board.</summary>
        private static bool sResultCounted;

        /// <summary>Debug aid: with SEXY_LAN_FILM set, each turn change sent or applied is logged (to compare the two boards).</summary>
        private static readonly bool sLogTurns = !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("SEXY_LAN_FILM"));

        private static void LogTurn(string theWhat, int theTurn, LogicMgr theLogic)
        {
            if (sLogTurns)
            {
                Console.WriteLine("[lan] " + theWhat + " turn " + theTurn + " cur " + theLogic.mCurPlayer + " score " + theLogic.mScore[0] + "/" +
                    theLogic.mScore[1] + " balls " + theLogic.mBallsLeft[0] + "/" + theLogic.mBallsLeft[1] + " goal " + theLogic.mGoalPegs.Count +
                    " state " + theLogic.mState);
            }
        }

        private static void ResetGame()
        {
            sTurnAuthority = 0;
            sGameQueue.Clear();
            sWaitingTurn = -1;
            sTurnWait = 0;
            sApplying = false;
            sInjecting = false;
            sSentTurn = false;
            sSentAngle = float.NaN;
            sRemoteAngle = float.NaN;
            sAimPlayer = -1;
            sResultCounted = false;
            sSentFFwd = false;
            sRemoteFFwd = false;
            sFFwdLocalControl = false;
        }

        private static bool IsGameMessage(byte theType)
        {
            return theType == MSG_AIM || theType == MSG_SHOT || theType == MSG_CLICK || theType == MSG_TURN || theType == MSG_FFWD
                || theType == MSG_ZEN || theType == MSG_ZENDONE || theType == MSG_SPIN;
        }

        // ---- The random generator ----

        private static void WriteRand(BinaryWriter w)
        {
            MTRand aRand = SexyUtil.gCommonMTRand;
            w.Write(aRand.mti);
            foreach (uint aWord in aRand.mt)
            {
                w.Write(aWord);
            }
        }

        private static void ReadRand(BinaryReader r)
        {
            MTRand aRand = SexyUtil.gCommonMTRand;
            aRand.mti = r.ReadInt32();
            for (int i = 0; i < aRand.mt.Length; i++)
            {
                aRand.mt[i] = r.ReadUInt32();
            }
        }

        private static void WriteSyncPoint(BinaryWriter w, Board theBoard)
        {
            DataWriter aWriter = theBoard.GetSyncPoint();
            byte[] aData = new byte[aWriter.GetDataLen()];
            Array.Copy(aWriter.GetDataPtr(), aData, aData.Length);
            w.Write(aData.Length);
            w.Write(aData);
        }

        private static void ReadSyncPoint(BinaryReader r, Board theBoard)
        {
            byte[] aData = r.ReadBytes(r.ReadInt32());
            DataWriter aWriter = new DataWriter();
            aWriter.OpenMemory(aData.Length);
            aWriter.WriteBytes(aData);
            theBoard.SetSyncPoint(aWriter, false);
        }

        // ---- Hooks from the board ----

        /// <summary>LogicMgr's input methods: false when this board must not take local input (the other player's turn).</summary>
        public static bool BlocksInput(LogicMgr theLogic)
        {
            if (!Playing || sInjecting)
            {
                return false;
            }
            int aState = theLogic.mState;
            if (aState == LogicMgr.STATE_LEVEL_DONE || aState == LogicMgr.STATE_INIT_LEVEL || aState == LogicMgr.STATE_CHARACTER_DIALOG)
            {
                return false;
            }
            return theLogic.mCurPlayer != LocalSlot || sWaitingTurn >= 0;
        }

        /// <summary>LogicMgr.MouseDown/MouseUp: the local shooter's clicks during the shot go to the other board.</summary>
        public static void OnLocalClick(LogicMgr theLogic, bool theUp, int theButton)
        {
            if (!Playing || sInjecting || theLogic.mState != LogicMgr.STATE_SHOOTING || theLogic.mCurPlayer != LocalSlot)
            {
                return;
            }
            int aTime = theLogic.mStateCount;
            Session?.Send(MSG_CLICK, w =>
            {
                w.Write(aTime);
                w.Write(theUp);
                w.Write(theButton);
            });
        }

        /// <summary>LogicMgr.UpdateZenShot: this board only shows the other player's Zen shot (their board searches and fires).</summary>
        public static bool WatchingZen(LogicMgr theLogic)
        {
            return Playing && theLogic.mCurPlayer != LocalSlot;
        }

        /// <summary>The local player began a Zen shot: the other board shows it from the same angle.</summary>
        public static void OnZenStart(LogicMgr theLogic)
        {
            if (!Playing || sApplying || theLogic.mCurPlayer != LocalSlot)
            {
                return;
            }
            float anAngle = theLogic.mGunAngle;
            Session?.Send(MSG_ZEN, w => w.Write(anAngle));
        }

        /// <summary>The local player's Zen search is done: its result, shown on the other board too.</summary>
        public static void OnZenResult(LogicMgr theLogic, string theMessage, float theAngle)
        {
            if (!Playing || theLogic.mCurPlayer != LocalSlot)
            {
                return;
            }
            Session?.Send(MSG_ZENDONE, w =>
            {
                w.Write(theMessage);
                w.Write(theAngle);
            });
        }

        /// <summary>LogicMgr.BeginShot (the local player fired): the shot's start goes to the other board, which plays it.</summary>
        public static void OnBeginShot(LogicMgr theLogic)
        {
            if (!Playing || sApplying || theLogic.mCurPlayer != LocalSlot)
            {
                return;
            }
            Board aBoard = theLogic.mBoard;
            sTurnAuthority = LocalSlot;
            Session?.Send(MSG_SHOT, w =>
            {
                WriteRand(w);
                WriteSyncPoint(w, aBoard);
            });
        }

        /// <summary>
        /// LogicMgr.BeginTurn and DoLevelDone (theTurn: TURN_*): true to stop the call here. The turn's authority sends its
        /// state and goes on; the other board stops and waits for it (UpdateBoard applies it and makes the call).
        /// </summary>
        public static bool TurnGate(LogicMgr theLogic, int theTurn)
        {
            if (!Playing || sApplying)
            {
                return false;
            }
            if (sTurnAuthority == LocalSlot)
            {
                if (!sSentTurn)
                {
                    sSentTurn = true;
                    LogTurn("send", theTurn, theLogic);
                    Board aBoard = theLogic.mBoard;
                    Session?.Send(MSG_TURN, w =>
                    {
                        w.Write(theTurn);
                        WriteRand(w);
                        WriteSyncPoint(w, aBoard);
                    });
                }
                return false;
            }
            sWaitingTurn = theTurn;
            return true;
        }

        /// <summary>LogicMgr.DoLevelDone, past the gate: counts the duel's result (wins, points) for the lobby, once.</summary>
        public static void OnLevelDone(LogicMgr theLogic)
        {
            if (!Playing || sResultCounted)
            {
                return;
            }
            sResultCounted = true;
            int aHost = theLogic.mScore[0];
            int aGuest = theLogic.mScore[1];
            sScores[0] += aHost;
            sScores[1] += aGuest;
            if (aHost != aGuest)
            {
                sWins[aHost > aGuest ? 0 : 1]++;
            }
        }

        /// <summary>Board.Update, first: the other board's messages, this board's aim, the shot clock.</summary>
        public static void UpdateBoard(Board theBoard)
        {
            sSentTurn = false;
            if (!Playing || theBoard == null)
            {
                return;
            }
            LogicMgr aLogic = theBoard.mLogicMgr;
            ProcessGameQueue(theBoard);
            bool aLocalTurn = aLogic.mCurPlayer == LocalSlot && sWaitingTurn < 0;
            if (aLogic.mState == LogicMgr.STATE_AIMING)
            {
                if (aLocalTurn)
                {
                    // The aim, to the other board (when it moved).
                    if (aLogic.mGunAngle != sSentAngle)
                    {
                        float anAngle = aLogic.mGunAngle;
                        sSentAngle = anAngle;
                        Session?.Send(MSG_AIM, w => w.Write(anAngle));
                    }
                }
                else if (!float.IsNaN(sRemoteAngle))
                {
                    aLogic.SetGunAngle(sRemoteAngle);
                }
                // The shot clock (Off by default; user, 2026-12-11): it runs from the aim's start, for either player;
                // on the local player's it fires the shot when it runs out.
                if (sAimPlayer != aLogic.mCurPlayer)
                {
                    sAimPlayer = aLogic.mCurPlayer;
                    sAimStart = Environment.TickCount64;
                }
                if (aLocalTurn && sShotClock > 0 && ShotClockLeft() <= 0 && aLogic.mGuideCount == 0)
                {
                    sInjecting = true;
                    aLogic.MouseDown(0, 0, 1, false, false);
                    aLogic.MouseUp(0, 0, 1, false);
                    sInjecting = false;
                }
            }
            else
            {
                sAimPlayer = -1;
            }
            // DuelManager's clock (+0xa4) and its fader (+0xb8): in while a shot is aimed, out otherwise.
            bool aShow = Playing && sShotClock > 0 && aLogic.mState == LogicMgr.STATE_AIMING && sAimPlayer >= 0;
            sClockFade = Math.Clamp(sClockFade + (aShow ? 0.05f : -0.05f), 0, 1);
            if (aShow) sClock.SetSeconds(ShotClockLeft(), sClockFade >= 1);
            sClock.Update();
        }

        /// <summary>DuelManager +0xa4: the shot clock at (360, 160), 80x80; +0xb8 its fader.</summary>
        private static readonly ConsoleShotClock sClock = new ConsoleShotClock(400, 200);
        private static float sClockFade;

        /// <summary>The shooter's Lucky Spin: its wheel's start (angle, coast time), rolled as in a local game.</summary>
        public const byte MSG_SPIN = LanDuelSession.TYPE_GAME + 13;

        private static bool sHasSpin;

        private static float sSpinAngle;

        private static int sSpinCoast;

        /// <summary>SlotMachineDialog.Init on the shooter's board: the wheel's start, for the other board's wheel.</summary>
        public static void SendSpin(float theAngle, int theCoast)
        {
            Session?.Send(MSG_SPIN, w =>
            {
                w.Write(theAngle);
                w.Write(theCoast);
            });
        }

        /// <summary>The other board's wheel: the shooter's start, once (false until it has come).</summary>
        public static bool TakeSpin(out float theAngle, out int theCoast)
        {
            theAngle = sSpinAngle;
            theCoast = sSpinCoast;
            if (!sHasSpin)
            {
                return false;
            }
            sHasSpin = false;
            return true;
        }

        /// <summary>The shot clock's seconds left on the current aim (0 when off or not aiming).</summary>
        public static int ShotClockLeft()
        {
            if (sShotClock <= 0 || sAimPlayer < 0)
            {
                return 0;
            }
            long aLeft = sShotClock * 1000L - (Environment.TickCount64 - sAimStart);
            return aLeft <= 0 ? 0 : (int)((aLeft + 999) / 1000);
        }

        private static void ProcessGameQueue(Board theBoard)
        {
            LogicMgr aLogic = theBoard.mLogicMgr;
            while (sGameQueue.Count != 0)
            {
                LanMessage aMessage = sGameQueue.Peek();
                BinaryReader r = aMessage.Reader();
                switch (aMessage.mType)
                {
                    case MSG_AIM:
                        sRemoteAngle = r.ReadSingle();
                        sGameQueue.Dequeue();
                        continue;
                    case MSG_FFWD:
                        sRemoteFFwd = r.ReadBoolean();
                        sGameQueue.Dequeue();
                        continue;
                    case MSG_ZEN:
                    {
                        sGameQueue.Dequeue();
                        float anAngle = r.ReadSingle();
                        if (aLogic.mState == LogicMgr.STATE_AIMING && aLogic.mCurPlayer != LocalSlot)
                        {
                            sRemoteAngle = anAngle;
                            aLogic.SetGunAngle(anAngle);
                            aLogic.BeginZenShot();
                        }
                        continue;
                    }
                    case MSG_ZENDONE:
                    {
                        sGameQueue.Dequeue();
                        string aText = r.ReadString();
                        float anAngle = r.ReadSingle();
                        if (aLogic.mState == LogicMgr.STATE_ZEN_SHOT && aLogic.mCurPlayer != LocalSlot)
                        {
                            aLogic.ShowZenResult(aText, anAngle);
                        }
                        continue;
                    }
                    case MSG_SPIN:
                        // Kept for this board's wheel (it may not have reached the peg yet).
                        sGameQueue.Dequeue();
                        sSpinAngle = r.ReadSingle();
                        sSpinCoast = r.ReadInt32();
                        sHasSpin = true;
                        continue;
                    case MSG_SHOT:
                        // The other player fired: this board plays the shot from their start.
                        sGameQueue.Dequeue();
                        sHasSpin = false;
                        ReadRand(r);
                        ReadSyncPoint(r, theBoard);
                        sTurnAuthority = RemoteSlot;
                        sWaitingTurn = -1;
                        sRemoteAngle = float.NaN;
                        // (A Zen shot's yin-yang eyes end when it's fired, as on the shooter's board.)
                        theBoard.mCharacterMgr.SetYinYangEye(false);
                        continue;
                    case MSG_CLICK:
                    {
                        int aTime = r.ReadInt32();
                        bool anUp = r.ReadBoolean();
                        int aButton = r.ReadInt32();
                        if (aLogic.mState == LogicMgr.STATE_SHOOTING && aTime > aLogic.mStateCount)
                        {
                            // Not yet: fed in at its update count.
                            return;
                        }
                        sGameQueue.Dequeue();
                        if (aLogic.mState == LogicMgr.STATE_SHOOTING)
                        {
                            sInjecting = true;
                            if (anUp)
                            {
                                aLogic.MouseUp(0, 0, aButton, false);
                            }
                            else
                            {
                                aLogic.MouseDown(0, 0, aButton, false, false);
                            }
                            sInjecting = false;
                        }
                        continue;
                    }
                    case MSG_TURN:
                    {
                        // Applied once this board is at its gate (its own run of the shot over), or after 3 seconds.
                        if (sWaitingTurn < 0 && ++sTurnWait < 300)
                        {
                            return;
                        }
                        sGameQueue.Dequeue();
                        sTurnWait = 0;
                        int aTurn = r.ReadInt32();
                        ReadRand(r);
                        ReadSyncPoint(r, theBoard);
                        sWaitingTurn = -1;
                        sRemoteFFwd = false;
                        LogTurn("apply", aTurn, aLogic);
                        sApplying = true;
                        try
                        {
                            if (aTurn == TURN_DONE)
                            {
                                aLogic.DoLevelDone();
                            }
                            else
                            {
                                aLogic.BeginTurn(aTurn == TURN_NEXT);
                            }
                        }
                        finally
                        {
                            sApplying = false;
                        }
                        continue;
                    }
                    default:
                        sGameQueue.Dequeue();
                        continue;
                }
            }
        }

        /// <summary>DuelManager vf81 (0x30bcec): the shot clock (0x3cd930) over the board at its fader's alpha.</summary>
        public static void DrawBoardOverlay(Graphics g, Board theBoard)
        {
            if (!Playing || sShotClock <= 0 || sClockFade <= 0)
            {
                return;
            }
            sClock.Alpha = (int)(sClockFade * 255);
            bool scaled = LanDraw.PushBoardSpace(g);
            sClock.DrawClock(g);
            if (scaled) Graphics.PopTransform();
        }

        // ---- Custom levels the guest lacks (user, 2026-12-11: the thumbnail in the lobby, the level when it starts) ----

        /// <summary>The lobby's level as the host named it, while the guest doesn't have it.</summary>
        private static string sLobbyPendingName;

        private static string sLobbyPendingHash;

        /// <summary>Guest: the info the host sent for a level it lacks (its hash, name, and thumbnail as a virtual file).</summary>
        private static string sInfoHash;

        private static string sInfoName;

        private static string sInfoThumbPath;

        private static Image sInfoThumb;

        /// <summary>Host: the levels whose info was sent this session (by hash).</summary>
        private static readonly HashSet<string> sSentInfo = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>Guest: the lobby's level is one the host described (LEVELINFO): it can be shown and readied for.</summary>
        public static bool HasLobbyLevelInfo => sInfoHash != null && sInfoHash == sLobbyPendingHash;

        /// <summary>Guest: the lobby's sent level's name and thumbnail (null when there is none).</summary>
        public static string LobbyInfoName => HasLobbyLevelInfo ? sInfoName : null;

        public static Image GetLobbyInfoThumbnail(int theWidth, int theHeight)
        {
            if (!HasLobbyLevelInfo || sInfoThumbPath == null)
            {
                return null;
            }
            if (sInfoThumb == null)
            {
                try
                {
                    sInfoThumb = SexyUtil.LoadSizedImage(sInfoThumbPath, theWidth, theHeight);
                }
                catch (Exception)
                {
                    sInfoThumbPath = null;
                }
            }
            return sInfoThumb;
        }

        /// <summary>Host: a custom level the guest lacks picked in the lobby: its name and thumbnail, once.</summary>
        private static void SendLevelInfo(LevelInfo theLevel)
        {
            string aHash = LanDuelSession.HashLevel(theLevel.mName);
            if (aHash == null || !sSentInfo.Add(aHash))
            {
                return;
            }
            byte[] aThumb = CustomLevelPacks.GetThumbnailFile(theLevel.mName) ?? Array.Empty<byte>();
            string aName = theLevel.mDisplayName.Length != 0 ? theLevel.mDisplayName : theLevel.mName;
            Session.Send(MSG_LEVELINFO, w =>
            {
                w.Write(aHash);
                w.Write(aName);
                w.Write(aThumb.Length);
                w.Write(aThumb);
            });
        }

        /// <summary>Host: the duel starts on a custom level the guest lacks: the level itself, only what it uses.</summary>
        private static void SendLevelData(LevelInfo theLevel)
        {
            List<KeyValuePair<string, byte[]>> aFiles = CustomLevelPacks.GetLevelFiles(theLevel.mName, out string aPackName, out string aDisplay, out int anAce);
            if (aFiles == null)
            {
                return;
            }
            int aPageStage = StageMgr.GetStageInBonusPage(theLevel.mStage);
            string aLevelName = theLevel.mName;
            Session.Send(MSG_LEVELDATA, w =>
            {
                w.Write(aLevelName);
                w.Write(aPackName);
                w.Write(aDisplay ?? aPackName);
                w.Write(anAce);
                w.Write(aPageStage);
                w.Write(aFiles.Count);
                foreach (KeyValuePair<string, byte[]> aFile in aFiles)
                {
                    w.Write(aFile.Key);
                    w.Write(aFile.Value.Length);
                    w.Write(aFile.Value);
                }
            });
            string aHash = LanDuelSession.HashLevel(theLevel.mName);
            if (aHash != null)
            {
                Session.AddPeerCustomHashes(new[] { aHash });
            }
        }

        private static void GuestLevelInfo(BinaryReader r)
        {
            string aHash = r.ReadString();
            string aName = r.ReadString();
            byte[] aThumb = r.ReadBytes(r.ReadInt32());
            sInfoHash = aHash;
            sInfoName = aName;
            sInfoThumb = null;
            sInfoThumbPath = null;
            if (aThumb.Length != 0)
            {
                // (Its format by its first bytes: the loader goes by the extension.)
                string anExt = aThumb.Length > 3 && aThumb[0] == 0x89 && aThumb[1] == (byte)'P' ? ".png" : ".jpg";
                sInfoThumbPath = "lanlevels/" + aHash + anExt;
                byte[] aData = aThumb;
                ContentFS.AddVirtualFile(sInfoThumbPath, () => aData);
            }
        }

        private static void GuestLevelData(BinaryReader r)
        {
            string aLevelName = r.ReadString();
            string aPackName = r.ReadString();
            string aDisplay = r.ReadString();
            int anAce = r.ReadInt32();
            int aPageStage = r.ReadInt32();
            int aCount = r.ReadInt32();
            List<KeyValuePair<string, byte[]>> aFiles = new List<KeyValuePair<string, byte[]>>();
            for (int i = 0; i < aCount; i++)
            {
                string aName = r.ReadString();
                aFiles.Add(new KeyValuePair<string, byte[]>(aName, r.ReadBytes(r.ReadInt32())));
                if (sLogTurns)
                {
                    Console.WriteLine("[lan] level file " + aName + " " + aFiles[aFiles.Count - 1].Value.Length);
                }
            }
            // (Under the host's level name: the host's board snapshots name the level, and the board reloads its art by it.)
            CustomLevelPacks.CustomLevel aLevel = CustomLevelPacks.AddTemporaryLevel(aPackName, aDisplay, anAce, aFiles, App.mStageMgr, aPageStage, aLevelName);
            if (sLogTurns)
            {
                Console.WriteLine("[lan] level " + aLevel?.mName + " bg " + ContentFS.Exists("levels/pc/" + aLevel?.mName + ".jpg") + "/" +
                    ContentFS.Exists("levels/pc/" + aLevel?.mName + ".png"));
            }
            LanDuelSession.RefreshLocalCustomLevels();
            if (sLobbyLevel == null && sLobbyPendingName != null)
            {
                sLobbyLevel = LanDuelSession.ResolveLevel(sLobbyPendingName, sLobbyPendingHash);
            }
        }

        /// <summary>The session is over: the sent levels and thumbnails go.</summary>
        private static void RemoveSentPacks()
        {
            CustomLevelPacks.RemoveTemporaryPacks(App.mStageMgr);
            LanDuelSession.RefreshLocalCustomLevels();
            ContentFS.RemoveVirtualFiles("lanlevels/");
            sSentInfo.Clear();
            sLobbyPendingName = null;
            sLobbyPendingHash = null;
            sInfoHash = null;
            sInfoName = null;
            sInfoThumb = null;
            sInfoThumbPath = null;
        }

        // ---- After the duel ----

        /// <summary>The results' buttons: back to the lobby (the duel's wins and points counted), or theQuit to leave.</summary>
        public static void FinishDuel(bool theQuit)
        {
            if (theQuit)
            {
                Leave();
                return;
            }
            ThunderballApp anApp = App;
            if (anApp.mBoard != null)
            {
                anApp.mBoard.mSaveGameOnRemove = false;
            }
            sPhase = Phase.Lobby;
            ShowLobby();
        }
    }
}
