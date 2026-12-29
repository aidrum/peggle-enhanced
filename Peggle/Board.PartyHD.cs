#if !PEGGLE_IPHONE && !PEGGLE_CONSOLE
using System;
using static Sexy.Layout;

namespace Sexy
{
    /// <summary>
    /// Port addition (HD / iPad): Peg Party's board (user, 2026-12-27). The Console's own Peg Party frame (its black
    /// border, ip/party, with its score windows and gold plate) replaces the iPad frame, Ball-o-tron and Fevermeter,
    /// drawn at the board's scale (gPhysicalDisplayHeight / 600, the frame's PC units). The board moves PARTY_SHIFT
    /// towards one side: the pods (LanParty.Presentation) stand on the other, the aiming wheel (the iPad's own) in the
    /// side the board moved to. Left Handed Mode swaps them, as on iPhone; with PC Controls there is no wheel, the
    /// side follows Left Handed Mode all the same.
    /// </summary>
    public partial class Board
    {
        /// <summary>How far the board moves towards the wheel's side (screen pixels; the pods get it on theirs).</summary>
        public const int PARTY_SHIFT = 20;

        /// <summary>The fast-forward art's gap to the screen's edge in Peg Party.</summary>
        private const int PARTY_EDGE = 6;

        /// <summary>Peg Party's HD board: this (the player's own) board while a Party round is up. Mirrors draw as
        /// their own board's view, which keeps the PC space alone.</summary>
        public bool PartyLayout => !mMirror && LanParty.OnBoard;

        /// <summary>Peg Party's pods on the right (Left Handed), the wheel (when shown) then on the left.</summary>
        public static bool PartyPodsOnRight(ThunderballApp theApp)
        {
            return (theApp.mPlayerInfo != null && theApp.mPlayerInfo.mLeftHanded || ThunderballApp.sDebugLeftHanded);
        }

        /// <summary>The board's x on screen in Peg Party: moved towards the wheel's side (away from the pods).</summary>
        private int PartyBoardX => PartyPodsOnRight(mApp) ? -PARTY_SHIFT : PARTY_SHIFT;

        /// <summary>The wheel's strip (board coordinates): in the frame's pipe away from the pods, kept on the screen
        /// (the board's move takes that pipe partly past the screen's edge).</summary>
        private TRect PartyWheelRect
        {
            get
            {
                int w = BOARD_DIAL_RECT_W, h = BOARD_DIAL_RECT_H;
                int y = (SCREEN_HEIGHT - h) / 2;
                float aScale = SexyUtil.gPhysicalDisplayHeight / 600.0f;
                if (PartyPodsOnRight(mApp))
                {
                    int aLeft = (int)(PARTY_FRAME_PIPE_LEFT * aScale) - w / 2;
                    return new TRect(Math.Max(aLeft, 2 - PartyBoardX), y, w, h);
                }
                int x = (int)(PARTY_FRAME_PIPE_RIGHT * aScale) - w / 2;
                return new TRect(Math.Min(x, SCREEN_WIDTH - 2 - w - PartyBoardX), y, w, h);
            }
        }

        /// <summary>The frame's black side pipes' middles in its PC units (ip/party left/right at the Console's
        /// offsets: the pipes cover PC x 0..78 and 731..803, either side of the playfield's 75..725).</summary>
        private const int PARTY_FRAME_PIPE_LEFT = 38, PARTY_FRAME_PIPE_RIGHT = 767;

        /// <summary>The fire and menu buttons' x in Peg Party: where they are on the iPad's screen, whichever way the
        /// board moved.</summary>
        private int PartyButtonX(int theX) => theX - PartyBoardX;

