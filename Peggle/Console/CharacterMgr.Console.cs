#if PEGGLE_CONSOLE
using System;

namespace Sexy
{
    /// <summary>
    /// Port addition (Console edition): the XBLA/PS3 launcher and power-up banner (PS3 EBOOT 0x17c780 CharacterMgr
    /// draw back, 0x17c4e0 the launcher image, 0x17ea80 the banner), in board space at the PC scale.
    /// </summary>
    public partial class CharacterMgr
    {
        /// <summary>0 reading normally; 1 the localised iPad cfg for the text only; 2 the console cfg for the art only.</summary>
        private int mConsoleConfigPass;

        // The shared character IDs are stable across translated configs; display names are not.
        private static readonly string[] sConsoleCharacterNames =
        {
            "Bjorn", "Jimmy Lightning", "Kat Tut", "Splork", "Claude", "Renfield", "Tula", "Warren",
            "Lord Cinderbottom", "Master Hu", "Marina"
        };

        private static bool IsConsoleArtKey(ConfigParser theParser)
        {
            return theParser.KeyIs("image") || theParser.KeyIs("eyeimage") || theParser.KeyIs("eyes") || theParser.KeyIs("pos") ||
                theParser.KeyIs("charoff") || theParser.KeyIs("deleteframe") || theParser.KeyIs("tweenspeed") || theParser.KeyIs("turnline");
        }

        /// <summary>Whether this pass reads theParser's key (text keys from the iPad cfg, art keys from the console's).</summary>
        private bool ConsoleConfigWants(ConfigParser theParser)
        {
            return mConsoleConfigPass == 0 || (mConsoleConfigPass == 2) == IsConsoleArtKey(theParser);
        }

        /// <summary>
        /// The masters for the Console edition: names, power-ups, tips and trophy lines from the port's localised
        /// characters.cfg; frames, eyes and positions from the console's own (characters/1280x720/characters.cfg,
        /// the PC-sized art), matched by stable character ID. Its SadImage frames are not used by the game code.
        /// </summary>
        private void LoadConsole()
        {
            mConsoleConfigPass = 1;
            ReadConfig("characters/" + GlobalStaticVars.mResPathPrefix + "characters.cfg");
            mConsoleConfigPass = 2;
            ConfigParser aParser = new ConfigParser(true);
            aParser.Open("characters/" + ConsoleRes.Resolution + "/characters.cfg", true);
            CharacterInfo aCur = null;
            while (aParser.ReadNext())
            {
                ConfigParser.ItemType aType = aParser.GetType();
                if (aType == ConfigParser.ItemType.GroupStart)
                {
                    int anId = aParser.GroupTypeIs("Character", 1)
                        ? Array.FindIndex(sConsoleCharacterNames, name => string.Equals(name, aParser.GetGroupName(), StringComparison.OrdinalIgnoreCase)) : -1;
                    aCur = anId >= 0 && anId < mCharacters.Count ? mCharacters[anId] : null;
                    if (aCur != null)
                    {
                        mFrameCountdown = -1;
                        aCur.mImages.Clear();
                        aCur.mCurFrame = 0;
                        aCur.mPosX = mBaseX;
                        aCur.mPosY = mBaseY;
                        aCur.mEyeImage = null;
                        aCur.mEyeImage2 = null;
                    }
                }
                else if (aType == ConfigParser.ItemType.KeyValue)
                {
                    if (aCur != null)
                    {
                        ReaderCharacterConfig(aParser, aCur);
                    }
                }
                else
                {
                    aCur = null;
                }
            }
            mConsoleConfigPass = 0;
            Resync();
        }

