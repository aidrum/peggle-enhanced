#if PEGGLE_CONSOLE
using System;

namespace Sexy
{
    /// <summary>
    /// Port addition (Console edition): the console's menu backdrop (MuralWidget, update 0x389bb4, draw 0x387f6c). It
    /// is one panorama that wraps every 4744 px: [wait][multiplayer][loader][single player][wait]. The loader's
    /// sky and hill come first, the single-player mural (Bjorn on the road) 1186 px to the right, the multiplayer
    /// mural (the masters) 1187 px to the left, and the "wait" mural beyond each. A screen picks a panel
    /// (0x385e50), and the view and the sun spring there. The sun swings as it moves.
    /// Coordinates are the console's: PC space, the screen spanning x -208..978 and y -34..634.
    /// Nights theme (user, 2026-12-09): the panorama is at night. Every sky is the wait panel's night sky
    /// (muralback_wait_night); the loader panel's hill is HD's Nights loading hill (loadingNights/bgd_mid, higher
    /// quality than the PC intro's HILL2), the wait, single player and multiplayer panels the user's remakes
    /// mural_wait_nights / mural_sp_nights / mural_mp_nights (whole replacements; the PS3's mural_wait_night didn't
    /// match them, and its mural_sp_night is an overlay); the moon replaces the sun (no turning
    /// glow). The PS3's own Nights dusk (the dusk sky masked in, the stars, the god rays, the fireflies) isn't used.
    /// </summary>
    public static class ConsoleMural
    {
        public const int MODE_LOADER = 0;
        public const int MODE_SINGLE = 1;
        public const int MODE_MULTI = 2;
        public const int MODE_WAIT = 3;

        /// <summary>The wait panel past the multiplayer one, to its left (the duel's level select, one page on from Multi Player).</summary>
        public const int MODE_DUEL = 4;

        private const float WRAP = 4744.0f;

        /// <summary>The view's scroll (+0xd0), where it springs to (+0xcc), and its speed (+0xd4).</summary>
        private static float sScroll, sScrollTarget, sScrollVel;

        /// <summary>The sun (+0xa4/+0xa8), its target (+0xbc/+0xc0) and speed (+0xb4/+0xb8).</summary>
        private static float sSunX = -36.0f, sSunY = -214.0f, sSunTargetX = -36.0f, sSunTargetY = -214.0f, sSunVelX, sSunVelY;

        /// <summary>The glow's turn in degrees (+0xa0), the swing's angle (+0xc4) and size (+0xc8).</summary>
        private static float sSunRot, sSwing, sSwingSize;

        /// <summary>Picks the panel the view goes to (0x385e50): its scroll and the sun's spot.</summary>
        public static void SetMode(int theMode, bool theSnap = false)
        {
            switch (theMode)
            {
                case MODE_LOADER:
                    sSunTargetX = -36.0f;
                    sScrollTarget = 0.0f;
                    sSunTargetY = -214.0f;
                    break;
                case MODE_SINGLE:
                    sSunTargetX = 1200.0f;
                    sScrollTarget = 1186.0f;
                    sSunTargetY = -300.0f;
                    break;
                case MODE_MULTI:
                    sSunTargetX = -1586.0f;
                    sScrollTarget = -1186.0f;
                    sSunTargetY = -350.0f;
                    break;
                case MODE_WAIT:
                    sSunTargetX = 2500.0f;
                    sScrollTarget = 2372.0f;
                    sSunTargetY = -350.0f;
                    break;
                case MODE_DUEL:
                    // The same panel as MODE_WAIT (the panorama wraps), reached by going on left from Multi Player.
                    sSunTargetX = 2500.0f - WRAP;
                    sScrollTarget = 2372.0f - WRAP;
                    sSunTargetY = -350.0f;
                    break;
            }
            if (theSnap)
            {
                sScroll = sScrollTarget;
                sScrollVel = 0;
                sSunX = sSunTargetX;
                sSunY = sSunTargetY;
                sSunVelX = sSunVelY = 0;
            }
        }

