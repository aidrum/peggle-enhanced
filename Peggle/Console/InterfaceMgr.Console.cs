#if PEGGLE_CONSOLE
using System;
using Microsoft.Xna.Framework;

namespace Sexy
{
    /// <summary>
    /// Port addition (Console edition): the XBLA/PS3 in-game interface, drawn from the HD InterfaceMgr's state (the
    /// fields are the same; the console keeps them 0x10 further on). Board space, one pixel per PC unit, like the
    /// console's (its Board is at PC (0, 0) in its 1186x668 screen, ours at Constants.CONSOLE_PC_ORIGIN).
    /// Functions are the PS3 EBOOT's: 0x1af6c0 the frame (DrawBack), 0x1a98a4 the free-ball display (DrawFront),
    /// 0x1a8294 the balls, 0x1a8870 the fever meter, 0x1a83f4 the free-ball meter, 0x1aaca8/0x1ae364/0x1ad684/
    /// 0x1ac664 the score windows of Adventure, Quick Play, Challenge and Duel, 0x1afc34 the master border.
    /// </summary>
    public partial class InterfaceMgr
    {
        /// <summary>The master border groups (0x1afc34's jump table), by master: Bjorn to Master Hu, then Marina.</summary>
        private static readonly string[] CONSOLE_BORDERS =
        {
            "BJORN", "JIMMY", "KATTUT", "SPLORK", "CLAUDE", "RENF", "TULA", "WARREN", "CINDER", "HU", "MARINA",
        };

        /// <summary>Nights stages' masters (the PS3 table at 0x8f2b00, read by 0x29ed0c).</summary>
        private static readonly int[] CONSOLE_NIGHTS_STAGE_MASTERS = { 0, 1, 5, 2, 3, 4, 6, 8, 7, 9, 10, 11 };

        /// <summary>The fever meter's multiplier bars: their y and the lit pegs each needs (x2, x3, x5, x10).</summary>
        private static readonly int[] CONSOLE_FEVER_BAR_Y = { 0x173, 0x12d, 0xf4, 0xcb };

        private static readonly int[] CONSOLE_FEVER_BAR_PEGS = { 10, 15, 19, 22 };

        private static Image CImg(string theId)
        {
            return ConsoleRes.GetImage(theId);
        }

        /// <summary>
        /// The level's master for its animated scenery, independent of the chosen character.
        /// </summary>
        public int GetConsoleStageMaster()
        {
            // Port addition: the levels the console doesn't have (custom packs, the bonus pages) take a master's
            // scenery each (user, 2026-12-28), by the stage being played.
            int aCurStage = mApp.mCurStage;
            if (StageMgr.IsCustomStage(aCurStage))
            {
                return BJORN;
            }
            BonusPage aPage = StageMgr.GetBonusPage(aCurStage);
            if (aPage != null)
            {
                return GetConsoleBonusStageMaster(aPage, aCurStage - aPage.mFirstStage, mApp.mCurLevel);
            }
            int aStage = mStageNum - mApp.mPlayerInfo.mFirstAdventureStage;
            if (aStage < 0)
            {
                return 0;
            }
            if (ThunderballApp.mGameLevelPack == 1)
            {
                return aStage < CONSOLE_NIGHTS_STAGE_MASTERS.Length ? Math.Min(CONSOLE_NIGHTS_STAGE_MASTERS[aStage], 10) : 0;
            }
            return Math.Min(aStage, 9);
        }

        // Masters in the console's border order (CONSOLE_BORDERS, the character ids).
        private const int BJORN = 0, JIMMY = 1, SPLORK = 3, RENFIELD = 5, TULA = 6, CINDERBOTTOM = 8, HU = 9;

        /// <summary>The Art Contest's levels' masters, in its order: Bucket Revisited, Fun Dead, Caykee, Peggle 3D, Dynamic Two-oh.</summary>
        private static readonly int[] CONSOLE_ART_CONTEST_MASTERS = { BJORN, RENFIELD, HU, CINDERBOTTOM, JIMMY };

        /// <summary>
        /// A bonus page's stage's scenery master: the web demo's levels, Extreme and Holiday 2008 Bjorn's; Dual Shot's
        /// Splork's; Spring Fever's Tula's; the Art Contest's a master per level; WoW its Adventure's (Bjorn, then Splork),
        /// its addon levels Bjorn's.
        /// </summary>
        private static int GetConsoleBonusStageMaster(BonusPage thePage, int thePageStage, int theLevel)
        {
            if (thePage.mOnPeggleRows)
            {
                return BJORN;
            }
            switch (thePage.mLogoCel)
            {
                case GameArrowButton.LOGO_DUALSHOT:
                    return SPLORK;
                case GameArrowButton.LOGO_NIGHTSDLC:
                    if (thePageStage == 0 || thePageStage == 1)
                    {
                        return TULA;
                    }
                    if (thePageStage == 3)
                    {
                        return CONSOLE_ART_CONTEST_MASTERS[Math.Clamp(theLevel, 0, CONSOLE_ART_CONTEST_MASTERS.Length - 1)];
                    }
                    return BJORN;
                case GameArrowButton.LOGO_WOW:
                    if (thePage.HasAdventure && thePageStage < thePage.AdventureStages && thePage.mStageCharacters != null
                        && thePageStage < thePage.mStageCharacters.Length)
                    {
                        return Math.Clamp(thePage.mStageCharacters[thePageStage], 0, 10);
                    }
                    return BJORN;
                default:
                    return BJORN;
            }
        }

