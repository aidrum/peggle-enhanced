#if PEGGLE_CONSOLE
using System;

namespace Sexy
{
    /// <summary>
    /// Port addition (Console, user, 2026-12-28): the board's zoom overlay is the PC's (Peggle Deluxe's screenframe
    /// pieces with FEVERCAM top left) in place of the PS3's stretched IMAGE_FEVERBORDER gradient (the trophy room and
    /// story screens keep that). Peggle Zoom (not the last-peg zoom) shows the iPhone's gold frame (its Interface
    /// atlas's screenframe pieces, as zoomframe*) and ZOOM CAM label instead, the label at FEVERCAM's size. The frame
    /// fills the window (in the board's space: with PC Board Zoom it is the PC's 600 tall), scaled by the window's
    /// height over the PC's 600. The iPhone frame is drawn at its label's scale (ZOOM CAM is FEVERCAM's size, 52/64 of
    /// the iPhone's), as on iPhone, which also gives it the PC frame's thickness; its side pieces, then short of the
    /// window's height, keep their corner ends and stretch their plain middle. The top and bottom pieces stretch across.
    /// </summary>
    public partial class Board
    {
        /// <summary>The PC FEVERCAM's size (PC units), which the ZOOM CAM label is drawn at too.</summary>
        private const int CONSOLE_CAM_LABEL_W = 96, CONSOLE_CAM_LABEL_H = 52;

        /// <summary>How much of each end of a side piece is its corner (source pixels; the rest is a plain bar).</summary>
        private const int CONSOLE_FRAME_CAP = 64;

        /// <summary>The window, in the board's own coordinates (through the tree's PC Board Zoom).</summary>
        public TRect GetConsoleZoomFrameRect()
        {
            TRect aWindow = ConsoleAspect.GetWindowRect();
            float aLeft = aWindow.mX, aTop = aWindow.mY;
            float aRight = aWindow.mX + aWindow.mWidth, aBottom = aWindow.mY + aWindow.mHeight;
            WidgetManager.ToZoomSpace(this, ref aLeft, ref aTop);
            WidgetManager.ToZoomSpace(this, ref aRight, ref aBottom);
            int aX = (int)Math.Floor(aLeft), aY = (int)Math.Floor(aTop);
            return new TRect(aX - mX, aY - mY, (int)Math.Ceiling(aRight) - aX, (int)Math.Ceiling(aBottom) - aY);
        }

        /// <summary>The zoom's frame over theRect (the PC's, or the iPhone's for Peggle Zoom), its label top left.</summary>
        private void DrawConsoleZoomFrame(Graphics g, TRect theRect)
        {
            string aFrame = mFeverCam ? "images/game/screenframe" : "images/game/zoomframe";
            Image aLeft = ConsoleRes.GetImageByPath(aFrame + "left");
            Image aRightImg = ConsoleRes.GetImageByPath(aFrame + "right");
            Image aTopImg = ConsoleRes.GetImageByPath(aFrame + "top");
            Image aBottomImg = ConsoleRes.GetImageByPath(aFrame + "bottom");
            Image aLabel = mFeverCam ? Res.IMAGE_FEVERCAM : ConsoleRes.GetImageByPath("images/game/zoomcam");
            g.PushState();
            g.ClearClipRect();
            g.SetColorizeImages(false);
            g.SetFastStretch(false);
            // The label is in PC units whichever frame it sits on; the frame at its own label's scale.
            float aLabelScale = theRect.mHeight / 600.0f;
            float aScale = aLabelScale;
            if (!mFeverCam && aLabel != null && aLabel.mHeight > 0)
            {
                aScale *= CONSOLE_CAM_LABEL_H / (float)aLabel.mHeight;
            }
            int aRight = theRect.mX + theRect.mWidth, aBottom = theRect.mY + theRect.mHeight;
            int aSideL = aLeft != null ? (int)Math.Round(aLeft.mWidth * aScale) : 0;
            int aSideR = aRightImg != null ? (int)Math.Round(aRightImg.mWidth * aScale) : 0;
            if (aTopImg != null)
            {
                g.DrawImage(aTopImg, theRect.mX + aSideL, theRect.mY, theRect.mWidth - aSideL - aSideR,
                    (int)Math.Round(aTopImg.mHeight * aScale));
            }
            if (aBottomImg != null)
            {
                int aH = (int)Math.Round(aBottomImg.mHeight * aScale);
                g.DrawImage(aBottomImg, theRect.mX + aSideL, aBottom - aH, theRect.mWidth - aSideL - aSideR, aH);
            }
            if (aLeft != null)
            {
                DrawConsoleFrameSide(g, aLeft, theRect.mX, theRect.mY, aSideL, theRect.mHeight, aScale);
            }
            if (aRightImg != null)
            {
                DrawConsoleFrameSide(g, aRightImg, aRight - aSideR, theRect.mY, aSideR, theRect.mHeight, aScale);
            }
            if (aLabel != null)
            {
                g.DrawImage(aLabel, theRect.mX, theRect.mY, (int)Math.Round(CONSOLE_CAM_LABEL_W * aLabelScale),
                    (int)Math.Round(CONSOLE_CAM_LABEL_H * aLabelScale));
            }
            g.PopState();
        }

        /// <summary>A side piece theW x theH: its corner ends at theScale, its middle stretched to fill the rest.</summary>
        private static void DrawConsoleFrameSide(Graphics g, Image theImage, int theX, int theY, int theW, int theH,
            float theScale)
        {
            int aCap = Math.Min(CONSOLE_FRAME_CAP, theImage.mHeight / 2);
            int aCapH = Math.Min((int)Math.Round(aCap * theScale), theH / 2);
            int aMidSrc = theImage.mHeight - aCap * 2;
            g.DrawImage(theImage, new TRect(theX, theY, theW, aCapH), new TRect(0, 0, theImage.mWidth, aCap));
            if (aMidSrc > 0 && theH - aCapH * 2 > 0)
            {
                g.DrawImage(theImage, new TRect(theX, theY + aCapH, theW, theH - aCapH * 2),
                    new TRect(0, aCap, theImage.mWidth, aMidSrc));
            }
            g.DrawImage(theImage, new TRect(theX, theY + theH - aCapH, theW, aCapH),
                new TRect(0, theImage.mHeight - aCap, theImage.mWidth, aCap));
        }
    }
}
#endif
