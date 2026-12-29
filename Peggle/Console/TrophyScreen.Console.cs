#if PEGGLE_CONSOLE
using System;
using System.Collections.Generic;

namespace Sexy
{
    /// <summary>
    /// Enhanced's Challenge browser as the PS3's: on the console a Challenge is picked on the LevelScreen itself (draw
    /// vf14 0x36be50, mode 2), so this is that screen over the challenges of the game picked (Peggle's or Nights', kept
    /// apart as the game select menu has them). The list of every challenge of the game, a BigLevelButton each with
    /// its name and "Challenge 3-2" under it (no etching), the level's thumbnail and the won badge, five in view and
    /// wrapping round (ConsoleLevelList); the scroll bar on its left; and the details on the right: the preview with
    /// the challenge's name over its foot, then in the text rect its group's name in yellow, its description in green
    /// and "Your Best:" with the best score. A (or a click on a row) plays it, B goes back, LB/RB scroll a group.
    /// The shared challenge definitions, best scores, rules and launch actions are retained. Port additions: a random
    /// challenge's preview is a question mark, a multi-level one cycles its levels' previews, and the game's logo is
    /// shown over the list.
    /// </summary>
    public partial class TrophyScreen : INavHandler
    {
        private const int CONSOLE_ROW_ID = 100;

        private ConsoleLevelList mConsoleList;

        /// <summary>The level of a multi-level challenge the preview shows, and the updates it has shown it.</summary>
        private int mConsolePreviewLevel;

        private int mConsolePreviewTime;

        private TrophyThumbnailsWidget.TrophyDisplayInfo ConsoleSelected => mThumbnails.mTrophies[mThumbnails.mSelected];

        private void InitConsole(bool theNewChallenge)
        {
            ConsoleMural.SetMode(ConsoleMural.MODE_WAIT);
            mAutoSizeYesButton = false;
            mDialogHeader = "";
            mYesButton.Dispose();
            mYesButton = BigMenuButton.MakeDialogButton(1000, this, "Back");
            mConsoleList = new ConsoleLevelList(this, this, CONSOLE_ROW_ID, FillConsoleRow);
            foreach (ConsoleLevelRow aRow in mConsoleList.mRows)
            {
                ConsoleLevelRow aThis = aRow;
                aRow.mDrawThumbnail = (g, rect) => DrawConsoleChallengePreview(g, rect, aThis.mEntry, 0);
            }
            List<int> aList = new List<int>();
            for (int aRow = 0; aRow < mThumbnails.mRowFirst.Count; aRow++)
            {
                for (int i = 0; i < mThumbnails.mRowCount[aRow]; i++)
                {
                    aList.Add(mThumbnails.mRowFirst[aRow] + i);
                }
            }
            // It opens on the challenge last played (a new challenge: the first).
            int aStart = aList.Count > 0 ? aList[0] : 0;
            if (!theNewChallenge)
            {
                int aFound = aList.FindIndex(i => mThumbnails.mTrophies[i].mTrophy.mId == mApp.mChallengeId);
                if (aFound >= 0)
                {
                    aStart = aList[aFound];
                }
            }
            mConsoleList.SetEntries(aList, aStart);
            SelectConsoleChallenge(aStart);
        }

        /// <summary>A row for a challenge: its name, "Challenge group-n", its level's thumbnail and the won badge.</summary>
        private void FillConsoleRow(ConsoleLevelRow theRow, int theChallenge)
        {
            TrophyThumbnailsWidget.TrophyDisplayInfo anInfo = mThumbnails.mTrophies[theChallenge];
            TrophyInfo aTrophy = anInfo.mTrophy;
            LevelInfo aLevel = anInfo.mIsRandom ? null : mApp.mStageMgr.GetLevelInfoByName(aTrophy.mLevels[0]);
            int aGroup = mThumbnails.GetRowOf(theChallenge);
            theRow.mIndex = aLevel == null ? -1 : aLevel.mStage * 5 + aLevel.mLevel;
            // Bjorn's light blue, without the etching (as the console's Challenge rows).
            theRow.mMaster = 0;
            theRow.mHideEtching = true;
            theRow.mName = aTrophy.mName;
            theRow.mSub = SexyAppBase.Loc("Challenge") + " " + (aGroup + 1) + "-" + (theChallenge - mThumbnails.mRowFirst[aGroup] + 1);
            theRow.mLevelLocked = false;
            theRow.mCleared = false;
            theRow.mAced = false;
            theRow.mChallengeWon = anInfo.mWon;
        }

        private void ResizeConsole()
        {
            if (mConsoleList == null) return;
            mConsoleList.Place();
            const int BUTTON_W = 0x91;
            int aPanelX = Constants.CONSOLE_PC_ORIGIN_X + 500;
            mYesButton.Resize(mX + aPanelX + 150 - BUTTON_W / 2, mY + Constants.CONSOLE_PC_ORIGIN_Y + 0x23c, BUTTON_W, mYesButton.mHeight);
        }

