using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Xna.Framework.Graphics;
using Sexy.Net;

namespace Sexy
{
    /// <summary>
    /// Peg Party's other boards (PS3 PeggleParty: a full board object per player, param_1[0x30 + i], updated every frame
    /// from the network; vf10 0x3bf1bc renders the watched one into an image, translated (-80, -50) and clipped to
    /// 640x550, for PegglePartyZoomView). Here each other player's board is a hidden mirror Board driven as LAN Duel
    /// drives the other player's turn: their aim, the shot's start (the generator and a sync point), their clicks
    /// during it at the update they came, fast-forward and Zen; their turn's start and their shot's end (SCORE) are
    /// whole sync points, so a mirror never drifts past one shot. A mirror is silent (no sounds, music, light bar or
    /// dialogs) and runs on its own generator, the app's board swapped to it while it updates or draws.
    /// <para>The viewer is PegglePartyZoomView (made at (500, 334), 460x400): Triangle (Tab) held opens it (0x3b032c,
    /// SOUND_START_VIEW_BOARD, its fader up 0.04 a frame) and letting go closes it (0x3b0280, SOUND_STOP_VIEW_BOARD,
    /// down 0.05); it shows the player whose side pod is focused (up and down move it). The board underneath keeps
    /// running. Draw 0x3db068: IMAGE_PARTY_ZOOM, additive, from the pod to the view, tinted (136, 255, 136) at the
    /// fader's alpha; vf16 0x3dc308: the image scaled by the fader about the view's centre and IMAGE_DLG_SELECTORFRAME
    /// 6 outside it.</para>
    /// </summary>
    public static partial class LanParty
    {
        private const byte AIM = 29, SHOT = 30, CLICK = 31, FFWD = 32, ZEN = 33, ZENDONE = 34, TURNSTATE = 35, SPIN = 36;

        /// <summary>An END entry in a mirror's queue: the shooter's end-of-shot board (from SCORE).</summary>
        private const byte MIRROR_END = 250;

        private sealed class Mirror
        {
            public Board mBoard;
            public MTRand mRand = new MTRand();
            public int mSortId;
            public float mAngle = float.NaN;
            public bool mFFwd;
            /// <summary>The mirror's shot is over (it reached its turn gate): an END can be applied.</summary>
            public bool mAtGate;
            public int mWait;
            /// <summary>The player's Lucky Spin start (SPIN), until their mirror's wheel takes it.</summary>
            public bool mHasSpin;
            public float mSpinAngle;
            public int mSpinCoast;
        }

        private static readonly Mirror[] sMirrors = new Mirror[4];

        /// <summary>Each other player's game messages, in order (kept before their mirror exists, too).</summary>
        private static readonly Queue<LanMessage>[] sMirrorQueues = { new(), new(), new(), new() };

        private static bool sInjecting;
        private static float sSentAngle = float.NaN;
        private static bool sSentFFwd;

        // ---- The viewer (PegglePartyZoomView) ----

        private static bool sViewKey, sViewPad, sViewTv, sViewOpen;
        private static int sViewTarget = -1;
        private static float sViewFade;
        private static MemoryImage sViewImage;
        #if PEGGLE_CONSOLE
        private const int VIEW_W = 460, VIEW_H = 400, VIEW_X = 208 + 500, VIEW_Y = 34 + 334;
#else
        /// <summary>(Off Console the view sits over the board's middle, a little away from the pods' side.)</summary>
        private const int VIEW_W = 460, VIEW_H = 400;
        private static int VIEW_X => BoardToScreen(400, 0).mX;
        private static int VIEW_Y => BoardToScreen(0, 330).mY;
#endif

        public static bool ViewOpen => sViewOpen;

        private static bool IsMirrorBoard(LogicMgr logic) => logic?.mBoard != null && logic.mBoard.IsMirror;

        private static void ClearMirrors()
        {
            Array.Clear(sMirrors, 0, 4);
            foreach (var q in sMirrorQueues) q.Clear();
            sSentAngle = float.NaN; sSentFFwd = false;
            sViewKey = sViewPad = sViewTv = sViewOpen = false; sViewFade = 0; sViewTarget = -1;
        }