        /// <summary>The active character supplies the frame and launcher, as in the other editions.</summary>
        public int GetConsoleMaster() => Math.Clamp(mBoard.mCharacterMgr.GetCurCharacter(), 0, CONSOLE_BORDERS.Length - 1);

        /// <summary>Port: loads a master's border art ahead of a Duel turn swap, so it isn't first read mid-draw.</summary>
        public void PreloadConsoleFrame(int theMaster)
        {
            string aBorder = "IMAGE_IP_" + CONSOLE_BORDERS[Math.Clamp(theMaster, 0, CONSOLE_BORDERS.Length - 1)] + "_";
            CImg(aBorder + "TOP");
            CImg(aBorder + "LEFT");
            CImg(aBorder + "RIGHT");
            CImg(aBorder + "BOTTOM");
        }

        /// <summary>Port addition: the old master whose frame is fading out after a Duel turn swap, or -1.</summary>
        public int GetConsoleFadeMaster()
        {
            if (mFrameFade <= 0 || mFadeCharacter < 0)
            {
                return -1;
            }
            int aMaster = Math.Clamp(mFadeCharacter, 0, CONSOLE_BORDERS.Length - 1);
            return aMaster == GetConsoleMaster() ? -1 : aMaster;
        }

        /// <summary>Port addition: a whole border piece crossfaded with the old master's (GetFrameImage).</summary>
        private Image GetConsoleFrameImage(string theKey, Image theNew, Image theOld)
        {
            if (theNew == null)
            {
                return null;
            }
            TRect aSrc = new TRect(0, 0, theNew.mWidth, theNew.mHeight);
            TRect anOldSrc = theOld != null ? new TRect(0, 0, theOld.mWidth, theOld.mHeight) : aSrc;
            return GetFrameImage("console_" + theKey, theNew, aSrc, Color.White, theOld, anOldSrc, Color.White, out _, out _);
        }

        /// <summary>A master's four border pieces round the board.</summary>
        private static void DrawConsoleBorder(Graphics g, Image theTop, Image theLeft, Image theRight, Image theBottom)
        {
            g.DrawImage(theTop, 0x5d, -0x2e);
            g.DrawImage(theLeft, 0x5d - theLeft.mWidth, -0x2d);
            g.DrawImage(theRight, theTop.mWidth + 0x5d, -0x2d);
            g.DrawImage(theBottom, 0x5d, 0x245);
        }

        // Port addition: the HUD instant replay button's hover fade (0..1), at ThunderButton's rates.
        private float mConsoleReplayOver;

        private void UpdateConsoleReplayHover()
        {
            WidgetManager aManager = mBoard.mWidgetManager;
            bool anOver = false;
            if (aManager != null && aManager.mMouseIn && !MenuNav.ControllerActive && !Main.IsMobile && mButtonCover < 1)
            {
                // (In the board's zoomed space with PC Board Zoom, as the menu button's widget hit test is.)
                int aMouseX = aManager.mLastMouseX, aMouseY = aManager.mLastMouseY;
                WidgetManager.ToZoomSpace(mBoard, ref aMouseX, ref aMouseY);
                CGPoint aPos = mBoard.GetAbsPos();
                anOver = mBoard.mReplayRect.Contains(aMouseX - (int)aPos.x, aMouseY - (int)aPos.y);
            }
            mConsoleReplayOver = Math.Clamp(mConsoleReplayOver + (anOver ? 0.2f : -0.08f), 0, 1);
            // The menu button is only there with the mouse or touch (the PC layout); the pad has Start.
            // (Peg Party has no Ball-o-tron housing: the button sits in its border's round recess, drawn at rest too.)
            mBoard.mMenuButton.SetVisible(UseConsolePCTube);
            // The frame is drawn 2 px right and down (the console's art); PC's frame buttons are painted into the PC
            // layout's art, so there the replay and menu buttons (and what follows the replay rect) move with it.
            // The replay button sits in the console's recess in both (its plate only comes with the replay controls).
            int anOff = UseConsolePCTube ? 2 : 0;
            TRect aReplayWant = mBoard.GetConsoleReplayRect();
            if (mBoard.mReplayRect.mX != aReplayWant.mX || mBoard.mReplayRect.mY != aReplayWant.mY)
            {
                mBoard.mReplayRect = aReplayWant;
                if (mBoard.mReplayDialog.mWidgetManager != null)
                {
                    mBoard.PositionReplayDialog();
                }
            }
            // Peg Party's border has its own round recess: ip/party/left's teal ring is centred on (181.25, 608) in
            // the art, so with the border at (0x5d - 237 + 2, -0x2d + 2) on about (41.5, 565): the 51px button at
            // (17, 539) (tester, 2026-12-26: at (16, 538) it sat left in the ring).
            int aMenuX = LanParty.OnBoard ? 17 : 0xc + anOff;
            int aMenuY = LanParty.OnBoard ? 539 : 0x21c + anOff;
            if (mBoard.mMenuButton.mX != aMenuX || mBoard.mMenuButton.mY != aMenuY)
            {
                mBoard.mMenuButton.Move(aMenuX, aMenuY);
            }
            // The tube's bottom moves with the layout (GetBallBottom), but settled balls aren't moved again until the
            // next animation, so a switch carries them by the difference.
            bool aPCTube = UseConsolePCTube;
            if (mConsolePCTubeLast.HasValue && mConsolePCTubeLast.Value != aPCTube)
            {
                float aShift = aPCTube ? 0x19a - 0x1e0 : 0x1e0 - 0x19a;
                foreach (BallInfo aBall in mBalls)
                {
                    aBall.mY += aShift;
                }
            }
            mConsolePCTubeLast = aPCTube;
        }

