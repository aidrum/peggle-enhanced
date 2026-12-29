#if PEGGLE_CONSOLE
using System;
using Microsoft.Xna.Framework;

namespace Sexy
{
    /// <summary>
    /// PS3 StoryScreen (draw 0x3ffc3c, ctor 0x402964) and NightsStoryScreen (draw 0x396120,
    /// ctor 0x3979f8). Enhanced still chooses the stories and the screen that follows them.
    /// The console types its story in PC space, beside a framed 184px portrait, rather than
    /// using the mobile screen's large cutout portrait and NEXT button.
    /// </summary>
    public partial class StoryScreen : INavHandler
    {
        private readonly TRect[] mConsoleStoryRects = new TRect[2];
        private readonly ConsoleStoryText[] mConsoleStoryText = new ConsoleStoryText[2];
        private readonly ScrollWidget[] mConsoleStoryScroll = new ScrollWidget[2];

        private static readonly int[] sConsoleStoryColors =
        {
            0x88ffff, 0x88ff88, 0xffff88, 0xa080ff, 0x88ccff,
            0xffaa44, 0xff88ff, 0xff4444, 0x00ff00, 0xb6bcd6, 0xffffff
        };
        private static readonly string[] sConsoleStoryPowers =
        {
            "Super Guide", "Multiball", "Pyramid", "Space Blast", "Flippers",
            "Spooky Ball", "Flower Power", "Lucky Spin", "Fireball", "Zen Ball"
        };

        private bool ConsoleNights => ThunderballApp.mGameLevelPack == 1;
        private int ConsoleStage => mStage - mApp.mPlayerInfo.mFirstAdventureStage;

        private int ConsoleStoryCharacter(int thePart)
        {
            int aChar = SexyUtil.GetAdventureCharacter(ConsoleStage, ThunderballApp.mGameLevelPack);
            int aText = ConsoleNights ? thePart + 1 : mStoryIndex;
            if (ConsoleNights && ThunderballApp.mBonusAdventure != null &&
                mApp.mPlayerInfo.GetmAdventureWinCount() > 0 && mStageInfo.mStoryText[3].Count > 0)
            {
                aText += 2;
            }
            // In the console cfg, each half may name a different speaker. Enhanced's cfg keeps
            // the master override on StageDialog 1; honor either without replacing its stories.
            var aMaster = mStageInfo.mStoryText[0];
            if (aMaster.Count > 0 && aMaster[0].mParam >= 0) aChar = aMaster[0].mParam;
            if (ConsoleNights && mStageInfo.mStoryText[aText].Count > 0 &&
                mStageInfo.mStoryText[aText][0].mParam >= 0)
            {
                aChar = mStageInfo.mStoryText[aText][0].mParam;
            }
            return Math.Clamp(aChar, 0, 10);
        }

        private void LayoutConsoleText()
        {
            mTypingText.mFont = Res.FONT_STAGE;
            int aPortraitWidth = ConsoleRes.GetImage("IMAGE_CHR_CHARACTER1").mWidth;
            if (ConsoleNights)
            {
                mConsoleStoryRects[0] = new TRect(aPortraitWidth + 90, 130, 800 - aPortraitWidth - 170, 170);
                mConsoleStoryRects[1] = new TRect(90, 335, 800 - aPortraitWidth + 4, 150);
                mAreaEffect.mPos = new SexyVector2(70 + aPortraitWidth / 2, 120 + aPortraitWidth / 2);
                mAreaEffect.mWidth = aPortraitWidth;
                mAreaEffect.mHeight = aPortraitWidth;
            }
            else
            {
                mConsoleStoryRects[0] = new TRect(aPortraitWidth + 73, ConsoleStage == 0 ? 190 : 160,
                    750 - aPortraitWidth - 73, 170);
            }
            for (int i = 0; i < (ConsoleNights ? 2 : 1); i++)
            {
                TRect aRect = mConsoleStoryRects[i];
                ConsoleStoryText aText = new ConsoleStoryText(this, i);
                aText.Resize(0, 0, aRect.mWidth, Math.Max(aRect.mHeight, aText.Measure()));
                ScrollWidget aScroll = new ScrollWidget();
                aScroll.SetScrollMode(aText.mHeight > aRect.mHeight ? ScrollWidget.ScrollMode.Vertical : ScrollWidget.ScrollMode.Disabled);
                aScroll.Resize(Constants.CONSOLE_PC_ORIGIN_X + aRect.mX, Constants.CONSOLE_PC_ORIGIN_Y + aRect.mY,
                    aRect.mWidth, aRect.mHeight);
                aScroll.AddWidget(aText);
                AddWidget(aScroll);
                mConsoleStoryText[i] = aText;
                mConsoleStoryScroll[i] = aScroll;
            }
        }

