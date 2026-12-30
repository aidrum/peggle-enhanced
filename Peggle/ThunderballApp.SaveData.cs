using static Sexy.Layout;

namespace Sexy
{
    /// <summary>
    /// Port addition: Extra Options' Save Data page (SaveDataTransfer). Export Save Data picks a player from the player
    /// list (OK and Cancel only) and saves them as "&lt;name&gt;.peggle" where the host's file picker says. Import Save
    /// Data opens the host's file picker and adds the player in the file picked under their name, first asking for
    /// another (the rename prompt) when it's taken here or can't be a name.
    /// </summary>
    public partial class ThunderballApp
    {
        /// <summary>The file being imported while its naming prompt is up.</summary>
        private SaveDataTransfer.ImportData mPendingImport;

        // ---------------------------------------------------------------- export

        public void DoExportUserDialog()
        {
            KillDialog(DialogId.DIALOG_EXPORT_USER);
            UserDialog dialog = new UserDialog(this, true);
            dialog.mContentInsets.mBottom /= 2;
#if PEGGLE_CONSOLE
            SexyUtil.PositionDialog(dialog, ConsoleListDialog.WIDTH, false, -1);
#elif PEGGLE_IPHONE
            SexyUtil.PositionDialog(dialog, mWidth, false, -1);
#else
            SexyUtil.PositionDialog(dialog, SCREEN_WIDTH, false, -1);
#endif
            dialog.DoScroll(1);
            AddDialog(DialogId.DIALOG_EXPORT_USER, dialog);
        }

        public void FinishExportUserDialog(bool theOk)
        {
            UserDialog dialog = GetDialog(DialogId.DIALOG_EXPORT_USER) as UserDialog;
            if (dialog == null)
            {
                return;
            }
            string aName = dialog.GetSelName();
            DoScrollOff(DialogId.DIALOG_EXPORT_USER);
            if (!theOk || !mProfileMgr.GetProfileMap().TryGetValue(aName, out PlayerInfo aPlayer))
            {
                return;
            }
            byte[] aFile = SaveDataTransfer.Export(this, aPlayer);
            string aPlayerName = aPlayer.mName;
            NativeFilePicker.Save(aPlayerName + SaveDataTransfer.EXTENSION, aFile, theResult =>
            {
                if (theResult == FilePickResult.Done)
                {
                    DoSaveDataMessage(Loc("Export Complete"), CFormat.StrFormat(Loc("'%S' has been exported."), aPlayerName));
                }
                else if (theResult == FilePickResult.Failed)
                {
                    DoSaveDataMessage(Loc("Export Failed"), Loc("The save data couldn't be written there."));
                }
            });
        }

        // ---------------------------------------------------------------- import

        public void DoImportSaveData()
        {
            NativeFilePicker.Open(SaveDataTransfer.EXTENSION, (theResult, theData, theFileName) =>
            {
                if (theResult == FilePickResult.Failed)
                {
                    DoSaveDataMessage(Loc("Import Failed"), Loc("The file couldn't be opened."));
                    return;
                }
                if (theResult != FilePickResult.Done)
                {
                    return;
                }
                SaveDataTransfer.ImportData anImport = SaveDataTransfer.Parse(theData, theFileName, out string anError);
                if (anImport == null)
                {
                    DoSaveDataMessage(Loc("Import Failed"), anError);
                    return;
                }
                string aName = SaveDataTransfer.CleanName(anImport.mName);
                if (aName.Length == 0 || mProfileMgr.GetProfileMap().ContainsKey(aName))
                {
                    mPendingImport = anImport;
                    DoImportUserDialog(aName);
                    return;
                }
                FinishImport(anImport, aName);
            });
        }

        /// <summary>The naming prompt: the rename dialog, with the name in the file (if it can be one) to change.</summary>
        private void DoImportUserDialog(string theName)
        {
            KillDialog(DialogId.DIALOG_IMPORT_USER);
            NewUserDialog dialog = new NewUserDialog(this, true, false, true, DialogId.DIALOG_IMPORT_USER);
            dialog.mDialogHeader = Loc("Import User");
            dialog.mDialogLines = theName.Length == 0 ? Loc("Please enter your name.")
                : CFormat.StrFormat(Loc("'%S' is already taken. Please enter another name."), theName);
            int width = dialog.mWidth;
#if PEGGLE_CONSOLE
            SexyUtil.PositionDialog(dialog, width, false, -1);
#elif PEGGLE_IPHONE
            dialog.Resize((mWidth - width) / 2, 10, width, dialog.GetPreferredHeight(width));
#else
            dialog.Resize((mWidth - width) / 2, RENAME_USER_TEXT_OFFSET_Y, width, dialog.GetPreferredHeight(width));
#endif
            dialog.SetName(theName);
            dialog.DoScroll(1);
            AddDialog(DialogId.DIALOG_IMPORT_USER, dialog);
        }

