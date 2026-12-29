#if PEGGLE_CONSOLE
using System;

namespace Sexy
{
    /// <summary>
    /// Console results presentation, from the PS3 EndLevelDialog: init 0x32c190, draw 0x32b958,
    /// layout 0x325dc8, height 0x3263c8, board placement 0x1f9544. The shared Init, ComputeStats,
    /// UpdateStats and ButtonDepress still own the results, rewards and follow-up actions.
    /// </summary>
    public partial class EndLevelDialog
    {
        private void CreateConsole()
        {
            mContentInsets = new Insets(35, 20, 35, 26);
            mSpaceAfterHeader = 32;
            mButtonHeight = 55;
            mYesButton.Dispose();
            mNoButton.Dispose();
            mYesButton = BigMenuButton.MakeDialogButton(1000, this, "");
            mNoButton = BigMenuButton.MakeDialogButton(1001, this, "");
            mExtraButton.Dispose();
            mExtraButton = BigMenuButton.MakeDialogButton(0, this, "");
            mExtraButton.SetVisible(false);
            mScrollWidget.mDrawTopShadow = false;
            mScrollWidget.mDrawBottomShadow = false;
            mScrollWidget.EnableIndicators(null);
        }

        private void InitConsole()
        {
            mWidth = mTwoPlayerCountUp ? 500 : 440;
            // BigMenuButton renders the large console dialog sheet, including after shared Adventure
            // Init assigns the mobile play-arrow's component image to the continuation button.
            mRaiseNoButton = mType == MODE_LEVEL_COMPLETE && !mShowYesButton;
            InitLiveDuel();
        }

        /// <summary>0x3263c8, including Dialog::GetPreferredHeight's separate visible button slots.</summary>
        private float mConsoleContentScale = 1;

        private int ConsoleButtonCount => (mShowYesButton ? 1 : 0) + (mShowNoButton ? 1 : 0) + (mShowExtraButton ? 1 : 0);

        private int GetConsoleHeight()
        {
            // Measure exactly what the selected result state draws, including wrapped tips.
            // The old native-height estimate omitted part of our font/portrait bounds and
            // turned an ordinary Level Complete panel into a clipped scrolling viewport.
            int body = GetConsoleContentHeight();
            int footer = ConsoleButtonCount == 0 ? 0 : ConsoleButtonCount * 55 - 5 + 12;
            return GetTop() - mY + body + footer + mContentInsets.mBottom + mBackgroundInsets.mBottom;
        }

        private int GetConsoleContentHeight()
        {
            Graphics g = Graphics.GetNew();
            g.SetClipRect(0, 0, 0, 0);
            int aCount = mUpdateCnt;
            int aComplete = mAdventureCompleteCount;
            mUpdateCnt = 0xffff;
            mAdventureCompleteCount = 0;
            DrawConsoleContents(g);
            int h = mDrawY;
            if (mJustBeatAdventure)
            {
                mAdventureCompleteCount = 0xffff;
                DrawConsoleContents(g);
                h = Math.Max(h, mDrawY);
            }
            mUpdateCnt = aCount;
            mAdventureCompleteCount = aComplete;
            g.PrepareForReuse();
            return h;
        }

        public void PlaceConsole()
        {
            if (mLiveDuel)
            {
                PlaceLiveDuel();
                return;
            }
            int h = GetConsoleHeight();
            // Keep the native panel within the playfield. Longer Enhanced/localised result
            // states fit their complete contents into the available area without scrolling.
            h = Math.Min(h, 578);
            int y = Math.Max((600 - h) / 2, 55);
            if (y + h > 590) y = 590 - h;
            Resize(Constants.CONSOLE_PC_ORIGIN_X + (800 - mWidth) / 2, Constants.CONSOLE_PC_ORIGIN_Y + y, mWidth, h);
        }