        private bool? mConsolePCTubeLast;

        /// <summary>
        /// Port addition: with the mouse or touch the Ball-o-tron takes PC's shorter layout (its tube, glass and
        /// free-ball meters, with the menu button in its housing below); a controller keeps the console's long tube.
        /// The PC art is loaded by path (images/.../*_pc), not listed in resources.txt.
        /// </summary>
        public static bool UseConsolePCTube => !MenuNav.ControllerActive;

        private static Image TubeImg(string theId, string thePCPath, int theCols = 1)
        {
            return (UseConsolePCTube ? ConsoleRes.GetImageByPath(thePCPath, theCols) : null) ?? CImg(theId);
        }

        /// <summary>The frame (0x1af6c0): master border, Ball-o-tron, fever meter, windows, replay button, score panels.</summary>
        public void DrawConsoleFrame(Graphics g)
        {
            LogicMgr aLogic = mBoard.mLogicMgr;
            // Peg Party (0x1a7444 sets the frame to IMAGE_IP_PARTY_* and +0x174): its own border, and 0x1af6c0 then
            // skips the Ball-o-tron, its balls, the fever meter and the replay button, going straight to 0x1aedac.
            bool aParty = LanParty.OnBoard;
            string aBorder = "IMAGE_IP_" + (aParty ? "PARTY" : CONSOLE_BORDERS[GetConsoleMaster()]) + "_";
            Image aTop = CImg(aBorder + "TOP");
            Image aLeft = CImg(aBorder + "LEFT");
            Image aRight = CImg(aBorder + "RIGHT");
            Image aBottom = CImg(aBorder + "BOTTOM");
            g.SetColorizeImages(false);
            g.SetDrawMode(Graphics.DrawMode.DRAWMODE_NORMAL);
            g.Translate(2, 2);
            // Port addition: each border piece is its Duel crossfade with the old master's while one runs.
            int anOldMaster = aParty ? -1 : GetConsoleFadeMaster();
            if (anOldMaster >= 0)
            {
                string anOld = "IMAGE_IP_" + CONSOLE_BORDERS[anOldMaster] + "_";
                aTop = GetConsoleFrameImage("TOP", aTop, CImg(anOld + "TOP"));
                aLeft = GetConsoleFrameImage("LEFT", aLeft, CImg(anOld + "LEFT"));
                aRight = GetConsoleFrameImage("RIGHT", aRight, CImg(anOld + "RIGHT"));
                aBottom = GetConsoleFrameImage("BOTTOM", aBottom, CImg(anOld + "BOTTOM"));
            }
            DrawConsoleBorder(g, aTop, aLeft, aRight, aBottom);
            if (!aParty)
            {
                g.DrawImage(TubeImg("IMAGE_INT_BALLBACK", "images/interface/ballback_pc"), 0x18, 0xb4);
                DrawConsoleBalls(g);
                g.DrawImage(TubeImg("IMAGE_IP_BALLOTRON", "images/ip/ballotron_pc"), -0xe, 0x3e);
                // Port: the console's in both layouts (fevermeter_pc had the replay plate pasted on, showing it at rest
                // and behind Done).
                g.DrawImage(CImg("IMAGE_IP_FEVERMETER"), 0x2ca, 0x3e);
            }
            g.DrawImage(CImg("IMAGE_IP_RWINDOW"), 0x1e8, 0);
            g.DrawImage(CImg("IMAGE_IP_LWINDOW"), 0x6e, 0);
            g.DrawImage(CImg("IMAGE_IP_GOLD_PLATE"), 0xdc, -0x2e);
            g.Translate(-2, -2);

            // The instant replay button (Board+0x1b8, at (0x2e0, 0x21c)), its cover sliding open, and the ring that
            // spins open with it.
            bool aPointerReplay = mBoard.mReplayDialog.mWidgetManager != null && !MenuNav.ControllerActive;
            // Port addition: with a finger the iPad's touch buttons take the replay button's place (Board.Touch.Console.cs).
            if (mBoard.ConsoleTouch)
            {
                mBoard.DrawConsoleTouchButtons(g);
            }
            else if (!aPointerReplay && !LanParty.OnBoard)
            {
                // The pad's glyph: PS3's triangle, XBLA's Y, and so on (ConsolePadArt; the TV remote's CH-).
                Image aReplay = !MenuNav.ControllerActive ? CImg("IMAGE_DLG_PC_INSTANTREPLAY") : ConsolePadArt.ReplayButton();
                TRect aReplayRect = mBoard.mReplayRect;
                bool aReplayDown = mBoard.mReplayPressed && mButtonCover < 1;
                if (UseConsolePCTube)
                {
                    // PC's green button alone in the console's recess: at rest ip/instant_replay (the button with its
                    // ring, 4 px out from the button's rect); the PC sheet (IMAGE_DLG_PC_INSTANTREPLAY, whole) holds its
                    // lit (hover, faded in) and pressed looks. The plate (IMAGE_DLG_REPLAYTOP) only comes as it lifts.
                    Image aSheet = CImg("IMAGE_DLG_PC_INSTANTREPLAY") ?? aReplay;
                    Image aRest = ConsoleRes.GetImageByPath("images/ip/instant_replay");
                    // Under every state: the sheet's cels are the button alone (51x51), without the console's ring.
                    if (aRest != null)
                    {
                        g.DrawImage(aRest, aReplayRect.mX - 4, aReplayRect.mY - 4);
                    }
                    DrawPCLayoutButton(g, aSheet, aReplayRect.mX, aReplayRect.mY, aReplayDown, mConsoleReplayOver);
                }
                else
                {
                    g.DrawImageCel(aReplay, aReplayRect.mX, aReplayRect.mY, aReplayDown ? 1 : 0);
                }
                if (mButtonCover > 0)
                {
                    DrawSlidingCover(g, CImg("IMAGE_INT_BUTTONCOVER"), aReplayRect.mX - 1, aReplayRect.mY - 2, mButtonCover);
                }
                if (mButtonCover < 10 && MenuNav.ControllerActive)
                {
                    Image aSpin = CImg("IMAGE_DLG_REPLAYSPIN");
                    Transform aTransform = new Transform();
                    aTransform.RotateRad(-mButtonCover * 0.2f);
                    g.SetColorizeImages(true);
                    g.SetColor(Color.White);
                    g.SetDrawMode(Graphics.DrawMode.DRAWMODE_NORMAL);
                    g.DrawImageTransform(aSpin, aTransform, (float)(aReplay.mWidth / 2 + 0x2de), 562.0f);
                    g.SetColorizeImages(false);
                }
            }

            if (aParty)
            {
                DrawConsoleParty(g);
                // (The menu button too: it sits in the party border's recess, only with the pointer.)
                DrawConsoleMenuButton(g);
                return;
            }
            DrawConsoleFever(g);
            if (aLogic.mDuelMode)
            {
                DrawConsoleDuel(g);
            }
            else if (mBoard.mGameMode == GameMode.GAMEMODE_ADVENTURE || mBoard.mGameMode == GameMode.GAMEMODE_ADVENTURE_NIGHTS)
            {
                DrawConsoleAdventure(g);
            }
            else if (mBoard.mGameMode == GameMode.GAMEMODE_CHALLENGE)
            {
                DrawConsoleChallenge(g);
            }
            else
            {
                DrawConsoleQuickPlay(g);
            }

            // Last, over the fever lights: the replay bar (HD draws its replay controls from the frame the same way)
            // and the menu button, both part of the frame so they zoom with it (their widgets don't draw themselves).
            if (aPointerReplay)
            {
                mBoard.mReplayDialog.DrawConsoleControls(g);
            }
            DrawConsoleMenuButton(g);
        }