        /// <summary>
        /// The master in the launcher globe (0x17cc44): the body through the globe's four stacked clip bands (only the
        /// whole globe while it's moving off to a dialog), then the eyes and the cut-out over them, in PC board space
        /// with none of the iPad offsets.
        /// </summary>
        private void DrawConsoleCharacter(Graphics g, CharacterInfo theInfo, CharacterImage theImage, Board theBoard)
        {
            TRect aFrameRect = theImage.mFrameRect;
            TRect aCutRect = theImage.mCutRect;
            float aX = theInfo.mPosX - aFrameRect.mWidth / 2 + theImage.mCharOffX;
            float aY = theInfo.mPosY - aFrameRect.mHeight / 2 + theImage.mCharOffY;
            float anEye1X = mCurEyePos1.x;
            float anEye1Y = mCurEyePos1.y;
            float anEye2X = mCurEyePos2.x;
            float anEye2Y = mCurEyePos2.y;
            Graphics gClip = g.Create();
            // Board::Draw (0x2180bc) translates both the launcher and portrait by (2,2).
            // DrawConsoleBack already applies that offset; keep the body, eyes and clip
            // bands in the same space so the narrowing bands sit behind the globe rim.
            gClip.Translate(2, 2);
            if (mMoveCount == 0)
            {
                gClip.ClipRect(0x160, 0x18, 0x5b, 0x58);
            }
            else
            {
                float t = (float)mMoveCount / (float)mMoveTime;
                float aNewX = t * (mMoveTo.x - aFrameRect.mWidth / 2) + (1.0f - t) * aX;
                float aNewY = t * (mMoveTo.y - aFrameRect.mHeight / 2) + (1.0f - t) * aY;
                anEye1X += aNewX - aX;
                anEye2X += aNewX - aX;
                anEye1Y += aNewY - aY;
                anEye2Y += aNewY - aY;
                aX = aNewX;
                aY = aNewY;
            }
            TransformClipRect(gClip);
            // The globe's outline: a tall band and three narrowing strips under it.
            foreach (TRect aBand in sConsoleGlobeBands)
            {
                Graphics gBand = gClip.Create();
                gBand.ClipRect(aBand);
                gBand.DrawImage(theImage.mSrcImage, (int)aX, (int)aY, aFrameRect);
            }
            aX += theImage.mDrawOffset.mX;
            aY += theImage.mDrawOffset.mY;
            gClip.ClipRect((int)aX, (int)aY, aCutRect.mWidth, aCutRect.mHeight);
            TransformClipRect(gClip);
            if (!mYinYangEye || mYinYangAlpha < 1.0f)
            {
                if (theImage.mEye1.x >= 0.0f)
                {
                    Image anEye = theInfo.mEyeImage;
                    gClip.DrawImageF(anEye, anEye1X - anEye.mWidth / 2.0f, anEye1Y - anEye.mHeight / 2.0f);
                }
                if (theImage.mEye2.x >= 0.0f)
                {
                    Image anEye = theInfo.mEyeImage2;
                    gClip.DrawImageF(anEye, anEye2X - anEye.mWidth / 2.0f, anEye2Y - anEye.mHeight / 2.0f);
                }
            }
            if (mYinYangEye || mYinYangAlpha > 0.0f)
            {
                if (mYinYangAlpha < 1.0f)
                {
                    gClip.SetColorizeImages(true);
                    gClip.SetColor(SexyUtil.MakeColor(0xffffff, (int)(mYinYangAlpha * 255.0f)));
                }
                float aRot = theBoard != null ? theBoard.mGameUpdateCnt * 0.05f : 0.0f;
                Image aYinYang = ConsoleRes.GetImage("IMAGE_CHR_YINYANGEYE") ?? Res.IMAGE_CHR_YINYANGEYE;
                if (theImage.mEye1.x >= 0.0f)
                {
                    gClip.DrawImageRotatedF(aYinYang, anEye1X - aYinYang.mWidth / 2.0f, anEye1Y - aYinYang.mHeight / 2.0f, -aRot);
                }
                if (theImage.mEye2.x >= 0.0f)
                {
                    gClip.DrawImageRotatedF(aYinYang, anEye2X - aYinYang.mWidth / 2.0f, anEye2Y - aYinYang.mHeight / 2.0f, -aRot);
                }
                gClip.SetColorizeImages(false);
            }
            gClip.DrawImage(theImage.mImage, (int)aX, (int)aY, aCutRect);
        }

        private static readonly TRect[] sConsoleGlobeBands =
        {
            new TRect(0x160, 0x19, 0x5b, 0x45), new TRect(0x16a, 0x5e, 0x47, 8),
            new TRect(0x172, 0x66, 0x37, 5), new TRect(0x174, 0x6b, 0x33, 5),
        };

        /// <summary>
        /// The launcher image per master (its seams are coloured per master), made once each. Port: kept per master
        /// and made from the board's update (PrepareConsole), not rebuilt in the draw when a Duel turn swaps masters:
        /// switching render targets mid-draw flushed the frame and flickered the whole screen.
        /// </summary>
        private readonly MemoryImage[] mConsoleShooters = new MemoryImage[11];

