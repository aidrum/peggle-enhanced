#if PEGGLE_CONSOLE
using System;
using System.Collections.Generic;

namespace Sexy
{
    /// <summary>
    /// Port addition (Console edition): the console's slider (BigMenuSlider; ctor 0x2d90c8, draw 0x2d5448). It is
    /// drawn as rows of IMAGE_DLG_SLIDER (330x200: the plate, the plate when hovered, the empty track and the
    /// filled track, 50 px each). The label sits on the plate's left (x 20, 160 wide, FONT_OVERLOAD16OUTLINE in
    /// the button gradients) and the track takes the right half. The orb (IMAGE_DLG_SLIDERORB, plain and hovered)
    /// runs from the middle - 10 to the right end - 50, 5 px above the top. It is used in steps of a tenth, with
    /// an orange glow when hovered (yellow when focused).
    /// </summary>
    internal sealed class BigMenuSlider : Slider
    {
        // PartyOptionsDialog uses six clock choices and fifteen round choices; other sliders keep tenths.
        public int mSteps = 10;

        public override bool NavAdjust(NavAction theAction)
        {
            if (mSteps == 10) return base.NavAdjust(theAction);
            if (theAction != NavAction.Left && theAction != NavAction.Right) return false;
            int steps = Math.Max(1, mSteps);
            SetValue((Math.Round(mVal * steps) + (theAction == NavAction.Right ? 1 : -1)) / steps);
            mListener.SliderVal(mId, mVal);
            return true;
        }

        public override bool DrawsNavHighlight => true;
        public string mLabel;

        private float mHover;

        private float mClock;

        public BigMenuSlider(int theId, SliderListener theListener, string theLabel) : base(null, null, theId, theListener)
        {
            mLabel = SexyAppBase.Loc(theLabel);
            mHeight = 0x32;
            // (Its glow reaches past the plate, as BigMenuButton's.)
            mClip = false;
        }

        public override void MouseEnter()
        {
            base.MouseEnter();
            ConsoleUISounds.Select(this, pointerEnter: !MenuNav.Active);
        }

        private bool IsFocused => mIsDown && mIsOver || MenuNav.IsPressing(this);

        /// <summary>Where the orb's left edge is for a value (0x2d5448).</summary>
        private int OrbX(double theVal)
        {
            return (int)(mWidth - 0x32 - (1.0 - theVal) * (mWidth * 0.5 - 0x28));
        }

        private double ValueAt(int x)
        {
            Image anOrb = ConsoleRes.GetImage("IMAGE_DLG_SLIDERORB");
            int aHalf = (anOrb?.mWidth ?? 65) / 2;
            double aSpan = mWidth * 0.5 - 0x28;
            return Math.Clamp(1.0 - (mWidth - 0x32 - (x - aHalf)) / aSpan, 0.0, 1.0);
        }

        public override void Update()
        {
            base.Update();
            if (MenuNav.IsHighlighted(this)) ConsoleUISounds.Select(this);
            mHover = (!MenuNav.Active && mIsOver) || MenuNav.IsHighlighted(this) || IsFocused ? Math.Min(mHover + 0.1f, 1.0f) : Math.Max(mHover - 0.05f, 0.0f);
            mClock += 0.3f;
            MarkDirty();
        }

        public override void MouseDown(int x, int y, int theMagicCode)
        {
            mDragging = true;
            SetValue(ValueAt(x));
            mListener.SliderVal(mId, mVal);
        }

        public override void MouseDrag(int x, int y)
        {
            if (!mDragging)
            {
                return;
            }
            double anOld = mVal;
            SetValue(ValueAt(x));
            if (mVal != anOld)
            {
                mListener.SliderVal(mId, mVal);
            }
        }

