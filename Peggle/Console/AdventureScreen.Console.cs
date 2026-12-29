#if PEGGLE_CONSOLE
using System;

namespace Sexy
{
    /// <summary>
    /// PS3 AdventureScreen statistics (draw 0x2cfa04, columns 0x2ceccc): all-time/current panels at
    /// (100,165)/(420,165), with OVERLOAD12OUTLINE rows. Enhanced's two local score tables are a second
    /// spread, retaining its stats-only flow rather than the console Adventure hub's game actions.
    /// </summary>
    public partial class AdventureScreen
    {
        private int mConsoleStatsPage;
        private ThunderButton mConsolePrevStats;
        private ThunderButton mConsoleNextStats;
        private ConsoleBackdrop mConsoleBackdrop;

        private void InitConsole()
        {
            mScores = mApp.mHighScoreMgr.GetScores("_adventure", false, -1);
            mBackButton = BigMenuButton.MakeDialogButton(1, this, "Back");
            mTrophiesButton = BigMenuButton.MakeDialogButton(0, this, "Trophies");
            mConsolePrevStats = BigMenuButton.MakeDialogButton(2, this, "Previous");
            mConsoleNextStats = BigMenuButton.MakeDialogButton(3, this, "Next");
            AddWidget(mBackButton);
            AddWidget(mTrophiesButton);
            AddWidget(mConsolePrevStats);
            AddWidget(mConsoleNextStats);
            Resize(mX, mY, mWidth, mHeight);
        }

        public override void Resize(int theX, int theY, int theWidth, int theHeight)
        {
            base.Resize(theX, theY, theWidth, theHeight);
            if (mBackButton == null) return;
            int x = Constants.CONSOLE_PC_ORIGIN_X;
            int y = Constants.CONSOLE_PC_ORIGIN_Y + 540;
            mConsolePrevStats.Resize(x + 40, y, 165, 50);
            mTrophiesButton.Resize(x + 225, y, 165, 50);
            mBackButton.Resize(x + 410, y, 165, 50);
            mConsoleNextStats.Resize(x + 595, y, 165, 50);
        }

        private static void DrawConsoleStatsTitle(Graphics g, int x, int y, string theTitle)
        {
            g.SetFont(Res.FONT_OVERLOAD16OUTLINE);
            g.SetColor(SexyUtil.MakeColor(0xffd305));
            g.PushState();
            float aScale = Math.Min(1, 270f / Math.Max(1, g.GetFont().StringWidth(theTitle)));
            g.SetScale(aScale, 1, x + 140, y);
            g.DrawString(theTitle, x + (280 - g.GetFont().StringWidth(theTitle)) / 2, y);
            g.PopState();
        }

        private static void DrawConsoleStatsRow(Graphics g, int x, int y, string theLabel, string theValue)
        {
            g.SetFont(Res.FONT_OVERLOAD12OUTLINE);
            int aValueW = g.GetFont().StringWidth(theValue);
            int aLabelW = g.GetFont().StringWidth(theLabel);
            float aScale = Math.Min(1, Math.Max(1, 255 - aValueW) / (float)Math.Max(1, aLabelW));
            g.SetColor(SexyUtil.MakeColor(0xffff00));
            g.PushState();
            g.SetScale(aScale, 1, x + 10, y);
            g.DrawString(theLabel, x + 10, y);
            g.PopState();
            g.SetColor(SexyUtil.MakeColor(0x88ff88));
            g.DrawString(theValue, x + 270 - aValueW, y);
        }

        private void DrawConsoleStatistics(Graphics g, int x, bool theAdventure)
        {
            DrawConsoleStatsTitle(g, x, 165, SexyAppBase.Loc(theAdventure ? "Your Current Adventure Stats" : "Your All-Time Stats"));
            GameStats aStats = theAdventure ? mPlayerInfo.GetmCurAdventureStats() : mPlayerInfo.mTotalStats;
            string[] aLabels = { "Shots:", "Free Balls:", "Style Shots:", "Best Shot:", "Best Fever:" };
            int[] aValues = { aStats.mShots, aStats.GetTotalFreeBalls(), aStats.GetTotalStyleShots(), aStats.mBestShot, aStats.mBestValue };
            int y = 190;
            for (int i = 0; i < aLabels.Length; i++, y += 18)
                DrawConsoleStatsRow(g, x, y, SexyAppBase.Loc(aLabels[i]), SexyUtil.CommaSeperate(aValues[i]));
            if (theAdventure)
            {
                DrawConsoleStatsRow(g, x, y, SexyAppBase.Loc("Total Score:"), SexyUtil.CommaSeperate(mPlayerInfo.GetmAdventureScore()));
                DrawConsoleStatsRow(g, x, y + 18, SexyAppBase.Loc("Retries:"), SexyUtil.CommaSeperate(mPlayerInfo.GetmAdventureNumRetries()));
            }
            else
            {
                DrawConsoleStatsRow(g, x, y, SexyAppBase.Loc("Challenges Finished:"), SexyUtil.CommaSeperate(mPlayerInfo.mPeggleTrophySet.Count + mPlayerInfo.mNightsTrophySet.Count) + " / " + mApp.mTrophyMgr.GetNumTrophies());
                DrawConsoleStatsRow(g, x, y + 18, SexyAppBase.Loc("Levels 100% Cleared:"), SexyUtil.CommaSeperate(mPlayerInfo.mPeggleClearedLevelSet.Count + mPlayerInfo.mNightsClearedLevelSet.Count) + " / 115");
                DrawConsoleStatsRow(g, x, y + 36, SexyAppBase.Loc("Levels Aced:"), SexyUtil.CommaSeperate(mPlayerInfo.mPeggleAcedLevelSet.Count + mPlayerInfo.mNightsAcedLevelSet.Count) + " / 115");
            }
        }

