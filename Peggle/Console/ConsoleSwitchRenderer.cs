#if PEGGLE_CONSOLE
using System;

namespace Sexy
{
    internal static class ConsoleSwitchRenderer
    {
        internal static void Draw(Graphics g, int width, int height, string label, bool value, bool over, bool focused, float fade,
            float hover = 0, float clock = 0)
        {
            g.PushState();
            int alpha = (int)(255 * fade);
            g.SetColorizeImages(true);
            g.SetColor(SexyUtil.MakeColor(0xffffff, alpha));
            Image plate = ConsoleRes.GetImage("IMAGE_INT_BIGDLGBUTTON");
            int row = focused ? 2 : over ? 1 : 0;
            int size = Math.Min(50, height);
            int plateLeft = size + 10;
            if (plate != null)
            {
                int rowHeight = plate.mHeight / 3;
                BigMenuButton.DrawStretchedBox(g, new TRect(0, row * rowHeight, plate.mWidth, rowHeight),
                    new TRect(plateLeft, 0, width - plateLeft, height), plate);
            }
            Image box = ConsoleRes.GetImage("IMAGE_INT_BGCHECKBOX");
            if (box != null)
                g.DrawImage(box, new TRect(0, (height - size) / 2, size, size),
                    new TRect(0, value ? box.mHeight / 2 : 0, box.mWidth, box.mHeight / 2));
            Image glow = ConsoleRes.GetImage("IMAGE_INT_BIGDLGGLOW");
            if (glow != null && hover > 0)
            {
                int padX = (glow.mWidth - 90) / 2;
                int padY = (glow.mHeight - height) / 2;
                float pulse = hover * fade * (float)(Math.Sin(clock * 0.1f) * 0.2f + 0.8f);
                g.SetDrawMode(Graphics.DrawMode.DRAWMODE_ADDITIVE);
                g.SetColor(SexyUtil.MakeColor(focused ? 0xfaf60f : 0xf99122, (int)(pulse * 255)));
                BigMenuButton.DrawStretchedBox(g, new TRect(plateLeft - padX, -padY, width - plateLeft + padX * 2, height + padY * 2), glow);
                g.SetDrawMode(Graphics.DrawMode.DRAWMODE_NORMAL);
            }
            Font font = height >= 40 ? Res.FONT_OVERLOAD24OUTLINE : Res.FONT_OVERLOAD16OUTLINE;
            int textLeft = plateLeft + 15;
            int available = Math.Max(1, width - textLeft - 15);
            float scale = Math.Min(1, available / (float)Math.Max(1, font.StringWidth(label)));
            int y = ConsoleTextLayout.CenteredBaseline(font, height);
            BigMenuButton.PushScale(g, scale, scale, textLeft, height / 2);
            BigMenuButton.DrawGradientString(g, font, label, textLeft, y,
                focused || over ? 0xe75b26 : 0xc23428, focused || over ? 0xffffff : 0xfff6aa, alpha);
            Graphics.PopTransform();
            g.PopState();
        }
    }
}
#endif
