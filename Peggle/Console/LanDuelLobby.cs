using System;
using Microsoft.Xna.Framework;

namespace Sexy
{
    /// <summary>
    /// Port addition (LAN Duel): the PS3's online Duel Lobby (DuelLobby: ctor 0x305xxx, draw vf14 0x302030, update
    /// 0x30a...; its marquee PartyMarquee 0x3a2290; the player panels DuelPlayerWidget 0x310c74; the sidebar
    /// DuelLobbyOptions 0x30b504), shown to both players. Notes and constants: references/PeggleConsole/LAN_DUEL_PLAN.md,
    /// "Step 2b".
    /// <para>The PS3's faders (0x1f4c94: up by their rise a frame while on, down by their fall while off, 0..1; windows of
    /// them read linearly, 0x1f4fd0): the backdrop (+0x694, rise 0.008) darkens what was on screen (the menu's mural)
    /// to black; the stage (+0x6a4, rise 0.01, fall 0.02) closes the curtains (main 0.4..1, side 0.1..0.5, top
    /// 0..0.25) and drops the marquee (0.8..1); the exit (+0x6b4, rise 0.5) sends the panels up (their resting y less
    /// 1000) and the sidebar right (its x plus 1000). The panels rise from below and the sidebar comes in from the
    /// right with the PS3's speeds and bounces. Starting the duel turns the stage off and the exit on: the curtains
    /// open again as the panels fly away, then the board comes up (LanDuel.LobbyExitDone).</para>
    /// <para>Cross/A toggles Ready; Circle/B quits; Triangle/Y opens the host's DUEL OPTIONS (the guest is told only
    /// player 1 can change settings); R1 rolls a random level. With the mouse or touch, buttons along the foot, the
    /// ready plate and the sidebar's Random Level box do the same.</para>
    /// <para>Choose Level (user, 2026-12-11; the PS3 shows one level at a time, too slow for this many levels): the
    /// lobby's contents fade out and the duel level select fades in over the curtains, for the host only; Play (or
    /// Back) fades straight back to the lobby.</para>
    /// </summary>
    internal sealed class LanDuelLobby : Widget, INavHandler
    {
        /// <summary>A PS3 fader (0x1f4b9c): value, on, rise, fall (default 0.02).</summary>
        private sealed class Fader
        {
            public float mValue;
            public bool mOn;
            public float mRise = 0.02f;
            public float mFall = 0.02f;

            public void Update()
            {
                mValue = mOn ? Math.Min(1, mValue + mRise) : Math.Max(0, mValue - mFall);
            }

            /// <summary>0x1f4fd0: where the value is in [a, b], linearly, 0..1.</summary>
            public float Window(float a, float b)
            {
                return mValue < a ? 0 : mValue <= b ? (mValue - a) / (b - a) : 1;
            }

            public int Alpha => Math.Clamp((int)(mValue * 255), 0, 255);
        }

        private readonly Fader mBackdrop = new Fader { mRise = 0.008f, mOn = true };

        private readonly Fader mStage = new Fader { mRise = 0.01f, mOn = true };

        private readonly Fader mExit = new Fader { mRise = 0.5f };

        /// <summary>The marquee's bulbs (PartyMarquee +0xa0) and its sweep's phase (+0xec).</summary>
        private readonly int[] mBulbs = new int[20];

        private float mBulbPhase;

        /// <summary>The marquee bulbs' places on the marquee art (PartyMarquee's table at 0x8f324c).</summary>
        private static readonly int[] BULBS =
        {
            80, 29, 114, 64, 143, 86, 176, 102, 210, 114, 245, 124, 281, 132, 338, 138, 375, 140,
            411, 140, 449, 138, 506, 132, 541, 124, 576, 114, 612, 102, 645, 86, 674, 64, 706, 29,
        };

        /// <summary>A player panel (DuelPlayerWidget): its rise (y, speed), its bob (0x2d1854: clock, bob, hover) and ready state.</summary>
        private sealed class Panel
        {
            public float mY = 800, mVel;
            public float mClock, mBob, mHover;
            public bool mOver, mReady;
        }

        private readonly Panel[] mPanels = { new Panel(), new Panel() };

        /// <summary>The selected player panel (the focused DuelPlayerWidget, drawn with the glossy cel): the pad's
        /// Up/Down move it, the pointer's on it; -1 for this device's own.</summary>
        private int mSelected = -1;

        private int Selected => mSelected == 1 && LanDuel.GuestPresent || mSelected == 0 ? mSelected : LanDuel.LocalSlot;

        /// <summary>The sidebar's slide (DuelLobbyOptions x and speed, +0x110/+0x10c).</summary>
        private float mSideX = 1280, mSideVel;

        private const int PANEL_REST_Y = 154;
        private const int PANEL_H = 170;
        private const int SIDE_REST_X = 0x2ec;
        private const int SIDE_W = 0x128;
        private const int SIDE_H = 0x29c;

        /// <summary>The panels' art left edge (measured on the user's PS3 screenshot; DuelPlayerWidget's own placement isn't decoded yet).</summary>
        private const int PANEL_X = 162;

        /// <summary>The sidebar's Random Level box (the art's blue box, drawn at its size from (x - 3, -26)).</summary>
        private static readonly TRect RANDOM_BOX = new TRect(49, 336, 240 - 49, 420 - 336);

