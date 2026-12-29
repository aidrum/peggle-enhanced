#if PEGGLE_CONSOLE
global using LanButton = Sexy.BigMenuButton;
#else
global using LanButton = Sexy.LanPillButton;
#endif
using System;
using System.Collections.Generic;

namespace Sexy
{
    /// <summary>
    /// Port addition: the LAN Duel and Peg Party screens' buttons, per edition. Console: the console's dialog buttons
    /// (BigMenuButton); iPhone (and HD): the edition's own dialog button (SexyUtil.MakeButton, IMAGE_DLG_BUTTON3).
    /// </summary>
    internal static class LanUi
    {
        /// <summary>
        /// A label on two lines, as the PS3 writes "Random" over "Level": split at its first space ("Niveau" over
        /// "au hasard", the Xbox's "Zufalls-" over "Level").
        /// </summary>
        public static string TwoLines(string theText)
        {
            int aSpace = theText.IndexOf(' ');
            if (aSpace <= 0)
            {
                return theText;
            }
            return theText.Substring(0, aSpace) + "\n" + theText.Substring(aSpace + 1).TrimStart();
        }

        /// <summary>A dialog button (Console: 50 tall pills; elsewhere the native one, its own height).</summary>
        public static LanButton Button(int theId, ButtonListener theListener, string theLabel)
        {
#if PEGGLE_CONSOLE
            return BigMenuButton.MakeDialogButton(theId, theListener, theLabel);
#else
            return new LanPillButton(theId, theListener, SexyAppBase.Loc(theLabel));
#endif
        }

        /// <summary>The LAN screens' button height (Console: its 50-tall pills; elsewhere LanPillButton's).</summary>
#if PEGGLE_CONSOLE
        public const int BUTTON_H = 0x32;
#else
        public static int BUTTON_H => LanPillButton.HEIGHT;
#endif

        /// <summary>A button's height at theWidth (Console: its pills' 50; elsewhere the main menu button's own
        /// proportions, never taller than its art), for the lobby's and results' row of narrower buttons.</summary>
        public static int ButtonHeight(int theWidth)
        {
#if PEGGLE_CONSOLE
            return BUTTON_H;
#else
            return LanPillButton.HeightFor(theWidth);
#endif
        }

        /// <summary>A row of theCount buttons' width in theRoom (theGap apart): Console's theConsoleWidth; elsewhere
        /// the room shared out, up to the main menu button's own width.</summary>
        public static int RowButtonWidth(int theRoom, int theCount, int theGap, int theConsoleWidth)
        {
#if PEGGLE_CONSOLE
            return theConsoleWidth;
#else
            return Math.Min(LanPillButton.ART_W, (theRoom - theGap * (theCount - 1)) / theCount);
#endif
        }

        /// <summary>A labelled slider of theSteps steps (Console: BigMenuSlider; elsewhere ThunderSlider, its label on the
        /// plate, at the Options dialog's size: the track's width and the slider rows' height).</summary>
        public static Slider Slider(int theId, SliderListener theListener, int theSteps)
        {
#if PEGGLE_CONSOLE
            return new BigMenuSlider(theId, theListener, "") { mSteps = theSteps };
#else
            var aSlider = new ThunderSlider("", theId, theListener);
            aSlider.Resize(0, 0, Sexy.Layout.OPTIONS_SFX_SLIDER_OFFSET_W + Res.IMAGE_DLG_SLIDERHILIGHT.mWidth, Sexy.Layout.OPTIONS_SFX_SLIDER_H);
            return aSlider;
#endif
        }

        /// <summary>A list dialog row that keeps its own width off Console, centred (LanListDialog.PlaceRow).</summary>
        public interface IFixedWidthRow
        {
            int RowWidth { get; }
        }

        /// <summary>The options' clock slider label, Peg Party's and the duel's alike (PS3 PartyOptionsDialog: "Clock: 15";
        /// the duel's Off as "Clock: Off").</summary>
        public static string ClockSliderLabel(int theSeconds)
        {
            return SexyAppBase.Loc("Clock") + ": " + (theSeconds <= 0 ? SexyAppBase.Loc("Off") : theSeconds.ToString());
        }

        public static void SetSliderLabel(Slider theSlider, string theLabel)
        {
#if PEGGLE_CONSOLE
            ((BigMenuSlider)theSlider).mLabel = theLabel;
#else
            ((ThunderSlider)theSlider).mLabel = theLabel;
#endif
        }

