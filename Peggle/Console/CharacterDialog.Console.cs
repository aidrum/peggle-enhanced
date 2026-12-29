#if PEGGLE_CONSOLE
using System;
using Microsoft.Xna.Framework;

namespace Sexy
{
    /// <summary>
    /// Port addition (Console edition): the console's character picker (PS3 CharacterDialog: ctor 0x2e3010, layout vf29
    /// 0x2e0934, draw vf14 0x2e7764, info 0x2e699c, press vf90 0x2e2d20, height vf84 0x2deee8). A dialog 400 wide (520 in
    /// Duel) in PC space, centred, 60 from the top (10 in Duel), with the masters' tiles two a row from (30,70) (a second
    /// column of tiles for player two at width-160 in Duel), 61x62 and 71/72 apart, each in IMAGE_DLG_BLUEFRAME; the one
    /// under the cursor (or focused) bright in IMAGE_DLG_SELECTORFRAME, the others darkened. Single player shows its
    /// feature portrait at (180,80) with the name, power and description under it. Mouse/touch use Enhanced's PC Nights
    /// select-then-confirm flow; controller entry retains the console's immediate pick and simultaneous Duel columns.
    /// The port's 11 masters and Random are the console's Marina layout (12 tiles, Random the square tile).
    /// Duel follows the PS3's two Duels instead of the PC's Friend/Computer switches: Master Duel (Single Player; the
    /// PS3's DuelCharacterDialog, ctor 0x2fe38c, press 0x2fe0e4) is "Choose Character" in the single-player layout, then
    /// the CPU Level dialog (ConsoleDuelDifficultyDialog), then "Choose Opponent", the same layout again; Same Device
    /// Duel (Multi Player; the PS3's MultiCharacterDialog, ctor 0x383438, draw 0x3812e0, VS panel 0x37e7f0) depends on the input: with two pads it is "Two
    /// Player Selection" as the PS3's: both columns with the VS panel between them, each pad moving its own column's
    /// cursor, A stamping it READY (B takes it back), the reveal once both are in (CharacterDialog.Lan.cs draws it, for
    /// the LAN duel too). With one pad (or the TV remote) it is two single-player pickers, "Player 1" then "Player 2".
    /// With the mouse or touch it is the PC Nights way: the two columns, either pick made or changed at any time, no
    /// READY, and "Play Now!" starts the duel.
    /// </summary>
    public partial class CharacterDialog
    {
        private const int CONSOLE_TILE_W = 0x3d;

        private const int CONSOLE_TILE_H = 0x3e;

        private const int CONSOLE_TILE_STEP_X = 0x47;

        private const int CONSOLE_TILE_STEP_Y = 0x48;

        private const int CONSOLE_P2_ID = 0xc;

        /// <summary>True once the console layout is made (the hooks in the shared code check it).</summary>
        private bool mConsole;

        /// <summary>The console's two-player selection (Same Device or LAN Duel, not a Challenge duel): both columns at once.</summary>
        private bool mConsoleDuel;

        /// <summary>Same Device Duel's two-column selection (MultiCharacterDialog): two pads, or the pointer.</summary>
        private bool mConsoleLocal;

        /// <summary>Same Device Duel with two pads (each player picks with their own, READY stamps); else the pointer's.</summary>
        private bool mLocalTwoPads;

        /// <summary>Same Device Duel, two pads: each column confirmed (stamped READY).</summary>
        private readonly bool[] mLocalDone = new bool[2];

        /// <summary>Same Device Duel, two pads: each pad's held direction (-1 none) and the polls it has been held.</summary>
        private readonly int[] mLocalPadDir = { -1, -1 };

        private readonly int[] mLocalPadHeld = new int[2];

        /// <summary>The PadPlayers poll last read (an update can run more than once a poll).</summary>
        private int mLocalPadFrame = int.MinValue;

        /// <summary>Same Device Duel with one pad: the single-player picker, "Player 1" then "Player 2".</summary>
        private bool mConsoleSequential;

        /// <summary>The one-pad Same Device Duel's step (0 Player 1, 1 Player 2) and player one's pick.</summary>
        internal static int sConsoleLocalStep;

        internal static int sConsoleLocalP1 = -1;

        /// <summary>The one-pad Same Device Duel's pickers: a step's picker, dropped in over the board.</summary>
        internal static void ShowConsoleLocalStep(Board theBoard, int theStep)
        {
            sConsoleLocalStep = theStep;
            theBoard.mApp.KillDialog(DialogId.DIALOG_CHARACTER);
            CharacterDialog aDialog = new CharacterDialog(theBoard);
            aDialog.PlaceConsole();
            theBoard.mApp.AddDialog(aDialog.mId, aDialog);
            aDialog.DoScroll(1);
        }

        /// <summary>A Master Duel picker (DuelCharacterDialog): the single-player layout, one master at a time.</summary>
        private bool mConsoleMaster;

        /// <summary>Master Duel's step: 0 Choose Character, 1 Choose Opponent (the PS3 ctor's third argument, +0x1cd).</summary>
        internal static int sConsoleMasterStep;

        /// <summary>Master Duel: the player's master, picked in step 0, and the computer's skill from the CPU Level dialog.</summary>
        internal static int sConsoleMasterOwn = -1;

        internal static int sConsoleMasterSkill;

        /// <summary>
        /// Master Duel's steps (0x1fc38c): the picker for a step, dropped in over the board. The board starts on step 0
        /// (Board.DoCharacterDialog); the CPU Level dialog opens step 1, or step 0 again on B.
        /// </summary>
        internal static void ShowConsoleMasterStep(Board theBoard, int theStep)
        {
            sConsoleMasterStep = theStep;
            theBoard.mApp.KillDialog(DialogId.DIALOG_CHARACTER);
            CharacterDialog aDialog = new CharacterDialog(theBoard);
            aDialog.PlaceConsole();
            theBoard.mApp.AddDialog(aDialog.mId, aDialog);
            aDialog.DoScroll(1);
        }