        /// <summary>
        /// Port: the loader's rising sun. On the PS3 the boot loader (LoadingScreen 0x375644) draws only its logo,
        /// shadow and bar over this mural, already on its loader panel; its sun rises with the loading to the panel's
        /// spot (-36, -214), so the menu that follows takes over the same scene.
        /// </summary>
        public static void SetLoaderSun(float theY)
        {
            SetMode(MODE_LOADER, true);
            sSunY = sSunTargetY = theY;
        }

        /// <summary>The view's scroll right now, so a screen's widgets can slide with it.</summary>
        public static float Scroll => sScroll;

        /// <summary>How far the view still has to go.</summary>
        public static float ScrollLeft => sScrollTarget - sScroll;

        /// <summary>The widget's update (0x389bb4).</summary>
        public static void Update()
        {
            sSunRot -= 0.1f;

            // The view: wrapped to stay near its target, then a damped spring.
            if (sScroll < -1186.0f || sScrollTarget < -1186.0f)
            {
                sScrollTarget += WRAP;
                sScroll += WRAP;
            }
            if (sScroll > 3558.0f || sScrollTarget > 3558.0f)
            {
                sScrollTarget -= WRAP;
                sScroll -= WRAP;
            }
            if (Math.Abs(sScrollTarget - sScroll) >= 2372.0f)
            {
                sScrollTarget += sScrollTarget < sScroll ? WRAP : -WRAP;
            }

            // The sun wraps with it.
            if (sSunX < -1186.0f || sSunTargetX < -1186.0f)
            {
                sSunTargetX += WRAP;
                sSunX += WRAP;
            }
            if (sSunX > 3558.0f || sSunTargetX > 3558.0f)
            {
                sSunTargetX -= WRAP;
                sSunX -= WRAP;
            }
            if (Math.Abs(sSunTargetX - sSunX) >= 2372.0f)
            {
                sSunTargetX += sSunX <= sSunTargetX ? -WRAP : WRAP;
            }

            float anAccel = (sScrollTarget - sScroll) * 0.01f;
            sScrollVel = (anAccel + sScrollVel) * 0.9f;
            sScroll += sScrollVel;
            if (Math.Abs(sScrollTarget - sScroll) < 1.0f)
            {
                sScroll = sScrollTarget;
            }

            float anAccelX = (sSunTargetX - sSunX) * 0.015f;
            float anAccelY = (sSunTargetY - sSunY) * 0.015f;
            sSunVelX = (sSunVelX + anAccelX) * 0.5f;
            sSunVelY = (sSunVelY + anAccelY) * 0.5f;
            sSunX += sSunVelX;
            sSunY += sSunVelY;
            sSwing -= sSunVelX <= 0.0f ? -0.1f : 0.1f;
            sSwingSize = Math.Min((float)Math.Sqrt(sSunVelX * sSunVelX + sSunVelY * sSunVelY) * 10.0f, 50.0f);
            float dx = sSunTargetX - sSunX;
            float dy = sSunTargetY - sSunY;
            if (Math.Sqrt(dx * dx + dy * dy) < 1.0f)
            {
                sSunX = sSunTargetX;
                sSunY = sSunTargetY;
            }
        }

        private static Image Img(string theId)
        {
            return ConsoleRes.GetImage(theId);
        }

        /// <summary>Every image Draw uses (see Img).</summary>
        private static readonly string[] sImageIds =
        {
            "IMAGE_LOAD_BACK", "IMAGE_LOAD_HILL", "IMAGE_LOAD_SUNHEAD", "IMAGE_SUNGLOW", "IMAGE_MM_MURAL_BACK_MP",
            "IMAGE_MM_MURAL_BACK_SP", "IMAGE_MM_MURAL_BACK_WAIT", "IMAGE_MM_MURAL_MP", "IMAGE_MM_MURAL_SP", "IMAGE_MM_MURAL_WAIT",
        };

        /// <summary>The Nights theme's loader panel images (see Draw).</summary>
        private static readonly string[] sNightsImageIds =
        {
            "IMAGE_LOAD_MURAL_BG_WAIT_NIGHT", "IMAGE_LOAD_NIGHTSLOGO_MOON", "IMAGE_LOAD_MURAL_WAIT_NIGHTS",
            "IMAGE_LOAD_MURAL_SP_NIGHTS", "IMAGE_LOAD_MURAL_MP_NIGHTS",
        };

