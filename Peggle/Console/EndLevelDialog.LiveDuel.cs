#if PEGGLE_CONSOLE
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;

namespace Sexy
{
    /// <summary>
    /// A LAN duel's results: the PS3's EndLiveDuelDialog (ctor 0x332450, update vf10 0x3302d4, draw vf14 0x330b90,
    /// layout vf29 0x3301f8), which the PS3 shows for its online duel (0x1fa44c); its same-device duel keeps the text
    /// results (DrawConsoleDuel). 600 wide (0x2807cc's AddDialog). "%s Wins!" (or the tie line) in OVERLOAD24GRAD2,
    /// 0xf4ec25, 25 below the content's top; two PlayerResultsButton cards (vf14 0x3dd10c), 230x340, at GetLeft+20 and
    /// 30 right of it, 60 down. Every 11 updates five confetti stars burst from the title (0x1ddd54's kind of
    /// PartyEffect); the winner's card has tape streamers falling into it every 6 (0x3dc830 -> 0x1e0c8c, drawn by
    /// 0x1de6a0). The PS3's footer (Ready / Quit) takes the pad; with the pointer the two buttons show under the cards.
    /// </summary>
    public partial class EndLevelDialog
    {
        private bool mLiveDuel;

        private int mLiveDuelConfettiTimer;

        private readonly int[] mLiveDuelTapeTimer = new int[2];

        private readonly List<LiveDuelParticle> mLiveDuelConfetti = new List<LiveDuelParticle>();

        private readonly List<LiveDuelParticle>[] mLiveDuelTapes = { new List<LiveDuelParticle>(), new List<LiveDuelParticle>() };

        private bool mLiveDuelPointer;

        // Presentation only: never the game's synced generator.
        private static readonly Random sLiveDuelRand = new Random();

        private const int LIVE_DUEL_W = 600;

        private const int CARD_W = 230;

        private const int CARD_H = 340;

        private sealed class LiveDuelParticle
        {
            public float mX, mY, mVX, mVY, mGravity, mAngle, mSpin;
            public int mAge, mLife, mSize, mColor, mKind;

            /// <summary>0x1dd3b8: false once its life is over (a negative age is a delay).</summary>
            public bool Update(bool theDrag)
            {
                mAge++;
                if (mAge < 0) return true;
                if (mAge > mLife) return false;
                if (theDrag)
                {
                    // Type 3 (0x1dd388): 0.95 drag a frame.
                    mVX *= 0.95f;
                    mVY *= 0.95f;
                }
                mX += mVX;
                mY += mVY;
                if (mGravity > 0)
                {
                    mVY = Math.Min(mVY + mGravity, 10f);
                }
                return true;
            }
        }

        private static int R(int theMod) => sLiveDuelRand.Next(theMod);

        private void InitLiveDuel()
        {
            mLiveDuel = LanDuel.Active && mTwoPlayer;
            if (!mLiveDuel) return;
            mWidth = LIVE_DUEL_W;
            mLiveDuelConfetti.Clear();
            mLiveDuelTapes[0].Clear();
            mLiveDuelTapes[1].Clear();
            mLiveDuelConfettiTimer = 0;
            mLiveDuelPointer = !MenuNav.ControllerActive;
            mNoButton.mLabel = Loc("Ready");
        }

        private int LiveDuelTop => GetTop() - mY;

        private int LiveDuelHeight()
        {
            // The cards end 400 below the content's top; with the pointer the buttons go under them.
            return LiveDuelTop + 400 + (mLiveDuelPointer ? 70 : 0) + mContentInsets.mBottom + mBackgroundInsets.mBottom;
        }

        private void PlaceLiveDuel()
        {
            int h = LiveDuelHeight();
            int y = Math.Max((600 - h) / 2, 55);
            Resize(Constants.CONSOLE_PC_ORIGIN_X + (800 - mWidth) / 2, Constants.CONSOLE_PC_ORIGIN_Y + y, mWidth, h);
        }

        private void ResizeLiveDuel()
        {
            int y = mY + LiveDuelTop + 410;
            int w = (CARD_W * 2 + 30 - 20) / 2;
            int x = mX + 55;
            mNoButton.Resize(x, y, w, 50);
            mYesButton.Resize(x + w + 20, y, w, 50);
            mExtraButton.SetVisible(false);
            mNoButton.SetVisible(mVisible && mLiveDuelPointer);
            mYesButton.SetVisible(mVisible && mLiveDuelPointer);
            mContentWidget.Resize(0, 0, mWidth, 1);
            mScrollWidget.Resize(0, LiveDuelTop, mWidth, 1);
            mScrollWidget.SetScrollMode(ScrollWidget.ScrollMode.Disabled);
        }

