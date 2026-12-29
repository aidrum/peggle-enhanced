#if PEGGLE_CONSOLE
using System;
using System.Collections.Generic;

namespace Sexy
{
    /// <summary>
    /// PS3 CreditsDialog: update 0x2f1bcc and draw 0x2f1f2c. A blurred background and a centred roll,
    /// 32px between lines, advancing 0.016 lines per update, with faded first/last rows.
    /// Enhanced's credits text is retained; closing restores its retained settings parent.
    /// </summary>
    public partial class CreditsScreen : INavHandler
    {
        private readonly List<StoryData> mConsoleCredits = new List<StoryData>();
        private float mConsoleCreditLine;
        private int mConsoleCreditDelay = 100;
        private bool mConsoleCreditsDone;
        private void InitConsole()
        {
            mScrollWidget.SetVisible(false);
            bool aStarted = false;
            foreach (StoryData aLine in mCreditsWidget.mStageInfo.mStoryText[1])
            {
                if (aStarted) mConsoleCredits.Add(aLine);
                else if (aLine.mText == " ") aStarted = true;
            }
            mBackButton = BigMenuButton.MakeDialogButton(0, this, "Back");
            AddWidget(mBackButton);
        }

        private void ResizeConsole()
        {
            mBackButton?.Resize(Constants.CONSOLE_PC_ORIGIN_X + 290, Constants.CONSOLE_PC_ORIGIN_Y + 560, 220, 50);
        }

        public override void Update()
        {
            base.Update();
            if (IsScrolling() || mConsoleCreditsDone) return;
            if (mConsoleCreditDelay > 0) { mConsoleCreditDelay--; return; }
            mConsoleCreditLine += 0.016f;
            if (mConsoleCreditLine >= mConsoleCredits.Count)
            {
                mConsoleCreditsDone = true;
                CloseConsoleCredits();
            }
            MarkDirty();
        }

        public override void MouseWheel(int theDelta)
        {
            mConsoleCreditLine = Math.Clamp(mConsoleCreditLine - theDelta / 120f * 3, 0, Math.Max(0, mConsoleCredits.Count - 1));
            mConsoleCreditDelay = 200;
            MarkDirty();
        }

        bool INavHandler.NavAction(NavAction theAction)
        {
            if (theAction == NavAction.Back) { ButtonDepress(0); return true; }
            if (theAction != NavAction.Up && theAction != NavAction.Down) return false;
            mConsoleCreditLine = Math.Clamp(mConsoleCreditLine + (theAction == NavAction.Down ? 1 : -1), 0, Math.Max(0, mConsoleCredits.Count - 1));
            mConsoleCreditDelay = 200;
            return true;
        }

        private void DrawConsole(Graphics g)
        {
            DrawConsoleBackground(g);
            g.PushState();
            // First/last rows already fade. Keep their complete glyph bounds visible
            // throughout the fade rather than cutting ascenders against a second viewport.
            g.ClearClipRect();
            int aFirst = (int)mConsoleCreditLine;
            float aFraction = mConsoleCreditLine - aFirst;
            int aCenter = Constants.CONSOLE_PC_ORIGIN_X + 400;
            int aTop = Constants.CONSOLE_PC_ORIGIN_Y + 48;
            for (int i = 0; i <= 16 && aFirst + i < mConsoleCredits.Count; i++)
            {
                StoryData aLine = mConsoleCredits[aFirst + i];
                Font aFont = aLine.mParam == 1 ? ConsoleRes.GetFontById("FONT_OVERLOAD24GRAD2")
                    : aLine.mParam <= 2 ? Res.FONT_OVERLOAD16OUTLINE : Res.FONT_OVERLOAD12OUTLINE;
                int aColor = aLine.mParam == 1 ? 0xffff00 : aLine.mParam <= 2 ? 0xffff88 : 0xffffaa;
                int anAlpha = i == 0 ? (int)(255 * (1 - aFraction)) : i == 16 ? (int)(255 * aFraction) : 255;
                int y = aTop + (int)((i - aFraction) * 32);
                g.SetFont(aFont);
                g.SetColor(SexyUtil.MakeColor(aColor, anAlpha));
                float aScale = Math.Min(1, 760f / Math.Max(1, aFont.StringWidth(aLine.mText)));
                g.PushState();
                g.SetScale(aScale, 1, aCenter, y);
                g.DrawString(aLine.mText, aCenter - aFont.StringWidth(aLine.mText) / 2, y);
                g.PopState();
            }
            g.PopState();
        }

        private void CloseConsoleCredits()
        {
            if (mScrollingOff) return;
            ConsoleUISounds.Play("options_cancelled");
            var parent = mConsoleParent;
            DoScrollOff(true);
            mApp.mCreditsScreen = null;
            if (parent == null) mApp.DoOptionsDialog();
            else mApp.mWidgetManager.SetFocus(parent);
        }

    }
}
#endif
