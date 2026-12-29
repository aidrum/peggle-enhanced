#if PEGGLE_CONSOLE
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;

namespace Sexy
{
    /// <summary>
    /// Port addition (Console edition): one row of the console's level list (BigLevelButton, draw 0x2d3ff8): a 450x86
    /// IMAGE_INT_LEVELSELECTBUTTON pill that comes in and glows like the menu's, with the level's name and where it is
    /// on the left, the stage master's etching (IMAGE_DLG_ETCHINGS, IMAGE_MARINA_LOGO for Marina) right of the middle and
    /// the level's thumbnail in a grey frame at the right end, a small lock over it when the level is locked and the
    /// tiny ribbon when it is cleared.
    /// </summary>
    internal sealed class ConsoleLevelRow : BigMenuButton
    {
        /// <summary>The level (stage * 5 + level), or -1 for none (the row is empty).</summary>
        public int mIndex = -1;

        /// <summary>The list's entry in this row (ConsoleLevelList: a level, or a challenge), or -1 for none.</summary>
        public int mEntry = -1;

        public bool mLevelLocked;

        public bool mCleared;
        public bool mAced;

        public string mName = "";

        public string mSub = "";

        /// <summary>Enhanced Challenge rows reuse this PS3 control with their own thumbnail source.</summary>
        public Action<Graphics, TRect> mDrawThumbnail;

        public bool mChallengeWon;

        /// <summary>The stage's master (the etching's cel; 10 Marina's logo), or -1.</summary>
        public int mMaster = -1;

        /// <summary>The master's colour without the etching (the console's Challenge rows).</summary>
        public bool mHideEtching;

        public ConsoleLevelRow(int theId, ButtonListener theListener) : base(theId, theListener, "", 0)
        {
            mLabel = "";
            SetFont(Res.FONT_OVERLOAD24OUTLINE);
        }

        protected override string BoxImageId => "IMAGE_INT_LEVELSELECTBUTTON";

        /// <summary>The list it's a row of (its drags and its view's clip).</summary>
        public ConsoleLevelList mList;

        /// <summary>How much of it is in the list's view, 0..1 (ConsoleLevelList).</summary>
        public float mShown = 1.0f;

        /// <summary>The press became a drag of the list: letting go doesn't press the row.</summary>
        private bool mDragged;

        public override void MouseDown(int x, int y, int theBtnNum, int theClickCount)
        {
            mDragged = false;
            mList?.RowDown(mY + y);
            base.MouseDown(x, y, theBtnNum, theClickCount);
        }

        public override void MouseDrag(int x, int y)
        {
            if (mList != null && mList.MouseDrag(mY + y))
            {
                mDragged = true;
                // Not pressed while it drags.
                mIsDown = false;
                return;
            }
            base.MouseDrag(x, y);
        }

        public override void MouseUp(int x, int y, int theBtnNum, int theClickCount)
        {
            if ((mList != null && mList.MouseUp()) || mDragged)
            {
                mDragged = false;
                // A drag: no press (ButtonWidget presses the row it's over when let go).
                bool anOver = mIsOver;
                mIsOver = false;
                base.MouseUp(x, y, theBtnNum, theClickCount);
                mIsOver = anOver;
                return;
            }
            base.MouseUp(x, y, theBtnNum, theClickCount);
        }

        /// <summary>The wheel goes to the widget under the cursor: the list scrolls it.</summary>
        public override void MouseWheel(int theDelta)
        {
            ((Widget)mParent)?.MouseWheel(theDelta);
        }

        /// <summary>Each master's colour for its rows (0x365678's table, by master; -1 none), and Marina's.</summary>
        private static readonly int[] MASTER_COLORS =
        {
            0x415995, 0x5a9ee7, 0x93d347, 0xeeb62b, 0xd13afb, 0x16def8, 0x7b2c41, 0xfbacdc, 0xee5550, 0xfed406, 0xeaedf2, 0x790ebf,
        };

        /// <summary>
        /// The pill (BigLevelButton draw): the grey top cel tinted with the master's colour (50 lighter under the
        /// cursor, 100 focused), then the rim cel over it.
        /// </summary>
        protected override void DrawBox(Graphics g, Image theBox, TRect theRect, int theRow, int theAlpha)
        {
            if (theBox == null)
            {
                return;
            }
            int aRowH = theBox.mHeight / 3;
            g.SetColor(SexyUtil.MakeColor(StateColor(theRow), theAlpha));
            DrawStretchedBox(g, new TRect(0, 0, theBox.mWidth, aRowH), theRect, theBox);
            g.SetColor(SexyUtil.MakeColor(0xffffff, theAlpha));
            DrawStretchedBox(g, new TRect(0, aRowH, theBox.mWidth, aRowH), theRect, theBox);
        }

        /// <summary>The pill's colour for a state (0 normal, 1 under the cursor, 2 focused): the master's, lightened.</summary>
        private int StateColor(int theState)
        {
            int aColor = MASTER_COLORS[Math.Clamp(mMaster + 1, 0, MASTER_COLORS.Length - 1)];
            int aLift = theState == 2 ? 100 : theState == 1 ? 50 : 0;
            int r = Math.Min((aColor >> 16 & 0xff) + aLift, 0xff);
            int g = Math.Min((aColor >> 8 & 0xff) + aLift, 0xff);
            int b = Math.Min((aColor & 0xff) + aLift, 0xff);
            return r << 16 | g << 8 | b;
        }

        private static int HalfColor(int theColor)
        {
            return (theColor >> 1) & 0x7f7f7f;
        }

        /// <summary>The row's glows are white (+0xe0).</summary>
        protected override int GlowColor(bool theFocusLayer)
        {
            return 0xffffff;
        }

