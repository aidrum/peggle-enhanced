#if PEGGLE_CONSOLE
using System;

namespace Sexy
{
    /// <summary>PS3 TitleBar::Draw (0x406284): clipped rail and end caps, green title plate and gloss.
    /// Coordinates are screen coordinates; the native callers set the rail limits separately from the plate.</summary>
    internal static class ConsoleTitleBar
    {
        internal static void Draw(Graphics theG, string title, int x, int left, int right, bool showPlate = true)
        {
            Image slider = ConsoleRes.GetImage("IMAGE_IP_TITLESLIDER");
            Image leftCap = ConsoleRes.GetImage("IMAGE_IP_TITLELC");
            Image rightCap = ConsoleRes.GetImage("IMAGE_IP_TITLERC");
            // Port (dynamic aspect): an unclipped copy, so a window wider than 16:9 shows the rail running on into
            // its side margins (the native limits were the 1280 screen; the rail tiles repeat out to the window).
            Graphics g = theG.Create();
            g.ClearClipRect();
            TRect aWindow = ConsoleAspect.GetWindowRect();
            int winLeft = Math.Min(0, aWindow.mX - g.mTransX);
            int winRight = Math.Max(1280, aWindow.mX + aWindow.mWidth - g.mTransX);
            g.PushState();
            g.SetColorizeImages(false);
            g.SetDrawMode(Graphics.DrawMode.DRAWMODE_NORMAL);
            g.PushState();
            int from = Math.Max(winLeft, left + 120), to = Math.Min(winRight, right - 120);
            if (slider != null && to > from)
            {
                g.ClipRect(from, 0, to - from, 100);
                int tileX = left + 50;
                int first = (int)Math.Floor((from - tileX) / (float)slider.mWidth);
                for (int i = first; tileX + slider.mWidth * i < to; i++) g.DrawImage(slider, tileX + slider.mWidth * i, 0);
            }
            g.PopState();
            g.PushState();
            from = Math.Max(winLeft, left); to = Math.Min(winRight, right);
            if (to > from)
            {
                g.ClipRect(from, 0, to - from, 100);
                if (leftCap != null) g.DrawImage(leftCap, left, -5);
                if (rightCap != null) g.DrawImage(rightCap, right - rightCap.mWidth, -5);
            }
            g.PopState();
            if (showPlate)
            {
                Image plate = ConsoleRes.GetImage("IMAGE_IP_TITLEBAR");
                if (plate != null)
                {
                    g.DrawImage(plate, x - 10, -5);
                    Font font = Res.FONT_OVERLOAD24OUTLINE;
                    title ??= "";
                    int width = font.StringWidth(title);
                    int center = x + plate.mWidth / 2 - 20;
                    int baseline = plate.mHeight - 85;
                    float scale = Math.Min(1, 240f / Math.Max(1, width));
                    BigMenuButton.PushScale(g, scale, scale, center, baseline);
                    BigMenuButton.DrawGradientString(g, font, title, center - width / 2, baseline, 0x034210, 0xabf929, 255);
                    Graphics.PopTransform();
                }
                Image gloss = ConsoleRes.GetImage("IMAGE_IP_TITLEGLOSS");
                if (gloss != null)
                {
                    g.SetDrawMode(Graphics.DrawMode.DRAWMODE_ADDITIVE);
                    g.SetColorizeImages(true);
                    g.SetColor(SexyUtil.MakeColor(0xffffff, 40));
                    g.DrawImage(gloss, x + 100, 54);
                }
            }
            g.PopState();
        }
    }
}
#endif
