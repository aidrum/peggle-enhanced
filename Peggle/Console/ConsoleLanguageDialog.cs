#if PEGGLE_CONSOLE
using System.Collections.Generic;

namespace Sexy
{
    internal sealed class ConsoleLanguageDialog : ConsoleListDialog
    {
        public ConsoleLanguageDialog() : base(DialogId.DIALOG_CONSOLE_LANGUAGE, "Language")
        {
            for (int i = 0; i < ThunderballApp.LANGUAGE_COUNT; i++)
                AddRow(BigMenuButton.MakeDialogButton(i, this, ThunderballApp.LANGUAGE_NAMES[i]));
            AddRow(BigMenuButton.MakeDialogButton(ThunderballApp.LANGUAGE_COUNT, this, "Back"));
        }

        public override void ButtonDepress(int id)
        {
            if (IsScrolling()) return;
            if (id == ThunderballApp.LANGUAGE_COUNT) Close();
            else if (id >= 0 && id < ThunderballApp.LANGUAGE_COUNT)
            {
                var app = (ThunderballApp)GlobalStaticVars.gSexyAppBase;
                if ((int)Constants.Language == id) Close();
                else
                {
                    app.mConsoleLanguageRequested = id;
                    app.mLanguageChangePending = true;
                }
            }
        }
    }

    public partial class ThunderballApp
    {
        internal int mConsoleLanguageRequested = -1;

        private void ChangeConsoleLanguage()
        {
            int language = mConsoleLanguageRequested;
            mConsoleLanguageRequested = -1;
            if (mBoard != null || mMainMenu == null || language < 0 || language >= LANGUAGE_COUNT) return;
            ConsoleUISounds.Play("options_confirmed");
            KillDialog(DialogId.DIALOG_CONSOLE_LANGUAGE);
            KillDialog(DialogId.DIALOG_CONSOLE_HELP_OPTIONS);
            Constants.Language = (Constants.LanguageIndex)language;
            RegistryWriteInteger("Language", language);
            CommitSettings();
            CleanupScreen(mMainMenu);
            mMainMenu = null;
            LoadLanguageStrings();
            // The console art in the new language (the Xbox language paks' images, tools/build_console_languages.py),
            // and the HD ids drawn with it (ConsoleSprites) extracted again with the rest of the localized groups.
            var aDropped = ConsoleRes.DropRelocalized();
            List<string> aGroups = mResourceManager.ReloadLocalizedImages();
            foreach (string group in mResourceManager.LoadedGroupsOf(ConsoleSprites.Forget(aDropped)))
                if (!aGroups.Contains(group)) aGroups.Add(group);
            foreach (string group in aGroups)
                if (!Res.ExtractResourcesByName(mResourceManager, group, true)) ShowResourceError(true);
            MakeFeverStars();
            mCharacterMgr.Load();
            mStageMgr.Load(null);
            mTrophyMgr.Load(null);
            mMainMenu = new MainMenu(this);
            AddScreen(mMainMenu);
            DoConsoleSubOptions(new ConsoleHelpOptionsDialog());
        }
    }
}
#endif
