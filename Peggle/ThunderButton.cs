using Microsoft.Xna.Framework;
using static Sexy.Layout;

namespace Sexy
{
    /// <summary>
    /// Peggle's standard button (Sexy::ThunderButton): a DialogButton with a layered FONT_BUTTON
    /// colour set, click sound, blinking/pulsing highlight, fade alpha, and an optional caption
    /// drawn over the coloured main-menu buttons.
    /// </summary>
    public partial class ThunderButton : DialogButton
    {
        public int mClickSound;                                   // 0x10c

        public int mUnk110;                                       // 0x110

        public int mUnk118;                                       // 0x118

        public bool mDraw;                                        // 0x11c

        public int mBlinkCount;                                   // 0x120

        public bool mTouchCancelled;                              // 0x124

        public bool mPulseBlink;                                  // 0x125

        public int mBlinkPeriod;                                  // 0x128

        public int mOverlayIndex;                                 // 0x12c

        public bool mUnk130;                                      // 0x130

        public bool mHighlightOnDown;                             // 0x131

        public int mFontColor;                                    // 0x134

        public string mOverlayText = "";                          // 0x138

        public bool mHasOverlay;                                  // 0x13c

        public float mFadeAlpha;                                  // 0x140

        public ThunderButton(Image theImage, int theId, ButtonListener theListener) : base(theImage, theId, theListener)
        {
            mHasOverlay = false;
            if (theImage == Res.IMAGE_BUTTON_ORANGE && theImage != null)
            {
                mOverlayIndex = BUTTON_ORANGE_INDEX;
                mHasOverlay = true;
            }
            else if (theImage == Res.IMAGE_MM_NIGHTS_BUTTON_PURPLE && theImage != null)
            {
                mOverlayIndex = BUTTON_PURPLE_INDEX;
                mHasOverlay = true;
            }
            else if (theImage == Res.IMAGE_MM_BUTTON_BLUE && theImage != null)
            {
                mOverlayIndex = BUTTON_BLUE_INDEX;
                mHasOverlay = true;
            }
            mUnk118 = -1000;
            mClickSound = -1;
            mUnk110 = -1;
            mDraw = true;
            mOverAlphaSpeed = 0.08;
            mOverAlphaFadeInSpeed = 0.2;
            mFontColor = ButtonFontColor.NONE;
            mTouchCancelled = false;
            mBlinkCount = 0;
            mPulseBlink = true;
            mBlinkPeriod = 120;
            mUnk130 = false;
            mHighlightOnDown = false;
            mFadeAlpha = 1.0f;
            mTranslateY = 0;
            mTranslateX = 0;
        }

        public void SetDraw(bool theDraw)
        {
            mDraw = theDraw;
        }

        public void SetFadeAlpha(float theAlpha)
        {
            mFadeAlpha = theAlpha;
        }

        public void SetClickSound(int theSound)
        {
            mClickSound = theSound;
        }

        public void Blink(int theCount, bool startOn)
        {
            mBlinkCount = theCount * mBlinkPeriod - 1;
            if (!startOn)
            {
                mBlinkCount += mBlinkPeriod / 2;
            }
        }

        public void StopBlink()
        {
            mBlinkCount = 0;
        }

        public override bool IsPointVisible(int x, int y)
        {
            return true;
        }

        /// <summary>
        /// Port addition (menu navigation): not while faded out. A button that isn't drawn (SetDraw(false)) is a click
        /// area over art its owner draws (the character portraits, the replay controls), so it can still be selected.
        /// </summary>
        public override bool IsNavigable()
        {
            return base.IsNavigable() && (!mDraw || mFadeAlpha > 0.5f);
        }

        /// <summary>Port addition (menu navigation): the selected button glows (Draw); an undrawn one gets MenuNav's frame.</summary>
        public override bool DrawsNavHighlight => mDraw || mNavNoHighlight;

        /// <summary>Port addition (menu navigation): no highlight at all when selected (its owner shows the selection).</summary>
        public bool mNavNoHighlight;

        public override void MouseEnter()
        {
#if PEGGLE_CONSOLE
            if (mDraw) ConsoleUISounds.Select(this, this is BigMenuButton big && !big.mDialogStyle,
                this is BigMenuButton menu && !menu.mDialogStyle ? menu.mSelectionPitch : null, !MenuNav.Active);
#endif
        }