        /// <summary>Choose Level's fades: the lobby's contents (1 shown) and the level select over the curtains (1 shown).</summary>
        private float mContents = 1;

        private float mSelect;

        private enum ChooseState
        {
            None,
            /// <summary>The contents fading out; the level select comes up after.</summary>
            Opening,
            Shown,
            /// <summary>The level select fading out; then it's removed and the contents fade back in.</summary>
            Closing,
        }

        private ChooseState mChoose;

        private const float FADE_STEP = 0.08f;

        /// <summary>The duel is starting: the exit plays, then LanDuel.LobbyExitDone.</summary>
        private bool mExiting;

        private bool mExitDone;

        private readonly LanButton mReadyButton;
        private readonly LanButton mOptionsButton;
        private readonly LanButton mQuitButton;
        private readonly LanButton mRandomButton;
        private readonly LobbyLevelReel mReel = new LobbyLevelReel();

        private const int ID_READY = 0;
        private const int ID_OPTIONS = 1;
        private const int ID_QUIT = 2;

        public LanDuelLobby()
        {
            mMouseVisible = true;
            mReadyButton = MakeButton(ID_READY, "Ready");
            mOptionsButton = MakeButton(ID_OPTIONS, "Options");
            mQuitButton = MakeButton(ID_QUIT, "Quit");
            // With the pointer, the sidebar's Random Level box is a button (the pad has R1).
            mRandomButton = MakeButton(ID_RANDOM, "Random Level");
            EnsureThumbnails();
        }

        /// <summary>
        /// The sidebar draws the level's thumbnail from the level select's art (SexyUtil.DrawLevelThumbnail), which
        /// Low Memory Mode (mLazyResourceLoading, Android's default) keeps loaded only while a level select or trophy
        /// screen is up, and the main menu, the board and the level select's close unload. The lobby loads it again
        /// whenever it is missing.
        /// </summary>
        private static void EnsureThumbnails()
        {
            if (GlobalStaticVars.gSexyAppBase is ThunderballApp anApp && anApp.mLazyResourceLoading &&
                !anApp.mResourceManager.IsGroupLoaded("LevelSelect"))
            {
                anApp.LoadQuickplayResources();
            }
        }

        private LanButton MakeButton(int theId, string theLabel)
        {
            LanButton aButton = LanUi.Button(theId, new Listener(this), theLabel);
            aButton.mNavIgnore = true;
            AddWidget(aButton);
            return aButton;
        }

        /// <summary>The foot buttons' presses.</summary>
        private sealed class Listener : ButtonListener
        {
            private readonly LanDuelLobby mLobby;

            public Listener(LanDuelLobby theLobby)
            {
                mLobby = theLobby;
            }

            public void ButtonPress(int theId)
            {
            }

            public void ButtonPress(int theId, int theClickCount)
            {
            }

            public void ButtonDepress(int theId)
            {
                mLobby.Act(theId);
            }

            public void ButtonDownTick(int theId)
            {
            }

            public void ButtonMouseEnter(int theId)
            {
            }

            public void ButtonMouseLeave(int theId)
            {
            }

            public void ButtonMouseMove(int theId, int theX, int theY)
            {
            }
        }

        private static Image Img(string thePath) => ConsoleRes.GetImageByPath(thePath);

        /// <summary>Settled: the entrance done, not choosing a level, not leaving.</summary>
        private bool Interactive => mStage.mValue >= 1 && mChoose == ChooseState.None && !mExiting && mContents >= 1;

        // ---- The duel starting ----

        /// <summary>Both are ready: the stage opens again and the panels and sidebar leave (0x302940), then the board.</summary>
        public void BeginExit()
        {
            mExiting = true;
            mStage.mOn = false;
            mExit.mOn = true;
        }

        // ---- Choose Level ----

        public bool Choosing => mChoose != ChooseState.None;

        /// <summary>DUEL OPTIONS' Choose Level: fade the contents out, then bring the level select up.</summary>
        public void BeginChoose()
        {
            if (mChoose == ChooseState.None)
            {
                mChoose = ChooseState.Opening;
            }
        }

        /// <summary>The level select's Play or Back: fade it out, then back to the lobby.</summary>
        public void EndChoose()
        {
            if (mChoose == ChooseState.Shown || mChoose == ChooseState.Opening)
            {
                mChoose = ChooseState.Closing;
            }
        }

        /// <summary>How much of the curtains shows over the level select (its fade in and out), for LevelScreen.DrawOverlay.</summary>
        public float CurtainCover => 1 - mSelect;

