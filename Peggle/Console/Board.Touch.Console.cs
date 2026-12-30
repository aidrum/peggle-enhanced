#if PEGGLE_CONSOLE
using System;
using Microsoft.Xna.Framework;

namespace Sexy
{
    /// <summary>
    /// Port addition (Console, user, 2026-12-28): the iPad's touch controls while a finger is the input in use (PC
    /// Controls off): its fire button where the instant replay button is, its fast-forward top left on the ACE
    /// ribbon's place and its instant replay top right on the 100% ribbon's (user, 2026-12-28), as the iPad has them
    /// in its frame's top corners; the iPad (1024x768) art at the board's PC scale (600 / 768). No wheel: a finger on the
    /// board aims, as on the iPad. The fire button is a touch rect like the other two (drawn by the console frame,
    /// InterfaceMgr.DrawConsoleTouchButtons), not the hidden mFireButton widget, whose HD art would draw unscaled.
    /// </summary>
    public partial class Board
    {
        /// <summary>The iPad art's scale on the board (PC units per iPad pixel).</summary>
        public const float CONSOLE_TOUCH_SCALE = 600.0f / 768.0f;

        /// <summary>The fire button's scale (of the iPad art): smaller than the other buttons' 600 / 768, so its face
        /// just covers the replay recess (76 wide, the recess ring 59) and stays on the board.</summary>
        private const float CONSOLE_FIRE_SCALE = 2.0f / 3.0f;

        /// <summary>The fire art's round face's centre, as a fraction of its cel (57, 67 of 114x119).</summary>
        private const float CONSOLE_FIRE_FACE_X = 57.0f / 114.0f, CONSOLE_FIRE_FACE_Y = 67.0f / 119.0f;

        /// <summary>The console's instant replay button (Board+0x1b8, the PS3's place), which the fire button takes.</summary>
        private const int CONSOLE_REPLAY_X = 0x2e0, CONSOLE_REPLAY_Y = 0x21c, CONSOLE_REPLAY_SIZE = 51;

        /// <summary>The board's ribbons (Board.Draw, Console): ACE at (20, 6), 100% at (746, 6), both 37x43; the
        /// fast-forward and replay buttons are centred on them.</summary>
        private const int CONSOLE_ACE_RIBBON_X = 20, CONSOLE_CLEARED_RIBBON_X = 746, CONSOLE_RIBBON_Y = 6,
            CONSOLE_RIBBON_W = 37, CONSOLE_RIBBON_H = 43;

        /// <summary>The touch controls are up (a finger is the input in use).</summary>
        public bool ConsoleTouch => !UsePCControls();

        /// <summary>The fire button's touch rect (empty without touch).</summary>
        public TRect mConsoleFireRect;

        /// <summary>A finger is on the fire button.</summary>
        public bool mConsoleFirePressed;

        /// <summary>The instant replay button's rect: the console's own, or the iPad's top right (on the 100% ribbon).</summary>
        public TRect GetConsoleReplayRect()
        {
            if (!ConsoleTouch)
            {
                Image aReplay = ConsoleRes.GetImage("IMAGE_DLG_INSTANTREPLAY");
                return new TRect(CONSOLE_REPLAY_X, CONSOLE_REPLAY_Y, aReplay?.mWidth ?? CONSOLE_REPLAY_SIZE,
                    aReplay?.GetCelHeight() ?? CONSOLE_REPLAY_SIZE);
            }
            Size(Res.IMAGE_IP_INSTANTREPLAY, out int aW, out int aH);
            return OnRibbon(CONSOLE_CLEARED_RIBBON_X, aW, aH);
        }

        /// <summary>The fire button, centred on the console's replay button but kept on the board.</summary>
        private TRect GetConsoleFireRect()
        {
            Image aFire = Res.IMAGE_INT_FIRE;
            float aCelW = aFire != null ? aFire.GetCelWidth() : 114, aCelH = aFire != null ? aFire.GetCelHeight() : 119;
            int aW = (int)Math.Round(aCelW * CONSOLE_FIRE_SCALE);
            int aH = (int)Math.Round(aCelH * CONSOLE_FIRE_SCALE);
            // Its round face (not the ears above it) centred on the replay button's recess, which it covers.
            float aCenterX = CONSOLE_REPLAY_X + CONSOLE_REPLAY_SIZE / 2.0f;
            float aCenterY = CONSOLE_REPLAY_Y + CONSOLE_REPLAY_SIZE / 2.0f;
            int aX = (int)Math.Round(aCenterX - aCelW * CONSOLE_FIRE_FACE_X * CONSOLE_FIRE_SCALE);
            int aY = (int)Math.Round(aCenterY - aCelH * CONSOLE_FIRE_FACE_Y * CONSOLE_FIRE_SCALE);
            return new TRect(aX, aY, aW, aH);
        }

        /// <summary>A theW x theH button centred on the ribbon at theRibbonX, kept on the board.</summary>
        private static TRect OnRibbon(int theRibbonX, int theW, int theH)
        {
            int aX = Math.Clamp(theRibbonX + CONSOLE_RIBBON_W / 2 - theW / 2, 0, 800 - theW);
            int aY = Math.Max(0, CONSOLE_RIBBON_Y + CONSOLE_RIBBON_H / 2 - theH / 2);
            return new TRect(aX, aY, theW, theH);
        }