        /// <summary>Pointer entry keeps its explicit Done confirmation available.</summary>
        private bool mConsolePointerFlow;

        /// <summary>Player two's column in Duel (ids 12..23).</summary>
        private ThunderButton[] mConsoleP2Buttons;

        /// <summary>Each tile's hover fade (player one's, then player two's).</summary>
        private readonly float[] mConsoleOver = new float[0x18];

        /// <summary>Pointer confirmation uses the native console dialog-button skin.</summary>
        private BigMenuButton mConsoleDone;

        /// <summary>A pick by a press closes the dialog on the next update (not inside the button's own mouse handling).</summary>
        private bool mConsoleClose;

        private void CreateConsole()
        {
            mConsole = true;
            mConsolePointerFlow = !MenuNav.ControllerActive;
            mConsoleMaster = mDuel && !mDuelChallenge && !LanDuel.InCharacterSelect && MainMenu.IsConsoleMasterDuel(mApp);
            // Same Device Duel: two pads pick at once, one pad in turn (player two's step stays so), the pointer freely.
            bool aLocal = mDuel && !mDuelChallenge && !mConsoleMaster && !LanDuel.InCharacterSelect;
            mConsoleSequential = aLocal && (sConsoleLocalStep == 1 || (MenuNav.ControllerActive && !PadPlayers.BothConnected));
            mConsoleDuel = mDuel && !mDuelChallenge && !mConsoleMaster && !mConsoleSequential;
            mConsoleLocal = mConsoleDuel && !LanDuel.InCharacterSelect;
            mLocalTwoPads = mConsoleLocal && MenuNav.ControllerActive && PadPlayers.BothConnected;
            if (mLocalTwoPads)
            {
                AssignLocalPads();
            }
            else if (aLocal)
            {
                // One pad or the pointer: no pad each, so every pad plays (an earlier duel's pads let go).
                PadPlayers.ClearDuelPads();
            }
            // MultiCharacterDialog is 0x221 wide (0x383438), the online duel's 0x230 (LAN Duel, CharacterDialog.Lan.cs):
            // room for the VS panel between the columns.
            mWidth = mConsoleDuel ? (LanDuel.InCharacterSelect ? 0x230 : 0x221) : 0x190;
            if (mConsoleMaster)
            {
                CreateMaster();
            }
            if (mConsoleSequential)
            {
                CreateSequential();
            }
            if (mConsoleDuel)
            {
                mDialogHeader = SexyAppBase.Loc("Two Player Selection");
                mConsoleP2Buttons = new ThunderButton[0xc];
                for (int i = 0; i < 0xc; i++)
                {
                    ThunderButton aButton = SexyUtil.MakeButton(CONSOLE_P2_ID + i, this, "", null);
                    aButton.SetDraw(false);
                    aButton.mNavNoHighlight = true;
                    if (!CanSelectCharacter(i))
                    {
                        aButton.SetDisabled(true);
                    }
                    mConsoleP2Buttons[i] = aButton;
                    AddWidget(aButton);
                }
            }
            for (int aCol = 0; aCol < (mConsoleDuel ? 2 : 1); aCol++)
            {
                ThunderButton[] aButtons = aCol == 0 ? mCharButtons : mConsoleP2Buttons;
                int x0 = aCol == 0 ? 0x1e : mWidth - 0xa0;
                int y = mConsoleDuel ? 0x69 : 0x46;
                for (int i = 0; i < 0xc; i++)
                {
                    aButtons[i].Resize(x0 + (i % 2) * CONSOLE_TILE_STEP_X, y + (i / 2) * CONSOLE_TILE_STEP_Y, CONSOLE_TILE_W, CONSOLE_TILE_H);
                    aButtons[i].SetVisible(true);
                }
            }

            mNextButton.SetVisible(false);
            mDoneButton.SetVisible(false);
            mConsoleDone = BigMenuButton.MakeDialogButton(0x44c, this, "DONE");
            mConsoleDone.Resize(mConsoleDuel ? (mWidth - 0x91) / 2 : 182,
                mConsoleDuel ? 0x1dd : 455, mConsoleDuel ? 0x91 : 180, mConsoleDone.mHeight);
            mConsoleDone.SetVisible(mConsoleDuel || mConsolePointerFlow);
            AddWidget(mConsoleDone);
            if (mConsoleDuel)
            {
                // No Friend/Computer switches (the PC's): the computer is Master Duel's, so both columns are players.
                mFriendCheck.SetVisible(false);
                mComputerCheck.SetVisible(false);
                for (int i = 0; i < 4; i++)
                {
                    mSkillChecks[i].SetVisible(false);
                }
                InitVsFlames();
                if (LanDuel.InCharacterSelect)
                {
                    CreateLan();
                }
                else
                {
                    CreateLocal();
                }
            }

        }

        /// <summary>vf84: 480 tall (525 in Duel), 40 more for the Marina layout's sixth row.</summary>
        private const int PARTY_TIMER_H = 44;

        private int GetConsoleHeight()
        {
            // (LAN and Same Device Duel: 60 more for the pointer's DONE under the VS panel.)
            // (Peg Party: 44 more under the tiles and DONE for its countdown.)
            return mConsoleDuel ? 0x20d + 0x28 + (mLan || mConsoleLocal ? 0x3c : 0) : 520 + (LanParty.OnBoard ? PARTY_TIMER_H : 0);
        }