        private void InitConsole()
        {
            mContinueLink.SetVisible(false);
            mOkButton.SetVisible(true); // 0x4009ec / 0x397530: Continue is available while the text types.
            mOkButton.mX = -100 - mOkButton.mWidth;
            mDreamStep = 0;
            mDreamFade = 0;
            if (mIsWin)
            {
                mOkButtonY = 534;
                mOkButton.mY = mOkButtonY;
            }
        }

        /// <summary>The console's 20-tick wait, portrait fade and punctuation pauses.</summary>
        private void UpdateConsole()
        {
            ConsoleMural.Update();
            if (mInDreamTransition) return;
            if (mOkButton.mVisible && mOkButton.mX < mOkButtonX)
            {
                mOkButton.Move(Math.Min(mOkButton.mX + 30, mOkButtonX), mOkButtonY);
            }
            if (mIsWin)
            {
                UpdateWin();
                return;
            }
            if (ConsoleNights && mDreamStep == 2 && Dreams) mAreaEffect.Update();
            MarkDirty();
            if (mTypingDone || mTypingText == null) return;
            if (mTypingDelay > 0)
            {
                if (--mTypingDelay == 0)
                {
                    mDreamFade = 1;
                    mDreamStep++;
                    mTypingText.mDelay = 20;
                    if (ConsoleNights && mDreamStep == 2)
                    {
                        if (Dreams) mApp.PlaySample(Res.SOUND_STAGE_DREAMY_IN);
                        else
                        {
                            mDreamFade = 0;
                            FinishDreamCurves();
                        }
                    }
                }
                return;
            }
            if (ConsoleNights && mDreamStep == 2 && Dreams &&
                mDreamAlpha.IncInVal() && mDreamAmp.IncInVal() && mDreamPhase.IncInVal()) return;
            if (mDreamFade > 0 && ++mDreamFade >= 20) mDreamFade = 0;
            // This is the data/typing controller. The two text views below render its halves;
            // it is deliberately not a child widget, so it updates exactly once here.
            mTypingText.Update();
            for (int i = 0; i < (ConsoleNights ? 2 : 1); i++)
            {
                ConsoleStoryText aText = mConsoleStoryText[i];
                if (aText.NumChars <= 0) continue;
                int aHeight = aText.Measure(aText.NumChars);
                int aLine = Res.FONT_STAGE.GetLineSpacing();
                mConsoleStoryScroll[i].ScrollRectIntoView(new TRect(0, Math.Max(0, aHeight - aLine), aText.mWidth, aLine), false);
            }
            mTypingDone = mTypingText.IsDone() && (!ConsoleNights || mDreamStep >= 2);
        }