        protected override void DrawContents(Graphics g, TRect theBox, int theAlpha)
        {
            if ((mIndex < 0 && mDrawThumbnail == null) || theBox.mWidth < mWidth - 0x28)
            {
                return;
            }
            int aCX = theBox.mX + theBox.mWidth / 2;
            int aCY = mHeight / 2;
            Color aWhite = SexyUtil.MakeColor(0xffffff, theAlpha);

            // The etching, 80 square, 20 right of the middle.
            g.SetColorizeImages(true);
            g.SetColor(aWhite);
            if (mHideEtching)
            {
            }
            else if (mMaster == 10)
            {
                Image aLogo = ConsoleRes.GetImage("IMAGE_MARINA_LOGO");
                if (aLogo != null)
                {
                    g.DrawImage(aLogo, aCX + 0x14, aCY - 0x28, 0x50, 0x50);
                }
            }
            else if (mMaster >= 0)
            {
                Image anEtchings = ConsoleRes.GetImage("IMAGE_DLG_ETCHINGS");
                if (anEtchings != null)
                {
                    int aCel = anEtchings.mWidth;
                    g.DrawImage(anEtchings, new TRect(aCX + 0x14, aCY - 0x28, 0x50, 0x50), new TRect(0, aCel * Math.Min(mMaster, 9), aCel, aCel));
                }
            }

            // The thumbnail (94x68) at the right end, in its grey frame.
            TRect aThumb = new TRect(theBox.mX + theBox.mWidth - 0x82 + 6, 8, 0x5e, 0x44);
            int aStage = mIndex / 5;
            if (StageMgr.IsCustomStage(aStage))
            {
                g.SetColorizeImages(false);
            }
            if (mDrawThumbnail != null) mDrawThumbnail(g, aThumb);
            else SexyUtil.DrawLevelThumbnail(g, aStage, mIndex % 5, aThumb);
            g.SetColorizeImages(true);
            g.SetColor(aWhite);
            if (mLevelLocked)
            {
                Image aLock = ConsoleRes.GetImage("IMAGE_LS_LOCK_SMALL");
                if (aLock != null)
                {
                    g.DrawImage(aLock, aThumb.mX, aThumb.mY, aThumb.mWidth, aThumb.mHeight);
                }
            }
            Image aFrame = ConsoleRes.GetImage("IMAGE_DLG_GRAYFRAME");
            if (aFrame != null)
            {
                TRect aFrameRect = aThumb;
                aFrameRect.Inflate(5, 5);
                DrawStretchedBox(g, aFrameRect, aFrame);
            }
            if (!mLevelLocked)
            {
                DrawAwards(g, mCleared, mAced, aThumb.mX + 100, 0x52);
            }
            if (mChallengeWon)
            {
                Image aBadge = ConsoleRes.GetImage("IMAGE_LS_CHALLENGEBADGE");
                if (aBadge != null)
                {
                    int size = aBadge.mWidth / 2;
                    g.DrawImage(aBadge, aThumb.mX + (aThumb.mWidth - size) / 2, aThumb.mY + (aThumb.mHeight - size) / 2, size, size);
                }
            }

            // The name and where it is, left at +30, 10 above and below the middle; the name squeezed to 230.
            // The outline is half the pill's colour; the face white, a pale blue when not under the cursor or focused.
            int aState = IsFocused ? 2 : IsHovered ? 1 : 0;
            int anOutline = HalfColor(StateColor(aState));
            int aMain = aState == 0 ? 0xd0dcff : 0xffffff;
            Font aFont = mFont;
            int aAsc = aFont.GetAscent();
            int aBaseY = (mHeight + aAsc - aFont.GetAscentPadding() - aAsc / 6 - 1) / 2;
            int aTextX = theBox.mX + 0x1e;
            // Port: both lines end before the etching (the console's names were short enough; its "where" line too),
            // or before the thumbnail's frame on a row without one.
            int aRoom = mMaster >= 0 && !mHideEtching ? Math.Min(0xe6, aCX + 0x14 - 4 - aTextX) : aThumb.mX - 0xc - aTextX;
            int aNameW = aFont.StringWidth(mName);
            if (aNameW > aRoom && aRoom > 0)
            {
                PushScale(g, (float)aRoom / aNameW, 1.0f, aTextX, aBaseY - 10);
                DrawGradientString(g, aFont, mName, aTextX, aBaseY - 10, anOutline, aMain, theAlpha);
                Graphics.PopTransform();
            }
            else
            {
                DrawGradientString(g, aFont, mName, aTextX, aBaseY - 10, anOutline, aMain, theAlpha);
            }
            Font aSubFont = Res.FONT_OVERLOAD16OUTLINE;
            int aSubW = aSubFont.StringWidth(mSub);
            if (aSubW > aRoom && aRoom > 0)
            {
                PushScale(g, (float)aRoom / aSubW, 1.0f, aTextX, aBaseY + 0x12);
                DrawGradientString(g, aSubFont, mSub, aTextX, aBaseY + 0x12, anOutline, aMain, theAlpha);
                Graphics.PopTransform();
            }
            else
            {
                DrawGradientString(g, aSubFont, mSub, aTextX, aBaseY + 0x12, anOutline, aMain, theAlpha);
            }
        }

        internal static void DrawAwards(Graphics g, bool cleared, bool aced, int right, int bottom, int? aceLeft = null)
        {
            Image blue = ConsoleRes.GetImage("IMAGE_LS_TINYBLUERIBBON");
            int height = blue?.mHeight ?? 38;
            if (cleared && blue != null)
            {
                g.DrawImage(blue, right - blue.mWidth, bottom - height);
                right -= blue.mWidth + 2;
            }
            // Browsers can open before the gameplay resource group in low-memory mode.
            Image ace = ConsoleRes.GetImage("IMAGE_TINYACED");
            if (aced && ace != null)
            {
                int width = (int)Math.Round(ace.mWidth * height / (double)ace.mHeight);
                g.DrawImage(ace, aceLeft ?? right - width, bottom - height, width, height);
            }
        }
    }