        public override void Draw(Graphics g)
        {
            Image aTrack = ConsoleRes.GetImage("IMAGE_DLG_SLIDER");
            if (aTrack == null)
            {
                return;
            }
            int aRowH = aTrack.mHeight / 4;
            TRect aRect = new TRect(0, 0, mWidth, mHeight);
            g.SetColorizeImages(false);
            // The empty track, the filled part up to the orb, then the plate over both.
            BigMenuButton.DrawStretchedBox(g, new TRect(0, aRowH * 2, aTrack.mWidth, aRowH), aRect, aTrack);
            Image anOrb = ConsoleRes.GetImage("IMAGE_DLG_SLIDERORB");
            int anOrbX = OrbX(mVal);
            int aFillW = anOrbX + (anOrb?.mWidth ?? 65) / 2;
            g.PushState();
            g.ClipRect(0, 0, aFillW, mHeight);
            BigMenuButton.DrawStretchedBox(g, new TRect(0, aRowH * 3, aTrack.mWidth, aRowH), aRect, aTrack);
            g.PopState();
            bool anOver = (!MenuNav.Active && mIsOver) || MenuNav.IsHighlighted(this) || IsFocused;
            BigMenuButton.DrawStretchedBox(g, new TRect(0, anOver ? aRowH : 0, aTrack.mWidth, aRowH), aRect, aTrack);

            float aGlow = mHover * (float)(Math.Sin(mClock * 0.1f) * 0.2f + 0.8f);
            Image aGlowImage = ConsoleRes.GetImage("IMAGE_INT_BIGDLGGLOW");
            if (aGlow > 0 && aGlowImage != null)
            {
                int aPadX = (aGlowImage.mWidth - 90) / 2;
                int aPadY = (aGlowImage.mHeight - mHeight) / 2;
                g.SetColorizeImages(true);
                g.SetDrawMode(Graphics.DrawMode.DRAWMODE_ADDITIVE);
                g.SetColor(SexyUtil.MakeColor(IsFocused ? 0xfaf60f : 0xf99122, (int)(aGlow * 255)));
                BigMenuButton.DrawStretchedBox(g, new TRect(-aPadX, -aPadY, mWidth + aPadX * 2, mHeight + aPadY * 2), aGlowImage);
                g.SetDrawMode(Graphics.DrawMode.DRAWMODE_NORMAL);
                g.SetColorizeImages(false);
            }

            Font aFont = Res.FONT_OVERLOAD16OUTLINE;
            if (aFont != null && !string.IsNullOrEmpty(mLabel))
            {
                int aTop = IsFocused ? 0xe0d806 : anOver ? 0x7abbdf : 0x213884;
                int aBottom = IsFocused || anOver ? 0xffffff : 0xd0dcff;
                int anAsc = aFont.GetAscent();
                int aTextY = ConsoleTextLayout.CenteredBaseline(aFont, mHeight);
                int aTextW = aFont.StringWidth(mLabel);
                // Translated labels must stay on the left plate, clear of the slider's track.
                int aLabelWidth = Math.Max(1, Math.Min(0xa0, mWidth / 2 - 25));
                float aScale = Math.Min(1.0f, aLabelWidth / (float)Math.Max(1, aTextW));
                int aTextX = 0x14 - (int)(mHover * 5.0f);
                if (aScale < 1.0f)
                {
                    g.SetScale(aScale, 1.0f, aTextX, aTextY);
                }
                BigMenuButton.DrawGradientString(g, aFont, mLabel, aTextX, aTextY, aTop, aBottom, 0xff);
                if (aScale < 1.0f)
                {
                    g.SetScale(1.0f, 1.0f, 0, 0);
                }
            }

            if (anOrb != null)
            {
                int aCelH = anOrb.mHeight / 2;
                g.SetColorizeImages(false);
                g.DrawImage(anOrb, anOrbX, -5, new TRect(0, anOver ? aCelH : 0, anOrb.mWidth, aCelH));
            }
        }
    }

    /// <summary>
    /// Port addition (Console edition): the console's checkbox (BigMenuCheckbox, draw 0x2d5d68). It is an orange
    /// dialog plate with the IMAGE_INT_BGCHECKBOX box on its left (plain, or ticked) and the label from x 0x4b.
    /// It glows like the dialog buttons.
    /// </summary>
    internal sealed class BigMenuCheckbox : Checkbox
    {
        public override bool DrawsNavHighlight => true;
        public string mLabel;

        private float mHover;

        private float mClock;

        public BigMenuCheckbox(int theId, CheckboxListener theListener, string theLabel) : base(null, null, theId, theListener)
        {
            mLabel = SexyAppBase.Loc(theLabel);
            mHeight = 0x32;
            // (Its glow reaches past the plate, as BigMenuButton's.)
            mClip = false;
        }

