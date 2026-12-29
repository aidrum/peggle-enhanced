#if !PEGGLE_CONSOLE
namespace Sexy
{
    /// <summary>
    /// Port addition (iPhone and HD): the main menu's Multiplayer popup, the edition's own buttons one under
    /// another: LAN Peg Party and LAN Duel (their Host / Join menus, as the Console's Multi Player page opens), Local
    /// Duel (the Duel the button used to start) and Cancel.
    /// </summary>
    internal sealed class MultiplayerDialog : LanListDialog
    {
        private const int ID_PARTY = 0;
        private const int ID_LAN_DUEL = 1;
        private const int ID_LOCAL_DUEL = 2;
        private const int ID_CANCEL = 3;

        /// <summary>The Duel button was held (its random level carries to Local Duel).</summary>
        private readonly bool mRandomLevel;

        private MultiplayerDialog(bool theRandomLevel) : base(DialogId.DIALOG_MULTIPLAYER, "Multiplayer")
        {
            mRandomLevel = theRandomLevel;
            AddButton(ID_PARTY, "LAN Peg Party");
            AddButton(ID_LAN_DUEL, "LAN Duel");
            AddButton(ID_LOCAL_DUEL, "Local Duel");
            AddButton(ID_CANCEL, "Cancel");
        }

        public static void Show(bool theRandomLevel)
        {
            ThunderballApp anApp = (ThunderballApp)GlobalStaticVars.gSexyAppBase;
            anApp.DoConsoleSubOptions(new MultiplayerDialog(theRandomLevel));
        }

        public override void ButtonDepress(int theId)
        {
            if (IsScrolling())
            {
                return;
            }
            ThunderballApp anApp = (ThunderballApp)GlobalStaticVars.gSexyAppBase;
            switch (theId)
            {
                case ID_PARTY:
                    anApp.KillDialog(this);
                    LanParty.ShowMenu();
                    break;
                case ID_LAN_DUEL:
                    anApp.KillDialog(this);
                    LanDuel.ShowMenu();
                    break;
                case ID_LOCAL_DUEL:
                    anApp.KillDialog(this);
                    anApp.mMainMenu?.StartLocalDuel(mRandomLevel);
                    break;
                case ID_CANCEL:
                    Close();
                    break;
            }
        }
    }
}
#endif
