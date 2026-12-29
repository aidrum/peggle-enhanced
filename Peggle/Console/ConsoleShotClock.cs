using System;
using Microsoft.Xna.Framework;

namespace Sexy
{
    /// <summary>
    /// Port of the PS3's PegglePartyShotClock (ctor 0x3cd550, update vf10 0x3cd240, the clock 0x3cd930, the round
    /// coin vf14 0x3cdd4c), shared by LAN Duel (DuelManager +0xa4, at (360, 160)) and Peg Party (PeggleParty +0xe4, at
    /// (430, 140) over its board, 70 right): an 80x80 widget under the master on the board's centre line. Its seconds
    /// are FONT_BALLSLEFT (the green digits); from 3 each new second (0x3cd15c) plays SOUND_TONESUPERHI, shakes it for
    /// 15 updates and sends out a glow ring. Peg Party's round starts with its coin (0x3cd0b8): ROUND / the round in
    /// FONT_BONK / "%d Balls To Go" grows in at the board's centre, holds, then turns edge on, 9 degrees an update, to
    /// the SHOT CLOCK face while it flies up into the clock (SOUND_PEGHIT2 as it lands).
    /// </summary>
    internal sealed class ConsoleShotClock
    {
        /// <summary>The clock's centre in the board's coordinates (Peg Party's 470, 180 less its 70; Duel's 400, 200).</summary>
        private readonly float mCX, mCY;

        /// <summary>+0xac: the seconds shown; +0x1d0: shake updates left.</summary>
        private int mSeconds = 30, mShake;

        /// <summary>The three glow rings (+0xb8 on, +0xbc age 0..1 at 0.03 an update; +0xb4 the last started).</summary>
        private readonly bool[] mRingOn = new bool[3];
        private readonly float[] mRingAge = new float[3];
        private int mRingLast;

        /// <summary>The coin (+0x1d9 running, +0x1d4 its age, +0x1dc the flight's age, +0x1e4 the turn in degrees,
        /// +0x1d8 / +0x1e0 / +0x1e1 its one-shot steps); the round and balls left it shows (+0x1ec, +0x1f0).</summary>
        private bool mIntro, mFlying, mLandShake, mGrowShake;
        private int mIntroAge, mFlyAge, mTurn;
        private int mRound = 1, mBalls = 10;

        /// <summary>The fade it's drawn with (+0xb0, 0..255), from its owner each draw.</summary>
        public int Alpha = 255;

        public ConsoleShotClock(float theCX, float theCY)
        {
            mCX = theCX;
            mCY = theCY;
        }

        public bool IntroRunning => mIntro;

        private static Image Art(string theName) => ConsoleRes.GetImageByPath("images/party/" + theName);

        /// <summary>0x3cd0ec: the round and balls left the coin shows.</summary>
        public void SetRound(int theRound, int theBalls)
        {
            mRound = theRound;
            mBalls = theBalls;
        }

        /// <summary>0x3cd0b8 (with PeggleParty's SOUND_ROUND_DISC, 0x3b64e8): the round coin starts.</summary>
        public void StartIntro()
        {
            mIntro = true;
            mIntroAge = mFlyAge = mTurn = 0;
            mFlying = mLandShake = mGrowShake = false;
            ConsoleUISounds.Play("round_start");
        }

        /// <summary>0x3cd15c: the seconds left; from 3 down each new one plays TONESUPERHI and starts a ring.</summary>
        public void SetSeconds(int theSeconds, bool theSound)
        {
            if (mSeconds == theSeconds) return;
            if (theSeconds < 0)
            {
                mSeconds = 0;
                mShake = 15;
                return;
            }
            mSeconds = theSeconds;
            if (theSeconds <= 3 && theSound)
            {
                ConsoleUISounds.Play("tonesuperhi");
                StartRing();
            }
        }

        /// <summary>0x3cd100: the next of the three rings starts.</summary>
        private void StartRing()
        {
            mRingLast = (mRingLast + 1) % 3;
            mRingOn[mRingLast] = true;
            mRingAge[mRingLast] = 0;
        }

        /// <summary>vf10 0x3cd240.</summary>
        public void Update()
        {
            for (int i = 0; i < 3; i++)
            {
                if (mRingOn[i] && (mRingAge[i] += 0.03f) > 1) mRingOn[i] = false;
            }
            if (mIntro)
            {
                mIntroAge++;
                if (mIntroAge > 18 && !mGrowShake)
                {
                    mShake = 10;
                    mGrowShake = true;
                }
                if (mIntroAge >= 200)
                {
                    mFlying = true;
                    mFlyAge++;
                    mTurn = (mTurn + 9) % 360;
                    // It rests a moment edge on, and again face on (88..92 to 93, 268..272 to 273).
                    if (mTurn >= 88 && mTurn <= 92) mTurn = 93;
                    else if (mTurn >= 268 && mTurn <= 272) mTurn = 273;
                    if (!mLandShake && mFlyAge > 94)
                    {
                        mShake = 20;
                        mLandShake = true;
                    }
                    if (mFlyAge > 99)
                    {
                        StartRing();
                        mIntro = false;
                        App.PlaySample(Res.SOUND_PEGHIT2);
                    }
                }
            }
            if (mShake > 0) mShake--;
        }

