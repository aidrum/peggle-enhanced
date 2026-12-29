#if PEGGLE_CONSOLE
using System;

namespace Sexy
{
    /// <summary>
    /// Port addition (Console edition): the console's "Peggle Wisdom" dialog (PS3 StageDialog: ctor 0x3fa168, draw vf14
    /// 0x3f9be8, size 0x3f9a14). A plain dialog 400 wide, as tall as its text plus 180 (at least 220), with an Ok
    /// button. Most levels show the stage master's IMAGE_CHR_CHARACTERS_NIGHTS cel at (35,80) in IMAGE_DLG_SELECTORFRAME
    /// with the text beside it from (110,75). The first stage's first levels (four in Peggle, three in Nights) show their
    /// instructions picture (IMAGE_DLG_INSTRUCTIONS..4) at (82,72) on dark blue, with the text centred under it: the
    /// console's texts start with 13 blank lines for it, which the port's texts don't, so they are added here.
    /// The HD tutorial page (wheel/double tap) isn't on console.
    /// </summary>
    public partial class StageDialog
    {
        private const int CONSOLE_WIDTH = 0x190;

        private const string CONSOLE_ICON_GAP = "\n\n\n\n\n\n\n\n\n\n\n\n\n";

        private bool mConsole;

        private void CreateConsole()
        {
            mConsole = true;
            mDrawLinesOnly = false;
            mPage = 0;
            mYesButton.mLabel = SexyAppBase.Loc("Ok");
            mWidth = CONSOLE_WIDTH;
        }

        /// <summary>The first stage's first levels show their instructions picture instead of the master.</summary>
        private bool IsConsoleIconLevel(LevelInfo theLevel)
        {
            int anIconLevels = ThunderballApp.mGameLevelPack != 0 ? 3 : 4;
            return theLevel != null && theLevel.mLevel < anIconLevels && theLevel.mStage == mApp.mPlayerInfo.mFirstAdventureStage;
        }

        private string GetConsoleText(LevelInfo theLevel, bool isIcon)
        {
            if (theLevel == null)
            {
                return "";
            }
            string aText = theLevel.mDialogText ?? "";
            return isIcon && !aText.StartsWith("\n", StringComparison.Ordinal) ? CONSOLE_ICON_GAP + aText : aText;
        }

        /// <summary>The text's rect: beside the master from x 110, or centred under the picture from x 32 (the picture's width + 100).</summary>
        private TRect GetConsoleTextRect(bool isIcon)
        {
            if (isIcon)
            {
                Image anInstructions = ConsoleRes.GetImage("IMAGE_DLG_INSTRUCTIONS");
                return new TRect(0x20, 0x4b, (anInstructions != null ? anInstructions.mWidth : 0xf0) + 0x64, 0);
            }
            int aRight = mWidth - mBackgroundInsets.mRight - mContentInsets.mRight;
            return new TRect(0x6e, 0x4b, aRight - 0x6e, 0);
        }

        /// <summary>0x3f9a14: the text's height plus 180, at least 220.</summary>
        private int GetConsoleHeight()
        {
            LevelInfo aLevel = mApp.GetCurLevelInfo();
            bool anIcon = IsConsoleIconLevel(aLevel);
            Graphics g = Graphics.GetNew();
            g.SetFont(Res.FONT_PLAINOUTLINE);
            int aTextHeight = GetWordWrappedHeight(g, GetConsoleTextRect(anIcon).mWidth, GetConsoleText(aLevel, anIcon), -1);
            g.PrepareForReuse();
            return Math.Max(aTextHeight + 0xb4, 0xdc);
        }

        /// <summary>Centred in the PC's 800x600.</summary>
        public void PlaceConsole()
        {
            int h = GetConsoleHeight();
            Resize(Constants.CONSOLE_PC_ORIGIN_X + (800 - mWidth) / 2, Constants.CONSOLE_PC_ORIGIN_Y + (600 - h) / 2, mWidth, h);
        }

        private void DrawConsole(Graphics g)
        {
            base.Draw(g);
            LevelInfo aLevel = mApp.GetCurLevelInfo();
            if (aLevel == null)
            {
                return;
            }
            bool anIcon = IsConsoleIconLevel(aLevel);
            Image aSelector = ConsoleRes.GetImage("IMAGE_DLG_SELECTORFRAME");
            g.SetColor(SexyUtil.MakeColor(0xffffff));
            if (!anIcon)
            {
                int aStage = mApp.mCurStage - mApp.mPlayerInfo.mFirstAdventureStage;
                int aChar = SexyUtil.GetAdventureCharacter(aStage, ThunderballApp.mGameLevelPack);
                Image aChars = ConsoleRes.GetImage("IMAGE_CHR_CHARACTERS_NIGHTS");
                if (aChars != null && aChar >= 0 && aChar < aChars.mNumCols * aChars.mNumRows)
                {
                    TRect aCel = aChars.GetCelRect(aChar);
                    g.DrawImage(aChars, 0x23, 0x50, aCel);
                    if (aSelector != null)
                    {
                        BigMenuButton.DrawStretchedBox(g, new TRect(0x1b, 0x48, aCel.mWidth + 0x10, aCel.mHeight + 0x10), aSelector);
                    }
                }
            }
            g.SetColor(SexyUtil.MakeColor(0xffffff));
            g.SetFont(Res.FONT_PLAINOUTLINE);
            mTextHeight = WriteWordWrapped(g, GetConsoleTextRect(anIcon), GetConsoleText(aLevel, anIcon), -1, anIcon ? 0 : -1);
            if (anIcon)
            {
                int anIndex = aLevel.mLevel;
                if (ThunderballApp.mGameLevelPack == 1 && anIndex > 0)
                {
                    anIndex++;
                }
                Image aPicture = ConsoleRes.GetImage(anIndex == 0 ? "IMAGE_DLG_INSTRUCTIONS" : "IMAGE_DLG_INSTRUCTIONS" + (anIndex + 1));
                if (aPicture != null)
                {
                    g.SetColor(SexyUtil.MakeColor(0x44));
                    g.FillRect(0x52, 0x48, aPicture.mWidth, aPicture.mHeight);
                    g.SetColor(SexyUtil.MakeColor(0xffffff));
                    g.DrawImage(aPicture, 0x52, 0x48);
                    if (aSelector != null)
                    {
                        BigMenuButton.DrawStretchedBox(g, new TRect(0x4a, 0x40, aPicture.mWidth + 0x10, aPicture.mHeight + 0x10), aSelector);
                    }
                }
            }
        }
    }
}
#endif
