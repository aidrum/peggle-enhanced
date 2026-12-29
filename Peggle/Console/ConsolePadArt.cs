#if PEGGLE_CONSOLE
using System;

namespace Sexy
{
    /// <summary>
    /// Port addition (Console edition): the button art for the controller in use (MenuNav.Style). PS3 and Xbox 360
    /// glyphs are the games' own; PS5, Switch, Steam Deck and TV remote ones are built from references/NewControllers
    /// by tools/build_console_pad_glyphs.py, in the same sheets. PS4 shows the PS3 glyphs, Xbox One/Series the 360 ones;
    /// every family has its own help diagram.
    /// </summary>
    internal static class ConsolePadArt
    {
        /// <summary>The strip's suffix (Pro controllers differ from Joy-Cons in their D-pad only).</summary>
        private static string StripSuffix(PadStyle theStyle)
        {
            switch (theStyle)
            {
                case PadStyle.PlayStation:
                case PadStyle.PS3: return "";
                case PadStyle.PS5: return "_PS5";
                case PadStyle.Switch:
                case PadStyle.Switch2: return "_SWITCH";
                case PadStyle.SwitchPro:
                case PadStyle.Switch2Pro: return "_SWITCHPRO";
                case PadStyle.SteamDeck: return "_DECK";
                case PadStyle.TV: return "_TV";
                default: return "_XBOX";
            }
        }

        /// <summary>The help icons' and replay button's suffix.</summary>
        private static string IconSuffix(PadStyle theStyle)
        {
            string aSuffix = StripSuffix(theStyle);
            return aSuffix == "_SWITCHPRO" ? "_SWITCH" : aSuffix;
        }

        private static Image GetOr(string theId, string theFallback)
        {
            return ConsoleRes.GetImage(theId) ?? ConsoleRes.GetImage(theFallback);
        }

        /// <summary>The help bar's strip: 8 cels, the bottom, right, left and top face buttons, Start, RB, LB, D-pad.</summary>
        public static Image Buttons()
        {
            return GetOr("IMAGE_DLG_HELP_BUTTONS" + StripSuffix(MenuNav.Style), "IMAGE_DLG_HELP_BUTTONS_XBOX");
        }

        /// <summary>Shoulders on the help bar's plain plate: all but Xbox's, whose plates have its bumpers' socket.</summary>
        public static bool PlainShoulders => MenuNav.Style != PadStyle.Xbox && MenuNav.Style != PadStyle.Xbox360;

        /// <summary>A shoulder's glyph (theButton 5 right, 6 left): PlayStation's L1/R1 plates, else the strip's cel.</summary>
        public static Image Shoulder(int theButton, out TRect theSrc)
        {
            if (MenuNav.PlayStationController)
            {
                Image aShoulder = ConsoleRes.GetImage(theButton == 5 ? "IMAGE_PS3_R1_BUTTON" : "IMAGE_PS3_L1_BUTTON");
                theSrc = aShoulder != null ? new TRect(0, 0, aShoulder.mWidth, aShoulder.mHeight) : new TRect();
                return aShoulder;
            }
            Image aButtons = Buttons();
            int aCel = aButtons != null ? aButtons.mWidth / 8 : 0;
            theSrc = new TRect(aCel * theButton, 0, aCel, aButtons != null ? aButtons.mHeight : 0);
            return aButtons;
        }

        /// <summary>The instant replay button (2 cels): the replay button's glyph (the TV remote's CH-).</summary>
        public static Image ReplayButton()
        {
            return GetOr("IMAGE_DLG_INSTANTREPLAY" + IconSuffix(MenuNav.Style), "IMAGE_DLG_INSTANTREPLAY");
        }

        /// <summary>The How to Play icons (second sheet for page 5), with the controller's glyphs drawn in.</summary>
        public static Image HelpIcons(bool theSecond)
        {
            string anId = theSecond ? "IMAGE_HELP_ICONS2" : "IMAGE_HELP_ICONS";
            return GetOr(anId + IconSuffix(MenuNav.Style), anId);
        }

        /// <summary>A leader line's free end on a help diagram (640x480): where its label goes.</summary>
        public readonly struct Callout
        {
            public readonly int mX0, mX1, mY;
            public readonly string mLabel;

            /// <summary>The label ends at the line's free end (the TV remote's right side), not starts there.</summary>
            public readonly bool mRightAligned;

            public Callout(int theX0, int theX1, int theY, string theLabel, bool theRightAligned = false)
            {
                mX0 = theX0;
                mX1 = theX1;
                mY = theY;
                mLabel = theLabel;
                mRightAligned = theRightAligned;
            }
        }

        private const string P = "Precision";

        private static readonly Callout[] sPlayStation =
        {
            new Callout(26, 149, 64, P), new Callout(491, 627, 64, P), new Callout(489, 627, 128, "Fast Forward"),
            new Callout(490, 627, 192, "Replay"), new Callout(491, 627, 256, "Cancel"), new Callout(489, 627, 320, "Shoot"),
            new Callout(44, 149, 380, P), new Callout(322, 417, 381, "Aim"),
        };