        /// <summary>The app's board, generator, sort ids and the outputs swapped to the mirror's while theAction runs.</summary>
        private static void RunMirror(Mirror m, Action theAction)
        {
            Board aBoard = App.mBoard;
            MTRand aRand = SexyUtil.gCommonMTRand;
            int aSortId = PhysObj.mCurSortId;
            bool aSlowMo = Board.mSlowMoPending;
            App.mBoard = m.mBoard;
            SexyUtil.gCommonMTRand = m.mRand;
            PhysObj.mCurSortId = m.mSortId;
            Board.sMirrorRunning = true; SoundManager.sSuppressed = true; PadExtras.sLightBarSuppressed = true;
            try { theAction(); }
            finally
            {
                m.mSortId = PhysObj.mCurSortId;
                App.mBoard = aBoard;
                SexyUtil.gCommonMTRand = aRand;
                PhysObj.mCurSortId = aSortId;
                Board.mSlowMoPending = aSlowMo;
                Board.sMirrorRunning = false; SoundManager.sSuppressed = false; PadExtras.sLightBarSuppressed = false;
            }
        }

        /// <summary>From InitializeBoard: a mirror for every other player, from the host's starting board.</summary>
        private static void CreateMirrors()
        {
            for (int slot = 0; slot < 4; slot++)
            {
                sMirrors[slot] = null;
                if (slot == LocalSlot || !Occupied(slot) || sInitial == null) continue;
                var m = new Mirror();
                Array.Copy(SexyUtil.gCommonMTRand.mt, m.mRand.mt, m.mRand.mt.Length); m.mRand.mti = SexyUtil.gCommonMTRand.mti;
                Board.sMirrorCtor = true; SoundManager.sSuppressed = true;
                try { m.mBoard = new Board(App); }
                finally { Board.sMirrorCtor = false; SoundManager.sSuppressed = false; }
                int captured = slot;
                RunMirror(m, () =>
                {
                    m.mBoard.Reset();
                    Restore(m.mBoard, sInitial);
                    SetCharacter(m.mBoard, captured);
                    m.mBoard.mLogicMgr.mBallsLeft[0] = sRounds; m.mBoard.mLogicMgr.mScore[0] = 0;
                    m.mBoard.mInterfaceMgr.SetNumBalls(sRounds);
                });
                sMirrors[slot] = m;
            }
        }

        private static void WriteRand(BinaryWriter w)
        {
            MTRand aRand = SexyUtil.gCommonMTRand;
            w.Write(aRand.mti);
            foreach (uint aWord in aRand.mt) w.Write(aWord);
        }

        private static void ReadRand(BinaryReader r, MTRand theRand)
        {
            theRand.mti = r.ReadInt32();
            for (int i = 0; i < theRand.mt.Length; i++) theRand.mt[i] = r.ReadUInt32();
        }

        /// <summary>Handle: another player's game message, for their mirror.</summary>
        private static void QueueMirror(int sender, LanMessage message)
        {
            if (sender == LocalSlot || sender < 0 || sender > 3 || sPhase < Phase.Characters) return;
            sMirrorQueues[sender].Enqueue(message);
        }

        // ---- The local board's hooks (LogicMgr / Board) ----

        /// <summary>LogicMgr.BeginShot: the shot's start goes to every other player's mirror of this board.</summary>
        public static void OnBeginShot(LogicMgr logic)
        {
            if (!OnBoard || !sInitialized || sApplying || IsMirrorBoard(logic) || Session == null) return;
            byte[] data = Snapshot(logic.mBoard);
            SendShotMessage(SHOT, w => { w.Write(sRound); WriteRand(w); WriteBytes(w, data); });
        }

        /// <summary>LogicMgr.MouseDown/MouseUp: the local shooter's clicks during the shot.</summary>
        public static void OnLocalClick(LogicMgr logic, bool up, int button)
        {
            if (!OnBoard || sInjecting || IsMirrorBoard(logic) || logic.mState != LogicMgr.STATE_SHOOTING || Session == null) return;
            int time = logic.mStateCount;
            SendShotMessage(CLICK, w => { w.Write(time); w.Write(up); w.Write(button); });
        }

        /// <summary>LogicMgr.UpdateZenShot: a mirror only shows a Zen shot (its player's board searches and fires).</summary>
        public static bool WatchingZen(LogicMgr logic) => OnBoard && IsMirrorBoard(logic);

