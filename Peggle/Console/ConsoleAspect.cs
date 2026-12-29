using System;

namespace Sexy
{
    /// <summary>
    /// Port addition (Console edition, dynamic aspect): what of the 1186x668 console screen the window shows. From
    /// 16:9 down to 4:3 the window crops the screen's sides evenly (ScreenScales), as the PS3's 4:3 output does; a
    /// wider or narrower window leaves margins round it instead. The PS3 moves a few menu pieces in when it isn't
    /// widescreen (its app+0x8b8 +0x104 flag: MainMenu 0x37a384, SPMenu 0x3f5df8, the title bars 0x3f643c/0x3922a4,
    /// HelpBarWidget 0x342970, NightsLoader 0x38fa5c); the port slides them between their 4:3 and 16:9 places as
    /// the window goes from 4:3 to 16:9 (Lerp).
    /// </summary>
    internal static class ConsoleAspect
    {
        /// <summary>
        /// The window's span in game coordinates that is drawn on (inside the game where it crops, past it at a side
        /// margin); a window narrower than 4:3 letterboxes, so its span stops at the game's top and bottom.
        /// </summary>
        public static TRect GetWindowRect()
        {
            SexyAppBase app = GlobalStaticVars.gSexyAppBase;
#if PEGGLE_CONSOLE
            return app.mScreenScales.GetDrawRect(app.mWidth, app.mHeight);
#else
            return new TRect(0, 0, app.mWidth, app.mHeight);
#endif
        }

        /// <summary>The part of the game screen the window shows.</summary>
        public static TRect GetVisibleRect()
        {
            SexyAppBase app = GlobalStaticVars.gSexyAppBase;
            return GetWindowRect().Intersection(new TRect(0, 0, app.mWidth, app.mHeight));
        }

        /// <summary>How widescreen the view is: 0 at 4:3 (the screen's middle 890 shown) to 1 at 16:9 or wider.</summary>
        public static float Wide
        {
            get
            {
                int aFull = GlobalStaticVars.gSexyAppBase.mWidth;
                int aMin = Constants.CONSOLE_MIN_VISIBLE_WIDTH;
                return Math.Clamp((GetVisibleRect().mWidth - aMin) / (float)Math.Max(1, aFull - aMin), 0.0f, 1.0f);
            }
        }

        /// <summary>
        /// Pushes the zoom, about the window's centre, that makes backdrop art of theArtW x theArtH centred on the game
        /// cover the window (aspect kept, the overflow cropped). False, with nothing pushed, when it already covers it;
        /// otherwise Graphics.PopTransform after drawing. Draw with an unclipped Graphics so it reaches the margins.
        /// theMaxZoom caps it (art that only covers some of the screen shows its edges past a point).
        /// </summary>
        public static bool PushCover(float theArtW, float theArtH, float theMaxZoom = float.MaxValue)
        {
            TRect aWindow = GetWindowRect();
            float aZoom = Math.Min(Math.Max(aWindow.mWidth / theArtW, aWindow.mHeight / theArtH), theMaxZoom);
            if (aZoom <= 1.0f)
            {
                return false;
            }
            XnaTransform2D aTrans = new XnaTransform2D();
            float aCX = aWindow.mX + aWindow.mWidth / 2.0f;
            float aCY = aWindow.mY + aWindow.mHeight / 2.0f;
            aTrans.Translate(-aCX, -aCY);
            aTrans.Scale(aZoom, aZoom);
            aTrans.Translate(aCX, aCY);
            Graphics.PushTransform(ref aTrans, true);
            return true;
        }

        /// <summary>A PS3 value that differs by its widescreen flag, slid between the two by how widescreen the view is.</summary>
        public static int Lerp(int the4x3, int the16x9)
        {
            return (int)Math.Round(the4x3 + (the16x9 - the4x3) * Wide);
        }
    }
}
