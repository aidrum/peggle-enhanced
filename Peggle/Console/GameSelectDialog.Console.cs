#if PEGGLE_CONSOLE
using Microsoft.Xna.Framework;

namespace Sexy
{
    public partial class GameSelectDialog
    {
        // The iPad pack buttons contain logos as well as pills: scale the whole cel uniformly.
        private sealed class ConsolePackButton : ThunderButton
        {
            public ConsolePackButton(Image image, int id, ButtonListener listener, int column = 0, int columns = 1) : base(image, id, listener)
            {
                int w = image.mWidth / columns;
                mNormalRect = new TRect(column * w, 0, w, image.mHeight / 2);
                mOverRect = mDownRect = new TRect(column * w, image.mHeight / 2, w, image.mHeight / 2);
                SetClickSound(Res.SOUND_BUTTON1);
            }

            public override void Draw(Graphics g)
            {
                g.SetColorizeImages(false);
                g.SetColor(Color.White);
                g.DrawImage(mComponentImage, new TRect(0, 0, mWidth, mHeight),
                    IsButtonDown() || (!MenuNav.Active && mIsOver) || MenuNav.IsHighlighted(this) ? mDownRect : mNormalRect);
            }
        }
    }
}
#endif
