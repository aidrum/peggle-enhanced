#if PEGGLE_CONSOLE
using System;
using Microsoft.Xna.Framework;

namespace Sexy
{
    /// <summary>
    /// Port addition (Console edition): the console's big pill menu button (BigMenuButton, ctor 0x2d9688, made by
    /// 0x2a30fc, update 0x2d2974, draw 0x2d7d9c). It is 320x60, drawn as a box of IMAGE_INT_BIGMENUBUTTON (normal,
    /// over and focused rows), labelled in FONT_OVERLOAD24OUTLINE with its outline and main layers coloured.
    /// It comes in by stages: it waits (1 - id * 0.3, +0.02 a frame), pulses in as a ball (+0.03), then grows to its
    /// width (+0.04) from a random spot. Hovering raises the glow (+0.1 / -0.05 a frame), which pulses with the
    /// button's clock (+0.3 a frame).
    /// Texture/glow and label passes use the console's X/Y squash matrix (0x2d3ea8).
    /// </summary>
    internal class BigMenuButton : ThunderButton
    {
        public const int WIDTH = 0x140;
        public const int HEIGHT = 0x3c;

        private const int STATE_WAIT = 0;
        private const int STATE_PULSE = 1;
        private const int STATE_GROW = 2;
        private const int STATE_DONE = 3;

        private int mState;
        private float mWait;
        private float mPulse;
        private float mGrow;
        /// <summary>Where across the width the button grows out from (0 left .. 1 right), random as on the console.</summary>
        private float mGrowAnchor;
        private float mHover;
        private float mClock;
        private float mBob;

        /// <summary>The tooltip key (button+0x2a8): the console shows it for the button the cursor or pad is on.</summary>
        public string mTipKey;

        /// <summary>A locked button: grey, with the padlock on its left.</summary>
        public bool mLocked;

        /// <summary>
        /// The dialog look (the "special" button, +0x34c): the orange IMAGE_INT_BIGDLGBUTTON and IMAGE_INT_BIGDLGGLOW
        /// (0x2a2948), an orange glow (yellow focused) and red-to-cream labels. These come in without the intro.
        /// </summary>
        public bool mDialogStyle;
        internal double mSelectionPitch;

        /// <summary>
        /// The fade (+0x2cc) a list multiplies in: the level select's rows fade at the list's ends as it scrolls.
        /// </summary>
        public float mFade = 1.0f;

        /// <summary>The box image (the level select's rows have their own, IMAGE_INT_LEVELSELECTBUTTON). A locked button's
        /// is the grey IMAGE_INT_LEVELSELECTBUTTON (BigMenuButton draw 0x2d7f00: +0x348 picks it over +0x13c).</summary>
        protected virtual string BoxImageId => mLocked ? "IMAGE_INT_LEVELSELECTBUTTON"
            : mDialogStyle ? "IMAGE_INT_BIGDLGBUTTON" : "IMAGE_INT_BIGMENUBUTTON";

        /// <summary>The box: the row of the image for the state (normal, over, focused), in the fade's alpha.</summary>
        protected virtual void DrawBox(Graphics g, Image theBox, TRect theRect, int theRow, int theAlpha)
        {
            if (theBox != null && mLocked)
            {
                // The grey pill isn't in states: its rows are the fill (the level select tints it) and the rim over it
                // (the third, the mask, would leave it see-through). Locked: the fill as it is, then the rim.
                int aPillH = theBox.mHeight / 3;
                DrawStretchedBox(g, new TRect(0, 0, theBox.mWidth, aPillH), theRect, theBox);
                DrawStretchedBox(g, new TRect(0, aPillH, theBox.mWidth, aPillH), theRect, theBox);
                return;
            }
            if (theBox != null)
            {
                int aRowH = theBox.mHeight / 3;
                DrawStretchedBox(g, new TRect(0, aRowH * theRow, theBox.mWidth, aRowH), theRect, theBox);
            }
        }

        /// <summary>The hover glow's colour, or (theFocusLayer) the focus glow's on top.</summary>
        protected virtual int GlowColor(bool theFocusLayer)
        {
            if (theFocusLayer)
            {
                return mLocked ? 0x575757 : mDialogStyle ? 0xf99122 : 0x57cc9b;
            }
            return mLocked ? (IsFocused ? 0x575757 : 0x5e5e5e)
                : mDialogStyle ? (IsFocused ? 0xfaf60f : 0xf99122)
                : IsFocused ? 0x57cc9b : 0x5ea7d1;
        }

        /// <summary>Draws what a subclass puts on the box (under the focus glow), in the box's squash; theBox is the box.</summary>
        protected virtual void DrawContents(Graphics g, TRect theBox, int theAlpha)
        {
        }