        private static void Size(Image theImage, out int theW, out int theH)
        {
            theW = (int)Math.Round((theImage != null ? theImage.mWidth : 89) * CONSOLE_TOUCH_SCALE);
            theH = (int)Math.Round((theImage != null ? theImage.mHeight : 57) * CONSOLE_TOUCH_SCALE);
        }

        /// <summary>Lays out the touch rects (SetPadLayout): the three buttons with touch, the console's replay alone without.</summary>
        private void LayoutConsoleTouch()
        {
            mReplayRect = GetConsoleReplayRect();
            mConsoleFirePressed = false;
            if (!ConsoleTouch)
            {
                mFFwdRect = new TRect(0, 0, 0, 0);
                mConsoleFireRect = new TRect(0, 0, 0, 0);
                return;
            }
            mConsoleFireRect = GetConsoleFireRect();
            Size(Res.IMAGE_IP_FFWD_BUTTON, out int aW, out int aH);
            mFFwdRect = OnRibbon(CONSOLE_ACE_RIBBON_X, aW, aH);
        }

        /// <summary>A touch went down: on the fire button it presses it (true, the touch is the button's).</summary>
        private bool ConsoleTouchFireBegan(int theX, int theY)
        {
            if (!ConsoleTouch || !mConsoleFireRect.Contains(theX, theY))
            {
                return false;
            }
            mConsoleFirePressed = true;
            mFireButton.mIsDown = true;
            ButtonPress(BOARD_FIRE_BUTTON);
            return true;
        }

        /// <summary>The touch on the fire button lifted: it fires (true, the touch was the button's).</summary>
        private bool ConsoleTouchFireEnded()
        {
            if (!mConsoleFirePressed)
            {
                return false;
            }
            mConsoleFirePressed = false;
            mFireButton.mIsDown = false;
            ButtonDepress(BOARD_FIRE_BUTTON);
            return true;
        }

        /// <summary>The touch buttons, from the console frame (board coordinates): fire (its Flip look in the flipper
        /// levels), the instant replay (not in Peg Party) and fast-forward, the last two dimmed while covered.</summary>
        public void DrawConsoleTouchButtons(Graphics g)
        {
            if (!ConsoleTouch)
            {
                return;
            }
            g.PushState();
            g.SetDrawMode(Graphics.DrawMode.DRAWMODE_NORMAL);
            g.SetFastStretch(false);
            if (!ConsoleFireOverZoom)
            {
                DrawConsoleTouchFire(g);
            }
            if (!LanParty.OnBoard)
            {
                DrawTouchButton(g, mReplayPressed && mInterfaceMgr.mButtonCover < 1 ? Res.IMAGE_IP_INSTANTREPLAY_GLOW
                    : Res.IMAGE_IP_INSTANTREPLAY, mReplayRect, mInterfaceMgr.mButtonCover);
            }
            DrawTouchButton(g, mFFwdPressed ? Res.IMAGE_IP_FFWD_GLOW_BUTTON : Res.IMAGE_IP_FFWD_BUTTON, mFFwdRect,
                mInterfaceMgr.mFFwdCover);
            g.PopState();
        }

        /// <summary>
        /// User (2026-12-29): as HD's fire button (DialWidget, outside the zoom), it stays where it is while Peggle Zoom
        /// or the zoom frame is up, over the frame, instead of zooming off with the console frame. Its touch rect never
        /// zooms, so it stays pressable there too.
        /// </summary>
        private bool ConsoleFireOverZoom => mZoomFrame > 0 || (mZoom > 0.0f && mZoomActive);

        private void DrawConsoleTouchFire(Graphics g)
        {
            Image aFire = mFireButton.mButtonImage ?? Res.IMAGE_INT_FIRE;
            if (aFire == null)
            {
                return;
            }
            int aRow = mConsoleFirePressed && aFire.mNumRows > 1 ? 1 : 0;
            g.SetColorizeImages(false);
            g.DrawImage(aFire, mConsoleFireRect, aFire.GetCelRect(aRow));
        }

        /// <summary>The fire button over the zoom (Board.Draw, after the zoom frame, outside the zoom's transform).</summary>
        private void DrawConsoleTouchFireOverZoom(Graphics g)
        {
            if (!ConsoleTouch || !ConsoleFireOverZoom)
            {
                return;
            }
            g.PushState();
            g.SetDrawMode(Graphics.DrawMode.DRAWMODE_NORMAL);
            g.SetFastStretch(false);
            DrawConsoleTouchFire(g);
            g.PopState();
        }

        private static void DrawTouchButton(Graphics g, Image theImage, TRect theRect, int theCover)
        {
            if (theImage == null)
            {
                return;
            }
            // (The iPad slides a cover over a button that can't be used; here it dims, the cover being frame art.)
            int anAlpha = 255 - Math.Clamp(theCover, 0, 10) * 15;
            g.SetColorizeImages(anAlpha < 255);
            g.SetColor(new Color(255, 255, 255, anAlpha));
            g.DrawImage(theImage, theRect, new TRect(0, 0, theImage.mWidth, theImage.mHeight));
        }
    }
}
#endif