        /// <summary>A labelled checkbox (Console: BigMenuCheckbox; elsewhere the edition's checkbox with its label beside it).</summary>
        /// <summary>
        /// The options dialogs' (Party, Duel) DONE: the row button on Console; off Console centred at the width the
        /// edition's checkbox has for "Random Characters" (MakeCheckbox2: label + 0x3c), the checkbox itself taking
        /// the row's full width instead (tester, 2026-12-27).
        /// </summary>
        public static LanButton OptionsDone(int theId, ButtonListener theListener, string theLabel)
        {
#if PEGGLE_CONSOLE
            return Button(theId, theListener, theLabel);
#else
            return new LanFixedPillButton(theId, theListener, SexyAppBase.Loc(theLabel),
                Res.FONT_BUTTON.StringWidth(SexyAppBase.Loc("Random Characters")) + 0x3c);
#endif
        }

        public static Checkbox Checkbox(int theId, CheckboxListener theListener, string theLabel)
        {
#if PEGGLE_CONSOLE
            return new BigMenuCheckbox(theId, theListener, theLabel);
#else
            return SexyUtil.MakeCheckbox2(theId, theListener, SexyAppBase.Loc(theLabel), 0);
#endif
        }

        /// <summary>
        /// The dimming behind the LAN results and the board viewer (theAmount 0..1): the Console's blur backdrop;
        /// elsewhere (no blur on iPhone) black at up to 60%.
        /// </summary>
        internal sealed class Dim : IDisposable
        {
#if PEGGLE_CONSOLE
            private ConsoleBackdrop mBackdrop;
#endif

            public void Draw(Graphics g, Widget theWidget, float theAmount)
            {
#if PEGGLE_CONSOLE
                mBackdrop ??= new ConsoleBackdrop();
                mBackdrop.Draw(g, theWidget, theAmount);
#else
                if (theAmount <= 0) return;
                Graphics aWide = g.Create();
                aWide.ClearClipRect();
                aWide.SetColor(SexyUtil.MakeColor(0x000000, Math.Clamp((int)(theAmount * 0x99), 0, 255)));
                aWide.FillRect(-theWidget.mX - 2000, -theWidget.mY - 2000, 6000, 6000);
#endif
            }

            public void Dispose()
            {
#if PEGGLE_CONSOLE
                mBackdrop?.Dispose(); mBackdrop = null;
#endif
            }
        }

        /// <summary>Whether a backdrop is being captured (the Console's blur draws the screen into itself; skip then).</summary>
        public static bool Capturing
        {
            get
            {
#if PEGGLE_CONSOLE
                return ConsoleBackdrop.Capturing;
#else
                return false;
#endif
            }
        }

        // ---- Fonts: the Console's sizes on every edition ----
        // (The iPhone's own Overload fonts are its 2x art: its 12 is the Console's 24. Off Console the LAN screens use
        // the Console's own 1280x720 font files (Content.Shared/fonts/1280x720, ConsoleRes's font table), which are
        // the sizes the Console draws these screens with.)

        public static Font F10 => Lan("FONT_OVERLOAD10OUTLINE");
        public static Font F12 => Lan("FONT_OVERLOAD12OUTLINE");
        public static Font F16 => Lan("FONT_OVERLOAD16OUTLINE");
        public static Font F24 => Lan("FONT_OVERLOAD24OUTLINE");
        public static Font F24Grad2 => Lan("FONT_OVERLOAD24GRAD2");
        public static Font FPlain => Lan("FONT_PLAINOUTLINE");

        private static Font Lan(string theResId)
        {
            Font aRes = Res.GetFontById(Res.GetIdByStringId(theResId));
#if PEGGLE_CONSOLE
            return aRes;
#else
            return (Font)ConsoleRes.GetFontById(theResId) ?? aRes;
#endif
        }

        /// <summary>How far the window reaches past the game on each side (iPhone's ultrawide margins; 0 elsewhere).</summary>
        public static void WindowMargins(out int theLeft, out int theRight)
        {
#if PEGGLE_IPHONE
            ThunderDialog.GetWindowMargins(out theLeft, out theRight);
#else
            theLeft = theRight = 0;
#endif
        }

