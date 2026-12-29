#if PEGGLE_CONSOLE
using System;
using Microsoft.Xna.Framework;

namespace Sexy
{
    /// <summary>
    /// Port addition (LAN Duel, Console/LanDuel.cs): the PS3's online Two Player Selection (CharacterDialog in the online
    /// duel's game mode 8: draw 0x2e7764, update 0x2e5xxx, the VS panel 0x2df70c). Each device moves only its own column
    /// (the host's is player one's, on the left); the other follows the other player's picks (CHAR messages). Every
    /// master is open (user, 2026-12-11), and Random is rolled on the picker's device before it is sent.
    /// <list type="bullet">
    /// <item>The players' names over their columns (OVERLOAD16OUTLINE, squeezed to 225, 15 above the first tile; tinted
    /// 0xe0e426 once ready).</item>
    /// <item>Between the columns the VS panel: player one's portrait at (180, 115) over player two's (a "?" coin for
    /// Random or not chosen yet), and across the join IMAGE_VS_DUELBACK, ten additive flame trails, IMAGE_VS_DUEL; a
    /// selector frame round it.</item>
    /// <item>A ready player's column goes under IMAGE_LB_BACKING (white at half alpha) with IMAGE_PARTY_READY stamped on
    /// it, spinning down from 2.15x to 1.15x over 30 updates.</item>
    /// <item>"Time left to choose: %.2d" from 30 seconds at y 540 (OVERLOAD24OUTLINE), flashing as it ticks; at 0 the
    /// pick being looked at is taken.</item>
    /// <item>Both picked: for 120 updates the panel flips between the picks and the coins every 20, then the duel
    /// starts (the update's +0x24c counter).</item>
    /// </list>
    /// The profile's Duel choices aren't touched. The names, the VS panel and the READY stamps are Same Device Duel's
    /// too (the PS3's MultiCharacterDialog draws them alike: 0x3812e0, 0x37e7f0); the timer is the online duel's.
    /// </summary>
    public partial class CharacterDialog
    {
        /// <summary>This is a LAN duel's selection.</summary>
        private bool mLan;

        /// <summary>The local pick last sent (so a change is sent once).</summary>
        private int mLanSent = -2;

        /// <summary>Done pressed here: the local column is fixed.</summary>
        private bool mLanDone;

        /// <summary>Set while the dialog finishes (both picked, the reveal over), so ButtonDepress runs the shared ending.</summary>
        private bool mLanFinishing;

        /// <summary>When the 30 seconds started (Environment.TickCount64), the seconds left last shown, and the tick's flash (25 down).</summary>
        private long mLanTimerStart;

        private int mLanSecondsLeft = 30;

        private int mLanFlash;

        /// <summary>Updates since each column was confirmed (the READY stamp's spin-in), -1 while not.</summary>
        private readonly int[] mLanStamp = { -1, -1 };

        /// <summary>The reveal once both are in (0 not yet), to 120.</summary>
        private int mLanReveal;

        /// <summary>The VS panel's flame trails (x, brightness, drift, y offset).</summary>
        private readonly int[,] mLanFlames = new int[10, 4];

        private const int LAN_TIME = 30;

        private int LanLocal => LanDuel.LocalSlot;

        private int LanRemote => LanDuel.RemoteSlot;

        /// <summary>From CreateConsole, after the two columns are made.</summary>
        private void CreateLan()
        {
            mLan = true;
            for (int i = 0; i < 0xc; i++)
            {
                // Every master is open; the other player's column can't be touched here.
                mCharButtons[i].SetDisabled(false);
                mConsoleP2Buttons[i].SetDisabled(false);
                ThunderButton aRemote = GetConsoleButton(LanRemote, i);
                aRemote.mNavIgnore = true;
                aRemote.mMouseVisible = false;
            }
            int aSaved = mPlayerInfo != null ? mPlayerInfo.mCurCharacter : 0;
            mSelCharacters[LanLocal] = aSaved >= 0 && aSaved < 0xc ? aSaved : 0;
            mSelCharacters[LanRemote] = LanDuel.sPicks[LanRemote];
            mSelIdx = LanLocal;
            // The pointer's DONE goes under the timer (the PS3 has none: the pad confirms).
            mConsoleDone.Resize((mWidth - 0x91) / 2, GetConsoleHeight() - 0x50, 0x91, mConsoleDone.mHeight);
            mLanTimerStart = Environment.TickCount64;
        }

