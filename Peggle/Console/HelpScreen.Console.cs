#if PEGGLE_CONSOLE
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace Sexy
{
    /// <summary>
    /// PS3 HelpScreen (draw 0x34648c, panels 0x342f00, controls 0x344518).
    /// Pages 2-8 are the console's (help_page keys: the PS3's English, the Xbox's translations); Enhanced keeps its
    /// style-shot pages, its pointer controls page and its replay saving, and puts the pointer buttons under the box.
    /// </summary>
    public partial class HelpScreen
    {
        private static readonly string[] sConsoleHelpTitles =
        {
            "Controls", "Pegs", "Scoring", "Free Balls", "Game Modes", "Duel Mode", "Instant Replays",
            "Extra Tidbits", "Style Shots", "More Style Shots", "Still More Style Shots",
            "Master-Specific Style Shots", "Even More Master-Specific Style Shots"
        };

        private void InitConsole()
        {
            mAutoSizeYesButton = false;
            mDialogHeader = "";
            mYesButton.Dispose();
            mYesButton = BigMenuButton.MakeDialogButton(1000, this, "OK");
            // Dialog owns this button as a manager-level sibling. Adding it as a
            // child as well draws and hits the same object twice at two positions.
            mScrollWidget.mDrawTopShadow = mScrollWidget.mDrawBottomShadow = false;
            mScrollWidget.EnableIndicators(null);
            // Previous and Next go under the box with OK, so they are manager-level siblings as well (a child is
            // only hit inside its parent).
            RemoveWidget(mPrevButton);
            RemoveWidget(mNextButton);
        }

        public override void AddedToManager(WidgetManager theWidgetManager)
        {
            base.AddedToManager(theWidgetManager);
            theWidgetManager.AddWidget(mPrevButton);
            theWidgetManager.AddWidget(mNextButton);
        }

        public override void RemovedFromManager(WidgetManager theWidgetManager)
        {
            base.RemovedFromManager(theWidgetManager);
            theWidgetManager.RemoveWidget(mPrevButton);
            theWidgetManager.RemoveWidget(mNextButton);
        }

        public override void OrderInManagerChanged()
        {
            base.OrderInManagerChanged();
            mWidgetManager.PutInfront(mPrevButton, this);
            mWidgetManager.PutInfront(mNextButton, this);
        }

        /// <summary>A pointer button's width: the dialog button's label unsqueezed (BigMenuButton fits it in width - 60).</summary>
        private static int ConsoleButtonWidth(DialogButton theButton)
        {
            return Math.Max(240, Res.FONT_OVERLOAD24OUTLINE.StringWidth(theButton.mLabel) + 80);
        }

        private void ResizeConsole()
        {
            if (mHelpWidget == null) return;
            float scale = (mWidth - 30) / 800f;
            mHelpWidget.mConsoleScale = scale;
            mHelpWidget.Resize(0, 0, 800, (int)Math.Ceiling(mHelpWidget.ConsoleHeight * scale));
            // The page reaches the box's bottom edge: the pointer buttons are under the box (the pad has none).
            mScrollWidget.Resize(15, 95, mWidth - 30, mHeight - 120);
            mScrollWidget.SetScrollMode(mHelpWidget.mHeight > mScrollWidget.mHeight ? ScrollWidget.ScrollMode.Vertical : ScrollWidget.ScrollMode.Disabled);
            // Full-height dialog buttons, Previous and Next flush with the box's sides, OK centred between.
            int aButtonY = mY + mHeight + 12;
            int aYesW = ConsoleButtonWidth(mYesButton), aPrevW = ConsoleButtonWidth(mPrevButton), aNextW = ConsoleButtonWidth(mNextButton);
            mYesButton.Resize(mX + (mWidth - aYesW) / 2, aButtonY, aYesW, mYesButton.mHeight);
            mPrevButton.Resize(mX, aButtonY, aPrevW, mPrevButton.mHeight);
            mNextButton.Resize(mX + mWidth - aNextW, aButtonY, aNextW, mNextButton.mHeight);
            mScrollWidget.ClientSizeChanged();
        }

        private void DrawConsole(Graphics g)
        {
            DrawConsoleBackground(g);
            g.PushState();
            g.SetColorizeImages(false);
            BigMenuButton.DrawStretchedBox(g, new TRect(0, 0, mWidth, mHeight), ConsoleRes.GetImage("IMAGE_DLG_DIALOGBOX"));
            g.SetColor(SexyUtil.MakeColor(0xb6ffff));
            g.SetFont(Res.FONT_OVERLOAD24GRAD1);
            int headerBaseline = 7 + ConsoleTextLayout.CenteredBaseline(g.GetFont(), 36);
            string page = SexyAppBase.Loc("Page %d").Replace("%d", mHelpWidget.mCurPage.ToString()) + " / 13";
            const int headerInset = 60;
            int pageWidth = g.GetFont().StringWidth(page);
            string header = SexyAppBase.Loc("How to Play");
            g.PushState();
            g.SetScale(Math.Min(1, (mWidth - headerInset * 2f - pageWidth - 20) / Math.Max(1, g.GetFont().StringWidth(header))), 1, headerInset, headerBaseline);
            g.DrawString(header, headerInset, headerBaseline);
            g.PopState();
            g.DrawString(page, mWidth - headerInset - pageWidth, headerBaseline);
            g.SetColor(SexyUtil.MakeColor(0xffffff));
            g.SetFont(Res.FONT_OVERLOAD24OUTLINE);
            string title = SexyAppBase.Loc(sConsoleHelpTitles[mHelpWidget.mCurPage - 1]);
            float scale = Math.Min(1, (mWidth - 80f) / Math.Max(1, g.GetFont().StringWidth(title)));
            g.SetScale(scale, 1, mWidth / 2, 100);
            g.DrawString(title, (mWidth - g.GetFont().StringWidth(title)) / 2, 100);
            g.PopState();
            if (mHelpWidget.mHeight > mScrollWidget.mHeight)
            {
                int x = mWidth - 22, y = mScrollWidget.mY + 8, height = mScrollWidget.mHeight - 16;
                int thumb = Math.Max(24, height * mScrollWidget.mHeight / mHelpWidget.mHeight);
                int top = -mHelpWidget.mY * (height - thumb) / (mHelpWidget.mHeight - mScrollWidget.mHeight);
                g.SetColor(SexyUtil.MakeColor(0x151044)); g.FillRect(x, y, 4, height);
                g.SetColor(SexyUtil.MakeColor(0x88aacc)); g.FillRect(x, y + Math.Clamp(top, 0, height - thumb), 4, thumb);
            }
            DeferOverlay(0);
        }

        public override void Update()
        {
            base.Update();
            bool mouse = !MenuNav.ControllerActive;
            mYesButton.SetVisible(mouse); mPrevButton.SetVisible(mouse); mNextButton.SetVisible(mouse);
        }

        public override void DrawOverlay(Graphics g)
        {
            g.PushState();
            g.Translate(-mX, -mY);
            g.ClearClipRect();
            ConsoleHelpBar.Draw(g, mApp.mHeight, (1, "Back"), (7, "Change Page"));
            g.PopState();
        }
    }

    public partial class HelpWidget
    {
        internal float mConsoleScale = 1;

        private void DrawConsoleScaled(Graphics g)
        {
            g.PushState();
            TRect clip = g.mClipRect;
            float scale = mConsoleScale;
            g.mClipRect = new TRect(g.mTransX + (int)Math.Floor((clip.mX - g.mTransX) / scale),
                g.mTransY + (int)Math.Floor((clip.mY - g.mTransY) / scale),
                (int)Math.Ceiling(clip.mWidth / scale), (int)Math.Ceiling(clip.mHeight / scale));
            BigMenuButton.PushScale(g, scale, scale, 0, 0);
            DrawConsole(g);
            Graphics.PopTransform();
            g.PopState();
        }

        internal int ConsoleHeight => mCurPage == 1 ? 440 : mCurPage >= 9 ? 630 : 430;

        private void DrawConsole(Graphics g)
        {
            if (mCurPage == 1)
            {
                DrawConsoleControls(g);
                return;
            }
            if (mCurPage <= 8)
            {
                // The console's own text (the PS3's English, the Xbox's translations), from its help_page keys.
                DrawSummaryText(g, ConsoleHelp("help_page" + mCurPage + "_title"));
                for (int i = 0; i < ConsolePanelCount; i++)
                {
                    DrawPanelRect2(g, i, mCurPage, ConsolePanelText(i));
                }
            }
            else
            {
                switch (mCurPage)
                {
                    case 9: DrawPage9(g); break;
                    case 10: DrawPage10(g); break;
                    case 11: DrawPage11(g); break;
                    case 12: DrawPage12(g); break;
                    case 13: DrawPage13(g); break;
                }
            }
            if (mCurPage >= 9) return;
            // The icons have the pad's glyphs drawn in (one sheet per controller family), picked like the help bar's strip.
            Image anIcons = ConsolePadArt.HelpIcons(mCurPage == 5);
            int aColumn = mCurPage > 5 ? mCurPage - 2 : mCurPage - 1;
            for (int i = 0; i < ConsolePanelCount; i++)
            {
                Image aSheet = anIcons;
                TRect aCel = mCurPage == 5 ? anIcons.GetCelRect((i + 1) & 3, 1) : anIcons.GetCelRect(aColumn, Math.Min(i, 3));
                if (mCurPage == 8 && i >= 2)
                {
                    // Page 8's aced panel (the user's icon), then the PS3's third panel moved down a row.
                    Image anAced = ConsoleRes.GetImage("IMAGE_HELP_ICONS_ACED");
                    if (i == 2 && anAced != null)
                    {
                        aSheet = anAced;
                        aCel = new TRect(0, 0, anAced.mWidth, anAced.mHeight);
                    }
                    else
                    {
                        aCel = anIcons.GetCelRect(aColumn, 2);
                    }
                }
                int y = 60 + 90 * i;
                g.SetColorizeImages(false);
                g.DrawImage(aSheet, 72, y, aCel);
                BigMenuButton.DrawStretchedBox(g, new TRect(64, y - 8, aCel.mWidth + 16, aCel.mHeight + 16),
                    ConsoleRes.GetImage("IMAGE_DLG_BLUEFRAME"));
            }
        }

        /// <summary>The PS3's replay and tidbit pages have three panels (their fourth help_page key is empty); page 8 gets a
        /// fourth, the aced ribbon's (user, 2026-12-29: Nights' text), under the blue ribbon's.</summary>
        private int ConsolePanelCount => mCurPage == 7 ? 3 : 4;

        // The Xbox's button letters in its replay text ("la touche Y", "die A-Taste"), back to the PS3's glyph tokens.
        private static readonly Regex sXboxButton = new Regex(@"(?<![\p{L}\p{N}])[YAXB](?=[\s\-.,!]|$)");

        private static readonly Dictionary<string, string> sXboxButtonTokens = new Dictionary<string, string>
        {
            { "Y", "{Triangle}" }, { "A", "{Cross}" }, { "X", "{Square}" }, { "B", "{Circle}" },
        };

        /// <summary>
        /// A help_page key: the PS3's English (properties/strings.xml), in another language the Xbox's translation of it
        /// (its button letters made the pad's glyph names), worded for the pad in use.
        /// </summary>
        private static string ConsoleHelp(string theKey)
        {
            string aLocal = XboxStrings.Local(theKey);
            string aText = aLocal != null && theKey.StartsWith("help_page7_", StringComparison.Ordinal)
                ? sXboxButton.Replace(aLocal, m => sXboxButtonTokens[m.Value])
                : aLocal ?? ConsoleStrings.Get(theKey);
            return InputText.Plain(aText);
        }

        private string ConsolePanelText(int theIndex)
        {
            if (mCurPage == 7)
            {
                // Replays: the PS3's button text with a pad; the pointer's own controls without one. The PS3's third
                // panel is about its PlayStation Network leaderboards: Enhanced saves replays instead (the icon is
                // the menu's Replays button).
                switch (theIndex)
                {
                    case 0: return MenuNav.ControllerActive ? ConsoleHelp("help_page7_panel1") : L("Click the Camera button to see a replay of the last shot.");
                    case 1: return MenuNav.ControllerActive ? ConsoleHelp("help_page7_panel2") : L("Use the replay controls to pause, play, rewind or fast forward your shot.");
                    default: return L("You can save replays and view them later!\nPress the Replays button on the main menu to view saved replays.");
                }
            }
            if (mCurPage == 8 && theIndex >= 2)
            {
                return theIndex == 2
                    ? L("Each level has an Ace Score. Beat that score for a bonus red ribbon! Get Ace Scores on all levels for an even fancier trophy!")
                    : ConsoleHelp("help_page8_panel3");
            }
            return ConsoleHelp("help_page" + mCurPage + "_panel" + (theIndex + 1));
        }

        private void DrawConsoleControls(Graphics g)
        {
            // Both original console diagrams ship. Text describes Enhanced's actual bindings.
            if (MenuNav.ControllerActive)
            {
                // The controller's own diagram (ConsolePadArt), in the 700x525 spot the PS3's took (0x344518).
                // The diagram starts 40 px above the page; its top leaders' labels reach above the page's clip, which
                // cut them off (nothing else is drawn there: the title is centred, the labels at the sides).
                g.PushState();
                TRect aClip = g.mClipRect;
                g.mClipRect = new TRect(aClip.mX, aClip.mY - 40, aClip.mWidth, aClip.mHeight + 40);
                ConsolePadArt.DrawDiagram(g, ConsolePadArt.DiagramRect(), L);
                g.PopState();
                return;
            }
            if (InputText.Current == InputText.Mode.Pointer)
            {
                DrawConsoleMouseControls(g);
                return;
            }
            DrawSummaryText(g, L("Aim the Launcher, then fire the ball to clear all the orange pegs."));
            string[] aNames = { "Aim", "Shoot", "Precision", "Fast Forward" };
            string[] aText =
            {
                "Move the mouse to aim. You can also adjust your aim using the arrow keys.",
                "Click or press Enter to fire the ball.",
                "Use the mouse wheel or the Left and Right arrow keys to fine-tune your aim. Middle-click to zoom in.",
                "Hold the right mouse button to speed up time. This is helpful when waiting for moving objects."
            };
            for (int i = 0; i < 4; i++)
            {
                int y = 60 + i * 90;
                g.SetFont(Res.FONT_OVERLOAD16OUTLINE);
                g.SetColor(SexyUtil.MakeColor(0x88ffff));
                string aName = L(aNames[i]);
                g.PushState();
                float aScale = Math.Min(1, 100f / Math.Max(1, g.GetFont().StringWidth(aName)));
                g.SetScale(aScale, 1, 150, y + 32);
                g.DrawString(aName, 150 - g.GetFont().StringWidth(aName), y + 32);
                g.PopState();
                DrawPanelRect2(g, i, 1, L(aText[i]));
            }
        }

        /// <summary>
        /// Port (user, 2026-12-29): with the mouse, Deluxe's page 1 (PeggleDeluxe_inner.exe, its help page strings at
        /// 0x204998..0x204b50; PC Nights 0x4b5320): the aiming line, then the left button, right button, wheel and the
        /// arrow keys and Enter, each with Deluxe's icon (its Help-Icons sheet's first column). The touch page is
        /// unchanged. Zoom (the middle click) is a port addition, added to the wheel's panel.
        /// </summary>
        private void DrawConsoleMouseControls(Graphics g)
        {
            DrawSummaryText(g, L("Move your mouse cursor to where you want the ball to go.") + "\n" +
                L("The Launcher will automatically aim so that the ball heads to that point."));
            string[] aText =
            {
                L("Click the left mouse button to fire the ball.") + "\n" + L("The ball will head right to where your mouse was when you clicked."),
                L("Hold down the right mouse button to speed up time.") + "\n" + L("This is helpful when waiting for moving objects."),
                L("Use the mouse wheel to make small angle adjustments.") + "\n" + L("This is useful for getting the exact shot that you want.")
                    + " " + L("Middle-click to zoom in."),
                L("The left and right arrow keys will also make small angle adjustments.") + "\n" + L("Hitting the enter key will fire the ball."),
            };
            Image anIcons = ConsoleRes.GetImage("IMAGE_HELP_ICONS_PC");
            for (int i = 0; i < 4; i++)
            {
                int y = 60 + 90 * i;
                if (anIcons != null)
                {
                    TRect aCel = anIcons.GetCelRect(0, i);
                    g.SetColorizeImages(false);
                    g.DrawImage(anIcons, 72, y, aCel);
                    BigMenuButton.DrawStretchedBox(g, new TRect(64, y - 8, aCel.mWidth + 16, aCel.mHeight + 16),
                        ConsoleRes.GetImage("IMAGE_DLG_BLUEFRAME"));
                }
                DrawPanelRect2(g, i, 1, aText[i]);
            }
        }

        private static void DrawConsoleStyleShot(Graphics g, int theIndex, int thePage, string theName, string thePoints, string theText)
        {
            int y = 90 + theIndex * 130;
            g.SetFont(Res.FONT_OVERLOAD16OUTLINE);
            g.SetColor(SexyUtil.MakeColor(0xffffaa));
            g.PushState();
            float aScale = Math.Min(1, 640f / Math.Max(1, g.GetFont().StringWidth(theName)));
            g.SetScale(aScale, 1, 80, y + 18);
            g.DrawString(theName, 80, y + 18);
            g.PopState();
            g.SetFont(Res.FONT_PLAINOUTLINE);
            g.DrawString(thePoints, 80, y + 40);
            g.SetColor(SexyUtil.MakeColor(0xffffff));
            g.WriteWordWrapped(new TRect(80, y + 50, 640, 72), theText, -1, -1);
        }
    }
}
#endif