        private static readonly Callout[] sXbox =
        {
            new Callout(26, 149, 64, P), new Callout(476, 612, 64, P), new Callout(472, 610, 118, "Fast Forward"),
            new Callout(470, 607, 188, "Replay"), new Callout(461, 599, 245, "Cancel"), new Callout(465, 605, 303, "Shoot"),
            new Callout(51, 158, 358, "Aim"), new Callout(321, 417, 381, P),
        };

        private static readonly Callout[] sSwitchPro =
        {
            new Callout(26, 149, 64, P), new Callout(491, 613, 64, P), new Callout(480, 613, 128, "Fast Forward"),
            new Callout(477, 613, 192, "Replay"), new Callout(477, 613, 253, "Cancel"), new Callout(475, 613, 310, "Shoot"),
            new Callout(53, 158, 376, "Aim"), new Callout(320, 416, 380, P),
        };

        private static readonly Callout[] sSwitch2Pro =
        {
            new Callout(26, 149, 64, P), new Callout(491, 613, 64, P), new Callout(474, 607, 127, "Fast Forward"),
            new Callout(475, 611, 196, "Replay"), new Callout(473, 609, 254, "Cancel"), new Callout(473, 610, 311, "Shoot"),
            new Callout(57, 162, 374, "Aim"), new Callout(324, 420, 380, P),
        };

        private static readonly Callout[] sSwitch =
        {
            new Callout(40, 163, 37, P), new Callout(477, 613, 37, P), new Callout(476, 614, 117, "Fast Forward"),
            new Callout(460, 597, 185, "Replay"), new Callout(454, 596, 233, "Cancel"), new Callout(465, 603, 282, "Shoot"),
            new Callout(18, 150, 225, "Aim"), new Callout(65, 170, 419, P),
        };

        private static readonly Callout[] sSwitch2 =
        {
            new Callout(40, 163, 37, P), new Callout(477, 613, 37, P), new Callout(476, 614, 117, "Fast Forward"),
            new Callout(460, 597, 185, "Replay"), new Callout(454, 596, 233, "Cancel"), new Callout(465, 603, 282, "Shoot"),
            new Callout(15, 147, 225, "Aim"), new Callout(62, 167, 419, P),
        };

        private static readonly Callout[] sSteamDeck =
        {
            new Callout(4, 133, 75, P), new Callout(501, 634, 77, P), new Callout(534, 629, 141, "Fast Forward"),
            new Callout(558, 627, 195, "Replay"), new Callout(563, 626, 228, "Cancel"), new Callout(554, 625, 264, "Shoot"),
            new Callout(8, 88, 270, P), new Callout(10, 107, 338, "Aim"),
        };

        /// <summary>The remote: Back pauses; the right side's labels end at their lines' ends, clear of the remote.</summary>
        private static readonly Callout[] sTV =
        {
            new Callout(33, 276, 145, "Aim"), new Callout(34, 260, 185, "Shoot"), new Callout(33, 276, 215, "Pause"),
            new Callout(335, 590, 106, P, true), new Callout(371, 590, 145, "Aim", true), new Callout(391, 589, 221, P, true),
            new Callout(425, 589, 294, "Fast Forward", true), new Callout(425, 589, 337, "Replay", true),
        };

        /// <summary>
        /// Where the help screen's controls page draws the diagram: the 700x525 spot the PS3's took, 40 px above the
        /// page; the TV remote's (a tall picture, the whole height) smaller, under the page's title and above its foot.
        /// </summary>
        public static TRect DiagramRect()
        {
            return MenuNav.Style == PadStyle.TV ? new TRect(144, 45, 512, 384) : new TRect(50, -40, 700, 525);
        }

        /// <summary>
        /// The PS3 and XBLA diagrams' labels as the games placed them (PS3 0x344518): left x and line y in the 700x525
        /// spot, the right-hand ones running to x 690.
        /// </summary>
        private static readonly string[] sPS3Labels = { "Precision", "Shoot", "Cancel", "Replay", "Fast Forward", "Precision", "Precision", "Aim" };
        private static readonly int[] sPS3X = { 55, 560, 560, 560, 545, 32, 580, 360 };
        private static readonly int[] sPS3Y = { 420, 350, 280, 210, 140, 68, 68, 418 };
        // Xbox 360: the face leaders connect X/Y/B/A, the lower ones the left stick and D-pad; text clear of the icons.
        private static readonly string[] sXbox360Labels = { "Aim", "Shoot", "Cancel", "Replay", "Fast Forward", "Precision", "Precision", "Precision" };
        private static readonly int[] sXbox360X = { 100, 570, 570, 570, 570, 90, 525, 370 };
        private static readonly int[] sXbox360Y = { 446, 364, 310, 255, 205, 68, 68, 446 };

