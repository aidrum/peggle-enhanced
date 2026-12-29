#if PEGGLE_CONSOLE
namespace Sexy
{
    /// <summary>
    /// Port addition (Console edition): the Peggle Extreme menu theme on the console's mural, from the other editions'
    /// Extreme look (LoadingScreen/MainMenu mExtreme). The loader's sun has the Extreme face and the menu's sun none;
    /// the top page's logo has the loader's blast mark and EXTREME label; Bjorn on the Single Player panel wears the
    /// headcrab, chewing as in Peggle Extreme's menu; and the Single Player tooltip is the headcrab's speech bubble.
    /// The Multi Player page keeps the normal bubble. One sheet, images/mainmenu/extreme (tools/build_console_extreme.py),
    /// at the PC's scale, which is the console's.
    /// </summary>
    internal static class ConsoleExtreme
    {
        /// <summary>The cels of the sheet.</summary>
        private static readonly TRect CRAB_RECT = new TRect(0, 0, 387, 318);

        private static readonly TRect CRAB_CHEW_RECT = new TRect(400, 0, 387, 318);

        public static readonly TRect BUBBLE_RECT = new TRect(0, 325, 267, 148);

        private static readonly TRect SUN_FACE_RECT = new TRect(300, 325, 150, 150);

        private static readonly TRect BLANK_SUN_RECT = new TRect(475, 325, 149, 149);

        private static readonly TRect LABEL_RECT = new TRect(0, 500, 572, 195);

        private static readonly TRect BLAST_RECT = new TRect(600, 500, 203, 80);

        /// <summary>
        /// The headcrab's top-left on the Single Player mural (mural_sp): its horn's tip (97, 60) on Bjorn's (423, 134),
        /// raised 10 as the other editions raise it (MainMenu.EXTREME_HEADCRAB_RAISE).
        /// </summary>
        public const int CRAB_X = 423 - 97;

        public const int CRAB_Y = 134 - 60 - 10;

        /// <summary>The bubble's place in the headcrab art (the build script's BUBBLE_BOX).</summary>
        public const int BUBBLE_X = CRAB_X + 120;

        public const int BUBBLE_Y = CRAB_Y + 3;

        /// <summary>The bubble's body, above its drips and tail: where the tooltip's text goes.</summary>
        public const int BUBBLE_BODY_H = 108;

        /// <summary>The blast mark and the label from the logo's top-left (the PC loader's, less its logo's (0xaa, 0x8c)).</summary>
        private const int BLAST_X = 286 - 0xaa;

        private const int BLAST_Y = 196 - 0x8c;

        private const int LABEL_X = 122 - 0xaa;

        private const int LABEL_Y = 286 - 0x8c;

        /// <summary>The main menu's update count (MainMenu.mUpdateCnt, which stops while a dialog is up): the chew's clock.</summary>
        public static int sCounter;

        public static Image Sheet => ConsoleRes.GetImageByPath("images/mainmenu/extreme");

        /// <summary>The menu theme is Peggle Extreme.</summary>
        public static bool Active => GlobalStaticVars.gSexyAppBase is ThunderballApp anApp && anApp.GetMenuThemeExtreme();

        /// <summary>
        /// The headcrab, as Peggle Extreme's menu shows it (PeggleExtreme.exe 0x4a8697): its chewing frame when
        /// (update count / 10) % 10 is 1 or 3. (theX, theY) is the Single Player mural's top-left.
        /// </summary>
        public static void DrawCrab(Graphics g, int theX, int theY)
        {
            Image aSheet = Sheet;
            if (aSheet == null)
            {
                return;
            }
            int aPhase = sCounter / 10 % 10;
            bool aChewing = aPhase == 1 || aPhase == 3;
            g.DrawImage(aSheet, theX + CRAB_X, theY + CRAB_Y, aChewing ? CRAB_CHEW_RECT : CRAB_RECT);
        }

        /// <summary>The sun's face, centred in the 150 px square at (theX, theY): the Extreme face on the loader, none on the menu.</summary>
        public static bool DrawSunFace(Graphics g, int theX, int theY, bool theLoader)
        {
            Image aSheet = Sheet;
            if (aSheet == null)
            {
                return false;
            }
            TRect aSrc = theLoader ? SUN_FACE_RECT : BLANK_SUN_RECT;
            g.DrawImage(aSheet, theX + (150 - aSrc.mWidth) / 2, theY + (150 - aSrc.mHeight) / 2, aSrc);
            return true;
        }

        /// <summary>The blast mark and the EXTREME label on the logo whose top-left is (theX, theY), as the loader leaves them.</summary>
        public static void DrawLogoMarks(Graphics g, int theX, int theY)
        {
            Image aSheet = Sheet;
            if (aSheet == null)
            {
                return;
            }
            g.DrawImage(aSheet, theX + BLAST_X, theY + BLAST_Y, BLAST_RECT);
            g.DrawImage(aSheet, theX + LABEL_X, theY + LABEL_Y, LABEL_RECT);
        }
    }
}
#endif