        /// <summary>The VS panel's flame trails start dark, each a little later than the last.</summary>
        private void InitVsFlames()
        {
            for (int i = 0; i < 10; i++)
            {
                mLanFlames[i, 1] = -255 - i * 50;
            }
        }

        /// <summary>A column is confirmed (stamped READY): the online duel's from the messages, Same Device Duel's here.</summary>
        private bool VsDone(int theSlot)
        {
            return mLan ? LanDuel.sPicksDone[theSlot] : mLocalDone[theSlot];
        }

        /// <summary>The name over a column: the LAN players', or this profile's and "Player 2" on one device.</summary>
        private string VsName(int theSlot)
        {
            if (mLan)
            {
                return LanDuel.GetName(theSlot);
            }
            if (theSlot == 0 && mPlayerInfo != null && mPlayerInfo.mName.Length > 0)
            {
                return mPlayerInfo.mName;
            }
            return SexyAppBase.Loc(theSlot == 0 ? "Player 1" : "Player 2");
        }

        /// <summary>The READY stamps' spin-in and the flame trails (both VS selections).</summary>
        private void UpdateVsEffects()
        {
            for (int aSlot = 0; aSlot < 2; aSlot++)
            {
                if (VsDone(aSlot))
                {
                    mLanStamp[aSlot] = Math.Min(30, mLanStamp[aSlot] + 1);
                }
                else
                {
                    mLanStamp[aSlot] = -1;
                }
            }

            // The flame trails across the VS band.
            for (int i = 0; i < 10; i++)
            {
                mLanFlames[i, 1] -= 20;
                mLanFlames[i, 0] += mLanFlames[i, 2];
                if (mLanFlames[i, 1] < -0xfe)
                {
                    mLanFlames[i, 1] = 0xff;
                    mLanFlames[i, 2] = (SexyUtil.Rand() & 1) == 0 ? -1 : 1;
                    mLanFlames[i, 0] = Math.Abs(SexyUtil.Rand()) % 40 - 100;
                    mLanFlames[i, 3] = Math.Abs(SexyUtil.Rand()) % 10 - 5;
                }
            }
        }

        /// <summary>Debug aid: SEXY_LAN_FILM=folder saves a screenshot every 10 updates of the selection (c####.png).</summary>
        private static readonly string sLanFilm = Environment.GetEnvironmentVariable("SEXY_LAN_FILM");

        private int mLanFilmFrame;

        private void UpdateLan()
        {
            if (!string.IsNullOrEmpty(sLanFilm) && ++mLanFilmFrame % 10 == 0)
            {
                DebugScript.RequestShot(System.IO.Path.Combine(sLanFilm, "c" + mLanFilmFrame.ToString("D4") + ".png"));
            }
            mSelCharacters[LanRemote] = LanDuel.sPicks[LanRemote];
            if (!mLanDone)
            {
                // With a controller the focused tile is the pick in progress, as the local Duel shows it.
                int aShown = GetConsoleShown(LanLocal);
                if (aShown >= 0 && aShown != mLanSent)
                {
                    mLanSent = aShown;
                    LanDuel.SendPick(aShown, false);
                }
            }
            mConsoleDone.mLabel = SexyAppBase.Loc(mLanDone ? "Waiting..." : "DONE");
            mConsoleDone.SetDisabled(mLanDone);
            mConsoleDone.SetVisible(!MenuNav.ControllerActive && (!mLanDone || mLanReveal == 0));

            // The 30 seconds (0x2e5fa8): each tick flashes; at 0 the pick being looked at is taken.
            int aLeft = Math.Max(0, LAN_TIME - (int)((Environment.TickCount64 - mLanTimerStart) / 1000));
            if (aLeft != mLanSecondsLeft)
            {
                mLanSecondsLeft = aLeft;
                mLanFlash = 25;
            }
            if (mLanFlash > 0)
            {
                mLanFlash--;
            }
            if (aLeft <= 0 && !mLanDone && !IsScrolling())
            {
                LanDonePressed();
            }

            UpdateVsEffects();

            // Both in: the reveal, then the duel.
            if (mLanDone && LanDuel.BothPicked && !IsScrolling() && !mScrollingOff)
            {
                mSelCharacters[0] = LanDuel.sPicks[0];
                mSelCharacters[1] = LanDuel.sPicks[1];
                mLanReveal++;
                if (mLanReveal > 0x77)
                {
                    mLanFinishing = true;
                    ButtonDepress(0x44c);
                }
            }
        }