        private void DrawConsoleMenuButton(Graphics g)
        {
            if (mBoard.mPeggleZoom)
            {
                mBoard.mMenuButton.mIsDown = false;
            }
            if (mBoard.mMenuButton.mVisible)
            {
                // Like the replay button: at rest it's the one painted into the Ball-o-tron's housing (ballotron_pc).
                ThunderButton aMenu = mBoard.mMenuButton;
                bool aMenuDown = aMenu.mIsDown && aMenu.mIsOver && !mBoard.mPeggleZoom;
                if (LanParty.OnBoard && !aMenuDown && aMenu.mComponentImage != null)
                {
                    // Party's border has only the empty recess: the button's own resting cel goes in it.
                    g.SetColorizeImages(false);
                    g.DrawImageCel(aMenu.mComponentImage, aMenu.mX, aMenu.mY, 0);
                }
                DrawPCLayoutButton(g, aMenu.mComponentImage, aMenu.mX, aMenu.mY, aMenu.mIsDown && aMenu.mIsOver && !mBoard.mPeggleZoom,
                    (float)aMenu.mOverAlpha);
            }
        }

        /// <summary>
        /// Port addition (PC layout): a PC Nights frame button, whose resting look is painted into the frame: nothing
        /// at rest, cel 0 (lit) faded in by theOver, cel 1 while pressed.
        /// </summary>
        private static void DrawPCLayoutButton(Graphics g, Image theImage, int theX, int theY, bool isDown, float theOver)
        {
            if (theImage == null)
            {
                return;
            }
            if (isDown)
            {
                g.DrawImageCel(theImage, theX, theY, 1);
            }
            else if (theOver > 0)
            {
                g.SetColorizeImages(true);
                g.SetColor(SexyUtil.MakeColor(0xffffff, (int)(255 * Math.Min(theOver, 1.0f))));
                g.DrawImageCel(theImage, theX, theY, 0);
                g.SetColorizeImages(false);
            }
        }

        /// <summary>The ball tube (0x1a8294): plunger, queued balls and the glass, clipped to the tube.</summary>
        private void DrawConsoleBalls(Graphics g)
        {
            Image aGlass = TubeImg("IMAGE_INT_BALLGLASS", "images/interface/rglass_pc");
            Image aBall = CImg("IMAGE_INT_BALL");
            Graphics aClipG = g.Create();
            aClipG.ClipRect(0, 0x5c, 0x32, aGlass.mHeight);
            aClipG.DrawImage(CImg("IMAGE_INT_PLUNGER"), 0x1e - 2, GetBallBottom() + 0x11);
            int aVisible = GetNumVisibleBalls();
            for (int i = 0; i < aVisible; i++)
            {
                aClipG.DrawImage(aBall, 0x1e, (int)mBalls[i].mY);
            }
            aClipG.DrawImage(aGlass, 3, 0x5c);
        }