        public override void MouseDown(int x, int y, int clicks)
        {
            GlobalStaticVars.gSexyAppBase.PlaySample(Res.SOUND_BUTTON1);
            base.MouseDown(x, y, clicks);
        }

        public override void MouseEnter()
        {
            base.MouseEnter();
            ConsoleUISounds.Select(this, pointerEnter: !MenuNav.Active);
        }

        private bool IsFocused => mIsDown && mIsOver || MenuNav.IsPressing(this);

        public override void Update()
        {
            base.Update();
            if (MenuNav.IsHighlighted(this)) ConsoleUISounds.Select(this);
            mHover = (!MenuNav.Active && mIsOver) || MenuNav.IsHighlighted(this) || IsFocused ? Math.Min(mHover + 0.1f, 1.0f) : Math.Max(mHover - 0.05f, 0.0f);
            mClock += 0.3f;
            MarkDirty();
        }

        public override void Draw(Graphics g)
        {
            ConsoleSwitchRenderer.Draw(g, mWidth, mHeight, mLabel, mChecked,
                (!MenuNav.Active && mIsOver) || MenuNav.IsHighlighted(this), (mIsDown && mIsOver) || MenuNav.IsPressing(this), 1, mHover, mClock);
        }

    }

    /// <summary>The Console's list dialog: the shared one (LanListDialog), its rows the console's dialog buttons.</summary>
    internal abstract class ConsoleListDialog : LanListDialog
    {
        protected ConsoleListDialog(int theId, string theHeader) : base(theId, theHeader)
        {
        }
    }

    /// <summary>
    /// Port addition (Console edition): the console's pause menu (PauseMenuWidget, ctors 0x3abde0/0x3ad2f0; opened 440 wide as
    /// dialog 0x16, the board paused, by 0x283804; layout vf29 0x3a9c68, buttons vf88 0x3ab0a8). Under "PAUSED", a
    /// column of dialog buttons: Resume Game, Help &amp; Options, Leaderboards, Achievements, New Level (Restart
    /// Challenge in Challenge; Restart Level or Next Level in Adventure; hidden online), New Challenge (Challenge
    /// only) and Exit Game. It is the app's DIALOG_OPTIONS, so the shared code that finishes or kills the pause
    /// menu treats it as the PC one. The PC menu's actions are reused (OptionsDialog.DoNextLevel...). Leaderboards
    /// and Achievements are left out: the port's versions (Stats, Trophies) are menu screens that would end the game.
    /// Like the PC menu, replays and the demo have no level button.
    /// </summary>
    internal sealed class ConsolePauseDialog : ConsoleListDialog
    {
        private const int ID_RESUME = 0;
        private const int ID_NEXT_LEVEL = 1;
        private const int ID_NEW_CHALLENGE = 2;
        private const int ID_HELP_OPTIONS = 3;
        private const int ID_EXIT = 6;

        public ConsolePauseDialog() : base(DialogId.DIALOG_OPTIONS, "PAUSED")
        {
            mCloseOnButton = false;
            ThunderballApp app = (ThunderballApp)GlobalStaticVars.gSexyAppBase;
            AddRow(BigMenuButton.MakeDialogButton(ID_RESUME, this, "Resume Game"));
            AddRow(BigMenuButton.MakeDialogButton(ID_HELP_OPTIONS, this, "Help & Options"));
            if (app.mGameMode != GameMode.GAMEMODE_REPLAY && app.mGameMode != GameMode.GAMEMODE_DEMO && !LanParty.OnBoard && !LanDuel.Active)
            {
                AddRow(BigMenuButton.MakeDialogButton(ID_NEXT_LEVEL, this, OptionsDialog.NextLevelLabel(app, true)));
            }
            if (app.mGameMode == GameMode.GAMEMODE_CHALLENGE)
            {
                AddRow(BigMenuButton.MakeDialogButton(ID_NEW_CHALLENGE, this, "New Challenge"));
            }
            AddRow(BigMenuButton.MakeDialogButton(ID_EXIT, this, "Exit Game"));
        }

        protected override bool CloseOnStart => true;