        public static void OnZenStart(LogicMgr logic)
        {
            if (!OnBoard || IsMirrorBoard(logic) || Session == null) return;
            float angle = logic.mGunAngle;
            SendShotMessage(ZEN, w => w.Write(angle));
        }

        public static void OnZenResult(LogicMgr logic, string message, float angle)
        {
            if (!OnBoard || IsMirrorBoard(logic) || Session == null) return;
            SendShotMessage(ZENDONE, w => { w.Write(message ?? ""); w.Write(angle); });
        }

        /// <summary>SlotMachineDialog.Init on this board: the wheel's start, for the mirrors' wheels.</summary>
        public static void SendSpin(float angle, int coast)
        {
            if (!OnBoard || Session == null) return;
            SendShotMessage(SPIN, w => { w.Write(sRound); w.Write(angle); w.Write(coast); });
        }

        /// <summary>Board.Update: the local fast-forward, sent when it changes.</summary>
        public static void NoteFastForward(Board board, bool ffwd)
        {
            if (!OnBoard || !sInitialized || board.IsMirror || ffwd == sSentFFwd || Session == null) return;
            sSentFFwd = ffwd;
            Session.Send(FFWD, w => w.Write(ffwd));
        }

        /// <summary>The local turn has begun (its first, or the next round's): its board goes to the mirrors.</summary>
        private static void SendTurnState(Board board)
        {
            if (Session == null) return;
            byte[] data = Snapshot(board);
            Session.Send(TURNSTATE, w => { w.Write(sRound); WriteRand(w); WriteBytes(w, data); });
            sSentAngle = float.NaN;
        }

        /// <summary>UpdateBoard: the local aim, when it moved.</summary>
        private static void SendAim(LogicMgr logic)
        {
            if (logic.mState != LogicMgr.STATE_AIMING || logic.mGunAngle == sSentAngle) return;
            float angle = logic.mGunAngle; sSentAngle = angle;
            Session.Send(AIM, w => w.Write(angle));
        }

        // ---- The mirrors' update ----

        /// <summary>Every update while playing: each mirror takes its messages, then runs a tick.</summary>
        private static void UpdateMirrors()
        {
            for (int slot = 0; slot < 4; slot++)
            {
                Mirror m = sMirrors[slot];
                if (m == null) continue;
                if (!Occupied(slot)) { sMirrors[slot] = null; continue; }
                RunMirror(m, () =>
                {
                    ProcessMirrorQueue(m, sMirrorQueues[slot]);
                    LogicMgr logic = m.mBoard.mLogicMgr;
                    // A Lucky Spin holds the mirror (as the wheel holds the player's board) until their wheel's start
                    // comes; after 5 seconds the boards have parted, its own roll stands and SCORE settles it.
                    if (MirrorSpinHolds(m)) return;
                    if (logic.mState == LogicMgr.STATE_AIMING && !float.IsNaN(m.mAngle)) logic.SetGunAngle(m.mAngle);
                    m.mBoard.UpdateMirror(m.mFFwd && logic.mState != LogicMgr.STATE_LEVEL_DONE);
                });
            }
        }

        /// <summary>A mirror's Lucky Spin: it holds until the shooter's wheel's start comes (5 seconds at most, then its
        /// own roll), then turns at their pace, drawn in the view. True while it holds the board.</summary>
        private static bool MirrorSpinHolds(Mirror m)
        {
            Board board = m.mBoard;
            if (board.mMirrorSpinWait > 0)
            {
                if (m.mHasSpin) { m.mHasSpin = false; board.StartMirrorSpin(m.mSpinAngle, m.mSpinCoast); }
                else if (++board.mMirrorSpinWait > 300) board.StartMirrorSpin(null, 0);
                else return true;
            }
            return board.MirrorSpinTick();
        }

        private static void ProcessMirrorQueue(Mirror m, Queue<LanMessage> queue) => ProcessMirrorQueue(m, queue, sRound);

