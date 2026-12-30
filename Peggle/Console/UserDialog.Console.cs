#if PEGGLE_CONSOLE
using System;

namespace Sexy
{
    // Enhanced's local roster, using the console dialog/list/button skin. The original
    // console uses platform profiles; its platform sign-in flow is deliberately omitted.
    public partial class UserDialog : INavHandler
    {
        private void InitConsole()
        {
            // Not the mobile pun on Master Hu: English takes the PC title (PC Peggle Nights UserDialog, "WHO ARE
            // YOU?"); Spanish and Italian translated it plainly, and German and French lose their leading "HU, ".
            string aTitle = SexyAppBase.Loc("HU ARE YOU?");
            if (aTitle == "HU ARE YOU?")
            {
                aTitle = SexyAppBase.Loc("WHO ARE YOU?");
            }
            else if (aTitle.StartsWith("HU, ", System.StringComparison.Ordinal))
            {
                aTitle = aTitle.Substring(4);
            }
            mDialogHeader = mExport ? SexyAppBase.Loc("Select Player") : aTitle;
            mButtonHeight = 50;
            mUserList.mFont = Res.FONT_OVERLOAD16OUTLINE;
            mUserList.mItemHeight = 40;
            mScrollWidget.mDrawTopShadow = mScrollWidget.mDrawBottomShadow = false;
            mScrollWidget.EnableIndicators(null);
        }

        private void ResizeConsole()
        {
            int left = 55, width = mWidth - 110, half = (width - 10) / 2;
            mScrollWidget.Resize(left + 6, 90, width - 12, 250);
            mUserList.Resize(0, 0, width - 12, mUserList.GetOptimalHeight());
            mScrollWidget.ClientSizeChanged();
            mCreateButton.Resize(left, 365, width, 50);
            mRenameButton.Resize(left, 420, half, 50);
            mDeleteButton.Resize(left + half + 10, 420, half, 50);
            mYesButton.Resize(mX + left, mY + 495, half, 50);
            mNoButton.Resize(mX + left + half + 10, mY + 495, half, 50);
            StretchExportList(470 - 6);
        }

        private void DrawConsole(Graphics g)
        {
            TRect box = mScrollWidget.GetRect(); box.Inflate(6, 6);
            g.SetColorizeImages(true); g.SetColor(SexyUtil.MakeColor(0, 127));
            BigMenuButton.DrawStretchedBox(g, box, ConsoleRes.GetImage("IMAGE_DLG_TEXTRECT"));
            g.SetColorizeImages(false);
            if (mUserList.mHeight > mScrollWidget.mHeight)
            {
                int height = mScrollWidget.mHeight;
                int thumb = Math.Max(24, height * height / mUserList.mHeight);
                int top = -mUserList.mY * (height - thumb) / (mUserList.mHeight - height);
                g.SetColor(SexyUtil.MakeColor(0x7abbdf));
                g.FillRect(box.mX + box.mWidth - 4, mScrollWidget.mY + top, 3, thumb);
            }
        }

        NavTarget INavHandler.NavDefault() => new NavTarget(mUserList, Math.Max(0, mUserList.mSelectIdx));
        void INavHandler.NavSelectionChanged()
        {
            if (MenuNav.Selected.mWidget == mUserList && MenuNav.Selected.mCell >= 0)
                mUserList.SetSelect(MenuNav.Selected.mCell);
        }
        bool INavHandler.NavAction(NavAction action)
        {
            if (action == NavAction.Back)
            {
                if (!IsScrolling()) Finish(false);
                return true;
            }
            // Cross on a player picks it and goes on to OK (user, 2026-12-10): going down instead runs through the
            // list, selecting its last player on the way.
            if (action == NavAction.Confirm && MenuNav.Selected.mWidget == mUserList && MenuNav.Selected.mCell >= 0)
            {
                mUserList.SetSelect(MenuNav.Selected.mCell);
                if (MenuNav.IsTarget(mYesButton)) MenuNav.Select(new NavTarget(mYesButton));
                return true;
            }
            return false;
        }
    }