    /// <summary>
    /// Port addition (Console edition): a page arrow under the level list. The console's one list of its few
    /// levels would be hundreds of rows long with the Enhanced pages, so the list holds one page and these, the
    /// mobile screen's arrows with the logo of the page they go to, turn the pages (as LB/RB do). Drawn at 0.7.
    /// </summary>
    internal sealed class ConsolePageArrow : GameArrowButton
    {
        public const float SCALE = 0.7f;

        public ConsolePageArrow(int theArrow, int theId, ButtonListener theListener) : base(theArrow, theId, theListener)
        {
            // The pad turns the pages with LB/RB.
            mNavIgnore = true;
            // The widget is the drawn (scaled) size, but the clip goes on before the scale.
            mClip = false;
        }

        public int ScaledWidth => (int)(mNormalCelRect.mWidth * SCALE);

        public int ScaledHeight => (int)(mNormalCelRect.mHeight * SCALE);

        public override void Draw(Graphics g)
        {
            // The clip is tested before the scale, so it is widened about the scale's origin to what the scale
            // brings into it (as PhysObj.PushHDArtScale does).
            TRect anOldClip = g.mClipRect;
            float ox = g.mTransX, oy = g.mTransY;
            g.mClipRect = new TRect((int)Math.Floor(ox + (anOldClip.mX - ox) / SCALE), (int)Math.Floor(oy + (anOldClip.mY - oy) / SCALE),
                (int)Math.Ceiling(anOldClip.mWidth / SCALE) + 1, (int)Math.Ceiling(anOldClip.mHeight / SCALE) + 1);
            BigMenuButton.PushScale(g, SCALE, SCALE, 0, 0);
            base.Draw(g);
            Graphics.PopTransform();
            g.mClipRect = anOldClip;
        }
    }

    /// <summary>
    /// Port addition (Console edition): the console's level select (LevelScreen: ctor 0x367d40, update vf10 0x36a794,
    /// draw vf14 0x36be50, input vf46 0x36ba30, fill 0x365678). Over the mural, a list of every level, one a row,
    /// five rows (a stage) in view, wrapping round at its ends (ConsoleLevelList); a scroll bar on its left and, on
    /// the right, the details of the level the pad or cursor is on: its preview, name, and the ace score with the top
    /// five scores. The pad moves up and down the five; going past them scrolls a stage. A plays the level (a locked
    /// one buzzes), X a random level (not in a Challenge), B goes back. The mouse has the wheel, the scroll bar and
    /// Random and Back buttons under the details (the console's help bar).
    /// The data and the actions are the shared screen's. Port: the list holds one of the shared screen's pages
    /// (Peggle with the demo rows, Nights, each bonus page, the custom packs), the console's single list being too
    /// long with them all; the page arrows under the list and LB/RB (the console's stage scroll) turn the pages,
    /// each opening at its top, and the page's logo is shown over the list.
    /// </summary>
    public partial class LevelScreen
    {
        private const int CONSOLE_ROW_ID = 200;

        private const int CONSOLE_RANDOM_ID = 210;

        private const int CONSOLE_BACK_ID = 211;

        private const int CONSOLE_PREV_PAGE_ID = 220;

        private const int CONSOLE_NEXT_PAGE_ID = 221;

        /// <summary>The details panel and the scroll bar, in PC space (the screen moves to it, 0xd0/0x22).</summary>
        private const int CONSOLE_PANEL_X = 500;

        /// <summary>The list (null when the screen isn't the console's).</summary>
        private ConsoleLevelList mConsoleList;

        private ConsoleLevelRow[] mConsoleRows => mConsoleList?.mRows;

        /// <summary>The level the details show.</summary>
        private int mConsoleDetail => mConsoleList.mDetail;

        /// <summary>The scores' slide-in (+0x1cc, to 50 from a level being shown) and the updates for the pulse (+0x1c8).</summary>
        private int mConsoleScoreAnim;

        private int mConsoleTick;

        private int mConsoleScoresOf = -1;

        private BigMenuButton mConsoleRandom;

        private BigMenuButton mConsoleBack;

        private ConsolePageArrow mConsolePrev;

        private ConsolePageArrow mConsoleNext;

        /// <summary>Port: the stage the list opens on, from the level last played here.</summary>
        private static int sConsoleLastIndex = -1;

        private bool IsConsoleChallenge => mApp.mGameMode == GameMode.GAMEMODE_CHALLENGE;

        /// <summary>The console's widgets in place of the shared screen's (which stays for its data and actions).</summary>
        private void CreateConsole()
        {
            RemoveWidget(mScrollWidget);
            RemoveWidget(mLeftButton);
            RemoveWidget(mRightButton);
            if (mYesButton != null)
            {
                mYesButton.SetVisible(false);
                mYesButton.mNavIgnore = true;
            }
            // Duel's one page on left from Multi Player (whose panel is MPMenu's); the rest (Master Duel too, from
            // Single Player) go to the wait panel.
            bool aMaster = MainMenu.IsConsoleMasterDuel(mApp);
            ConsoleMural.SetMode(mApp.mGameMode == GameMode.GAMEMODE_DUEL && !aMaster ? ConsoleMural.MODE_DUEL : ConsoleMural.MODE_WAIT);
            if (aMaster)
            {
                // The PS3's page heading for the mode.
                mDialogHeader = SexyAppBase.Loc("Master Duel");
            }

            // The page of the level last played (a new game: its pack's).
            int aFind = sConsoleLastIndex >= 0 ? sConsoleLastIndex : mApp.mCurStage * 5 + mApp.mCurLevel;
            mPage = mNewGame ? (ThunderballApp.mGameLevelPack == 1 ? 1 : 0) : GetConsolePageOf(aFind / 5);
            mConsoleList = new ConsoleLevelList(this, this, CONSOLE_ROW_ID, FillConsoleRow);
            // It opens on the stage of the level last played (0x367858).
            mConsoleList.SetEntries(BuildConsoleList(), aFind);

            if (!IsConsoleChallenge)
            {
                mConsoleRandom = BigMenuButton.MakeDialogButton(CONSOLE_RANDOM_ID, this, "Random");
                AddWidget(mConsoleRandom);
            }
            mConsoleBack = BigMenuButton.MakeDialogButton(CONSOLE_BACK_ID, this, "Back");
            AddWidget(mConsoleBack);

            mConsolePrev = new ConsolePageArrow(GameArrowButton.ARROW_LEFT, CONSOLE_PREV_PAGE_ID, this);
            mConsoleNext = new ConsolePageArrow(GameArrowButton.ARROW_RIGHT, CONSOLE_NEXT_PAGE_ID, this);
            AddWidget(mConsolePrev);
            AddWidget(mConsoleNext);
            UpdateConsoleArrows();
        }

