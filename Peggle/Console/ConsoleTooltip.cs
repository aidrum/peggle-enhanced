#if PEGGLE_CONSOLE
using System;

namespace Sexy
{
    /// <summary>PS3 TooltipWidget (update 0x4072a8, draw 0x407420), placed by SPMenu::AddedToManager
    /// (0x3f5bb0) at PC (240,80), 258x100. The first hint waits 80 updates; its text types with pauses
    /// at punctuation, and the native speech bubble pulses as it fades in.</summary>
    internal sealed class ConsoleTooltip : Widget
    {
        private readonly Image mBubble = ConsoleRes.GetImageByPath("images/mainmenu/speechbubble");
        private string mKey;
        private string mText = "";
        private int mCharacters, mPause, mDelay;
        private float mAlpha;

        /// <summary>The bubble turned round, its tail to the right (TooltipWidget +0xe0: MPMenu's, at Jimmy Lightning).</summary>
        private bool mMirror;

        internal ConsoleTooltip()
        {
            Place(240, 80);
            mMouseVisible = false;
            mNavIgnore = true;
            mClip = false;
            SetVisible(false);
        }

        /// <summary>
        /// Where the menu puts it, at PC (x, y), and whether it's turned round (0x282240: SPMenu (240,80); MPMenu
        /// (290,320), turned, so its tail points at Jimmy Lightning, not Bjorn).
        /// </summary>
        internal void Place(int theX, int theY, bool theMirror = false)
        {
            mMirror = theMirror;
            mExtreme = false;
            Resize(Constants.CONSOLE_PC_ORIGIN_X + theX, Constants.CONSOLE_PC_ORIGIN_Y + theY, 258, 100);
        }

        /// <summary>
        /// Port addition (Extreme theme, Single Player page): the headcrab's speech bubble (ConsoleExtreme), where the
        /// headcrab art has it; the text goes in its body, above the drips.
        /// </summary>
        private bool mExtreme;

        internal void PlaceExtreme()
        {
            mMirror = false;
            mExtreme = true;
            Resize(ConsoleExtreme.BUBBLE_X, ConsoleExtreme.BUBBLE_Y, ConsoleExtreme.BUBBLE_RECT.mWidth, ConsoleExtreme.BUBBLE_BODY_H);
        }

        internal void SetTip(string key, bool first = false)
        {
            if (string.IsNullOrEmpty(key)) { HideTip(); return; }
            if (key != mKey)
            {
                string text = ConsoleStrings.Get(key);
                if (text == key) { HideTip(); return; }
                mKey = key; mText = text; mCharacters = 0; mPause = 1;
            }
            if (first) { mDelay = 80; mAlpha = 0; }
            SetVisible(true);
        }

        internal void HideTip()
        {
            mKey = null; mAlpha = 0; SetVisible(false);
        }

        public override void Update()
        {
            base.Update();
            if (!mVisible) return;
            if (mDelay > 0) mDelay--;
            else mAlpha = Math.Min(1, mAlpha + 0.02f);
            if (mPause > 0) mPause--;
            else if (mCharacters < mText.Length)
            {
                mCharacters++;
                char next = mCharacters < mText.Length ? mText[mCharacters] : '\0';
                mPause = next == ',' || next == '.' ? 10 : next == '!' || next == '?' ? 20 : 1;
            }
            MarkDirty();
        }

        public override void Draw(Graphics g)
        {
            Image aSheet = mExtreme ? ConsoleExtreme.Sheet : null;
            if (mAlpha < 0.001f || (mExtreme ? aSheet == null : mBubble == null)) return;
            g.PushState();
            int step = (int)(mAlpha * 20);
            float scale = 1 - (10 - Math.Abs(10 - step)) * 0.0075f;
            TRect aBubbleSize = mExtreme ? ConsoleExtreme.BUBBLE_RECT : new TRect(0, 0, mBubble.mWidth, mBubble.mHeight);
            g.SetScale(scale, scale, aBubbleSize.mWidth, aBubbleSize.mHeight);
            g.SetColorizeImages(true);
            g.SetColor(SexyUtil.MakeColor(0xffffff, (int)(255 * mAlpha)));
            if (mExtreme)
            {
                g.DrawImage(aSheet, 0, 0, ConsoleExtreme.BUBBLE_RECT);
            }
            else if (mMirror)
            {
                // Only the bubble turns round (0x407420's -1 x scale); the text after it doesn't.
                BigMenuButton.PushScale(g, -1, 1, mBubble.mWidth / 2.0f, 0);
                g.DrawImage(mBubble, 0, 0);
                Graphics.PopTransform();
            }
            else
            {
                g.DrawImage(mBubble, 0, 0);
            }
            g.SetColorizeImages(false);
            g.SetFont(Res.FONT_OVERLOAD16);
            g.SetColor(SexyUtil.MakeColor(0x0f0f0f, (int)(255 * mAlpha)));
            int width = 0;
            // Wrap the complete text, revealing characters in place instead of moving words as they type.
            int textHeight = g.GetWordWrappedHeight(mWidth - 50, mText);
            g.WriteWordWrapped(new TRect(25, (mHeight - textHeight) / 2, mWidth - 50, mHeight), mText, -1, -1, ref width, mCharacters);
            g.PopState();
        }
    }
}
#endif
