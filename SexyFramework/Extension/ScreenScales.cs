
using Microsoft.Xna.Framework;
using System;

namespace Sexy {
    public class ScreenScales {

        public void Init(int screenWidth, int screenHeight, int virtualWidth, int virtualHeight) 
        {
#if PEGGLE_CONSOLE
            // Port (Console, dynamic aspect): fit the screen's 4:3 middle at least, so a window from 16:9 down to
            // 4:3 fills its height and crops the screen's sides evenly (mTransX < 0); wider or narrower ones get
            // margins. Centred either way.
            mScaleFactor = Math.Min(screenHeight / (float)virtualHeight,
                screenWidth / (float)Math.Min(virtualWidth, Constants.CONSOLE_MIN_VISIBLE_WIDTH));
            mTransX = (int)Math.Round((screenWidth - virtualWidth * mScaleFactor) / 2);
            mTransY = (int)Math.Round((screenHeight - virtualHeight * mScaleFactor) / 2);
            // The board (the PC 800x600 space at CONSOLE_PC_ORIGIN_X) sits 15 px right of the screen's centre, and the
            // PS3's 4:3 output centres the board: as the window crops from 16:9 to 4:3, the crop's centre slides from
            // the screen's to the board's.
            float aVisibleW = screenWidth / mScaleFactor;
            if (aVisibleW < virtualWidth)
            {
                float aMinW = Math.Min(virtualWidth, Constants.CONSOLE_MIN_VISIBLE_WIDTH);
                float aCrop = Math.Clamp((virtualWidth - aVisibleW) / Math.Max(1.0f, virtualWidth - aMinW), 0.0f, 1.0f);
                float aBoardCentre = Constants.CONSOLE_PC_ORIGIN_X + 400.0f;
                float aCentre = virtualWidth / 2.0f + (aBoardCentre - virtualWidth / 2.0f) * aCrop;
                mTransX = (int)Math.Round(screenWidth / 2.0f - aCentre * mScaleFactor);
            }
            mWidth = screenWidth;
            mHeight = screenHeight;
            return;
#endif
            double W, H;
            if ((screenHeight * virtualWidth) >= (screenWidth * virtualHeight))
            {
                W = screenWidth;
                H = (virtualHeight * screenWidth / virtualWidth);
                mTransX = 0;
                mTransY = (int)((screenHeight - H) / 2);
                mScaleFactor = (float)(W) / virtualWidth;
            }
            else
            {
                W = (virtualWidth * screenHeight / virtualHeight);
                H = screenHeight;
                mTransX = (int)((screenWidth - W) / 2);
                mTransY = 0;
                mScaleFactor = (float)(H) / virtualHeight;
            }
            mWidth = screenWidth;
            mHeight = screenHeight;
        }
        public void Init(int screenWidth, int screenHeight, int virtualWidth, int virtualHeight, int transX, int transY)
        {
            mScaleFactor = MathHelper.Min((float)(screenHeight) / virtualHeight, (float)(screenWidth) / virtualWidth);
            mTransX = transX;
            mTransY = transY;
            mWidth = screenWidth;
            mHeight = screenHeight;
        }

#if PEGGLE_CONSOLE
        /// <summary>
        /// Port (Console, dynamic aspect): what of the window the game may draw on, in game coordinates. The whole
        /// window, except one narrower than 4:3: that letterboxes, its bands above and below the game left black.
        /// </summary>
        public TRect GetDrawRect(int theGameWidth, int theGameHeight)
        {
            if (mScaleFactor <= 0 || mWidth <= 0 || mHeight <= 0)
            {
                return new TRect(0, 0, theGameWidth, theGameHeight);
            }
            int x = (int)Math.Round(-mTransX / mScaleFactor);
            int y = (int)Math.Round(-mTransY / mScaleFactor);
            int w = (int)Math.Ceiling(mWidth / mScaleFactor);
            int h = (int)Math.Ceiling(mHeight / mScaleFactor);
            if (mTransY > 0)
            {
                y = 0;
                h = theGameHeight;
            }
            return new TRect(x, y, w, h);
        }
#endif

        public float TranslationX
        {
            get
            {
                return mTransX;
            }
        }

        public float TranslationY
        {
            get
            {
                return mTransY;
            }
        }

        public float ScaleRatioMin
        {
            get
            {
                return mScaleFactor;
            }
        }

        

        public int mTransX = 0;
        public int mTransY = 0;
        /// <summary>
        /// original screen width.
        /// </summary>
        public int mWidth;
        /// <summary>
        /// original screen height.
        /// </summary>
        public int mHeight;
        public float mScaleFactor = 1.0f;
        public CGPoint InvMapTouch(CGPoint cGPoint)
        {
            return new CGPoint(InvMapTouchX(cGPoint.X), InvMapTouchY(cGPoint.Y));
        }
        public float InvMapTouchX(float x) 
        {
            return (x - mTransX) / ScaleRatioMin;
        }

        public float InvMapTouchY(float y)
        {
            return (y - mTransY) / ScaleRatioMin;
        }

        public void Scale(ref TRect inRect) 
        {
            inRect.mX = (int)Math.Round(ScaleRatioMin * inRect.mX + TranslationX);
            inRect.mY = (int)Math.Round(ScaleRatioMin * inRect.mY + TranslationY);
            inRect.mWidth = (int)Math.Round(ScaleRatioMin * inRect.mWidth);
            inRect.mHeight = (int)Math.Round(ScaleRatioMin * inRect.mHeight);
        }

        public TRect Scale(TRect inRect)
        {
            this.Scale(ref inRect);
            return inRect;
        }

        public void InvScale(ref TRect inRect)
        {
            inRect.mX = (int)Math.Round((inRect.mX - TranslationX) / ScaleRatioMin);
            inRect.mY = (int)Math.Round((inRect.mY - TranslationY) / ScaleRatioMin);
            inRect.mWidth = (int)Math.Round(inRect.mWidth / ScaleRatioMin);
            inRect.mHeight = (int)Math.Round(inRect.mHeight / ScaleRatioMin);
        }

        public TRect InvScale(TRect inRect)
        {
            this.InvScale(ref inRect);
            return inRect;
        }

        public Matrix ScaleMatrix 
        {
            get 
            {
                return Matrix.CreateScale(ScaleRatioMin, ScaleRatioMin, 1.0f);
            }
        }

        public Matrix IdentityMatrix
        {
            get
            {
                return Matrix.Identity; //ScaleMatrix * TranslationMatrix;
            }
        }

        public Matrix TranslationMatrix
        {
            get
            {
                return Matrix.CreateTranslation(TranslationX, TranslationY, 0.0f);
            }
        }
    }
}