        /// <summary>Master Duel's picker: the single-player layout under "Choose Character" or "Choose Opponent".</summary>
        private void CreateMaster()
        {
            mFriendCheck.SetVisible(false);
            mComputerCheck.SetVisible(false);
            for (int i = 0; i < 4; i++)
            {
                mSkillChecks[i].SetVisible(false);
            }
            if (sConsoleMasterStep == 0)
            {
                mDialogHeader = SexyAppBase.Loc("Choose Character");
                // 0x2fe38c: the step-0 picker opens on the player's master (the saved one; after B, the one just picked).
                if (sConsoleMasterOwn >= 0 && CanSelectCharacter(sConsoleMasterOwn))
                {
                    mSelCharacters[0] = sConsoleMasterOwn;
                }
            }
            else
            {
                mDialogHeader = ConsoleStrings.Get("Choose Opponent");
                // Port: the opponent last played against (the PS3 opens on none).
                mSelCharacters[0] = mSelCharacters[1] >= 0 && CanSelectCharacter(mSelCharacters[1]) ? mSelCharacters[1] : 0;
            }
        }

        /// <summary>Master Duel: Done (or a pad's pick) on a step. True when it is handled here (step 0 goes on).</summary>
        private bool MasterDone()
        {
            if (sConsoleMasterStep == 0)
            {
                sConsoleMasterOwn = mSelCharacters[0];
                // 0x2fe0e4: the picker goes and the CPU Level dialog comes (0x1fc224).
                DoScrollOff(true);
                ConsoleDuelDifficultyDialog.Show(mBoard);
                return true;
            }
            // Choose Opponent: the shared ending saves both (SaveDetails: SaveMaster) and starts the duel.
            mSelIdx = 1;
            return false;
        }

        /// <summary>Master Duel's save: the player's master and the computer's, its skill from the CPU Level dialog.</summary>
        private void SaveMaster()
        {
            int anOwn = sConsoleMasterOwn >= 0 ? sConsoleMasterOwn : mPlayerInfo.mCurCharacter;
            mPlayerInfo.SetComputerPlayer(true);
            mPlayerInfo.SetComputerSkill(sConsoleMasterSkill);
            mPlayerInfo.SetPlayer2Name(SexyAppBase.Loc("Computer"));
            mPlayerInfo.SetSelCharacters(anOwn, mSelCharacters[0]);
            mBoard.SyncCharacterOptions(true);
        }

        /// <summary>The one-pad Same Device Duel's picker: the single-player layout under "Player 1" or "Player 2".</summary>
        private void CreateSequential()
        {
            mFriendCheck.mChecked = true;
            mComputerCheck.mChecked = false;
            mFriendCheck.SetVisible(false);
            mComputerCheck.SetVisible(false);
            for (int i = 0; i < 4; i++)
            {
                mSkillChecks[i].SetVisible(false);
            }
            if (sConsoleLocalStep == 0)
            {
                mDialogHeader = SexyAppBase.Loc("Player 1");
                // After B on player two's picker, player one's opens on the master just picked.
                if (sConsoleLocalP1 >= 0 && CanSelectCharacter(sConsoleLocalP1))
                {
                    mSelCharacters[0] = sConsoleLocalP1;
                }
            }
            else
            {
                mDialogHeader = SexyAppBase.Loc("Player 2");
                // The one column is player two's here: it opens on their saved master.
                mSelCharacters[0] = mSelCharacters[1] >= 0 && CanSelectCharacter(mSelCharacters[1]) ? mSelCharacters[1] : 0;
            }
            if (mSelCharacters[0] < 0)
            {
                mSelCharacters[0] = 0;
            }
        }

        /// <summary>The one-pad picker's Done (or a pad's pick): player two's picker next, or both saved. True when handled.</summary>
        private bool SequentialDone()
        {
            if (sConsoleLocalStep == 0)
            {
                sConsoleLocalP1 = mSelCharacters[0];
                ShowConsoleLocalStep(mBoard, 1);
                return true;
            }
            // Player Two: the shared ending saves both (SaveDetails, as a friend) and starts the duel.
            mSelCharacters[1] = mSelCharacters[0];
            mSelCharacters[0] = sConsoleLocalP1 >= 0 ? sConsoleLocalP1 : mPlayerInfo?.mCurCharacter ?? 0;
            mSelIdx = 1;
            return false;
        }

        /// <summary>Same Device Duel's two columns: both players' (no Friend/Computer switch), DONE as "Play Now!".</summary>
        private void CreateLocal()
        {
            mFriendCheck.mChecked = true;
            mComputerCheck.mChecked = false;
            for (int aCol = 0; aCol < 2; aCol++)
            {
                if (mSelCharacters[aCol] < 0 || mSelCharacters[aCol] >= 0xc)
                {
                    mSelCharacters[aCol] = 0;
                }
            }
            // The pointer's button under the VS panel, as the LAN duel's (the PS3 has none: each pad confirms).
            mConsoleDone.mLabel = SexyAppBase.Loc("Play Now!");
            mConsoleDone.Resize((mWidth - 0x91) / 2, GetConsoleHeight() - 0x50, 0x91, mConsoleDone.mHeight);
            ApplyLocalTiles();
        }

        /// <summary>Two pads read here (not MenuNav): only the pointer touches the tiles, those of a column not READY.</summary>
        private bool LocalPadsLive => mLocalTwoPads && PadPlayers.IsConnected(PadPlayers.DuelPad(0));

        /// <summary>Player two hasn't joined yet (no pad of theirs connected): their column is the PS3's join panel.</summary>
        private bool LocalAwaitingJoin => LocalPadsLive && !PadPlayers.IsConnected(PadPlayers.DuelPad(1));