        private void DrawConsole(Graphics g)
        {
            // The PS3's story screen (sized to the whole window, 0x29d5ec) draws no fill: the mural shows around it.
            ConsoleMural.Draw(g, this);
            if (mIsWin)
            {
                DrawConsoleWin(g);
                return;
            }
            if (mInDreamTransition)
            {
                if (mDreamImage != null)
                {
                    double aTime = (GlobalStaticVars.gSexyAppBase.mUpdateCount - mDreamStartTime) / 100.0;
                    if (aTime <= mTransitionAlpha.mInMax)
                    {
                        g.PushState();
                        g.SetColorizeImages(true);
                        g.SetColor(SexyUtil.MakeColor(0xffffff, (int)(mTransitionAlpha.GetOutVal(aTime) * 255)));
                        MiscEffectUtil.DrawDreamImage(g, mDreamImage, 15, 120, aTime, 0, 0,
                            mTransitionAmp, mTransitionPhase, 2, 6);
                        g.PopState();
                    }
                }
                return;
            }
            g.PushState();
            g.Translate(Constants.CONSOLE_PC_ORIGIN_X, Constants.CONSOLE_PC_ORIGIN_Y);
            BigMenuButton.DrawStretchedBox(g, ConsoleNights ? new TRect(0, 0, 800, 580) : new TRect(10, -4, 780, 565),
                ConsoleRes.GetImage("IMAGE_DLG_DIALOGBOX"));
            if (mStageInfo != null)
            {
                DrawConsoleHeading(g);
                int x = ConsoleNights ? 70 : 53;
                int y = ConsoleNights ? 120 : ConsoleStage == 0 ? 180 : 150;
                int aParts = ConsoleNights ? 2 : 1;
                for (int i = 0; i < aParts && i < mDreamStep; i++)
                {
                    int anAlpha = mDreamFade > 0 && i == mDreamStep - 1 ? mDreamFade * 255 / 20 : 255;
                    TRect aTextRect = mConsoleStoryRects[i];
                    aTextRect.Inflate(10, 10);
                    // Nights' lower panel begins 10px farther left than its text.
                    if (ConsoleNights && i == 1) { aTextRect.mX -= 10; aTextRect.mWidth += 20; }
                    g.SetColorizeImages(true);
                    g.SetColor(SexyUtil.MakeColor(0, anAlpha / 2));
                    BigMenuButton.DrawStretchedBox(g, aTextRect, ConsoleRes.GetImage("IMAGE_DLG_TEXTRECT"));
                    g.SetColor(SexyUtil.MakeColor(0xffffff, anAlpha));
                    Image aPortrait = ConsolePortrait(i);
                    if (aPortrait != null)
                    {
                        if (ConsoleNights && i == 1 && Dreams)
                        {
                            g.SetColor(SexyUtil.MakeColor(0xffffff, (int)((double)mDreamAlpha * 255)));
                            g.PushState();
                            g.ClipRect(x, y, aPortrait.mWidth, aPortrait.mHeight);
                            MiscEffectUtil.DrawDreamImage(g, aPortrait, 25, 20, mDreamAlpha.mInVal, x, y, mDreamAmp, mDreamPhase, 2, 2.5f);
                            g.PopState();
                        }
                        else g.DrawImage(aPortrait, x, y);
                        BigMenuButton.DrawStretchedBox(g, new TRect(x - 8, y - 8, aPortrait.mWidth + 16, aPortrait.mHeight + 16),
                            ConsoleRes.GetImage("IMAGE_DLG_BLUEFRAME"));
                    }
                    g.SetColorizeImages(false);
                }
                if (!ConsoleNights && ConsoleStage != 0 && ThunderballApp.mBonusAdventure == null) DrawConsoleMasters(g);
                if (ConsoleNights)
                {
                    mAreaEffect.Draw(g);
                    mAreaEffect.DrawOverlay(g);
                }
            }
            g.PopState();
        }

        private Image ConsolePortrait(int thePart)
        {
            int aChar = ConsoleStoryCharacter(thePart);
            if (ConsoleNights && ConsoleStage == BjornStage - mApp.mPlayerInfo.mFirstAdventureStage)
                return ConsoleRes.GetImage(thePart == 0 ? "IMAGE_CHR_CHARACTER_ADV12" : "IMAGE_CHR_CHARACTER_NEW1");
            if (aChar == 10) return ConsoleRes.GetImage("IMAGE_CHR_CHARACTER_MARINA");
            return ConsoleRes.GetImage((ConsoleNights && thePart == 1 ? "IMAGE_CHR_CHARACTER_NEW" : "IMAGE_CHR_CHARACTER") + (aChar + 1));
        }

        private void DrawConsoleHeading(Graphics g)
        {
            g.SetFont(Res.FONT_OVERLOAD24OUTLINE);
            g.SetColor(SexyUtil.MakeColor(0xddddff));
            string aStage = ConsoleStage >= 0 && ConsoleStage < gNumberWords.Length
                ? CFormat.StrFormat(SexyAppBase.Loc("Stage %S"), SexyAppBase.Loc(gNumberWords[ConsoleStage]))
                : CFormat.StrFormat(SexyAppBase.Loc("Stage %d"), ConsoleStage + 1);
            int aCenter = ConsoleNights ? 400 : Constants.ScreenWidth / 2 - Constants.CONSOLE_PC_ORIGIN_X;
            g.DrawString(aStage, aCenter - g.GetFont().StringWidth(aStage) / 2, 45);
            g.SetColor(Color.White);
            string aWisdom = mStageInfo.mStoryText[0].Count > 0 ? mStageInfo.mStoryText[0][0].mText : "";
            if (!ConsoleNights && mStoryIndex != 1) aWisdom = SexyAppBase.Loc("A few choice words of\nPeggle Wisdom");
            g.WriteWordWrapped(new TRect(80, ConsoleNights ? 58 : 70, 640, 0), aWisdom, 30, 0);
        }