    /// <summary>
    /// Port addition (Console, user, 2026-12-28): creating a user shows PC Peggle Deluxe's certificate (its art at 1x,
    /// centred, scrolling on and off as the PC's does) in place of the console text box; renaming keeps the text box.
    /// Layout from PC Peggle Nights' NewUserDialog (Resize 0x4c2820, Draw 0x4c2980, stamp 0x4c2a90): the name at
    /// (0x91, 0xb4) 300x32, the "Click OK to enroll" button (certificateok, two rows) at (0xd2, 0x107), Cancel at
    /// (0x136, 0x16d) 150 wide over a patch of paper (0x133, 0x164, 0x88, 0x32, 0xd6cfc0), the date "m / d / y" in
    /// grey centred on x 0x86 at y 0x184, the stamp about (250, 305) shrinking from 3x over 20 updates, and the
    /// dialog gone 75 updates after it.
    /// </summary>
    public partial class NewUserDialog : INavHandler
    {
        private const int CONSOLE_STAMP_X = 250, CONSOLE_STAMP_Y = 305, CONSOLE_STAMP_END = 0x4b;

        /// <summary>The "Click OK to enroll" button (id 1000, as the dialog's OK), with the certificate only.</summary>
        private ThunderButton mConsoleOkButton;

        private static Image ConsoleCertificate => ConsoleRes.GetImageByPath("images/mainmenu/certificate_pc");

        private int ConsoleCertificateHeight => ConsoleCertificate?.mHeight ?? 461;

        private void InitConsoleCertificate()
        {
            mWidth = ConsoleCertificate?.mWidth ?? 516;
            mYesButton.SetVisible(false);
            // PC: "%d / %d / %d" of month, day and year.
            DateTime aNow = DateTime.Now;
            mDateString = aNow.Month + " / " + aNow.Day + " / " + aNow.Year;
            Image anOk = ConsoleRes.GetImageByPath("images/mainmenu/certificateok_pc", 1, 2);
            if (anOk != null)
            {
                mConsoleOkButton = SexyUtil.MakeEmbeddedButton(1000, this, anOk, false);
            }
        }

        /// <summary>The name, OK and Cancel on the certificate (they're the manager's, so they follow its scroll).</summary>
        private void PlaceConsoleCertificate()
        {
            mNameWidget.Resize(mX + 0x91, mY + 0xb4, 300, 0x20);
            mConsoleOkButton?.Move(mX + 0xd2, mY + 0x107);
            mNoButton.Resize(mX + 0x136, mY + 0x16d, 0x96, 41);
        }

        private void DrawConsoleCertificate(Graphics g)
        {
            Image aCert = ConsoleCertificate;
            if (aCert != null)
            {
                g.DrawImage(aCert, 0, 0);
            }
            g.SetColor(SexyUtil.MakeColor(0x80));
            g.SetFont(SexyUtil.GetFontById((int)ResourceId.FONT_PLAIN_ID));
            g.DrawString(mDateString, 0x86 - g.GetFont().StringWidth(mDateString) / 2, 0x184);
            if (mNoButton.mVisible)
            {
                // (Over the signature, for the Cancel button.)
                g.SetColor(SexyUtil.MakeColor(0xd6cfc0));
                g.FillRect(0x133, 0x164, 0x88, 0x32);
            }
            if (mStampCounter > 0)
            {
                DeferOverlay(0);
            }
        }

        private void DisposeConsole()
        {
            mConsoleOkButton?.Dispose();
            mConsoleOkButton = null;
        }

        bool INavHandler.NavAction(NavAction action)
        {
            if (action == NavAction.Back)
            {
                if (!IsScrolling() && mNoButton.mVisible) mApp.DialogButtonDepress(mId, 1001);
                return true;
            }
            return false;
        }
    }
}
#endif