        /// <summary>Shows a challenge in the details (and makes it the one Play starts).</summary>
        private void SelectConsoleChallenge(int theIndex)
        {
            if (theIndex < 0) return;
            mThumbnails.mSelected = theIndex;
            mConsolePreviewLevel = 0;
            mConsolePreviewTime = 0;
            // The shared screen's scroll, kept for its return.
            int aGroup = Math.Max(mThumbnails.GetRowOf(theIndex), 0);
            mThumbnails.mY = -aGroup * (TrophyThumbnailsWidget.ROW_HEIGHT + Sexy.Layout.TROPHY_SCR_ROW_GAP_W);
            MarkDirty();
        }

        private void DrawConsoleChallengePreview(Graphics g, TRect theRect, int theIndex, int theLevel)
        {
            if (theIndex < 0) return;
            var anInfo = mThumbnails.mTrophies[theIndex];
            LevelInfo aLevel = anInfo.mIsRandom ? null : mApp.mStageMgr.GetLevelInfoByName(anInfo.mTrophy.mLevels[theLevel]);
            g.PushState();
            g.SetColorizeImages(false);
            // A random challenge's picture (PS3 0x365678, "Rand%d"): IMAGE_LS_RANDOMLEVEL's cel for its number of
            // levels, one more coloured segment each: 1-6 levels cels 0-5, 10 levels cel 6.
            Image aRandom = aLevel == null ? ConsoleRes.GetImage("IMAGE_LS_RANDOMLEVEL") : null;
            if (aLevel != null) SexyUtil.DrawLevelThumbnail(g, aLevel.mStage, aLevel.mLevel, theRect);
            else if (aRandom != null)
            {
                int aCount = anInfo.mTrophy.mLevels.Count;
                int aCel = aCount >= 1 && aCount <= 6 ? aCount - 1 : aCount == 10 ? 6 : 0;
                g.DrawImage(aRandom, theRect, aRandom.GetCelRect(aCel));
            }
            else
            {
                g.SetColor(SexyUtil.MakeColor(0x151044)); g.FillRect(theRect);
                g.SetFont(Res.FONT_OVERLOAD24GRAD1); g.SetColor(SexyUtil.MakeColor(0xb6ffff));
                int y = theRect.mY + (theRect.mHeight + g.GetFont().GetAscent()) / 2;
                g.DrawString("?", theRect.mX + (theRect.mWidth - g.GetFont().StringWidth("?")) / 2, y);
            }
            g.PopState();
        }

        private void DrawConsole(Graphics g)
        {
            ConsoleMural.Draw(g, this);
            g.PushState();
            g.Translate(Constants.CONSOLE_PC_ORIGIN_X, Constants.CONSOLE_PC_ORIGIN_Y);
            mConsoleList.DrawTrack(g);
            g.Translate(500, 0);
            DrawConsoleDetails(g);
            g.PopState();
            ConsoleTitleBar.Draw(g, SexyAppBase.Loc("Challenge"), 0x26c, -500, 1200);
            ConsoleLevelList.DrawPackLogo(g, ThunderballApp.mGameLevelPack == 1 ? GameArrowButton.LOGO_NIGHTS : GameArrowButton.LOGO_PEGGLE);
            DeferOverlay(0);
        }