        /// <summary>The fever meter (0x1a8870): 25 lights stacked up from y 509, the multiplier bars and the fever glow.</summary>
        private void DrawConsoleFever(Graphics g)
        {
            int aLit = 0x19 - mBoard.mLogicMgr.mGoalPegs.Count;
            int aCount = aLit;
            if (mFeverBlink != 0 && mFeverBlinkPos != -1 && mFeverBlinkPos < aLit && mFeverBlink / 0x1e % 2 == 0 && mFeverCount == 0)
            {
                aCount = mFeverBlinkPos;
            }
            int aRunner = mFeverLightCount < 0 || mFeverBlink > 0 ? -1 : mFeverLight;
            int aLimit = mFeverStart == -1 ? 1000 : mFeverStart;
            if (mFeverBlink > 0)
            {
                aLimit = mFeverBlinkPos;
            }
            Image aBottom = CImg("IMAGE_INT_FEVERMETERBOTTOM");
            Image aMid = CImg("IMAGE_INT_FEVERMETER");
            Image aTop = CImg("IMAGE_INT_FEVERMETERTOP");
            int y = 0x1fd;
            for (int i = 0; i < aCount && i < 0x19; i++)
            {
                Image anImage = i == 0 ? aBottom : i == 0x18 ? aTop : aMid;
                g.DrawImage(anImage, 0x2e1, y);
                bool aGlow = i == aRunner || aLimit <= i;
                int aBright = 0xaa;
                if (mFeverCount != 0 && mFeverLights[i] != 0)
                {
                    aGlow = true;
                    aBright = mFeverLights[i] * 0xaa / 0x14;
                }
                if (aGlow)
                {
                    g.SetColorizeImages(true);
                    g.SetDrawMode(Graphics.DrawMode.DRAWMODE_ADDITIVE);
                    g.SetColor(new Color(aBright, aBright, aBright));
                    g.DrawImage(anImage, 0x2e1, y);
                    g.SetColorizeImages(false);
                    g.SetDrawMode(Graphics.DrawMode.DRAWMODE_NORMAL);
                }
                y -= 0xe;
            }
            g.SetDrawMode(Graphics.DrawMode.DRAWMODE_NORMAL);
            g.SetColorizeImages(false);
            Image aBars = CImg("IMAGE_INT_FEVERBARS");
            Image aLites = CImg("IMAGE_INT_FEVERBARLITES");
            for (int i = 0; i < 4; i++)
            {
                g.DrawImageCel(aBars, 0x2de, CONSOLE_FEVER_BAR_Y[i], i);
                if (CONSOLE_FEVER_BAR_PEGS[i] <= aLit)
                {
                    bool aShow;
                    if (mFeverCount == 0)
                    {
                        aShow = true;
                        if (i == 3 || aLit < CONSOLE_FEVER_BAR_PEGS[i + 1])
                        {
                            aShow = mFeverMultBlink / 0xf % 2 == 0;
                        }
                    }
                    else
                    {
                        aShow = i == 0 || i == 3;
                        if (mFeverCount / 0x14 % 2 != 0)
                        {
                            aShow = !aShow;
                        }
                    }
                    if (aShow)
                    {
                        g.DrawImageCel(aLites, 0x2ea, CONSOLE_FEVER_BAR_Y[i] + 2, i);
                    }
                }
            }
            if (mFeverCount != 0)
            {
                g.SetDrawMode(Graphics.DrawMode.DRAWMODE_ADDITIVE);
                g.SetColorizeImages(true);
                g.SetColor(new Color(0x96, 0x96, 0x96));
                int aBits = FEVER_GLOW_BITS[(mFeverCount / 10 + 5) % 6];
                string[] aGlows = { "IMAGE_INT_FEVERGLOW1", "IMAGE_INT_FEVERGLOW2", "IMAGE_INT_FEVERGLOW3" };
                for (int b = 2; b >= 0; b--)
                {
                    if ((aBits & (1 << b)) != 0)
                    {
                        Image aGlow = CImg(aGlows[b]);
                        g.DrawImage(aGlow, 0x2f7 - aGlow.mWidth / 2, 0x7e - aGlow.mHeight / 2);
                    }
                }
                int aBright = aBits * 0xff / 7;
                g.SetColor(new Color(aBright, (aBright << 7) / 0xff, aBright * 0x50 / 0xff));
                g.DrawImage(CImg("IMAGE_INT_FEVERGLOW"), 0x2aa, 0x31);
                g.SetDrawMode(Graphics.DrawMode.DRAWMODE_NORMAL);
                g.SetColorizeImages(false);
            }
        }