        private int LiveDuelWinner()
        {
            LogicMgr aLogic = mBoard.mLogicMgr;
            return aLogic.mScore[0] == aLogic.mScore[1] ? -1 : aLogic.mScore[0] > aLogic.mScore[1] ? 0 : 1;
        }

        private void UpdateLiveDuel()
        {
            if (!mLiveDuel) return;
            bool aPointer = !MenuNav.ControllerActive;
            if (aPointer != mLiveDuelPointer)
            {
                mLiveDuelPointer = aPointer;
                PlaceLiveDuel();
            }
            mNoButton.SetVisible(mVisible && aPointer);
            mYesButton.SetVisible(mVisible && aPointer);
            mLiveDuelConfetti.RemoveAll(p => !p.Update(false));
            if (++mLiveDuelConfettiTimer > 10)
            {
                mLiveDuelConfettiTimer = 0;
                SpawnLiveDuelConfetti();
            }
            int aWinner = LiveDuelWinner();
            for (int i = 0; i < 2; i++)
            {
                mLiveDuelTapes[i].RemoveAll(p => !p.Update(true));
                if (++mLiveDuelTapeTimer[i] > 5 && i == aWinner)
                {
                    mLiveDuelTapeTimer[i] = 0;
                    SpawnLiveDuelTape(mLiveDuelTapes[i]);
                }
            }
            MarkDirty();
        }

        /// <summary>vf10's burst: five stars from the title's centre, 50 px spread, in every direction.</summary>
        private void SpawnLiveDuelConfetti()
        {
            const int SPREAD = 50; // +0x3dc
            float cx = mWidth / 2f;
            float cy = LiveDuelTop + 15;
            for (int i = 0; i < 5; i++)
            {
                int aDelay = R(10);
                int aLife = R(30);
                float anAngle = (float)(((R(1000) / 500.0 - 1) * 180 + 90) * Math.PI / 180);
                float aSpeed = (float)((R(1000) / 500.0 - 1) * 0.15 + 2.8);
                var p = new LiveDuelParticle
                {
                    mX = cx + R(SPREAD) - SPREAD / 2,
                    mY = cy,
                    mVX = (float)Math.Cos(anAngle) * aSpeed,
                    mVY = -(float)Math.Sin(anAngle) * aSpeed,
                    mGravity = 0.1f,
                    mAge = -aDelay,
                    mAngle = (float)(R(360) * Math.PI / 180),
                    mSpin = R(1000) / 1000f * 0.1f + 0.02f,
                };
                if (R(100) < 80)
                {
                    p.mSpin = 0;
                    p.mAngle = 0;
                }
                else if (p.mVX > 0)
                {
                    p.mSpin = -p.mSpin;
                }
                p.mSize = R(30) + 20;
                p.mLife = aLife + 50;
                // The jump table's last three colours (0x330a28..0x330a48), a quarter of them white red stars.
                p.mColor = (R(3)) switch { 0 => 0xff2200, 1 => 0xcc5515, _ => 0x88aa30 };
                p.mKind = 1;
                if (R(4) == 0) p.mColor = 0xffffff;
                else p.mKind = 0;
                mLiveDuelConfetti.Add(p);
            }
        }

        /// <summary>0x1e0c8c: a tape streamer 20 above the card, drifting, falling at 0.075.</summary>
        private static void SpawnLiveDuelTape(List<LiveDuelParticle> theList)
        {
            var p = new LiveDuelParticle
            {
                mX = R(CARD_W),
                mY = -20,
                mVX = R(100) * 0.01f,
                mVY = -R(100) * 0.01f,
                mGravity = 0.075f,
                mAngle = (float)(R(360) * Math.PI / 180),
                mSpin = R(1000) / 1000f * 0.1f + 0.02f,
            };
            if (R(100) < 80)
            {
                p.mSpin = 0;
                p.mAngle = 0;
            }
            else if (p.mVX > 0)
            {
                p.mSpin = -p.mSpin;
            }
            p.mLife = 200;
            p.mKind = 1;
            p.mSize = R(30) + 20;
            p.mColor = R(3) switch { 1 => 0xff00ff, 2 => 0x00ff00, _ => 0xffff00 };
            theList.Add(p);
        }