        /// <summary>The menu theme is Nights: the loader panel is at night.</summary>
        private static bool Nights => GlobalStaticVars.gSexyAppBase is ThunderballApp anApp && anApp.mNightsMode;

        /// <summary>HD's Nights loading hill (a 1024x768 frame, the hill in its bottom rows), once loaded; see NightsHill.</summary>
        private static Image sNightsHill;

        private static bool sNightsHillMissing;

        /// <summary>The hill's rows in the frame (its alpha's extent).</summary>
        private static readonly TRect NIGHTS_HILL_SRC = new TRect(0, 412, 1024, 356);

        /// <summary>The frame's row that sits on the screen's bottom edge (user, 2026-12-09); the rows below it are off screen.</summary>
        private const int NIGHTS_HILL_SCREEN_BOTTOM_ROW = 657;

        /// <summary>
        /// The same past 16:9 (user, 2026-12-09): the hill sinks so only its rounded top shows, as its sides end at the
        /// panel's edges, which a wider window shows.
        /// </summary>
        private const int NIGHTS_HILL_SCREEN_BOTTOM_ROW_WIDE = 525;

        /// <summary>
        /// HD's Nights loading hill, from the HD content (part of the Console build). Loaded outside any lock, as
        /// ConsoleRes does (a texture made off the game thread waits for it); a race keeps the first one.
        /// </summary>
        private static Image NightsHill()
        {
            Image aHill = System.Threading.Volatile.Read(ref sNightsHill);
            if (aHill != null || sNightsHillMissing)
            {
                return aHill;
            }
            aHill = GlobalStaticVars.gSexyAppBase.GetImage("images/1024x768/loadingNights/bgd_mid", true);
            if (aHill == null)
            {
                sNightsHillMissing = true;
                return null;
            }
            Image aWinner = System.Threading.Interlocked.CompareExchange(ref sNightsHill, aHill, null);
            if (aWinner != null)
            {
                aHill.Dispose();
                return aWinner;
            }
            return aHill;
        }

        /// <summary>
        /// Port: loads the mural's images on a thread (ConsoleRes is thread-safe) when the boot loader is made, so its
        /// first draw, as the PopCap logo gives way, doesn't stall the game thread decoding them.
        /// </summary>
        public static void Prewarm()
        {
            bool aNights = Nights;
            bool aExtreme = !aNights && ConsoleExtreme.Active;
            System.Threading.Tasks.Task.Run(() =>
            {
                if (aNights)
                {
                    foreach (string anId in sNightsImageIds)
                    {
                        ConsoleRes.GetImage(anId);
                    }
                    NightsHill();
                    return;
                }
                foreach (string anId in sImageIds)
                {
                    ConsoleRes.GetImage(anId);
                }
                if (aExtreme)
                {
                    _ = ConsoleExtreme.Sheet;
                }
            });
        }

        private static void Stretch(Graphics g, Image theImage, int theX, int theY, int theW, int theH)
        {
            if (theImage != null)
            {
                g.DrawImage(theImage, theX, theY, theW, theH);
            }
        }

        /// <summary>
        /// The Nights sky (muralback_wait_night) for one panel at theX, theW wide, mirrored left to right when
        /// theMirror. Its last column is left out: it is an edge artifact (sky blue across the mountains, darker
        /// below), which showed as a line where that edge meets its mirror image.
        /// </summary>
        private static void NightSky(Graphics g, Image theImage, int theX, int theY, int theW, int theH, bool theMirror)
        {
            if (theImage != null)
            {
                g.DrawImageMirror(theImage, new TRect(theX, theY, theW, theH), new TRect(0, 0, theImage.mWidth - 1, theImage.mHeight), theMirror);
            }
        }

        private static void Plain(Graphics g, Image theImage, int theX, int theY)
        {
            if (theImage != null)
            {
                g.DrawImage(theImage, theX, theY);
            }
        }

        /// <summary>
        /// The widget's draw (0x387f6c), for a screen whose (0, 0) is the screen's top left: it moves to PC space
        /// itself. Port (dynamic aspect): the skies (the mural backs) are zoomed to fill the window, past the
        /// game's edges; the sun and the ground stay as they are.
        /// </summary>
        /// <summary>
        /// Port addition (dynamic aspect): how far a window wider than 16:9 reaches past each side of the game, which
        /// the panorama opens at the loader panel's two seams (see Spread), so that panel's neighbours stay out of view.
        /// </summary>
        private static int GetGap()
        {
            return Math.Max(0, (ConsoleAspect.GetWindowRect().mWidth - GlobalStaticVars.gSexyAppBase.mWidth + 1) / 2);
        }