        public void FinishImportUserDialog(bool theOk)
        {
            NewUserDialog dialog = GetDialog(DialogId.DIALOG_IMPORT_USER) as NewUserDialog;
            if (dialog == null || mPendingImport == null)
            {
                DoScrollOff(DialogId.DIALOG_IMPORT_USER);
                return;
            }
            if (!theOk)
            {
                mPendingImport = null;
                DoScrollOff(DialogId.DIALOG_IMPORT_USER);
                return;
            }
            string aName = dialog.GetName();
            if (aName.Length == 0)
            {
                DoDialogScroll(DialogId.DIALOG_IMPORT_USER_ERROR, true, Loc("Enter Your Name"), Loc("Please enter your name."), Loc("OK"), 3);
                return;
            }
            if (mProfileMgr.GetProfileMap().ContainsKey(aName))
            {
                DoDialogScroll(DialogId.DIALOG_IMPORT_USER_ERROR, true, Loc("Name Conflict"),
                    Loc("The name you entered is already being used.  Please enter a unique player name."), Loc("OK"), 3);
                return;
            }
            SaveDataTransfer.ImportData anImport = mPendingImport;
            mPendingImport = null;
            DoScrollOff(DialogId.DIALOG_IMPORT_USER);
            FinishImport(anImport, aName);
        }

        private void FinishImportNameError()
        {
            DoScrollOff(DialogId.DIALOG_IMPORT_USER_ERROR);
            if (GetDialog(DialogId.DIALOG_IMPORT_USER) is NewUserDialog anOwner)
            {
                mWidgetManager.SetFocus(anOwner.mNameWidget);
            }
        }

        /// <summary>
        /// Adds the imported player. Off the board it becomes the current player, as a new user does (a game in
        /// progress keeps its player: the pause menu reaches Extra Options on Console).
        /// </summary>
        private void FinishImport(SaveDataTransfer.ImportData theImport, string theName)
        {
            mPlayerInfo?.SaveIfDirty();
            if (SaveDataTransfer.Apply(this, theImport, theName) == null)
            {
                DoSaveDataMessage(Loc("Import Failed"), Loc("The save data couldn't be added."));
                return;
            }
            if (mBoard == null)
            {
                PlayerInfo aPlayer = mProfileMgr.GetProfile(theName);
                if (aPlayer != null)
                {
                    mPlayerInfo = aPlayer;
                    mPlayerInfo.UpdatePeggleAcedLevels(this);
                    mMainMenu?.SyncPlayerInfo();
                    CheckMaxStage();
                }
                if (string.IsNullOrEmpty(mStatsMgr.mPlayerName) && mPlayerInfo != null)
                {
                    mStatsMgr.mPlayerName = mPlayerInfo.mName;
                }
            }
            mWidgetManager.MarkAllDirty();
            DoSaveDataMessage(Loc("Import Complete"), CFormat.StrFormat(Loc("'%S' has been imported."), theName));
        }

        private void DoSaveDataMessage(string theHeader, string theLines)
        {
            KillDialog(DialogId.DIALOG_SAVE_DATA_MESSAGE);
            DoDialogScroll(DialogId.DIALOG_SAVE_DATA_MESSAGE, true, theHeader, theLines, Loc("OK"), 3);
        }

        /// <summary>The Save Data dialogs' buttons (DialogButtonDepress); false for other dialogs.</summary>
        private bool SaveDataButtonDepress(int theDialogId, bool theYes)
        {
            switch (theDialogId)
            {
            case DialogId.DIALOG_EXPORT_USER:
                FinishExportUserDialog(theYes);
                return true;
            case DialogId.DIALOG_IMPORT_USER:
                FinishImportUserDialog(theYes);
                return true;
            case DialogId.DIALOG_IMPORT_USER_ERROR:
                FinishImportNameError();
                return true;
            }
            return false;
        }
    }
}