        /// <summary>The page showing a stage, or the first.</summary>
        private int GetConsolePageOf(int theStage)
        {
            for (int aPage = 0; aPage < GetNumPages(); aPage++)
            {
                if (mThumbnails.GetNavPageStages(aPage).Contains(theStage))
                {
                    return aPage;
                }
            }
            return 0;
        }

        /// <summary>Shows the arrows there is a page for, each with the logo of the page it goes to.</summary>
        private void UpdateConsoleArrows()
        {
            mConsolePrev.SetVisible(!MenuNav.ControllerActive && mShowArrows && mPage > 0);
            mConsoleNext.SetVisible(!MenuNav.ControllerActive && mShowArrows && mPage < GetNumPages() - 1);
            if (mConsolePrev.mVisible)
            {
                mConsolePrev.mLogo = GetPageLogo(mPage - 1);
            }
            if (mConsoleNext.mVisible)
            {
                mConsoleNext.mLogo = GetPageLogo(mPage + 1);
            }
        }

        /// <summary>Turns to a page: its list, from its top, with the focus on its first row if the list had it.</summary>
        private void ShowConsolePage(int thePage)
        {
            if (!mShowArrows || thePage < 0 || thePage >= GetNumPages() || thePage == mPage)
            {
                return;
            }
            bool hadFocus = mConsoleList.FocusSlot() >= 0;
            mPage = thePage;
            mConsoleList.SetEntries(BuildConsoleList(), -1);
            UpdateConsoleArrows();
            if (hadFocus)
            {
                MenuNav.Select(new NavTarget(mConsoleRows[1]));
            }
            mApp.PlaySample(Res.SOUND_BUTTON1);
        }

        /// <summary>The levels of the page shown, stage by stage.</summary>
        private List<int> BuildConsoleList()
        {
            List<int> aList = new List<int>();
            // Port: the page shown (mPage), not the console's one list of everything.
            foreach (int aStage in mThumbnails.GetNavPageStages(mPage))
            {
                for (int aLevel = 0; aLevel < 5; aLevel++)
                {
                    int anIndex = aStage * 5 + aLevel;
                    if (anIndex >= mThumbnails.mLevels.Count || mThumbnails.mLevels[anIndex].mLevelInfo == null)
                    {
                        continue;
                    }
                    aList.Add(anIndex);
                }
            }
            return aList;
        }

        /// <summary>Fills a row with a level (0x365678): its name, where it is, its master, lock and ribbon.</summary>
        private void FillConsoleRow(ConsoleLevelRow theRow, int anIndex)
        {
            theRow.mIndex = anIndex;
            LevelThumbnailsWidget.LevelDisplayInfo anInfo = mThumbnails.mLevels[anIndex];
            theRow.mName = anInfo.mName;
            theRow.mLevelLocked = anInfo.mLocked;
            theRow.mCleared = anInfo.mCleared;
            theRow.mAced = anInfo.mAced;
            theRow.mSub = GetConsoleWhere(anIndex / 5, anIndex % 5);
            theRow.mMaster = GetConsoleMaster(anIndex / 5);
        }

        /// <summary>Port addition: a page's name, for the rows' second line.</summary>
        private static string GetConsolePageName(int theLogo)
        {
            switch (theLogo)
            {
                case GameArrowButton.LOGO_NIGHTS:
                    return "Peggle Nights";
                case GameArrowButton.LOGO_NIGHTSDLC:
                    return "Nights Bonus";
                case GameArrowButton.LOGO_EXTREME:
                    return "Peggle Extreme";
                case GameArrowButton.LOGO_WOW:
                    return "Peggle WoW";
                case GameArrowButton.LOGO_DUALSHOT:
                    return "Peggle Dual Shot";
                default:
                    return "Peggle";
            }
        }

        /// <summary>Where a level is (the console's "%s %d" of the stage and level), e.g. "Peggle Nights: Stage 3-2".</summary>
        private string GetConsoleWhere(int theStage, int theLevel)
        {
            int aLevel = theLevel + 1;
            if (StageMgr.IsCustomStage(theStage))
            {
                string aName = mApp.mStageMgr.GetStageInfo(theStage)?.mCustomName ?? "";
                return aName + " - " + aLevel;
            }
            BonusPage aPage = StageMgr.GetBonusPage(theStage);
            if (aPage == null)
            {
                bool isNights = theStage >= Sexy.Layout.NUM_STAGES_PEGGLE;
                int aStage = isNights ? theStage - Sexy.Layout.NUM_STAGES_PEGGLE + 1 : theStage + 1;
                return SexyAppBase.Loc(isNights ? "Peggle Nights" : "Peggle") + ": " + SexyAppBase.Loc("Stage") + " " + aStage + "-" + aLevel;
            }
            int aPageStage = theStage - aPage.mFirstStage;
            if (aPage.mOnPeggleRows)
            {
                return SexyAppBase.Loc("Demo Levels") + " " + (aPageStage + 1) + "-" + aLevel;
            }
            string aPageName = SexyAppBase.Loc(GetConsolePageName(aPage.mLogoCel));
            if (aPage.mLogoCel == GameArrowButton.LOGO_NIGHTSDLC)
            {
                string[] aNames = { "Spring Fever: Day 1", "Spring Fever: Day 2", "Holiday 2008", "Peggle Art Contest" };
                if (aPageStage < aNames.Length)
                {
                    return SexyAppBase.Loc(aNames[aPageStage]) + " - " + aLevel;
                }
            }
            if (aPage.HasAdventure && aPageStage >= aPage.AdventureStages)
            {
                return SexyAppBase.Loc("WoW Addon") + " " + (aPageStage - aPage.AdventureStages + 1) + "-" + aLevel;
            }
            return aPageName + ": " + SexyAppBase.Loc("Stage") + " " + (aPageStage + 1) + "-" + aLevel;
        }

