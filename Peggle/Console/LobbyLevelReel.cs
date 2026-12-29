namespace Sexy
{
    /// <summary>
    /// LevelSelectButton's level change (0x36f8ac starts it, update 0x371234, draw vf14 0x370264): for 160 updates
    /// three IMAGE_DLG_BIGQUESTIONMARKs, squares the window's height side by side, roll across the level's window like
    /// a reel (the scroll +0x340 moves 2 + (160 - t) / 20 a frame and wraps every window height, DINGing as it does),
    /// fading in over the first 20 updates and out over the last 20. The level under it is drawn black until 140, then
    /// brightens over the last 20. SOUND_NEW_LEVEL (level_change_button_01) as a guest receives the host's level.
    /// Shared by the LAN Duel and Peg Party lobbies' level windows.
    /// </summary>
    internal sealed class LobbyLevelReel
    {
        private const int LENGTH = 160;
        private string mShown;
        private int mClock = -1;
        private int mScroll;
        /// <summary>The fade-in alone, no question marks (a level the host picked).</summary>
        private bool mFadeOnly;

        /// <summary>Every update with the lobby's level: a new one (not the first) sets the reel rolling.</summary>
        public void Update(string theLevel, int theWindowH, bool theHost, bool theRandom = true)
        {
            if (theLevel != mShown)
            {
                // (0x36f8ac: a change while one rolls restarts it only once it's past 140.)
                if (mShown != null && theLevel != null && (mClock < 0 || mClock >= 140))
                {
                    // A picked level (not a random one) just fades in: the reel's last 20 updates (tester, 2026-12-26).
                    mClock = theRandom ? 0 : 140; mScroll = 0; mFadeOnly = !theRandom;
                    // (The host's own press already sounded level_change_button; PartyLobby vf73 plays NEW_LEVEL as
                    // the host's level arrives.)
                    if (!theHost) ConsoleUISounds.Play("level_change_button_01");
                }
                mShown = theLevel;
            }
            if (mClock < 0)
            {
                return;
            }
            mClock++;
            mScroll += (LENGTH - mClock) / 20 + 2;
            if (mFadeOnly)
            {
            }
            else if (theWindowH > 0 && mScroll > theWindowH)
            {
                mScroll -= theWindowH;
                if (Res.SOUND_DING >= 0) GlobalStaticVars.gSexyAppBase.PlaySample(Res.SOUND_DING);
            }
            if (mClock >= LENGTH)
            {
                mClock = -1;
            }
        }

        public bool Rolling => mClock >= 0;

        /// <summary>Over the level's window (before its gloss and frame): the level darkened, and the reel.</summary>
        public void Draw(Graphics g, TRect theWindow, int theAlpha)
        {
            if (mClock < 0)
            {
                return;
            }
            g.PushState();
            g.SetColorizeImages(true);
            // The level's shade (0 until 140, then up to 255 by 160), as a black veil over it.
            int aShade = mClock <= 140 ? 0 : 255 - (LENGTH - mClock) * 255 / 20;
            g.SetColor(new Microsoft.Xna.Framework.Color(0, 0, 0, (255 - aShade) * theAlpha / 255));
            g.FillRect(theWindow);
            Image aMark = mFadeOnly ? null : ConsoleRes.GetImage("IMAGE_DLG_BIGQUESTIONMARK");
            if (aMark != null)
            {
                int aReelAlpha = mClock < 20 ? mClock * 255 / 20 : mClock <= 140 ? 255 : (LENGTH - mClock) * 255 / 20;
                g.ClipRect(theWindow);
                g.SetColor(SexyUtil.MakeColor(0xffffff, aReelAlpha * theAlpha / 255));
                int aSize = theWindow.mHeight;
                for (int i = -1; i <= 1; i++)
                {
                    g.DrawImage(aMark, new TRect(theWindow.mX + mScroll + i * aSize, theWindow.mY, aSize, aSize),
                        new TRect(0, 0, aMark.mWidth, aMark.mHeight));
                }
            }
            g.PopState();
        }
    }
}