        private void DrawConsoleMasters(Graphics g)
        {
            Image aChars = ConsoleRes.GetImage("IMAGE_CHR_CHARACTERS");
            Image aShadows = ConsoleRes.GetImage("IMAGE_CHR_CHARACTERSHADOWS");
            if (aChars == null || aShadows == null) return;
            g.SetColorizeImages(true);
            g.SetColor(SexyUtil.MakeColor(0, 50));
            BigMenuButton.DrawStretchedBox(g, new TRect(43, 350, 710, 80), ConsoleRes.GetImage("IMAGE_DLG_TEXTRECT"));
            g.SetColorizeImages(false);
            for (int i = 0; i < 10; i++)
            {
                int x = 53 + i * 70;
                Image aSheet = i > ConsoleStage ? aShadows : aChars;
                // These two sheets have their 10-column grid assigned in PS3 code, not resources.xml.
                TRect aCel = new TRect(i * (aSheet.mWidth / 10), 0, aSheet.mWidth / 10, aSheet.mHeight);
                g.DrawImage(aSheet, x, 360, aCel);
                if (i > ConsoleStage)
                {
                    g.SetColorizeImages(true);
                    g.SetColor(SexyUtil.MakeColor(0xffffff, 60));
                    Image aLock = ConsoleRes.GetImage("IMAGE_LS_LOCK_SMALL");
                    if (aLock != null) g.DrawImage(aLock, x, 360);
                    g.SetColorizeImages(false);
                }
                BigMenuButton.DrawStretchedBox(g, new TRect(x - 8, 352, aCel.mWidth + 16, aCel.mHeight + 17),
                    ConsoleRes.GetImage(i == ConsoleStage ? "IMAGE_DLG_SELECTORFRAME" : "IMAGE_DLG_BLUEFRAME"));
                if (i == ConsoleStage)
                {
                    g.SetFont(Res.FONT_OVERLOAD16OUTLINE);
                    g.SetColor(SexyUtil.MakeColor(0xffcc77));
                    string aPower = SexyAppBase.Loc(sConsoleStoryPowers[i]);
                    int aWidth = g.GetFont().StringWidth(aPower);
                    int aRight = 939 - ConsoleRes.GetImage("IMAGE_CHR_CHARACTER1").mWidth;
                    g.DrawString(aPower, Math.Min(x + 31 - aWidth / 2, aRight - aWidth), 453);
                }
            }
        }

        /// <summary>0x3fe6bc: PC diploma centered on black, narrow credits window, claw and fever frame.</summary>
        private void DrawConsoleWin(Graphics g)
        {
            // Peggle's own Adventure: the touch versions' end screens instead (user, 2026-12-12).
            if (!ConsoleNights && ThunderballApp.mBonusAdventure == null && DrawConsoleMobileWin(g))
            {
                return;
            }
            g.SetColor(Color.Black);
            g.FillRect(0, 0, mWidth, mHeight);
            g.PushState();
            int x = (mWidth - 800) / 2;
            int y = Constants.CONSOLE_PC_ORIGIN_Y;
            Image aBack = ConsoleRes.GetImage("IMAGE_STORY_WIN");
            if (aBack != null) g.DrawImage(aBack, (mWidth - aBack.mWidth) / 2, y);
            g.Translate(x, y);
            g.SetColor(SexyUtil.MakeColor(0x6b31ad));
            g.FillRect(283, 118, 262, 294);
            g.FillRect(313, 412, 232, 20);
            DrawConsoleCredits(g, new TRect(280, 117, 265, 316));
            Image aClaw = ConsoleRes.GetImage("IMAGE_STORY_CLAWS");
            if (aClaw != null) g.DrawImage(aClaw, 522, 386);
            BigMenuButton.DrawStretchedBox(g, new TRect(280, 117, 265, 316), ConsoleRes.GetImage("IMAGE_FEVERBORDER"));
            g.PopState();
            DrawConsoleFireworks(g);
        }