        /// <summary>Set once Peg Party's 30 seconds ran out and the pick was taken.</summary>
        private bool mPartyTimeUp;

        /// <summary>
        /// Peg Party's character select (PeggleParty update, state 1, 0x3bdff8): 30 - the seconds since the state began
        /// goes into the dialog's timer text, each change flashing (and ticking from 5 down); below 0 the master being
        /// looked at is taken and the dialog closes.
        /// </summary>
        private void UpdatePartyTimer()
        {
            if (mLanTimerStart == 0)
            {
                mLanTimerStart = Environment.TickCount64;
            }
            int aLeft = Math.Max(0, LAN_TIME - (int)((Environment.TickCount64 - mLanTimerStart) / 1000));
            if (aLeft != mLanSecondsLeft)
            {
                mLanSecondsLeft = aLeft;
                mLanFlash = 25;
                if (aLeft > 0 && aLeft <= 5)
                {
                    ConsoleUISounds.Play("shot_clock_tick");
                }
            }
            if (mLanFlash > 0)
            {
                mLanFlash--;
            }
            if (aLeft <= 0 && !mPartyTimeUp && !IsScrolling() && !mScrollingOff)
            {
                mPartyTimeUp = true;
                int aPick = GetConsoleShown(0);
                if (aPick < 0 || !CanSelectCharacter(aPick))
                {
                    aPick = mSelCharacters[0] >= 0 ? mSelCharacters[0] : CHARACTER_RANDOM;
                }
                mSelCharacters[0] = aPick;
                ButtonDepress(0x44c);
            }
        }

        /// <summary>Done (or the time up): the final pick goes to the other player (Random rolled here). True when handled.</summary>
        private bool LanDonePressed()
        {
            if (mLanFinishing)
            {
                return false;
            }
            if (!mLanDone)
            {
                int aPick = mSelCharacters[LanLocal];
                if (MenuNav.ControllerActive)
                {
                    int aShown = GetConsoleShown(LanLocal);
                    aPick = aShown >= 0 ? aShown : aPick;
                }
                if (aPick == CHARACTER_RANDOM || aPick < 0)
                {
                    aPick = Math.Abs(SexyUtil.Rand()) % CHARACTER_RANDOM;
                }
                mSelCharacters[LanLocal] = aPick;
                mLanDone = true;
                PlayCharacterSound(aPick);
                LanDuel.SendPick(aPick, true);
                for (int i = 0; i < 0xc; i++)
                {
                    ThunderButton aLocal = GetConsoleButton(LanLocal, i);
                    aLocal.mNavIgnore = true;
                    aLocal.mMouseVisible = false;
                }
            }
            return true;
        }

        /// <summary>
        /// What a column's portrait shows in the VS panel: its pick (the remote one as it comes; on one device the one
        /// being looked at, or the confirmed one), -1 for the coin (Random too).
        /// </summary>
        private int LanPanelCharacter(int theSlot)
        {
            if (!mLan && theSlot == 1 && LocalAwaitingJoin)
            {
                // Player two hasn't joined: the coin.
                return -1;
            }
            int aPicked = mLan ? LanDuel.sPicks[theSlot] : mSelCharacters[theSlot];
            int aChar = mLan ? (theSlot == LanLocal ? GetConsoleShown(theSlot) : aPicked)
                : mLocalDone[theSlot] ? aPicked : GetConsoleShown(theSlot);
            if (mLanReveal > 0)
            {
                // The reveal (0x2e5xxx): every 20 updates the portraits flip between the picks and the coins.
                aChar = (mLanReveal / 20) % 2 == 0 ? aPicked : -1;
            }
            return aChar >= 0 && aChar < CHARACTER_RANDOM ? aChar : -1;
        }