        /// <summary>A dialog button (0x2a2948): the orange look, already in.</summary>
        public static BigMenuButton MakeDialogButton(int theId, ButtonListener theListener, string theLabel)
        {
            BigMenuButton aButton = new BigMenuButton(theId, theListener, theLabel, 0);
            aButton.mDialogStyle = true;
            aButton.SetFont(Res.FONT_OVERLOAD24OUTLINE);
            aButton.mHeight = 0x32;
            aButton.Finish();
            return aButton;
        }

        public BigMenuButton(int theId, ButtonListener theListener, string theLabel, int theOrder) : base(null, theId, theListener)
        {
            mLabel = SexyAppBase.Loc(theLabel);
            SetClickSound(Res.SOUND_BUTTON1);
            mWidth = WIDTH;
            mHeight = HEIGHT;
            mSelectionPitch = theOrder * 2;
            // The glow ring (and the pulse ring and wobble) reach ~29 px past the pill; the console doesn't clip
            // them to the button, and clipped they showed as a lit rectangle.
            mClip = false;
            Restart(theOrder);
        }

        /// <summary>Starts the intro again (0x2d26a4): the factory passes the button's id, each waiting 0.2 longer.</summary>
        public void Restart(int theOrder)
        {
            mState = STATE_WAIT;
            mWait = 1.0f - theOrder * 0.2f;
            mPulse = 0;
            mGrow = 0;
            mGrowAnchor = Math.Abs(SexyUtil.Rand() % 1000) * 0.001f;
        }

        /// <summary>Skips the intro.</summary>
        public void Finish()
        {
            mState = STATE_DONE;
            mPulse = 1;
            mGrow = 1;
        }

        public bool IsShown => mState >= STATE_GROW;

        /// <summary>Sets the intro's delay (0x2d260c): it counts up from 1 - theWait to 1.</summary>
        public void SetWait(float theWait)
        {
            mWait = 1.0f - theWait;
        }

        // Mouse/touch holds use the console's selected cel, glow and label while the pointer stays inside.
        protected bool IsFocused => IsButtonDown() || MenuNav.IsPressing(this);
        protected bool IsHovered => (!MenuNav.Active && mIsOver && !mDisabled) || MenuNav.IsHighlighted(this);

        /// <summary>The focus flash's clock (+0x33c), 0 to 1 at 0.05 an update, restarted by a press.</summary>
        private float mFlash = 1.0f;

        private bool mWasOver;

        // The console's curves (0x2d38b8, 0x2d9688), Catmull-Rom splines over four segments (0x1f52a0).
        private static readonly float[] KNOT_START = { 0f, 0.25f, 0.5f, 0.75f };
        private static readonly float[] KNOT_END = { 0.25f, 0.5f, 0.75f, 1.01f };
        private static readonly float[] WIDTH_CURVE = { -0.5f, 0f, 0.1f, 0.75f, 0.5f, 1.005f, 1.0f, 0.5f };
        private static readonly float[] WOBBLE_CURVE = { 1f, 1f, 0.5f, 0f, 0f, 0f, 0f, 0f };
        private static readonly float[] WOBBLE_START = { 0f, 0.75f, 50f, 50f };
        private static readonly float[] WOBBLE_END = { 0.75f, 1.01f, 51f, 51f };
        private static readonly float[] FLASH_CURVE = { 0f, 0f, 2f, 2f, 0.3f, 0.3f, 0f, 0f };

        private static float Spline(float[] v, float[] theStart, float[] theEnd, float t)
        {
            t = Math.Clamp(t, 0f, 1f);
            for (int i = 0; i < 4; i++)
            {
                if (theStart[i] <= t && t < theEnd[i])
                {
                    float u = (t - theStart[i]) / (theEnd[i] - theStart[i]);
                    float p0 = v[i], p1 = v[i + 1], p2 = v[i + 2], p3 = v[i + 3];
                    return 0.5f * (2 * p1 + (p2 - p0) * u + (2 * p0 - 5 * p1 + 4 * p2 - p3) * u * u
                        + (3 * p1 - p0 - 3 * p2 + p3) * u * u * u);
                }
            }
            return 0f;
        }

        /// <summary>0x1f4fd0: where t is in [a, b], 0..1.</summary>
        private static float Range(float t, float a, float b)
        {
            return t < a ? 0f : t <= b ? (t - a) / (b - a) : 1f;
        }