        /// <summary>theRound: the round its SHOT/TURNSTATE/SPIN must carry (the Best Shot replay's own).</summary>
        private static void ProcessMirrorQueue(Mirror m, Queue<LanMessage> queue, int theRound)
        {
            LogicMgr logic = m.mBoard.mLogicMgr;
            while (queue.Count != 0)
            {
                LanMessage message = queue.Peek();
                using BinaryReader r = message.Reader();
                switch (message.mType)
                {
                    case AIM:
                        m.mAngle = r.ReadSingle();
                        break;
                    case FFWD:
                        m.mFFwd = r.ReadBoolean();
                        break;
                    case SPIN:
                        if (r.ReadInt32() != theRound) break;
                        m.mSpinAngle = r.ReadSingle(); m.mSpinCoast = r.ReadInt32(); m.mHasSpin = true;
                        break;
                    case ZEN:
                    {
                        float angle = r.ReadSingle();
                        if (logic.mState == LogicMgr.STATE_AIMING)
                        {
                            m.mAngle = angle; logic.SetGunAngle(angle); logic.BeginZenShot();
                        }
                        break;
                    }
                    case ZENDONE:
                    {
                        string text = r.ReadString(); float angle = r.ReadSingle();
                        if (logic.mState == LogicMgr.STATE_ZEN_SHOT) logic.ShowZenResult(text, angle);
                        break;
                    }
                    case SHOT:
                    case TURNSTATE:
                    {
                        if (r.ReadInt32() != theRound) break;
                        ReadRand(r, m.mRand);
                        Restore(m.mBoard, ReadBytes(r));
                        m.mAtGate = false; m.mWait = 0; m.mAngle = float.NaN; m.mHasSpin = false;
                        m.mBoard.mMirrorSpinWait = 0; m.mBoard.mMirrorSpinning = false;
                        if (message.mType == SHOT) m.mBoard.mCharacterMgr.SetYinYangEye(false);
                        else m.mFFwd = false;
                        break;
                    }
                    case CLICK:
                    {
                        int time = r.ReadInt32(); bool up = r.ReadBoolean(); int button = r.ReadInt32();
                        // Not yet: fed in at its update count.
                        if (logic.mState == LogicMgr.STATE_SHOOTING && time > logic.mStateCount) return;
                        if (logic.mState == LogicMgr.STATE_SHOOTING)
                        {
                            sInjecting = true;
                            try
                            {
                                if (up) logic.MouseUp(0, 0, button, false);
                                else logic.MouseDown(0, 0, button, false, false);
                            }
                            finally { sInjecting = false; }
                        }
                        break;
                    }
                    case MIRROR_END:
                        // Once the mirror's own run of the shot is over (or after 3 seconds): the shooter's result.
                        if (!m.mAtGate && ++m.mWait < 300) return;
                        Restore(m.mBoard, message.mData);
                        m.mWait = 0; m.mFFwd = false; m.mAtGate = true; m.mHasSpin = false;
                        m.mBoard.mMirrorSpinWait = 0; m.mBoard.mMirrorSpinning = false;
                        break;
                }
                queue.Dequeue();
            }
        }

        // ---- The viewer ----

        /// <summary>Board input: Triangle/Y (thePad) or Tab held.</summary>
        public static void SetViewHeld(bool pad, bool held)
        {
            if (pad) sViewPad = held; else sViewKey = held;
        }

        /// <summary>Port addition (TV remote): CH-, the remote's Triangle/Y, held (Board.TvRemoteUpdate).</summary>
        public static void SetViewHeldTv(bool held)
        {
            sViewTv = held;
        }

        /// <summary>Up/down on the pad: the focus to the next other player's pod above or below (PS3: the pods are
        /// focusable, and a pod's GotFocus, vf41 0x3cf9fc, makes its player the viewer's).</summary>
        public static void ViewStep(int dir)
        {
            if (sPhase != Phase.Playing) return;
            int target = NextViewTarget(sViewTarget, dir);
            if (target >= 0 && target != sViewTarget)
            {
                sViewTarget = target;
                ConsoleUISounds.Play("tonelo", 5);
            }
        }

        private static int NextViewTarget(int from, int dir)
        {
            for (int n = 1; n <= 4; n++)
            {
                int slot = ((from < 0 ? (dir > 0 ? -1 : 0) : from) + dir * n + 8) % 4;
                if (slot != LocalSlot && Occupied(slot) && sMirrors[slot] != null) return slot;
            }
            return -1;
        }

