#if PEGGLE_CONSOLE
using System;

namespace Sexy
{
    /// <summary>HelpBarWidget (PS3 draw 0x341624, update 0x3420e8): native bar, button strip and outlined labels.
    /// Enhanced hides it when mouse/touch/keyboard is active and uses the connected pad's artwork.
    /// The PS3 has one bar for the whole app (app+0xdec): it rises into place (its fader, +0.05 a frame), and each
    /// screen clears its hints (0x3425a0) and adds its own (0x342970), which drop in from the right one after
    /// another, bounce against the one before and fade in. Here each screen draws the bar with its hints every
    /// frame; the bar keeps that state between them, and a new set of hints (the last one drawn in a frame, the
    /// topmost) is taken up as that screen's clear-and-add.</summary>
    internal static class ConsoleHelpBar
    {
        private sealed class Hint
        {
            public int Button;
            public string Label;
            public int Width;      // the label's width
            public float Advance;  // the strip's step to the next hint (label + 85, fitted)
            public float Pos;      // x on screen (0x342970's +0xc)
            public float Vel;      // +0x10
            public float Fade;     // the fade-in (+0x4c, +0.04 a frame)
            public bool Dim;       // shown faded (a hint that does nothing just now: the lobby's Ready once ready)
        }

        private static readonly System.Collections.Generic.List<Hint> sHints = new System.Collections.Generic.List<Hint>();

        /// <summary>The hint set shown, and the one the last caller asked for (taken up at the next update).</summary>
        private static string sKey;

        private static (int Button, string Label)[] sWanted;

        private static string sWantedKey;

        /// <summary>The bar's rise, 0..1 (HelpBarWidget +0xa0; drawn 97 px lower at 0).</summary>
        private static float sBarFade;

        private static float sScale = 1;

        private static int sLastUpdate = -1;

        /// <summary>When the bar was last drawn (Environment.TickCount64), to tell a screen without it.</summary>
        private static long sLastDrawTime;

        /// <summary>
        /// Not drawn for this long: a screen without the bar came between, and it comes up afresh. (By time, not
        /// updates: a slow device, a TV, runs several updates a frame, which reset it every frame.)
        /// </summary>
        private const long ABSENT_MS = 250;

        internal static void Draw(Graphics g, int theHeight, bool theBack)
        {
            if (theBack) Draw(g, theHeight, (0, "Select"), (1, "Back"));
            else Draw(g, theHeight, (0, "Select"));
        }

        /// <summary>Drops the bar and its hints (it rises again when next drawn).</summary>
        private static void Reset()
        {
            sBarFade = 0;
            sHints.Clear();
            sKey = null;
            sWanted = null;
            sWantedKey = null;
        }

        private static string KeyOf((int Button, string Label)[] theHints)
        {
            System.Text.StringBuilder aKey = new System.Text.StringBuilder();
            foreach ((int Button, string Label) aHint in theHints) aKey.Append(aHint.Button).Append(':').Append(aHint.Label).Append('|');
            return aKey.ToString();
        }

        /// <summary>The PS3's clear (0x3425a0) and adds (0x342970) for a screen's hints.</summary>
        private static void SetHints((int Button, string Label)[] theHints)
        {
            sHints.Clear();
            sKey = KeyOf(theHints);
            Font font = Res.FONT_OVERLOAD16OUTLINE;
            // Native first target -133 widescreen, 0 at 4:3 (0x342970), + board origin 208; slid between by aspect.
            int home = ConsoleAspect.Lerp(208, 75);
            int extent = home;
            int[] widths = new int[theHints.Length];
            string[] labels = new string[theHints.Length];
            for (int i = 0; i < theHints.Length; i++)
            {
                labels[i] = SexyAppBase.Loc(theHints[i].Label);
                widths[i] = font.StringWidth(labels[i]);
                extent += widths[i] + 85;
            }
            // Enhanced has additional paging commands and longer translations. Fit the whole native strip if needed.
            TRect aVisible = ConsoleAspect.GetVisibleRect();
            sScale = Math.Min(1, (aVisible.mX + aVisible.mWidth - home - 45f) / Math.Max(1, extent - home));
            // The clear leaves the strip's end at -250 widescreen, -60 at 4:3 (+208); each add starts 100 past the
            // end, which then moves on by the hint's step; it falls from -0.5.
            float right = ConsoleAspect.Lerp(148, -42);
            for (int i = 0; i < theHints.Length; i++)
            {
                Hint aHint = new Hint { Button = theHints[i].Button, Label = labels[i], Width = widths[i], Advance = (widths[i] + 85) * sScale };
                aHint.Pos = right + 100;
                aHint.Vel = -0.5f;
                right = aHint.Pos + aHint.Advance;
                sHints.Add(aHint);
            }
        }