        /// <summary>The whole window in game coordinates (ConsoleAspect's on Console; the game plus iPhone's ultrawide margins elsewhere).</summary>
        public static TRect WindowRect
        {
            get
            {
                TRect aRect = ConsoleAspect.GetWindowRect();
                WindowMargins(out int aLeft, out int aRight);
                return new TRect(aRect.mX - aLeft, aRect.mY, aRect.mWidth + aLeft + aRight, aRect.mHeight);
            }
        }

        /// <summary>The pad's shoulder button art (Console only; null without a pad or off Console).</summary>
        public static Image PadShoulder(int theButton, out TRect theSrc)
        {
            theSrc = new TRect();
#if PEGGLE_CONSOLE
            return MenuNav.ControllerActive ? ConsolePadArt.Shoulder(theButton, out theSrc) : null;
#else
            return null;
#endif
        }

        /// <summary>A button's label after it's made (the console's localises the given text).</summary>
        public static void SetLabel(LanButton theButton, string theLabel)
        {
            theButton.mLabel = SexyAppBase.Loc(theLabel);
        }
    }

    /// <summary>
    /// Port addition: the console's list dialogs (HelpAndOptionsWidget, SoundOptionsWidget,
    /// ColorOptionsWidget, all 440 wide): the PC dialog frame with a column of rows. The first row sits at the
    /// content's (left + 20, top - 10), 40 narrower than the content, and each row stacks 5 px under the last
    /// (vf29: 0x33e414, 0x3f2868). B closes it.
    /// </summary>
    internal abstract class LanListDialog : ThunderDialog, INavHandler
    {
#if PEGGLE_CONSOLE
        public const int WIDTH = 0x1b8;
#else
        /// <summary>(Off Console the edition's popups are wider: its buttons and text are bigger.)</summary>
        public const int WIDTH = 600;
#endif

        protected readonly List<Widget> mRows = new List<Widget>();
        private bool mClosingBack;

        /// <summary>The width to position it at: WIDTH, widened off Console so the edition's slider plate (wider than
        /// the track) fits inside the frame.</summary>
        public int DialogWidth
        {
            get
            {
                int aWidth = WIDTH;
#if !PEGGLE_CONSOLE
                int aInsets = mBackgroundInsets.mLeft + mContentInsets.mLeft + mBackgroundInsets.mRight + mContentInsets.mRight + 0x28;
                foreach (Widget aRow in mRows)
                {
                    int aRowW = aRow is LanUi.IFixedWidthRow aFixed ? aFixed.RowWidth : aRow is ThunderSlider ? RowSpan(aRow).mWidth : 0;
                    aWidth = Math.Max(aWidth, aRowW + aInsets);
                }
#endif
                return aWidth;
            }
        }

        protected LanListDialog(int theId, string theHeader) : base(theId, true, SexyAppBase.Loc(theHeader), "", "", 0)
        {
        }

        protected T AddRow<T>(T theWidget) where T : Widget
        {
            mRows.Add(theWidget);
            AddWidget(theWidget);
            return theWidget;
        }

        /// <summary>A row button: the console's dialog button on Console, the edition's own dialog button elsewhere.</summary>
        protected LanButton AddButton(int theId, string theLabel)
        {
            return AddRow(LanUi.Button(theId, this, theLabel));
        }

        private int ContentTop()
        {
            int aTop = mBackgroundInsets.mTop + mContentInsets.mTop + mHeaderFont.GetHeight() - mHeaderFont.GetAscentPadding() + mSpaceAfterHeader;
#if PEGGLE_CONSOLE
            // (A text row first, as LAN Duel's and Peg Party's menus open with, sits closer under the header.)
            if (mRows.Count > 0 && mRows[0] is ConsoleTextRow)
            {
                aTop -= LEADING_TEXT_RAISE;
            }
            aTop = Math.Max(aTop, ConsoleMinContentTop);
#endif
            return aTop;
        }

#if PEGGLE_CONSOLE
        /// <summary>Where the rows may start at the earliest (room for a picture under the header).</summary>
        protected virtual int ConsoleMinContentTop => 0;
#endif

#if PEGGLE_CONSOLE
        private const int LEADING_TEXT_RAISE = 20;
#endif