        private void UpdateChoose()
        {
            ThunderballApp anApp = (ThunderballApp)GlobalStaticVars.gSexyAppBase;
            switch (mChoose)
            {
                case ChooseState.None:
                    mContents = Math.Min(1, mContents + FADE_STEP);
                    break;
                case ChooseState.Opening:
                    mContents = Math.Max(0, mContents - FADE_STEP);
                    if (mContents <= 0)
                    {
                        // The duel level select over the curtains (no mural: ConsoleMural skips it under the lobby).
                        LevelScreen aScreen = new LevelScreen(anApp, true, false);
                        aScreen.Resize(0, 0, anApp.mWidth, anApp.mHeight);
                        anApp.mLevelScreen = aScreen;
                        anApp.mWidgetManager.AddWidget(aScreen);
                        anApp.mWidgetManager.SetFocus(aScreen);
                        mSelect = 0;
                        mChoose = ChooseState.Shown;
                    }
                    break;
                case ChooseState.Shown:
                    mSelect = Math.Min(1, mSelect + FADE_STEP);
                    break;
                case ChooseState.Closing:
                    mSelect = Math.Max(0, mSelect - FADE_STEP);
                    if (mSelect <= 0)
                    {
                        if (anApp.mLevelScreen != null)
                        {
                            anApp.mWidgetManager.RemoveWidget(anApp.mLevelScreen);
                            anApp.SafeDeleteWidget(anApp.mLevelScreen);
                            anApp.mLevelScreen = null;
                        }
                        anApp.mWidgetManager.SetFocus(this);
                        mChoose = ChooseState.None;
                    }
                    break;
            }
        }

        // ---- Updates ----

        public override void Update()
        {
            base.Update();
            EnsureThumbnails();
            mBackdrop.Update();
            mStage.Update();
            mExit.Update();
            UpdateChoose();
            UpdateMarquee();
            UpdatePanels();
            // The sidebar slides in from the right (speed -= 0.1, *= -0.1 on arrival), to 748 + 1000 * exit.
            float aSideTarget = SIDE_REST_X + mExit.mValue * 1000;
            mSideVel -= 0.1f;
            mSideX += mSideVel;
            if (mSideX <= aSideTarget)
            {
                mSideX = aSideTarget;
                mSideVel *= -0.1f;
            }
            PlaceButtons();
            mReel.Update(LanDuel.sLobbyLevel ?? LanDuel.LobbyInfoName, 178, LanDuel.IsHost, LanDuel.sLobbyRandom);
            FilmDebug();
            // The duel starts once the curtains are open again and the panels are off the top (0x30a: lowest < -100).
            if (mExiting && !mExitDone && mStage.mValue < 0.001f && mPanels[1].mY + PANEL_H < -100)
            {
                mExitDone = true;
                LanDuel.LobbyExitDone();
            }
            MarkDirty();
        }

        /// <summary>
        /// DuelPlayerWidget update (0x30fb38, 0x2d1854) and the lobby's stacking (0x30a): each rises to the one above it (the
        /// host's to 154, less 1000 on the exit), speed -= 0.1 and *= -0.25 at the target; a change of ready state bobs
        /// it (20); the mouse coming over or leaving bobs it (+35 / -35, vf48).
        /// </summary>
        private void UpdatePanels()
        {
            float aTarget = PANEL_REST_Y - mExit.mValue * 1000;
            for (int i = 0; i < 2; i++)
            {
                Panel aPanel = mPanels[i];
                // The guest's panel isn't there until they join (it rises in from below, as the PS3's new player widget).
                if (i == 1 && !LanDuel.GuestPresent)
                {
                    aPanel.mY = 800;
                    aPanel.mVel = 0;
                    aPanel.mReady = false;
                    continue;
                }
                aPanel.mVel -= 0.1f;
                aPanel.mY += aPanel.mVel;
                if (aPanel.mY <= aTarget)
                {
                    aPanel.mY = aTarget;
                    aPanel.mVel *= -0.25f;
                }
                aTarget = aPanel.mY + PANEL_H;
                if (aPanel.mReady != LanDuel.sReady[i])
                {
                    aPanel.mReady = LanDuel.sReady[i];
                    aPanel.mClock = 0;
                    aPanel.mBob = 20;
                }
                bool anOver = Interactive && !MenuNav.ControllerActive && mWidgetManager != null &&
                    GetPanelRect(i).Contains(mWidgetManager.mLastMouseX - mX, mWidgetManager.mLastMouseY - mY);
                if (anOver != aPanel.mOver)
                {
                    aPanel.mOver = anOver;
                    aPanel.mClock = 0;
                    aPanel.mBob = anOver ? 35 : -35;
                    // Mouse/touch: the player pointed at stays selected after the pointer leaves (user, 2026-12-29);
                    // Selected falls back to this device's own player only if that player goes.
                    if (anOver) mSelected = i;
                }
                aPanel.mHover = anOver ? Math.Min(1, aPanel.mHover + 0.1f) : Math.Max(0, aPanel.mHover - 0.05f);
                aPanel.mClock += 0.3f;
                aPanel.mBob *= 0.89f;
            }
        }

        /// <summary>PartyMarquee vf10, mode 0 (the duel lobby's): lit bulbs fade (4 a frame), a pair sweeping out from the middle relit.</summary>
        private void UpdateMarquee()
        {
            for (int i = 0; i < mBulbs.Length; i++)
            {
                mBulbs[i] = Math.Max(0, mBulbs[i] - 4);
            }
            mBulbPhase += 0.15f;
            if (mBulbPhase >= 9)
            {
                mBulbPhase -= 9;
            }
            int k = Math.Min(8, (int)mBulbPhase);
            mBulbs[8 - k] = 255;
            mBulbs[9 + k] = 255;
        }

        private TRect GetPanelRect(int theSlot)
        {
            return new TRect(PANEL_X, (int)mPanels[theSlot].mY - 10, 566, 166);
        }

