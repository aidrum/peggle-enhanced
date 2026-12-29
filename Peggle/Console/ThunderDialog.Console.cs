#if PEGGLE_CONSOLE
using System;
namespace Sexy
{
    public partial class ThunderDialog
    {
        // PS3 ThunderDialog's AlphaFader: +0.3 on entry, -0.4 on exit.
        internal float mConsoleDim = 1;
        internal LanListDialog mConsoleParent;
        private ConsoleBackdrop mConsoleBackdrop;
        private int mConsoleHomeX, mConsoleTargetX;
        private bool mConsoleMoving, mConsoleHasHome;
        private bool mConsoleEntering;
        // The entrance's sideways spring (see UpdateConsoleMotion): position, velocity and updates run.
        private float mConsoleEntranceX, mConsoleEntranceV;
        private int mConsoleEntranceFrame;

        // Recovered from the PS3 game running (Help & Options, RPCS3): the panel starts 220 px right of its spot and
        // springs in, v = v * 0.9 + (home - x) * 0.009, x += v (its X is the whole part), overshooting ~30 px left
        // and settling about 0.65 s in, after the drop (which keeps the ThunderDialog scroll law) has landed.
        private const float ENTRANCE_OFFSET = 220.0f;
        private const float ENTRANCE_DAMPING = 0.9f;
        private const float ENTRANCE_STIFFNESS = 0.009f;

        // Full-screen browsers and the live gameplay overlays provide their own backgrounds.
        // PS3 results, character and profile dialogs share ContinueDialog::Draw (0x405140).
        // Apply the modal blur policy here; Enhanced-only pickers follow it too.
        internal bool ConsoleUsesBlur => this is not LevelScreen && this is not TrophyScreen
            && this is not TrophyRoom && this is not ConsoleNightsLoader
            && this is not ReplayDialog && this is not SlotMachineDialog && !ConsoleNoBackdrop;

        /// <summary>
        /// The PS3's dialogs dim (and blur) what is behind them by default (ThunderDialog ctor 0x405b30 sets +0x1ac);
        /// the character pickers (0x2e3010 and the Duel ones) and the results (EndLevelDialog 0x326a98) turn it off,
        /// leaving the board in plain view.
        /// </summary>
        internal bool ConsoleNoBackdrop => this is CharacterDialog || this is EndLevelDialog;

        /// <summary>The frame's and the hanging stem's alpha, 0..1 (CharacterDialog's view-board fade, its +0x168).</summary>
        internal float mConsoleFrameAlpha = 1;

        internal bool ConsoleUsesEntranceDrift => this is LanListDialog || this is PortOptionsDialog
            || this is HelpScreen || this is CreditsScreen || this is MoreGamesScreen;

        /// <summary>0x4059f4: a dialog's Yes/No replaced by the console's dialog button, same id, listener and label.</summary>
        private static DialogButton MakeConsoleDialogButton(DialogButton theButton)
        {
            if (theButton == null) return null;
            BigMenuButton aButton = BigMenuButton.MakeDialogButton(theButton.mId, theButton.mButtonListener, theButton.mLabel);
            aButton.Resize(theButton.mX, theButton.mY, theButton.mWidth, theButton.mHeight);
            theButton.Dispose();
            return aButton;
        }

        internal void DrawConsoleBackground(Graphics g, float? opacity = null)
        {
            if (ConsoleBackdrop.Capturing) return;
            float anOpacity = opacity ?? mConsoleDim;
            if (!TopConsoleBackdrop(ref anOpacity)) return;
            mConsoleBackdrop ??= new ConsoleBackdrop();
            mConsoleBackdrop.Draw(g, this, anOpacity);
        }