        /// <summary>
        /// The credits roll in theRect (the console's own fonts and spacing, 0x3fe6bc): the trophy above it, the
        /// lines centred, shrunk to fit or word-wrapped. It starts 222 below the rect, as the diploma's does.
        /// </summary>
        private void DrawConsoleCredits(Graphics g, TRect theRect)
        {
            if (mStageInfo == null)
            {
                return;
            }
            g.PushState();
            g.ClipRect(theRect);
            int aEnding = ConsoleCreditsEnding();
            var aCredits = mStageInfo.mStoryText[aEnding];
            int aCX = theRect.mX + theRect.mWidth / 2;
            int aTextW = theRect.mWidth - 10;
            int aY = (int)(theRect.mY + theRect.mHeight + 222 - mCreditsScroll);
            Image aTrophies = ConsoleRes.GetImage("IMAGE_MM_TROPHIES");
            if (aTrophies != null) g.DrawImageCel(aTrophies, aCX - 107, aY - 260, Math.Min(aEnding, 2));
            for (int i = ThunderballApp.mBonusAdventure != null ? 0 : 1; i < aCredits.Count; i++)
            {
                StoryData aLine = aCredits[i];
                if (aLine.mParam == 2) { aY += 20; continue; }
                if (aLine.mText.StartsWith('$')) continue; // The console's trophy is above the roll.
                string aText = aLine.mText.StartsWith('@') ? mApp.mPlayerInfo.mName : aLine.mText;
                g.SetFont(aLine.mParam == 1 ? Res.FONT_OVERLOAD24GRAD2 :
                    aLine.mParam == 0 ? Res.FONT_OVERLOAD16OUTLINE : Res.FONT_OVERLOAD12OUTLINE);
                g.SetColor(SexyUtil.MakeColor(aLine.mParam == 1 ? 0xffff00 : aLine.mParam == 0 ? 0xffff88 : 0xffffaa));
                int aPad = aLine.mParam == 1 ? 0 : aLine.mParam == 0 ? 2 : 6;
                aY += g.GetFont().GetHeight() + aPad;
                int aWidth = g.GetFont().StringWidth(aText);
                float aScale = aWidth > aTextW ? (float)aTextW / aWidth : 1;
                if (aScale >= 0.75f)
                {
                    g.PushState();
                    g.SetScale(aScale, aScale, aCX, aY);
                    g.DrawString(aText, aCX - aWidth / 2, aY);
                    g.PopState();
                }
                else
                {
                    int h = g.WriteWordWrapped(new TRect(theRect.mX + 5, aY - g.GetFont().GetAscent(), aTextW, 0),
                        aText, g.GetFont().GetHeight() + aPad, 0);
                    aY += h - g.GetFont().GetHeight();
                }
            }
            g.PopState();
        }

        /// <summary>A touch version's end screen: its art, its height, and where its credits window is (image pixels).</summary>
        private readonly struct ConsoleEndArt
        {
            public readonly string mPath;
            public readonly TRect mCredits;

            public ConsoleEndArt(string thePath, TRect theCredits)
            {
                mPath = thePath;
                mCredits = theCredits;
            }
        }

        /// <summary>iPhone 5 (1136x640, 16:9), iPhone 4 (960x640, 3:2), iPad (1024x768, 4:3); the credits windows are
        /// STORY_CONTENTS_* of each (the iPhone's doubled, the iPhone 5's moved over by its 88 px gutter).</summary>
        private static readonly ConsoleEndArt sEndIPhone5 = new ConsoleEndArt("images/960x640/story/TheEnd_Wide", new TRect(324, 128, 524, 332));

        private static readonly ConsoleEndArt sEndIPhone4 = new ConsoleEndArt("images/960x640/story/TheEnd", new TRect(236, 128, 524, 332));

        private static readonly ConsoleEndArt sEndIPad = new ConsoleEndArt("images/1024x768/story/TheEnd", new TRect(230, 150, 559, 405));

        private static readonly System.Collections.Generic.Dictionary<string, Image> sEndImages = new System.Collections.Generic.Dictionary<string, Image>();