        /// <summary>One update (0x3420e8): the bar rises; each hint falls left (-0.1 a frame) onto the one before
        /// it (the first onto its home), bouncing back at -0.15 of its speed, and fades in.</summary>
        private static void Step()
        {
            sBarFade = Math.Min(1, sBarFade + 0.05f);
            float wall = ConsoleAspect.Lerp(208, 75);
            foreach (Hint aHint in sHints)
            {
                aHint.Vel -= 0.1f;
                aHint.Pos += aHint.Vel;
                if (aHint.Pos <= wall)
                {
                    aHint.Pos = wall;
                    aHint.Vel *= -0.15f;
                }
                wall = (int)(aHint.Pos + aHint.Advance);
                aHint.Fade = Math.Min(1, aHint.Fade + 0.04f);
            }
        }

        /// <summary>
        /// Like Draw, but the hints whose buttons stay the same keep their place in the strip when only their labels
        /// change, or theDim (hints shown faded, by index) does: no new drop-in (the PS3 lobby's Quit turning into
        /// Unready, its Ready fading, tester, 2026-12-26).
        /// </summary>
        internal static void DrawInPlace(Graphics theG, int theHeight, bool[] theDim, params (int Button, string Label)[] theHints)
        {
            if (MenuNav.ControllerActive && sKey != null && sHints.Count == theHints.Length && SameButtons(theHints))
            {
                Font font = Res.FONT_OVERLOAD16OUTLINE;
                bool relaid = false;
                for (int i = 0; i < theHints.Length; i++)
                {
                    string label = SexyAppBase.Loc(theHints[i].Label);
                    if (sHints[i].Label != label)
                    {
                        sHints[i].Label = label;
                        sHints[i].Width = font.StringWidth(label);
                        sHints[i].Advance = (sHints[i].Width + 85) * sScale;
                        relaid = true;
                    }
                }
                if (relaid)
                {
                    // The ones after a changed label move along with it (they fall onto it next update).
                    sKey = KeyOf(theHints);
                }
                sWanted = theHints;
                sWantedKey = sKey;
            }
            for (int i = 0; i < sHints.Count; i++)
            {
                sHints[i].Dim = theDim != null && i < theDim.Length && theDim[i];
            }
            Draw(theG, theHeight, theHints);
        }

        private static bool SameButtons((int Button, string Label)[] theHints)
        {
            for (int i = 0; i < theHints.Length; i++)
            {
                if (sHints[i].Button != theHints[i].Button) return false;
            }
            return true;
        }

        internal static void Draw(Graphics theG, int theHeight, params (int Button, string Label)[] theHints)
        {
            if (!MenuNav.ControllerActive)
            {
                Reset();
                return;
            }
            int now = GlobalStaticVars.gSexyAppBase.mUpdateCount;
            if (now != sLastUpdate)
            {
                // Not drawn for a while (a screen without it): it comes up afresh.
                if (sLastUpdate >= 0 && (Environment.TickCount64 - sLastDrawTime > ABSENT_MS || now < sLastUpdate)) Reset();
                if (sWanted != null && sWantedKey != sKey) SetHints(sWanted);
                int steps = sLastUpdate < 0 ? 1 : Math.Clamp(now - sLastUpdate, 0, 10);
                for (int i = 0; i < steps; i++) Step();
                sLastUpdate = now;
            }
            sLastDrawTime = Environment.TickCount64;
            string key = KeyOf(theHints);
            sWanted = theHints;
            sWantedKey = key;
            if (sKey == null) SetHints(theHints);

            // The bar is the app's, not the screen's: drawn at the window, whatever slide its screen is in.
            Graphics g = theG.Create();
            g.Translate(-g.mTransX, -g.mTransY);
            g.ClearClipRect();
            if (sBarFade <= 0.001f) return;
            int height = theHeight + (int)((1 - sBarFade) * 97);
            g.SetColorizeImages(false);
            // Native full reveal: 97px. Convert HelpBarWidget's PC coordinates to the 1186x668 screen.
            Image bar = ConsoleRes.GetImage("IMAGE_DLG_HELP_BAR");
            if (bar != null)
            {
                g.DrawImage(bar, 0, height - 71);
                // Port (dynamic aspect): past 16:9 the bar's seam-free ends are stretched out to the window's edges.
                TRect aWindow = ConsoleAspect.GetWindowRect();
                int winLeft = aWindow.mX, winRight = aWindow.mX + aWindow.mWidth;
                if (winLeft < 0)
                    g.DrawImage(bar, new TRect(winLeft, height - 71, -winLeft, bar.mHeight), new TRect(2, 0, 4, bar.mHeight));
                if (winRight > bar.mWidth)
                    g.DrawImage(bar, new TRect(bar.mWidth, height - 71, winRight - bar.mWidth, bar.mHeight),
                        new TRect(bar.mWidth - 6, 0, 4, bar.mHeight));
            }
            // Only the hints taken up are drawn (another screen's, under the top one's, show just the bar).
            if (key == sKey)
            {
                g.SetFont(Res.FONT_OVERLOAD16OUTLINE);
                for (int i = 0; i < sHints.Count; i++)
                {
                    Hint aHint = sHints[i];
                    DrawHint(g, (int)aHint.Pos, height, aHint.Button, aHint.Label, aHint.Width, sScale, (int)(255 * aHint.Fade), i > 0, aHint.Dim);
                }
            }
        }

