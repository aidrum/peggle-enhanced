using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace Sexy
{
    /// <summary>Port addition (controller/keyboard): what a menu input asks for.</summary>
    public enum NavAction
    {
        None,
        Up,
        Down,
        Left,
        Right,
        Confirm,
        Back,
        Start,
        PageLeft,
        PageRight,
        /// <summary>The pad's X (the X key in the Console edition): a screen's extra action, the level select's Random.</summary>
        Extra,
        /// <summary>Port addition (Console): the pad's Triangle (Xbox Y), e.g. the main menu's change player.</summary>
        Triangle
    }

    /// <summary>
    /// Port addition (controller/keyboard): one thing the menu selection can be on: a widget (a button, a
    /// checkbox, a slider), or one cell of a widget made of several (a thumbnail grid, a list; INavCells).
    /// </summary>
    public readonly struct NavTarget : IEquatable<NavTarget>
    {
        public readonly Widget mWidget;

        /// <summary>The cell of an INavCells widget, -1 for the whole widget.</summary>
        public readonly int mCell;

        public NavTarget(Widget theWidget, int theCell = -1)
        {
            mWidget = theWidget;
            mCell = theCell;
        }

        public static readonly NavTarget None = default;

        public bool IsNone => mWidget == null;

        public bool Equals(NavTarget other) => mWidget == other.mWidget && mCell == other.mCell;

        public override bool Equals(object obj) => obj is NavTarget t && Equals(t);

        public override int GetHashCode() => HashCode.Combine(mWidget, mCell);

        public static bool operator ==(NavTarget a, NavTarget b) => a.Equals(b);

        public static bool operator !=(NavTarget a, NavTarget b) => !a.Equals(b);
    }

    /// <summary>
    /// Port addition (controller/keyboard): a widget whose parts are picked one by one (thumbnail grids, lists).
    /// Each cell is a selection target; a cell inside a ScrollWidget is scrolled into view when selected.
    /// </summary>
    public interface INavCells
    {
        int GetNavCellCount();

        /// <summary>A cell's rectangle in the widget's coordinates; an empty one for a cell that can't be picked.</summary>
        TRect GetNavCellRect(int theCell);

        /// <summary>A/Enter on the cell (normally what a click on it does).</summary>
        void NavCellActivate(int theCell);
    }

    /// <summary>
    /// Port addition (controller/keyboard): a screen or dialog that steers the selection itself. It gets each action
    /// first while the selection is inside it (or there is none); returning true means it handled it.
    /// </summary>
    public interface INavHandler
    {
        /// <summary>The selection when the screen comes up, or None for the first button.</summary>
        NavTarget NavDefault() => NavTarget.None;

        bool NavAction(NavAction theAction) => false;

        /// <summary>The selection moved (MenuNav.Selected).</summary>
        void NavSelectionChanged()
        {
        }
    }

    /// <summary>
    /// Port addition (controller/keyboard): menu selection for the pad and the keyboard. The D-pad or left stick (arrows
    /// or WASD) moves a highlight between the buttons of the screen or dialog on top; A (Space, Z or Enter) presses
    /// what's selected, B and Back (Escape) go back (SexyAppBase.BackButtonPress, which asks MenuNav.Back first), LB/RB
    /// (Q/E) turn pages and Start does the screen's Start action (else Enter, for text prompts). Selecting works
    /// spatially unless the screen steers it (INavHandler). The mouse or a touch hides the highlight until the next pad
    /// or key input, and the first such input only brings it back (except A when there is a single button to press).
    /// The game says when the menus have the input (SexyAppBase.WantsMenuNav); during play the board takes the pad.
    /// </summary>
    public static class MenuNav
    {
        private const double REPEAT_DELAY = 0.4;

        private const double REPEAT_INTERVAL = 0.12;

        private const float STICK_DEADZONE = 0.5f;

        /// <summary>How much more the stick has to lean the other way to switch from up/down to left/right, or back.</summary>
        private const float STICK_AXIS_SWITCH = 1.5f;

        /// <summary>True from a pad or key input until the mouse or a finger is used.</summary>
        public static bool Active { get; private set; }

#if PEGGLE_CONSOLE
        /// <summary>Port addition: the pad was the last input used (not the mouse, a finger or the keyboard).</summary>
        public static bool PadLastUsed => ControllerActive;
#else
        /// <summary>Port addition: the pad was the last input used (not the mouse, a finger or the keyboard).</summary>
        public static bool PadLastUsed { get; private set; }

        /// <summary>Port addition: as the Console edition's (the LAN screens' pad hints), the pad was used last.</summary>
        public static bool ControllerActive => PadLastUsed;

        private static bool AnyPadInput(GamePadState thePad)
        {
            return thePad.IsConnected && (thePad.Buttons != default(GamePadButtons) || thePad.DPad != default(GamePadDPad)
                || thePad.ThumbSticks.Left.Length() > STICK_DEADZONE || thePad.ThumbSticks.Right.Length() > STICK_DEADZONE
                || thePad.Triggers.Left > STICK_DEADZONE || thePad.Triggers.Right > STICK_DEADZONE);
        }
#endif

        private static NavTarget sSelected;

        /// <summary>Earlier selections, most recent last: when a dialog closes, the button that opened it is selected again.</summary>
        private static readonly List<NavTarget> sHistory = new List<NavTarget>();

        private static List<NavTarget> sTargets = new List<NavTarget>();

        private static NavAction sPadDir;

        private static NavAction sKeyDir;

        private static NavAction sHeldDir;

        private static double sRepeatTime;

        private static double sTime;

        private static bool sShowing;

        public static NavTarget Selected => sSelected;

#if PEGGLE_CONSOLE
        public static bool ControllerActive { get; private set; }

        /// <summary>Port addition (Console): the Extra button (Xbox X, PlayStation Square) is held down.</summary>
        public static bool ExtraHeld { get; private set; }

        private static Widget sConsolePressed;
        private static long sConsolePressUntil;
        private static bool sConsoleConfirmHeld;

        /// <summary>Console artwork only; activation timing and bindings are unchanged.</summary>
        public static bool IsPressing(Widget widget) => widget != null && widget == sConsolePressed
            && (Environment.TickCount64 < sConsolePressUntil || (sConsoleConfirmHeld && IsHighlighted(widget)));

#endif

        /// <summary>A PlayStation pad's glyphs and button names are shown (DualShock or DualSense).</summary>
        public static bool PlayStationController => Style == PadStyle.PlayStation || Style == PadStyle.PS5 || Style == PadStyle.PS3;

        /// <summary>
        /// Port addition: the controller whose glyphs and button names are shown: the player's choice (StyleOverride),
        /// else the TV remote while it was the last input, else the pad's (DetectedStyle). Unknown pads are Xbox's.
        /// </summary>
        public static PadStyle Style => StyleOverride >= 0 && StyleOverride < (int)PadStyle.Count ? (PadStyle)StyleOverride
            : TvActive ? PadStyle.TV : DetectedStyle;

        /// <summary>The pad's family, from the platform's report of it or MonoGame's device name (and SDL's USB ids).</summary>
        public static PadStyle DetectedStyle { get; set; }

        /// <summary>The player's choice of glyphs (a PadStyle), or -1 for the pad's own (the Console edition's setting).</summary>
        public static int StyleOverride = -1;

        /// <summary>Port addition (TV remote): the remote was the last input (TvRemote).</summary>
        public static bool TvActive { get; private set; }

        /// <summary>
        /// Port addition (TV remote): the game runs on a TV (Android TV / Google TV, set by the platform): the remote
        /// drives it from the start, and nothing but a pad takes that over (no mouse or touch there, and the
        /// remote's own keys may come as keys).
        /// </summary>
        public static bool TvDevice { get; private set; }

        public static void SetTvDevice()
        {
            TvDevice = true;
            TvUsed();
        }

        private static string sDetectedName;

        private static bool IsPlayStationController(string theName)
        {
            PadStyle aStyle = PadIdentity.Detect(theName, 0, 0);
            return aStyle == PadStyle.PlayStation || aStyle == PadStyle.PS5 || aStyle == PadStyle.PS3;
        }

        /// <summary>A pad was used: its family (once per pad, the SDL lookup being by name).</summary>
        private static void DetectPad()
        {
            PadIdentity.PadInfo anInfo = PadIdentity.PlatformPad?.Invoke();
            // On a TV the remote stays in charge until a real pad (one the platform reports) is used.
            if (TvDevice && anInfo == null)
            {
                return;
            }
            TvActive = false;
            if (anInfo != null)
            {
                DetectedStyle = PadIdentity.Detect(anInfo.mName, anInfo.mVendor, anInfo.mProduct);
                return;
            }
            string aName = GamePad.GetCapabilities((PlayerIndex)PadPlayers.LastActive).DisplayName;
            if (aName == sDetectedName)
            {
                return;
            }
            sDetectedName = aName;
            PadExtras.GetPadIds(aName, out int aVendor, out int aProduct);
            DetectedStyle = PadIdentity.Detect(aName, aVendor, aProduct);
            // DsHidMini's XInput mode: a DualShock 3 seen as SDL's generic XInput pad.
            if (aVendor == 0x045e && aProduct == 0x02ff && PadExtras.WindowsDualShock3Present())
            {
                DetectedStyle = PadStyle.PS3;
            }
            Console.WriteLine($"[pad] \"{aName}\" {aVendor:x4}:{aProduct:x4} -> {DetectedStyle}");
        }

        /// <summary>True while theWidget is highlighted (it may draw its own highlight; Widget.DrawsNavHighlight).</summary>
        public static bool IsHighlighted(Widget theWidget)
        {
            return sShowing && sSelected.mWidget == theWidget && theWidget != null;
        }

        /// <summary>0..1, the highlight's pulse.</summary>
        public static float Pulse => (float)(0.5 + 0.5 * Math.Sin(sTime * Math.PI * 2.0));

        /// <summary>
        /// Port addition: a finger, not the mouse or keyboard, was the last pointer input (starts as the platform's: touch
        /// on phones and tablets). Phones and tablets send their touches only (a mouse there is a finger); on a
        /// desktop the system's mouse events made from a touch are ignored for a moment after it.
        /// </summary>
        /// <summary>Debug aid: SEXY_FORCE_TOUCH=1 keeps the touch controls up on a desktop, the mouse standing in for a
        /// finger (a pad still switches to PC Controls while it's used; the mouse brings touch back).</summary>
        private static readonly bool sForceTouch = Environment.GetEnvironmentVariable("SEXY_FORCE_TOUCH") == "1";

        public static bool TouchLastUsed { get; private set; } = Main.IsMobile || sForceTouch;

        private static long sLastTouchTicks = long.MinValue / 2;

        /// <summary>Port addition: any input (a finger, the mouse, a key, a pad or the remote) has come since the start;
        /// until then screens may guess the input from the device (the Console title's Press Start).</summary>
        public static bool InputSeen { get; private set; }

        /// <summary>Port addition: a finger touched or moved.</summary>
        public static void TouchUsed()
        {
            InputSeen = true;
            TouchLastUsed = true;
            sLastTouchTicks = Environment.TickCount64;
        }

        /// <summary>Port addition: the mouse moved or clicked, or a key was used.</summary>
        public static void PointerUsed()
        {
            InputSeen = true;
            if (sForceTouch)
            {
                TouchLastUsed = true;
                return;
            }
            if (Environment.TickCount64 - sLastTouchTicks >= 750)
            {
                TouchLastUsed = false;
            }
        }

        /// <summary>The mouse moved or clicked, or a finger touched: the highlight goes until the next pad or key input.</summary>
        public static void Cancel()
        {
            if (TvDevice)
            {
                return;
            }
            Active = false;
            sShowing = false;
            TvActive = false;
#if !PEGGLE_CONSOLE
            PadLastUsed = false;
#endif
#if PEGGLE_CONSOLE
            ControllerActive = false;
            sConsolePressed = null;
            sConsoleConfirmHeld = false;
#endif
        }

        /// <summary>Selects theTarget (a screen's own steering), scrolling a cell into view.</summary>
        public static void Select(NavTarget theTarget)
        {
            SexyAppBase app = GlobalStaticVars.gSexyAppBase;
            if (theTarget.IsNone || theTarget == sSelected)
            {
                return;
            }
            sSelected = theTarget;
            if (theTarget.mCell >= 0 && theTarget.mWidget.mParent is ScrollWidget aScroll && theTarget.mWidget is INavCells aCells)
            {
                TRect aRect = aCells.GetNavCellRect(theTarget.mCell);
                aScroll.ScrollRectIntoView(aRect, true);
            }
            GetHandler(app)?.NavSelectionChanged();
        }

        public static void Select(Widget theWidget)
        {
            Select(new NavTarget(theWidget));
        }

        /// <summary>True when theTarget can be selected now (it is on the screen on top).</summary>
        public static bool IsTarget(NavTarget theTarget)
        {
            return !theTarget.IsNone && sTargets.Contains(theTarget);
        }

        public static bool IsTarget(Widget theWidget)
        {
            return IsTarget(new NavTarget(theWidget));
        }

        /// <summary>The targets inside theContainer (all of them for null), as of this update.</summary>
        public static List<NavTarget> GetTargets(Widget theContainer = null)
        {
            List<NavTarget> aList = new List<NavTarget>();
            foreach (NavTarget aTarget in sTargets)
            {
                if (theContainer == null || BelongsTo(aTarget.mWidget, theContainer))
                {
                    aList.Add(aTarget);
                }
            }
            return aList;
        }

        // ---------------------------------------------------------------- input

        /// <summary>The pad, while the menus have it (the game didn't take it this update).</summary>
        public static void UpdatePad(SexyAppBase theApp, GamePadState thePad, GamePadState thePrevPad)
        {
#if PEGGLE_CONSOLE
            sConsoleConfirmHeld = (thePad.IsConnected && (thePad.IsButtonDown(Buttons.A) || thePad.IsButtonDown(Buttons.Start)))
                || TvRemote.IsHeld(TvRemote.Key.Ok);
            // (The TV remote's CH+ is its Extra button: held, it views the board behind the character picker too.)
            ExtraHeld = (thePad.IsConnected && thePad.IsButtonDown(Buttons.X)) || TvRemote.IsHeld(TvRemote.Key.ChUp);
#endif
            if (!thePad.IsConnected)
            {
                sPadDir = NavAction.None;
#if PEGGLE_CONSOLE
                // (On a TV the remote or a pad drives it always: there's no pointer to fall back to.)
                if (!TvActive && !TvDevice) ControllerActive = false;
#endif
                return;
            }
            sPadDir = GetPadDir(thePad);
#if !PEGGLE_CONSOLE
            if (AnyPadInput(thePad))
            {
                PadLastUsed = true;
                InputSeen = true;
                DetectPad();
            }
#endif
#if PEGGLE_CONSOLE
            if (sPadDir != NavAction.None || thePad.IsButtonDown(Buttons.A) || thePad.IsButtonDown(Buttons.B)
                || thePad.IsButtonDown(Buttons.Start) || thePad.IsButtonDown(Buttons.LeftShoulder)
                || thePad.IsButtonDown(Buttons.RightShoulder) || thePad.IsButtonDown(Buttons.X) || thePad.IsButtonDown(Buttons.Y))
            {
                ControllerActive = true;
                InputSeen = true;
                DetectPad();
            }
#endif
            if (Pressed(thePad.Buttons.A, thePrevPad.Buttons.A))
            {
                Do(theApp, NavAction.Confirm);
            }
            if (Pressed(thePad.Buttons.Start, thePrevPad.Buttons.Start))
            {
                Do(theApp, NavAction.Start);
            }
            if (Pressed(thePad.Buttons.LeftShoulder, thePrevPad.Buttons.LeftShoulder))
            {
                Do(theApp, NavAction.PageLeft);
            }
            if (Pressed(thePad.Buttons.RightShoulder, thePrevPad.Buttons.RightShoulder))
            {
                Do(theApp, NavAction.PageRight);
            }
            if (Pressed(thePad.Buttons.X, thePrevPad.Buttons.X))
            {
                Do(theApp, NavAction.Extra);
            }
            // Triangle (Y): the main menu's change player (Console), a replay's Replay (all editions).
            if (Pressed(thePad.Buttons.Y, thePrevPad.Buttons.Y))
            {
                Do(theApp, NavAction.Triangle);
            }
            // The right stick scrolls the text of the dialog on top (credits, help, lists).
            float aScroll = thePad.ThumbSticks.Right.Y;
            if (Math.Abs(aScroll) > 0.3f && theApp.WantsMenuNav())
            {
                ScrollWidget aScrollWidget = FindScrollWidget(GetTopDialog(theApp));
                if (aScrollWidget != null)
                {
                    int aDelta = (int)(-aScroll * Math.Abs(aScroll) * theApp.mHeight / 40);
                    CGPoint anOffset = aScrollWidget.GetScrollOffset();
                    aScrollWidget.ScrollRectIntoView(new TRect((int)-anOffset.x, (int)-anOffset.y + aDelta, aScrollWidget.mWidth, aScrollWidget.mHeight), false);
                }
            }
        }

        private static ScrollWidget FindScrollWidget(WidgetContainer theContainer)
        {
            if (theContainer == null)
            {
                return null;
            }
            foreach (Widget aWidget in theContainer.mWidgets)
            {
                if (!aWidget.mVisible)
                {
                    continue;
                }
                if (aWidget is ScrollWidget aScroll)
                {
                    return aScroll;
                }
                ScrollWidget aFound = FindScrollWidget(aWidget);
                if (aFound != null)
                {
                    return aFound;
                }
            }
            return null;
        }

        /// <summary>The game has the pad this update: just note the direction held, so it doesn't move the menu later.</summary>
        public static void PadTaken(GamePadState thePad)
        {
            sPadDir = thePad.IsConnected ? GetPadDir(thePad) : NavAction.None;
#if !PEGGLE_CONSOLE
            if (AnyPadInput(thePad))
            {
                PadLastUsed = true;
                InputSeen = true;
                DetectPad();
            }
#endif
#if PEGGLE_CONSOLE
            // Port addition: pad input the game takes (a level) switches to the controller layout too, as the mouse
            // and touch switch back (Cancel); any stick, trigger or button, since play uses them all.
            if (thePad.IsConnected && UsesPad(thePad))
            {
                DetectPad();
                ControllerActive = true;
                InputSeen = true;
            }
#endif
        }

#if PEGGLE_CONSOLE
        private static bool UsesPad(GamePadState thePad)
        {
            const float DEAD = 0.3f;
            GamePadThumbSticks s = thePad.ThumbSticks;
            return s.Left.Length() > DEAD || s.Right.Length() > DEAD
                || thePad.Triggers.Left > DEAD || thePad.Triggers.Right > DEAD
                || thePad.Buttons != default(GamePadButtons) || thePad.DPad != default(GamePadDPad);
        }
#endif

        /// <summary>True when the keyboard drives the menus (not while text is being typed).</summary>
        public static bool WantsKeyboard(SexyAppBase theApp)
        {
            return theApp.WantsMenuNav() && !(theApp.mWidgetManager.mFocusWidget is EditWidget);
        }

        /// <summary>The keys held this update (arrows/WASD move, with repeat, in Update).</summary>
        public static void UpdateKeys(SexyAppBase theApp, KeyboardState theKeys)
        {
            sKeyDir = NavAction.None;
            if (!WantsKeyboard(theApp))
            {
                return;
            }
            if (theKeys.IsKeyDown(Keys.Up) || theKeys.IsKeyDown(Keys.W))
            {
                sKeyDir = NavAction.Up;
            }
            else if (theKeys.IsKeyDown(Keys.Down) || theKeys.IsKeyDown(Keys.S))
            {
                sKeyDir = NavAction.Down;
            }
            else if (theKeys.IsKeyDown(Keys.Left) || theKeys.IsKeyDown(Keys.A))
            {
                sKeyDir = NavAction.Left;
            }
            else if (theKeys.IsKeyDown(Keys.Right) || theKeys.IsKeyDown(Keys.D))
            {
                sKeyDir = NavAction.Right;
            }
            if (sKeyDir != NavAction.None && !TvDevice)
            {
                PointerUsed();
#if PEGGLE_CONSOLE
                ControllerActive = false;
#else
                PadLastUsed = false;
#endif
                TvActive = false;
            }
        }

        /// <summary>A key went down; true when it is a menu key, which isn't passed on to the widgets.</summary>
        public static bool KeyDown(SexyAppBase theApp, Keys theKey)
        {
            if (!WantsKeyboard(theApp))
            {
                return false;
            }
            if (!TvDevice)
            {
#if PEGGLE_CONSOLE
                ControllerActive = false;
#endif
                TvActive = false;
                PointerUsed();
            }
            switch (theKey)
            {
                case Keys.Up:
                case Keys.Down:
                case Keys.Left:
                case Keys.Right:
                case Keys.W:
                case Keys.A:
                case Keys.S:
                case Keys.D:
                    return true;
                case Keys.Space:
                case Keys.Z:
                case Keys.Enter:
                    Do(theApp, NavAction.Confirm);
                    return true;
                case Keys.Q:
                    Do(theApp, NavAction.PageLeft);
                    return true;
                case Keys.E:
                    Do(theApp, NavAction.PageRight);
                    return true;
#if PEGGLE_CONSOLE
                case Keys.X:
                    Do(theApp, NavAction.Extra);
                    return true;
#endif
            }
            return false;
        }

        /// <summary>Once an update, after the input: keeps the selection on the screen on top and repeats held directions.</summary>
        public static void Update(SexyAppBase theApp, double theSeconds)
        {
            sTime += theSeconds;
            NavAction aDir = sPadDir != NavAction.None ? sPadDir : sTvDir != NavAction.None ? sTvDir : sKeyDir;
            if (!theApp.WantsMenuNav())
            {
                sShowing = false;
                sHeldDir = aDir;
                return;
            }
            if (Active)
            {
                Validate(theApp);
            }
            sShowing = Active && !sSelected.IsNone;
            // The stick slides a selected slider smoothly (the D-pad and keys still step it a tenth).
            if (sShowing && sStickX != 0 && sPadDir == aDir && (aDir == NavAction.Left || aDir == NavAction.Right) &&
                sSelected.mCell < 0 && sSelected.mWidget is Slider aSlider)
            {
                if (sSliding != aSlider)
                {
                    EndSlide();
                    sSliding = aSlider;
                }
                // Dragging, as with the mouse: the volume test sound waits for the release.
                aSlider.mDragging = true;
                double aVal = Math.Clamp(aSlider.mVal + sStickX * Math.Abs(sStickX) * SLIDE_SPEED * theSeconds, 0.0, 1.0);
                if (aVal != aSlider.mVal)
                {
                    aSlider.SetValue(aVal);
                    aSlider.mListener.SliderVal(aSlider.mId, aSlider.mVal);
                }
                sHeldDir = aDir;
                return;
            }
            EndSlide();
            if (aDir != sHeldDir)
            {
                sHeldDir = aDir;
                if (aDir != NavAction.None)
                {
                    sRepeatTime = REPEAT_DELAY;
                    Do(theApp, aDir);
                }
            }
            else if (aDir != NavAction.None)
            {
                sRepeatTime -= theSeconds;
                if (sRepeatTime <= 0)
                {
                    sRepeatTime += REPEAT_INTERVAL;
                    Do(theApp, aDir);
                }
            }
        }

        /// <summary>The stick let go of the slider: the drag ends and the value is reported once more (the volume test sound).</summary>
        private static void EndSlide()
        {
            if (sSliding == null)
            {
                return;
            }
            Slider aSlider = sSliding;
            sSliding = null;
            aSlider.mDragging = false;
            if (aSlider.mWidgetManager != null)
            {
                aSlider.mListener.SliderVal(aSlider.mId, aSlider.mVal);
            }
        }

        /// <summary>
        /// B, Back or Escape (from SexyAppBase.BackButtonPress): the screen's own back action, else the top dialog's
        /// Cancel/No button or its footer button, else its only button. False leaves it to the game.
        /// </summary>
        public static bool Back(SexyAppBase theApp)
        {
            if (!theApp.WantsMenuNav())
            {
                return false;
            }
            Validate(theApp);
            INavHandler aHandler = GetHandler(theApp);
            if (aHandler != null && aHandler.NavAction(NavAction.Back))
            {
                return true;
            }
            Dialog aDialog = GetTopDialog(theApp);
            if (aDialog == null)
            {
                return false;
            }
            if ((aDialog.mButtonMode == 1 || aDialog.mButtonMode == 2) && aDialog.mNoButton != null && IsTarget(aDialog.mNoButton))
            {
                Activate(theApp, new NavTarget(aDialog.mNoButton));
                return true;
            }
            // A footer button (Back, Cancel, OK, Main Menu) is the dialog's way out.
            if (aDialog.mButtonMode == 3 && aDialog.mYesButton != null && IsTarget(aDialog.mYesButton))
            {
                Activate(theApp, new NavTarget(aDialog.mYesButton));
                return true;
            }
            List<NavTarget> aTargets = GetTargets(aDialog);
            if (aTargets.Count == 1 && aTargets[0].mCell < 0 && aTargets[0].mWidget is ButtonWidget)
            {
                Activate(theApp, aTargets[0]);
                return true;
            }
            return false;
        }

        /// <summary>Does theAction; true when the screen's handler took it, or it selected, pressed or started something.</summary>
        private static bool Do(SexyAppBase theApp, NavAction theAction)
        {
            if (!theApp.WantsMenuNav())
            {
                return false;
            }
            bool wasActive = Active;
            Active = true;
            Validate(theApp);
            sShowing = !sSelected.IsNone;
            // The first input after the mouse only brings the highlight back, unless A has a lone button to press.
            if (!wasActive && !sSelected.IsNone && (IsDirection(theAction) || (theAction == NavAction.Confirm && sTargets.Count > 1)))
            {
                return true;
            }
            INavHandler aHandler = GetHandler(theApp);
            if (aHandler != null && aHandler.NavAction(theAction))
            {
                return true;
            }
            switch (theAction)
            {
                case NavAction.Up:
                case NavAction.Down:
                case NavAction.Left:
                case NavAction.Right:
                    if (sSelected.IsNone)
                    {
                        return false;
                    }
                    if (sSelected.mCell < 0 && sSelected.mWidget.NavAdjust(theAction))
                    {
                        return true;
                    }
                    Select(FindInDirection(sSelected, theAction, sTargets));
                    return true;
                case NavAction.Confirm:
                    if (!sSelected.IsNone)
                    {
                        Activate(theApp, sSelected);
                    }
                    else
                    {
                        // Nothing to select: a tap on the screen (story pages, the Lucky Spin, ...).
                        Click(theApp, theApp.mWidth / 2, theApp.mHeight / 2);
                    }
                    return true;
                case NavAction.Start:
                    if (!theApp.NavStart())
                    {
                        // Enter confirms the text prompts, which have no OK button.
                        theApp.mWidgetManager.KeyDown(KeyCode.Return);
                        theApp.mWidgetManager.KeyUp(KeyCode.Return);
                    }
                    return true;
            }
            return false;
        }

        // ---------------------------------------------------------------- TV remote

        private static NavAction sTvDir;

        /// <summary>The remote was used: it drives the menus and shows its glyphs until a pad, key, mouse or finger is used.</summary>
        public static void TvUsed()
        {
            TvActive = true;
#if PEGGLE_CONSOLE
            ControllerActive = true;
            InputSeen = true;
#else
            PadLastUsed = true;
            InputSeen = true;
#endif
        }

        private static NavAction GetTvDir()
        {
            return TvRemote.IsHeld(TvRemote.Key.Up) ? NavAction.Up : TvRemote.IsHeld(TvRemote.Key.Down) ? NavAction.Down
                : TvRemote.IsHeld(TvRemote.Key.Left) ? NavAction.Left : TvRemote.IsHeld(TvRemote.Key.Right) ? NavAction.Right
                : NavAction.None;
        }

        /// <summary>The game has the remote this update: just note the direction held, so it doesn't move the menu later.</summary>
        public static void TvTaken()
        {
            sTvDir = GetTvDir();
        }

        /// <summary>
        /// The remote, while the menus have it, as a pad: the arrows move (Update repeats them), OK confirms, CH+ is the
        /// screen's Extra action (Square/X: the level select's Random) and CH- its Triangle one (the main menu's change
        /// player, a replay's Replay).
        /// </summary>
        public static void UpdateTv(SexyAppBase theApp, int thePressed)
        {
            sTvDir = GetTvDir();
            if (TvRemote.WasPressed(thePressed, TvRemote.Key.Ok))
            {
                Do(theApp, NavAction.Confirm);
            }
            if (TvRemote.WasPressed(thePressed, TvRemote.Key.ChUp))
            {
                Do(theApp, NavAction.Extra);
            }
            if (TvRemote.WasPressed(thePressed, TvRemote.Key.ChDown))
            {
                Do(theApp, NavAction.Triangle);
            }
        }

        private static bool IsDirection(NavAction theAction)
        {
            return theAction == NavAction.Up || theAction == NavAction.Down || theAction == NavAction.Left || theAction == NavAction.Right;
        }

        private static bool Pressed(ButtonState theNow, ButtonState thePrev)
        {
            return theNow == ButtonState.Pressed && thePrev == ButtonState.Released;
        }

        /// <summary>The left stick's x when it gave the pad's direction, else 0 (the D-pad, or nothing held).</summary>
        private static float sStickX;

        /// <summary>The slider the stick is sliding smoothly, let go (as a mouse drag ends) when the stick is.</summary>
        private static Slider sSliding;

        /// <summary>Slider travel a second with the stick fully over.</summary>
        private const float SLIDE_SPEED = 0.9f;

        private static NavAction GetPadDir(GamePadState thePad)
        {
            sStickX = 0;
            if (thePad.DPad.Up == ButtonState.Pressed)
            {
                return NavAction.Up;
            }
            if (thePad.DPad.Down == ButtonState.Pressed)
            {
                return NavAction.Down;
            }
            if (thePad.DPad.Left == ButtonState.Pressed)
            {
                return NavAction.Left;
            }
            if (thePad.DPad.Right == ButtonState.Pressed)
            {
                return NavAction.Right;
            }
            Vector2 aStick = thePad.ThumbSticks.Left;
            if (aStick.Length() < STICK_DEADZONE)
            {
                return NavAction.None;
            }
            sStickX = aStick.X;
            // Hysteresis: a stick held up/down (or left/right) has to lean clearly the other way to switch, so a push
            // a little off the axis doesn't flick to the other one.
            bool wasVertical = sPadDir == NavAction.Up || sPadDir == NavAction.Down;
            bool wasHorizontal = sPadDir == NavAction.Left || sPadDir == NavAction.Right;
            bool horizontal;
            if (wasVertical)
            {
                horizontal = Math.Abs(aStick.X) > Math.Abs(aStick.Y) * STICK_AXIS_SWITCH;
            }
            else if (wasHorizontal)
            {
                horizontal = Math.Abs(aStick.Y) * STICK_AXIS_SWITCH <= Math.Abs(aStick.X);
            }
            else
            {
                horizontal = Math.Abs(aStick.X) > Math.Abs(aStick.Y);
            }
            if (horizontal)
            {
                return aStick.X > 0 ? NavAction.Right : NavAction.Left;
            }
            return aStick.Y > 0 ? NavAction.Up : NavAction.Down;
        }

        // ---------------------------------------------------------------- pressing

        /// <summary>Presses theTarget: a cell's own action, else a click (a tap on phones) in the middle of the widget.</summary>
        public static void Activate(SexyAppBase theApp, NavTarget theTarget)
        {
            if (theTarget.IsNone)
            {
                return;
            }
            if (theTarget.mCell >= 0 && theTarget.mWidget is INavCells aCells)
            {
                aCells.NavCellActivate(theTarget.mCell);
                return;
            }
            Widget aWidget = theTarget.mWidget;
#if PEGGLE_CONSOLE
            sConsolePressed = aWidget;
            sConsolePressUntil = Environment.TickCount64 + 120;
#endif
            if (aWidget.NavActivate())
            {
                return;
            }
            TRect aRect = GetVisibleRect(aWidget);
            Click(theApp, aRect.mX + aRect.mWidth / 2, aRect.mY + aRect.mHeight / 2);
        }

        public static void Activate(Widget theWidget)
        {
            Activate(GlobalStaticVars.gSexyAppBase, new NavTarget(theWidget));
        }

        /// <summary>
        /// Presses a button for a screen's back or Start action: a click when it can be reached, else straight to its
        /// listener (it may be moving). False when it is hidden or disabled.
        /// </summary>
        public static bool Press(ButtonWidget theButton)
        {
            if (theButton == null || !theButton.mVisible || theButton.mDisabled || theButton.mWidgetManager == null)
            {
                return false;
            }
            if (IsTarget(theButton))
            {
                Activate(theButton);
            }
            else
            {
                theButton.mButtonListener?.ButtonDepress(theButton.mId);
            }
            return true;
        }

        /// <summary>A click at (x, y): a touch on phones and tablets, the left button elsewhere, so screens see what they always do.</summary>
        public static void Click(SexyAppBase theApp, int x, int y)
        {
            if (Main.IsMobile)
            {
                _Touch aTouch = default(_Touch);
                aTouch.location = new CGPoint(x, y);
                aTouch.previousLocation = aTouch.location;
                aTouch.tapCount = 1;
                aTouch.timestamp = sTime;
                theApp.TouchBegan(aTouch);
                theApp.TouchEnded(aTouch);
            }
            else
            {
                WidgetManager aManager = theApp.mWidgetManager;
                aManager.MouseDown(x, y, 1);
                aManager.MouseUp(x, y, 1);
                // The pointer isn't really there: no hover look left on the button.
                aManager.MousePosition(WidgetManager.NO_TOUCH_MOUSE_POS.mX, WidgetManager.NO_TOUCH_MOUSE_POS.mY);
            }
        }

        // ---------------------------------------------------------------- targets

        private static void Validate(SexyAppBase theApp)
        {
            sTargets = CollectTargets(theApp);
            if (!sSelected.IsNone && !sTargets.Contains(sSelected))
            {
                Remember(sSelected);
                sSelected = NavTarget.None;
            }
            if (sSelected.IsNone && Active)
            {
                NavTarget aPick = NavTarget.None;
                for (int i = sHistory.Count - 1; i >= 0; i--)
                {
                    if (sTargets.Contains(sHistory[i]))
                    {
                        aPick = sHistory[i];
                        sHistory.RemoveAt(i);
                        break;
                    }
                }
                if (aPick.IsNone)
                {
                    aPick = PickDefault(theApp);
                }
                Select(aPick);
            }
        }

        private static void Remember(NavTarget theTarget)
        {
            sHistory.Remove(theTarget);
            sHistory.Add(theTarget);
            if (sHistory.Count > 16)
            {
                sHistory.RemoveAt(0);
            }
        }

        private static NavTarget PickDefault(SexyAppBase theApp)
        {
            if (sTargets.Count == 0)
            {
                return NavTarget.None;
            }
            // The handler on top, whatever the selection is (there is none now).
            INavHandler aHandler = GetHandler(theApp);
            if (aHandler != null)
            {
                NavTarget aDefault = aHandler.NavDefault();
                if (IsTarget(aDefault))
                {
                    return aDefault;
                }
            }
            // A dialog's Yes/OK button, unless it is the footer (its way out, like Back or Main Menu).
            Dialog aDialog = GetTopDialog(theApp);
            Widget aFooter = null;
            if (aDialog != null && aDialog.mYesButton != null && IsTarget(aDialog.mYesButton))
            {
                if (aDialog.mButtonMode != 3)
                {
                    return new NavTarget(aDialog.mYesButton);
                }
                aFooter = aDialog.mYesButton;
            }
            // Else the first in reading order.
            NavTarget aBest = NavTarget.None;
            TRect aBestRect = default(TRect);
            foreach (NavTarget aTarget in sTargets)
            {
                if (aTarget.mWidget == aFooter && sTargets.Count > 1)
                {
                    continue;
                }
                TRect aRect = GetRect(aTarget);
                if (aBest.IsNone || aRect.mY + 10 < aBestRect.mY || (Math.Abs(aRect.mY - aBestRect.mY) <= 10 && aRect.mX < aBestRect.mX))
                {
                    aBest = aTarget;
                    aBestRect = aRect;
                }
            }
            return aBest;
        }

        private static List<NavTarget> CollectTargets(SexyAppBase theApp)
        {
            List<NavTarget> aList = new List<NavTarget>();
            Collect(theApp.mWidgetManager, theApp.mWidgetManager, aList);
            return aList;
        }

        private static void Collect(WidgetManager theManager, WidgetContainer theContainer, List<NavTarget> theList)
        {
            foreach (Widget aWidget in theContainer.mWidgets)
            {
                if (!aWidget.mVisible || aWidget.mNavIgnore)
                {
                    continue;
                }
                if (aWidget.IsNavigable() && IsReachable(theManager, aWidget))
                {
                    if (aWidget is INavCells aCells)
                    {
                        int aCount = aCells.GetNavCellCount();
                        for (int i = 0; i < aCount; i++)
                        {
                            TRect aRect = aCells.GetNavCellRect(i);
                            if (aRect.mWidth > 0 && aRect.mHeight > 0)
                            {
                                theList.Add(new NavTarget(aWidget, i));
                            }
                        }
                    }
                    else
                    {
                        theList.Add(new NavTarget(aWidget));
                    }
                }
                Collect(theManager, aWidget, theList);
            }
        }

        /// <summary>True when a click in the middle of the widget's visible part would reach it (not hidden or under a modal dialog).</summary>
        private static bool IsReachable(WidgetManager theManager, Widget theWidget)
        {
            TRect aRect = GetVisibleRect(theWidget);
            if (aRect.mWidth <= 0 || aRect.mHeight <= 0)
            {
                return false;
            }
            Widget aHit = theManager.GetWidgetAt(aRect.mX + aRect.mWidth / 2, aRect.mY + aRect.mHeight / 2);
            if (aHit == null)
            {
                return false;
            }
            // A scroll view takes the hit for its contents (it passes clicks on itself), so a hit on one holding the
            // widget counts too.
            return IsInside(aHit, theWidget) || (aHit is ScrollWidget && IsInside(theWidget, aHit));
        }

        /// <summary>The widget's rectangle on the screen, cut to the scroll views it is in.</summary>
        private static TRect GetVisibleRect(Widget theWidget)
        {
            CGPoint aPos = theWidget.GetAbsPos();
            TRect aRect = new TRect((int)aPos.x, (int)aPos.y, theWidget.mWidth, theWidget.mHeight);
            for (WidgetContainer aParent = theWidget.mParent; aParent is Widget aWidget; aParent = aWidget.mParent)
            {
                if (aWidget is ScrollWidget)
                {
                    CGPoint aParentPos = aWidget.GetAbsPos();
                    aRect = aRect.Intersection(new TRect((int)aParentPos.x, (int)aParentPos.y, aWidget.mWidth, aWidget.mHeight));
                }
            }
            return aRect;
        }

        /// <summary>A target's rectangle on the screen (a cell may be scrolled out of view).</summary>
        public static TRect GetRect(NavTarget theTarget)
        {
            CGPoint aPos = theTarget.mWidget.GetAbsPos();
            if (theTarget.mCell >= 0 && theTarget.mWidget is INavCells aCells)
            {
                TRect aCell = aCells.GetNavCellRect(theTarget.mCell);
                return new TRect((int)aPos.x + aCell.mX, (int)aPos.y + aCell.mY, aCell.mWidth, aCell.mHeight);
            }
            return new TRect((int)aPos.x, (int)aPos.y, theTarget.mWidget.mWidth, theTarget.mWidget.mHeight);
        }

        /// <summary>
        /// True when theWidget is part of theContainer: inside it, or one of a dialog's Yes/No buttons, which Dialog
        /// adds to the widget manager beside the dialog rather than inside it.
        /// </summary>
        public static bool BelongsTo(Widget theWidget, Widget theContainer)
        {
            if (IsInside(theWidget, theContainer))
            {
                return true;
            }
            return theContainer is Dialog aDialog &&
                ((aDialog.mYesButton != null && IsInside(theWidget, aDialog.mYesButton)) ||
                 (aDialog.mNoButton != null && IsInside(theWidget, aDialog.mNoButton)));
        }

        public static bool IsInside(Widget theWidget, Widget theContainer)
        {
            for (WidgetContainer aCur = theWidget; aCur != null; aCur = aCur.mParent)
            {
                if (aCur == theContainer)
                {
                    return true;
                }
                if (aCur is WidgetManager)
                {
                    break;
                }
            }
            return false;
        }

        /// <summary>
        /// The nearest target from theFrom in theDir, among theTargets: ahead of it, scored by the gap plus twice the
        /// sideways offset; ones far off to the side (more than three times further sideways than ahead) don't count.
        /// </summary>
        public static NavTarget FindInDirection(NavTarget theFrom, NavAction theDir, IEnumerable<NavTarget> theTargets)
        {
            TRect aFrom = GetRect(theFrom);
            float aFromX = aFrom.mX + aFrom.mWidth / 2f;
            float aFromY = aFrom.mY + aFrom.mHeight / 2f;
            NavTarget aBest = NavTarget.None;
            float aBestScore = float.MaxValue;
            foreach (NavTarget aTarget in theTargets)
            {
                if (aTarget == theFrom)
                {
                    continue;
                }
                TRect aRect = GetRect(aTarget);
                float aX = aRect.mX + aRect.mWidth / 2f;
                float aY = aRect.mY + aRect.mHeight / 2f;
                float anAhead;
                float aGap;
                float aSide;
                bool anOverlap;
                switch (theDir)
                {
                    case NavAction.Right:
                        anAhead = aX - aFromX;
                        aGap = aRect.mX - (aFrom.mX + aFrom.mWidth);
                        aSide = Math.Abs(aY - aFromY);
                        anOverlap = aRect.mY < aFrom.mY + aFrom.mHeight && aFrom.mY < aRect.mY + aRect.mHeight;
                        break;
                    case NavAction.Left:
                        anAhead = aFromX - aX;
                        aGap = aFrom.mX - (aRect.mX + aRect.mWidth);
                        aSide = Math.Abs(aY - aFromY);
                        anOverlap = aRect.mY < aFrom.mY + aFrom.mHeight && aFrom.mY < aRect.mY + aRect.mHeight;
                        break;
                    case NavAction.Down:
                        anAhead = aY - aFromY;
                        aGap = aRect.mY - (aFrom.mY + aFrom.mHeight);
                        aSide = Math.Abs(aX - aFromX);
                        anOverlap = aRect.mX < aFrom.mX + aFrom.mWidth && aFrom.mX < aRect.mX + aRect.mWidth;
                        break;
                    case NavAction.Up:
                        anAhead = aFromY - aY;
                        aGap = aFrom.mY - (aRect.mY + aRect.mHeight);
                        aSide = Math.Abs(aX - aFromX);
                        anOverlap = aRect.mX < aFrom.mX + aFrom.mWidth && aFrom.mX < aRect.mX + aRect.mWidth;
                        break;
                    default:
                        return NavTarget.None;
                }
                if (anAhead <= 0.5f || (!anOverlap && aSide > anAhead * 3))
                {
                    continue;
                }
                float aScore = Math.Max(0, aGap) + aSide * (anOverlap ? 0.5f : 2f);
                if (aScore < aBestScore)
                {
                    aBestScore = aScore;
                    aBest = aTarget;
                }
            }
            return aBest;
        }

        /// <summary>The handler on top (scanning down to the modal dialog) that holds the selection, or any if there is none.</summary>
        private static INavHandler GetHandler(SexyAppBase theApp)
        {
            WidgetManager aManager = theApp.mWidgetManager;
            for (LinkedListNode<Widget> aNode = aManager.mWidgets.Last; aNode != null; aNode = aNode.Previous)
            {
                Widget aWidget = aNode.Value;
                if (aWidget.mVisible && aWidget is INavHandler aHandler && (sSelected.IsNone || BelongsTo(sSelected.mWidget, aWidget)))
                {
                    return aHandler;
                }
                if (aWidget == aManager.mBaseModalWidget)
                {
                    break;
                }
            }
            return null;
        }

        /// <summary>The dialog on top that takes clicks (not one scrolling off), down to the modal one.</summary>
        public static Dialog GetTopDialog(SexyAppBase theApp)
        {
            WidgetManager aManager = theApp.mWidgetManager;
            for (LinkedListNode<Widget> aNode = aManager.mWidgets.Last; aNode != null; aNode = aNode.Previous)
            {
                Widget aWidget = aNode.Value;
                if (aWidget.mVisible && aWidget.mMouseVisible && aWidget is Dialog aDialog)
                {
                    return aDialog;
                }
                if (aWidget == aManager.mBaseModalWidget)
                {
                    break;
                }
            }
            return null;
        }

        // ---------------------------------------------------------------- drawing

        /// <summary>A pulsing frame round the selection, for widgets that don't draw their own (Widget.DrawsNavHighlight).</summary>
        public static void Draw(SexyAppBase theApp)
        {
            if (!sShowing || sSelected.IsNone || sSelected.mWidget.mWidgetManager == null)
            {
                return;
            }
            if (sSelected.mCell < 0 && sSelected.mWidget.DrawsNavHighlight)
            {
                return;
            }
            TRect aRect = GetRect(sSelected);
            int aUnit = Math.Max(2, theApp.mHeight / 200);
            aRect = aRect.Inflate(aUnit, aUnit);
            Graphics g = Graphics.GetNew();
            // Cut to the scroll views the selection is in, so a cell scrolling into view doesn't draw outside them.
            TRect aClip = new TRect(-theApp.mWidth, -theApp.mHeight, theApp.mWidth * 3, theApp.mHeight * 3);
            for (WidgetContainer aParent = sSelected.mWidget.mParent; aParent is Widget aWidget; aParent = aWidget.mParent)
            {
                if (aWidget is ScrollWidget)
                {
                    CGPoint aPos = aWidget.GetAbsPos();
                    aClip = aClip.Intersection(new TRect((int)aPos.x - aUnit * 2, (int)aPos.y - aUnit * 2, aWidget.mWidth + aUnit * 4, aWidget.mHeight + aUnit * 4));
                }
            }
            g.SetClipRect(aClip);
            int anAlpha = 140 + (int)(115 * Pulse);
            g.SetColor(new Color(255, 230, 80, anAlpha));
            g.FillRect(aRect.mX, aRect.mY, aRect.mWidth, aUnit);
            g.FillRect(aRect.mX, aRect.mY + aRect.mHeight - aUnit, aRect.mWidth, aUnit);
            g.FillRect(aRect.mX, aRect.mY + aUnit, aUnit, aRect.mHeight - aUnit * 2);
            g.FillRect(aRect.mX + aRect.mWidth - aUnit, aRect.mY + aUnit, aUnit, aRect.mHeight - aUnit * 2);
            g.PrepareForReuse();
        }
    }
}