        /// <summary>A stage's master (the console's per-stage etching), or -1 for a stage without one.</summary>
        private static int GetConsoleMaster(int theStage)
        {
            if (StageMgr.IsCustomStage(theStage))
            {
                return -1;
            }
            BonusPage aPage = StageMgr.GetBonusPage(theStage);
            if (aPage == null)
            {
                return theStage < Sexy.Layout.NUM_STAGES_PEGGLE
                    ? SexyUtil.GetCharacterForStage(theStage, 0)
                    : SexyUtil.GetCharacterForStage(theStage - Sexy.Layout.NUM_STAGES_PEGGLE, 1);
            }
            int aPageStage = theStage - aPage.mFirstStage;
            if (aPage.mStageCharacters != null && aPageStage < aPage.mStageCharacters.Length)
            {
                return aPage.mStageCharacters[aPageStage];
            }
            return -1;
        }

        private void LayoutConsole()
        {
            if (mConsoleList == null)
            {
                return;
            }
            mConsoleList.Place();
            // The page arrows under the list, at its ends.
            int anArrowY = mHeight - mConsolePrev.ScaledHeight - 4;
            mConsolePrev.Resize(ConsoleLevelList.ROW_X, anArrowY, mConsolePrev.ScaledWidth, mConsolePrev.ScaledHeight);
            mConsoleNext.Resize(ConsoleLevelList.ROW_X + ConsoleLevelList.ROW_W - mConsoleNext.ScaledWidth, anArrowY, mConsoleNext.ScaledWidth, mConsoleNext.ScaledHeight);
            int aPanelX = Constants.CONSOLE_PC_ORIGIN_X + CONSOLE_PANEL_X;
            int aButtonY = Constants.CONSOLE_PC_ORIGIN_Y + 0x23c;
            const int BUTTON_W = 0x91;
            if (mConsoleRandom != null)
            {
                mConsoleRandom.Resize(aPanelX + 2, aButtonY, BUTTON_W, mConsoleRandom.mHeight);
                mConsoleBack.Resize(aPanelX + 300 - BUTTON_W - 2, aButtonY, BUTTON_W, mConsoleBack.mHeight);
            }
            else
            {
                mConsoleBack.Resize(aPanelX + 150 - BUTTON_W / 2, aButtonY, BUTTON_W, mConsoleBack.mHeight);
            }
        }

        public override void Update()
        {
            base.Update();
            if (mConsoleList == null)
            {
                return;
            }
            mConsoleRandom?.SetVisible(!MenuNav.ControllerActive);
            mConsoleBack.SetVisible(!MenuNav.ControllerActive);
            UpdateConsoleArrows();
            ConsoleMural.Update();
            mConsoleList.Update();
            // The scores slide in again for each level shown.
            if (mConsoleScoresOf != mConsoleDetail)
            {
                mConsoleScoresOf = mConsoleDetail;
                mConsoleScoreAnim = 0;
            }
            else if (mConsoleScoreAnim < 50)
            {
                mConsoleScoreAnim++;
            }
            mConsoleTick++;
            MarkDirty();
        }

        public override void MouseWheel(int theDelta)
        {
            if (mConsoleList == null)
            {
                base.MouseWheel(theDelta);
                return;
            }
            mConsoleList.MouseWheel(theDelta);
        }

        /// <summary>
        /// The scroll bar: its thumb drags, above or below it pages. (The three-argument overload: the widget manager
        /// calls it, and ThunderDialog's empty one never passed it on to the four-argument one.)
        /// </summary>
        public override void MouseDown(int x, int y, int theClickCount)
        {
            if (mConsoleList != null && mConsoleList.MouseDown(x, y))
            {
                return;
            }
            base.MouseDown(x, y, theClickCount);
        }

        /// <summary>Port: the scroll bar's thumb held: the list follows it.</summary>
        public override void MouseDrag(int x, int y)
        {
            if (mConsoleList != null && mConsoleList.MouseDrag(y))
            {
                return;
            }
            base.MouseDrag(x, y);
        }

        public override void MouseUp(int x, int y, int theBtnNum, int theClickCount)
        {
            mConsoleList?.MouseUp();
            base.MouseUp(x, y, theBtnNum, theClickCount);
        }

        /// <summary>Plays a level (0x36375c), or buzzes when it is locked.</summary>
        private void ConsolePlay(int theIndex)
        {
            if (theIndex < 0 || mScrollingOff)
            {
                return;
            }
            if (!mThumbnails.CanSelectLevel(theIndex / 5, theIndex % 5))
            {
                mApp.PlaySample(Res.SOUND_PENALTY);
                return;
            }
            sConsoleLastIndex = theIndex;
            mThumbnails.mSelected = theIndex;
            mApp.SetLevelPack(StageMgr.GetLevelPackForStage(theIndex / 5));
            mApp.mCurLevel = theIndex % 5;
            mApp.mCurStage = theIndex / 5;
            DoPlay();
        }