        /// <summary>
        /// The duel's players, as the PS3's (MultiCharacterDialog): player one is the pad that entered the duel, player
        /// two joins here with A/Cross (any other pad). A rematch keeps the two pads that played, when both are still there.
        /// </summary>
        private static void AssignLocalPads()
        {
            int anEntered = PadPlayers.LastActive;
            if (PadPlayers.DuelPadsLive && PadPlayers.DuelPlayerOf(anEntered) >= 0)
            {
                return;
            }
            PadPlayers.SetDuelPads(anEntered, -1);
        }

        private void ApplyLocalTiles()
        {
            bool aLive = LocalPadsLive;
            for (int aCol = 0; aCol < 2; aCol++)
            {
                for (int i = 0; i < 0xc; i++)
                {
                    ThunderButton aButton = GetConsoleButton(aCol, i);
                    aButton.mNavIgnore = aLive || mLocalDone[aCol];
                    aButton.mMouseVisible = !mLocalDone[aCol] && !(aCol == 1 && LocalAwaitingJoin);
                }
            }
        }

        /// <summary>Two pads: a column's pick is stamped READY (a locked master isn't taken).</summary>
        private void LocalReady(int theCol)
        {
            int aPick = mSelCharacters[theCol];
            if (!CanSelectCharacter(aPick))
            {
                mApp.PlaySample(Res.SOUND_PENALTY);
                return;
            }
            mLocalDone[theCol] = true;
            PlayCharacterSound(aPick);
            ApplyLocalTiles();
        }

        /// <summary>A pad's direction: 0 left, 1 right, 2 up, 3 down (the D-pad or the left stick past half), -1 none.</summary>
        private static int LocalPadDir(Microsoft.Xna.Framework.Input.GamePadState thePad)
        {
            Vector2 aStick = thePad.ThumbSticks.Left;
            if (thePad.DPad.Left == Microsoft.Xna.Framework.Input.ButtonState.Pressed) return 0;
            if (thePad.DPad.Right == Microsoft.Xna.Framework.Input.ButtonState.Pressed) return 1;
            if (thePad.DPad.Up == Microsoft.Xna.Framework.Input.ButtonState.Pressed) return 2;
            if (thePad.DPad.Down == Microsoft.Xna.Framework.Input.ButtonState.Pressed) return 3;
            if (Math.Max(Math.Abs(aStick.X), Math.Abs(aStick.Y)) < 0.5f) return -1;
            if (Math.Abs(aStick.X) >= Math.Abs(aStick.Y)) return aStick.X < 0 ? 0 : 1;
            return aStick.Y > 0 ? 2 : 3;
        }

        /// <summary>
        /// Two pads (MultiCharacterDialog): each pad moves its own column's cursor (the pick shown), held directions
        /// repeating; A or Start stamps it READY, B takes READY back (player one's B, with nothing to take back, leaves).
        /// Square/X held on either views the board.
        /// </summary>
        private void UpdateLocalPads()
        {
            if (MenuNav.GetTopDialog(mApp) != this || mScrollingOff)
            {
                return;
            }
            PadPlayers.Capture();
            if (PadPlayers.Frame == mLocalPadFrame)
            {
                return;
            }
            mLocalPadFrame = PadPlayers.Frame;
            bool aJustJoined = false;
            if (!PadPlayers.IsConnected(PadPlayers.DuelPad(1)))
            {
                // Player two's pad went (or never came): their column waits for a join again, not READY.
                if (PadPlayers.DuelPad(1) >= 0 || mLocalDone[1])
                {
                    PadPlayers.SetDuelPads(PadPlayers.DuelPad(0), -1);
                    mLocalDone[1] = false;
                    ApplyLocalTiles();
                }
                aJustJoined = UpdateLocalJoin();
            }
            for (int aPlayer = 0; aPlayer < 2; aPlayer++)
            {
                int aPad = PadPlayers.DuelPad(aPlayer);
                // (The press that joined doesn't also stamp READY.)
                if (!PadPlayers.IsConnected(aPad) || (aPlayer == 1 && aJustJoined))
                {
                    continue;
                }
                Microsoft.Xna.Framework.Input.GamePadState aState = PadPlayers.Get(aPad);
                MenuNav.PadTaken(aState);
                if (IsScrolling() || mLanReveal > 0)
                {
                    continue;
                }
                if (PadPlayers.Pressed(aPad, Microsoft.Xna.Framework.Input.Buttons.B))
                {
                    if (mLocalDone[aPlayer])
                    {
                        mLocalDone[aPlayer] = false;
                        ApplyLocalTiles();
                        mApp.PlaySample(Res.SOUND_BUTTON1);
                    }
                    else if (aPlayer == 0)
                    {
                        PadPlayers.RequestBack();
                    }
                    continue;
                }
                if (mLocalDone[aPlayer])
                {
                    mLocalPadDir[aPlayer] = -1;
                    continue;
                }
                int aDir = LocalPadDir(aState);
                bool aMove = false;
                if (aDir != mLocalPadDir[aPlayer])
                {
                    mLocalPadDir[aPlayer] = aDir;
                    mLocalPadHeld[aPlayer] = 0;
                    aMove = aDir >= 0;
                }
                else if (aDir >= 0)
                {
                    // Held: again after 20 polls, then every 6 (as MenuNav's repeat).
                    int aHeld = ++mLocalPadHeld[aPlayer];
                    aMove = aHeld >= 20 && (aHeld - 20) % 6 == 0;
                }
                if (aMove)
                {
                    int aCur = mSelCharacters[aPlayer];
                    int aX = aCur % 2 + (aDir == 0 ? -1 : aDir == 1 ? 1 : 0);
                    int aY = aCur / 2 + (aDir == 2 ? -1 : aDir == 3 ? 1 : 0);
                    int aNext = Math.Clamp(aY, 0, 5) * 2 + Math.Clamp(aX, 0, 1);
                    mSelCharacters[aPlayer] = aNext;
                }
                if (PadPlayers.Pressed(aPad, Microsoft.Xna.Framework.Input.Buttons.A)
                    || PadPlayers.Pressed(aPad, Microsoft.Xna.Framework.Input.Buttons.Start))
                {
                    LocalReady(aPlayer);
                }
            }
        }