        /// <summary>SetPadLayout's Peg Party half: true when it placed the board (a Party round), false otherwise.</summary>
        private bool ApplyPartyLayout()
        {
            if (!PartyLayout)
            {
                mClip = true;
                return false;
            }
            // (The frame reaches past the board's 1024 on both sides.)
            mClip = false;
            Resize(PartyBoardX, 0, BOARD_W, SCREEN_HEIGHT);
            bool aRight = PartyPodsOnRight(mApp);
            mSwapFireButton = aRight;
            TRect aWheel = PartyWheelRect;
            mDialObj.mRect = UsePCControls() ? new TRect(aWheel.mX, aWheel.mY, 0, aWheel.mHeight) : aWheel;
            // The fast-forward and fire buttons go to the wheel's side, the menu to the pods' (their own corners).
            // (Its art, narrower than the rect, sits PARTY_EDGE in from the screen's edge on either side.)
            int anArtX = aRight ? PARTY_EDGE : SCREEN_WIDTH - PARTY_EDGE - Res.IMAGE_IP_FFWD_BUTTON.mWidth;
            mFFwdRect = new TRect(anArtX - BOARD_FFWD_RECT_EXTRA_X - PartyBoardX, 0, BOARD_FFWD_RECT_W, BOARD_FFWD_RECT_H);
            mReplayRect = new TRect(0, 0, 0, 0);
            mFireButton.Move(GetFireButtonX(), BOARD_FIRE_BUTTON_Y);
            // The menu button in the frame's round recess on the pods' side (ip/party's, PC (41.5, 565) and its mirror
            // about the frame's middle, 401.5), level with the fire button.
            float aScale = SexyUtil.gPhysicalDisplayHeight / 600.0f;
            int aRecessX = (int)((aRight ? 803 - 41.5f : 41.5f) * aScale);
            mMenuButton.Move(aRecessX - mMenuButton.mWidth / 2, BOARD_MENU_BUTTON_Y);
            return true;
        }

        private int mPartyLayoutKey = -1;

        /// <summary>Update: the Party layout follows the round starting and ending and the settings changing.</summary>
        private void UpdatePartyLayout()
        {
            int aKey = !PartyLayout ? 0 : 1 + (PartyPodsOnRight(mApp) ? 2 : 0) + (UsePCControls() ? 4 : 0);
            if (aKey == mPartyLayoutKey)
            {
                return;
            }
            bool aWasParty = mPartyLayoutKey > 0;
            mPartyLayoutKey = aKey;
            if (aKey != 0 || aWasParty)
            {
                SetPadLayout(!mApp.IsLeftHanded());
            }
        }
    }

    public partial class InterfaceMgr
    {
        /// <summary>The Console Peg Party frame's pieces, by its resource ids (Content.Shared, ConsoleRes).</summary>
        private static Image PartyImg(string theId) => ConsoleRes.GetImage(theId);

        /// <summary>
        /// Peg Party's HD frame (DrawBack's): the Console's 0x1af6c0 with Party's border (IMAGE_IP_PARTY_*), the score
        /// windows and the gold plate, in its PC units scaled to the board; then the wheel and the HD's buttons.
        /// </summary>
        private void DrawPartyBack(Graphics g)
        {
            float aScale = SexyUtil.gPhysicalDisplayHeight / 600.0f;
            g.SetColorizeImages(false);
            g.SetDrawMode(Graphics.DrawMode.DRAWMODE_NORMAL);
            // (A clip is taken before the scale: the board's own, scaled, would cut the frame's top and edges.)
            TRect aBoardClip = g.mClipRect;
            g.mClipRect = new TRect(-4096, -4096, 8192, 8192);
            LanDraw.PushScale(g, aScale, aScale, 0, 0);
            g.Translate(2, 2);
            Image aTop = PartyImg("IMAGE_IP_PARTY_TOP"), aLeft = PartyImg("IMAGE_IP_PARTY_LEFT");
            Image aRight = PartyImg("IMAGE_IP_PARTY_RIGHT"), aBottom = PartyImg("IMAGE_IP_PARTY_BOTTOM");
            if (aTop != null && aLeft != null && aRight != null && aBottom != null)
            {
                g.DrawImage(aTop, 0x5d, -0x2e);
                g.DrawImage(aLeft, 0x5d - aLeft.mWidth, -0x2d);
                g.DrawImage(aRight, aTop.mWidth + 0x5d, -0x2d);
                g.DrawImage(aBottom, 0x5d, 0x245);
            }
            DrawPartyImg(g, "IMAGE_IP_RWINDOW", 0x1e8, 0);
            DrawPartyImg(g, "IMAGE_IP_LWINDOW", 0x6e, 0);
            DrawPartyImg(g, "IMAGE_IP_GOLD_PLATE", 0xdc, -0x2e);
            g.Translate(-2, -2);
            DrawPartyScores(g);
            Graphics.PopTransform();
            g.mClipRect = aBoardClip;

            // The iPad's wheel in its strip (the pipe away from the pods), with no Ball-o-tron round it.
            if (!mBoard.UsePCControls())
            {
                TRect aRect = mBoard.mDialObj.mRect;
                Image aWheel = Res.IMAGE_INT_WHEEL, aShadow = Res.IMAGE_INT_WHEELSHADOW;
                int x = aRect.mX + (aRect.mWidth - aShadow.mWidth) / 2, y = aRect.mY + (aRect.mHeight - aShadow.mHeight) / 2;
                TRect anOldClip = g.mClipRect;
                g.SetClipRect(x, y, aShadow.mWidth, aShadow.mHeight);
                int aPos = mBoard.mDialObj.mDialPos + 0x14a, aWheelH = aWheel.mHeight;
                for (int i = 0; i < 4; i++)
                {
                    g.DrawImageCel(aWheel, x, y + aPos - aWheelH * i, 0);
                }
                g.DrawImageCel(aShadow, x, y, 0);
                g.mClipRect = anOldClip;
            }
            if (mBoard.mPeggleZoom)
            {
                mBoard.mMenuButton.mIsDown = false;
            }
            DrawButtonImage(g, mBoard.mMenuButton, false);
            // The fast-forward button (the iPad's is painted into its frame, which isn't here): while it can be used, as
            // the iPhone shows its own (Board draws the glow over it while held).
            LogicMgr aLogic = mBoard.mLogicMgr;
            if ((aLogic.mState == LogicMgr.STATE_AIMING || aLogic.mDimLowObjects && mBoard.mZoomFrame == 0) && !mBoard.mPeggleZoom
                && !mBoard.mFFwdPressed)
            {
                g.DrawImage(Res.IMAGE_IP_FFWD_BUTTON, mBoard.mFFwdRect.mX + BOARD_FFWD_RECT_EXTRA_X, mBoard.mFFwdRect.mY + BOARD_FFWD_RECT_EXTRA_Y);
            }
        }