        /// <summary>The pointer's rest on another player's pod (updates; half a second opens their board), and whose.</summary>
        private static int sHoverFrames, sHoverSlot = -1;

        /// <summary>Port addition (mouse/touch): the other player's pod under the pointer, or -1. By touch only while
        /// the finger is down on it (holding on a player shows their board; there's no hover).</summary>
        private static int PodUnderPointer()
        {
            WidgetManager manager = App.mWidgetManager;
            if (manager == null || !manager.mMouseIn || InputText.Current == InputText.Mode.Pad) return -1;
            if (InputText.Current == InputText.Mode.Touch && !manager.IsLeftButtonDown()) return -1;
            return PodAt(manager.mLastMouseX, manager.mLastMouseY, true);
        }

        /// <summary>The pod (any player's) at the screen point, or -1; theOthersOnly: only another player's that has a board.</summary>
        public static int PodAt(int x, int y, bool theOthersOnly = false)
        {
            if (!OnBoard) return -1;
            int row = 0;
            foreach (int slot in PodSlots())
            {
                // (The shell: (-20, 2) 190x170 in the pod's 0.9 space.)
                var rect = new TRect(PodX + (int)(-20 * PodScale), PodY(row) + (int)(2 * PodScale), (int)(190 * PodScale), (int)(170 * PodScale));
                if (rect.Contains(x, y)) return theOthersOnly && (slot == LocalSlot || sMirrors[slot] == null) ? -1 : slot;
                row++;
            }
            return -1;
        }

        private static void UpdateViewer()
        {
            bool canView = sPhase == Phase.Playing && sInitialized && App.GetDialogCount() == 0;
            if (sViewTarget >= 0 && (sMirrors[sViewTarget] == null || !Occupied(sViewTarget))) sViewTarget = -1;
            // Port addition: with the mouse, resting on a player's pod for half a second shows their board, for as
            // long as it stays there (Tab still holds the view for the keyboard).
            int hover = canView ? PodUnderPointer() : -1;
            if (hover != sHoverSlot) { sHoverSlot = hover; sHoverFrames = 0; }
            else if (hover >= 0) sHoverFrames++;
            // (By touch the hold opens it at once: the finger is down on purpose.)
            bool hovered = hover >= 0 && (sHoverFrames >= 50 || InputText.Current == InputText.Mode.Touch);
            if (hovered && !(sViewKey || sViewPad || sViewTv)) sViewTarget = hover;
            if (sViewTarget < 0) sViewTarget = NextViewTarget(-1, 1);
            bool open = canView && (sViewKey || sViewPad || sViewTv || hovered) && sViewTarget >= 0;
            if (open != sViewOpen)
            {
                sViewOpen = open;
                ConsoleUISounds.Play(open ? "start_view_board" : "stop_view_board");
            }
            sViewFade = open ? Math.Min(1, sViewFade + 0.04f) : Math.Max(0, sViewFade - 0.05f);
            if (!canView) { sViewKey = sViewPad = sViewTv = false; }
        }

        /// <summary>The watched mirror drawn into the view's image (the PS3's playfield, (80, 50) 640x550 of it).</summary>
        /// <summary>The mirror's playfield in its board's coordinates: the PC space's (80, 50, 640x550) at the board's
        /// scale (1 on Console; the screen's height / 600 elsewhere).</summary>
        private static float ViewScale => SexyUtil.gPhysicalDisplayHeight / 600.0f;
        private static int VIEW_SRC_X => (int)(80 * ViewScale);
        private static int VIEW_SRC_Y => (int)(50 * ViewScale);
        private static int VIEW_SRC_W => (int)(640 * ViewScale);
        private static int VIEW_SRC_H => (int)(550 * ViewScale);

        private static void RenderView(Graphics g, Mirror m)
        {
            if (LanUi.Capturing) return;
            if (sViewImage == null)
            {
                sViewImage = new MemoryImage();
                sViewImage.Create(VIEW_SRC_W, VIEW_SRC_H);
            }
            RenderMirrorInto(g, m, sViewImage);
        }