        private static void DrawLegacyLabels(Graphics g, TRect theDest, Func<string, string> theLoc, string[] theLabels, int[] theX, int[] theY)
        {
            for (int i = 0; i < theLabels.Length; i++)
            {
                string label = theLoc(theLabels[i]);
                int left = theDest.mX + theX[i], baseline = theDest.mY + theY[i] - 2;
                int room = theX[i] >= 500 ? 690 - theX[i] : 170;
                float scale = Math.Min(1, room / (float)Math.Max(1, g.GetFont().StringWidth(label)));
                g.PushState();
                g.SetScale(scale, 1, left, baseline);
                g.DrawString(label, left, baseline);
                g.PopState();
            }
        }

        private static string DiagramId(PadStyle theStyle, out Callout[] theCallouts)
        {
            switch (theStyle)
            {
                case PadStyle.PS3: theCallouts = null; return "IMAGE_INT_CONTROLS";
                case PadStyle.Xbox360: theCallouts = null; return "IMAGE_INT_CONTROLS_XBOX";
                case PadStyle.PlayStation: theCallouts = sPlayStation; return "IMAGE_INT_CONTROLS_PS4";
                case PadStyle.PS5: theCallouts = sPlayStation; return "IMAGE_INT_CONTROLS_PS5";
                case PadStyle.Switch: theCallouts = sSwitch; return "IMAGE_INT_CONTROLS_SWITCH";
                case PadStyle.SwitchPro: theCallouts = sSwitchPro; return "IMAGE_INT_CONTROLS_SWITCHPRO";
                case PadStyle.Switch2: theCallouts = sSwitch2; return "IMAGE_INT_CONTROLS_SWITCH2";
                case PadStyle.Switch2Pro: theCallouts = sSwitch2Pro; return "IMAGE_INT_CONTROLS_SWITCH2PRO";
                case PadStyle.SteamDeck: theCallouts = sSteamDeck; return "IMAGE_INT_CONTROLS_DECK";
                case PadStyle.TV: theCallouts = sTV; return "IMAGE_INT_CONTROLS_TV";
                default: theCallouts = sXbox; return "IMAGE_INT_CONTROLS_XBOXSERIES";
            }
        }

        /// <summary>
        /// The help screen's controls page: the controller's diagram in theDest, each leader's label sitting on its
        /// free end (fitted to the line, or on the right to the diagram's edge).
        /// </summary>
        public static void DrawDiagram(Graphics g, TRect theDest, Func<string, string> theLoc)
        {
            PadStyle aStyle = MenuNav.Style;
            Image aDiagram = ConsoleRes.GetImage(DiagramId(aStyle, out Callout[] aCallouts));
            if (aDiagram == null)
            {
                return;
            }
            g.DrawImage(aDiagram, theDest, new TRect(0, 0, aDiagram.mWidth, aDiagram.mHeight));
            float s = theDest.mWidth / (float)aDiagram.mWidth;
            g.SetFont(Res.FONT_OVERLOAD16);
            g.SetColor(SexyUtil.MakeColor(0xffffff));
            Font aFont = g.GetFont();
            if (aCallouts == null)
            {
                bool aPS3 = aStyle == PadStyle.PS3;
                DrawLegacyLabels(g, theDest, theLoc, aPS3 ? sPS3Labels : sXbox360Labels, aPS3 ? sPS3X : sXbox360X, aPS3 ? sPS3Y : sXbox360Y);
                return;
            }
            foreach (Callout aCallout in aCallouts)
            {
                string aLabel = theLoc(aCallout.mLabel);
                int left = theDest.mX + (int)(aCallout.mX0 * s) + 4;
                int lineY = theDest.mY + (int)(aCallout.mY * s);
                int baseline = lineY - 4;
                // A line too near the top for its label (above the diagram's top) gets it under the line.
                if (baseline - aFont.GetAscent() < theDest.mY)
                {
                    baseline = lineY + aFont.GetAscent() + 2;
                }
                bool rightSide = aCallout.mX0 > aDiagram.mWidth / 2;
                int room = rightSide ? theDest.mX + theDest.mWidth - left : (int)((aCallout.mX1 - aCallout.mX0) * s) - 6;
                if (aCallout.mRightAligned)
                {
                    room = (int)((aCallout.mX1 - aCallout.mX0) * s) - 6;
                }
                float scale = Math.Min(1, room / (float)Math.Max(1, aFont.StringWidth(aLabel)));
                if (aCallout.mRightAligned)
                {
                    left = theDest.mX + (int)(aCallout.mX1 * s) - 4 - (int)(aFont.StringWidth(aLabel) * scale);
                }
                g.PushState();
                g.SetScale(scale, 1, left, baseline);
                g.DrawString(aLabel, left, baseline);
                g.PopState();
            }
        }
    }
}
#endif