        public override void MouseDown(int x, int y, int theClickCount)
        {
            if (mClickSound >= 0)
            {
                GlobalStaticVars.gSexyAppBase.PlaySample(mClickSound);
            }
            base.MouseDown(x, y, theClickCount);
        }

        public override void MouseUp(int x, int y, int theClickCount)
        {
            mTouchCancelled = theClickCount < 0;
            base.MouseUp(x, y, theClickCount);
        }

        public override void Update()
        {
            base.Update();
#if PEGGLE_CONSOLE
            if (MenuNav.IsHighlighted(this) && mDraw)
                ConsoleUISounds.Select(this, this is BigMenuButton big && !big.mDialogStyle,
                    this is BigMenuButton menu && !menu.mDialogStyle ? menu.mSelectionPitch : null);
#endif
            if (mBlinkCount != 0)
            {
                mBlinkCount--;
                MarkDirty();
            }
        }

        /// <summary>
        /// Port addition (mouse hover). The iOS buttons have no hover look: the over cel is the normal
        /// cel, and mOverAlpha's fade-in (enter) and fade-out (leave) drew that translucent art twice, so
        /// the button flashed brighter for a moment and went back to normal. With a mouse the button now
        /// shows its lit cel (the down cel, as the blink pulse does) and stays lit while hovered, as on
        /// PC; that's only the big blue/purple/orange buttons, whose down cel is that lit look. Other
        /// buttons, and touch, just get no fade over the normal cel.
        /// </summary>
        public override void Draw(Graphics g)
        {
            if (!mDraw)
            {
                return;
            }
#if PEGGLE_CONSOLE
            if (DrawConsoleOutlined(g) || DrawConsoleDialogButton(g))
            {
                return;
            }
#endif
            TRect anOverRect = mOverRect;
            double anOverAlpha = mOverAlpha;
#if PEGGLE_CONSOLE
            bool oldOver = mIsOver, oldDown = mIsDown;
            int oldTextY = mTextOffsetY;
            if (MenuNav.Active) mIsOver = false;
            mIsOver |= MenuNav.IsHighlighted(this) || MenuNav.IsPressing(this);
            mIsDown |= MenuNav.IsPressing(this);
            if (MenuNav.IsHighlighted(this)) mOverAlpha = 1;
            if (mFont != null)
                mTextOffsetY += ConsoleTextLayout.CenteredBaseline(mFont, mHeight)
                    - (mHeight + mFont.GetAscent() - mFont.GetAscentPadding() - mFont.GetAscent() / 6 - 1) / 2;
#endif
            if (mOverRect.Equals(mNormalRect))
            {
                if (mHasOverlay && !Main.IsMobile && !mDownRect.Equals(mNormalRect) && mDownRect.mWidth > 0 && mDownRect.mHeight > 0)
                {
                    mOverRect = mDownRect;
                }
                else
                {
                    mOverAlpha = 0.0;
                }
            }
            try
            {
                DrawThunder(g);
            }
            finally
            {
                mOverRect = anOverRect;
                mOverAlpha = anOverAlpha;
#if PEGGLE_CONSOLE
                mIsOver = oldOver;
                mIsDown = oldDown;
                mTextOffsetY = oldTextY;
#endif
            }
        }