        /// <summary>Any pad but player one's pressing A/Cross joins as player two (MultiCharacterDialog's "Press X To Join").</summary>
        private bool UpdateLocalJoin()
        {
            if (IsScrolling() || mLanReveal > 0)
            {
                return false;
            }
            for (int aPad = 0; aPad < PadPlayers.COUNT; aPad++)
            {
                if (aPad == PadPlayers.DuelPad(0) || !PadPlayers.IsConnected(aPad)
                    || !PadPlayers.Pressed(aPad, Microsoft.Xna.Framework.Input.Buttons.A))
                {
                    continue;
                }
                PadPlayers.SetDuelPads(PadPlayers.DuelPad(0), aPad);
                // The direction it holds now doesn't move the cursor (the press only joins).
                mLocalPadDir[1] = LocalPadDir(PadPlayers.Get(aPad));
                mLocalPadHeld[1] = 0;
                mApp.PlaySample(Res.SOUND_BUTTON1);
                ApplyLocalTiles();
                return true;
            }
            return false;
        }

        /// <summary>
        /// 0x3812e0: an unjoined column is IMAGE_LB_BACKING over the tiles with "Player 2" (OVERLOAD16OUTLINE) 75 above
        /// its middle, then "Press" (OVERLOAD24OUTLINE) 35 above, Cross's glyph and "To Join"; with no other pad
        /// connected "Connect" and "Controller" (OVERLOAD16OUTLINE) instead.
        /// </summary>
        private void DrawLocalJoin(Graphics g, int theAlpha)
        {
            ThunderButton aFirst = GetConsoleButton(1, 0);
            ThunderButton aSecond = GetConsoleButton(1, 1);
            ThunderButton aLast = GetConsoleButton(1, 0xb);
            int aLeft = aFirst.mX;
            int aTop = aFirst.mY;
            int aWidth = aSecond.mX + aSecond.mWidth - aLeft;
            int aHeight = aLast.mY + aLast.mHeight - aTop;
            int cx = aLeft + aWidth / 2;
            int cy = aTop + aHeight / 2;
            g.SetColorizeImages(true);
            g.SetColor(SexyUtil.MakeColor(0xffffff, theAlpha));
            Image aBacking = ConsoleRes.GetImage("IMAGE_LB_BACKING");
            if (aBacking != null)
            {
                LanDraw.DrawStretchedBox(g, new TRect(aLeft - 4, aTop - 4, aWidth + 8, aHeight + 8), aBacking);
            }
            void Centered(Font theFont, string theText, int theY)
            {
                g.SetFont(theFont);
                g.DrawString(theText, cx - theFont.StringWidth(theText) / 2, theY);
            }
            Centered(Res.FONT_OVERLOAD16OUTLINE, ConsoleStrings.Get("Player 2").Trim(), cy - 0x4b);
            if (!PadPlayers.SparePad)
            {
                Centered(Res.FONT_OVERLOAD16OUTLINE, ConsoleStrings.Get("Connect"), cy - 0x23);
                Centered(Res.FONT_OVERLOAD16OUTLINE, ConsoleStrings.Get("Controller"), cy + 5);
                return;
            }
            Font aFont = Res.FONT_OVERLOAD24OUTLINE;
            Centered(aFont, ConsoleStrings.Get("Press"), cy - 0x23);
            g.SetFont(aFont);
            InputText.Draw(g, "{Cross}", cx - InputText.Width(aFont, "{Cross}") / 2, cy + 5);
            Centered(aFont, ConsoleStrings.Get("To Join"), cy + 0x23);
        }

        private void UpdateLocal()
        {
            if (mLocalTwoPads)
            {
                ApplyLocalTiles();
                if (LocalPadsLive)
                {
                    UpdateLocalPads();
                }
            }
            // The pointer's "Play Now!" (and a lone pad's Start) starts at once; two pads go through READY.
            bool aBothReady = mLocalTwoPads && mLocalDone[0] && mLocalDone[1];
            mConsoleDone.SetVisible(!mScrollingOff && mLanReveal == 0 && !aBothReady && !(LocalPadsLive && MenuNav.ControllerActive));
            UpdateVsEffects();
            // Both READY: the reveal (MultiCharacterDialog's, as the online one's), then the duel.
            if (aBothReady && !IsScrolling() && !mScrollingOff)
            {
                mLanReveal++;
                if (mLanReveal > 0x77)
                {
                    mLanFinishing = true;
                    ButtonDepress(0x44c);
                }
            }
        }

        /// <summary>Where the board puts the dialog (0x1fc524): centred in the PC's 800, 60 from the top (10 in Duel).</summary>
        public void PlaceConsole()
        {
            int h = GetConsoleHeight();
            Resize(Constants.CONSOLE_PC_ORIGIN_X + (800 - mWidth) / 2, Constants.CONSOLE_PC_ORIGIN_Y + (mConsoleDuel ? 10 : LanParty.OnBoard ? 0x3c - PARTY_TIMER_H : 0x3c), mWidth, h);
        }

        private ThunderButton GetConsoleButton(int theCol, int theChar)
        {
            return theCol == 0 ? mCharButtons[theChar] : mConsoleP2Buttons[theChar];
        }