        private TRect GetPlateRect(int theSlot)
        {
            // Placed in the art's cyan frame (x 39..173, y 75..139) as Peg Party's is in its own (x 37..171, y 23..88:
            // the plate at +1, +2 of the frame, 136x64).
            TRect aPanel = GetPanelRect(theSlot);
            return new TRect(aPanel.mX + 40, aPanel.mY + 77, 136, 64);
        }

        private TRect GetRandomRect()
        {
            return new TRect((int)mSideX + RANDOM_BOX.mX, RANDOM_BOX.mY, RANDOM_BOX.mWidth, RANDOM_BOX.mHeight);
        }

        private void PlaceButtons()
        {
            bool aShow = !MenuNav.ControllerActive && Interactive;
            // Inside the 4:3 safe area (the screen's middle 668 * 4 / 3); off Console as wide as the room left of the
            // sidebar allows (three of them), in the main menu button's proportions.
            int x = (mWidth - Constants.CONSOLE_MIN_VISIBLE_WIDTH) / 2 + 12;
            int aWidth = LanUi.RowButtonWidth(SIDE_REST_X - 12 - x, 3, 12, 0xa0);
            int aButtonH = LanUi.ButtonHeight(aWidth);
            int y = mHeight - aButtonH - 12;
            // Options is the host's only: a guest's Quit takes its place (tester, 2026-12-26).
            bool aHost = LanDuel.IsHost;
            foreach (LanButton aButton in aHost ? new[] { mReadyButton, mOptionsButton, mQuitButton } : new[] { mReadyButton, mQuitButton })
            {
                aButton.Resize(x, y, aWidth, aButtonH);
                aButton.SetVisible(aShow);
                x += aWidth + 12;
            }
            if (!aHost)
            {
                mOptionsButton.SetVisible(false);
            }
            mReadyButton.mLabel = SexyAppBase.Loc(LanDuel.sReady[LanDuel.LocalSlot] ? "Unready" : "Ready");
            TRect aBox = GetRandomRect();
            int aRandomW = LanUi.RowButtonWidth(aBox.mWidth - 12, 1, 0, 170), aRandomH = LanUi.ButtonHeight(aRandomW);
            mRandomButton.Resize(aBox.mX + (aBox.mWidth - aRandomW) / 2, aBox.mY + (aBox.mHeight - aRandomH) / 2, aRandomW, aRandomH);
            // (Only the host has it: the guests' box stays empty: tester, 2026-12-26.)
            mRandomButton.SetVisible(LanDuel.IsHost && !MenuNav.ControllerActive && mContents > 0 && !mExiting);
            mRandomButton.SetDisabled(!Interactive);
        }

        /// <summary>
        /// Debug aid: SEXY_LAN_FILM=folder saves a screenshot every 6 updates while the lobby animates (its entrance,
        /// Choose Level's fades, its exit), named by the update count, for checking the animations frame by frame.
        /// </summary>
        private static readonly string sFilmDir = Environment.GetEnvironmentVariable("SEXY_LAN_FILM");

        private int mFilmFrame;

        private void FilmDebug()
        {
            if (string.IsNullOrEmpty(sFilmDir))
            {
                return;
            }
            mFilmFrame++;
            bool anAnimating = mStage.mValue < 1 || mBackdrop.mValue < 1 || mExiting || mChoose != ChooseState.None ||
                (mContents > 0 && mContents < 1) || LanDuel.GuestPresent && mPanels[1].mY > PANEL_REST_Y + PANEL_H + 1 || mSideX > SIDE_REST_X + 1;
            if (anAnimating && mFilmFrame % 6 == 0)
            {
                DebugScript.RequestShot(System.IO.Path.Combine(sFilmDir, "f" + mFilmFrame.ToString("D4") + ".png"));
            }
        }

        // ---- Input ----

        public override void MouseDown(int x, int y, int theBtnNum, int theClickCount)
        {
            base.MouseDown(x, y, theBtnNum, theClickCount);
            if (!Interactive || GlobalStaticVars.gSexyAppBase.GetDialogCount() != 0)
            {
                return;
            }
            // The host's Random Level box, and the local player's ready plate.
            if (LanDuel.IsHost && !mRandomButton.mVisible && GetRandomRect().Contains(x, y))
            {
                Act(ID_RANDOM);
            }
            else if (GetPlateRect(LanDuel.LocalSlot).Contains(x, y))
            {
                Act(ID_READY);
            }
            else if (LanDuel.IsHost && LanDuel.GuestPresent && GetPanelRect(1).Contains(x, y))
            {
                ShowPlayer(1);
            }
        }

        /// <summary>The host's popup for the guest: Kick, Ban, Cancel (in place of the PS3's Show Gamer Card).</summary>
        private void ShowPlayer(int theSlot)
        {
            if (!LanDuel.IsHost || theSlot != 1 || !LanDuel.GuestPresent || mExiting || mChoose != ChooseState.None)
            {
                return;
            }
            string aName = LanDuel.Session?.mPeerName ?? "";
            LanPlayerDialog.Show(aName, aBan => LanDuel.Kick(aName, aBan));
        }

        private void StepSelection(int theDir)
        {
            int aSlot = Selected + theDir;
            if (aSlot < 0 || aSlot > 1 || aSlot == 1 && !LanDuel.GuestPresent)
            {
                return;
            }
            mSelected = aSlot;
            mPanels[aSlot].mClock = 0;
            mPanels[aSlot].mBob = 35;
            ConsoleUISounds.Play("tonelo", 5);
        }

