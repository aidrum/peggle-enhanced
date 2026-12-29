using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Sexy
{
    /// <summary>
    /// Port addition (user, 2026-12-29): the font sheets pack their glyphs edge to edge, so text drawn scaled (the
    /// window's scale, a zoomed dialog) samples the next glyph's edge pixels and shows stray lines at a letter's
    /// sides. After a font loads, each of its sheets is copied into a new one with GAP transparent pixels round every
    /// glyph, and the glyphs' rects are moved to their new places. A sheet that can't be read back is left as it is.
    /// </summary>
    internal static class FontPadding
    {
        private const int GAP = 2;

        public static void Pad(FontData theFont)
        {
            if (theFont == null || Environment.GetEnvironmentVariable("SEXY_NO_FONT_PADDING") != null)
            {
                return;
            }
            // Layers sharing a sheet (the descriptor fonts' outline/colour layers) are repacked together.
            Dictionary<Image, List<FontLayer>> aSheets = new Dictionary<Image, List<FontLayer>>();
            foreach (FontLayer aLayer in theFont.mFontLayerList)
            {
                if (aLayer?.mImage == null || aLayer.mCharData.Length == 0)
                {
                    continue;
                }
                if (!aSheets.TryGetValue(aLayer.mImage, out List<FontLayer> aList))
                {
                    aSheets[aLayer.mImage] = aList = new List<FontLayer>();
                }
                aList.Add(aLayer);
            }
            foreach (KeyValuePair<Image, List<FontLayer>> aSheet in aSheets)
            {
                try
                {
                    PadSheet(aSheet.Key, aSheet.Value);
                }
                catch (Exception e)
                {
                    Debug.OutputDebug("FontPadding: " + theFont.mSourceFile + ": " + e.Message);
                }
            }
        }

        private static void PadSheet(Image theImage, List<FontLayer> theLayers)
        {
            Texture2D aTexture = theImage.Texture;
            if (aTexture == null || aTexture.IsDisposed || aTexture.Format != SurfaceFormat.Color || theImage.mWidth <= 0 || theImage.mHeight <= 0)
            {
                return;
            }
            // The distinct glyph rects (several chars may share one), in the image's own space.
            List<TRect> aRects = new List<TRect>();
            HashSet<(int, int, int, int)> aSeen = new HashSet<(int, int, int, int)>();
            foreach (FontLayer aLayer in theLayers)
            {
                foreach (CharData aChar in aLayer.mCharData)
                {
                    TRect r = aChar.mImageRect;
                    if (r.mWidth <= 0 || r.mHeight <= 0 || r.mX < 0 || r.mY < 0 || r.mX + r.mWidth > theImage.mWidth ||
                        r.mY + r.mHeight > theImage.mHeight)
                    {
                        continue;
                    }
                    if (aSeen.Add((r.mX, r.mY, r.mWidth, r.mHeight)))
                    {
                        aRects.Add(r);
                    }
                }
            }
            if (aRects.Count == 0)
            {
                return;
            }

            // Shelf packing, tallest first, rows as wide as the sheet (wider if a glyph needs it).
            List<int> anOrder = new List<int>();
            for (int i = 0; i < aRects.Count; i++)
            {
                anOrder.Add(i);
            }
            anOrder.Sort((a, b) => aRects[b].mHeight != aRects[a].mHeight ? aRects[b].mHeight.CompareTo(aRects[a].mHeight) : a.CompareTo(b));
            int aWidth = theImage.mWidth + GAP * 2;
            foreach (TRect r in aRects)
            {
                aWidth = Math.Max(aWidth, r.mWidth + GAP * 2);
            }
            TPoint[] aPlaces = new TPoint[aRects.Count];
            int x = GAP, y = GAP, aRowH = 0;
            foreach (int i in anOrder)
            {
                TRect r = aRects[i];
                if (x + r.mWidth + GAP > aWidth)
                {
                    x = GAP;
                    y += aRowH + GAP;
                    aRowH = 0;
                }
                aPlaces[i] = new TPoint(x, y);
                x += r.mWidth + GAP;
                aRowH = Math.Max(aRowH, r.mHeight);
            }
            int aHeight = y + aRowH + GAP;
            int aMax = 4096;
            if (aWidth > aMax || aHeight > aMax)
            {
                return;
            }

            // The sheet's pixels (it may sit inside an atlas at mS/mT).
            Color[] aSrc = new Color[theImage.mWidth * theImage.mHeight];
            aTexture.GetData(0, new Rectangle(theImage.mS, theImage.mT, theImage.mWidth, theImage.mHeight), aSrc, 0, aSrc.Length);
            Color[] aDst = new Color[aWidth * aHeight];
            for (int i = 0; i < aRects.Count; i++)
            {
                TRect r = aRects[i];
                TPoint p = aPlaces[i];
                for (int row = 0; row < r.mHeight; row++)
                {
                    Array.Copy(aSrc, (r.mY + row) * theImage.mWidth + r.mX, aDst, (p.mY + row) * aWidth + p.mX, r.mWidth);
                }
            }
            Texture2D aNew = new Texture2D(aTexture.GraphicsDevice, aWidth, aHeight, false, SurfaceFormat.Color);
            aNew.SetData(aDst);
            Image aPadded = new Image(aNew);
            aPadded.mFormat = theImage.mFormat;

            Dictionary<(int, int, int, int), TPoint> aMoved = new Dictionary<(int, int, int, int), TPoint>();
            for (int i = 0; i < aRects.Count; i++)
            {
                TRect r = aRects[i];
                aMoved[(r.mX, r.mY, r.mWidth, r.mHeight)] = aPlaces[i];
            }
            foreach (FontLayer aLayer in theLayers)
            {
                for (int i = 0; i < aLayer.mCharData.Length; i++)
                {
                    TRect r = aLayer.mCharData[i].mImageRect;
                    if (aMoved.TryGetValue((r.mX, r.mY, r.mWidth, r.mHeight), out TPoint p))
                    {
                        aLayer.mCharData[i].mImageRect = new TRect(p.mX, p.mY, r.mWidth, r.mHeight);
                    }
                }
                aLayer.mImage = aPadded;
            }
        }
    }
}