        /// <summary>The free-ball meters either side of the tube (0x1a83f4): 25k, 50k, 50k tiers, the right one mirrored.</summary>
        private void DrawConsoleShotMeter(Graphics g)
        {
            Image aMeter = TubeImg("IMAGE_INT_FREEBALLMETER", "images/interface/rightprogressbar_pc", 3);
            int aCelH = aMeter.mHeight;
            bool aBlinkOff = mShotMeterBlink != 0 && mShotMeterBlink / 0x1e % 2 == 1 && mShotMeterBlink < 0x8c;
            int aValue = mShotMeterDisp;
            int aRange;
            int aFullCel = -1;
            int aFillCel;
            if (aValue < 0x61a9)
            {
                aRange = 25000;
                aFillCel = 0;
            }
            else if (aValue < 0x124f9)
            {
                aValue -= 25000;
                aRange = 50000;
                aFullCel = 0;
                aFillCel = 1;
            }
            else if (aValue < 0x1e849)
            {
                aValue -= 75000;
                aRange = 50000;
                aFullCel = 1;
                aFillCel = 2;
            }
            else
            {
                aValue = 0;
                aRange = 25000;
                aFullCel = 2;
                aFillCel = 2;
            }
            if (aFullCel >= 0 && !aBlinkOff)
            {
                TRect aFull = aMeter.GetCelRect(aFullCel);
                g.DrawImage(aMeter, 5, 0xa5, aFull);
                g.DrawImageMirror(aMeter, 0x3b, 0xa5, aFull, true);
            }
            int aFill = aCelH * aValue / aRange;
            if (aFill < 1)
            {
                return;
            }
            aFill = Math.Min(aFill, aCelH);
            int aTopY = aCelH + 0xa5 - aFill;
            TRect aRect = aMeter.GetCelRect(aFillCel);
            aRect.mY = aCelH - aFill;
            aRect.mHeight = aFill;
            g.DrawImage(aMeter, 5, aTopY, aRect);
            g.DrawImageMirror(aMeter, 0x3b, aTopY, aRect, true);
            Image aCap = TubeImg("IMAGE_INT_FREEBALLMETERTOP", "images/interface/rpbtop_pc", 3);
            TRect aCapRect = aCap.GetCelRect(aFillCel);
            int aCapY = aTopY - aCap.mHeight;
            // The cap stays inside the meter's own rows.
            Graphics aClipG = g.Create();
            aClipG.ClipRect(0, 0xa5, 0x80, aCelH);
            aClipG.DrawImage(aCap, 5, aCapY, aCapRect);
            aClipG.DrawImageMirror(aCap, 0x3b, aCapY, aCapRect, true);
        }

        /// <summary>The free-ball meter, the balls-left count and the free-ball/points light-up (0x1a98a4).</summary>
        public void DrawConsoleFront(Graphics g)
        {
            LogicMgr aLogic = mBoard.mLogicMgr;
            // Peg Party (+0x174): no free-ball meter (0x1a83f4) and no balls-left count, only the light-up.
            bool aParty = LanParty.OnBoard;
            if (!aParty)
            {
                DrawConsoleShotMeter(g);
            }
            g.SetDrawMode(Graphics.DrawMode.DRAWMODE_NORMAL);
            g.SetColorizeImages(false);
            if (!aParty && (mBallCountBlink == 0 || mBallCountBlink / 0x1e % 2 == 0) && mShotMeterBlink < 1)
            {
                g.SetFont(ConsoleRes.GetFontById("BALLSLEFT"));
                g.SetColor(Color.White);
                string aText = aLogic.mBallsLeft[aLogic.mCurPlayer].ToString();
                g.DrawString(aText, 0x29 - g.GetFont().StringWidth(aText) / 2, 0x8e);
            }
            // Peg Party has no Ball-o-tron, so no light-up over where it would be (the sound still plays).
            if (mShotMeterBlink == 0 || aParty)
            {
                return;
            }
            int aFrame = mShotMeterBlink / 0xf;
            bool canFreeBall = !LanParty.OnBoard && (mBoard.mTrophyInfo == null || !mBoard.mTrophyInfo.mNoFreeballs);
            Image anImage = !canFreeBall || aFrame / 4 % 2 == 1 ? CImg("IMAGE_INT_FBPOINTS") : CImg("IMAGE_INT_FBFREEBALL");
            int aColor;
            int aTier;
            if (mShotMeterScore < 75000 || aLogic.mDuelMode)
            {
                aColor = 0x88ff88;
                aTier = 0;
            }
            else if (mShotMeterScore < 0x1e848)
            {
                aColor = 0xff44ff;
                aTier = 1;
            }
            else
            {
                aColor = 0xffff44;
                aTier = 2;
            }
            int aFadePos = aFrame - 0x14;
            int aCol = aFrame % 2;
            if (aFadePos >= 0)
            {
                aFadePos = mShotMeterBlink - 300;
                aCol = 1;
                anImage = canFreeBall ? CImg("IMAGE_INT_FBFREEBALL") : CImg("IMAGE_INT_FBPOINTS");
            }
            int anAlpha = 0xff;
            if (mShotMeterBlink < 10)
            {
                g.SetColorizeImages(true);
                g.SetColor(SexyUtil.MakeColor(0xffffff, mShotMeterBlink * 0xff / 10));
            }
            else if (aFadePos > 0x3c)
            {
                int aFade = 0xff - (aFadePos - 0x3c) * 0xff / 0x14;
                if (aFade < 0)
                {
                    return;
                }
                g.SetColorizeImages(true);
                g.SetColor(SexyUtil.MakeColor(0xffffff, aFade));
                anAlpha = aFade * aFade / 0xff;
            }
            Transform aTransform = new Transform();
            Image aLightUp = CImg("IMAGE_INT_FBLIGHTUP");
            g.DrawImageTransform(aLightUp, aTransform, aLightUp.GetCelRect(aTier), 39.0f, 125.0f);
            g.DrawImageTransform(anImage, aTransform, anImage.GetCelRect(aCol, aTier), 39.0f, 125.0f);
            g.SetDrawMode(Graphics.DrawMode.DRAWMODE_ADDITIVE);
            g.SetColorizeImages(true);
            int aGlowAlpha = aCol != 0 ? (anAlpha * 0xff - anAlpha) / 0xff : (anAlpha << 7) / 0xff;
            g.SetColor(SexyUtil.MakeColor(aColor, aGlowAlpha));
            g.DrawImage(CImg("IMAGE_INT_FBGLOW"), -0x3e, 0x14);
            g.SetDrawMode(Graphics.DrawMode.DRAWMODE_NORMAL);
            g.SetColorizeImages(false);
        }

