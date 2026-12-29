using System;

namespace Sexy
{
    /// <summary>
    /// "Continue Game?" dialog (Sexy::ContinueDialog, id 25). Offers Continue / New Game (or
    /// Continue / Restart Level in Adventure) for a saved game in progress, plus Cancel.
    /// </summary>
    public class ContinueDialog : ThunderDialog
#if PEGGLE_CONSOLE
        , INavHandler
#endif
    {
        public ThunderballApp mApp;                               // 0x128

        public ThunderButton mContinueButton;                     // 0x12c

        public ThunderButton mNewGameButton;                      // 0x130

        public ContinueDialog(ThunderballApp theApp, string theText)
            : base(DialogId.DIALOG_CONTINUE, true, SexyAppBase.Loc("Continue Game?"), theText, SexyAppBase.Loc("Cancel"), 3)
        {
            mApp = theApp;
            mTextAlign = -1;                                      // 0xa8
            mCloseOnButton = true;                                // 0x10b
            if (theApp.mGameMode == GameMode.GAMEMODE_ADVENTURE || theApp.mGameMode == GameMode.GAMEMODE_ADVENTURE_NIGHTS)
            {
                mContinueButton = SexyUtil.MakeButton(0, this, SexyAppBase.Loc("Continue"));
                mNewGameButton = SexyUtil.MakeButton(1, this, SexyAppBase.Loc("Restart Level"));
            }
            else
            {
                mContinueButton = SexyUtil.MakeButton(0, this, SexyAppBase.Loc("Continue"));
                mNewGameButton = SexyUtil.MakeButton(1, this, SexyAppBase.Loc("New Game"));
            }
#if PEGGLE_CONSOLE
            // Port: the console's game in progress isn't kept, so its own popup (two DLG_BUTTON3 pills side by side
            // over Cancel) goes unseen there; this one follows its other confirmations (Leave Game?): the text
            // centred and the choices as the console's dialog buttons, one under another, Cancel last.
            mTextAlign = 0;
            mContinueButton = MakeConsoleChoice(mContinueButton);
            mNewGameButton = MakeConsoleChoice(mNewGameButton);
#endif
        }

        public override void Dispose()
        {
            mContinueButton?.Dispose();
            mNewGameButton?.Dispose();
            base.Dispose();
        }

#if PEGGLE_CONSOLE
        private const int CONSOLE_BUTTON_GAP = 8;

        private ThunderButton MakeConsoleChoice(ThunderButton theButton)
        {
            ThunderButton aButton = BigMenuButton.MakeDialogButton(theButton.mId, this, theButton.mLabel);
            theButton.Dispose();
            return aButton;
        }

        /// <summary>The text, then room for Continue and New Game over Cancel (the footer row).</summary>
        public override int GetPreferredHeight(int theWidth)
        {
            return base.GetPreferredHeight(theWidth) + (mButtonHeight + CONSOLE_BUTTON_GAP) * 2;
        }

        /// <summary>Continue, New Game and Cancel one under another, centred and as wide as the longest label needs.</summary>
        public override void Resize(int theX, int theY, int theWidth, int theHeight)
        {
            base.Resize(theX, theY, theWidth, theHeight);
            int aRoom = GetWidth();
            int w = mWidth * 2 / 5;
            foreach (ThunderButton aButton in new[] { mContinueButton, mNewGameButton, mYesButton })
            {
                w = Math.Max(w, aButton.mFont.StringWidth(aButton.mLabel) + 80);
            }
            w = Math.Min(w, aRoom);
            int x = mX + mWidth / 2 - w / 2;
            int h = mButtonHeight;
            int aCancelY = mY + mHeight - mContentInsets.mBottom - mBackgroundInsets.mBottom - h;
            mYesButton.Resize(x, aCancelY, w, h);
            mNewGameButton.Resize(x, aCancelY - (h + CONSOLE_BUTTON_GAP), w, h);
            mContinueButton.Resize(x, aCancelY - (h + CONSOLE_BUTTON_GAP) * 2, w, h);
        }

        NavTarget INavHandler.NavDefault() => new NavTarget(mContinueButton);

        bool INavHandler.NavAction(NavAction theAction)
        {
            if (theAction == NavAction.Back)
            {
                ButtonDepress(mYesButton.mId);
                return true;
            }
            return false;
        }
#else
        public override int GetPreferredHeight(int theWidth)
        {
            return Sexy.Layout.SCREEN_HEIGHT;
        }

        public override void Resize(int theX, int theY, int theWidth, int theHeight)
        {
            base.Resize(theX, theY, theWidth, theHeight);
            int w = (mWidth - mContentInsets.mLeft - mContentInsets.mRight - mBackgroundInsets.mLeft - mBackgroundInsets.mRight
                     - mButtonSidePadding * 2 - mButtonHorzSpacing) / 2;
            int h = Res.IMAGE_DLG_BUTTON3.mHeight / 3;
            int yesY = mYesButton.mY;
            mYesButton.Resize(mX + mWidth / 2 - w / 2, mYesButton.mY, w, mYesButton.mHeight);
            mContinueButton.Resize(mX + mBackgroundInsets.mLeft + mContentInsets.mLeft + mButtonSidePadding, yesY - h - 5, w, h);
            mNewGameButton.Resize(mContinueButton.mX + w + mButtonHorzSpacing, mContinueButton.mY, w, h);
        }
#endif

        public override void AddedToManager(WidgetManager theWidgetManager)
        {
            base.AddedToManager(theWidgetManager);
            theWidgetManager.AddWidget(mContinueButton);
            theWidgetManager.AddWidget(mNewGameButton);
        }

        public override void RemovedFromManager(WidgetManager theWidgetManager)
        {
            base.RemovedFromManager(theWidgetManager);
            theWidgetManager.RemoveWidget(mContinueButton);
            theWidgetManager.RemoveWidget(mNewGameButton);
        }

        public override void ButtonDepress(int theId)
        {
            if (theId == 0)
            {
                mApp.KillDialog(this);
                mApp.FinishContinueDialog(true);
            }
            else if (theId == 1)
            {
                mApp.KillDialog(this);
                mApp.FinishContinueDialog(false);
            }
            else
            {
                mApp.DoScrollOff(mId);
            }
        }
    }
}