        /// <summary>
        /// Port addition (dynamic aspect): a panorama position (the view's scroll, the sun's x; screen-relative, the
        /// loader panel at 0, the multiplayer one at -1187, single player at 1186, wait at 2372) where it is drawn
        /// with theGap opened at the loader's seams. The single player, wait and multiplayer panels join each other
        /// (single player runs into wait, wait into multiplayer) and stay together; only the loader's two seams part.
        /// The view and the sun keep moving in the console's units (so its springs and wrapping are untouched and a
        /// resize mid-scroll doesn't jump), crossing a gap stretched over the scroll between the two panels.
        /// </summary>
        private static float Spread(float thePos, int theGap)
        {
            if (thePos < -1187.0f)
            {
                return thePos - theGap;
            }
            if (thePos < 0.0f)
            {
                return thePos * (1187.0f + theGap) / 1187.0f;
            }
            if (thePos < 1186.0f)
            {
                return thePos * (1186.0f + theGap) / 1186.0f;
            }
            return thePos + theGap;
        }

        /// <summary>
        /// Port addition: a mural screen's (MainMenu, LevelScreen, TrophyScreen) backdrop. On the PS3 the mural is
        /// one widget of its own under the screens, which the screen mover (0x2a948c/0x2a95f0) slides over it; here
        /// each screen draws it, so it is drawn fixed to the window (undoing the screen's slide offset) and only by
        /// the lowest mural screen up, so the one sliding in doesn't paint over the one sliding out.
        /// A mural made afresh (leaving the board, see Recreate) instead slides in with the screen it came with.
        /// </summary>
        public static void Draw(Graphics theG, Widget theScreen)
        {
            if (GetHost() != theScreen)
            {
                return;
            }
            Graphics g = theG.Create();
            if (sCarrier != null && (sCarrier != theScreen || !IsMovingIn(theScreen)))
            {
                sCarrier = null;
            }
            if (sCarrier == null)
            {
                g.Translate(-g.mTransX, -g.mTransY);
            }
            sExtremeLoader = theScreen is LoadingScreen aLoader && aLoader.mExtreme;
            Draw(g);
            sExtremeLoader = false;
        }

        /// <summary>Port addition: the screen drawing the mural is an Extreme loader (its sun has the Extreme face).</summary>
        private static bool sExtremeLoader;

        /// <summary>The screen a new mural is sliding in with (see Recreate), or null.</summary>
        private static Widget sCarrier;

        private static bool IsMovingIn(Widget theScreen)
        {
            MovingWidget aMove = ((ThunderballApp)GlobalStaticVars.gSexyAppBase).mWidgetMover.GetWidgetData(theScreen, false);
            return aMove != null && !aMove.mRemoveWhenDone;
        }

        /// <summary>
        /// Port: the PS3 drops the mural widget when a game starts (0x282640 removes it with the other screens) and
        /// makes a new one when the board is left (0x282f24: MuralWidget ctor 0x38a010, on the loader panel with
        /// the sun at (-36, -214), unless the caller snaps it to a panel), which is moved in with the incoming
        /// screen (0x282ecc, the screens' last move: from the left after the board). The screen then picks its
        /// panel, so the level select's background pans over from the loader panel. Call before making the screen
        /// (it sets its panel), then ArriveWith once it is made.
        /// </summary>
        public static void Recreate(int theSnapMode = MODE_LOADER)
        {
            SetMode(theSnapMode, true);
            sSunRot = 0;
            sSwing = 0;
            sSwingSize = 0;
        }

        /// <summary>The new mural slides in with this screen (see Recreate).</summary>
        public static void ArriveWith(Widget theScreen)
        {
            sCarrier = theScreen;
        }