        public override void Update()
        {
            base.Update();
            bool anOver = IsHovered || IsFocused;
            if (anOver && !mWasOver)
            {
                // MouseEnter (0x2d36e0): the button bounces.
                mClock = 0;
                if (Math.Abs(mBob) < 30.0f)
                {
                    mBob = 35.0f;
                }
            }
            mWasOver = anOver;
            mHover = anOver ? Math.Min(mHover + 0.1f, 1.0f) : Math.Max(mHover - 0.05f, 0.0f);
            mClock += 0.3f;
            mBob *= 0.89f;
            mFlash = Math.Min(mFlash + 0.05f, 1.0f);
            switch (mState)
            {
                case STATE_WAIT:
                    mWait += 0.02f;
                    if (mWait > 1.0f)
                    {
                        mWait = 1.0f;
                        mState = STATE_PULSE;
                    }
                    break;
                case STATE_PULSE:
                    mPulse += 0.03f;
                    if (mPulse > 1.0f)
                    {
                        mPulse = 1.0f;
                        mState = STATE_GROW;
                    }
                    break;
                case STATE_GROW:
                    mGrow += 0.04f;
                    if (mGrow > 1.0f)
                    {
                        mGrow = 1.0f;
                        mState = STATE_DONE;
                    }
                    break;
            }
            MarkDirty();
        }

        public override void MouseDown(int x, int y, int theBtnNum, int theClickCount)
        {
            if (mState < STATE_GROW)
            {
                return;
            }
            // The press (0x2d247c): a bounce and the focus flash again.
            mClock = 0;
            mBob = 35.0f;
            mFlash = 0;
            base.MouseDown(x, y, theBtnNum, theClickCount);
        }

        public override void Draw(Graphics g)
        {
            if (mState == STATE_WAIT || mFade <= 0)
            {
                return;
            }
            int anAlpha = (int)(mPulse * mFade * 255.0f);
            int aBobY = (int)(Math.Sin(mClock) * mBob * 0.5f);
            g.Translate(0, aBobY);

            // The width (0x2d7d9c): a ball growing out along the width curve, from a random spot.
            float aWidth = (mWidth - mHeight) * Spline(WIDTH_CURVE, KNOT_START, KNOT_END, Range(mGrow, 0f, 0.4f)) + mHeight;
            float anOffX = (mWidth - aWidth) * mGrowAnchor;

            // The squash (0x2d3ea8): a wobble that dies down after the growth, and on a bounce.
            float aBobAbs = Math.Abs(mBob);
            float aBounce = (aBobAbs >= 1.0f ? -1.0f : -aBobAbs) * Math.Min(mClock, 1.0f);
            float aWobble = Spline(WOBBLE_CURVE, WOBBLE_START, WOBBLE_END, Range(mGrow, 0.4f, 1.0f));
            float anAmp = aWobble * 1.5f + aBounce;
            float aFreq = aWobble * 2.3f + (aBobAbs < 1.0f ? aBobAbs * 3.0f + 1.0f : 4.0f);
            float aPhase = aFreq * mClock * 0.1f;
            float aSX = anAmp * 0.025f * (float)Math.Sin(aPhase) + 1.0f;
            float aSY = anAmp * 0.15f * (float)Math.Sin(aPhase - 3.14f) + 1.0f;

            float aBoxW = aWidth + mHover * 10.0f;
            float aCX = anOffX + aWidth / 2.0f;
            float aCY = mHeight / 2.0f;
            TRect aRect = new TRect((int)(aCX - aBoxW / 2), 0, (int)aBoxW, mHeight);
            // The console draws through a matrix (0x660cc); scaling the box's pieces one by one would open seams.
            PushScale(g, aSX, aSY, aCX, aCY);

            Image aBox = ConsoleRes.GetImage(BoxImageId);
            int aRow = IsFocused ? 2 : IsHovered ? 1 : 0;
            g.SetColorizeImages(true);
            g.SetColor(SexyUtil.MakeColor(0xffffff, anAlpha));
            DrawBox(g, aBox, aRect, aRow, anAlpha);
            if (mLocked)
            {
                Image aLock = ConsoleRes.GetImage("IMAGE_INT_PADLOCK");
                if (aLock != null)
                {
                    g.DrawImage(aLock, aRect.mX + 12, (mHeight - aLock.mHeight) / 2);
                }
            }

            // The hover glow: blue, green focused (grey locked, orange/yellow for the dialog look), pulsing.
            Image aGlowImage = ConsoleRes.GetImage(mDialogStyle ? "IMAGE_INT_BIGDLGGLOW" : "IMAGE_INT_BIGMENUGLOW");
            float aGlow = mHover * mFade * (float)(Math.Sin(mClock * 0.1f) * 0.2f + 0.8f);
            int aColor = GlowColor(false);
            DrawGlow(g, aGlowImage, aBox, aRect, aColor, aGlow);

            // The pulse ring as it pops in.
            if (mState == STATE_PULSE)
            {
                Image aRing = ConsoleRes.GetImage("IMAGE_PULSE_NORMAL");
                if (aRing != null)
                {
                    int aCel = Math.Clamp((int)((1.0f - mPulse) * 26.0f), 0, aRing.mNumRows - 1);
                    g.SetDrawMode(Graphics.DrawMode.DRAWMODE_ADDITIVE);
                    g.SetColor(Color.White);
                    g.DrawImageCel(aRing, (int)(aCX - aRing.GetCelWidth() / 2), (mHeight - aRing.GetCelHeight()) / 2, aCel);
                    g.SetDrawMode(Graphics.DrawMode.DRAWMODE_NORMAL);
                }
            }

            g.SetColorizeImages(true);
            DrawContents(g, aRect, anAlpha);

            // The focus glow on top: a flash on a press, then a steady pulse.
            if (IsFocused)
            {
                float aFocus = mHover * (float)(Math.Sin(mClock * 0.4f) * 0.4f + 0.6f) * mFlash
                    + Spline(FLASH_CURVE, KNOT_START, KNOT_END, mFlash);
                int aFocusColor = GlowColor(true);
                DrawGlow(g, aGlowImage, aBox, aRect, aFocusColor, Math.Min(aFocus, 1.0f) * mFade);
            }
            Graphics.PopTransform();

            if (mFont != null && !string.IsNullOrEmpty(mLabel))
            {
                // The label (0x2a1688): the font's OUTLINE layer gets the first colour, its MAIN layer the second.
                int anOutline, aMain;
                if (IsFocused)
                {
                    anOutline = mLocked ? 0xdcdcdc : mDialogStyle ? 0xe0d806 : 0x4dc48e;
                    aMain = 0xffffff;
                }
                else if (IsHovered)
                {
                    anOutline = mLocked ? 0xb3b3b3 : mDialogStyle ? 0xd69604 : 0x7abbdf;
                    aMain = 0xffffff;
                }
                else
                {
                    anOutline = mLocked ? 0x909090 : mDialogStyle ? 0xc23428 : 0x213884;
                    aMain = mLocked ? 0xdcdcdc : mDialogStyle ? 0xfff6aa : 0xd0dcff;
                }
                int aTextW = mFont.StringWidth(mLabel);
                int aShift = mLocked ? 0x19 : 0;
                // Squeezed to fit while the button is narrower than the label.
                float aRoom = aWidth + (mLocked ? -0x6e : -0x28) - 0x14;
                float aScale = aRoom < aTextW ? Math.Max(aRoom, 0) / aTextW : 1.0f;
                if (aScale > 0)
                {
                    int aAsc = mFont.GetAscent();
                    int aTextX = (mWidth - aTextW) / 2 + aShift;
                    int aTextY = ConsoleTextLayout.CenteredBaseline(mFont, mHeight);
                    PushScale(g, aScale * aSX, aScale * aSY, aShift + anOffX + aBoxW / 2, aCY);
                    DrawGradientString(g, mFont, mLabel, aTextX, aTextY, anOutline, aMain, anAlpha);
                    Graphics.PopTransform();
                }
            }
            g.SetColorizeImages(false);
            g.Translate(0, -aBobY);
        }