        /// <summary>X (0x3632e8 with -1): a random level of those shown, as the shared Random Level row picks.</summary>
        private void ConsolePlayRandom()
        {
            if (IsConsoleChallenge || mScrollingOff)
            {
                return;
            }
            int aStage = -1;
            int aLevel = -1;
            bool isDuel = mApp.mGameMode == GameMode.GAMEMODE_DUEL;
            mApp.mStageMgr.GetRandomLevel(mApp.mPlayerInfo, ref aStage, ref aLevel, isDuel, 0, true, false, HasBonusPages());
            if (aStage > -1 && aLevel > -1)
            {
                mThumbnails.mSelected = mThumbnails.GetRandomLevelIndex();
                mApp.mCurLevel = aLevel;
                mApp.mCurStage = aStage;
                mApp.SetLevelPack(StageMgr.GetLevelPackForStage(mApp.mCurStage));
                DoPlay();
            }
        }

        /// <summary>B (vf46): back to the menu it came from.</summary>
        private void ConsoleBack()
        {
            if (mScrollingOff)
            {
                return;
            }
            if (LanDuel.InDuel)
            {
                // (Leaves the duel: ButtonDepress.)
            }
            else if (MainMenu.IsConsoleMasterDuel(mApp))
            {
                MainMenu.sConsoleReturnPage = MainMenu.CONSOLE_PAGE_SINGLE;
                MainMenu.sConsoleReturnButton = MainMenu.MAINMENU_MASTER_DUEL;
            }
            else if (mApp.mGameMode != GameMode.GAMEMODE_DUEL)
            {
                MainMenu.sConsoleReturnPage = 1;
                MainMenu.sConsoleReturnButton = IsConsoleChallenge ? MainMenu.MAINMENU_CHALLENGE : MainMenu.MAINMENU_QUICKPLAY;
            }
            else
            {
                MainMenu.sConsoleReturnPage = MainMenu.CONSOLE_PAGE_MULTI;
                MainMenu.sConsoleReturnButton = MainMenu.MAINMENU_DUEL;
            }
            ButtonDepress(1000);
        }

        private bool ConsoleButtonDepress(int theId)
        {
            if (mConsoleList == null)
            {
                return false;
            }
            if (mConsoleList.OwnsId(theId))
            {
                ConsolePlay(mConsoleList.EntryForId(theId));
                return true;
            }
            if (theId == CONSOLE_RANDOM_ID)
            {
                ConsolePlayRandom();
                return true;
            }
            if (theId == CONSOLE_BACK_ID)
            {
                ConsoleBack();
                return true;
            }
            if (theId == CONSOLE_PREV_PAGE_ID || theId == CONSOLE_NEXT_PAGE_ID)
            {
                ShowConsolePage(mPage + (theId == CONSOLE_NEXT_PAGE_ID ? 1 : -1));
                return true;
            }
            return false;
        }

        private NavTarget ConsoleNavDefault()
        {
            return mConsoleList.NavDefault();
        }

        private bool ConsoleNavAction(NavAction theAction)
        {
            switch (theAction)
            {
                case NavAction.Back:
                    ConsoleBack();
                    return true;
                case NavAction.Extra:
                    ConsolePlayRandom();
                    return true;
                case NavAction.PageLeft:
                case NavAction.PageRight:
                    // Port: LB/RB turn the pages (the console's scrolled a stage).
                    ShowConsolePage(mPage + (theAction == NavAction.PageRight ? 1 : -1));
                    return true;
                case NavAction.Up:
                case NavAction.Down:
                    mConsoleList.NavUpDown(theAction == NavAction.Up);
                    return true;
                case NavAction.Left:
                case NavAction.Right:
                {
                    // The TV remote has no shoulders: its left/right turn the pages.
                    if (MenuNav.TvActive)
                    {
                        ShowConsolePage(mPage + (theAction == NavAction.Right ? 1 : -1));
                        return true;
                    }
                    if (MenuNav.ControllerActive) return true;
                    // Between the list and the buttons under the details.
                    List<NavTarget> aTargets = new List<NavTarget>();
                    if (mConsoleRandom != null)
                    {
                        aTargets.Add(new NavTarget(mConsoleRandom));
                    }
                    aTargets.Add(new NavTarget(mConsoleBack));
                    if (mConsoleList.FocusSlot() >= 0)
                    {
                        if (theAction == NavAction.Right)
                        {
                            MenuNav.Select(aTargets[0]);
                        }
                        return true;
                    }
                    int anAt = aTargets.FindIndex(t => t.mWidget == MenuNav.Selected.mWidget);
                    int aNext = anAt + (theAction == NavAction.Right ? 1 : -1);
                    if (aNext < 0)
                    {
                        MenuNav.Select(ConsoleNavDefault());
                    }
                    else if (aNext < aTargets.Count)
                    {
                        MenuNav.Select(aTargets[aNext]);
                    }
                    return true;
                }
            }
            return false;
        }

        private void DrawConsole(Graphics g)
        {
            ConsoleMural.Draw(g, this);
            g.PushState();
            g.Translate(Constants.CONSOLE_PC_ORIGIN_X, Constants.CONSOLE_PC_ORIGIN_Y);
            mConsoleList.DrawTrack(g);
            g.Translate(CONSOLE_PANEL_X, 0);
            DrawConsoleDetails(g);
            g.PopState();
            ConsoleTitleBar.Draw(g, mDialogHeader, 0x26c, -500, 1200);
            ConsoleLevelList.DrawPackLogo(g, GetPageLogo(mPage));
            DeferOverlay(0);
        }