        /// <summary>The widget that draws the mural this frame (see Draw(g, screen)), or null when none shows it.</summary>
        private static Widget GetHost()
        {
            foreach (Widget aWidget in GlobalStaticVars.gSexyAppBase.mWidgetManager.mWidgets)
            {
                // (A LAN duel's level select is over the lobby's curtains, not the mural.)
                if (aWidget is LevelScreen && (LanDuel.sLobby != null || LanParty.sLobby != null))
                {
                    continue;
                }
                if (aWidget.mVisible && (aWidget is MainMenu || aWidget is LevelScreen || aWidget is LanBrowserScreen || aWidget is TrophyScreen || aWidget is StoryScreen
                    || (aWidget is LoadingScreen && aWidget is not NightsLoadingScreen)))
                {
                    return aWidget;
                }
            }
            return null;
        }

        public static void Draw(Graphics theG)
        {
            Graphics g = theG.Create();
            g.ClearClipRect();
            g.SetColorizeImages(false);
            g.Translate(Constants.CONSOLE_PC_ORIGIN_X, Constants.CONSOLE_PC_ORIGIN_Y);
            // Port (dynamic aspect): the panels either side of the loader's two seams move out by the window's
            // margin past 16:9 (L to the left, R to the right), so a wide window doesn't show a neighbour early.
            int aGap = GetGap();
            int x = -(int)Spread(sScroll, aGap);
            int L = -aGap;
            int R = aGap;
            const int TOP = -0x22;

            // The skies. Port: they stay joined at the console's places and follow the plain scroll (the ground's
            // gaps would show as black bands between two skies mid-slide); at rest they line up with the ground as
            // before, and on the way they lag it a little, like a far layer.
            int xb = -(int)sScroll;
            bool aNights = Nights;
            bool aZoomed = ConsoleAspect.PushCover(GlobalStaticVars.gSexyAppBase.mWidth, GlobalStaticVars.gSexyAppBase.mHeight);
            // (Nights: every sky is the wait panel's night sky, the screen's 1186x668; stretched where the MP's
            // 1280x720 one was, as that one is. The four repeat [wait][MP][loader][SP], so every other one (the
            // loader's and the wait's) is mirrored: each seam then joins an edge to its own mirror image.)
            if (aNights)
            {
                Image aSky = Img("IMAGE_LOAD_MURAL_BG_WAIT_NIGHT");
                NightSky(g, aSky, xb - 0xa14, TOP, 0x4a2, 0x29c, true);
                NightSky(g, aSky, xb - 0x573, TOP, 0x4a3, 0x29c, false);
                NightSky(g, aSky, xb - 0xd0, TOP, 0x4a2, 0x29c, true);
                NightSky(g, aSky, xb + 0x3d2, TOP, 0x4a2, 0x29c, false);
                NightSky(g, aSky, xb + 0x874, TOP, 0x4a2, 0x29c, true);
                NightSky(g, aSky, xb + 0xd15, TOP, 0x4a3, 0x29c, false);
            }
            else
            {
                Stretch(g, Img("IMAGE_LOAD_BACK"), xb - 0xd0, TOP, 0x4a2, 0x29c);
                Stretch(g, Img("IMAGE_MM_MURAL_BACK_MP"), xb - 0x573, TOP, 0x4a3, 0x29c);
                Plain(g, Img("IMAGE_MM_MURAL_BACK_SP"), xb + 0x3d2, TOP);
                Image aWaitBack = Img("IMAGE_MM_MURAL_BACK_WAIT");
                Plain(g, aWaitBack, xb + 0x874, TOP);
                Plain(g, aWaitBack, xb - 0xa14, TOP);
                Stretch(g, Img("IMAGE_MM_MURAL_BACK_MP"), xb + 0xd15, TOP, 0x4a3, 0x29c);
            }
            if (aZoomed)
            {
                Graphics.PopTransform();
            }

            // The sun: its glow turning, its head, and their copies a wrap either side. Nights: the moon alone, centred
            // where the head's centre is, so it keeps the sun's track and swing.
            Image aGlow = aNights ? null : Img("IMAGE_SUNGLOW");
            Image aHead = aNights ? null : Img("IMAGE_LOAD_SUNHEAD");
            bool aExtreme = !aNights && (sExtremeLoader || ConsoleExtreme.Active);
            Image aMoon = aNights ? Img("IMAGE_LOAD_NIGHTSLOGO_MOON") : null;
            // A pendulum (0x387f6c): hanging straight down at no swing.
            int aSunX = x + (int)(Math.Sin(sSwing) * sSwingSize + Spread(sSunX, aGap));
            int aSunY = (int)(sSwingSize + (sSunY - Math.Cos(sSwing) * sSwingSize));
            double anAngle = sSunRot * Math.PI / 180.0;
            for (int i = -1; i <= 1; i++)
            {
                int aCopyX = aSunX + i * (0x1288 + aGap * 2);
                if (aGlow != null)
                {
                    // Turned about (0x18a, 0x17f), its painted face's centre (0x387f6c passes it), not the image's centre;
                    // about the centre that face circled the head whenever the sun wasn't upright.
                    g.DrawImageRotated(aGlow, aCopyX, aSunY, anAngle, 0x18a, 0x17f);
                }
                // The head sits at (0x13f, 0x133) from the glow (0x387f6c), not centred on it: the glow's face isn't
                // its image's centre, and centring put the head 6 px right and 18 px low.
                // (Extreme theme: the Extreme loader's face, or the menu's blank sun; ConsoleExtreme.)
                bool aDrawn = aExtreme && ConsoleExtreme.DrawSunFace(g, aCopyX + 0x13f, aSunY + 0x133, sExtremeLoader);
                if (!aDrawn && aHead != null)
                    Plain(g, aHead, aCopyX + 0x13f, aSunY + 0x133);
                // (The head is 150 px square.)
                if (aMoon != null)
                    Plain(g, aMoon, aCopyX + 0x13f + 75 - aMoon.mWidth / 2, aSunY + 0x133 + 75 - aMoon.mHeight / 2);
            }

            // The ground. Nights: HD's Nights loading hill, scaled evenly to the panel's width, with the frame's row
            // NIGHTS_HILL_SCREEN_BOTTOM_ROW (_WIDE past 16:9) on the screen's bottom (where the day hill's bottom is);
            // the rest hangs below.
            Image aNightsHill = aNights ? NightsHill() : null;
            if (aNightsHill != null)
            {
                TRect aSrc = NIGHTS_HILL_SRC;
                double aScale = 0x4a2 / (double)aSrc.mWidth;
                int aH = (int)Math.Round(aSrc.mHeight * aScale);
                // (By the window's aspect, not GetGap: rounding leaves a 16:9 window a unit wider than the game.)
                TRect aWindow = ConsoleAspect.GetWindowRect();
                bool aWide = aWindow.mWidth > aWindow.mHeight * (16.0 / 9.0) * 1.01;
                int aRow = aWide ? NIGHTS_HILL_SCREEN_BOTTOM_ROW_WIDE : NIGHTS_HILL_SCREEN_BOTTOM_ROW;
                int aY = 0x107 + 0x173 - (int)Math.Round((aRow - aSrc.mY) * aScale);
                g.DrawImage(aNightsHill, new TRect(x - 0xd0, aY, 0x4a2, aH), aSrc);
            }
            else if (!aNights)
            {
                Stretch(g, Img("IMAGE_LOAD_HILL"), x - 0xd0, 0x107, 0x4a2, 0x173);
            }
            // (Nights: each panel's own night mural, the same size as the day one it replaces.)
            Image aMP = Img(aNights ? "IMAGE_LOAD_MURAL_MP_NIGHTS" : "IMAGE_MM_MURAL_MP");
            Image aWait = Img(aNights ? "IMAGE_LOAD_MURAL_WAIT_NIGHTS" : "IMAGE_MM_MURAL_WAIT");
            Stretch(g, aMP, x + L - 0x573, TOP, 0x4a3, 0x29c);
            Plain(g, Img(aNights ? "IMAGE_LOAD_MURAL_SP_NIGHTS" : "IMAGE_MM_MURAL_SP"), x + R + 0x3d2, TOP);
            if (aExtreme)
            {
                // Port addition (Extreme theme): Bjorn wears the headcrab.
                ConsoleExtreme.DrawCrab(g, x + R + 0x3d2, TOP);
            }
            Plain(g, aWait, x + R + 0x874, TOP);
            Plain(g, aWait, x + L - 0xa14, TOP);
            Stretch(g, aMP, x + R + 0xd15, TOP, 0x4a3, 0x29c);
        }
    }
}
#endif
