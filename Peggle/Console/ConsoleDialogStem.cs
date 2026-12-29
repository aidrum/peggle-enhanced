#if PEGGLE_CONSOLE
namespace Sexy
{
    internal static class ConsoleDialogStem
    {
        // PS3 ThunderDialog draw 0x405140, relative to the panel's top edge.
        internal static void Draw(Graphics g, int width, int absoluteTop, int step = 35, int alpha = 255)
        {
            Image connector = ConsoleRes.GetImage("IMAGE_DLG_CONNECTOR");
            Image segment = ConsoleRes.GetImage("IMAGE_DLG_SEGMENT");
            if (connector == null || segment == null) return;
            g.PushState();
            g.ClearClipRect();
            g.SetColorizeImages(true);
            g.SetColor(SexyUtil.MakeColor(0xffffff, alpha));
            int y = -connector.mHeight - 24;
            while (absoluteTop + y + segment.mHeight > -100)
            {
                g.DrawImage(segment, (width - segment.mWidth) / 2, y);
                y -= step;
            }
            g.DrawImage(connector, (width - connector.mWidth) / 2, -connector.mHeight + 6);
            g.PopState();
        }
    }
}
#endif