        /// <summary>
        /// The launcher image (0x17c4e0): 0x52 x 0xc0, three 0x40-high cels, each the master's seam band (IP_SEAMS)
        /// under the launcher cel (IP_SHOOTER) at (10, 2).
        /// </summary>
        private Image GetConsoleShooter(int theMaster)
        {
            theMaster = Math.Clamp(theMaster, 0, mConsoleShooters.Length - 1);
            MemoryImage anImage = mConsoleShooters[theMaster];
            if (anImage != null)
            {
                return anImage;
            }
            anImage = new MemoryImage();
            anImage.Create(0x52, 0xc0);
            anImage.mNumRows = 3;
            mConsoleShooters[theMaster] = anImage;
            Image aSeams = ConsoleRes.GetImage("IMAGE_IP_SEAMS");
            Image aShooter = ConsoleRes.GetImage("IMAGE_IP_SHOOTER");
            int aSeam = Math.Min(theMaster, aSeams.mNumRows - 1);
            Graphics g = Graphics.GetNew(anImage);
            g.DrawImageCel(aSeams, 0, 1, aSeam);
            g.DrawImageCel(aSeams, 0, 0x41, aSeam);
            g.DrawImageCel(aSeams, 0, 0x81, aSeam);
            g.DrawImageCel(aShooter, 10, 3, 0);
            g.DrawImageCel(aShooter, 10, 0x43, 1);
            g.DrawImageCel(aShooter, 10, 0x83, 2);
            g.SetRenderTarget(null);
            g.PrepareForReuse();
            return anImage;
        }

        /// <summary>
        /// Port: from the board's update, outside any draw. Makes the launcher image and loads the frame art of the
        /// master playing and, in Duel, of both players' masters, so a turn swap draws only what is already there.
        /// </summary>
        public void PrepareConsole(Board theBoard)
        {
            LogicMgr aLogic = theBoard.mLogicMgr;
            int aCount = aLogic.mDuelMode ? 2 : 1;
            for (int i = 0; i < aCount; i++)
            {
                int aChar = aLogic.mDuelMode ? aLogic.mCharacters[i] : mCurCharacter;
                if (mCharacters.Count == 0)
                {
                    return;
                }
                int aMaster = Math.Clamp(SexyUtil.AceMod(aChar, mCharacters.Count), 0, mConsoleShooters.Length - 1);
                if (mConsoleShooters[aMaster] == null)
                {
                    GetConsoleShooter(aMaster);
                    theBoard.mInterfaceMgr.PreloadConsoleFrame(aMaster);
                }
            }
        }

        /// <summary>A master's launcher backdrop: Marina's own image, the others a cel of IP_SHOOTERBACK.</summary>
        private static Image GetConsoleShooterBack(int theMaster, out TRect theSrc)
        {
            Image anImage = ConsoleRes.GetImage(theMaster == 10 ? "IMAGE_MARINA_SHOOTER" : "IMAGE_IP_SHOOTERBACK");
            if (anImage == null)
            {
                theSrc = new TRect();
                return null;
            }
            theSrc = theMaster == 10 ? new TRect(0, 0, anImage.mWidth, anImage.mHeight) : anImage.GetCelRect(theMaster);
            if (theMaster != 10)
            {
                // Port: each cel's last row is transparent but the next cel's first is opaque, and the scaled, filtered
                // draw sampled it into a dark line under the launcher; stopping a row short keeps to this cel.
                theSrc.mHeight--;
            }
            return anImage;
        }

