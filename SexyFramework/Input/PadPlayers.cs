using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace Sexy
{
    /// <summary>
    /// Port addition: every connected pad, and the two a Same Device Duel's players hold. Main polls them all each
    /// frame (Poll) and gives the game one pad state made by Compose: normally all the pads merged, so any controller
    /// works the menus and plays; in a two-pad duel the shooter's pad while the board takes it (the other player's
    /// Start and B still pause), both players' pads merged at the menus and dialogs. The duel's players are pads by
    /// index (SetDuelPads): player one the pad that entered the duel, player two the one that joined at the character
    /// select (as the PS3's MultiCharacterDialog: "Press X To Join"). A screen that reads the pads itself (the two-pad
    /// character select) calls Capture each update; Main then passes the game no pad, and runs RequestBack's back
    /// press for it.
    /// </summary>
    public static class PadPlayers
    {
        /// <summary>How many pads are polled (MonoGame's most, at most 8).</summary>
        public static readonly int COUNT = Math.Clamp(GamePad.MaximumGamePadCount, 1, 8);

        /// <summary>Compose's route: every pad merged (the usual: menus and play).</summary>
        public const int ROUTE_ALL = -2;

        /// <summary>Compose's route: the duel players' two pads merged (menus and dialogs in a two-pad duel).</summary>
        public const int ROUTE_MERGED = -1;

        private static readonly GamePadState[] sState = new GamePadState[COUNT];

        private static readonly GamePadState[] sPrev = new GamePadState[COUNT];

        /// <summary>Counts the polls: a screen reading the pads itself uses it to take each press once.</summary>
        public static int Frame { get; private set; }

        private static int sCaptureFrame = int.MinValue;

        private static bool sBackRequested;

        /// <summary>The pad last used (a button pressed, or a stick, trigger or the D-pad moved): the one that entered a duel.</summary>
        public static int LastActive { get; private set; }

        /// <summary>The Same Device Duel players' pads (player one, player two), -1 for none yet.</summary>
        private static readonly int[] sDuelPads = { -1, -1 };

        private static readonly Buttons[] sButtons =
        {
            Buttons.A, Buttons.B, Buttons.X, Buttons.Y, Buttons.Back, Buttons.Start, Buttons.LeftShoulder,
            Buttons.RightShoulder, Buttons.LeftStick, Buttons.RightStick, Buttons.BigButton,
        };

        /// <summary>Each frame, before the game sees the pads (Main.HandleInput).</summary>
        public static void Poll()
        {
            Frame++;
            for (int i = 0; i < COUNT; i++)
            {
                sPrev[i] = sState[i];
                sState[i] = GamePad.GetState((PlayerIndex)i);
                if (sState[i].IsConnected && Used(sState[i], sPrev[i]))
                {
                    LastActive = i;
                }
            }
            if (!sState[LastActive].IsConnected)
            {
                for (int i = 0; i < COUNT; i++)
                {
                    if (sState[i].IsConnected)
                    {
                        LastActive = i;
                        break;
                    }
                }
            }
        }

        /// <summary>Something new on thePad: a button pressed, the D-pad, or a stick or trigger pushed well past its rest.</summary>
        private static bool Used(GamePadState thePad, GamePadState thePrev)
        {
            foreach (Buttons aButton in sButtons)
            {
                if (thePad.IsButtonDown(aButton) && !thePrev.IsButtonDown(aButton))
                {
                    return true;
                }
            }
            return (thePad.DPad.Up == ButtonState.Pressed && thePrev.DPad.Up != ButtonState.Pressed)
                || (thePad.DPad.Down == ButtonState.Pressed && thePrev.DPad.Down != ButtonState.Pressed)
                || (thePad.DPad.Left == ButtonState.Pressed && thePrev.DPad.Left != ButtonState.Pressed)
                || (thePad.DPad.Right == ButtonState.Pressed && thePrev.DPad.Right != ButtonState.Pressed)
                || (thePad.ThumbSticks.Left.LengthSquared() > 0.25f && thePrev.ThumbSticks.Left.LengthSquared() <= 0.25f)
                || (thePad.ThumbSticks.Right.LengthSquared() > 0.25f && thePrev.ThumbSticks.Right.LengthSquared() <= 0.25f)
                || (thePad.Triggers.Left > 0.5f && thePrev.Triggers.Left <= 0.5f)
                || (thePad.Triggers.Right > 0.5f && thePrev.Triggers.Right <= 0.5f);
        }

        public static GamePadState Get(int thePad) => thePad >= 0 && thePad < COUNT ? sState[thePad] : default;

        public static GamePadState GetPrev(int thePad) => thePad >= 0 && thePad < COUNT ? sPrev[thePad] : default;

        public static bool IsConnected(int thePad) => thePad >= 0 && thePad < COUNT && sState[thePad].IsConnected;

        /// <summary>The pads connected now.</summary>
        public static int ConnectedCount
        {
            get
            {
                int aCount = 0;
                for (int i = 0; i < COUNT; i++)
                {
                    if (sState[i].IsConnected)
                    {
                        aCount++;
                    }
                }
                return aCount;
            }
        }

        /// <summary>Two or more pads connected: a duel can give each player one.</summary>
        public static bool BothConnected => ConnectedCount >= 2;

        public static bool Pressed(int thePad, Buttons theButton)
        {
            return thePad >= 0 && thePad < COUNT && sState[thePad].IsButtonDown(theButton) && !sPrev[thePad].IsButtonDown(theButton);
        }

        public static bool Held(int thePad, Buttons theButton)
        {
            return thePad >= 0 && thePad < COUNT && sState[thePad].IsButtonDown(theButton);
        }

        /// <summary>theButton held on any connected pad.</summary>
        public static bool AnyHeld(Buttons theButton)
        {
            for (int i = 0; i < COUNT; i++)
            {
                if (sState[i].IsConnected && sState[i].IsButtonDown(theButton))
                {
                    return true;
                }
            }
            return false;
        }

        // ---------------------------------------------------------------- the duel's players

        /// <summary>The pad player thePlayer (0 or 1) holds, -1 none.</summary>
        public static int DuelPad(int thePlayer) => thePlayer == 0 || thePlayer == 1 ? sDuelPads[thePlayer] : -1;

        /// <summary>The player (0 or 1) holding thePad, -1 none.</summary>
        public static int DuelPlayerOf(int thePad) => thePad < 0 ? -1 : sDuelPads[0] == thePad ? 0 : sDuelPads[1] == thePad ? 1 : -1;

        /// <summary>Both duel players have a pad, and both are connected.</summary>
        public static bool DuelPadsLive => IsConnected(sDuelPads[0]) && IsConnected(sDuelPads[1]) && sDuelPads[0] != sDuelPads[1];

        public static void SetDuelPads(int thePlayerOne, int thePlayerTwo)
        {
            sDuelPads[0] = thePlayerOne;
            sDuelPads[1] = thePlayerTwo;
        }

        public static void ClearDuelPads() => SetDuelPads(-1, -1);

        /// <summary>A connected pad besides player one's (one that could join as player two).</summary>
        public static bool SparePad
        {
            get
            {
                for (int i = 0; i < COUNT; i++)
                {
                    if (sState[i].IsConnected && i != sDuelPads[0])
                    {
                        return true;
                    }
                }
                return false;
            }
        }

        // ---------------------------------------------------------------- screens reading the pads

        /// <summary>A screen reads the pads itself this update: the game is given no pad until it stops calling this.</summary>
        public static void Capture()
        {
            sCaptureFrame = Frame;
        }

        /// <summary>Captured this frame or the one before (the screen called Capture in its last update).</summary>
        public static bool Captured => sCaptureFrame >= Frame - 1;

        /// <summary>The capturing screen asks for the back press B would have made (Main runs it, outside the update).</summary>
        public static void RequestBack()
        {
            sBackRequested = true;
        }

        public static bool TakeBackRequest()
        {
            bool aBack = sBackRequested;
            sBackRequested = false;
            return aBack;
        }

        // ---------------------------------------------------------------- the game's pad

        /// <summary>The state the game is given: see the class summary (theRoute ROUTE_*, or the shooting player 0/1).</summary>
        public static GamePadState Compose(int theRoute)
        {
            if ((theRoute == ROUTE_MERGED || theRoute == 0 || theRoute == 1) && DuelPadsLive)
            {
                if (theRoute == ROUTE_MERGED)
                {
                    return Merge(sState[sDuelPads[0]], sState[sDuelPads[1]], false);
                }
                return Merge(sState[sDuelPads[theRoute]], sState[sDuelPads[1 - theRoute]], true);
            }
            return MergeAll();
        }

        /// <summary>Every connected pad at once (the one's own state when only one is).</summary>
        private static GamePadState MergeAll()
        {
            GamePadState aState = sState[0];
            bool aAny = false;
            for (int i = 0; i < COUNT; i++)
            {
                if (!sState[i].IsConnected)
                {
                    continue;
                }
                aState = aAny ? Merge(aState, sState[i], false) : sState[i];
                aAny = true;
            }
            return aState;
        }

        /// <summary>theMain's state with theOther's buttons (only Start and B with thePauseOnly), sticks and triggers.</summary>
        private static GamePadState Merge(GamePadState theMain, GamePadState theOther, bool thePauseOnly)
        {
            if (!theOther.IsConnected)
            {
                return theMain;
            }
            if (!theMain.IsConnected && !thePauseOnly)
            {
                return theOther;
            }
            Buttons aMask = 0;
            foreach (Buttons aButton in sButtons)
            {
                bool anOther = thePauseOnly ? (aButton == Buttons.Start || aButton == Buttons.B) && theOther.IsButtonDown(aButton)
                    : theOther.IsButtonDown(aButton);
                if (theMain.IsButtonDown(aButton) || anOther)
                {
                    aMask |= aButton;
                }
            }
            if (thePauseOnly)
            {
                return new GamePadState(theMain.ThumbSticks, theMain.Triggers, new GamePadButtons(aMask), theMain.DPad);
            }
            GamePadDPad aDPad = new GamePadDPad(
                Or(theMain.DPad.Up, theOther.DPad.Up), Or(theMain.DPad.Down, theOther.DPad.Down),
                Or(theMain.DPad.Left, theOther.DPad.Left), Or(theMain.DPad.Right, theOther.DPad.Right));
            GamePadThumbSticks aSticks = new GamePadThumbSticks(
                Larger(theMain.ThumbSticks.Left, theOther.ThumbSticks.Left), Larger(theMain.ThumbSticks.Right, theOther.ThumbSticks.Right));
            GamePadTriggers aTriggers = new GamePadTriggers(
                Math.Max(theMain.Triggers.Left, theOther.Triggers.Left), Math.Max(theMain.Triggers.Right, theOther.Triggers.Right));
            return new GamePadState(aSticks, aTriggers, new GamePadButtons(aMask), aDPad);
        }

        private static ButtonState Or(ButtonState a, ButtonState b)
        {
            return a == ButtonState.Pressed || b == ButtonState.Pressed ? ButtonState.Pressed : ButtonState.Released;
        }

        private static Vector2 Larger(Vector2 a, Vector2 b)
        {
            return b.LengthSquared() > a.LengthSquared() ? b : a;
        }
    }
}