        private const int ID_RANDOM = 3;

        private void Act(int theId)
        {
            if (!Interactive || GlobalStaticVars.gSexyAppBase.GetDialogCount() != 0)
            {
                return;
            }
            switch (theId)
            {
                case ID_READY:
                    LanDuel.ToggleReady();
                    break;
                case ID_OPTIONS:
                    LanDuel.ShowOptions();
                    break;
                case ID_QUIT:
                    LanDuel.Leave();
                    break;
                case ID_RANDOM:
                    LanDuel.HostRandomLevel();
                    break;
            }
        }

        NavTarget INavHandler.NavDefault() => NavTarget.None;

        bool INavHandler.NavAction(NavAction theAction)
        {
            switch (theAction)
            {
                // PS3/Xbox: Cross is always Ready (nothing once ready); Circle is Quit, or Unready once ready.
                case NavAction.Confirm:
                    if (!LanDuel.sReady[LanDuel.LocalSlot])
                    {
                        Act(ID_READY);
                    }
                    break;
                case NavAction.Back:
                    Act(LanDuel.sReady[LanDuel.LocalSlot] ? ID_READY : ID_QUIT);
                    break;
                case NavAction.Up:
                case NavAction.Down:
                    if (Interactive && GlobalStaticVars.gSexyAppBase.GetDialogCount() == 0)
                    {
                        StepSelection(theAction == NavAction.Up ? -1 : 1);
                    }
                    break;
                case NavAction.Extra:
                    if (Interactive && GlobalStaticVars.gSexyAppBase.GetDialogCount() == 0)
                    {
                        ShowPlayer(Selected);
                    }
                    break;
                case NavAction.Triangle:
                    if (LanDuel.IsHost)
                    {
                        Act(ID_OPTIONS);
                    }
                    break;
                case NavAction.PageRight:
                    if (LanDuel.IsHost)
                    {
                        Act(ID_RANDOM);
                    }
                    break;
            }
            return true;
        }

        // ---- Drawing ----

        public override void Draw(Graphics g)
        {
            Graphics aWide = g.Create();
            aWide.ClearClipRect();
            aWide.SetColorizeImages(false);
            // What was on screen (the menu's mural) darkening to black under the stage (the backdrop fader).
#if PEGGLE_CONSOLE
            ConsoleMural.Draw(aWide);
#endif
            TRect aWindow = LanUi.WindowRect;
            aWide.SetColor(SexyUtil.MakeColor(0x000000, mBackdrop.Alpha));
            aWide.FillRect(aWindow.mX - 4, aWindow.mY - 4, aWindow.mWidth + 8, aWindow.mHeight + 8);
            aWide.SetColor(SexyUtil.MakeColor(0xffffff));
            DrawCurtains(aWide);
            int aContents = (int)(mContents * 255);
            if (aContents > 0)
            {
                DrawPanels(aWide, aContents);
                DrawSidebar(aWide, aContents);
                DrawMarquee(aWide, aContents);
            }
            if (mChoose == ChooseState.None && !mExiting)
            {
                DrawHelpBar(g);
            }
            if (aContents > 0)
            {
                // Over the help bar's pipe, which crosses the machine's foot (tester, 2026-12-26).
                DrawRoomAddress(aWide, aContents);
            }
        }

        /// <summary>Port addition: "Room IP:" and the address others type into Join a Match's Address.</summary>
        private void DrawRoomAddress(Graphics g, int theAlpha)
        {
            int aCenter = (int)mSideX - 3 + (53 + 242) / 2;
            Font aClockFont = LanUi.F12;
            Font aFont = LanUi.F16;
            g.PushState();
            g.SetColorizeImages(true);
            g.SetFont(aClockFont);
            g.SetColor(SexyUtil.MakeColor(0xa5e0ff, theAlpha));
            DrawCentered(g, aClockFont, SexyAppBase.Loc("Room IP:"), aCenter, 0x1fe, 170);
            g.SetFont(aFont);
            g.SetColor(SexyUtil.MakeColor(0xffffff, theAlpha));
            DrawCentered(g, aFont, LanDuel.RoomAddress, aCenter, 0x218, 170);
            g.PopState();
        }