        private void DrawGlow(Graphics g, Image theGlow, Image theBox, TRect theRect, int theColor, float theAmount)
        {
            if (theAmount <= 0 || theGlow == null)
            {
                return;
            }
            g.SetDrawMode(Graphics.DrawMode.DRAWMODE_ADDITIVE);
            g.SetColor(SexyUtil.MakeColor(theColor, (int)(theAmount * 255.0f)));
            int aPadX = (theGlow.mWidth - (theBox?.mWidth ?? 90)) / 2;
            int aPadY = (theGlow.mHeight - mHeight) / 2;
            DrawStretchedBox(g, new TRect(theRect.mX - aPadX, -aPadY, theRect.mWidth + aPadX * 2, mHeight + aPadY * 2), theGlow);
            g.SetDrawMode(Graphics.DrawMode.DRAWMODE_NORMAL);
        }

        public static void DrawStretchedBox(Graphics g, TRect theSrc, TRect theDest, Image theImage) => LanDraw.DrawStretchedBox(g, theSrc, theDest, theImage);

        public static void DrawStretchedBox(Graphics g, TRect theDest, Image theImage) => LanDraw.DrawStretchedBox(g, theDest, theImage);

        internal static void PushScale(Graphics g, float theSX, float theSY, float theX, float theY) => LanDraw.PushScale(g, theSX, theSY, theX, theY);

        public static void DrawGradientString(Graphics g, Font theFont, string theText, int theX, int theY, int theOutline,
            int theMain, int theAlpha) => LanDraw.DrawGradientString(g, theFont, theText, theX, theY, theOutline, theMain, theAlpha);
    }
}
#endif
