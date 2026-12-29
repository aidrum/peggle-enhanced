using static Sexy.Layout;

namespace Sexy
{
    /// <summary>
    /// ScrollWidget with Peggle's scroll indicator and tinted top/bottom fade shadows
    /// (Sexy::ThunderScrollWidget).
    /// </summary>
    public class ThunderScrollWidget : ScrollWidget
    {
        public int mShadowColor;                                  // 0x13c

        public bool mDrawTopShadow;                               // 0x140

        public bool mDrawBottomShadow;                            // 0x141

        public ThunderScrollWidget()
        {
            mShadowColor = 0x100840;
            mDrawTopShadow = true;
            mDrawBottomShadow = true;
            EnableIndicators(Res.IMAGE_DLG_SCROLL_INDICATOR);
        }

        public override void Draw(Graphics g)
        {
            base.Draw(g);
            DeferOverlay(0);
        }

        public override void DrawOverlay(Graphics g)
        {
#if PEGGLE_CONSOLE
            // Deferred overlays start at this widget's local position in the manager,
            // rather than at the nested viewport's absolute position. Put both the
            // clip and the shadows in the same space before drawing either edge.
            TPoint position = GetAbsPos();
            g.PushState();
            g.Translate(position.mX - mX, position.mY - mY);
            g.SetClipRect(0, 0, mWidth, mHeight);
            g.SetColorizeImages(true);
            g.SetColor(SexyUtil.MakeColor(mShadowColor));
            Image topShadow = Res.IMAGE_DLG_SCROLLSHADOW_TOP;
            Image bottomShadow = Res.IMAGE_DLG_SCROLLSHADOW_BOTTOM;
            if (mDrawTopShadow && topShadow != null)
                g.DrawImage(topShadow, 0, -THUNDER_SCROLL_WIDGET_CORNER_ALPHA_OFFSET_Y, mWidth, topShadow.mHeight);
            if (mDrawBottomShadow && bottomShadow != null)
                g.DrawImage(bottomShadow, 0, THUNDER_SCROLL_WIDGET_CORNER_ALPHA_OFFSET_Y + mHeight - bottomShadow.mHeight,
                    mWidth, bottomShadow.mHeight);
            g.PopState();
            return;
#else
            TRect oldClip = g.GetClipRect();
            g.SetClipRect(0, 0, mWidth, mHeight);
            g.SetColorizeImages(true);
            g.SetColor(SexyUtil.MakeColor(mShadowColor));
            WidgetContainer parent = mParent;
            Image top = Res.IMAGE_DLG_SCROLLSHADOW_TOP;
            if (mDrawTopShadow)
            {
                g.DrawImage(top, parent.mX, parent.mY - THUNDER_SCROLL_WIDGET_CORNER_ALPHA_OFFSET_Y, mWidth, top.mHeight);
            }
            if (mDrawBottomShadow)
            {
                Image bottom = Res.IMAGE_DLG_SCROLLSHADOW_BOTTOM;
                // The original sizes the bottom shadow by the top image's height.
                g.DrawImage(bottom, parent.mX, THUNDER_SCROLL_WIDGET_CORNER_ALPHA_OFFSET_Y + parent.mY + mHeight - bottom.mHeight,
                    mWidth, top.mHeight);
            }
            g.SetColorizeImages(false);
            g.SetClipRect(oldClip);
#endif
        }
    }
}