        /// <summary>DuelLobby vf14: the curtains close in (PC space, from the screen's (-0xd0, -0x22)); theAlpha for Choose Level's fade.</summary>
        public void DrawCurtains(Graphics g, int theAlpha = 255)
        {
            g.PushState();
            // Wider than 16:9 the 1186x668 stage zooms about the window's middle to fill its width, like the other
            // backdrops; narrower, the window already crops it (tester, 2026-12-26).
            TRect aWindow = LanUi.WindowRect;
            // (A taller window than the stage's 1186x668, the iPad's 4:3, zooms to fill its height instead, cropping the
            // sides as a 4:3 Console screen does: user, 2026-12-27.)
            // The stage (PC space's (-0xd0, -0x22), 1186x668) zooms about its own middle until it covers the window
            // whole: about the window's, a stage off its middle (iPhone, its 800 at the 960's centre) leaves a strip.
            float aStageX = Constants.CONSOLE_PC_ORIGIN_X - 0xd0, aStageY = Constants.CONSOLE_PC_ORIGIN_Y - 0x22;
            float aCx = aStageX + 593, aCy = aStageY + 334;
            float aHalfW = Math.Max(aCx - aWindow.mX, aWindow.mX + aWindow.mWidth - aCx);
            float aHalfH = Math.Max(aCy - aWindow.mY, aWindow.mY + aWindow.mHeight - aCy);
            float aZoom = Math.Max(1f, Math.Max((aHalfW + 1) / 593f, (aHalfH + 1) / 334f));
            bool aZoomed = aZoom > 1.001f;
            if (aZoomed)
            {
                LanDraw.PushScale(g, aZoom, aZoom, aCx, aCy);
            }
            g.Translate(Constants.CONSOLE_PC_ORIGIN_X, Constants.CONSOLE_PC_ORIGIN_Y);
            g.SetColorizeImages(theAlpha < 255);
            g.SetColor(SexyUtil.MakeColor(0xffffff, theAlpha));
            Image aCurtain = Img("images/party/curtain");
            if (aCurtain != null)
            {
                int s = (int)((1 - mStage.Window(0.4f, 1.0f)) * aCurtain.mWidth);
                g.DrawImage(aCurtain, -0xd0 - s, -0x22);
                g.DrawImageMirror(aCurtain, s + 400, -0x22, true);
            }
            Image aSide = Img("images/party/side_curtain");
            if (aSide != null)
            {
                int s = (int)((1 - mStage.Window(0.1f, 0.5f)) * aSide.mWidth);
                g.DrawImage(aSide, -0xd0 - s, -0x22);
                g.DrawImageMirror(aSide, s - aSide.mWidth + 0x3d2, -0x22, true);
            }
            Image aTop = Img("images/party/top_curtain");
            if (aTop != null)
            {
                g.DrawImage(aTop, -0xd0, -0x22 - (int)((1 - mStage.Window(0.0f, 0.25f)) * aTop.mHeight));
            }
            if (aZoomed)
            {
                Graphics.PopTransform();
            }
            g.PopState();
        }

        /// <summary>PartyMarquee vf14: the arc, its bulbs (additive rim lights) and the DUEL LOBBY header; it drops in (0.8..1).</summary>
        private void DrawMarquee(Graphics g, int theAlpha)
        {
            Image aMarquee = Img("images/party/marque");
            if (aMarquee == null)
            {
                return;
            }
            int x = 0x260 - aMarquee.mWidth / 2;
            int y = -(int)(aMarquee.mHeight * (1 - mStage.Window(0.8f, 1.0f)));
            g.PushState();
            g.SetColorizeImages(true);
            g.SetColor(SexyUtil.MakeColor(0xffffff, theAlpha));
            g.DrawImage(aMarquee, x, y);
            Image aBulb = Img("images/luckyspin/rimlight");
            if (aBulb != null)
            {
                g.SetDrawMode(Graphics.DrawMode.DRAWMODE_ADDITIVE);
                for (int i = 0; i < 18; i++)
                {
                    if (mBulbs[i] <= 0)
                    {
                        continue;
                    }
                    g.SetColor(SexyUtil.MakeColor(0xffffff, mBulbs[i] * theAlpha / 255));
                    g.DrawImage(aBulb, x + BULBS[i * 2] - (aBulb.mWidth / 2 + 2), y + BULBS[i * 2 + 1] - (aBulb.mHeight / 2 + 4));
                }
                g.SetDrawMode(Graphics.DrawMode.DRAWMODE_NORMAL);
            }
            Image aHeader = Img("images/party/duel_header");
            if (aHeader != null)
            {
                g.SetColor(SexyUtil.MakeColor(0xffffff, theAlpha));
                g.DrawImage(aHeader, x + (aMarquee.mWidth - aHeader.mWidth) / 2, y);
            }
            g.PopState();
        }