        public override void ButtonDepress(int theId)
        {
            if (IsScrolling())
            {
                return;
            }
            ThunderballApp app = (ThunderballApp)GlobalStaticVars.gSexyAppBase;
            switch (theId)
            {
                case ID_RESUME:
                    Close();
                    break;
                case ID_HELP_OPTIONS:
                    app.DoConsoleSubOptions(new ConsoleHelpOptionsDialog());
                    break;
                case ID_NEXT_LEVEL:
                    OptionsDialog.DoNextLevel(app);
                    break;
                case ID_NEW_CHALLENGE:
                    OptionsDialog.DoNewChallenge(app);
                    break;
                case ID_EXIT:
                    app.DoConfirmMainMenuDialog();
                    break;
            }
        }

        /// <summary>Resumes: the app's FinishOptionsDialog slides it off and unpauses the board.</summary>
        protected override void Close()
        {
            ((ThunderballApp)GlobalStaticVars.gSexyAppBase).FinishOptionsDialog(true, true);
        }
    }

    /// <summary>
    /// Port addition (Console edition): the console's HELP &amp; OPTIONS dialog (HelpAndOptionsWidget, ctor 0x33eaa4,
    /// opened 440 wide by 0x280fb4): Sound Options, Color Options, How To Play, Credits, Legal and DONE, as dialog
    /// buttons. In this port Legal opens the port options (Extra Options), and Language follows it (the PC
    /// dialog's link); the PC dialog's Demo and Fullscreen (Alt+Enter) aren't on it.
    /// </summary>
    internal sealed class ConsoleHelpOptionsDialog : ConsoleListDialog
    {
        private const int ID_SOUND = 0;
        private const int ID_COLOR = 1;
        private const int ID_HELP = 2;
        private const int ID_CREDITS = 3;
        private const int ID_EXTRA = 4;
        private const int ID_LANGUAGE = 5;
        private const int ID_DONE = 6;

        public ConsoleHelpOptionsDialog() : base(DialogId.DIALOG_CONSOLE_HELP_OPTIONS, "HELP & OPTIONS")
        {
            mCloseOnButton = false;
            AddRow(BigMenuButton.MakeDialogButton(ID_SOUND, this, "Sound Options"));
            AddRow(BigMenuButton.MakeDialogButton(ID_COLOR, this, "Color Options"));
            AddRow(BigMenuButton.MakeDialogButton(ID_HELP, this, "How To Play"));
            AddRow(BigMenuButton.MakeDialogButton(ID_CREDITS, this, "Credits"));
            // Extra Options from the pause menu too (user, 2026-12-28); Language only from the main menu, as its
            // change rebuilds the main menu and reloads the localized art (ChangeConsoleLanguage).
            AddRow(BigMenuButton.MakeDialogButton(ID_EXTRA, this, "Extra Options"));
            if (((ThunderballApp)GlobalStaticVars.gSexyAppBase).mBoard == null)
            {
                AddRow(BigMenuButton.MakeDialogButton(ID_LANGUAGE, this, "Language"));
            }
            AddRow(BigMenuButton.MakeDialogButton(ID_DONE, this, "DONE"));
        }

        public override void ButtonDepress(int theId)
        {
            if (IsScrolling())
            {
                return;
            }
            ThunderballApp app = (ThunderballApp)GlobalStaticVars.gSexyAppBase;
            switch (theId)
            {
                case ID_SOUND:
                    app.DoConsoleSubOptions(new ConsoleSoundOptionsDialog());
                    break;
                case ID_COLOR:
                    app.DoConsoleSubOptions(new ConsoleColorOptionsDialog());
                    break;
                case ID_HELP:
                    app.ShowHelpScreen(false, false);
                    break;
                case ID_CREDITS:
                    app.ShowCreditsScreen();
                    break;
                case ID_EXTRA:
                    app.DoPortOptionsDialog();
                    break;
                case ID_LANGUAGE:
                    app.DoConsoleSubOptions(new ConsoleLanguageDialog());
                    break;
                case ID_DONE:
                    Close();
                    break;
            }
        }
    }

    /// <summary>
    /// Port addition (Console edition): the console's Sound OPTIONS dialog (SoundOptionsWidget, ctor 0x3f2fd4):
    /// Sound Effects, Music Volume and Fever Volume (a peg hit as the effects one moves), then DONE.
    /// Fever adjusts Ode to Joy beneath Enhanced's global music volume and mute.
    /// </summary>
    internal sealed class ConsoleSoundOptionsDialog : ConsoleListDialog, SliderListener
    {
        private const int ID_SFX = 0;
        private const int ID_MUSIC = 1;
        private const int ID_FEVER = 2;
        private const int ID_DONE = 3;

