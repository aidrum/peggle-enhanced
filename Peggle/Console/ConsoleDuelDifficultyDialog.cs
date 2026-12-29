#if PEGGLE_CONSOLE
namespace Sexy
{
    /// <summary>
    /// Port addition (Console edition): Master Duel's computer difficulty (the PS3's DuelDifficultyDialog: ctor 0x300324,
    /// opened by the board at 0x1fc224, layout vf29 0x30007c, press vf90 0x2ffee0, back vf46 0x2ffdc0). It comes between
    /// Master Duel's two character pickers (CharacterDialog.Console.cs): "CPU Difficulty" (shown as "CPU Level"), 350
    /// wide, 60 from the top of the PC space, with Easy, Normal, Hard and Master as dialog buttons stacked 10 apart. A
    /// press sets the computer's skill (-1, 0, 1, 2) and opens "Choose Opponent" (0x1fc38c); B goes back to "Choose
    /// Character". Port addition: a Back button for the mouse and touch, as the port's other console lists have.
    /// </summary>
    internal sealed class ConsoleDuelDifficultyDialog : ConsoleListDialog, INavHandler
    {
        private const int WIDTH = 0x15e;

        private const int ID_BACK = 4;

        private readonly Board mBoard;

        /// <summary>A difficulty was picked (so the close goes on to the opponent, not back).</summary>
        private int mPicked = -1;

        private ConsoleDuelDifficultyDialog(Board theBoard) : base(DialogId.DIALOG_CONSOLE_DUEL_DIFFICULTY, ConsoleStrings.Get("CPU Difficulty"))
        {
            mBoard = theBoard;
            mCloseOnButton = false;
            AddRow(BigMenuButton.MakeDialogButton(0, this, "Easy"));
            AddRow(BigMenuButton.MakeDialogButton(1, this, "Normal"));
            AddRow(BigMenuButton.MakeDialogButton(2, this, "Hard"));
            AddRow(BigMenuButton.MakeDialogButton(3, this, "Master"));
            AddRow(BigMenuButton.MakeDialogButton(ID_BACK, this, "Back"));
        }

        /// <summary>0x1fc224: made, placed centred in the PC's 800 at y 60 and dropped in over the board.</summary>
        public static void Show(Board theBoard)
        {
            ThunderballApp anApp = theBoard.mApp;
            anApp.KillDialog(DialogId.DIALOG_CONSOLE_DUEL_DIFFICULTY);
            ConsoleDuelDifficultyDialog aDialog = new ConsoleDuelDifficultyDialog(theBoard);
            aDialog.Resize(Constants.CONSOLE_PC_ORIGIN_X + (800 - WIDTH) / 2, Constants.CONSOLE_PC_ORIGIN_Y + 0x3c, WIDTH,
                aDialog.GetPreferredHeight(WIDTH));
            aDialog.DoScroll(1);
            anApp.AddDialog(aDialog.mId, aDialog);
        }

        /// <summary>The row of the skill last played against is selected first.</summary>
        NavTarget INavHandler.NavDefault()
        {
            int aRow = SkillToRow(CharacterDialog.sConsoleMasterSkill);
            return new NavTarget(mRows[aRow]);
        }

        /// <summary>vf90: Easy -1, Normal 0, Hard 1, Master 2 (the PlayerInfo skill values).</summary>
        private static int RowToSkill(int theRow)
        {
            return theRow - 1;
        }

        private static int SkillToRow(int theSkill)
        {
            return System.Math.Clamp(theSkill + 1, 0, 3);
        }

        public override void ButtonDepress(int theId)
        {
            if (IsScrolling() || mScrollingOff)
            {
                return;
            }
            if (theId >= 0 && theId < ID_BACK)
            {
                mPicked = theId;
            }
            Close();
        }

        /// <summary>A pick goes on to Choose Opponent; B (or Back) returns to Choose Character.</summary>
        protected override void Close()
        {
            if (mScrollingOff)
            {
                return;
            }
            ConsoleUISounds.Play(mPicked >= 0 ? "options_confirmed" : "options_cancelled");
            DoScrollOff(true);
            if (mPicked >= 0)
            {
                CharacterDialog.sConsoleMasterSkill = RowToSkill(mPicked);
                CharacterDialog.ShowConsoleMasterStep(mBoard, 1);
            }
            else
            {
                CharacterDialog.ShowConsoleMasterStep(mBoard, 0);
            }
        }
    }
}
#endif
