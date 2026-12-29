#if PEGGLE_CONSOLE
using System;

namespace Sexy
{
    public partial class ThunderButton
    {
        /// <summary>
        /// The label's outline colour (0xRRGGBB), -1 for the font's own. The PS3's ThunderButton style 0x14 (+0x174,
        /// draw 0x404004 -> 0x2a1688) tints the font's OUTLINE layer with +0x178 and its MAIN layer with +0x188 while
        /// it draws, then puts them back: the title screen's "Press Start" plate (0x375f84) outlines in 0x3fa907.
        /// </summary>
        internal int mConsoleOutlineColor = -1;

        /// <summary>
        /// Port addition: the outline while the plate shows its normal (unlit) image, -1 for mConsoleOutlineColor
        /// always. The PS3's Press Start plate is always lit (green); here it is yellow until hovered or selected, so
        /// it is outlined in dark yellow then, blending to the lit colour as the lit image fades in.
        /// </summary>
        internal int mConsoleOutlineNormalColor = -1;

        private bool mConsoleTinting;

        /// <summary>Draws with the font's outline layers tinted mConsoleOutlineColor. False when there's nothing to tint.</summary>
        private bool DrawConsoleOutlined(Graphics g)
        {
            if (mConsoleOutlineColor < 0 || mConsoleTinting || mFont is not ImageFont aFont || aFont.mFontData == null)
            {
                return false;
            }
            Microsoft.Xna.Framework.Color aTint = SexyUtil.MakeColor(mConsoleOutlineColor);
            if (mConsoleOutlineNormalColor >= 0)
            {
                // How lit the plate is, as Draw/ButtonWidget decide it: the selection lights it fully, else its fade.
                bool aHighlighted = MenuNav.IsHighlighted(this) || MenuNav.IsPressing(this);
                bool aLit = aHighlighted || (!MenuNav.Active && mIsOver) || mIsDown;
                double anAlpha = aHighlighted ? 1.0 : mOverAlpha;
                float aT = (float)Math.Clamp(anAlpha > 0.0 ? anAlpha : aLit ? 1.0 : 0.0, 0.0, 1.0);
                aTint = Microsoft.Xna.Framework.Color.Lerp(SexyUtil.MakeColor(mConsoleOutlineNormalColor), aTint, aT);
            }
            System.Collections.Generic.List<(FontLayer, Microsoft.Xna.Framework.Color)> aSaved = new();
            foreach (FontLayer aLayer in aFont.mFontData.mFontLayerList)
            {
                if (aLayer.mLayerName.StartsWith("outline", StringComparison.OrdinalIgnoreCase))
                {
                    aSaved.Add((aLayer, aLayer.mColorMult));
                    aLayer.mColorMult = aTint;
                }
            }
            mConsoleTinting = true;
            try
            {
                Draw(g);
            }
            finally
            {
                mConsoleTinting = false;
                foreach ((FontLayer aLayer, Microsoft.Xna.Framework.Color aColor) in aSaved)
                {
                    aLayer.mColorMult = aColor;
                }
            }
            return true;
        }

        protected override void DrawButtonBox(Graphics g, TRect theSource, TRect theDestination, Image theImage)
        {
            BigMenuButton.DrawStretchedBox(g, theSource, theDestination, theImage);
        }

        /// <summary>
        /// Shared screens still size ordinary dialog buttons with their mobile layouts. The PC
        /// button3 cel is only 34px tall: tiling its middle into a taller destination repeats its
        /// gradient. Use the console's large dialog art for those buttons. The DrawButtonBox
        /// override stretches every other button's own art and preserves the shared state effects.
        /// </summary>
        private bool DrawConsoleDialogButton(Graphics g)
        {
            if (mComponentImage == null || mComponentImage != Res.IMAGE_DLG_BUTTON3) return false;
            if (mHeight <= mComponentImage.mHeight / 3 + 2) return false;
            if (mBtnNoDraw || mWidth <= 0 || mHeight <= 0) return true;
            Image aSheet = ConsoleRes.GetImage("IMAGE_INT_BIGDLGBUTTON");
            if (aSheet == null) return false;
            int aRowHeight = aSheet.mHeight / 3;
            bool aFocused = MenuNav.IsPressing(this) || IsButtonDown();
            bool anOver = (!MenuNav.Active && mIsOver) || MenuNav.IsHighlighted(this);
            int aRow = aFocused ? 2 : anOver ? 1 : 0;
            int anAlpha = (int)(255 * Math.Clamp(mFadeAlpha, 0, 1) * (mDisabled ? 0.5f : 1));
            g.PushState();
            g.SetColorizeImages(true);
            g.SetColor(SexyUtil.MakeColor(0xffffff, anAlpha));
            BigMenuButton.DrawStretchedBox(g, new TRect(0, aRow * aRowHeight, aSheet.mWidth, aRowHeight),
                new TRect(0, 0, mWidth, mHeight), aSheet);
            if (!string.IsNullOrEmpty(mLabel))
            {
                Font aFont = mHeight >= 45 ? Res.FONT_OVERLOAD24OUTLINE : Res.FONT_OVERLOAD16OUTLINE;
                if (aFont != null)
                {
                    int aWidth = aFont.StringWidth(mLabel);
                    float aScale = aWidth > mWidth - 24 ? Math.Max(0, mWidth - 24) / (float)Math.Max(1, aWidth) : 1;
                    if (aScale > 0)
                    {
                        int aY = ConsoleTextLayout.CenteredBaseline(aFont, mHeight);
                        BigMenuButton.PushScale(g, aScale, 1, mWidth / 2, mHeight / 2);
                        BigMenuButton.DrawGradientString(g, aFont, mLabel, (mWidth - aWidth) / 2 + mTextOffsetX, aY + mTextOffsetY,
                            anOver || aFocused ? 0xe75b26 : 0xc23428, anOver || aFocused ? 0xffffff : 0xfff6aa, anAlpha);
                        Graphics.PopTransform();
                    }
                }
            }
            g.PopState();
            return true;
        }
    }
}
#endif