        public ConsoleSoundOptionsDialog() : base(DialogId.DIALOG_CONSOLE_SOUND_OPTIONS, "Sound OPTIONS")
        {
            ThunderballApp app = (ThunderballApp)GlobalStaticVars.gSexyAppBase;
            BigMenuSlider aSfx = AddRow(new BigMenuSlider(ID_SFX, this, "Sound Effects"));
            aSfx.SetValue(app.GetSfxVolume());
            BigMenuSlider aMusic = AddRow(new BigMenuSlider(ID_MUSIC, this, "Music Volume"));
            aMusic.SetValue(app.mMusicEnabled ? app.GetMusicVolume() : 0.0);
            BigMenuSlider aFever = AddRow(new BigMenuSlider(ID_FEVER, this, "Fever Volume"));
            aFever.SetValue(app.mFeverVolume);
            AddRow(BigMenuButton.MakeDialogButton(ID_DONE, this, "DONE"));
        }

        public void SliderVal(int theId, double theVal)
        {
            ThunderballApp app = (ThunderballApp)GlobalStaticVars.gSexyAppBase;
            if (theId == ID_SFX)
            {
                app.SetSfxVolume(theVal);
                app.PlaySample(Res.SOUND_PEGHIT);
            }
            else if (theId == ID_MUSIC)
            {
                if (theVal > 0.01 && !app.mMusicEnabled)
                {
                    app.EnableMusic(true);
                    app.ResumeAudioSFX();
                }
                else if (theVal < 0.01 && app.mMusicEnabled)
                {
                    app.EnableMusic(false);
                }
                app.SetMusicVolume(theVal);
            }
            else if (theId == ID_FEVER)
            {
                app.mFeverVolume = Math.Clamp(theVal, 0, 1);
                app.mMusicInterface.SetSongGain(0, (float)app.mFeverVolume);
            }
        }

        public override void ButtonDepress(int theId)
        {
            if (!IsScrolling() && theId == ID_DONE)
            {
                Close();
            }
        }

        protected override void Close()
        {
            ThunderballApp app = (ThunderballApp)GlobalStaticVars.gSexyAppBase;
            if (app.mReadFromRegistry)
            {
                app.WriteToRegistry();
            }
            base.Close();
        }
    }

    /// <summary>
    /// Port addition (Console edition): the console's Color OPTIONS dialog (ColorOptionsWidget): the peg preview
    /// (IMAGE_INT_COLORCHECK with eight pegs on it, draw vf14 0x2ec824), Colorblind Mode, then DONE. Brightness,
    /// Contrast and Saturation are excluded by the user's scope decision.
    /// </summary>
    internal sealed class ConsoleColorOptionsDialog : ConsoleListDialog, CheckboxListener
    {
        private const int ID_COLORBLIND = 0;
        private const int ID_DONE = 1;

        /// <summary>The preview's top (PS3 0x3c) and its width less than the content's (100).</summary>
        private const int PREVIEW_Y = 0x3c;
        private const int PREVIEW_INSET_W = 100;

        /// <summary>The preview's pegs (PS3 table 0x8f2f5c): sheet row + 1, x from the picture's left, y from its top.</summary>
        private static readonly int[] PEG_ROWS = { 1, 2, 4, 2, 1, 3, 1, 1 };
        private static readonly int[] PEG_X = { 40, 70, 100, 120, 150, 160, 180, 210 };
        private static readonly int[] PEG_Y = { 20, 50, 30, 90, 30, 61, 82, 43 };

        private readonly BigMenuCheckbox mColorblindCheck;

        public ConsoleColorOptionsDialog() : base(DialogId.DIALOG_CONSOLE_COLOR_OPTIONS, "Color OPTIONS")
        {
            mColorblindCheck = AddRow(new BigMenuCheckbox(ID_COLORBLIND, this, "Colorblind Mode"));
            mColorblindCheck.mChecked = ThunderballApp.mColorblind;
            AddRow(BigMenuButton.MakeDialogButton(ID_DONE, this, "DONE"));
        }

        private static Image PreviewImage => ConsoleRes.GetImageByPath("images/interface/colorcheck");

