using System;
using System.Text;
using static Sexy.Layout;

namespace Sexy
{
    /// <summary>
    /// Create/rename profile dialog (Sexy::NewUserDialog). On first launch it is drawn as the
    /// Peggle Institute certificate with today's date; once a name is accepted the "approved"
    /// stamp slams down and the main menu opens.
    /// </summary>
    public partial class NewUserDialog : ThunderDialog, EditListener
    {
        public ThunderballApp mApp;                               // 0x12c

        public EditWidget mNameWidget;                            // 0x130

        public bool mCertificate;                                 // 0x134

        public string mDateString = "";                           // 0x138

        public int mStampCounter;                                 // 0x13c

        public bool mNeedFocus;                                   // 0x140

        public bool mShowApproval;                                // 0x141

        public int mFocusDelay;                                   // 0x144

        /// <param name="theDialogId">Port addition: another id for the dialog (Import Save Data's naming prompt, as a rename).</param>
        public NewUserDialog(ThunderballApp theApp, bool isRename, bool isCertificate, bool canCancel, int theDialogId = -1)
            : base(theDialogId >= 0 ? theDialogId : isRename ? DialogId.DIALOG_RENAME_USER : DialogId.DIALOG_CREATE_USER, true,
                isRename ? SexyAppBase.Loc("Rename User") : SexyAppBase.Loc("New User"),
                SexyAppBase.Loc("Please enter your name."), "", 2)
        {
            mApp = theApp;
            mCertificate = isCertificate;
#if !PEGGLE_CONSOLE
            mWidth = mCertificate ? Res.IMAGE_CERTIFICATE.mWidth : NEWUSER_NOCERTIFICATE_W;
#endif
            mNeedFocus = false;
            mFocusDelay = 2;
            mStampCounter = 0;
            mShowApproval = false;
            mNameWidget = SexyUtil.CreateEditWidget(0, this, mCertificate);
            mNameWidget.mAllowEmptyReturn = true;
            if (mCertificate)
            {
                DateTime now = DateTime.Now;
                string format = SexyAppBase.Loc("m/d/y");
                StringBuilder sb = new StringBuilder();
                foreach (char c in format)
                {
                    switch (char.ToLowerInvariant(c))
                    {
                    case 'y':
                        sb.Append(now.Year);
                        break;
                    case 'm':
                        sb.Append(now.Month);
                        break;
                    case 'd':
                        sb.Append(now.Day);
                        break;
                    default:
                        sb.Append(c);
                        break;
                    }
                }
                mDateString = sb.ToString();
                mNameWidget.SetFont(SexyUtil.GetFontById((int)ResourceId.FONT_PLAIN_ID));
                mNameWidget.SetColor(2, SexyUtil.MakeColor(0x60));
                mNameWidget.SetColor(3, SexyUtil.MakeColor(0x80));
                mNameWidget.SetColor(4, SexyUtil.MakeColor(0xffffff));
            }
            mNameWidget.mMaxChars = 7;
            mNameWidget.mAutoCapitalization = 1;
            mNoButton.SetVisible(false);
            mYesButton.SetVisible(false);
#if PEGGLE_CONSOLE
            mButtonHeight = 50;
            mNoButton.SetVisible(canCancel);
            if (mCertificate)
            {
                InitConsoleCertificate();
            }
            else
            {
                mWidth = ConsoleListDialog.WIDTH;
                mYesButton.SetVisible(true);
                mNameWidget.SetFont(Res.FONT_PLAIN);
            }
#endif
        }

        public override void Dispose()
        {
            RemoveAllWidgets(true, false);
            mNameWidget?.Dispose();
#if PEGGLE_CONSOLE
            DisposeConsole();
#endif
            base.Dispose();
        }

