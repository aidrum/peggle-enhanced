#if PEGGLE_CONSOLE
using System;

namespace Sexy
{
    /// <summary>
    /// Enhanced's classic trophy room keeps its daytime art: the PS3 has no separate
    /// classic TrophyRoom class. Badge progression and all four award conditions remain shared.
    /// </summary>
    public partial class TrophyRoom : INavHandler
    {
        /// <summary>
        /// Port (dynamic aspect): the room (the 1024x768 art) is scaled to the screen's height, 891 wide, about the
        /// width a 4:3 window shows (890), and centred on the board as the 4:3 crop is: it fills a 4:3 window.
        /// </summary>
        private const float CONSOLE_ROOM_SCALE = 668f / 768f;

        private const int CONSOLE_ROOM_W = 891;

        private const int CONSOLE_ROOM_CENTER_X = Constants.CONSOLE_PC_ORIGIN_X + 400;

        /// <summary>
        /// Black over the whole window, the room at the screen's height, and over the room's sides the black fade of
        /// the board's zoom (IMAGE_FEVERBORDER's box, stretched past the top and bottom so only its sides show), so
        /// a window wider than 4:3 fades from the room into black instead of a hard edge.
        /// </summary>
        private void DrawConsoleRoom(Graphics g)
        {
            Graphics aWide = g.Create();
            aWide.ClearClipRect();
            TRect aWindow = ConsoleAspect.GetWindowRect();
            aWide.SetColor(SexyUtil.MakeColor(0));
            aWide.FillRect(aWindow.mX - mX, aWindow.mY - mY, aWindow.mWidth, aWindow.mHeight);

            int aRoomX = CONSOLE_ROOM_CENTER_X - CONSOLE_ROOM_W / 2;
            g.PushState();
            g.SetColor(SexyUtil.MakeColor(0xffffff));
            g.Translate(aRoomX, 0);
            // The clip is tested before the scale: widen it about the scale's origin to what the scale brings in.
            TRect aClip = g.mClipRect;
            g.mClipRect = new TRect((int)(g.mTransX + (aClip.mX - g.mTransX) / CONSOLE_ROOM_SCALE),
                (int)(g.mTransY + (aClip.mY - g.mTransY) / CONSOLE_ROOM_SCALE),
                (int)(aClip.mWidth / CONSOLE_ROOM_SCALE) + 1, (int)(aClip.mHeight / CONSOLE_ROOM_SCALE) + 1);
            BigMenuButton.PushScale(g, CONSOLE_ROOM_SCALE, CONSOLE_ROOM_SCALE, 0, 0);
            DrawClassicRoom(g);
            Graphics.PopTransform();
            g.PopState();

            aWide.SetColorizeImages(false);
            BigMenuButton.DrawStretchedBox(aWide, new TRect(aRoomX, -0x78, CONSOLE_ROOM_W, mHeight + 0xf0),
                ConsoleRes.GetImage("IMAGE_FEVERBORDER"));
        }

        /// <summary>
        /// The new trophy's effect (DrawTrophyEffect) is laid out in the room's 1024x768 art, but Console swaps its halo
        /// and fever ray for the console's PC-size art (ConsoleSprites), which came out 600/768 too small: this scales
        /// such art back up (1 for HD art).
        /// </summary>
        private static float ConsoleEffectScale(Image theImage)
        {
            return theImage != null && ConsoleSprites.IsConsoleArt(theImage) ? 768f / 600f : 1f;
        }

        bool INavHandler.NavAction(NavAction theAction)
        {
            if (theAction != NavAction.Back) return false;
            if (MenuNav.IsTarget(mContinueLink)) MenuNav.Activate(mContinueLink);
            return true;
        }

    }
}
#endif