        private static void DrawPartyImg(Graphics g, string theId, int theX, int theY)
        {
            Image anImage = PartyImg(theId);
            if (anImage != null)
            {
                g.DrawImage(anImage, theX, theY);
            }
        }

        /// <summary>Party's score windows (0x1af6c0 -> DrawConsoleParty): the balls left (or "Last Ball!") in the left
        /// window, the score in the right, in the Console's fonts at its positions (PC units), the labels PARTY_LABEL_DY
        /// lower: the Console's first line reaches above the window, onto its frame's top, which is off the iPad's screen.</summary>
        private const int PARTY_LABEL_DY = 0;

        private void DrawPartyScores(Graphics g)
        {
            Font aSmall = (Font)ConsoleRes.GetFontById("FONT_SMALL_DISP") ?? Res.FONT_SMALL_DISP;
            Font aScore = (Font)ConsoleRes.GetFontById("FONT_SCORE_DISP") ?? Res.FONT_SCORE_DISP;
            Font aBig = (Font)ConsoleRes.GetFontById("FONT_OVERLOAD24GRAD1") ?? aScore;
            g.SetColorizeImages(false);
            g.SetColor(Microsoft.Xna.Framework.Color.White);
            int balls = mBoard.mLogicMgr.mBallsLeft[0];
            if (balls == 1)
            {
                g.SetFont(aBig);
                string aText = SexyAppBase.Loc("Last Ball!");
                // (The Console's strings.xml isn't in this edition: its English, through the port's own Loc.)
                g.DrawString(aText, 300 - aBig.StringWidth(aText), 0x2d + PARTY_LABEL_DY);
            }
            else
            {
                PartyLabel(g, aSmall, SexyAppBase.Loc("Balls"), true, 0x14 + PARTY_LABEL_DY);
                PartyLabel(g, aSmall, SexyAppBase.Loc("Remaining"), true, 0x23 + PARTY_LABEL_DY);
                PartyScore(g, aScore, balls, true);
            }
            PartyLabel(g, aSmall, SexyAppBase.Loc("Score"), false, 0x14 + PARTY_LABEL_DY);
            PartyScore(g, aScore, mDispScore[0], false);
        }

        private static void PartyLabel(Graphics g, Font theFont, string theText, bool theLeft, int theY)
        {
            g.SetFont(theFont);
            int aWidth = theFont.StringWidth(theText);
            int x = (theLeft ? 0 : 0x17c) + (aWidth > 0x4b ? 0x7a : 0x80);
            float aScale = aWidth > 0x4b ? 0x4b / (float)aWidth : 1.0f;
            if (aScale < 1) LanDraw.PushScale(g, aScale, 1.0f, x, theY);
            g.DrawString(theText, x, theY);
            if (aScale < 1) Graphics.PopTransform();
        }

        private static void PartyScore(Graphics g, Font theFont, int theScore, bool theLeft)
        {
            g.SetFont(theFont);
            string aText = SexyUtil.CommaSeperate(theScore);
            int aWidth = theFont.StringWidth(aText);
            int x = (theLeft ? 0 : 0x177) + (aWidth > 100 ? 300 : 0x127);
            g.DrawString(aText, x - aWidth, 0x1c);
        }
    }
}
#endif