        /// <summary>
        /// The tile shown in a column: with a controller, the focused one, else the column's pick. With the mouse it is
        /// always the pick (a click previews; hovering only brightens the tile, see GetConsoleHovered).
        /// </summary>
        private int GetConsoleShown(int theCol)
        {
            // (Two pads: each column's cursor is its pick.)
            if (!MenuNav.ControllerActive || LocalPadsLive)
            {
                return mSelCharacters[theCol];
            }
            Widget aNav = MenuNav.Selected.mWidget;
            for (int i = 0; i < 0xc; i++)
            {
                ThunderButton aButton = GetConsoleButton(theCol, i);
                if (aButton.mVisible && aNav == aButton && MenuNav.Active)
                {
                    return i;
                }
            }
            return GetPreviewCharacter(theCol);
        }

        /// <summary>The tile under the mouse (brightened only), or -1; none with a controller.</summary>
        private int GetConsoleHovered(int theCol)
        {
            return MenuNav.ControllerActive ? -1 : GetMouseoverCharacter(theCol);
        }

        private void ConsoleUpdate()
        {
            mConsoleDone.SetVisible(mConsoleDuel || mConsolePointerFlow || !MenuNav.ControllerActive);
            mConsoleDone.mFade = mFade * mFade;
            // (Held over while the dialog is still dropping in, when presses are ignored.)
            if (mConsoleClose && !IsScrolling())
            {
                mConsoleClose = false;
                ButtonDepress(0x44c);
                return;
            }
            if (mLan)
            {
                UpdateLan();
            }
            else if (LanParty.OnBoard)
            {
                UpdatePartyTimer();
            }
            else if (mConsoleLocal)
            {
                UpdateLocal();
            }
            for (int aCol = 0; aCol < (mConsoleDuel ? 2 : 1); aCol++)
            {
                int aShown = GetConsoleShown(aCol);
                int aHovered = GetConsoleHovered(aCol);
                for (int i = 0; i < 0xc; i++)
                {
                    int k = aCol * 0xc + i;
                    mConsoleOver[k] = i == aShown || i == aHovered ? Math.Min(1.0f, mConsoleOver[k] + 0.1f) : Math.Max(0.0f, mConsoleOver[k] - 0.05f);
                }
            }
        }

        /// <summary>Pointer presses select and preview; a console controller can confirm a single-player tile directly.</summary>
        private void ConsoleButtonPress(int theId)
        {
            if (theId < 0 || theId >= 0x18 || (theId >= CONSOLE_P2_ID && !mConsoleDuel))
            {
                return;
            }
            int aCol = theId / 0xc;
            int aChar = theId % 0xc;
            if (mLan && (aCol != LanLocal || mLanDone))
            {
                return;
            }
            if (mConsoleLocal && mLocalDone[aCol])
            {
                return;
            }
            if (!CanSelectCharacter(aChar))
            {
                mApp.PlaySample(Res.SOUND_PENALTY);
                return;
            }
            mSelCharacters[aCol] = aChar;
            if (mLan && MenuNav.ControllerActive)
            {
                // A LAN duel with a pad: pressing a character picks it (DONE is the pointer's).
                LanDonePressed();
                return;
            }
            // (Same Device Duel's columns: a press only picks, in either column, until Play Now! or READY.)
            PlayCharacterSound(aChar);
            if ((!mDuel || mDuelChallenge || mConsoleMaster || mConsoleSequential) && MenuNav.ControllerActive)
            {
                mConsoleClose = true;
            }
        }

        /// <summary>Both Duel selections are confirmed together by the shared SaveDetails path.</summary>
        private bool ConsoleButtonDepress(int theId)
        {
            if (mLan && LanDonePressed())
            {
                return true;
            }
            if (mConsoleMaster)
            {
                return MasterDone();
            }
            if (mConsoleSequential)
            {
                return SequentialDone();
            }
            // (Same Device Duel: Play Now!, or the two-pad reveal's end, finishes with both picks; a pad's cursor may
            // rest on a locked master, which Play Now! won't take.)
            if (mConsoleLocal && (!CanSelectCharacter(mSelCharacters[0]) || !CanSelectCharacter(mSelCharacters[1])))
            {
                mApp.PlaySample(Res.SOUND_PENALTY);
                return true;
            }
            if (mConsoleDuel)
            {
                mSelIdx = 1;
            }
            return false;
        }

        /// <summary>vf46: A on a tile presses it (a locked one too, for the penalty sound); Start finishes (Duel) or picks.</summary>
        private bool ConsoleNavAction(NavAction theAction)
        {
            if (theAction == NavAction.Back)
            {
                if (mConsoleSequential && sConsoleLocalStep == 1 && !IsScrolling() && !mScrollingOff)
                {
                    // Player Two's B: back to player one's picker.
                    ShowConsoleLocalStep(mBoard, 0);
                    return true;
                }
                if (mConsoleMaster && sConsoleMasterStep == 1 && !IsScrolling() && !mScrollingOff)
                {
                    // Choose Opponent's B: back to the CPU Level dialog.
                    DoScrollOff(true);
                    ConsoleDuelDifficultyDialog.Show(mBoard);
                    return true;
                }
                return false;
            }
            if (theAction != NavAction.Confirm && theAction != NavAction.Start)
            {
                return false;
            }
            Widget aSel = MenuNav.Selected.mWidget;
            int anId = -1;
            for (int i = 0; i < 0xc; i++)
            {
                if (aSel == mCharButtons[i])
                {
                    anId = i;
                }
                else if (mConsoleP2Buttons != null && aSel == mConsoleP2Buttons[i])
                {
                    anId = CONSOLE_P2_ID + i;
                }
            }
            if (mConsoleDuel && (theAction == NavAction.Start || anId < 0))
            {
                if (theAction == NavAction.Start)
                {
                    MenuNav.Press(mConsoleDone);
                    return true;
                }
                return false;
            }
            if (anId >= 0)
            {
                ConsoleButtonPress(anId);
                return true;
            }
            if (!mConsoleDuel && theAction == NavAction.Start)
            {
                ConsoleButtonPress(mSelCharacters[0]);
                return true;
            }
            return false;
        }