        /// <summary>0x325dc8: vertically stacked buttons, x GetLeft+30, content width-60, 50 tall.</summary>
        private void ResizeConsole()
        {
            if (mScrollWidget == null) return;
            if (mLiveDuel)
            {
                ResizeLiveDuel();
                return;
            }
            int x = GetLeft() + 30;
            int w = GetWidth() - 60;
            int bottom = mY + mHeight - mContentInsets.mBottom - mBackgroundInsets.mBottom;
            foreach (var button in new[] { mYesButton, mNoButton, mExtraButton })
            {
                bool show = button == mYesButton ? mShowYesButton : button == mNoButton ? mShowNoButton : mShowExtraButton;
                if (!show) continue;
                button.Resize(x, bottom - 50, w, 50);
                bottom -= 55;
            }
            int top = GetTop() - mY;
            int height = Math.Max(1, bottom - mY - top - (ConsoleButtonCount > 0 ? 7 : 0));
            mConsoleContentScale = Math.Min(1, height / (float)Math.Max(1, mContentHeight));
            mContentWidget.Resize(0, 0, mWidth, height);
            mScrollWidget.Resize(0, top, mWidth, height);
            mScrollWidget.SetScrollMode(ScrollWidget.ScrollMode.Disabled);
            mScrollWidget.ScrollToMin(false);
        }

        private void DrawConsoleFittedContents(Graphics g)
        {
            if (mLiveDuel) return;
            g.PushState();
            // Content is fully measured and fitted below; an inverse-scaled viewport must
            // not clip logical rows before the transform places them inside the panel.
            g.ClearClipRect();
            BigMenuButton.PushScale(g, mConsoleContentScale, mConsoleContentScale, mWidth / 2, 0);
            DrawConsoleContents(g);
            Graphics.PopTransform();
            g.PopState();
        }

        private void DrawConsole(Graphics g)
        {
            base.Draw(g);
            // ThunderDialog's hanging connector/segments (0x405140, enabled by the EndLevel ctor).
            Image aConnector = ConsoleRes.GetImage("IMAGE_DLG_CONNECTOR");
            Image aSegment = ConsoleRes.GetImage("IMAGE_DLG_SEGMENT");
            if (aConnector == null || aSegment == null) return;
            int y = -aConnector.mHeight - 24;
            for (; y + aSegment.mHeight + mY > -101; y -= 35)
            {
                g.DrawImage(aSegment, (mWidth - aSegment.mWidth) / 2, y);
            }
            g.DrawImage(aConnector, (mWidth - aConnector.mWidth) / 2, -aConnector.mHeight + 6);
            if (mLiveDuel)
            {
                DrawLiveDuel(g);
                DrawLiveDuelHelpBar(g);
            }
        }

        private void DrawConsoleContents(Graphics g)
        {
            // The scroll viewport clips at its top: leave room for the score font's ascent and
            // the progress portraits' frames, which extend above their image coordinates.
            mDrawY = 20;
            if (mAdventureCompleteCount != 0) DrawConsoleAdventureComplete(g);
            else if (mShowAdventureWin) DrawConsoleAdventureProgress(g);
            if (mTwoPlayer) DrawConsoleDuel(g);
            if (mShowStats) DrawConsoleStats(g);
            if (mChallengeText.Length > 0)
            {
                g.SetFont(mLinesFont);
                g.SetColor(SexyUtil.MakeColor(0xffff88));
                mDrawY += WriteWordWrapped(g, new TRect(37, mDrawY, mWidth - 74, 0), mChallengeText,
                    mLinesFont.GetLineSpacing() + mLineSpacingOffset, mTextAlign);
            }
            if (mTipText.Length > 0)
            {
                // 0x324600: PLAINOUTLINE at GetLeft+42, lightbulb at GetLeft-5.
                g.SetFont(Res.FONT_PLAINOUTLINE);
                g.SetColor(SexyUtil.MakeColor(0xfdfd87));
                int h = g.WriteWordWrapped(new TRect(77, mDrawY, mWidth - 112, 0), mTipText, -1, -1);
                Image aTip = ConsoleRes.GetImage("IMAGE_DLG_TIP");
                if (aTip != null) g.DrawImage(aTip, 30, mDrawY + (h - aTip.mHeight) / 2);
                mDrawY += Math.Max(h, aTip?.mHeight ?? 0);
            }
            // Port addition: keep Enhanced's local results table (PS3 used online leaderboards).
            if (mShowHighScores) DrawConsoleHighScores(g);
        }