        public override int GetPreferredHeight(int theWidth)
        {
            int aRows = 0;
            int aRowWidth = theWidth - mBackgroundInsets.mLeft - mContentInsets.mLeft - mBackgroundInsets.mRight - mContentInsets.mRight - 0x28;
            foreach (Widget aRow in mRows)
            {
                // (A text row sizes itself to its wrapped text at the row width.)
                if (aRow is ConsoleTextRow) aRow.Resize(aRow.mX, aRow.mY, aRowWidth, aRow.mHeight);
                aRows += RowSpan(aRow).mHeight + 5;
            }
            return ContentTop() - 10 + aRows + mContentInsets.mBottom + mBackgroundInsets.mBottom;
        }

        public override void Resize(int theX, int theY, int theWidth, int theHeight)
        {
            base.Resize(theX, theY, theWidth, theHeight);
            int aLeft = mBackgroundInsets.mLeft + mContentInsets.mLeft;
            int aWidth = theWidth - aLeft - mBackgroundInsets.mRight - mContentInsets.mRight;
            int y = ContentTop() - 10;
            foreach (Widget aRow in mRows)
            {
                PlaceRow(aRow, aLeft + 0x14, y, aWidth - 0x28);
                y += RowSpan(aRow).mHeight + 5;
            }
        }

        /// <summary>
        /// What a row draws, from its own (x, y): the widget's rect on Console. Off Console the edition's slider draws
        /// its plate (IMAGE_DLG_SLIDER) out to its left and above, the widget itself only the track, and its checkbox
        /// is its art and label's width; a fixed-width row (the level selector) keeps its own width.
        /// </summary>
        private static TRect RowSpan(Widget theRow)
        {
#if !PEGGLE_CONSOLE
            if (theRow is ThunderSlider)
            {
                Image aPlate = Res.IMAGE_DLG_SLIDER;
                return new TRect(Sexy.Layout.THUNDER_BUTTON_SLIDER_X, Sexy.Layout.THUNDER_BUTTON_SLIDER_Y, aPlate.mWidth, aPlate.mHeight);
            }
#endif
            return new TRect(0, 0, theRow.mWidth, theRow.mHeight);
        }

        /// <summary>Places a row at (theX, theY), theWidth wide: stretched across on Console; off Console the edition's
        /// own slider and fixed-width rows centred at their own size (a checkbox stretches like a button).</summary>
        private static void PlaceRow(Widget theRow, int theX, int theY, int theWidth)
        {
#if !PEGGLE_CONSOLE
            if (theRow is ThunderSlider || theRow is LanUi.IFixedWidthRow)
            {
                int aW = theRow is LanUi.IFixedWidthRow aFixed ? aFixed.RowWidth : theRow.mWidth;
                TRect aSpan = RowSpan(theRow);
                int aSpanW = theRow is LanUi.IFixedWidthRow ? aW : aSpan.mWidth;
                int x = theX + (theWidth - aSpanW) / 2 - aSpan.mX;
                theRow.Resize(x, theY - aSpan.mY, aW, theRow.mHeight);
                return;
            }
#endif
            theRow.Resize(theX, theY, theWidth, theRow.mHeight);
        }

        /// <summary>Closes the dialog, sliding it off (after saving, in the subclasses).</summary>
        protected virtual void Close()
        {
#if PEGGLE_CONSOLE
            ConsoleUISounds.Play(mClosingBack ? "options_cancelled" : "options_confirmed");
#endif
            DoScrollOff(true);
        }

        NavTarget INavHandler.NavDefault()
        {
            return mRows.Count > 0 ? new NavTarget(mRows[0]) : NavTarget.None;
        }

        /// <summary>Whether Start closes it too (the pause menu: Start both pauses and unpauses).</summary>
        protected virtual bool CloseOnStart => false;

        bool INavHandler.NavAction(NavAction theAction)
        {
            if (theAction == NavAction.Back || (theAction == NavAction.Start && CloseOnStart))
            {
                if (!mScrollingOff)
                {
                    mClosingBack = theAction == NavAction.Back;
                    Close();
                }
                return true;
            }
            return false;
        }
    }
}

#if !PEGGLE_CONSOLE
namespace Sexy
{
    /// <summary>
    /// Port addition (LAN screens off Console): the main menu's Stats/Options/Replays button (SexyUtil.MakeButton,
    /// IMAGE_DLG_BUTTON3, its label font and colours) at its art's height and any width: each cel drawn as its two
    /// round end caps and a stretched middle, so it never chops as a 9-slice squeezed below its art does.
    /// </summary>
    /// <summary>Port addition: a LanPillButton row centred at a fixed width in a LanListDialog.</summary>
    public sealed class LanFixedPillButton : LanPillButton, LanUi.IFixedWidthRow
    {
        public int RowWidth { get; }