        /// <summary>A mirror's board drawn into theImage, from its playfield's (80, 50).</summary>
        private static void RenderMirrorInto(Graphics g, Mirror m, MemoryImage theImage)
        {
            var targets = g.GraphicsDevice.GetRenderTargets();
            var previous = targets.Length == 0 ? null : (RenderTarget2D)targets[0].RenderTarget;
            Graphics off = Graphics.GetNew(theImage);
            MTRand aDrawRand = new MTRand();
            try
            {
                // (Normal blending from the start: an additive mode left over from the screen's draw would make
                // this render target add every peg onto its black.)
                off.SetDrawMode(Graphics.DrawMode.DRAWMODE_NORMAL);
                off.Clear(new Microsoft.Xna.Framework.Color(0, 0, 0, 255));
                off.Translate(-VIEW_SRC_X, -VIEW_SRC_Y);
                // (A scratch generator: the draw's shakes and sparkles mustn't move the mirror's.)
                RunMirror(m, () =>
                {
                    MTRand aMirrorRand = SexyUtil.gCommonMTRand;
                    SexyUtil.gCommonMTRand = aDrawRand;
                    try
                    {
                        m.mBoard.Draw(off);
                        // The Lucky Spin, where the shooter's screen has it (PlaceConsole: the board's middle).
                        if (m.mBoard.mMirrorSpinning || m.mBoard.mMirrorSpinWait > 0)
                        {
                            SlotMachineDialog spin = m.mBoard.mSlotMachineDialog;
                            var sg = off.Create();
                            sg.Translate((800 - spin.mWidth) / 2, (600 - spin.mHeight) / 2);
                            spin.Draw(sg);
                        }
                    }
                    finally { SexyUtil.gCommonMTRand = aMirrorRand; }
                });
            }
            finally
            {
                off.EndFrame();
                g.SetRenderTarget(previous);
                off.mDestImage = null;
                off.PrepareForReuse();
            }
        }

        /// <summary>DrawBoardOverlay: the beam from the watched pod and the view (0x3db068, 0x3dc308).</summary>
        private static void DrawViewer(Graphics wide, Graphics g, int podRow)
        {
            if (sViewFade <= 0 || sViewTarget < 0) return;
            Mirror m = sMirrors[sViewTarget];
            if (m == null) return;
            RenderView(g, m);
            int a = (int)(sViewFade * 255);
            // The beam: IMAGE_PARTY_ZOOM's narrow end on the pod, its wide end on the view.
            Image beam = Art("zoom");
            if (beam != null && podRow >= 0)
            {
                float px = PodX + 85 * PodScale / 0.9f, py = PodY(podRow) + 76 * PodScale / 0.9f;
                float dx = VIEW_X - px, dy = VIEW_Y - py;
                float len = (float)Math.Sqrt(dx * dx + dy * dy);
                var t = new Transform();
                t.Scale(sViewFade * VIEW_H / (float)beam.mWidth, len / beam.mHeight);
                // (The art narrows downwards: its foot on the pod, its wide top on the view.)
                t.RotateRad((float)Math.Atan2(dy, dx) + (float)Math.PI / 2);
                wide.PushState();
                wide.SetDrawMode(Graphics.DrawMode.DRAWMODE_ADDITIVE);
                wide.SetColorizeImages(true);
                wide.SetColor(new Microsoft.Xna.Framework.Color(136 * a / 255, 255 * a / 255, 136 * a / 255, a));
                wide.DrawImageTransform(beam, t, (px + VIEW_X) / 2, (py + VIEW_Y) / 2);
                wide.PopState();
            }
            int w = (int)(VIEW_W * sViewFade), h = (int)(VIEW_H * sViewFade);
            if (w < 2 || h < 2) return;
            var rect = new TRect(VIEW_X - w / 2, VIEW_Y - h / 2, w, h);
            wide.PushState();
            wide.SetColorizeImages(true);
            wide.SetColor(SexyUtil.MakeColor(0xffffff, a));
            if (sViewImage != null) wide.DrawImage(sViewImage, rect, new TRect(0, 0, sViewImage.mWidth, sViewImage.mHeight));
            Image frame = ConsoleRes.GetImage("IMAGE_DLG_SELECTORFRAME");
            if (frame != null) LanDraw.DrawStretchedBox(wide, new TRect(rect.mX - 6, rect.mY - 6, rect.mWidth + 12, rect.mHeight + 12), frame);
            wide.PopState();
        }
    }
}
