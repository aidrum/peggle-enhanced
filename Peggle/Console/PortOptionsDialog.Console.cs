#if PEGGLE_CONSOLE
using System;

namespace Sexy
{
    public partial class PortOptionsDialog
    {
        public override void Update()
        {
            base.Update();
            bool pointer = !MenuNav.ControllerActive;
            mPageButton.SetVisible(pointer);
            mDoneButton.SetVisible(pointer);
            UpdateLightBarVisible();
        }

        public override void DrawOverlay(Graphics g)
        {
            if (MenuNav.GetTopDialog(mApp) != this) return;
            g.PushState();
            g.Translate(-mX, -mY);
            g.ClearClipRect();
            ConsoleHelpBar.Draw(g, mApp.mHeight, (0, "Select"), (1, "Done"), (6, "Previous"), (5, "Next"));
            g.PopState();
        }

        // Enhanced's extra settings have no PS3 screen. Keep their pages and actions, with the
        // console's existing dialog controls. Coordinates here are local to the dialog: GetLeft
        // includes mX, which put the mobile layout's child controls beyond the right edge.
        private void ResizeConsole()
        {
            const int left = 35;
            const int top = 120;
            int column = (mWidth - left * 2 - 20) / 2;
            int right = left + column + 20;
            const int height = 50;
            const int step = 65;
            foreach (var group in new[] { mMenuThemeChecks, mNightsMenuChecks, mMainMenuMusicChecks, mAppIconChecks })
                if (group != null) foreach (var check in group) if (check != null) { check.mConsoleSwitch = true; check.mClip = false; }
            foreach (var check in new[] { mIntroVideoCheckbox, mDisableBlurCheckbox, mCheckForUpdatesCheckbox, mLazyLoadingCheckbox, mPCPegSizeCheckbox,
                mHighQualityPegsCheckbox, mFeverCameraCheckbox, mRandomMusicCheckbox, mPCMusicCheckbox, mPCBoardZoomCheckbox })
                if (check != null) { check.mConsoleSwitch = true; check.mClip = false; }
            for (int i = 0; i < mMenuThemeChecks.Length; i++)
                mMenuThemeChecks[i].Resize(left, top + i * step, column, height);
            for (int i = 0; i < mNightsMenuChecks.Length; i++)
                mNightsMenuChecks[i].Resize(right, top + i * step, column, height);
            // (No Nights Menu column on Console: Main Menu Theme takes its place at the top.)
            for (int i = 0; i < mMainMenuMusicChecks.Length; i++)
                mMainMenuMusicChecks[i].Resize(right, top + i * step, column, height);
            // The left column row for row with the right one's: Check for Updates, PC Music, Low Memory Mode (its
            // restart note below it), Intro Video, Stick Aim and the Lightbar under it; Glyphs beside Stick Aim
            // (user, 2026-12-29).
            mCheckForUpdatesCheckbox.Resize(left, top, column, height);
            mPCMusicCheckbox?.Resize(left, top + step, column, height);
            mLazyLoadingCheckbox.Resize(left, top + step * 2, column, height);
            mPCPegSizeCheckbox.Resize(left, top + step * 3, column, height);
            // Intro Video takes PC Peg Size's row (always on here, so hidden).
            mIntroVideoCheckbox?.Resize(left, top + step * 3, column, height);
            mPadGlyphsButton.Resize(right, top + step * 4, column, height);
            mHighQualityPegsCheckbox.Resize(right, top, column, height);
            // (Fever Camera is hidden: always on in this edition. The rows below it move up.)
            mFeverCameraCheckbox.Resize(right, top + step, column, height);
            mRandomMusicCheckbox.Resize(right, top + step, column, height);
            mPCBoardZoomCheckbox?.Resize(right, top + step * 2, column, height);
            mDisableBlurCheckbox.Resize(right, top + step * 3, column, height);
            mPadAimSlider.Resize(left, top + step * 4, column, height);
            mLightBarSlider.Resize(left, top + step * 5, column, height);
            // Save Data: Import left, Export right, under the page's heading.
            mImportSaveButton.Resize(left, top, column, height);
            mExportSaveButton.Resize(right, top, column, height);
            int footer = mHeight - 75;
            mPageButton.Resize(left, footer, column, 50);
            mDoneButton.Resize(right, footer, column, 50);
            if (mAppIconChecks != null) LayoutAppIcons(left, top, footer - 15, 28);
        }
    }
}
#endif