        private static Image GetEndImage(string thePath)
        {
            // (Per language: the art is localised, and a language change makes a new StoryScreen anyway.)
            string aKey = ContentFS.Language + ":" + thePath;
            if (!sEndImages.TryGetValue(aKey, out Image anImage))
            {
                anImage = GlobalStaticVars.gSexyAppBase.GetImage(thePath, true);
                sEndImages[aKey] = anImage;
            }
            return anImage;
        }

        /// <summary>
        /// Port (Console, user 2026-12-12): Peggle's end screen is a touch version's, by the window's shape: the iPhone 5's
        /// from 16:9 up, the iPhone 4's from 3:2 to 16:9, the iPad's below 3:2. It fills the screen's height, centred on
        /// the window; where the window is wider than the art (by over 2 px) its sides fade to black (the trophy room's
        /// IMAGE_FEVERBORDER fade, stretched past the top and bottom). The credits roll in the art's own window, with no
        /// box under them. False when the art isn't there.
        /// </summary>
        private bool DrawConsoleMobileWin(Graphics g)
        {
            TRect aWindow = ConsoleAspect.GetWindowRect();
            float anAspect = aWindow.mWidth / (float)Math.Max(1, aWindow.mHeight);
            ConsoleEndArt anArt = anAspect >= 16f / 9f - 0.005f ? sEndIPhone5 : anAspect >= 1.5f - 0.005f ? sEndIPhone4 : sEndIPad;
            Image anImage = GetEndImage(anArt.mPath);
            if (anImage == null)
            {
                return false;
            }
            Graphics aWide = g.Create();
            aWide.ClearClipRect();
            aWide.SetColor(Color.Black);
            aWide.FillRect(aWindow.mX - mX, aWindow.mY - mY, aWindow.mWidth, aWindow.mHeight);

            float aScale = mHeight / (float)anImage.mHeight;
            int aW = (int)Math.Round(anImage.mWidth * aScale);
            int aX = aWindow.mX - mX + aWindow.mWidth / 2 - aW / 2;
            aWide.SetColor(Color.White);
            aWide.DrawImage(anImage, new TRect(aX, 0, aW, mHeight), new TRect(0, 0, anImage.mWidth, anImage.mHeight));

            TRect aCredits = anArt.mCredits;
            DrawConsoleCredits(g, new TRect(aX + (int)(aCredits.mX * aScale), (int)(aCredits.mY * aScale),
                (int)(aCredits.mWidth * aScale), (int)(aCredits.mHeight * aScale)));

            if (aWindow.mWidth > aW + 2)
            {
                aWide.SetColorizeImages(false);
                BigMenuButton.DrawStretchedBox(aWide, new TRect(aX, -0x78, aW, mHeight + 0xf0), ConsoleRes.GetImage("IMAGE_FEVERBORDER"));
            }
            DrawConsoleFireworks(g);
            return true;
        }

        // Same result selection as Enhanced's DrawWin. Its credits, profiles, trophies and follow-up
        // actions stay intact; only their rendering uses the console diploma.
        private int ConsoleCreditsEnding()
        {
            PlayerInfo aPlayer = mApp.mPlayerInfo;
            int anEnding = 0;
            if (ThunderballApp.mBonusAdventure != null) anEnding = Math.Max(ThunderballApp.mBonusAdventure.mCreditsEnding, 0);
            else if (ConsoleNights) anEnding = Math.Max(aPlayer.GetNumTrophiesWon(false) - 1, 0);
            else
            {
                if (aPlayer.GetmTrophySet().Count >= TrophyMgr.GetNumTrophiesCurGame())
                {
                    anEnding = aPlayer.mClearedLevelSet.Count >= StageMgr.GetNumLevelsCurGame() ? 2 : 1;
                }
                if (aPlayer.mAcedLevelSet.Count >= StageMgr.GetNumLevelsCurGame() && mApp.mShowAceAllStory) anEnding = 3;
            }
            return mStageInfo.mStoryText[anEnding].Count == 0 ? 0 : anEnding;
        }