        /// <summary>
        /// DuelPlayerWidget vf14: the panel (glossy for this device's own player) bobbing and squashed (0x2d3ea8, as the
        /// menu buttons), the name, the HOST badge, the ready plate and WINS / SCORE.
        /// </summary>
        private void DrawPanels(Graphics g, int theAlpha)
        {
            Image aPanelArt = Img("images/duel/duel_player");
            Image aBadge = Img("images/party/hostbadge");
            Image aPlate = Img("images/party/readybutton");
            Font aBig = LanUi.F24;
            Font aSmall = LanUi.F16;
            for (int aSlot = 0; aSlot < 2; aSlot++)
            {
                if (aSlot == 1 && !LanDuel.GuestPresent)
                {
                    continue;
                }
                Panel aPanel = mPanels[aSlot];
                TRect aRect = GetPanelRect(aSlot);
                int x = aRect.mX;
                int y = aRect.mY;
                // The bob (sin(clock) * bob * 0.5) and the squash (amplitude from the bob, as BigMenuButton's).
                float aBobAbs = Math.Abs(aPanel.mBob);
                float anAmp = (aBobAbs >= 1.0f ? -1.0f : -aBobAbs) * Math.Min(aPanel.mClock, 1.0f);
                float aFreq = aBobAbs < 1.0f ? aBobAbs * 3.0f + 1.0f : 4.0f;
                float aPhase = aFreq * aPanel.mClock * 0.1f;
                float aSX = anAmp * 0.025f * (float)Math.Sin(aPhase) + 1.0f;
                float aSY = anAmp * 0.15f * (float)Math.Sin(aPhase - 3.14f) + 1.0f;
                int aBobY = (int)(Math.Sin(aPanel.mClock) * aPanel.mBob * 0.5f);
                g.PushState();
                g.Translate(0, aBobY);
                LanDraw.PushScale(g, aSX, aSY, x + 283, y + 83);
                g.SetColorizeImages(true);
                g.SetColor(SexyUtil.MakeColor(0xffffff, theAlpha));
                if (aPanelArt != null)
                {
                    int aCelH = aPanelArt.mHeight / 2;
                    g.DrawImage(aPanelArt, x, y, new TRect(0, aSlot == Selected ? aCelH : 0, aPanelArt.mWidth, aCelH));
                }
                if (aSlot == 0 && aBadge != null)
                {
                    g.DrawImage(aBadge, x + 487, y + 20);
                }
                if (aPlate != null)
                {
                    int aCelW = aPlate.mWidth / 2;
                    TRect aPlateRect = GetPlateRect(aSlot);
                    g.DrawImage(aPlate, aPlateRect, new TRect(LanDuel.sReady[aSlot] ? aCelW : 0, 0, aCelW, aPlate.mHeight));
                }
                // DuelPlayerWidget vf14 (0x310c74) draws them in one frame: the name at (10, 70), WINS: at (145, 148) and
                // SCORE: at (290, 148); here from WINS:'s place in the panel (TEXT_X/Y: the PS3's (145, 148)).
                const int TEXT_X = 200 - 145, TEXT_Y = 151 - 148;
                g.SetFont(aBig);
                g.SetColor(SexyUtil.MakeColor(0xffffff, theAlpha));
                g.DrawString(LanDuel.GetName(aSlot), x + TEXT_X + 10, y + TEXT_Y + 70);
                g.SetFont(aSmall);
                g.DrawString(SexyAppBase.Loc("WINS: ") + LanDuel.sWins[aSlot], x + TEXT_X + 145, y + TEXT_Y + 148);
                g.DrawString(SexyAppBase.Loc("SCORE: ") + SexyUtil.CommaSeperate(LanDuel.sScores[aSlot]), x + TEXT_X + 290, y + TEXT_Y + 148);
                Graphics.PopTransform();
                g.PopState();
            }
        }

