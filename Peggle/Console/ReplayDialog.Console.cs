#if PEGGLE_CONSOLE
using System;
using Microsoft.Xna.Framework;

namespace Sexy
{
    public partial class ReplayDialog
    {
        /// <summary>Its controls are drawn on the frame: they zoom with the board (PC Board Zoom).</summary>
        public override float GetScreenZoom(out float theFromX, out float theFromY, out float theToX, out float theToY)
        {
            return mBoard.GetScreenZoom(out theFromX, out theFromY, out theToX, out theToY);
        }

        private DataWriter mConsoleSavedReplay;

        /// <summary>A button held on any pad (the board doesn't take the pad while a replay is up).</summary>
        private static bool ConsolePadHeld(Microsoft.Xna.Framework.Input.Buttons theButton)
        {
            return PadPlayers.AnyHeld(theButton);
        }

        /// <summary>
        /// As on PS3 (help_page7_panel2): Cross held while a replay plays is slow motion (Square held fast-forwards, IsFast),
        /// started and ended the way the iPhone's held touch does.
        /// </summary>
        private void UpdateConsolePadSlowMo()
        {
            bool aHeld = mBoard.mLogicMgr.mMuteLoops && ConsolePadHeld(Microsoft.Xna.Framework.Input.Buttons.A);
            if (aHeld != mFlag140)
            {
                mFlag140 = aHeld;
                mBoard.SetSlowMo(aHeld, 0xfa);
            }
        }

        // User-requested PC Nights pointer controls in the console fever-meter recess:
        // the original green Instant Replay image, then purple Save (unsaved shots only) and Done.
        private void CreateConsoleControls()
        {
            mClip = false;
            RemoveWidget(mPlayButton);
            RemoveWidget(mFFwdButton);
            RemoveWidget(mDoneButton);
            mPlayButton.Dispose();
            mFFwdButton.Dispose();
            mDoneButton.Dispose();
            mPlayButton = SexyUtil.MakeEmbeddedButton(REPLAY_BUTTON_PLAY, this,
                ConsoleRes.GetImage("IMAGE_DLG_PC_INSTANTREPLAY"), false);
            // Hovering fades in the lit cel, as Save and Done fade into theirs.
            mPlayButton.mOverRect = mPlayButton.mDownRect;
            mFFwdButton = MakeConsoleRoundButton(REPLAY_BUTTON_SAVE, "Save");
            mDoneButton = MakeConsoleRoundButton(REPLAY_BUTTON_DONE, "Done");
            AddWidget(mPlayButton);
            AddWidget(mFFwdButton);
            AddWidget(mDoneButton);
            // The frame draws them (DrawConsoleControls).
            mPlayButton.SetDraw(false);
            mFFwdButton.SetDraw(false);
            mDoneButton.SetDraw(false);
            CreateConsoleTouchControls();
            SyncConsoleControls();
        }

        // ---- Port addition (Console, user, 2026-12-28): with a finger, the iPad's three replay buttons ----
        // (Play, Save, Stop) on its replay backing (IMAGE_INT_REPLAY_BGD), as the iPad puts them in its Ball-o-tron's
        // wheel slot: the backing at (936, 243) of its 1024x768, the buttons at (+3, +20 / +147 / +269) in it. Here
        // at the board's PC scale (600 / 768), centred on the fever meter's column at the iPad's height, over the
        // fire button. The same ids as the pointer's buttons, so ButtonDepress works them alike.

        private ThunderButton mTouchPlayButton, mTouchSaveButton, mTouchDoneButton;

        /// <summary>The fever meter column's centre (board x) and the backing's top (board y, the iPad's 243 / 768).</summary>
        private const int TOUCH_COLUMN_X = 766, TOUCH_BACKING_Y = 190;

        private static readonly int[] TOUCH_BUTTON_Y = { 20, 147, 269 };
        private const int TOUCH_BUTTON_X = 3;

        private static bool ConsoleTouch => !MenuNav.ControllerActive && !InputText.PCControls;

        private static int TouchScaled(int theValue) => (int)Math.Round(theValue * Board.CONSOLE_TOUCH_SCALE);