        /// <summary>Score rows 0x32a894, big/small text helpers 0x32905c/0x329294.</summary>
        private void DrawConsoleStats(Graphics g)
        {
            if (mJustBeatAdventure && mAdventureCompleteCount == 0 && !mShowAdventureWin) mDrawY += 20;
            int y = mDrawY + 15;
            bool aLines = mType == MODE_LEVEL_COMPLETE;
            int aStep = aLines ? 34 : 29;
            if (mAdventureCompleteCount == 0 && aLines)
            {
                DrawConsoleBigStat(g, y, Loc("Total Score:"), mTotalScoreDisp, aLines);
                y += aStep;
            }
            bool anAdventure = mBoard.mGameMode == GameMode.GAMEMODE_ADVENTURE || mBoard.mGameMode == GameMode.GAMEMODE_ADVENTURE_NIGHTS;
            DrawConsoleBigStat(g, y, Loc(anAdventure ? "Level Score:" : "Score:"), mLevelScoreDisp, aLines);
            y += aStep;
            if (aLines && mTryBonus > 0)
            {
                int aTries = mBoard.mLogicMgr.mInt1bc;
                string aLabel = aTries == 1 ? "Win on 1st Try:" : aTries == 2 ? "Win on 2nd Try:" : aTries == 3 ? "Win on 3rd Try:" : "Try Bonus:";
                DrawConsoleBigStat(g, y, Loc(aLabel), mTryBonusDisp, aLines);
                y += aStep;
            }
            DrawConsoleSmallStat(g, 50, 170, y, Loc("Shots:"), mShots);
            DrawConsoleSmallStat(g, 50, 170, y + 22, Loc("Free Balls:"), mFreeBalls);
            DrawConsoleSmallStat(g, 50, 170, y + 44, Loc("% Cleared:"), mPctCleared);
            DrawConsoleSmallStat(g, 210, 390, y, Loc("Shot Points:"), mShotPoints);
            DrawConsoleSmallStat(g, 210, 390, y + 22, Loc("Fever Points:"), mFeverPoints);
            DrawConsoleSmallStat(g, 210, 390, y + 44, Loc("Style Points:"), mStylePoints);
            mDrawY = y + 66;
        }

        private static void DrawConsoleBigStat(Graphics g, int y, string theLabel, int theValue, bool theLine)
        {
            g.SetFont(Res.FONT_OVERLOAD16OUTLINE);
            g.SetColor(SexyUtil.MakeColor(0x66ffff));
            if (theLine) g.FillRect(50, y - 5, 340, 1);
            g.DrawString(theLabel, 50, y - 9);
            g.SetColor(SexyUtil.MakeColor(0xfeed00));
            string aValue = SexyUtil.CommaSeperate(theValue);
            g.DrawString(aValue, 390 - g.GetFont().StringWidth(aValue), y - 9);
        }

        private static void DrawConsoleSmallStat(Graphics g, int x, int theRight, int y, string theLabel, int theValue)
        {
            g.SetFont(Res.FONT_PLAIN);
            g.SetColor(SexyUtil.MakeColor(0xe3d540));
            g.DrawString(theLabel, x, y);
            g.SetColor(SexyUtil.MakeColor(0xb9f811));
            string aValue = SexyUtil.CommaSeperate(theValue);
            g.DrawString(aValue, theRight - g.GetFont().StringWidth(aValue), y);
        }