        /// <summary>
        /// DuelLobbyOptions vf14: the machine (stretched to 296x668), the level in its window, "Random Level" with R1 for
        /// the host, and the Shot Clock limit.
        /// </summary>
        private void DrawSidebar(Graphics g, int theAlpha)
        {
            int x = (int)mSideX;
            Color aWhite = SexyUtil.MakeColor(0xffffff, theAlpha);
            g.PushState();
            g.SetColorizeImages(true);
            g.SetColor(aWhite);
            // The level preview fills the machine's window, under the machine (its outline goes over the preview's
            // edges), and its name (and "Random") over its foot, on top.
            // (The machine's window, measured from its art's alpha (sidebar_.gif x 28..275, y 178..356, its soft inner
            // shadow included so no background shows along the left and top), drawn at (x - 3, -26).)
            TRect aPreview = new TRect(x + 25, 152, 248, 178);
            LevelInfo aLevel = LanDuel.GetLobbyLevel();
            Font aFont = LanUi.F16;
            string aName = null;
            if (aLevel != null)
            {
                g.SetColor(aWhite);
                EnsureThumbnails();
                SexyUtil.DrawLevelThumbnail(g, aLevel.mStage, aLevel.mLevel, aPreview);
                aName = aLevel.mDisplayName.Length != 0 ? aLevel.mDisplayName : aLevel.mName;
            }
            else if (LanDuel.LobbyInfoName != null)
            {
                // A custom level this device lacks: the thumbnail and name the host sent (the level itself comes at the start).
                g.SetColor(new Color(0, 0, 0, theAlpha));
                g.FillRect(aPreview);
                Image aThumb = LanDuel.GetLobbyInfoThumbnail(aPreview.mWidth, aPreview.mHeight);
                g.SetColor(aWhite);
                if (aThumb != null)
                {
                    g.DrawImage(aThumb, aPreview, new TRect(0, 0, aThumb.mWidth, aThumb.mHeight));
                }
                aName = LanDuel.LobbyInfoName;
            }
            // A new level rolls in (LevelSelectButton 0x36f8ac: the question-mark reel).
            mReel.Draw(g, aPreview, theAlpha);
            // LevelSelectButton 0x370264: DLG_GLOSS at alpha 0x8f over the level (the glass), before the frame.
            Image aGloss = aLevel != null || LanDuel.LobbyInfoName != null ? ConsoleRes.GetImage("IMAGE_DLG_GLOSS") : null;
            if (aGloss != null)
            {
                g.SetColor(SexyUtil.MakeColor(0xffffff, theAlpha * 0x8f / 255));
                g.DrawImage(aGloss, aPreview, new TRect(0, 0, aGloss.mWidth, aGloss.mHeight));
            }
            // The machine at its own size from the PS3 frame's top (y -26 here), as the user's PS3 screenshot shows it.
            g.SetColor(aWhite);
            Image aSidebar = Img("images/party/sidebar");
            if (aSidebar != null)
            {
                g.DrawImage(aSidebar, x - 3, -26);
            }
            g.SetFont(aFont);
            g.SetColor(aWhite);
            if (aName != null)
            {
                int aLineY = aPreview.mY + aPreview.mHeight - 8;
                DrawCentered(g, aFont, aName, aPreview.mX + aPreview.mWidth / 2, aLineY, aPreview.mWidth - 8);
                if (LanDuel.sLobbyRandom)
                {
                    DrawCentered(g, aFont, SexyAppBase.Loc("Random"), aPreview.mX + aPreview.mWidth / 2, aLineY - aFont.GetHeight() + 4, aPreview.mWidth - 8);
                }
            }
            else
            {
                DrawCentered(g, aFont, SexyAppBase.Loc("Waiting for the host..."),
                    aPreview.mX + aPreview.mWidth / 2, aPreview.mY + aPreview.mHeight / 2, aPreview.mWidth - 8);
            }
            // (The host's alone: tester, 2026-12-26. With the pointer it's the Random Level button instead, which draws
            // itself.)
            if (LanDuel.IsHost && !mRandomButton.mVisible)
            {
                // R1 at (60, 355) (the PS3's IMAGE_PS3_R1_BUTTON; here the pad's own shoulder art, fitted to 40) and the
                // label beside it, centred in the box's height. Without a pad, the label alone, centred in the box.
                TRect aBox = GetRandomRect();
                // (The PS3 writes it in two lines: "Random" over "Level".)
                string aLabel = LanUi.TwoLines(SexyAppBase.Loc("Random Level"));
                int aTextLeft = aBox.mX + 8;
                TRect aSrc = new TRect();
                Image aR1 = LanUi.PadShoulder(5, out aSrc);
                if (aR1 != null && aSrc.mWidth > 0)
                {
                    float aFit = Math.Min(40f / aSrc.mWidth, 40f / aSrc.mHeight);
                    int aW = (int)(aSrc.mWidth * aFit);
                    int aH = (int)(aSrc.mHeight * aFit);
                    g.SetColor(aWhite);
                    g.DrawImage(aR1, new TRect(x + 0x3c, aBox.mY + (aBox.mHeight - aH) / 2, aW, aH), aSrc);
                    aTextLeft = x + 0x3c + aW + 10;
                }
                // The two lines centred right of R1 and on the box's middle, level with the glyph (tester, 2026-12-26).
                g.SetColor(aWhite);
                g.SetFont(aFont);
                aTextLeft = Math.Max(aTextLeft, x + 100);
                int aTextCenter = (aTextLeft + aBox.mX + aBox.mWidth - 4) / 2;
                int aLine = aFont.GetLineSpacing();
                int aCap = aFont.GetAscent() - aFont.GetAscentPadding();
                int aFirst = aBox.mY + aBox.mHeight / 2 - aLine / 2 + aCap / 2;
                string[] aLines = aLabel.Split('\n');
                for (int i = 0; i < aLines.Length; i++)
                {
                    DrawCentered(g, aFont, aLines[i], aTextCenter, aFirst + i * aLine, aBox.mX + aBox.mWidth - 4 - aTextLeft);
                }
            }
            // (PS3 0x3c9720 centres them on (width - 0x7f) / 2 + 0x34 of its options widget; here the machine's art
            // is drawn from x - 3, so that's its lower window's middle: the dark screen spans art x 53..242.)
            int aCenter = x - 3 + (53 + 242) / 2;
            Font aClockFont = LanUi.F12;
            g.SetFont(aClockFont);
            g.SetColor(SexyUtil.MakeColor(0xa5e0ff, theAlpha));
            DrawCentered(g, aClockFont, SexyAppBase.Loc("Shot Clock Limit:"), aCenter, 0x1d1, 170);
            g.SetFont(aFont);
            g.SetColor(aWhite);
            DrawCentered(g, aFont, LanDuel.ShotClockText(LanDuel.sShotClock), aCenter, 0x1eb, 170);
            g.PopState();
        }

        private static void DrawCentered(Graphics g, Font theFont, string theText, int theCenter, int theY, int theMaxWidth)
        {
            int aWidth = theFont.StringWidth(theText);
            float aScale = aWidth > theMaxWidth ? theMaxWidth / (float)aWidth : 1.0f;
            LanDraw.PushScale(g, aScale, 1.0f, theCenter, theY);
            g.DrawString(theText, theCenter - aWidth / 2, theY);
            Graphics.PopTransform();
        }

        private void DrawHelpBar(Graphics g)
        {
            // (No help bar off Console: the lobby's own buttons do it.)
#if PEGGLE_CONSOLE
            if (mStage.mValue < 1)
            {
                return;
            }
            // (PS3/Xbox: A Ready, B Quit, X Show Gamer Card; once ready, Ready fades and Quit reads Unready, in place.)
            bool aReady = LanDuel.sReady[LanDuel.LocalSlot];
            bool[] aDim = { aReady };
            string aBack = aReady ? "Unready" : "Quit";
            if (LanDuel.IsHost)
            {
                ConsoleHelpBar.DrawInPlace(g, mHeight, aDim, (0, "Ready"), (1, aBack), (2, "Kick Player"), (3, "Options"));
            }
            else
            {
                ConsoleHelpBar.DrawInPlace(g, mHeight, aDim, (0, "Ready"), (1, aBack));
            }
#endif
        }
    }
}