        private void CreateConsoleTouchControls()
        {
            mTouchPlayButton = MakeTouchButton(REPLAY_BUTTON_PLAY, Res.IMAGE_IP_PLAYBUTTON);
            mTouchSaveButton = MakeTouchButton(REPLAY_BUTTON_SAVE, Res.IMAGE_IP_SAVEBUTTON);
            mTouchDoneButton = MakeTouchButton(REPLAY_BUTTON_DONE, Res.IMAGE_IP_STOPBUTTON);
        }

        private ThunderButton MakeTouchButton(int theId, Image theImage)
        {
            if (theImage == null)
            {
                return null;
            }
            ThunderButton aButton = SexyUtil.MakeEmbeddedButton(theId, this, theImage, false);
            aButton.Resize(0, 0, TouchScaled(theImage.GetCelWidth()), TouchScaled(theImage.GetCelHeight()));
            aButton.SetDraw(false);
            aButton.mNavIgnore = true;
            AddWidget(aButton);
            return aButton;
        }

        private Image TouchBacking => Res.IMAGE_INT_REPLAY_BGD;

        /// <summary>The backing's rect on the board (the dialog's place with touch).</summary>
        public TRect GetConsoleTouchRect()
        {
            Image aBacking = TouchBacking;
            int aW = TouchScaled(aBacking?.mWidth ?? 75), aH = TouchScaled(aBacking?.mHeight ?? 370);
            return new TRect(TOUCH_COLUMN_X - aW / 2, TOUCH_BACKING_Y, aW, aH);
        }

        public bool UsesConsoleTouchControls => ConsoleTouch && mTouchPlayButton != null;

        private void SetTouchVisible(bool theTouch)
        {
            mTouchPlayButton?.SetVisible(theTouch);
            mTouchDoneButton?.SetVisible(theTouch);
            mTouchSaveButton?.SetVisible(theTouch && ConsoleCanSave);
        }

        private void LayoutTouchControls()
        {
            ThunderButton[] aButtons = { mTouchPlayButton, mTouchSaveButton, mTouchDoneButton };
            for (int i = 0; i < 3; i++)
            {
                aButtons[i]?.Move(TouchScaled(TOUCH_BUTTON_X), TouchScaled(TOUCH_BUTTON_Y[i]));
            }
        }

        private void DrawTouchControls(Graphics g)
        {
            g.Translate(mX - mBoard.mX, mY - mBoard.mY);
            g.SetFastStretch(false);
            Image aBacking = TouchBacking;
            if (aBacking != null)
            {
                g.DrawImage(aBacking, new TRect(0, 0, mWidth, mHeight), new TRect(0, 0, aBacking.mWidth, aBacking.mHeight));
            }
            foreach (ThunderButton aButton in new[] { mTouchPlayButton, mTouchSaveButton, mTouchDoneButton })
            {
                if (aButton == null || !aButton.mVisible)
                {
                    continue;
                }
                Image anImage = aButton.mComponentImage;
                g.DrawImage(anImage, new TRect(aButton.mX, aButton.mY, aButton.mWidth, aButton.mHeight),
                    anImage.GetCelRect(aButton.mIsDown && anImage.mNumRows > 1 ? 1 : 0));
            }
            g.Translate(-(mX - mBoard.mX), -(mY - mBoard.mY));
        }

        private ThunderButton MakeConsoleRoundButton(int id, string label)
        {
            Image image = ConsoleRes.GetImage("IMAGE_DLG_PURPLEBUTTON");
            int size = image.GetCelHeight();
            var button = new ThunderButton(image, id, this);
            button.mNormalRect = image.GetCelRect(0);
            button.mOverRect = image.GetCelRect(1);
            button.mDownRect = image.GetCelRect(2);
            button.Resize(0, 0, size, size);
            button.mLabel = SexyAppBase.Loc(label).ToLowerInvariant();
            // Deluxe's purple-button palette (normal/hover/pressed): pink fill,
            // purple gradient and outline, rather than the font's default cyan.
            button.SetFont(Res.FONT_BUTTON);
            button.mFontColor = 10;
            button.SetColor(0, Color.White);
            button.SetColor(1, Color.White);
            button.SetClickSound(Res.SOUND_BUTTON1);
            return button;
        }

        private DataWriter GetConsoleReplay() => mBoard.mReplayWriters.Count > 0 ? mBoard.mReplayWriters[0] : null;

        private bool ConsoleCanSave => !mBoard.mIsReplay && GetConsoleReplay() != null
            && GetConsoleReplay() != mConsoleSavedReplay;