        /// <summary>
        /// The view-board fader (0x2e5d60, +0x258): up while the Extra button (PS3 Square, pad button 8) or the mouse
        /// is held on the dialog, down otherwise, 0.02 a frame either way. The contents (+0x268) go from 255 to 0 with
        /// it, the frame and its stem (+0x168) to half.
        /// </summary>
        private float mConsolePeek;

        private void ConsoleUpdatePeek()
        {
            // Two pads read here themselves (UpdateLocalPads): the menus' ExtraHeld isn't updated while they do, so it
            // kept whatever it was when the picker took the pads, and the board stayed in view.
            bool aPadHeld = LocalPadsLive
                ? PadPlayers.Held(PadPlayers.DuelPad(0), Microsoft.Xna.Framework.Input.Buttons.X)
                    || PadPlayers.Held(PadPlayers.DuelPad(1), Microsoft.Xna.Framework.Input.Buttons.X)
                : MenuNav.ControllerActive && MenuNav.ExtraHeld;
            bool aHeld = !mScrollingOff && ((mIsDown && !LocalPadsLive) || aPadHeld);
            mConsolePeek = aHeld ? Math.Min(1.0f, mConsolePeek + 0.02f) : Math.Max(0.0f, mConsolePeek - 0.02f);
            mFade = 1.0f - mConsolePeek;
            mConsoleFrameAlpha = (255 - (int)(mConsolePeek * 255) / 2) / 255.0f;
            if (mColors.Count > 0)
            {
                Color aHeader = mColors[0];
                aHeader.A = (byte)(mFade * 255);
                mColors[0] = aHeader;
            }
        }

        /// <summary>The help bar (PS3: Select, and Square to view the board).</summary>
        private void DrawConsoleOverlay(Graphics g)
        {
            if (mScrollingOff || MenuNav.GetTopDialog(mApp) != this) return;
            ConsoleHelpBar.Draw(g, mApp.mHeight, (0, "Select"), (2, "View Board"));
        }

        private void DrawConsole(Graphics g)
        {
            int anAlpha = (int)(mFade * 255.0f);
            Color aWhite = SexyUtil.MakeColor(0xffffff, anAlpha);
            base.Draw(g);
            DeferOverlay(0);
            g.SetColorizeImages(true);
            Image aChars = ConsoleRes.GetImage("IMAGE_CHR_CHARACTERS_NIGHTS");
            Image aShadows = ConsoleRes.GetImage("IMAGE_CHR_CHARACTERSHADOWS_NIGHTS");
            Image aRandom = ConsoleRes.GetImage("IMAGE_DLG_RANDOM_SQUARE");
            Image aLock = ConsoleRes.GetImage("IMAGE_LS_LOCK_SMALL");
            Image aBlue = ConsoleRes.GetImage("IMAGE_DLG_BLUEFRAME");
            Image aSelector = ConsoleRes.GetImage("IMAGE_DLG_SELECTORFRAME");
            Image aQuestion = ConsoleRes.GetImage("IMAGE_DLG_QUESTIONMARK");
            // 0x2e06b0: the dark copies are the art with black at 100 over it.
            Color aDark = SexyUtil.MakeColor(0x9b9b9b, anAlpha);
            int aShown0 = -1;
            for (int aCol = 0; aCol < (mConsoleDuel ? 2 : 1); aCol++)
            {
                if (aCol == 1 && LocalAwaitingJoin)
                {
                    DrawLocalJoin(g, anAlpha);
                    g.SetColorizeImages(true);
                    continue;
                }
                int aShown = GetConsoleShown(aCol);
                if (aCol == 0)
                {
                    aShown0 = aShown;
                }
                for (int i = 0; i < 0xc; i++)
                {
                    ThunderButton aButton = GetConsoleButton(aCol, i);
                    if (!aButton.mVisible)
                    {
                        continue;
                    }
                    int x = aButton.mX;
                    int y = aButton.mY;
                    float anOver = mConsoleOver[aCol * 0xc + i];
                    bool aLocked = !CanSelectCharacter(i);
                    if (i == CHARACTER_RANDOM)
                    {
                        if (aRandom != null)
                        {
                            if (i == aShown)
                            {
                                g.SetColor(aWhite);
                                g.DrawImage(aRandom, x, y);
                            }
                            else
                            {
                                g.SetColor(aDark);
                                g.DrawImage(aRandom, x, y);
                                if (anOver > 0.0f)
                                {
                                    g.SetColor(SexyUtil.MakeColor(0xffffff, (int)(anOver * anAlpha)));
                                    g.DrawImage(aRandom, x, y);
                                }
                            }
                        }
                    }
                    else if (aChars != null)
                    {
                        if (i == aShown)
                        {
                            g.SetColor(aWhite);
                            g.DrawImage(aChars, x, y, aChars.GetCelRect(i));
                        }
                        else
                        {
                            Image anImage = aLocked && aShadows != null ? aShadows : aChars;
                            g.SetColor(aDark);
                            g.DrawImage(anImage, x, y, anImage.GetCelRect(i));
                            if (anOver > 0.0f && !aLocked)
                            {
                                g.SetColor(SexyUtil.MakeColor(0xffffff, (int)(anOver * anAlpha)));
                                g.DrawImage(aChars, x, y, aChars.GetCelRect(i));
                            }
                        }
                        if (aLocked && aLock != null)
                        {
                            g.SetColor(SexyUtil.MakeColor(0xffffff, anAlpha * 0x3c / 0xff));
                            g.DrawImage(aLock, x, y);
                        }
                        if (mConsoleDuel && aShown == CHARACTER_RANDOM && aQuestion != null)
                        {
                            g.SetColor(aWhite);
                            g.DrawImage(aQuestion, x + (aButton.mWidth - aQuestion.mWidth) / 2, y + (aButton.mHeight - aQuestion.mHeight) / 2);
                        }
                    }
                    g.SetColor(aWhite);
                    if (aBlue != null)
                    {
                        BigMenuButton.DrawStretchedBox(g, new TRect(x - 8, y - 8, aButton.mWidth + 0xe, aButton.mHeight + 0xe), aBlue);
                    }
                }
                if (aShown >= 0 && aShown < 0xc && aSelector != null)
                {
                    ThunderButton aButton = GetConsoleButton(aCol, aShown);
                    g.SetColor(aWhite);
                    BigMenuButton.DrawStretchedBox(g, new TRect(aButton.mX - 8, aButton.mY - 8, aButton.mWidth + 0xe, aButton.mHeight + 0xe), aSelector);
                }
            }
            if (!mConsoleDuel)
            {
                DrawConsoleInfo(g, aShown0, anAlpha);
                if (LanParty.OnBoard)
                {
                    // Peg Party's countdown (PeggleParty state 1 writes the dialog's timer text), in its own strip under
                    // the tiles and DONE (at the PS3's y 500 it ran into the Random and Marina tiles and the PC's DONE).
                    DrawLanTimer(g, anAlpha, 520 + 28);
                }
            }
            else
            {
                // The names, the VS panel and the READY stamps (and the LAN duel's timer).
                DrawLanStatus(g, anAlpha);
            }
            g.SetColorizeImages(false);
        }