        private static ThunderballApp App => (ThunderballApp)GlobalStaticVars.gSexyAppBase;

        /// <summary>A shake's random -2..2 step (0x3cd9b4).</summary>
        private static int Jitter() => SexyUtil.Rand() % 5 - 2;

        /// <summary>0x3cd930: the clock face (shot_clock, 100x100, bumped up by the rings) and its seconds.</summary>
        public void DrawClock(Graphics g)
        {
            // Only once the coin has landed (it is the clock face as it flies in; tester, 2026-12-26).
            if (mIntro) return;
            Image aFace = Art("shot_clock");
            if (aFace == null) return;
            Graphics aG = g.Create();
            float x = mCX, y = mCY;
            if (mShake > 0)
            {
                x += Jitter();
                y += Jitter();
            }
            // The youngest ring's age (1 when none) sets the bump: sin(age * pi) * 10 more px.
            float anAge = 1;
            for (int i = 0; i < 3; i++) if (mRingOn[i]) anAge = Math.Min(anAge, mRingAge[i]);
            float aBump = anAge < 1 ? (float)Math.Sin(anAge * Math.PI) * 10 : 0;
            float aSize = 80 + aBump;
            aG.SetColorizeImages(true);
            aG.SetColor(SexyUtil.MakeColor(0xffffff, Alpha));
            aG.DrawImage(aFace, new TRect((int)(x - aSize / 2), (int)(y - aSize / 2), (int)aSize, (int)aSize),
                new TRect(0, 0, aFace.mWidth, aFace.mHeight));
            Font aFont = ConsoleRes.GetFontById("BALLSLEFT") ?? (Font)LanUi.F24;
            aG.SetFont(aFont);
            aG.SetColor(SexyUtil.MakeColor(0xffffff, Alpha));
            string aText = mSeconds.ToString();
            aG.DrawString(aText, (int)x - aFont.StringWidth(aText) / 2, (int)y + 16);
            aG.SetColorizeImages(false);
            DrawRings(aG);
        }

        /// <summary>vf14's tail: each ring, shot_clock_glow added from 80 to 400 px about the clock, fading out.</summary>
        private void DrawRings(Graphics g)
        {
            Image aGlow = Art("shot_clock_glow");
            if (aGlow == null) return;
            g.SetColorizeImages(true);
            g.SetDrawMode(Graphics.DrawMode.DRAWMODE_ADDITIVE);
            for (int i = 0; i < 3; i++)
            {
                if (!mRingOn[i]) continue;
                // Ease-out growth and an ease-out fade over the ring's age.
                float t = mRingAge[i];
                float aGrow = 1 - (1 - t) * (1 - t);
                float aSize = aGrow * 80 * 4 + 80;
                g.SetColor(SexyUtil.MakeColor(0xffffff, (int)((1 - aGrow) * 255 * Alpha / 255)));
                g.DrawImage(aGlow, new TRect((int)(mCX - aSize / 2), (int)(mCY - aSize / 2), (int)aSize, (int)aSize),
                    new TRect(0, 0, aGlow.mWidth, aGlow.mHeight));
            }
            g.SetDrawMode(Graphics.DrawMode.DRAWMODE_NORMAL);
            g.SetColorizeImages(false);
        }