        /// <summary>0x324768: ten stage portraits in two rows; Marina/Master Stage uses the large plaque.</summary>
        private void DrawConsoleAdventureProgress(Graphics g)
        {
            if (ThunderballApp.mBonusAdventure != null) return; // Bonus Adventures have no console master-stage chart.
            int aStage = mStage - mApp.mPlayerInfo.mFirstAdventureStage;
            bool isNights = ThunderballApp.mGameLevelPack == 1;
            int aSegments = Math.Clamp(mLevel + 1, 1, 5);
            if (mUpdateCnt < 800 && mUpdateCnt / 40 % 2 == 0) aSegments--;
            if (aStage >= 10)
            {
                Image aPlaque = ConsoleRes.GetImage(isNights && aStage == 10 ? "IMAGE_MM_MARINASTAGE" : "IMAGE_DLG_MASTERSTAGE");
                if (aPlaque != null)
                {
                    int x = 230 - aPlaque.mWidth / 2;
                    int y = mDrawY + 90 - aPlaque.mHeight / 2;
                    g.DrawImage(aPlaque, x, y);
                    Image aProgress = ConsoleRes.GetImage("IMAGE_DLG_MASTERSTAGEPROGBAR");
                    if (aProgress != null)
                    {
                        TRect aRect = aProgress.GetCelRect(0);
                        int[] aWidths = { 0, 45, 89, 132, 176, aRect.mWidth };
                        aRect.mWidth = aWidths[aSegments];
                        if (aRect.mWidth > 0) g.DrawImage(aProgress, x + 9, y + 176, aRect);
                    }
                }
                mDrawY += 210;
                mAdventureWinBottom = mDrawY;
                return;
            }
            Image aChars = ConsoleRes.GetImage("IMAGE_CHR_CHARACTERS_NIGHTS");
            Image aShadows = ConsoleRes.GetImage("IMAGE_CHR_CHARACTERSHADOWS_NIGHTS");
            Image aProgressBar = ConsoleRes.GetImage("IMAGE_DLG_STAGEPROGRESSBAR");
            Image aStageBar = ConsoleRes.GetImage("IMAGE_DLG_STAGEBAR");
            if (aChars == null) return;
            for (int i = 0; i < 10; i++)
            {
                int x = 30 + i % 5 * 80;
                int y = mDrawY + i / 5 * 100;
                int aChar = SexyUtil.GetCharacterForStage(i, ThunderballApp.mGameLevelPack);
                Image aSheet = i > aStage && aShadows != null ? aShadows : aChars;
                TRect aCel = aSheet.GetCelRect(aChar);
                g.DrawImage(aSheet, x, y, aCel);
                if (i > aStage)
                {
                    Image aLock = ConsoleRes.GetImage("IMAGE_LS_LOCK_SMALL");
                    if (aLock != null)
                    {
                        g.SetColorizeImages(true);
                        g.SetColor(SexyUtil.MakeColor(0xffffff, 60));
                        g.DrawImage(aLock, x, y);
                        g.SetColorizeImages(false);
                    }
                }
                int aBarY = y + aCel.mHeight + 5;
                int aCount = i < aStage ? 5 : i == aStage ? aSegments : 0;
                if (aProgressBar != null)
                {
                    g.DrawImageCel(aProgressBar, x - 1, aBarY, aCount == 5 ? 2 : 0);
                    if (aCount > 0 && aCount < 5)
                    {
                        TRect aRect = aProgressBar.GetCelRect(1);
                        int[] aWidths = { 0, 12, 25, 37, 50 };
                        aRect.mWidth = aWidths[aCount];
                        g.DrawImage(aProgressBar, x - 1, aBarY, aRect);
                    }
                }
                BigMenuButton.DrawStretchedBox(g, new TRect(x - 8, y - 8, aCel.mWidth + 17, aCel.mHeight + 38),
                    ConsoleRes.GetImage(i == aStage ? "IMAGE_DLG_SELECTORFRAME" : "IMAGE_DLG_BLUEFRAME"));
                if (aStageBar != null) g.DrawImageCel(aStageBar, x - 4, aBarY - 7, i == aStage ? 1 : 0);
            }
            mDrawY += 210;
            mAdventureWinBottom = mDrawY;
        }