        // PC Nights replay dialog 0x4c52d0 / 0x4c55c0: complete 75px top and
        // 73px plates, overlapping by two pixels. Done keeps the console housing (the recess behind it) as its plate.
        private const int FIRST_BUTTON_STEP = 73;
        private const int NEXT_BUTTON_STEP = 71;
        private int GetConsoleControlsHeight() => UsesConsoleTouchControls ? GetConsoleTouchRect().mHeight
            : FIRST_BUTTON_STEP + (ConsoleCanSave ? NEXT_BUTTON_STEP : 0) + 51;

        // Port addition: how far Instant Replay and Save still sit below their places. They open from the recess,
        // covering Done, and slide up to reveal it; Done itself stays put (the dialog no longer scrolls in).
        private int mConsoleReveal;

        private int GetConsoleDoneY() => FIRST_BUTTON_STEP + (ConsoleCanSave ? NEXT_BUTTON_STEP : 0);

        public void StartConsoleReveal()
        {
            GlobalStaticVars.gSexyAppBase.PlaySample(Res.SOUND_DIALOG_MOVE);
            mConsoleReveal = GetConsoleDoneY() - (ConsoleCanSave ? FIRST_BUTTON_STEP : 0);
            LayoutConsoleControls();
        }

        private void UpdateConsoleReveal()
        {
            if (mConsoleReveal > 0)
            {
                mConsoleReveal = Math.Max(0, mConsoleReveal - Math.Max(2, mConsoleReveal / 5));
            }
        }

        private void SyncConsoleControls()
        {
            if (mPlayButton == null) return;
            bool touch = UsesConsoleTouchControls;
            bool pointer = !MenuNav.ControllerActive && !touch;
            SetTouchVisible(touch);
            mPlayButton.SetVisible(pointer);
            mDoneButton.SetVisible(pointer);
            mFFwdButton.SetVisible(pointer && ConsoleCanSave);
            LayoutConsoleControls();
            if (mWidgetManager != null && mHeight != GetConsoleControlsHeight()) mBoard.PositionReplayDialog();
        }

        private void LayoutConsoleControls()
        {
            if (mPlayButton == null) return;
            LayoutTouchControls();
            mPlayButton.Move(0, mConsoleReveal);
            mFFwdButton.Move(0, FIRST_BUTTON_STEP + mConsoleReveal);
            mDoneButton.Move(0, GetConsoleDoneY());
        }

        // The dialog draws nothing itself: like HD's replay controls (InterfaceMgr.DrawReplayCtrls) the frame draws it
        // (DrawConsoleControls), so it zooms with the frame. The buttons stay live widgets for the mouse.
        private void DrawConsoleBackdrop(Graphics g)
        {
        }

        private static void DrawConsoleButton(Graphics g, ThunderButton theButton)
        {
            if (!theButton.mVisible) return;
            g.Translate(theButton.mX, theButton.mY);
            theButton.SetDraw(true);
            theButton.Draw(g);
            theButton.SetDraw(false);
            g.Translate(-theButton.mX, -theButton.mY);
        }

        /// <summary>The plates and buttons, in board space from the frame (InterfaceMgr.DrawConsoleFrame).</summary>
        public void DrawConsoleControls(Graphics g)
        {
            if (mPlayButton == null || MenuNav.ControllerActive) return;
            if (UsesConsoleTouchControls)
            {
                DrawTouchControls(g);
                return;
            }
            g.Translate(mX - mBoard.mX, mY - mBoard.mY);
            // While the others still cover it, Done goes under their plates.
            if (mConsoleReveal > 0) DrawConsoleButton(g, mDoneButton);
            Image top = ConsoleRes.GetImage("IMAGE_DLG_REPLAYTOP");
            Image segment = ConsoleRes.GetImage("IMAGE_DLG_REPLAYSEGMENT");
            if (top != null) g.DrawImage(top, -10, mPlayButton.mY - 10);
            if (mFFwdButton.mVisible && segment != null)
                g.DrawImage(segment, -10, mFFwdButton.mY - 10);
            DrawConsoleButton(g, mPlayButton);
            DrawConsoleButton(g, mFFwdButton);
            if (mConsoleReveal == 0) DrawConsoleButton(g, mDoneButton);
            g.Translate(-(mX - mBoard.mX), -(mY - mBoard.mY));
        }

    }
}
#endif