        /// <summary>0x3fdc80: fireball smoke, 30px sparkles, blur points, streaks and the PC rocket.</summary>
        private void DrawConsoleFireworks(Graphics g)
        {
            g.PushState();
            g.SetColorizeImages(true);
            foreach (Particle p in mParticles)
            {
                float aLife = p.mUpdateCnt / (float)p.mDuration;
                if (p.mType == 1)
                {
                    int aCel = Math.Min(29, (int)(aLife * 30));
                    g.SetColor(new Color(0, 0, 0, 40 - aCel));
                    g.DrawImageCel(ConsoleRes.GetImage("IMAGE_FIREBALLFIRE"), new TRect((int)p.mX - 4, (int)p.mY - 4, 8, 8), aCel);
                    continue;
                }
                g.SetDrawMode(Graphics.DrawMode.DRAWMODE_ADDITIVE);
                g.SetColor(SexyUtil.MakeColor(p.mColor, p.mType == 0 ? 120 : (int)(255 * (1 - aLife))));
                if (p.mType == 0)
                    g.DrawImageCel(ConsoleRes.GetImage("IMAGE_STORY_BIGSPARKLE"), new TRect((int)p.mX - 15, (int)p.mY - 15, 30, 30), Math.Min(13, (int)(aLife * 14)));
                else if (p.mType == 3)
                {
                    Transform aTransform = new Transform();
                    aTransform.Scale(0.75f, 1);
                    aTransform.RotateRad((float)(Math.Atan2(p.mVelX, p.mVelY) + Math.PI));
                    g.DrawImageTransform(ConsoleRes.GetImage("IMAGE_STREAK"), aTransform, p.mX, p.mY);
                }
                else g.DrawImage(ConsoleRes.GetImage("IMAGE_NUKESTREAK"), (int)p.mX - 6, (int)p.mY - 6, 13, 13);
                g.SetDrawMode(Graphics.DrawMode.DRAWMODE_NORMAL);
            }
            if (mRocketLife >= 0 && mRocketDelay == 0)
            {
                g.SetColor(Color.White);
                Transform aTransform = new Transform();
                aTransform.Scale(0.75f, 0.5f);
                aTransform.RotateRad((float)(Math.Atan2(mRocketVelX, mRocketVelY) + Math.PI));
                g.DrawImageTransform(ConsoleRes.GetImage("IMAGE_STORY_ROCKET"), aTransform, mRocketX, mRocketY);
            }
            g.PopState();
        }

        NavTarget INavHandler.NavDefault() => new NavTarget(mOkButton);

        bool INavHandler.NavAction(NavAction theAction)
        {
            if (theAction != NavAction.Back) return false;
            // StoryScreen::vf46 maps B to its MouseDown handler (finish typing, stay on this page).
            if (!mIsWin) MouseDown(0, 0, 1);
            return true;
        }

        /// <summary>One of the console's independently positioned story halves, using the shared typing count.</summary>
        private sealed class ConsoleStoryText : Widget
        {
            private readonly StoryScreen mStory;
            private readonly int mPart;
            public string Text => mPart == 0 ? mStory.mTypingText.mText : mStory.mTypingText.mText2;
            public int NumChars => Math.Clamp(mStory.mTypingText.mNumChars - (mPart == 0 ? 0 : mStory.mTypingText.mText.Length), 0, Text.Length);

            public ConsoleStoryText(StoryScreen theStory, int thePart) { mStory = theStory; mPart = thePart; }

            public int Measure(int theChars = -1)
            {
                Graphics g = Graphics.GetNew();
                g.SetFont(Res.FONT_STAGE);
                int aWidth = 0;
                int h = g.GetWordWrappedHeight(mWidth > 0 ? mWidth : mStory.mConsoleStoryRects[mPart].mWidth, Text, -1, ref aWidth, theChars);
                g.PrepareForReuse();
                return h;
            }

            public override void Draw(Graphics g)
            {
                if (mStory.mInDreamTransition || NumChars <= 0) return;
                g.SetFont(Res.FONT_STAGE);
                g.SetColor(SexyUtil.MakeColor(sConsoleStoryColors[mStory.ConsoleStoryCharacter(mPart)]));
                int aWidth = 0;
                g.WriteWordWrapped(new TRect(0, 0, mWidth, mHeight), Text, -1, -1, ref aWidth, NumChars);
            }

            public override void MouseDown(int x, int y, int theClickCount) => mStory.MouseDown(x, y, theClickCount);
        }
    }
}
#endif