        /// <summary>The online duel's middle and overlays: the names, the VS panel, the READY stamps and the timer.</summary>
        private void DrawLanStatus(Graphics g, int theAlpha)
        {
            DrawLanNames(g, theAlpha);
            DrawLanVs(g, theAlpha);
            for (int aSlot = 0; aSlot < 2; aSlot++)
            {
                if (mLanStamp[aSlot] >= 0)
                {
                    DrawLanStamp(g, aSlot, theAlpha);
                }
            }
            if (mLan)
            {
                DrawLanTimer(g, theAlpha);
            }
        }

        /// <summary>The names over the columns, squeezed to 225, 15 above the first row; yellow once ready.</summary>
        private void DrawLanNames(Graphics g, int theAlpha)
        {
            Font aFont = Res.FONT_OVERLOAD16OUTLINE;
            g.SetFont(aFont);
            for (int aSlot = 0; aSlot < 2; aSlot++)
            {
                ThunderButton aFirst = GetConsoleButton(aSlot, 0);
                ThunderButton aSecond = GetConsoleButton(aSlot, 1);
                int aLeft = aFirst.mX;
                int aRight = aSecond.mX + aSecond.mWidth;
                string aName = VsName(aSlot);
                int aWidth = aFont.StringWidth(aName);
                float aScale = Math.Min(1.0f, 225.0f / Math.Max(1, aWidth));
                int y = aFirst.mY - 15;
                // Player one's from its column's left edge, player two's to its right edge.
                int x = aSlot == 0 ? aLeft : aRight - (int)(aWidth * aScale);
                g.SetColor(SexyUtil.MakeColor(VsDone(aSlot) ? 0xe0e426 : 0xffffff, theAlpha));
                LanDraw.PushScale(g, aScale, aScale, x, y);
                g.DrawString(aName, x, y);
                Graphics.PopTransform();
            }
        }

        /// <summary>The VS panel (0x2df70c), between the columns.</summary>
        private void DrawLanVs(Graphics g, int theAlpha)
        {
            Color aWhite = SexyUtil.MakeColor(0xffffff, theAlpha);
            const int X = 0xb4;
            const int Y = 0x73;
            Image aCoin = ConsoleRes.GetImage("IMAGE_LS_RANDOMLEVEL");
            Image aSize = ConsoleRes.GetImage("IMAGE_CHR_CHARACTER1");
            int aW = aSize?.mWidth ?? 184;
            int aH = aSize?.mHeight ?? 184;
            g.SetColorizeImages(true);
            g.SetColor(aWhite);
            for (int aSlot = 0; aSlot < 2; aSlot++)
            {
                int aChar = LanPanelCharacter(aSlot);
                int y = Y + aSlot * aH;
                if (aChar < 0)
                {
                    if (aCoin != null)
                    {
                        TRect aSrc = aCoin.GetCelRect(0);
                        aSrc.mWidth = Math.Min(aSrc.mWidth, aW);
                        aSrc.mHeight = Math.Min(aSrc.mHeight, aH);
                        g.DrawImage(aCoin, X, y, aSrc);
                    }
                }
                else
                {
                    Image aPortrait = ConsoleRes.GetImage(aChar == 10 ? "IMAGE_CHR_CHARACTER_MARINA" : "IMAGE_CHR_CHARACTER" + (aChar + 1));
                    if (aPortrait != null)
                    {
                        g.DrawImage(aPortrait, X, y, new TRect(0, 0, Math.Min(aW, aPortrait.mWidth), Math.Min(aH, aPortrait.mHeight)));
                    }
                }
            }
            // Across the join: the band's back, the flame trails (additive, clipped to it), the VS.
            TRect aBand = new TRect(X, aH + 0x41, aW, 100);
            Image aBack = ConsoleRes.GetImage("IMAGE_VS_DUELBACK");
            if (aBack != null)
            {
                g.DrawImage(aBack, aBand, new TRect(0, 0, aBack.mWidth, aBack.mHeight));
            }
            Image aFlame = ConsoleRes.GetImage("IMAGE_FLAMETRAIL");
            if (aFlame != null)
            {
                Graphics aClip = g.Create();
                aClip.ClipRect(aBand);
                aClip.SetColorizeImages(true);
                aClip.SetDrawMode(Graphics.DrawMode.DRAWMODE_ADDITIVE);
                for (int i = 0; i < 10; i++)
                {
                    int aBright = 0xff - Math.Abs(mLanFlames[i, 1]);
                    if (aBright <= 0)
                    {
                        continue;
                    }
                    aClip.SetColor(new Color(aBright, aBright, aBright, aBright * theAlpha / 0xff));
                    aClip.DrawImage(aFlame, X + mLanFlames[i, 0], aH + 0x46 + mLanFlames[i, 3]);
                }
            }
            g.SetColor(aWhite);
            Image aVs = ConsoleRes.GetImage("IMAGE_VS_DUEL");
            if (aVs != null)
            {
                g.DrawImage(aVs, aBand, new TRect(0, 0, aVs.mWidth, aVs.mHeight));
            }
            Image aSelector = ConsoleRes.GetImage("IMAGE_DLG_SELECTORFRAME");
            if (aSelector != null)
            {
                LanDraw.DrawStretchedBox(g, new TRect(X - 8, Y - 8, aW + 0x10, aH * 2 + 0x10), aSelector);
            }
        }