        private void DrawThunder(Graphics g)
        {
            g.SetColorizeImages(true);
            g.SetColor(new Color(255, 255, 255, (int)(mFadeAlpha * 255.0f)));
            if (mFontColor != ButtonFontColor.NONE)
            {
                if (mIsDown && mIsOver)
                {
                    SexyUtil.SetButtonFontColor(mFontColor + 2, mFadeAlpha);
                }
                else if (!mIsOver && !mIsDown)
                {
                    SexyUtil.SetButtonFontColor(mFontColor, mFadeAlpha);
                }
                else
                {
                    SexyUtil.SetButtonFontColor(mFontColor + 1, mFadeAlpha);
                }
            }
            if (mBlinkCount == 0 || (!mPulseBlink && mBlinkCount / (mBlinkPeriod / 2) % 2 == 0) || mIsDown || mIsOver)
            {
                base.Draw(g);
                if (mHighlightOnDown && mIsDown && mIsOver)
                {
                    g.SetDrawMode(Graphics.DrawMode.DRAWMODE_ADDITIVE);
                    g.SetColorizeImages(true);
                    g.SetColor(SexyUtil.MakeColor(0x404040, (int)(mFadeAlpha * 255.0f)));
                    base.Draw(g);
                    g.SetDrawMode(Graphics.DrawMode.DRAWMODE_NORMAL);
                    g.SetColorizeImages(false);
                }
            }
            else
            {
                bool wasOver = mIsOver;
                double overAlpha = mOverAlpha;
                if (!mPulseBlink)
                {
                    mIsOver = true;
                    mOverAlpha = 0.0;
                    base.Draw(g);
                }
                else
                {
                    int hold = 30;
                    int cycle = mBlinkPeriod + hold;
                    int half = mBlinkPeriod / 2;
                    int t = mBlinkCount % cycle;
                    if (t < half)
                    {
                        mOverAlpha = t / (float)half;
                    }
                    else if (t < half + hold)
                    {
                        mOverAlpha = 1.0;
                    }
                    else
                    {
                        mOverAlpha = (cycle - t) / (float)half;
                    }
                    mOverAlpha *= mOverAlpha;
                    mOverAlpha *= 0.699999988079071;
                    mOverAlpha *= mFadeAlpha;
                    mIsOver = false;
                    TRect down = mDownRect;
                    mDownRect = mOverRect;
                    mOverRect = down;
                    base.Draw(g);
                    down = mDownRect;
                    mDownRect = mOverRect;
                    mOverRect = down;
                }
                mIsOver = wasOver;
                mOverAlpha = overAlpha;
            }
#if !PEGGLE_CONSOLE
            // Port addition (menu navigation): the selected button is drawn again, added on, pulsing.
            if (MenuNav.IsHighlighted(this) && !(mIsDown && mIsOver))
            {
                int aGlow = (int)((0x38 + 0x48 * MenuNav.Pulse) * mFadeAlpha);
                g.SetDrawMode(Graphics.DrawMode.DRAWMODE_ADDITIVE);
                g.SetColorizeImages(true);
                g.SetColor(SexyUtil.MakeColor((aGlow << 16) | (aGlow << 8) | aGlow, (int)(mFadeAlpha * 255.0f)));
                // Only the button art glows; the label (the orange pill buttons) stays readable.
                string aLabel = mLabel;
                mLabel = "";
                base.Draw(g);
                mLabel = aLabel;
                g.SetDrawMode(Graphics.DrawMode.DRAWMODE_NORMAL);
                g.SetColorizeImages(true);
                g.SetColor(new Color(255, 255, 255, (int)(mFadeAlpha * 255.0f)));
            }
#endif
            if (mHasOverlay && mFadeAlpha == 1.0f)
            {
                g.SetScale(0.8f, 0.8f, mWidth / 2, mHeight / 2);
                g.SetColorizeImages(true);
                if (mOverlayIndex == BUTTON_ORANGE_INDEX)
                {
                    g.SetFont(Res.FONT_OVERLOAD24GRAD_ORANGE);
                    g.SetColor(SexyUtil.MakeColor(0xfef5b8));
                }
                else if (mOverlayIndex == BUTTON_PURPLE_INDEX)
                {
                    g.SetFont(Res.FONT_OVERLOAD24GRAD_PURPLE);
                    g.SetColor(SexyUtil.MakeColor(0xffddf6));
                }
                else if (mOverlayIndex == BUTTON_BLUE_INDEX)
                {
                    g.SetFont(Res.FONT_OVERLOAD24GRAD_BLUE);
                    g.SetColor(SexyUtil.MakeColor(0x01e8ff));
                }
                else
                {
                    g.SetColorizeImages(false);
                    return;
                }
                int x = (mWidth - g.GetFont().StringWidth(mOverlayText)) / 2;
                int y = (g.GetFont().GetCenteredHeight() + mHeight) / 2;
                if (mOverlayText.Length < 13)
                {
                    g.DrawString(mOverlayText, x, THUNDER_BUTTON_SINGLE_LINE_TEXT_OFFSET_Y + y);
                }
                else
                {
#if PEGGLE_IPHONE
                    WriteWordWrapped(g, new TRect(0, THUNDER_BUTTON_MULTI_LINE_TEXT_OFFSET_Y, (int)(mWidth * 1.1), mHeight), mOverlayText, -1, 0);
#else
                    WriteWordWrapped(g, new TRect(0, THUNDER_BUTTON_MULTI_LINE_TEXT_OFFSET_Y, mWidth, mHeight), mOverlayText, -1, 0);
#endif
                }
                g.SetScale(1.0f);
            }
            g.SetColorizeImages(false);
        }
    }