        /// <summary>
        /// Port (user, 2026-12-29): with dialogs stacked, only the top one's backdrop is drawn; the dims stacked up
        /// into a heavy black without the blur, and each blur cost a capture. The top one dims (and blurs) as much
        /// as the most opaque under it, so the dimming doesn't dip while a dialog fades in over another or out.
        /// </summary>
        private bool TopConsoleBackdrop(ref float theOpacity)
        {
            WidgetManager aManager = mWidgetManager;
            if (aManager == null) return true;
            bool aBelow = true;
            foreach (Widget aWidget in aManager.mWidgets)
            {
                if (aWidget == this)
                {
                    aBelow = false;
                    continue;
                }
                if (aWidget is not ThunderDialog aDialog || !aDialog.mVisible || !aDialog.ConsoleUsesBlur) continue;
                if (!aBelow) return false;
                theOpacity = Math.Max(theOpacity, aDialog.mConsoleDim);
            }
            return true;
        }

        internal void AttachConsoleParent(LanListDialog parent)
        {
            mConsoleParent = parent;
            parent?.ParkConsolePanel();
        }

        private void SaveConsoleHome()
        {
            if (mConsoleHasHome) return;
            mConsoleHomeX = mX;
            mConsoleHasHome = true;
        }

        internal void BeginConsoleEntrance()
        {
            SaveConsoleHome();
            mConsoleTargetX = mConsoleHomeX;
            mConsoleMoving = false;
            mConsoleEntering = true;
            mConsoleEntranceX = mConsoleHomeX + ENTRANCE_OFFSET;
            mConsoleEntranceV = 0;
            mConsoleEntranceFrame = 0;
            Resize((int)mConsoleEntranceX, mY, mWidth, mHeight);
        }

        private void ParkConsolePanel()
        {
            SaveConsoleHome();
            mConsoleTargetX = -mWidth / 2;
            mConsoleMoving = true;
        }

        private void RestoreConsolePanel()
        {
            if (mWidgetManager == null || mScrollingOff) return;
            mConsoleTargetX = mConsoleHomeX;
            mConsoleMoving = true;
        }

        internal void UpdateConsoleMotion()
        {
            if (mScrollingOff) { mConsoleEntering = false; return; }
            if (mConsoleEntering)
            {
                // The first update holds still, as on PS3; then the spring runs on its own clock, past the landing.
                if (++mConsoleEntranceFrame > 1)
                {
                    mConsoleEntranceV = mConsoleEntranceV * ENTRANCE_DAMPING + (mConsoleHomeX - mConsoleEntranceX) * ENTRANCE_STIFFNESS;
                    mConsoleEntranceX += mConsoleEntranceV;
                    if (Math.Abs(mConsoleHomeX - mConsoleEntranceX) < 1.0f && Math.Abs(mConsoleEntranceV) < 1.0f)
                    {
                        mConsoleEntranceX = mConsoleHomeX;
                        mConsoleEntering = false;
                    }
                }
                Resize((int)mConsoleEntranceX, mY, mWidth, mHeight);
                return;
            }
            if (!mConsoleMoving) return;
            int delta = mConsoleTargetX - mX;
            int step = Math.Min(Math.Abs(delta), Math.Clamp(Math.Abs(delta) / 5, 1, 40));
            Resize(mX + Math.Sign(delta) * step, mY, mWidth, mHeight);
            mConsoleMoving = mX != mConsoleTargetX;
        }

        private void ReleaseConsoleParent()
        {
            mConsoleParent?.RestoreConsolePanel();
            mConsoleParent = null;
        }

        public override void Dispose()
        {
            ReleaseConsoleParent();
            mConsoleBackdrop?.Dispose();
            base.Dispose();
        }

        private void DrawConsoleSuspension(Graphics g)
        {
            // CharacterDialog's ctor sets the stem flag too (0x2e3010, +0x17f).
            if (this is not LanListDialog && this is not PortOptionsDialog && this is not MoreGamesScreen
                && this is not GameSelectDialog && this is not CharacterDialog && this is not UserDialog) return;
            ConsoleDialogStem.Draw(g, mWidth, mY, mInt114, (int)(255 * mConsoleFrameAlpha));
        }
    }
}
#endif