        public LanFixedPillButton(int theId, ButtonListener theListener, string theLabel, int theWidth) : base(theId, theListener, theLabel)
        {
            RowWidth = theWidth;
        }
    }

    public class LanPillButton : ThunderButton
    {
        /// <summary>The art's own height (one cel), as the Options dialog's Help/Demo/Extra Options buttons draw it.</summary>
        public static int HEIGHT => Res.IMAGE_DLG_BUTTON3.mHeight / 3; // (three cels stacked: SetupButton, vertical)

        /// <summary>The main menu's Stats/Options/Replays width (MainMenu.Resize), at the art's height.</summary>
        public static int ART_W => Sexy.Layout.MAINMENU_BUTTON_W;

        /// <summary>The height keeping the main menu button's proportions at theWidth, at most the art's.</summary>
        public static int HeightFor(int theWidth) => Math.Min(HEIGHT, theWidth * HEIGHT / Math.Max(1, ART_W));

        public LanPillButton(int theId, ButtonListener theListener, string theLabel) : base(Res.IMAGE_DLG_BUTTON3, theId, theListener)
        {
            mLabel = theLabel;
            mFontColor = 3;
            SetClickSound(Res.SOUND_BUTTON1);
            SexyUtil.SetupButton(this, false);
            mWidth = 220;
            mHeight = HEIGHT;
        }

        public override void Draw(Graphics g)
        {
            // A label wider than the pill (less its caps) is squeezed about the middle to fit.
            Font aFont = mFont;
            int aTextW = aFont != null && !string.IsNullOrEmpty(mLabel) ? aFont.StringWidth(mLabel) : 0;
            int aRoom = mWidth - mHeight;
            // (A shorter pill than the art's shrinks its label with it, as the main menu's would look smaller.)
            float aScale = Math.Min(1.0f, mHeight / (float)HEIGHT);
            if (aTextW > 0 && aRoom > 0) aScale = Math.Min(aScale, aRoom / (float)aTextW);
            if (aScale >= 0.999f || aRoom <= 0)
            {
                base.Draw(g);
                return;
            }
            string aLabel = mLabel;
            mLabel = "";
            try { base.Draw(g); }
            finally { mLabel = aLabel; }
            if (!mDraw) return;
            bool aDown = IsButtonDown();
            g.PushState();
            g.SetFont(aFont);
            g.SetColorizeImages(true);
            g.SetColor(SexyUtil.MakeColor(0xffffff, (int)(mFadeAlpha * 255.0f)));
            // (ThunderButton.Draw left FONT_BUTTON's layers in this state's colours.)
            LanDraw.PushScale(g, aScale, aScale, mWidth / 2f, mHeight / 2f);
            int x = (mWidth - aTextW) / 2 + (aDown ? mTranslateX : 0);
            int y = (mHeight + aFont.GetAscent() - aFont.GetAscentPadding() - aFont.GetAscent() / 6 - 1) / 2 + mTextOffsetY + (aDown ? mTranslateY : 0);
            g.DrawString(aLabel, x, y);
            Graphics.PopTransform();
            g.PopState();
        }

        protected override void DrawButtonBox(Graphics g, TRect theSource, TRect theDestination, Image theImage)
        {
            float aScale = theDestination.mHeight / (float)theSource.mHeight;
            int aCap = theSource.mHeight / 2;
            int aCapW = Math.Min((int)Math.Round(aCap * aScale), theDestination.mWidth / 2);
            int aMid = theDestination.mWidth - aCapW * 2;
            TRect d = theDestination, s = theSource;
            g.DrawImage(theImage, new TRect(d.mX, d.mY, aCapW, d.mHeight), new TRect(s.mX, s.mY, aCap, s.mHeight));
            if (aMid > 0)
                g.DrawImage(theImage, new TRect(d.mX + aCapW, d.mY, aMid, d.mHeight), new TRect(s.mX + aCap, s.mY, s.mWidth - aCap * 2, s.mHeight));
            g.DrawImage(theImage, new TRect(d.mX + d.mWidth - aCapW, d.mY, aCapW, d.mHeight), new TRect(s.mX + s.mWidth - aCap, s.mY, aCap, s.mHeight));
        }
    }
}
#endif