    /// <summary>A button that draws a single image tinted by its state (Sexy::SimpleButton).</summary>
    public class SimpleButton : ButtonWidget
    {
        public Image mImage;                                      // 0xf8

        public int mNormalColor;                                  // 0xfc

        public int mOverColor;                                    // 0x100

        public int mDownColor;                                    // 0x104

        public SimpleButton(Image theImage, int theId, ButtonListener theListener) : base(theId, theListener)
        {
            mDoFinger = true;
            mImage = theImage;
            mOverColor = 0x88ff88;
            mDownColor = 0x88ff88;
            mNormalColor = 0xffff00;
        }

        public override void Draw(Graphics g)
        {
            int x = (mWidth - mImage.mWidth) / 2;
            int y = (mHeight - mImage.mHeight) / 2;
            if (mIsDown && mIsOver)
            {
                g.SetColor(SexyUtil.MakeColor(mDownColor));
                x++;
                y++;
            }
            else if (mIsOver)
            {
                g.SetColor(SexyUtil.MakeColor(mOverColor));
            }
            else
            {
                g.SetColor(SexyUtil.MakeColor(mNormalColor));
            }
            g.SetColorizeImages(true);
            g.DrawImage(mImage, x, y);
            g.SetColorizeImages(false);
        }

        public override void MouseDown(int x, int y, int theClickCount)
        {
            base.MouseDown(x, y, theClickCount);
            GlobalStaticVars.gSexyAppBase.PlaySample(Res.SOUND_BUTTON1);
            MarkDirty();
        }

        public override void MouseUp(int x, int y, int theBtnNum, int theClickCount)
        {
            base.MouseUp(x, y, theBtnNum, theClickCount);
            MarkDirty();
        }

        public override void MouseEnter()
        {
            base.MouseEnter();
            MarkDirty();
        }

        public override void MouseLeave()
        {
            base.MouseLeave();
            MarkDirty();
        }
    }

    /// <summary>Peggle's checkbox / radio button with a FONT_BUTTON caption (Sexy::ThunderCheckbox).</summary>
    public class ThunderCheckbox : Checkbox
    {
#if PEGGLE_CONSOLE
        internal bool mConsoleSwitch;
        private float mConsoleHover, mConsoleClock;
#endif
        public Font mFont;                                        // 0xdc

        public string mLabel = "";                                // 0xe0

        public int mClickSound;                                   // 0xe4

        public bool mIsRadio;                                     // 0xe8

        public int mTextOffsetX;                                  // 0xec

        public int mTextOffsetY;                                  // 0xf0

        public int mStyle;                                        // 0xf4

        public TRect mOverUncheckedRect = default(TRect);         // 0xf8

        public TRect mOverCheckedRect = default(TRect);           // 0x108

        public double mOverAlpha;                                 // 0x118

        public double mOverAlphaSpeed;                            // 0x120

        public double mOverAlphaFadeInSpeed;                      // 0x128

        public float mFadeAlpha;                                  // 0x130

        /// <summary>
        /// Port addition: drawn (box and caption) at this scale, so a small checkbox keeps the art's proportions:
        /// the art is laid out for the widget's size divided by it. Its touch area is the widget's own rect.
        /// </summary>
        public float mDrawScale = 1;

        public ThunderCheckbox(Image theUncheckedImage, Image theCheckedImage, int theId, CheckboxListener theListener)
            : base(theUncheckedImage, theCheckedImage, theId, theListener)
        {
            mClickSound = -1;
            mIsRadio = false;
            mFont = Res.FONT_BUTTON;
            mTextOffsetY = 0;
            mTextOffsetX = 0;
            mOverAlpha = 0.0;
            mOverAlphaSpeed = 0.08;
            mOverAlphaFadeInSpeed = 0.2;
            mStyle = 0;
            mFadeAlpha = 1.0f;
        }

        public void SetFadeAlpha(float theAlpha)
        {
            mFadeAlpha = theAlpha;
            MarkDirty();
        }