        private void DrawConsoleScores(Graphics g, int x, bool thePersonal)
        {
            DrawConsoleStatsTitle(g, x, 165, SexyAppBase.Loc(thePersonal ? "Your Best Scores" : "High Scores"));
            for (int i = 0; i < 10; i++)
            {
                int aScore = -1;
                string aName = "";
                if (thePersonal)
                {
                    int aIndex = mPlayerInfo.mAdventureHighScores.Count - i - 1;
                    if (aIndex >= 0) { aScore = mPlayerInfo.mAdventureHighScores[aIndex]; aName = mPlayerInfo.mName; }
                }
                else if (i < mScores.Count) { aScore = mScores[i].mScore; aName = mScores[i].mName; }
                int y = 195 + i * 25;
                g.SetFont(Res.FONT_OVERLOAD12OUTLINE);
                g.SetColor(SexyUtil.MakeColor(0xffff88));
                g.DrawString((i + 1) + ".", x + 10, y);
                if (aScore < 0) continue;
                string aValue = SexyUtil.CommaSeperate(aScore);
                int aValueW = g.GetFont().StringWidth(aValue);
                aName = SexyUtil.GetLocalizedPlayerName(aName);
                float aScale = Math.Min(1, Math.Max(1, 225 - aValueW) / (float)Math.Max(1, g.GetFont().StringWidth(aName)));
                g.PushState();
                g.SetScale(aScale, 1, x + 40, y);
                g.DrawString(aName, x + 40, y);
                g.PopState();
                g.SetColor(SexyUtil.MakeColor(0x88ff88));
                g.DrawString(aValue, x + 270 - aValueW, y);
            }
        }

        private void DrawConsole(Graphics g)
        {
            mConsoleBackdrop ??= new ConsoleBackdrop();
            mConsoleBackdrop.Draw(g, this, 1);
            g.PushState();
            g.Translate(Constants.CONSOLE_PC_ORIGIN_X, Constants.CONSOLE_PC_ORIGIN_Y);
            BigMenuButton.DrawStretchedBox(g, new TRect(0, 0, 800, 610), ConsoleRes.GetImage("IMAGE_DLG_DIALOGBOX"));
            ConsoleDialogStem.Draw(g, 800, mY + Constants.CONSOLE_PC_ORIGIN_Y);
            g.SetFont(Res.FONT_OVERLOAD24GRAD1);
            g.SetColor(SexyUtil.MakeColor(0xaaffff));
            string aTitle = CFormat.StrFormat(SexyAppBase.Loc("%s's Stats"), mPlayerInfo.mName);
            g.PushState();
            float aScale = Math.Min(1, 700f / Math.Max(1, g.GetFont().StringWidth(aTitle)));
            int headerBaseline = 7 + ConsoleTextLayout.CenteredBaseline(g.GetFont(), 36);
            g.SetScale(aScale, 1, 400, headerBaseline);
            g.DrawString(aTitle, 400 - g.GetFont().StringWidth(aTitle) / 2, headerBaseline);
            g.PopState();
            string aStage = CFormat.StrFormat(SexyAppBase.Loc("Stage %d-%d"), Math.Clamp(mPlayerInfo.GetmMaxStage() + 1, 1, mFromBoard ? 12 : 11),
                Math.Clamp(mPlayerInfo.GetmMaxLevel() + 1, 1, 5));
            g.SetFont(Res.FONT_OVERLOAD16OUTLINE);
            g.DrawString(aStage, 400 - g.GetFont().StringWidth(aStage) / 2, 108);
            foreach (int x in new[] { 100, 420 })
                BigMenuButton.DrawStretchedBox(g, new TRect(x - 8, 135, 296, 335), ConsoleRes.GetImage("IMAGE_DLG_BLUEFRAME"));
            if (mConsoleStatsPage == 0) { DrawConsoleStatistics(g, 100, false); DrawConsoleStatistics(g, 420, true); }
            else { DrawConsoleScores(g, 100, false); DrawConsoleScores(g, 420, true); }
            g.SetFont(Res.FONT_PLAINOUTLINE);
            g.SetColor(SexyUtil.MakeColor(0xffffff));
            string aPage = (mConsoleStatsPage + 1) + " / 2";
            g.DrawString(aPage, 400 - g.GetFont().StringWidth(aPage) / 2, 510);
            g.PopState();
            DeferOverlay(1);
        }

        public override void Update()
        {
            base.Update();
            bool pointer = !MenuNav.ControllerActive;
            mBackButton.SetVisible(pointer);
            mTrophiesButton.SetVisible(pointer);
            mConsolePrevStats.SetVisible(pointer);
            mConsoleNextStats.SetVisible(pointer);
        }

        public override void DrawOverlay(Graphics g)
        {
            if (MenuNav.GetTopDialog(mApp) != null) return;
            g.PushState();
            g.Translate(-mX, -mY);
            g.ClearClipRect();
            ConsoleHelpBar.Draw(g, mApp.mHeight, (0, "Trophies"), (1, "Back"), (7, "Change Page"));
            g.PopState();
        }
    }
}
#endif