        private static void DrawHint(Graphics g, int x, int height, int theButton, string label, int width, float scale, int alpha, bool hasPrevious, bool dim = false)
        {
            if (alpha <= 0) return;
            g.PushState();
            // The hint's fade-in (0x341624 draws every part of it at its alpha).
            g.SetColorizeImages(true);
            g.SetColor(SexyUtil.MakeColor(0xffffff, alpha));
            BigMenuButton.PushScale(g, scale, scale, x, height);
            // Shoulders other than Xbox's go on the plain plate (the LB/RB plates have an Xbox-shaped socket).
            bool playStationShoulder = ConsolePadArt.PlainShoulders && (theButton == 5 || theButton == 6);
            string sliderId = theButton == 5 ? "IMAGE_DLG_HELP_RB_SLIDER"
                : theButton == 6 ? "IMAGE_DLG_HELP_LB_SLIDER" : "IMAGE_DLG_HELP_SLIDER";
            Image slider = ConsoleRes.GetImage(playStationShoulder ? "IMAGE_DLG_HELP_SLIDER" : sliderId);
            // Native plates overlap their neighbor's final 45px; each next hint advances by label width + 85.
            if (slider != null)
            {
                // The supplied LB/RB plates have an Xbox-shaped socket and there are no L1/R1 ones. PS3 shoulders
                // get the native plate's purple body (no socket) and its end cap; the body would cover the right
                // half of the previous plate's gold ring (plates overlap by 45px), so that ring is drawn again over
                // it (help_slider_ring, the plate's right end with its body masked out, by
                // tools/build_console_help_ring.py; it sits 45px past this hint's x, less its width).
                TRect destination = new TRect(x, height - 78, width + 130, slider.mHeight);
                if (playStationShoulder)
                {
                    int cap = slider.mWidth / 3;
                    g.DrawImage(slider, new TRect(x, destination.mY, destination.mWidth - cap, slider.mHeight),
                        new TRect(70, 0, slider.mWidth - cap - 70, slider.mHeight));
                    g.DrawImage(slider, new TRect(x + destination.mWidth - cap, destination.mY, cap, slider.mHeight),
                        new TRect(slider.mWidth - cap, 0, cap, slider.mHeight));
                    Image ring = ConsoleRes.GetImageByPath("images/dialog/help_slider_ring");
                    if (hasPrevious && ring != null) g.DrawImage(ring, x + 45 - ring.mWidth, destination.mY);
                }
                else BigMenuButton.DrawStretchedBox(g, destination, slider);
            }
            Image buttons = ConsolePadArt.Buttons();
            // A dimmed hint: its button and label faded on the plate.
            if (dim) g.SetColor(SexyUtil.MakeColor(0xffffff, alpha * 2 / 5));
            if (playStationShoulder)
            {
                Image shoulder = ConsolePadArt.Shoulder(theButton, out TRect shoulderSrc);
                if (shoulder != null && shoulderSrc.mWidth > 0)
                {
                    float fit = Math.Min(40f / shoulderSrc.mWidth, 40f / shoulderSrc.mHeight);
                    int iconWidth = (int)Math.Round(shoulderSrc.mWidth * fit);
                    int iconHeight = (int)Math.Round(shoulderSrc.mHeight * fit);
                    g.DrawImage(shoulder, new TRect(x + 35 - iconWidth / 2, height - 48 - iconHeight / 2, iconWidth, iconHeight), shoulderSrc);
                }
            }
            else if (buttons != null)
            {
                int celWidth = buttons.mWidth / 8;
                g.DrawImage(buttons, x + 15, height - 68, new TRect(celWidth * theButton, 0, celWidth, buttons.mHeight));
            }
            Font font = Res.FONT_OVERLOAD16OUTLINE;
            g.SetFont(font); g.SetColor(SexyUtil.MakeColor(0xffffff, dim ? alpha * 2 / 5 : alpha));
            if (width <= 100) g.DrawString(label, x + 65, height - 41);
            else
            {
                int textWidth = 100, wrappedHeight = 0, measured = 0;
                do
                {
                    wrappedHeight = g.GetWordWrappedHeight(textWidth, label, 23, ref measured, -1);
                    if (wrappedHeight <= 50 || textWidth >= 280) break;
                    textWidth += 20;
                } while (true);
                // The first line on a one-line label's baseline (height - 41), the rest below it (tester, 2026-12-26).
                int top = height - 41 - font.GetAscent() + font.GetAscentPadding();
                g.WriteWordWrapped(new TRect(x + 65, top, textWidth, 60), label, 23, -1);
            }
            Graphics.PopTransform();
            g.PopState();
        }
    }
}
#endif