        /// <summary>0x328668: completion title, retries, efficiency bonus and final score, fading over 20 updates.</summary>
        private void DrawConsoleAdventureComplete(Graphics g)
        {
            int y = mDrawY + (mJustBeatAdventure ? 50 : 25);
            int anAlpha = Math.Clamp(mAdventureCompleteCount * 255 / 20, 0, 255);
            g.SetFont(Res.FONT_OVERLOAD24OUTLINE);
            g.SetColor(SexyUtil.MakeColor(0xffff00, anAlpha));
            WriteCenteredLine(g, y, Loc("Adventure Complete!"));
            string[] aLabels = { Loc("Retries:"), Loc("Efficiency Bonus:"), Loc("Final Score:") };
            string[] aValues = { mRetries.ToString(), SexyUtil.CommaSeperate(mEfficiencyBonusDisp), SexyUtil.CommaSeperate(mTotalScoreDisp) };
            for (int i = 0; i < 3; i++)
            {
                g.SetFont(Res.FONT_OVERLOAD16OUTLINE);
                g.SetColor(SexyUtil.MakeColor(0xffff88, anAlpha));
                g.DrawString(aLabels[i], 45, y + 42 + i * 20);
                g.SetColor(SexyUtil.MakeColor(0x88ff88, anAlpha));
                g.DrawString(aValues[i], mWidth - 45 - g.GetFont().StringWidth(aValues[i]), y + 42 + i * 20);
            }
            g.SetColor(SexyUtil.MakeColor(0xffffff, anAlpha));
            g.FillRect(45, y + 102, mWidth - 90, 1);
            g.SetColor(SexyUtil.MakeColor(0, anAlpha));
            g.FillRect(45, y + 103, mWidth - 90, 1);
            mDrawY = mAdventureWinBottom;
            if (mDrawY == 0) mDrawY = y + 103;
        }