        private void DrawLiveDuel(Graphics g)
        {
            LogicMgr aLogic = mBoard.mLogicMgr;
            int aTop = LiveDuelTop;
            int aWinner = LiveDuelWinner();
            string aTitle = aWinner < 0 ? Loc("It's a Tie!")
                : Loc("%S Wins!").Replace("%S", SexyUtil.GetLocalizedPlayerName(aLogic.mPlayerNames[aWinner]));
            for (int i = 0; i < 2; i++)
            {
                Graphics aCard = g.Create();
                aCard.Translate(55 + i * (CARD_W + 30), aTop + 60);
                DrawLiveDuelCard(aCard, i, aWinner);
            }
            Font aFont = Res.FONT_OVERLOAD24GRAD2;
            g.SetFont(aFont);
            g.SetColor(SexyUtil.MakeColor(0xf4ec25));
            int aW = aFont.StringWidth(aTitle);
            float aScale = aW > mWidth - 80 ? (mWidth - 80) / (float)aW : 1;
            BigMenuButton.PushScale(g, aScale, aScale, mWidth / 2, aTop + 25);
            g.DrawString(aTitle, mWidth / 2 - aW / 2, aTop + 25 + aFont.GetAscent() / 2);
            Graphics.PopTransform();
            foreach (LiveDuelParticle p in mLiveDuelConfetti) DrawLiveDuelStar(g, p);
            g.SetColorizeImages(false);
            g.SetDrawMode(Graphics.DrawMode.DRAWMODE_NORMAL);
        }

        /// <summary>PlayerResultsButton vf14 (0x3dd10c), in the card's own coordinates.</summary>
        private void DrawLiveDuelCard(Graphics g, int theSlot, int theWinner)
        {
            LogicMgr aLogic = mBoard.mLogicMgr;
            const int w = CARD_W;
            const int h = CARD_H;
            // The winner's card is the selected one (this player's on a tie).
            bool aSelected = theSlot == (theWinner >= 0 ? theWinner : LanDuel.LocalSlot);
            g.SetColorizeImages(true);
            // The selected card's art pulses (alpha sin over 100 updates, 200..250).
            int anAlpha = 255;
            if (aSelected)
            {
                anAlpha = (int)(Math.Sin(mUpdateCnt % 100 * Math.PI * 2 * 0.005) * 50 + 200);
            }
            Color aBase = SexyUtil.MakeColor(0xffffff, anAlpha);
            g.SetColor(aBase);
            Image aBacking = ConsoleRes.GetImage("IMAGE_LB_BACKING");
            if (aBacking != null)
            {
                Graphics aTile = g.Create();
                aTile.ClipRect(6, 6, w - 12, h - 12);
                for (int y = 6; y < h - 6; y += aBacking.mHeight)
                    for (int x = 6; x < w - 6; x += aBacking.mWidth)
                        aTile.DrawImage(aBacking, x, y);
            }
            int aChar = aLogic.mCharacters[theSlot];
            Image aArt = ConsoleRes.GetImage(aChar == 10 ? "IMAGE_CHR_CHARACTER_MARINA" : "IMAGE_CHR_CHARACTER" + (aChar + 1));
            int anArtH = aArt != null ? (w - 12) * aArt.mHeight / Math.Max(1, aArt.mWidth) : 0;
            if (aArt != null)
            {
                g.DrawImage(aArt, new TRect(6, h - anArtH - 6, w - 12, anArtH), new TRect(0, 0, aArt.mWidth, aArt.mHeight));
            }
            g.SetColor(aBase);
            Image aBand = ConsoleRes.GetImage("IMAGE_VS_DUELBACK");
            if (aBand != null)
            {
                g.DrawImage(aBand, new TRect(6, h - anArtH - 0x38, w - 12, 100), new TRect(0, 0, aBand.mWidth, aBand.mHeight));
            }
            g.SetColorizeImages(false);
            // The name, OVERLOAD16OUTLINE fitted to w-50, centred at y 70: green for this player, white otherwise.
            Font aFont = Res.FONT_OVERLOAD16OUTLINE;
            string aName = SexyUtil.GetLocalizedPlayerName(aLogic.mPlayerNames[theSlot]);
            int aNameW = aFont.StringWidth(aName);
            float aScale = aNameW > w - 50 ? (w - 50) / (float)aNameW : 1;
            BigMenuButton.PushScale(g, aScale, aScale, w / 2f, 70);
            BigMenuButton.DrawGradientString(g, aFont, aName, w / 2 - aNameW / 2, 70, 0x034210, aSelected ? 0xb6eb43 : 0xffffff, 255);
            Graphics.PopTransform();
            DrawLiveDuelStat(g, aFont, Loc("SCORE:"), SexyUtil.CommaSeperate(aLogic.mScore[theSlot]), 100);
            DrawLiveDuelStat(g, aFont, Loc("FEVER:"), mApp.mTwoPlayerFevers[theSlot].ToString(), 125);
            DrawLiveDuelStat(g, aFont, Loc("SHOTS:"), aLogic.mStats[theSlot].mShots.ToString(), 150);
            // The winner's streamers, then the gloss and the frame (the selected card's is the selector frame).
            Graphics aClip = g.Create();
            aClip.ClipRect(0, 0, w, h);
            foreach (LiveDuelParticle p in mLiveDuelTapes[theSlot]) DrawLiveDuelTape(aClip, p);
            aClip.SetColorizeImages(false);
            g.SetColorizeImages(true);
            g.SetColor(SexyUtil.MakeColor(0xffffff, 0x8f));
            Image aGloss = ConsoleRes.GetImage("IMAGE_DLG_GLOSS");
            if (aGloss != null)
            {
                g.DrawImage(aGloss, new TRect(6, 6, w - 12, h - 12), new TRect(0, 0, aGloss.mWidth, aGloss.mHeight));
            }
            g.SetColor(SexyUtil.MakeColor(0xffffff));
            g.SetColorizeImages(false);
            BigMenuButton.DrawStretchedBox(g, new TRect(0, 0, w, h),
                ConsoleRes.GetImage(aSelected ? "IMAGE_DLG_SELECTORFRAME" : "IMAGE_DLG_BLUEFRAME"));
        }