        public override void DrawOverlay(Graphics g)
        {
            // A LAN duel's Choose Level: the level select fades in and out over the lobby's curtains (they are drawn over
            // it, fading).
            if (LanParty.sLobby != null && LanParty.sLobby.Choosing)
            {
                Graphics wide = g.Create(); wide.ClearClipRect();
                wide.Translate(-wide.mTransX, -wide.mTransY);
                ConsoleHelpBar.Draw(g, mHeight, (0, "Choose"), (1, "Back"), (2, "Random"), (6, "Previous"), (5, "Next"));
                LanParty.sLobby.DrawCurtains(wide, (int)(LanParty.sLobby.CurtainCover * 255));
                return;
            }
            LanDuelLobby aLobby = LanDuel.sLobby;
            if (aLobby != null && aLobby.Choosing)
            {
                int aCover = (int)(aLobby.CurtainCover * 255);
                Graphics aWide = g.Create();
                aWide.ClearClipRect();
                aWide.Translate(-aWide.mTransX, -aWide.mTransY);
                ConsoleHelpBar.Draw(g, mHeight, (0, "Choose"), (1, "Back"), (2, "Random"), (6, "Previous"), (5, "Next"));
                if (aCover > 0)
                {
                    aLobby.DrawCurtains(aWide, aCover);
                }
                return;
            }
            if (IsConsoleChallenge)
                ConsoleHelpBar.Draw(g, mHeight, (0, "Play"), (1, "Back"), (6, "Previous"), (5, "Next"));
            else
                ConsoleHelpBar.Draw(g, mHeight, (0, "Play"), (1, "Back"), (2, "Random"), (6, "Previous"), (5, "Next"));
        }

        /// <summary>The details (vf14, from x 500): the dialog box, the preview, the name, the ace score and the scores.</summary>
        private void DrawConsoleDetails(Graphics g)
        {
            g.SetColorizeImages(false);
            BigMenuButton.DrawStretchedBox(g, new TRect(0, 0, 300, 0x230), ConsoleRes.GetImage("IMAGE_DLG_DIALOGBOX"));

            int anIndex = mConsoleDetail;
            if (anIndex < 0 || anIndex >= mThumbnails.mLevels.Count)
            {
                return;
            }
            LevelThumbnailsWidget.LevelDisplayInfo anInfo = mThumbnails.mLevels[anIndex];
            bool isLocked = !mThumbnails.CanSelectLevel(anIndex / 5, anIndex % 5);

            // The preview, with the lock over it.
            TRect aPreview = new TRect(0x1a, 0x74, 0xf8, 0xb7);
            g.SetColorizeImages(false);
            SexyUtil.DrawLevelThumbnail(g, anIndex / 5, anIndex % 5, aPreview);
            if (isLocked)
            {
                Image aLock = ConsoleRes.GetImage("IMAGE_LS_LOCK");
                if (aLock != null)
                {
                    g.DrawImage(aLock, aPreview.mX, aPreview.mY, aPreview.mWidth, aPreview.mHeight);
                }
            }

            DrawConsolePreviewName(g, anInfo.mName);
            if (!isLocked)
            {
                ConsoleLevelRow.DrawAwards(g, anInfo.mCleared, anInfo.mAced, 0x118, 0x131, aceLeft: 0x14);
            }

            TRect aTextRect = DrawConsoleTextRect(g);
            g.SetColorizeImages(false);

            Font aSmall = Res.FONT_OVERLOAD16OUTLINE;
            g.SetFont(aSmall);
            g.SetColor(SexyUtil.MakeColor(0x88ff88, 0xff));
            bool isDuel = mApp.mGameMode == GameMode.GAMEMODE_DUEL;
            if (isDuel || IsConsoleChallenge)
            {
                string aText = LanDuel.InDuel
                    ? (LanDuel.Active ? SexyAppBase.Loc("Pick a level to duel") + " " + LanDuel.GetName(1) + "!" : SexyAppBase.Loc("Pick a level to duel!"))
                    : isDuel
                    ? ConsoleStrings.Get(MainMenu.IsConsoleMasterDuel(mApp) ? "face_off_computer" : "face_off_local")
                    : SexyAppBase.Loc("Pick a level for the challenge!");
                TRect aWrap = new TRect(aTextRect.mX + 0xc, aTextRect.mY + 0xc, aTextRect.mWidth - 0x18, aTextRect.mHeight - 0x18);
                WriteWordWrapped(g, aWrap, aText, -1, 0);
            }
            else
            {
                // Port: the ace score (the console's leaderboard has none), between the preview and the scores.
                LevelInfo aLevel = anInfo.mLevelInfo;
                string anAce = SexyAppBase.Loc("Ace Score: ") + SexyUtil.CommaSeperate(aLevel.mAceScore);
                g.DrawString(anAce, 0x96 - aSmall.StringWidth(anAce) / 2, 0x145);
                DrawConsoleScores(g, mApp.mHighScoreMgr.GetScores(aLevel.mName, false, aLevel.mAceScore), 0x161);
            }
            DrawConsoleTextRectFrame(g, aTextRect);
        }

        /// <summary>The level's name over the preview's foot (OVERLOAD24, centred on x 150 at y 300, squeezed to 211), then the gloss and the frame over the preview.</summary>
        internal static void DrawConsolePreviewName(Graphics g, string theName)
        {
            Font aFont = Res.FONT_OVERLOAD24OUTLINE;
            int aNameW = aFont.StringWidth(theName);
            BigMenuButton.PushScale(g, aNameW > 0xd3 ? 211.0f / aNameW : 1.0f, 1.0f, 0x96, 300);
            BigMenuButton.DrawGradientString(g, aFont, theName, 0x96 - aNameW / 2, 300, 0x034210, 0xabf929, 0xff);
            Graphics.PopTransform();
            g.SetColorizeImages(true);
            g.SetColor(SexyUtil.MakeColor(0xffffff, 0xff));
            Image aGloss = ConsoleRes.GetImage("IMAGE_DLG_GLOSS");
            if (aGloss != null)
            {
                g.DrawImage(aGloss, 0x1b, 0x75, 0xf6, 0xb5);
            }
            BigMenuButton.DrawStretchedBox(g, new TRect(0x14, 0x6e, 0x104, 0xc3), ConsoleRes.GetImage("IMAGE_DLG_SELECTORFRAME"));
        }

