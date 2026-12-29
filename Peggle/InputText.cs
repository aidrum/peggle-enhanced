using System;
using System.Collections.Generic;

namespace Sexy
{
    /// <summary>
    /// Port addition: wording that follows the input in use. The mobile game's text talks about touching the screen;
    /// with a mouse or keyboard the PC's wording is shown, and with a pad the XBLA/PS3 wording, whose button tokens
    /// ({Cross}, {Circle}, {Square}, {Triangle}, {TriggerL1}, {TriggerR1}, as in the console string tables) come out as
    /// the pad's button: drawn as the console's button art in the Console edition, named elsewhere.
    /// </summary>
    public static class InputText
    {
        public enum Mode
        {
            Touch,
            Pointer,
            Pad
        }

        /// <summary>The input in use: a pad (its last input, or the TV remote), a finger or the mouse and keyboard (the
        /// last of those used, MenuNav.TouchLastUsed).</summary>
        public static Mode Current => MenuNav.PadLastUsed || MenuNav.TvActive || MenuNav.TvDevice ? Mode.Pad
            : MenuNav.TouchLastUsed ? Mode.Touch : Mode.Pointer;

        /// <summary>One of three wordings for the input in use.</summary>
        public static string Pick(string theTouch, string thePointer, string thePad)
        {
            switch (Current)
            {
                case Mode.Pad:
                    return thePad;
                case Mode.Pointer:
                    return thePointer;
                default:
                    return theTouch;
            }
        }

        /// <summary>The tokens, by their cel in the console's help-bar button strip (5 and 6 are the shoulders).</summary>
        /// (7, {Back}, the port's: Select on a PlayStation pad, Back/View on an Xbox one, which has no art in it.)
        private static readonly string[] sTokens = { "{Cross}", "{Circle}", "{Square}", "{Triangle}", null, "{TriggerR1}", "{TriggerL1}", "{Back}" };

        private static readonly string[] sPlayStationNames = { "Cross", "Circle", "Square", "Triangle", null, "R1", "L1", "Select" };

        private static readonly string[] sXboxNames = { "A", "B", "X", "Y", null, "RB", "LB", "Back" };

        private static readonly string[] sPS5Names = { "Cross", "Circle", "Square", "Triangle", null, "R1", "L1", "Create" };

        /// <summary>Switch buttons by position, as the game reads them: the bottom one (B) confirms.</summary>
        private static readonly string[] sSwitchNames = { "B", "A", "Y", "X", null, "R", "L", "Minus" };

        private static readonly string[] sSteamDeckNames = { "A", "B", "X", "Y", null, "R1", "L1", "View" };

        /// <summary>The TV remote, laid out as a pad (CH+ and CH- the left and top face buttons); its arrows turn pages.</summary>
        private static readonly string[] sTVNames = { "OK", "Back", "CH+", "CH-", null, "Right", "Left", "Back" };

        private static string[] GetNames()
        {
            switch (MenuNav.Style)
            {
                case PadStyle.PlayStation:
                case PadStyle.PS3: return sPlayStationNames;
                case PadStyle.PS5: return sPS5Names;
                case PadStyle.Switch:
                case PadStyle.SwitchPro:
                case PadStyle.Switch2:
                case PadStyle.Switch2Pro: return sSwitchNames;
                case PadStyle.SteamDeck: return sSteamDeckNames;
                case PadStyle.TV: return sTVNames;
                default: return sXboxNames;
            }
        }

        /// <summary>
        /// Port (user, 2026-12-28; it was an option): PC Controls are on unless a finger is in use: a mouse, keyboard or
        /// pad plays as the PC did (the mouse hovers to aim, clicks fire, no wheel, the middle button zooms).
        /// </summary>
        public static bool PCControls => Current != Mode.Touch;

        /// <summary>
        /// Wordings for a mouse/keyboard: theClick with PC Controls on, theMouseTouch when the mouse stands in for a
        /// finger (the on-screen buttons and gestures, clicked).
        /// </summary>
        public static string Pick(string theTouch, string theMouseTouch, string thePCControls, string thePad)
        {
            return Pick(theTouch, PCControls ? thePCControls : theMouseTouch, thePad);
        }

        /// <summary>The names translated (PortStrings.cs): the PlayStation shapes and the TV remote's arrows. The rest are
        /// what the buttons have printed on them.</summary>
        private static readonly HashSet<string> sTranslatedNames = new HashSet<string> { "Cross", "Circle", "Square", "Triangle", "Left", "Right" };

