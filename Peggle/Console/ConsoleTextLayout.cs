#if PEGGLE_CONSOLE
using System;

namespace Sexy
{
    internal static class ConsoleTextLayout
    {
        // ImageFont metrics describe line spacing. The console fonts also shift their
        // glyph layers upwards, so centre the visible capital height for control labels.
        internal static int CenteredBaseline(Font font, int height)
        {
            if (font is ImageFont image)
            {
                image.StringWidth("H"); // Materialise the active font layers.
                int top = int.MaxValue, bottom = int.MinValue;
                foreach (var active in image.mActiveLayerList)
                {
                    var layer = active.mBaseFontLayer;
                    if (!layer.GetCharData('H', out CharData glyph) || glyph.mImageRect.mHeight == 0) continue;
                    double scale = image.mScale * (layer.mPointSize == 0 ? 1 : (double)image.mPointSize / layer.mPointSize);
                    int y = -(int)Math.Floor((layer.mAscent - layer.mOffset.mY - glyph.mOffset.mY) * scale);
                    top = Math.Min(top, y);
                    bottom = Math.Max(bottom, y + (int)Math.Ceiling(glyph.mImageRect.mHeight * scale));
                }
                if (top != int.MaxValue) return (height - (bottom - top)) / 2 - top;
            }
            return font.GetAscent() + (height - font.GetHeight()) / 2;
        }
    }
}
#endif