        /// <summary>0x32945c. Uses Enhanced's Duel winner, count-up and match stats without changing its rules.</summary>
        private void DrawConsoleDuel(Graphics g)
        {
            LogicMgr aLogic = mBoard.mLogicMgr;
            int aTop = mDrawY;
            int aShown = Math.Max(aLogic.mScore[0], aLogic.mScore[1]);
            if (mUpdateCnt < 200) aShown = (int)((long)aShown * mUpdateCnt / 200);
            bool aDone = !mTwoPlayerCountUp || mUpdateCnt >= 200 || aLogic.mScore[0] <= aShown || aLogic.mScore[1] <= aShown;
            string aText = aLogic.mScore[0] == aLogic.mScore[1] ? Loc("It's a Tie!") : aDone
                ? Loc("%S Wins!").Replace("%S", SexyUtil.GetLocalizedPlayerName(aLogic.mPlayerNames[aLogic.mScore[0] < aLogic.mScore[1] ? 1 : 0])) : "";
            g.SetFont(Res.FONT_OVERLOAD24OUTLINE);
            g.SetColor(SexyUtil.MakeColor(0x88ff88));
            WriteCenteredLine(g, aTop + 30, aText);
            if (!mTwoPlayerCountUp)
            {
                mDrawY = aTop + g.GetFont().GetDescent() + 40;
                return;
            }
            int aBottom = aTop;
            for (int i = 0; i < 2; i++)
            {
                int x = i == 0 ? 40 : mWidth / 2 + 20;
                int aRight = i == 0 ? mWidth / 2 - 10 : mWidth - 30;
                int aCenter = i == 0 ? mWidth / 4 + 20 : mWidth * 3 / 4;
                g.SetFont(Res.FONT_OVERLOAD16OUTLINE);
                g.SetColor(SexyUtil.MakeColor(0xffff88));
                int y = aTop + g.GetFont().GetMaxCharHeight() + 40;
                string aName = SexyUtil.GetLocalizedPlayerName(aLogic.mPlayerNames[i]);
                int aNameWidth = g.GetFont().StringWidth(aName);
                g.PushState();
                float aScale = aNameWidth > 200 ? 200.0f / aNameWidth : 1.0f;
                g.SetScale(aScale, aScale, aCenter, y - 15);
                g.DrawString(aName, aCenter - aNameWidth / 2, y - 10);
                g.PopState();
                g.SetFont(Res.FONT_OVERLOAD24OUTLINE);
                string aScore = SexyUtil.CommaSeperate(Math.Min(aShown, aLogic.mScore[i]));
                g.DrawString(aScore, aCenter - g.GetFont().StringWidth(aScore) / 2, y + 32);
                g.FillRect(x, y + 33, aRight - x, 1);
                if (aDone)
                {
                    DrawConsoleSmallStat(g, x, aRight, y + 52, Loc("Wins:"), mApp.mTwoPlayerWins[i]);
                    DrawConsoleSmallStat(g, x, aRight, y + 66, Loc("Streak:"), mApp.mTwoPlayerWinner == i ? mApp.mTwoPlayerWinStreak : 0);
                    DrawConsoleSmallStat(g, x, aRight, y + 80, Loc("Fevers:"), mApp.mTwoPlayerFevers[i]);
                    DrawConsoleSmallStat(g, x, aRight, y + 94, Loc("Points:"), mApp.mTwoPlayerPoints[i]);
                }
                aBottom = Math.Max(aBottom, y + 108 + Res.FONT_PLAIN.GetDescent());
            }
            mDrawY = aBottom;
        }

        private void DrawConsoleHighScores(Graphics g)
        {
            if (mScores == null) return;
            int y = mDrawY + Res.FONT_OVERLOAD12OUTLINE.GetMaxCharHeight();
            g.SetFont(Res.FONT_OVERLOAD12OUTLINE);
            g.SetColor(SexyUtil.MakeColor(0xffffff));
            g.FillRect(50, mDrawY, mWidth - 100, 1);
            WriteCenteredLine(g, y, Loc("New High Score!"));
            y += g.GetFont().GetHeight();
            int aRank = 1;
            foreach (HighScoreEntry anEntry in mScores)
            {
                if (aRank > 10) break;
                g.SetFont(Res.FONT_OVERLOAD12OUTLINE);
                g.SetColor(SexyUtil.MakeColor(anEntry.mIsNew ? GlobalStaticVars.gSexyAppBase.HSLToRGB(mUpdateCnt % 255, 255, 128) : 0xffffff));
                if (anEntry.mIsNew)
                {
                    mNewScoreEntry = anEntry;
                    mHighScoreY = y - g.GetFont().GetAscent() + g.GetFont().GetHeight() / 2;
                }
                g.DrawString(aRank + ".", 50, y);
                // Bound long local profile names to the name column.
                g.PushState();
                g.ClipRect(80, y - g.GetFont().GetAscent(), mWidth - 230, g.GetFont().GetHeight());
                g.DrawString(SexyUtil.GetLocalizedPlayerName(anEntry.mName), 80, y);
                g.PopState();
                string aScore = SexyUtil.CommaSeperate(anEntry.mScore);
                g.SetFont(Res.FONT_OVERLOADMONO12);
                g.DrawString(aScore, mWidth - 50 - g.GetFont().StringWidth(aScore), y);
                y += Res.FONT_OVERLOAD12OUTLINE.GetHeight();
                aRank++;
            }
            mDrawY = y + 10;
        }
    }
}
#endif