        /// <summary>A ready column: the backing at half alpha over it, the READY stamp spinning down onto its middle.</summary>
        private void DrawLanStamp(Graphics g, int theSlot, int theAlpha)
        {
            ThunderButton aFirst = GetConsoleButton(theSlot, 0);
            ThunderButton aSecond = GetConsoleButton(theSlot, 1);
            ThunderButton aLast = GetConsoleButton(theSlot, 0xb);
            int aLeft = aFirst.mX;
            int aTop = aFirst.mY;
            int aWidth = aSecond.mX + aSecond.mWidth - aLeft;
            int aHeight = aLast.mY + aLast.mHeight - aTop;
            g.SetColorizeImages(true);
            g.SetColor(SexyUtil.MakeColor(0xffffff, theAlpha / 2));
            Image aBacking = ConsoleRes.GetImage("IMAGE_LB_BACKING");
            if (aBacking != null)
            {
                LanDraw.DrawStretchedBox(g, new TRect(aLeft - 4, aTop - 4, aWidth + 8, aHeight + 8), aBacking);
            }
            Image aStamp = ConsoleRes.GetImageByPath("images/party/ready");
            if (aStamp == null)
            {
                return;
            }
            int t = mLanStamp[theSlot];
            float aScale = t < 30 ? (30 - t) / 30.0f + 1.15f : 1.15f;
            float anAngle = t < 30 ? (30 - t) * 0.1f : 0;
            g.SetColor(SexyUtil.MakeColor(0xffffff, theAlpha));
            Transform aTransform = new Transform();
            aTransform.Scale(aScale, aScale);
            aTransform.RotateRad(anAngle);
            g.DrawImageTransform(aStamp, aTransform, aLeft + aWidth / 2.0f, aTop + aHeight / 2.0f);
        }

        /// <summary>"Time left to choose: %.2d" at y 540 (OVERLOAD24OUTLINE), with the tick's additive flash growing over it.</summary>
        private void DrawLanTimer(Graphics g, int theAlpha, int theY = 0x21c)
        {
            if (mLanReveal > 0)
            {
                return;
            }
            Font aFont = Res.FONT_OVERLOAD24OUTLINE;
            string aText = SexyAppBase.Loc("Time left to choose: %.2d").Replace("%.2d", mLanSecondsLeft.ToString("D2"));
            int x = mWidth / 2 - aFont.StringWidth(aText) / 2;
            g.SetFont(aFont);
            g.SetColor(SexyUtil.MakeColor(0xffffff, theAlpha));
            g.DrawString(aText, x, theY);
            if (mLanFlash > 0)
            {
                int aGlow = mLanFlash * 0xff / 0x19;
                float aScale = (0x19 - mLanFlash) * 0xff / 0x19 * 0.001f + 1.0f;
                g.PushState();
                g.SetDrawMode(Graphics.DrawMode.DRAWMODE_ADDITIVE);
                g.SetColor(new Color(aGlow, aGlow, aGlow, aGlow * theAlpha / 0xff));
                LanDraw.PushScale(g, aScale, aScale, mWidth * 0.5f, theY - 50);
                g.DrawString(aText, x, theY);
                Graphics.PopTransform();
                g.PopState();
            }
        }
    }
}
#endif
