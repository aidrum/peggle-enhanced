#if PEGGLE_CONSOLE
using System;

namespace Sexy
{
    /// <summary>PS3 Nights trophy room: draw 0x3e7704, portraits 0x3e2db4/0x3e3404, trophies 0x3e3a6c.</summary>
    public partial class ProgressScreen
    {
        private const int PROGRESS_TROPHY_HOLE_X = 402, PROGRESS_TROPHY_HOLE_Y = 364;
        private const int PROGRESS_TABLE_BOTTOM_X = 320, PROGRESS_TABLE_BOTTOM_Y = 364;
        private static readonly int[] sConsolePortraitX = { 73, 544, 80, 167, 565, 165, 245, 540, 192, 631, 670 };
        private static readonly int[] sConsolePortraitY = { 264, 378, 398, 92, 81, 244, 268, 251, 386, 254, 402 };

        private static void GetConsoleSpeechOffset(int theStage, ref int x, ref int y, out int thePlacement)
        {
            // 0x3e34ec. The points are in PC board space, as are the portraits and reveal particles.
            int aChar = SexyUtil.GetCharacterForStage(theStage, 1);
            int[] dx = { 9, -7, 10, 2, -10, 8, 4, -10, 10, -8, -10 };
            int[] dy = { -1, -3, -5, -2, 0, -7, -8, 3, 0, -3, 5 };
            int[] placement = { 2, 4, 7, 1, 3, 2, 2, 4, 7, 4, 4 };
            if ((uint)aChar >= 11) { thePlacement = 0; return; }
            x += dx[aChar]; y += dy[aChar]; thePlacement = placement[aChar];
        }

        private void DrawConsole(Graphics g)
        {
            g.PushState();
            // Black over the whole window, as the classic room does (the screen's own rect left an edge of the
            // menu under it showing).
            Graphics aWide = g.Create();
            aWide.ClearClipRect();
            TRect aWindow = ConsoleAspect.GetWindowRect();
            aWide.SetColor(SexyUtil.MakeColor(0));
            aWide.FillRect(aWindow.mX - mX - 1, aWindow.mY - mY - 1, aWindow.mWidth + 2, aWindow.mHeight + 2);
            g.SetColor(SexyUtil.MakeColor(0));
            g.FillRect(0, 0, mWidth, mHeight);
            g.Translate(Constants.CONSOLE_PC_ORIGIN_X, Constants.CONSOLE_PC_ORIGIN_Y);
            int aShakeX = mShake ? SexyUtil.Rand() % 5 - 2 : 0;
            int aShakeY = mShake ? SexyUtil.Rand() % 5 - 2 : 0;
            g.Translate(aShakeX, aShakeY);
            g.SetColor(SexyUtil.MakeColor(0xffffff));
            PlayerInfo aPlayer = mApp.mPlayerInfo;
            int aCount = aPlayer == null ? 0 : Math.Clamp(aPlayer.mPortraitsShown + (mState == STATE_SHOW_PORTRAIT ? 1 : 0), 0, 11);
            DrawConsolePictures(g, aCount, mState == STATE_SHOW_PORTRAIT ? aPlayer.mPortraitsShown : -1,
                Math.Clamp(mUpdateCnt / (float)mStateDuration, 0, 1), 1);
            mParticles.Draw(g);
            // The PS3 room is an overlay: the portrait apertures reveal the pictures drawn behind it.
            g.DrawImage(ConsoleRes.GetImage("IMAGE_TROPHY_TROPHYROOM_SCREEN"),
                -Constants.CONSOLE_PC_ORIGIN_X, -Constants.CONSOLE_PC_ORIGIN_Y);
            mHelix.Draw(g, false);
            if (aPlayer != null)
            {
                for (int i = 0; i < 4; i++) if (aPlayer.mTrophyWinsDisplayed[i] != 0) DrawTrophy(g, i, false);
                if (mState == STATE_SHOW_TROPHY)
                {
                    mTrophy = aPlayer.GetNextTrophyToDisplay();
                    if (mTrophy >= 0) DrawTrophy(g, mTrophy, true);
                }
            }
            mHelix.Draw(g, true);
            mSpotlight.Draw(g, mState == STATE_SHOW_TROPHY || mState == STATE_SEEK_TROPHY);
            mParticles.DrawOverlay(g);
            DrawTrophySparkles(g);
            foreach (SpeechBubble aBubble in mBubbles) aBubble?.Draw(g, 0, 0);
            foreach (SpeechBubble aBubble in mOldBubbles) aBubble.Draw(g, 0, 0);
            g.PopState();
            DeferOverlay(0);
        }

        internal static void DrawConsolePictures(Graphics g, int theCount, int theFadingStage, float theAlpha, int thePack)
        {
            for (int i = 0; i < 11; i++)
            {
                Image aHidden = ConsoleRes.GetImage("IMAGE_TROPHY_PORTRAIT_HIDDEN_" + (i + 1));
                g.DrawImage(aHidden, PROGRESS_SPEECH_BUBBLE_XS[i] - aHidden.mWidth / 2, PROGRESS_SPEECH_BUBBLE_YS[i] - aHidden.mHeight / 2);
            }
            for (int i = 0; i < Math.Clamp(theCount, 0, 11); i++)
            {
                int aChar = SexyUtil.GetCharacterForStage(i, thePack);
                Image aPicture = ConsoleRes.GetImage("IMAGE_TROPHY_PORTRAIT_" + (aChar + 1));
                g.SetColorizeImages(i == theFadingStage);
                g.SetColor(SexyUtil.MakeColor(0xffffff, i == theFadingStage ? (int)(255 * theAlpha) : 255));
                g.DrawImage(aPicture, sConsolePortraitX[aChar], sConsolePortraitY[aChar]);
            }
            g.SetColorizeImages(false);
            g.SetColor(SexyUtil.MakeColor(0xffffff));
        }
    }

}
#endif