        /// <summary>The picture's rect in the dialog: GetWidth() - 100 wide, centred, its own aspect.</summary>
        private TRect PreviewRect()
        {
            return PreviewRect(mWidth);
        }

        /// <summary>(For a dialog theWidth wide: GetPreferredHeight runs before the dialog has its width.)</summary>
        private TRect PreviewRect(int theWidth)
        {
            Image anImage = PreviewImage;
            int w = theWidth - mContentInsets.mLeft - mContentInsets.mRight - mBackgroundInsets.mLeft - mBackgroundInsets.mRight
                - PREVIEW_INSET_W;
            if (w < 0)
            {
                w = 0;
            }
            int h = anImage != null && anImage.mWidth > 0 ? (int)(w * (anImage.mHeight / (float)anImage.mWidth)) : 0;
            return new TRect(theWidth / 2 - w / 2, PREVIEW_Y, w, h);
        }

        private int mSizingWidth;

        /// <summary>(The PS3 places the checkbox 0x96 under GetTop(); here the rows follow the frame.)</summary>
        protected override int ConsoleMinContentTop
        {
            get
            {
                TRect r = PreviewRect(mSizingWidth > 0 ? mSizingWidth : mWidth);
                return r.mY + r.mHeight + 7 + 22;
            }
        }

        public override int GetPreferredHeight(int theWidth)
        {
            mSizingWidth = theWidth;
            int aHeight = base.GetPreferredHeight(theWidth);
            mSizingWidth = 0;
            return aHeight;
        }

        public override void Draw(Graphics g)
        {
            base.Draw(g);
            Image anImage = PreviewImage;
            TRect r = PreviewRect();
            if (anImage != null)
            {
                g.DrawImage(anImage, r, new TRect(0, 0, anImage.mWidth, anImage.mHeight));
            }
            g.DrawImageBox(new TRect(r.mX - 7, PREVIEW_Y - 7, r.mWidth + 14, r.mHeight + 14), Res.IMAGE_DLG_BLUEFRAME);
            bool aColorblind = mColorblindCheck.mChecked;
            Microsoft.Xna.Framework.Color aColor = g.GetColor();
            for (int i = 0; i < PEG_ROWS.Length; i++)
            {
                int anIndex = PEG_ROWS[i] - 1;
                // The board's peg art: the HD (large) cels with HD Pegs on, the PC sheet's otherwise, whole, at the
                // PC peg's size (as PegInfo.DrawBall draws PC-sized pegs).
                ResourceId anId = PegInfo.mHighQualityPegs
                    ? (aColorblind ? PegInfo.LargeColorBlindIds[anIndex] : PegInfo.LargeNormalIds[anIndex])
                    : (aColorblind ? PegInfo.ColorBlindIds[anIndex] : PegInfo.NormalIds[anIndex]);
                Image aPeg = Res.GetImageById(anId);
                if (aPeg == null)
                {
                    continue;
                }
                TRect aSrc = new TRect(0, 0, aPeg.mWidth, aPeg.mHeight);
                int aSize = (int)PegInfo.PC_PEG_SIZE;
                int x = r.mX + PEG_X[i];
                int y = PEG_Y[i] + PREVIEW_Y;
                // Its shadow: the peg in black at 0x90, 3 left and 3 down (as the PC peg shadow).
                g.SetColorizeImages(true);
                g.SetColor(SexyUtil.MakeColor(0x000000, 0x90));
                g.DrawImage(aPeg, new TRect(x - 3, y + 3, aSize, aSize), aSrc);
                g.SetColorizeImages(false);
                g.SetColor(aColor);
                g.DrawImage(aPeg, new TRect(x, y, aSize, aSize), aSrc);
            }
        }

        public void CheckboxChecked(int theId, bool theChecked)
        {
            ThunderballApp app = (ThunderballApp)GlobalStaticVars.gSexyAppBase;
            if (app.mPlayerInfo != null)
            {
                app.mPlayerInfo.SetColorblind(theChecked);
                app.mPlayerInfo.SaveIfDirty();
            }
            if (app.SetColorblind(theChecked) && app.mBoard != null)
            {
                Board.SyncColorblind();
            }
        }

        public override void ButtonDepress(int theId)
        {
            if (!IsScrolling() && theId == ID_DONE)
            {
                Close();
            }
        }
    }
}
#endif