        /// <summary>
        /// The launcher backdrop, its power-up glow, the launcher and the loaded ball (0x17c780). The board draws it
        /// translated by (2, 2), like the frame; the ball goes in board space.
        /// </summary>
        private bool DrawConsoleBack(Graphics gBoard, Graphics g, Board theBoard)
        {
            int aMaster = theBoard.mInterfaceMgr.GetConsoleMaster();
            g.Translate(2, 2);
            g.SetColorizeImages(false);
            Image aBack = GetConsoleShooterBack(aMaster, out TRect aBackSrc);
            // Port addition: the backdrop's Duel crossfade with the old master's while one runs.
            int anOldMaster = theBoard.mInterfaceMgr.GetConsoleFadeMaster();
            if (anOldMaster >= 0)
            {
                Image anOldBack = GetConsoleShooterBack(anOldMaster, out TRect anOldSrc);
                aBack = theBoard.mInterfaceMgr.GetFrameImage("console_shooterback", aBack, aBackSrc, Microsoft.Xna.Framework.Color.White,
                    anOldBack, anOldSrc, Microsoft.Xna.Framework.Color.White, out aBackSrc, out _);
            }
            if (aBack != null)
            {
                g.DrawImage(aBack, 0x14d, 0x19, aBackSrc);
            }
            if (mPowerupActive)
            {
                g.DrawImageCel(ConsoleRes.GetImage("IMAGE_IP_ORBGLOW"), 0x167, 0x1f, Math.Min(aMaster, 9));
            }
            Gun aGun = theBoard.mGun;
            int aCel = 0;
            bool aShown = theBoard.mEndLevelDialog.mWidgetManager == null || !theBoard.mEndLevelDialog.mVisible;
            if (aShown)
            {
                LogicMgr aLogic = theBoard.mLogicMgr;
                if (aLogic.mFlagD9 || aLogic.mFlagD8)
                {
                    aCel = 1;
                }
                else if (aLogic.mState == LogicMgr.STATE_SHOOTING && aLogic.mStateCount < 4 &&
                    (!aLogic.mMuteLoops || theBoard.mReplayPauseCount < 10))
                {
                    aCel = 2;
                }
                Image aShooter = GetConsoleShooter(aMaster);
                Transform aTransform = new Transform();
                aTransform.Translate(0.0f, 72.0f);
                aTransform.RotateRad(aGun.mAngle + 1.5707964f);
                // Port fix: the launcher stays on the gun, outside the (2, 2) shift of the backdrop, as on PC Nights
                // (0x453170); shifted with it, it sat 2 px off the ball (drawn unshifted in board space).
                aTransform.Translate(aGun.mCenterX + theBoard.mBoardRect.mX - 2, aGun.mCenterY + theBoard.mBoardRect.mY - 2);
                g.DrawImageTransform(aShooter, aTransform, aShooter.GetCelRect(aCel), 0.0f, 0.0f);
            }
            g.Translate(-2, -2);
            if (aGun.mBall != null && aCel != 1 && aShown)
            {
                int aGuideCount = theBoard.mLogicMgr.mGuideCount;
                if (aGuideCount == 0)
                {
                    aGun.mBall.Draw(gBoard);
                }
                else if (aGuideCount > 0x19)
                {
                    float aDist = aGun.mBall.mRadius + aGun.mBallOffset + aGun.mOffset;
                    float x = aGun.mCenterX + aDist + (float)((aGuideCount - 0x19) * 2) - 10.0f;
                    float y = aGun.mCenterY;
                    SexyUtil.RotateXY(ref x, ref y, aGun.mCenterX, aGun.mCenterY, aGun.mAngle);
                    int dx = (int)(x - aGun.mBallX);
                    int dy = (int)(y - aGun.mBallY);
                    gBoard.Translate(dx, dy);
                    aGun.mBall.Draw(gBoard);
                    gBoard.Translate(-dx, -dy);
                }
            }
            return true;
        }

        /// <summary>The power-up banner over the launcher, its counter and the count (0x17ea80).</summary>
        private void DrawConsoleFront(Graphics g, Board theBoard, bool theBlinkOff, bool theCountBlinkOff)
        {
            Image aBanners;
            int aRow;
            if (mCurCharacter == 10)
            {
                aBanners = ConsoleRes.GetImage("IMAGE_MARINA_POWERUP_EN");
                aRow = 0;
            }
            else
            {
                aBanners = ConsoleRes.GetImage("IMAGE_IP_POWERUPBANNER");
                aRow = SexyUtil.ClampRange(mCurCharacter, 0, 9);
            }
            g.SetColorizeImages(false);
            g.DrawImage(aBanners, 0x157, 1, aBanners.GetCelRect(!theBlinkOff && mPowerupActive ? 1 : 0, aRow));
            int aCount = mPowerupCount[theBoard.mLogicMgr.mCurPlayer];
            if (aCount < 0)
            {
                return;
            }
            g.DrawImage(ConsoleRes.GetImage("IMAGE_INT_COUNTER"), 0x17e, 0x11);
            if (theCountBlinkOff)
            {
                return;
            }
            g.SetFont(Res.FONT_OVERLOAD10OUTLINE);
            g.SetColor(SexyUtil.MakeColor(0xffffff));
            string aText = Math.Min(aCount, 99).ToString();
            g.DrawString(aText, 400 - g.GetFont().StringWidth(aText) / 2, 0x20);
        }
    }
}
#endif