        public override int GetPreferredHeight(int theWidth)
        {
#if PEGGLE_CONSOLE
            return mCertificate ? ConsoleCertificateHeight : 300;
#endif
            if (!mCertificate)
            {
                return base.GetPreferredHeight(theWidth) + NEWUSER_NOCERTIFICATE_PADDING_H;
            }
            return Res.IMAGE_CERTIFICATE.mHeight;
        }

        public override void AddedToManager(WidgetManager theWidgetManager)
        {
            base.AddedToManager(theWidgetManager);
            theWidgetManager.AddWidget(mNameWidget);
#if PEGGLE_CONSOLE
            if (mConsoleOkButton != null)
            {
                theWidgetManager.AddWidget(mConsoleOkButton);
            }
#endif
            mNeedFocus = true;
        }

        public override void RemovedFromManager(WidgetManager theWidgetManager)
        {
            base.RemovedFromManager(theWidgetManager);
            theWidgetManager.RemoveWidget(mNameWidget);
#if PEGGLE_CONSOLE
            if (mConsoleOkButton != null)
            {
                theWidgetManager.RemoveWidget(mConsoleOkButton);
            }
#endif
        }

        public override void Resize(int theX, int theY, int theWidth, int theHeight)
        {
            base.Resize(theX, theY, theWidth, theHeight);
#if PEGGLE_CONSOLE
            if (mCertificate)
            {
                PlaceConsoleCertificate();
                return;
            }
            mNameWidget.Resize(mX + 55, mY + 145, mWidth - 110, 32);
            mYesButton.Resize(mX + 55, mY + 220, (mWidth - 120) / 2, 50);
            mNoButton.Resize(mYesButton.mX + mYesButton.mWidth + 10, mY + 220, (mWidth - 120) / 2, 50);
            return;
#endif
            if (!mCertificate)
            {
                mNameWidget.Resize(NEWUSER_NOCERTIFICATE_NAME_EDIT_X + mX, NEWUSER_NOCERTIFICATE_NAME_EDIT_Y + mY,
                    mWidth - NEWUSER_NOCERTIFICATE_NAME_EDIT_W, NEWUSER_NOCERTIFICATE_NAME_EDIT_H);
            }
            else
            {
#if PEGGLE_IPHONE
                mNameWidget.Resize(SexyUtil.gGutterWidth + NEWUSER_CERTIFICATE_NAME_EDIT_X, NEWUSER_CERTIFICATE_NAME_EDIT_Y,
                    NEWUSER_CERTIFICATE_NAME_EDIT_W, NEWUSER_CERTIFICATE_NAME_EDIT_H);
#else
                mNameWidget.Resize(NEWUSER_CERTIFICATE_NAME_EDIT_X, NEWUSER_CERTIFICATE_NAME_EDIT_Y + mY,
                    NEWUSER_CERTIFICATE_NAME_EDIT_W, NEWUSER_CERTIFICATE_NAME_EDIT_H);
#endif
            }
        }

        public override void Update()
        {
#if PEGGLE_CONSOLE
            if (mCertificate)
            {
                PlaceConsoleCertificate();
            }
#elif !PEGGLE_IPHONE
            if (mCertificate)
            {
                mNameWidget.mY = NEWUSER_CERTIFICATE_NAME_EDIT_Y + mY;
            }
#endif
            if (mNeedFocus && !IsScrolling())
            {
                if (mFocusDelay == 0)
                {
                    mWidgetManager?.SetFocus(mNameWidget);
                    mNeedFocus = false;
                }
                else
                {
                    mFocusDelay--;
                }
            }
            base.Update();
            if (mShowApproval && mStampCounter < 1)
            {
                mStampCounter = 1;
                mApp.PlaySample(Res.SOUND_STAMP);
            }
            if (mStampCounter != 0)
            {
                mStampCounter++;
#if PEGGLE_CONSOLE
                // (PC: the dialog leaves 75 updates after the stamp.)
                if (mStampCounter == CONSOLE_STAMP_END)
#else
                if (mStampCounter == 0x82)
#endif
                {
                    if (mApp.mPlayerInfo == null)
                    {
                        mStampCounter = 0;
                    }
                    else
                    {
                        mApp.KillDialog(DialogId.DIALOG_USER);
                        mApp.DoScrollOff(mId);
                        if (mApp.mMainMenu == null)
                        {
                            mApp.ShowMainMenu();
                        }
                        else
                        {
                            mWidgetManager?.SetFocus(mApp.mMainMenu);
                        }
                    }
                }
            }
        }

