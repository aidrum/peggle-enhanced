using System;

namespace Sexy
{
    /// <summary>
    /// Port addition (LAN lobbies): a player's popup, in place of the PS3/Xbox lobby's Show Gamer Card. The host gets
    /// Kick Player (PS3 "Kick Player", "Are you sure that you want to kick %s?"; the kicked player is told "You've
    /// been kicked!"), Ban Player (kicked and turned away for the rest of the room) and Cancel. Only the host gets it.
    /// </summary>
    internal sealed class LanPlayerDialog : LanListDialog
    {
        private const int ID_KICK = 0;
        private const int ID_BAN = 1;
        private const int ID_CANCEL = 2;

        private readonly Action<bool> mKick;

        /// <param name="theKick">The host's kick (true: ban).</param>
        public LanPlayerDialog(string theName, Action<bool> theKick) : base(DialogId.DIALOG_LAN_PLAYER, theName)
        {
            mKick = theKick;
            AddRow(LanUi.Button(ID_KICK, this, "Kick Player"));
            AddRow(LanUi.Button(ID_BAN, this, "Ban Player"));
            AddRow(LanUi.Button(ID_CANCEL, this, "Cancel"));
        }

        public override void ButtonDepress(int theId)
        {
            if (IsScrolling())
            {
                return;
            }
            switch (theId)
            {
                case ID_KICK:
                case ID_BAN:
                    mKick?.Invoke(theId == ID_BAN);
                    Close();
                    break;
                case ID_CANCEL:
                    Close();
                    break;
            }
        }

        /// <summary>Opens the popup for theName.</summary>
        internal static void Show(string theName, Action<bool> theKick)
        {
            ThunderballApp anApp = (ThunderballApp)GlobalStaticVars.gSexyAppBase;
            if (anApp.GetDialogCount() != 0)
            {
                return;
            }
            ConsoleUISounds.Play("options_confirmed");
            anApp.DoConsoleSubOptions(new LanPlayerDialog(theName, theKick));
        }
    }
}