        /// <summary>
        /// vf14 0x3cdd4c: the round coin. It grows from 1.5x at (400, 340) of the board over 20 updates, then (after
        /// 200) eases to the clock over 100, shrinking to its 80 px, turning about its horizontal axis (cos of the turn
        /// scales its height) from the ROUND face to the CLOCK face. Its text fades in after 10 and 30 updates and out
        /// over the last 20 before the flight; while it turns 90..270 the CLOCK face shows.
        /// </summary>
        public void DrawIntro(Graphics g)
        {
            if (!mIntro) return;
            Graphics aG = g.Create();
            float aFly = Math.Clamp(mFlyAge / 100f, 0, 1);
            // A smooth step for the flight (curve +0x190) and the shrink (curve +0x150).
            float aEase = aFly * aFly * (3 - 2 * aFly);
            float aStartX = 400, aStartY = 340;
            float x = aStartX + (mCX - aStartX) * aEase;
            float y = aStartY + (mCY - aStartY) * aEase;
            if (mShake > 0)
            {
                x += Jitter();
                y += Jitter();
            }
            float aScale = 1 + (80f / 300 - 1) * aEase;
            int anAlpha = 255;
            if (mIntroAge < 20)
            {
                anAlpha = mIntroAge * 255 / 20;
                aScale += (20 - mIntroAge) / 20f * 0.5f;
            }
            else if (mFlying && 100 - mFlyAge < 10)
            {
                anAlpha = Math.Max(0, (100 - mFlyAge) * 255 / 10);
            }
            double aRad = mTurn % 180 * Math.PI / 180;
            float aFlip = (float)Math.Abs(Math.Cos(aRad));
            bool aClockFace = (mTurn + 90) / 180 % 2 == 1;
            Image aCoin = Art(aClockFace ? "clock_coin" : "round_coin");
            // (0x3ce078: Scale(s, s * |cos|): it flips about its horizontal axis, its height squashed.)
            int aWidth = (int)(300 * aScale);
            int aSize = Math.Max(1, (int)(aWidth * aFlip));
            aG.SetColorizeImages(true);
            // Its shadow (black at 60% of the coin's alpha), then the coin.
            aG.SetColor(SexyUtil.MakeColor(0, anAlpha * 60 / 255));
            if (aCoin != null)
            {
                aG.DrawImage(aCoin, new TRect((int)x - aWidth / 2 + 6, (int)y - aSize / 2 + 6, aWidth, aSize),
                    new TRect(0, 0, aCoin.mWidth, aCoin.mHeight));
                aG.SetColor(SexyUtil.MakeColor(0xffffff, anAlpha));
                aG.DrawImage(aCoin, new TRect((int)x - aWidth / 2, (int)y - aSize / 2, aWidth, aSize),
                    new TRect(0, 0, aCoin.mWidth, aCoin.mHeight));
            }
            // The clock face's seconds come in with it (300 / 70 of the clock's), as it lands.
            if (aClockFace && mFlying)
            {
                Image aFace = Art("shot_clock");
                if (aFace != null)
                {
                    int aFaceW = (int)(aWidth * 300f / 70 / 4), aFaceH = (int)(aSize * 300f / 70 / 4);
                    aG.SetColor(SexyUtil.MakeColor(0xffffff, 255));
                    aG.DrawImage(aFace, new TRect((int)x - aFaceW / 2, (int)y - aFaceH / 2, aFaceW, aFaceH),
                        new TRect(0, 0, aFace.mWidth, aFace.mHeight));
                }
            }
            if (mIntroAge < 200)
            {
                int aNumAlpha = mIntroAge <= 10 ? 0 : mIntroAge - 10 < 10 ? (mIntroAge - 10) * 255 / 10
                    : 200 - mIntroAge < 20 ? (200 - mIntroAge) * 255 / 20 : 255;
                int aTextAlpha = mIntroAge <= 30 ? 0 : mIntroAge - 30 < 10 ? (mIntroAge - 30) * 255 / 10
                    : 200 - mIntroAge < 20 ? (200 - mIntroAge) * 255 / 20 : 255;
                // The round, FONT_BONK at 1.5x, its baseline 25 below the centre.
                // (Off Console the Console's own bonk60, in Content.Shared: the edition's FONT_BONK is its 2x art.)
#if PEGGLE_CONSOLE
                Font aBonk = Res.FONT_BONK;
#else
                Font aBonk = (Font)ConsoleRes.GetFontById("BONK") ?? Res.FONT_BONK;
#endif
                string aRound = mRound.ToString();
                aG.SetFont(aBonk);
                aG.SetColor(SexyUtil.MakeColor(0xffffff, aNumAlpha));
                Graphics aNumG = aG.Create();
                LanDraw.PushScale(aNumG, 1.5f, 1.5f, x, y);
                aNumG.DrawString(aRound, (int)x - aBonk.StringWidth(aRound) / 2, (int)(y + 25));
                Graphics.PopTransform();
                // "%d Balls To Go" / "Last Ball!", OVERLOAD24GRAD2 95 below, squeezed into 200 px.
                Font aSub = LanUi.F24Grad2;
                string aBalls = mBalls == 1 ? ConsoleStrings.Get("Last Ball!")
                    : SexyAppBase.Loc("%d Balls To Go").Replace("%d", mBalls.ToString());
                aG.SetFont(aSub);
                aG.SetColor(SexyUtil.MakeColor(0xffffff, aTextAlpha));
                int aSubW = aSub.StringWidth(aBalls);
                float aSubScale = aSubW > 200 ? 200f / aSubW : 1;
                Graphics aSubG = aG.Create();
                LanDraw.PushScale(aSubG, aSubScale, aSubScale, x, y + 95);
                aSubG.DrawString(aBalls, (int)x - aSubW / 2, (int)(y + 95));
                Graphics.PopTransform();
            }
            aG.SetColorizeImages(false);
        }
    }
}
