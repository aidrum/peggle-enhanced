using System;
using Microsoft.Xna.Framework;

namespace Sexy
{
    /// <summary>
    /// The console screens' drawing helpers (BigMenuButton's, which forwards to these), on every edition: the LAN
    /// Duel and Peg Party screens draw with them on iPhone too.
    /// </summary>
    internal static class LanDraw
    {
        /// <summary>
        /// An image box (thirds, as Graphics.DrawImageBox) whose edges and middle are stretched rather than tiled.
        /// The console tiles them (0x67e2c), seamless at its 1:1 scale; scaled (the window, the button's wobble) and
        /// filtered, the tiles' edges overlap and bleed as seams, while the strips, uniform along their length,
        /// stretch to the same look.
        /// </summary>
        public static void DrawStretchedBox(Graphics g, TRect theSrc, TRect theDest, Image theImage)
        {
            if (theImage == null || theSrc.mWidth <= 0 || theSrc.mHeight <= 0)
            {
                return;
            }
            int aCW = theSrc.mWidth / 3;
            int aCH = theSrc.mHeight / 3;
            int aMW = theSrc.mWidth - aCW * 2;
            int aMH = theSrc.mHeight - aCH * 2;
            // A box narrower (or shorter) than its two corners squeezes them into its halves, so that they meet
            // instead of overlapping and running out of it (the level select's 40 px scroll bar).
            int aDCW = Math.Min(aCW, theDest.mWidth / 2);
            int aDCH = Math.Min(aCH, theDest.mHeight / 2);
            int aDW = Math.Max(theDest.mWidth - aDCW * 2, 0);
            int aDH = Math.Max(theDest.mHeight - aDCH * 2, 0);
            int[] aSrcX = { theSrc.mX, theSrc.mX + aCW, theSrc.mX + aCW + aMW };
            int[] aSrcY = { theSrc.mY, theSrc.mY + aCH, theSrc.mY + aCH + aMH };
            int[] aSrcW = { aCW, aMW, aCW };
            int[] aSrcH = { aCH, aMH, aCH };
            int[] aDstX = { theDest.mX, theDest.mX + aDCW, theDest.mX + theDest.mWidth - aDCW };
            int[] aDstY = { theDest.mY, theDest.mY + aDCH, theDest.mY + theDest.mHeight - aDCH };
            int[] aDstW = { aDCW, aDW, aDCW };
            int[] aDstH = { aDCH, aDH, aDCH };
            for (int j = 0; j < 3; j++)
            {
                for (int i = 0; i < 3; i++)
                {
                    if (aDstW[i] > 0 && aDstH[j] > 0)
                    {
                        g.DrawImage(theImage, new TRect(aDstX[i], aDstY[j], aDstW[i], aDstH[j]),
                            new TRect(aSrcX[i], aSrcY[j], aSrcW[i], aSrcH[j]));
                    }
                }
            }
        }

        public static void DrawStretchedBox(Graphics g, TRect theDest, Image theImage)
        {
            if (theImage != null)
            {
                DrawStretchedBox(g, new TRect(0, 0, theImage.mWidth, theImage.mHeight), theDest, theImage);
            }
        }

        /// <summary>Scales what follows about (theX, theY) in widget space, as one matrix.</summary>
        /// <summary>
        /// Off Console the board's PC 800x600 space is scaled to the screen's height (Board: aH / 600, about the
        /// board's origin), as its pegs are; pushes that scale (PC units in, the pegs' places out) and returns true, for
        /// Graphics.PopTransform after drawing. On Console the board is the PC space at 1:1: nothing pushed, false.
        /// </summary>
        internal static bool PushBoardSpace(Graphics g)
        {
#if PEGGLE_CONSOLE
            return false;
#else
            float aScale = SexyUtil.gPhysicalDisplayHeight / 600.0f;
            if (Math.Abs(aScale - 1) < 0.001f) return false;
            PushScale(g, aScale, aScale, 0, 0);
            return true;
#endif
        }

        internal static void PushScale(Graphics g, float theSX, float theSY, float theX, float theY)
        {
            XnaTransform2D aTrans = new XnaTransform2D();
            aTrans.Translate(-(g.mTransX + theX), -(g.mTransY + theY));
            aTrans.Scale(theSX, theSY);
            aTrans.Translate(g.mTransX + theX, g.mTransY + theY);
            Graphics.PushTransform(ref aTrans, true);
        }

        /// <summary>
        /// Draws theText as the console colours a label (0x2a1688): the font's "Outline" layer gets theOutline added
        /// and its "Main" layer is tinted theMain; both go back afterwards.
        /// </summary>
        public static void DrawGradientString(Graphics g, Font theFont, string theText, int theX, int theY, int theOutline,
            int theMain, int theAlpha)
        {
            FontLayer anOutlineLayer = null, aMainLayer = null;
            if (theFont is ImageFont anImageFont && anImageFont.mFontData != null)
            {
                foreach (FontLayer aLayer in anImageFont.mFontData.mFontLayerList)
                {
                    if (string.Equals(aLayer.mLayerName, "OUTLINE", StringComparison.OrdinalIgnoreCase))
                    {
                        anOutlineLayer = aLayer;
                    }
                    else if (string.Equals(aLayer.mLayerName, "MAIN", StringComparison.OrdinalIgnoreCase))
                    {
                        aMainLayer = aLayer;
                    }
                }
            }
            Color anOldAdd = anOutlineLayer?.mColorAdd ?? default;
            Color anOldMult = aMainLayer?.mColorMult ?? default;
            if (anOutlineLayer != null)
            {
                // The colour comes in by the add (its multiply is black), the alpha stays the multiply's: an add alpha
                // of 0xff held the outline fully drawn (min(a + 255, 255)) while the text faded.
                anOutlineLayer.mColorAdd = new Color(theOutline >> 16 & 0xff, theOutline >> 8 & 0xff, theOutline & 0xff, 0);
            }
            if (aMainLayer != null)
            {
                aMainLayer.mColorMult = new Color(theMain >> 16 & 0xff, theMain >> 8 & 0xff, theMain & 0xff, 0xff);
            }
            g.SetFont(theFont);
            g.SetColor(SexyUtil.MakeColor(aMainLayer != null ? 0xffffff : theMain, theAlpha));
            g.DrawString(theText, theX, theY);
            if (anOutlineLayer != null)
            {
                anOutlineLayer.mColorAdd = anOldAdd;
            }
            if (aMainLayer != null)
            {
                aMainLayer.mColorMult = anOldMult;
            }
        }
    }
}