        private static void DrawLiveDuelStat(Graphics g, Font theFont, string theLabel, string theValue, int y)
        {
            BigMenuButton.DrawGradientString(g, theFont, theLabel, 24, y, 0x000000, 0x66ffff, 255);
            BigMenuButton.DrawGradientString(g, theFont, theValue, CARD_W - 24 - theFont.StringWidth(theValue), y, 0x000000, 0xfeed00, 255);
        }

        /// <summary>0x1ddd54: kind 0 an additive coloured glow star, kind 1 the red fever star, fading over the last 50.</summary>
        private static void DrawLiveDuelStar(Graphics g, LiveDuelParticle p)
        {
            if (p.mAge < 0) return;
            Image anImage = p.mKind == 1 ? Res.IMAGE_FEVERSTAR_RED : Res.IMAGE_FEVERGLOWSTAR;
            if (anImage == null) return;
            var aTrans = new Transform();
            if (p.mSpin != 0) aTrans.RotateRad(p.mSpin * p.mAge + p.mAngle);
            float aScale = p.mSize / (float)anImage.mWidth;
            aTrans.Scale(aScale, aScale);
            float aFade = p.mLife - 50 < p.mAge ? (p.mLife - p.mAge) / 50f : 1;
            g.SetColorizeImages(true);
            if (p.mKind == 0)
            {
                g.SetDrawMode(Graphics.DrawMode.DRAWMODE_ADDITIVE);
                int r = (int)((p.mColor >> 16 & 0xff) * aFade), gr = (int)((p.mColor >> 8 & 0xff) * aFade), b = (int)((p.mColor & 0xff) * aFade);
                g.SetColor(SexyUtil.MakeColor(r << 16 | gr << 8 | b));
            }
            else
            {
                g.SetDrawMode(Graphics.DrawMode.DRAWMODE_NORMAL);
                g.SetColor(SexyUtil.MakeColor(0xffffff, (int)(255 * aFade)));
            }
            g.DrawImageTransform(anImage, aTrans, p.mX, p.mY);
            g.SetDrawMode(Graphics.DrawMode.DRAWMODE_NORMAL);
        }

        /// <summary>0x1de6a0: IMAGE_PARTY_TAPE3's seven cels (one every 5 updates), tinted, fading over the last 50.</summary>
        private static void DrawLiveDuelTape(Graphics g, LiveDuelParticle p)
        {
            if (p.mAge < 0) return;
            Image anImage = ConsoleRes.GetImage("IMAGE_PARTY_TAPE3");
            if (anImage == null) return;
            var aTrans = new Transform();
            if (p.mSpin != 0) aTrans.RotateRad(p.mSpin * p.mAge + p.mAngle);
            float aScale = p.mSize / (float)anImage.GetCelWidth();
            aTrans.Scale(aScale, aScale);
            int anAlpha = p.mLife - 50 < p.mAge ? (p.mLife - p.mAge) * 255 / 50 : 255;
            g.SetColorizeImages(true);
            g.SetColor(SexyUtil.MakeColor(p.mColor, anAlpha));
            g.DrawImageTransform(anImage, aTrans, anImage.GetCelRect(p.mAge / 5 % 7), p.mX, p.mY);
        }

        private void DrawLiveDuelHelpBar(Graphics g)
        {
            if (!mLiveDuel || mLiveDuelPointer) return;
            g.PushState();
            g.Translate(-mX, -mY);
            g.ClearClipRect();
            ConsoleHelpBar.Draw(g, mApp.mHeight, (0, "Ready"), (1, "Quit"));
            g.PopState();
        }
    }
}
#endif