        /// <summary>
        /// 0x2e699c: the feature portrait at (180,80) in IMAGE_DLG_SELECTORFRAME, the name (OVERLOAD16OUTLINE) and power
        /// (OVERLOAD12OUTLINE) centred under it, then the description word-wrapped from y 330 (the unlock hint when locked).
        /// </summary>
        private void DrawConsoleInfo(Graphics g, int theChar, int theAlpha)
        {
            if (theChar < 0 || theChar >= 0xc)
            {
                return;
            }
            Color aWhite = SexyUtil.MakeColor(0xffffff, theAlpha);
            g.SetColor(aWhite);
            Image anImage;
            TRect aSrc;
            string aName;
            string aDesc;
            if (theChar == CHARACTER_RANDOM)
            {
                anImage = ConsoleRes.GetImage("IMAGE_LS_RANDOMLEVEL");
                Image aFeature = ConsoleRes.GetImage("IMAGE_CHR_CHARACTER1");
                aSrc = anImage != null ? anImage.GetCelRect(0) : new TRect();
                if (aFeature != null && aFeature.mWidth < aSrc.mWidth)
                {
                    aSrc.mWidth = aFeature.mWidth;
                }
                aName = SexyAppBase.Loc("Random");
                aDesc = SexyAppBase.Loc("Choose a random character.");
            }
            else
            {
                anImage = ConsoleRes.GetImage(theChar == 10 ? "IMAGE_CHR_CHARACTER_MARINA" : "IMAGE_CHR_CHARACTER" + (theChar + 1));
                aSrc = anImage != null ? new TRect(0, 0, anImage.mWidth, anImage.mHeight) : new TRect();
                aName = mCharacterMgr.GetCharacterName(theChar);
                aDesc = mCharacterMgr.GetCharacterDesc(theChar);
            }
            if (anImage != null)
            {
                g.DrawImage(anImage, 0xb4, 0x50, aSrc);
            }
            Image aSelector = ConsoleRes.GetImage("IMAGE_DLG_SELECTORFRAME");
            TRect aBox = new TRect(0xac, 0x48, aSrc.mWidth + 0x10, aSrc.mHeight + 0x10);
            if (aSelector != null)
            {
                BigMenuButton.DrawStretchedBox(g, aBox, aSelector);
            }
            Font aFont16 = Res.FONT_OVERLOAD16OUTLINE;
            Font aFont12 = Res.FONT_OVERLOAD12OUTLINE;
            g.SetFont(aFont16);
            g.DrawString(aName, aBox.mX + (aBox.mWidth - aFont16.StringWidth(aName)) / 2, aSrc.mHeight + 0x71);
            if (theChar < CHARACTER_RANDOM)
            {
                string aPower = gPowerupNames[theChar];
                g.SetFont(aFont12);
                g.DrawString(aPower, aBox.mX + (aBox.mWidth - aFont12.StringWidth(aPower)) / 2, aSrc.mHeight + 0x7b);
            }
            TRect aText = new TRect(aBox.mX + 0xa, 0x14a, aBox.mWidth - 0x14, 120);
            if (!CanSelectCharacter(theChar))
            {
                g.SetFont(aFont16);
                aDesc = ConsoleStrings.Get(theChar == 10 ? "unlock_nights_desc" : "unlock_desc");
            }
            else
            {
                g.SetFont(aFont12);
            }
            int aTextHeight = g.GetWordWrappedHeight(aText.mWidth, aDesc);
            float aScale = aTextHeight > aText.mHeight ? (float)aText.mHeight / aTextHeight : 1.0f;
            g.PushState();
            g.SetScale(aScale, aScale, aText.mX + aText.mWidth / 2, aText.mY);
            WriteWordWrapped(g, aText, aDesc, -1, 0);
            g.PopState();
        }
    }
}
#endif