        /// <summary>The blinking highlight behind a score that just changed (0x1a81a4).</summary>
        private void DrawConsoleScoreBlink(Graphics g)
        {
            Image aHilight = CImg("IMAGE_INT_SCOREHILIGHT");
            if (mScoreBlink[0] > 0 && mScoreBlink[0] / 0xf % 2 == 0)
            {
                g.DrawImage(aHilight, 0x71, 2);
            }
            if (mScoreBlink[1] > 0 && mScoreBlink[1] / 0xf % 2 == 0)
            {
                g.DrawImage(aHilight, 0x1ec, 2);
            }
        }

        /// <summary>A window's first line (0x1a809c): FONT_SMALL_DISP at x 0x80 (0x7a when wide), the right window 0x17c on.</summary>
        private static void DrawConsoleLabel(Graphics g, string theText, bool theLeft)
        {
            g.SetFont(Res.FONT_SMALL_DISP);
            g.SetColor(Color.White);
            int aWidth = g.GetFont().StringWidth(theText);
            int x = (theLeft ? 0 : 0x17c) + (aWidth > 0x4b ? 0x7a : 0x80);
            // Port addition: a translation longer than the console's English squeezes sideways to clear the score.
            const int MAX_WIDTH = 0x4b;
            if (aWidth > MAX_WIDTH)
            {
                g.SetScale(MAX_WIDTH / (float)aWidth, 1.0f, x, 0x14);
            }
            g.DrawString(theText, x, 0x14);
            if (aWidth > MAX_WIDTH)
            {
                g.SetScale(1.0f, 1.0f, x, 0x14);
            }
        }

        /// <summary>A window's second line (0x1a8fc0): like the first, at y 0x23, squeezed to 170 wide when longer.</summary>
        private static void DrawConsoleLabel2(Graphics g, string theText, bool theLeft, int theOffsetX)
        {
            g.SetFont(Res.FONT_SMALL_DISP);
            g.SetColor(Color.White);
            int aWidth = g.GetFont().StringWidth(theText);
            int x = (theLeft ? 0 : 0x17c) + (aWidth > 0x4b ? 0x7a : 0x80);
            float aScale = aWidth < 0xab ? 1.0f : 170.0f / aWidth;
            if (aScale != 1.0f)
            {
                g.SetScale(aScale, aScale, x + theOffsetX, 35.0f);
            }
            g.DrawString(theText, x, 0x23);
            if (aScale != 1.0f)
            {
                g.SetScale(1.0f, 1.0f, x + theOffsetX, 35.0f);
            }
        }

        /// <summary>A window's score (0x1a80a0): FONT_SCORE_DISP right-aligned at 0x127 (300 when over 100 wide).</summary>
        private static void DrawConsoleScore(Graphics g, int theScore, bool theLeft)
        {
            g.SetFont(Res.FONT_SCORE_DISP);
            g.SetColor(Color.White);
            string aText = SexyUtil.CommaSeperate(theScore);
            int aWidth = g.GetFont().StringWidth(aText);
            int x = (theLeft ? 0 : 0x177) + (aWidth > 100 ? 300 : 0x127);
            g.DrawString(aText, x - aWidth, 0x1c);
        }

        /// <summary>
        /// Adventure: the stage and level score left; right, PC Nights' (0x464610) "Total Score" with the adventure
        /// total, only once there is one (so it's empty at first). No Ace Score, which only the mobile marquee rotated in.
        /// </summary>
        private void DrawConsoleAdventure(Graphics g)
        {
            DrawConsoleScoreBlink(g);
            int aStage = mStageDisp - mApp.mPlayerInfo.mFirstAdventureStage;
            StageInfo anInfo = mApp.mStageMgr.GetStageInfo(mStageDisp - 1);
            string aLabel = anInfo != null && !string.IsNullOrEmpty(anInfo.mCustomName) ? anInfo.mCustomName : ConsoleStrings.Get("Stage");
            DrawConsoleLabel(g, aLabel, true);
            DrawConsoleLabel2(g, aStage + "-" + mLevelDisp, true, 0xc);
            DrawConsoleScore(g, mDispScore[0], true);
            if (mAdventureScore > 0)
            {
                DrawConsoleLabel(g, ConsoleStrings.Get("small_total_score0"), false);
                DrawConsoleLabel2(g, ConsoleStrings.Get("small_total_score1"), false, 0);
                DrawConsoleScore(g, mAdventureScore, false);
            }
        }