        public void SetClickSound(int theSound)
        {
            mClickSound = theSound;
        }

        /// <summary>Port addition (menu navigation): the selected toggle glows (DrawScaled).</summary>
        public override bool DrawsNavHighlight => true;

        public override void Draw(Graphics g)
        {
#if PEGGLE_CONSOLE
            if (mConsoleSwitch)
            {
                ConsoleSwitchRenderer.Draw(g, mWidth, mHeight, mLabel, mChecked,
                    (!MenuNav.Active && mIsOver) || MenuNav.IsHighlighted(this), (mIsDown && mIsOver) || MenuNav.IsPressing(this), mFadeAlpha,
                    mConsoleHover, mConsoleClock);
                return;
            }
#endif
            if (mDrawScale == 1)
            {
                DrawScaled(g, mWidth, mHeight);
                return;
            }
            // Port: shrunk about the widget's corner (its translation), as the board's zoom scales its drawing.
            XnaTransform2D aTrans = new XnaTransform2D();
            aTrans.Translate(-g.mTransX, -g.mTransY);
            aTrans.Scale(mDrawScale, mDrawScale);
            aTrans.Translate(g.mTransX, g.mTransY);
            Graphics.PushTransform(ref aTrans, true);
            // The clip rect is scaled along with the drawing, so it's widened to match (about the same corner).
            TRect anOldClip = g.mClipRect;
            g.mClipRect = new TRect(anOldClip.mX, anOldClip.mY, (int)System.Math.Ceiling(anOldClip.mWidth / mDrawScale),
                (int)System.Math.Ceiling(anOldClip.mHeight / mDrawScale));
            DrawScaled(g, (int)System.Math.Round(mWidth / mDrawScale), (int)System.Math.Round(mHeight / mDrawScale));
            g.mClipRect = anOldClip;
            Graphics.PopTransform();
        }

        private void DrawScaled(Graphics g, int mWidth, int mHeight)
        {
#if PEGGLE_CONSOLE
            bool oldOver = mIsOver;
            double oldAlpha = mOverAlpha;
            if (MenuNav.Active) { mIsOver = MenuNav.IsHighlighted(this); mOverAlpha = mIsOver ? 1 : 0; }
#endif
            TRect dest = new TRect(0, 0, mWidth, mHeight);
            if (mStyle == 1)
            {
                if (mChecked || (mIsDown && mIsOver))
                {
                    SexyUtil.SetButtonFontColor(0x10, mFadeAlpha);
                }
                else if (!mIsOver && !mIsDown)
                {
                    SexyUtil.SetButtonFontColor(0xd, mFadeAlpha);
                }
                else
                {
                    SexyUtil.SetButtonFontColor(0xf, mFadeAlpha);
                }
            }
            else if (mIsOver)
            {
                SexyUtil.SetButtonFontColor(0xe, mFadeAlpha);
            }
            else
            {
                SexyUtil.SetButtonFontColor(0xd, mFadeAlpha);
            }
            TRect normal = mChecked ? mCheckedRect : mUncheckedRect;
            TRect over = mChecked ? mOverCheckedRect : mOverUncheckedRect;
            g.SetColorizeImages(true);
            g.SetColor(new Color(255, 255, 255, (int)(mFadeAlpha * 255.0f)));
            if (mOverAlpha <= 0.0 || over.mHeight < 1)
            {
                if (mIsOver && over.mHeight >= 1)
                {
                    DrawCheckboxBox(g, over, dest, mUncheckedImage);
                }
                else
                {
                    DrawCheckboxBox(g, normal, dest, mUncheckedImage);
                }
            }
            else
            {
                if (mOverAlpha < 1.0)
                {
                    DrawCheckboxBox(g, normal, dest, mUncheckedImage);
                }
                g.SetColor(new Color(255, 255, 255, (int)(mOverAlpha * 255.0 * mFadeAlpha)));
                DrawCheckboxBox(g, over, dest, mUncheckedImage);
            }
            // Port addition (menu navigation): the selected toggle glows like the buttons; its label stays as it is.
#if !PEGGLE_CONSOLE
            if (MenuNav.IsHighlighted(this))
            {
                int aGlow = (int)((0x38 + 0x48 * MenuNav.Pulse) * mFadeAlpha);
                g.SetDrawMode(Graphics.DrawMode.DRAWMODE_ADDITIVE);
                g.SetColor(SexyUtil.MakeColor((aGlow << 16) | (aGlow << 8) | aGlow, (int)(mFadeAlpha * 255.0f)));
                DrawCheckboxBox(g, mIsOver && over.mHeight >= 1 ? over : normal, dest, mUncheckedImage);
                g.SetDrawMode(Graphics.DrawMode.DRAWMODE_NORMAL);
            }
#endif
            g.SetColorizeImages(false);
            g.SetFont(mFont);
            int textWidth = g.GetFont().StringWidth(mLabel);
            int x = mStyle == 1 ? (mWidth - textWidth) / 2 + mTextOffsetX : THUNDER_BUTTON_POS_X + (mWidth - textWidth) / 2;
            int y = mFont.GetAscent() + (mHeight - mFont.GetHeight()) / 2 + mTextOffsetY;
#if PEGGLE_CONSOLE
            x = mStyle == 1 ? (mWidth - textWidth) / 2 + mTextOffsetX : 30 + (mWidth - 30 - textWidth) / 2 + mTextOffsetX;
            y = ConsoleTextLayout.CenteredBaseline(mFont, mHeight) + mTextOffsetY;
#endif
            g.SetColor(SexyUtil.MakeColor(0xffffff));
            g.DrawString(mLabel, x, y);
#if PEGGLE_CONSOLE
            mIsOver = oldOver;
            mOverAlpha = oldAlpha;
#endif
        }

