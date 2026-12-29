using System;
using System.Collections.Generic;
using Sexy.Net;
namespace Sexy
{
    /// <summary>LAN Peg Party: Host a Match, Join a Match, Back.</summary>
    internal sealed class LanPartyMenuDialog : LanListDialog
    {
        private const int ID_HOST = 0;
        private const int ID_JOIN = 1;
        private const int ID_BACK = 2;

        public LanPartyMenuDialog() : base(DialogId.DIALOG_LAN_MENU, "LAN Peg Party")
        {
            AddRow(new ConsoleTextRow(() => SexyAppBase.Loc("Party with up to 4 players on the same network. All players need the same version of Peggle Enhanced."), 0x46));
            AddRow(LanUi.Button(ID_HOST, this, "Host a Match"));
            AddRow(LanUi.Button(ID_JOIN, this, "Join a Match"));
            AddRow(LanUi.Button(ID_BACK, this, "Back"));
        }

        public override void ButtonDepress(int theId)
        {
            if (IsScrolling())
            {
                return;
            }
            switch (theId)
            {
                case ID_HOST:
                    LanParty.StartHosting();
                    break;
                case ID_JOIN:
                    LanBrowserScreen.Show(true);
                    break;
                case ID_BACK:
                    Close();
                    break;
            }
        }
    }

}