        /// <summary>Quick Play and the demo (0x1ae364): "Quick Score" (or "Demo") left, the level's top score right.</summary>
        private void DrawConsoleQuickPlay(Graphics g)
        {
            DrawConsoleScoreBlink(g);
            if (mBoard.mGameMode == GameMode.GAMEMODE_DEMO)
            {
                DrawConsoleLabel(g, ConsoleStrings.Get("Demo"), true);
            }
            else
            {
                DrawConsoleLabel(g, ConsoleStrings.Get("small_quick_score0"), true);
                DrawConsoleLabel2(g, ConsoleStrings.Get("small_quick_score1"), true, 0);
            }
            DrawConsoleScore(g, mDispScore[0], true);
            // The right window follows PC Nights (0x464280) rather than the console's "Top Score (Local)".
            DrawConsoleLabel(g, ConsoleStrings.Get("Top Score"), false);
            if (mBoard.mGameMode == GameMode.GAMEMODE_QUICKPLAY)
            {
                // Quick Play: "Top Score" and "Ace Score" rows, each value small and right-aligned at 0x2a6.
                DrawConsoleLabel2(g, ConsoleStrings.Get("Ace Score"), false, 0);
                g.SetFont(Res.FONT_SMALL_DISP);
                g.SetColor(Color.White);
                string aTop = SexyUtil.CommaSeperate(mTopScore);
                g.DrawString(aTop, 0x2a6 - g.GetFont().StringWidth(aTop), 0x14);
                string aLevelName = SexyUtil.GetFileName(mBoard.mLevelName, true);
                LevelInfo aLevel = aLevelName.Length == 0 ? null : mApp.mStageMgr.GetLevelInfoByName(aLevelName);
                if (aLevel != null)
                {
                    string anAce = SexyUtil.CommaSeperate(aLevel.mAceScore);
                    g.DrawString(anAce, 0x2a6 - g.GetFont().StringWidth(anAce), 0x23);
                }
            }
            else if (mTopScore > 0)
            {
                // Demo (and any other mode here): the record holder's name under the label, the big top score.
                DrawConsoleLabel2(g, mTopScoreName, false, 0);
                DrawConsoleScore(g, mTopScore, false);
            }
        }

        /// <summary>PS3 Party score windows (0x1aedac): balls remaining on the left, score on the right.
        /// Enhanced retains the normal Ball-o-tron and fever meter alongside Party's pods.</summary>
        private void DrawConsoleParty(Graphics g)
        {
            DrawConsoleScoreBlink(g);
            int balls = mBoard.mLogicMgr.mBallsLeft[0];
            if (balls == 1)
            {
                g.SetFont(Res.FONT_OVERLOAD24GRAD1); g.SetColor(Color.White);
                string text = ConsoleStrings.Get("Last Ball!");
                g.DrawString(text, 300 - g.GetFont().StringWidth(text), 0x2d);
            }
            else
            {
                DrawConsoleLabel(g, ConsoleStrings.Get("small_balls_left_0"), true);
                DrawConsoleLabel2(g, ConsoleStrings.Get("small_balls_left_1"), true, 0);
                DrawConsoleScore(g, balls, true);
            }
            DrawConsoleLabel(g, ConsoleStrings.Get("Score"), false);
            DrawConsoleScore(g, mDispScore[0], false);
        }

        /// <summary>Challenge (0x1ad684): the challenge and "Score" left; the trophy, or the lives left, right.</summary>
        private void DrawConsoleChallenge(Graphics g)
        {
            DrawConsoleScoreBlink(g);
            TrophyInfo aTrophy = mBoard.mTrophyInfo;
            DrawConsoleLabel2(g, ConsoleStrings.Get("Score"), true, 0);
            if (aTrophy != null)
            {
                DrawConsoleLabel(g, GetChallengeTitle(aTrophy), true);
                if (aTrophy.mLives < 2)
                {
                    DrawConsoleLabel(g, aTrophy.mName, false);
                    DrawConsoleLabel2(g, aTrophy.mSmallDesc, false, 0);
                }
                else if (mBoard.mTrophyLives == 1)
                {
                    DrawConsoleLabel(g, ConsoleStrings.Get("Last Life"), false);
                }
                else
                {
                    DrawConsoleLabel(g, ConsoleStrings.Get("Lives: %d").Replace("%d", mBoard.mTrophyLives.ToString()), false);
                }
            }
            DrawConsoleScore(g, mDispScore[0], true);
        }

        /// <summary>Duel (0x1ac664): each player's name, balls and score, the one to play highlighted.</summary>
        private void DrawConsoleDuel(Graphics g)
        {
            LogicMgr aLogic = mBoard.mLogicMgr;
            bool hide = aLogic.mState == LogicMgr.STATE_AIMING && aLogic.mStateCount < 0x50 && aLogic.mStateCount / 0xf % 2 == 0;
            if (aLogic.mState != LogicMgr.STATE_AIMING)
            {
                DrawConsoleScoreBlink(g);
            }
            if (!hide)
            {
                g.DrawImage(CImg("IMAGE_INT_SCOREHILIGHT"), aLogic.mCurPlayer == 0 ? 0x71 : 0x1ec, 2);
            }
            for (int i = 0; i < 2; i++)
            {
                DrawConsoleLabel(g, aLogic.mPlayerNames[i], i == 0);
                DrawConsoleLabel2(g, ConsoleStrings.Get("Balls %d").Replace("%d", aLogic.mBallsLeft[i].ToString()), i == 0, 0);
                DrawConsoleScore(g, mDispScore[i], i == 0);
            }
        }
    }
}
#endif