        public override void Draw(Graphics g)
        {
            if (!mCertificate)
            {
                base.Draw(g);
#if PEGGLE_IPHONE
                EditDialog.DrawEditBox(g, mNameWidget, 0);
#else
                SexyUtil.DrawEditBox(g, mNameWidget, this);
#endif
                return;
            }
#if PEGGLE_CONSOLE
            DrawConsoleCertificate(g);
            return;
#endif
            g.DrawImage(Res.IMAGE_CERTIFICATE, 0, 0);
            g.SetColor(SexyUtil.MakeColor(0x80));
            g.SetFont(SexyUtil.GetFontById((int)ResourceId.FONT_PLAIN_ID));
            g.DrawString(mDateString, NEWUSER_CERTIFICATE_DATE_X - g.GetFont().StringWidth(mDateString) / 2, NEWUSER_CERTIFICATE_DATE_Y);
            if (mStampCounter > 0)
            {
                DeferOverlay(0);
            }
        }

        public override void DrawOverlay(Graphics g)
        {
            if (mStampCounter <= 0)
            {
                return;
            }
            const int growTime = 0x14;
            float scale = 1.0f;
            if (mStampCounter < growTime)
            {
                scale = (1.0f - mStampCounter / (float)growTime) * 2.0f + 1.0f;
            }
#if PEGGLE_CONSOLE
            Image stamp = ConsoleRes.GetImageByPath("images/mainmenu/approvedstamp_pc");
            int aStampX = CONSOLE_STAMP_X, aStampY = CONSOLE_STAMP_Y;
            if (stamp == null)
            {
                return;
            }
#else
            Image stamp = mApp.mNightsMode ? Res.IMAGE_MM_NIGHTS_APPROVEDSTAMP : Res.IMAGE_MM_APPROVEDSTAMP;
            int aStampX = NEWUSER_APPROVED_STAMP_X, aStampY = NEWUSER_APPROVED_STAMP_Y;
#endif
            int w = (int)(stamp.mWidth * scale);
            int h = (int)(stamp.mHeight * scale);
            g.DrawImage(stamp, new TRect(aStampX - w / 2, aStampY - h / 2, w, h), new TRect(0, 0, stamp.mWidth, stamp.mHeight));
        }

        public void EditWidgetText(int theId, string theString)
        {
            mApp.DialogButtonDepress(mId, 1000);
        }

        public bool AllowChar(int theId, char theChar)
        {
            if (theChar == '^')
            {
                return false;
            }
            return (theChar < 0x80 && char.IsLetterOrDigit(theChar)) || theChar == ' ';
        }

        public bool AllowText(int theId, string theText)
        {
            return true;
        }

        public bool AllowClear(int theId)
        {
            return true;
        }

        /// <summary>The typed name with runs of spaces collapsed and no leading/trailing space.</summary>
        public string GetName()
        {
            char prev = ' ';
            StringBuilder sb = new StringBuilder();
            foreach (char c in mNameWidget.mString)
            {
                if (c == ' ')
                {
                    if (prev != ' ')
                    {
                        sb.Append(' ');
                    }
                }
                else
                {
                    sb.Append(c);
                }
                prev = c;
            }
            if (sb.Length > 0 && sb[sb.Length - 1] == ' ')
            {
                sb.Length--;
            }
            return sb.ToString();
        }

        public void SetName(string theName)
        {
            mNameWidget.SetText(theName);
        }

        public void DoApproved()
        {
            mShowApproval = true;
        }
    }
}