        private static void DrawCheckboxBox(Graphics g, TRect theSource, TRect theDestination, Image theImage)
        {
#if PEGGLE_CONSOLE
            BigMenuButton.DrawStretchedBox(g, theSource, theDestination, theImage);
#else
            g.DrawImageBox(theSource, theDestination, theImage);
#endif
        }

        public override void MouseEnter()
        {
            base.MouseEnter();
#if PEGGLE_CONSOLE
            ConsoleUISounds.Select(this, pointerEnter: !MenuNav.Active);
#endif
            if (mOverAlphaFadeInSpeed == 0.0 && mOverAlpha > 0.0)
            {
                mOverAlpha = 0.0;
            }
            MarkDirty();
        }

        public override void MouseLeave()
        {
            base.MouseLeave();
            if (mOverAlphaSpeed == 0.0 && mOverAlpha > 0.0)
            {
                mOverAlpha = 0.0;
            }
            else if (mOverAlphaSpeed > 0.0 && mOverAlpha == 0.0)
            {
                mOverAlpha = 1.0;
            }
            MarkDirty();
        }

        public override void MouseDown(int x, int y, int theClickCount)
        {
            if (!mIsRadio || !mChecked)
            {
                base.MouseDown(x, y, theClickCount);
            }
            if (mClickSound >= 0)
            {
                GlobalStaticVars.gSexyAppBase.PlaySample(mClickSound);
            }
        }

        public override void MouseUp(int x, int y, int theClickCount)
        {
            base.MouseUp(x, y, theClickCount);
            MarkDirty();
        }

        public override void Update()
        {
            base.Update();
#if PEGGLE_CONSOLE
            if (MenuNav.IsHighlighted(this)) ConsoleUISounds.Select(this);
            bool consoleOver = (!MenuNav.Active && mIsOver) || MenuNav.IsHighlighted(this);
            mConsoleHover = consoleOver ? System.Math.Min(1, mConsoleHover + 0.1f) : System.Math.Max(0, mConsoleHover - 0.05f);
            mConsoleClock += 0.3f;
#endif
            if (!mIsDown && !mIsOver && mOverAlpha > 0.0)
            {
                if (mOverAlphaSpeed > 0.0)
                {
                    mOverAlpha -= mOverAlphaSpeed;
                    if (mOverAlpha < 0.0)
                    {
                        mOverAlpha = 0.0;
                    }
                }
                else
                {
                    mOverAlpha = 0.0;
                }
                MarkDirty();
            }
            else if (mIsOver && mOverAlphaFadeInSpeed > 0.0 && mOverAlpha < 1.0)
            {
                mOverAlpha += mOverAlphaFadeInSpeed;
                if (mOverAlpha > 1.0)
                {
                    mOverAlpha = 1.0;
                }
                MarkDirty();
            }
        }
    }
}