        /// <summary>The details (vf14 mode 2, from x 500).</summary>
        private void DrawConsoleDetails(Graphics g)
        {
            g.SetColorizeImages(false);
            BigMenuButton.DrawStretchedBox(g, new TRect(0, 0, 300, 0x230), ConsoleRes.GetImage("IMAGE_DLG_DIALOGBOX"));
            if (mThumbnails.mSelected < 0) return;
            var anInfo = ConsoleSelected;
            TrophyInfo aTrophy = anInfo.mTrophy;

            // The preview (a multi-level challenge's levels in turn, with which it is), the name over its foot.
            TRect aPreview = new TRect(0x1a, 0x74, 0xf8, 0xb7);
            DrawConsoleChallengePreview(g, aPreview, mThumbnails.mSelected, mConsolePreviewLevel);
            int aLevels = anInfo.mIsRandom ? 1 : aTrophy.mLevels.Count;
            if (aLevels > 1)
            {
                Font aCount = Res.FONT_OVERLOAD12OUTLINE;
                string aText = (mConsolePreviewLevel + 1) + " / " + aLevels;
                g.SetFont(aCount);
                g.SetColor(SexyUtil.MakeColor(0xffffff));
                g.DrawString(aText, aPreview.mX + aPreview.mWidth - 8 - aCount.StringWidth(aText), aPreview.mY + 6 + aCount.GetAscent());
            }
            LevelScreen.DrawConsolePreviewName(g, aTrophy.mName);
            if (anInfo.mWon)
            {
                Image aBadge = ConsoleRes.GetImage("IMAGE_LS_CHALLENGEBADGE");
                if (aBadge != null)
                {
                    int aSize = aBadge.mWidth / 2;
                    g.SetColorizeImages(false);
                    g.DrawImage(aBadge, 0x118 - aSize, 0x131 - aSize, aSize, aSize);
                }
            }

            // The text rect: the group's name in yellow, the description in green under it, and the best score.
            TRect aTextRect = LevelScreen.DrawConsoleTextRect(g);
            g.SetColorizeImages(false);
            g.PushState();
            g.ClipRect(aTextRect.mX + 3, aTextRect.mY + 3, aTextRect.mWidth - 6, aTextRect.mHeight - 6);
            TRect aTitle = new TRect(0x21, 0x16b, 0xea, 0xa0);
            string aGroup = anInfo.mPage.mName;
            g.SetFont(Res.FONT_OVERLOAD16OUTLINE);
            g.SetColor(SexyUtil.MakeColor(0xffff00));
            int aTitleH = g.GetWordWrappedHeight(aTitle.mWidth, aGroup);
            g.WriteWordWrapped(aTitle, aGroup, -1, 0);
            string aDesc = aTrophy.mDesc.Length == 0 ? anInfo.mPage.mDesc : aTrophy.mDesc;
            g.SetFont(Res.FONT_OVERLOAD12OUTLINE);
            g.SetColor(SexyUtil.MakeColor(0x88ff88));
            g.WriteWordWrapped(new TRect(0x2b, 0x16b + aTitleH, 0xd6, 0xa0), aDesc, -1, 0);
            if (anInfo.mTopScore > 0)
            {
                Font aFont = Res.FONT_OVERLOAD16OUTLINE;
                BigMenuButton.DrawGradientString(g, aFont, SexyAppBase.Loc("Your Best: "), 0x2b, 0x1eb, 0x034210, 0xabf929, 0xff);
                string aScore = SexyUtil.CommaSeperate(anInfo.mTopScore);
                BigMenuButton.DrawGradientString(g, aFont, aScore, 0x2b + 0xd6 - aFont.StringWidth(aScore), 0x201, 0x034210, 0xabf929, 0xff);
            }
            g.PopState();
            LevelScreen.DrawConsoleTextRectFrame(g, aTextRect);
        }

        public override void Update()
        {
            base.Update();
            ConsoleMural.Update();
            mConsoleList.Update();
            if (mConsoleList.mDetail >= 0 && mConsoleList.mDetail != mThumbnails.mSelected)
            {
                SelectConsoleChallenge(mConsoleList.mDetail);
            }
            // Port: a multi-level challenge's preview goes through its levels, two seconds each.
            var anInfo = ConsoleSelected;
            if (!anInfo.mIsRandom && anInfo.mTrophy.mLevels.Count > 1 && ++mConsolePreviewTime >= 200)
            {
                mConsolePreviewTime = 0;
                mConsolePreviewLevel = (mConsolePreviewLevel + 1) % anInfo.mTrophy.mLevels.Count;
            }
            mYesButton.SetVisible(!MenuNav.ControllerActive);
            MarkDirty();
        }

        public override void DrawOverlay(Graphics g)
            => ConsoleHelpBar.Draw(g, mHeight, (0, "Select"), (1, "Back"));

        public override void MouseWheel(int theDelta)
        {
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

        private void ConsoleButtonDepress(int theId)
        {
            if (mConsoleList.OwnsId(theId))
            {
                int aChallenge = mConsoleList.EntryForId(theId);
                if (aChallenge >= 0)
                {
                    SelectConsoleChallenge(aChallenge);
                    DoPlay();
                }
            }
            else if (theId == 1000)
            {
                MainMenu.sConsoleReturnPage = 1; MainMenu.sConsoleReturnButton = MainMenu.MAINMENU_CHALLENGE;
                mApp.DoToMenu();
            }
        }

        NavTarget INavHandler.NavDefault() => mConsoleList.NavDefault();

        void INavHandler.NavSelectionChanged()
        {
        }

        bool INavHandler.NavAction(NavAction theAction)
        {
            switch (theAction)
            {
                case NavAction.Back:
                    ConsoleButtonDepress(1000);
                    return true;
                case NavAction.PageLeft:
                case NavAction.PageRight:
                    // LB/RB scroll a group (the console's stage scroll).
                    mConsoleList.ScrollBy(theAction == NavAction.PageLeft ? -5 : 5);
                    return true;
                case NavAction.Up:
                case NavAction.Down:
                    mConsoleList.NavUpDown(theAction == NavAction.Up);
                    return true;
                case NavAction.Left:
                case NavAction.Right:
                    if (MenuNav.ControllerActive) return true;
                    // Between the list and Back under the details.
                    if (theAction == NavAction.Right && mConsoleList.FocusSlot() >= 0) MenuNav.Select(new NavTarget(mYesButton));
                    else if (theAction == NavAction.Left && mConsoleList.FocusSlot() < 0) MenuNav.Select(mConsoleList.NavDefault());
                    return true;
            }
            return false;
        }
    }
}
#endif