        /// <summary>The text rect under the preview (20,330,260,206), darkened.</summary>
        internal static TRect DrawConsoleTextRect(Graphics g)
        {
            TRect aTextRect = new TRect(0x14, 0x14a, 0x104, 0xce);
            g.SetColorizeImages(true);
            g.SetColor(SexyUtil.MakeColor(0, 0x7f));
            Image aRect = ConsoleRes.GetImage("IMAGE_DLG_TEXTRECT");
            if (aRect != null)
            {
                BigMenuButton.DrawStretchedBox(g, aTextRect, aRect);
            }
            else
            {
                g.FillRect(aTextRect);
            }
            return aTextRect;
        }

        /// <summary>Over the text rect when its text is on (0x36c8c4): a gloss at 0x8f and the blue frame.</summary>
        internal static void DrawConsoleTextRectFrame(Graphics g, TRect theTextRect)
        {
            g.SetColorizeImages(true);
            g.SetColor(SexyUtil.MakeColor(0xffffff, 0x8f));
            Image aGloss = ConsoleRes.GetImage("IMAGE_DLG_GLOSS");
            if (aGloss != null)
            {
                g.DrawImage(aGloss, theTextRect.mX + 6, theTextRect.mY + 6, theTextRect.mWidth - 0xc, theTextRect.mHeight - 0xc);
            }
            g.SetColor(SexyUtil.MakeColor(0xffffff, 0xff));
            BigMenuButton.DrawStretchedBox(g, theTextRect, ConsoleRes.GetImage("IMAGE_DLG_BLUEFRAME"));
            g.SetColorizeImages(false);
        }

        /// <summary>
        /// The top five as the console's leaderboard rows (vf14 0x36d7e8): 34 high, every other one darkened, sliding in
        /// from alternate sides; the name in OVERLOAD12 at +43 over "(rank)", both in a hue that steps with the rank
        /// (HSL 10 apart), and the score in OVERLOAD16 right at x 257. The player's new score pulses on a green bar in the
        /// name gradient.
        /// </summary>
        private void DrawConsoleScores(Graphics g, List<HighScoreEntry> theScores, int theTop)
        {
            g.PushState();
            g.ClipRect(0x17, 0x14d, 0xfe, 200);
            int aAnim = Math.Min(mConsoleScoreAnim, 50);
            int aBarAlpha = Math.Min(mConsoleScoreAnim, 20) * 0x7f / 20;
            Font aNameFont = Res.FONT_OVERLOAD12OUTLINE;
            Font aScoreFont = Res.FONT_OVERLOAD16OUTLINE;
            double aPulse = Math.Sin((mConsoleTick % 100) * Math.PI * 2 * 0.02);
            int aPulseAlpha = (int)(aPulse * 50 + 200);
            for (int i = 0; i < 5; i++)
            {
                int y = theTop + i * 0x22;
                // Even rows come in from the left, odd ones (with their dark bar) from the right.
                int aSlide = i % 2 == 1 ? 0xfe - aAnim * 0xfe / 50 : (aAnim - 50) * 0xfe / 50;
                if (i % 2 == 1)
                {
                    g.SetColor(SexyUtil.MakeColor(0, aBarAlpha));
                    g.FillRect(0x17 + aSlide, y, 0xfe, 0x22);
                }
                if (theScores == null || i >= theScores.Count)
                {
                    continue;
                }
                HighScoreEntry anEntry = theScores[i];
                string aScore = SexyUtil.CommaSeperate(anEntry.mScore);
                string aRank = "(" + (i + 1) + ")";
                int aScoreX = aSlide + 0x101 - aScoreFont.StringWidth(aScore);
                if (anEntry.mIsNew)
                {
                    g.SetColor(SexyUtil.MakeColor(0x03734f, Math.Clamp(aPulseAlpha, 0, 0xff)));
                    g.FillRect(aSlide + 0x1d, y, 0xf2, 0x22);
                    BigMenuButton.DrawGradientString(g, aScoreFont, aScore, aScoreX, y + 0x21, 0x034210, 0xabf929, 0xff);
                    DrawConsoleScoreName(g, aNameFont, anEntry.mName, aSlide + 0x2b, y + 0xc, aScoreX - 8, true, 0);
                    BigMenuButton.DrawGradientString(g, aNameFont, aRank, aSlide + 0x2b, y + 0x1c, 0x034210, 0xabf929, 0xff);
                    continue;
                }
                int aHue = (i * 10) % 0x100;
                if (aHue > 0x80)
                {
                    aHue = 0x100 - aHue;
                }
                int aColor = mApp.HSLToRGB(aHue, 0xff, 0x80) & 0xffffff;
                g.SetColor(SexyUtil.MakeColor(aColor, 0xff));
                g.SetFont(aScoreFont);
                g.DrawString(aScore, aScoreX, y + 0x21);
                DrawConsoleScoreName(g, aNameFont, anEntry.mName, aSlide + 0x2b, y + 0xc, aScoreX - 8, false, aColor);
                g.SetFont(aNameFont);
                g.DrawString(aRank, aSlide + 0x2b, y + 0x1c);
            }
            g.PopState();
        }

        /// <summary>A score's name, squeezed to end before its score where it would run into it.</summary>
        private static void DrawConsoleScoreName(Graphics g, Font theFont, string theName, int x, int y, int theRight, bool theNew, int theColor)
        {
            int aW = theFont.StringWidth(theName);
            int aRoom = theRight - x;
            bool squeeze = aW > aRoom && aRoom > 0;
            if (squeeze)
            {
                BigMenuButton.PushScale(g, (float)aRoom / aW, 1.0f, x, y);
            }
            if (theNew)
            {
                BigMenuButton.DrawGradientString(g, theFont, theName, x, y, 0x034210, 0xabf929, 0xff);
            }
            else
            {
                g.SetColor(SexyUtil.MakeColor(theColor, 0xff));
                g.SetFont(theFont);
                g.DrawString(theName, x, y);
            }
            if (squeeze)
            {
                Graphics.PopTransform();
            }
        }
    }
}
#endif