        /// <summary>The button a token stands for, as a word.</summary>
        public static string ButtonName(int theButton)
        {
            string aName = GetNames()[theButton];
            return sTranslatedNames.Contains(aName) ? SexyAppBase.Loc(aName) : aName;
        }

        /// <summary>Finds the next token in theText from theStart: its index and button, or -1.</summary>
        private static int NextToken(string theText, int theStart, out int theButton, out int theLength)
        {
            int aBest = -1;
            theButton = -1;
            theLength = 0;
            for (int i = 0; i < sTokens.Length; i++)
            {
                if (sTokens[i] == null)
                {
                    continue;
                }
                int anAt = theText.IndexOf(sTokens[i], theStart, StringComparison.Ordinal);
                if (anAt >= 0 && (aBest < 0 || anAt < aBest))
                {
                    aBest = anAt;
                    theButton = i;
                    theLength = sTokens[i].Length;
                }
            }
            return aBest;
        }

        /// <summary>theText with its button tokens written as the buttons' names.</summary>
        public static string Plain(string theText)
        {
            string aText = theText;
            for (int i = 0; i < sTokens.Length; i++)
            {
                if (sTokens[i] != null)
                {
                    aText = aText.Replace(sTokens[i], ButtonName(i));
                }
            }
            return aText;
        }

#if PEGGLE_CONSOLE
        /// <summary>The console's art for a button (the help bar's strip; PlayStation shoulders have their own).</summary>
        private static Image GetGlyph(int theButton, out TRect theSrc)
        {
            if (theButton > 6)
            {
                theSrc = new TRect();
                return null;
            }
            if (MenuNav.PlayStationController && (theButton == 5 || theButton == 6))
            {
                return ConsolePadArt.Shoulder(theButton, out theSrc);
            }
            Image aButtons = ConsolePadArt.Buttons();
            int aCel = aButtons != null ? aButtons.mWidth / 8 : 0;
            theSrc = new TRect(aCel * theButton, 0, aCel, aButtons != null ? aButtons.mHeight : 0);
            return aButtons;
        }

        /// <summary>A glyph's square size for theFont.</summary>
        private static int GlyphSize(Font theFont)
        {
            return theFont.GetHeight();
        }
#endif

        /// <summary>theText's width in theFont, its tokens as glyphs (Console) or names.</summary>
        public static int Width(Font theFont, string theText)
        {
#if PEGGLE_CONSOLE
            int aWidth = 0;
            int aPos = 0;
            while (true)
            {
                int anAt = NextToken(theText, aPos, out int aButton, out int aLength);
                if (anAt < 0)
                {
                    return aWidth + theFont.StringWidth(theText.Substring(aPos));
                }
                aWidth += theFont.StringWidth(theText.Substring(aPos, anAt - aPos));
                aWidth += GetGlyph(aButton, out _) != null ? GlyphSize(theFont) : theFont.StringWidth(ButtonName(aButton));
                aPos = anAt + aLength;
            }
#else
            return theFont.StringWidth(Plain(theText));
#endif
        }

        /// <summary>Draws theText at (theX, theY), a baseline as DrawString, its tokens as glyphs (Console) or names.</summary>
        public static void Draw(Graphics g, string theText, int theX, int theY)
        {
#if PEGGLE_CONSOLE
            Font aFont = g.GetFont();
            int x = theX;
            int aPos = 0;
            while (true)
            {
                int anAt = NextToken(theText, aPos, out int aButton, out int aLength);
                string aRun = anAt < 0 ? theText.Substring(aPos) : theText.Substring(aPos, anAt - aPos);
                g.DrawString(aRun, x, theY);
                x += aFont.StringWidth(aRun);
                if (anAt < 0)
                {
                    return;
                }
                Image aGlyph = GetGlyph(aButton, out TRect aSrc);
                if (aGlyph != null && aSrc.mWidth > 0)
                {
                    int aSize = GlyphSize(aFont);
                    g.PushState();
                    g.SetColorizeImages(false);
                    // Centred on the text's middle: the baseline less half the ascent.
                    int aMid = theY - (aFont.GetAscent() - aFont.GetAscentPadding()) / 2;
                    g.DrawImage(aGlyph, new TRect(x, aMid - aSize / 2, aSize, aSize), aSrc);
                    g.PopState();
                    x += aSize;
                }
                else
                {
                    string aName = ButtonName(aButton);
                    g.DrawString(aName, x, theY);
                    x += aFont.StringWidth(aName);
                }
                aPos = anAt + aLength;
            }
#else
            g.DrawString(Plain(theText), theX, theY);
#endif
        }
    }
}
