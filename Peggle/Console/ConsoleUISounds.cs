using System.Collections.Generic;

namespace Sexy
{
    /// <summary>The console's UI sounds by name (sounds/name.ogg). Play is on every edition (the LAN screens' cues,
    /// in Content.Shared); the menu selection cue (Select) is the Console edition's.</summary>
    internal static partial class ConsoleUISounds
    {
        private static readonly Dictionary<string, int> sSounds = new();
#if PEGGLE_CONSOLE

        private static Widget sScope;
        private static Widget sSelected;

        /// <summary>The widget the pointer last entered, and where the mouse was then.</summary>
        private static Widget sEntered;
        private static int sEnteredX, sEnteredY;

        internal static void ResetSelection() { sScope = null; sSelected = null; }

        internal static void Select(Widget widget, bool mainMenu = false, double? pitch = null, bool pointerEnter = false)
        {
            if (!widget.mVisible || widget.mDisabled || widget.mWidgetManager == null) return;
            if (pointerEnter)
            {
                // Port: adding, removing or showing a widget re-checks what's under the cursor (RehupMouse), so a
                // screen change can take the hover off a still cursor's button and give it back several times in a
                // frame (Challenge's Back, going back to the menu). Only the mouse moving onto it is a new hover.
                WidgetManager aManager = widget.mWidgetManager;
                if (widget == sEntered && aManager.mLastMouseX == sEnteredX && aManager.mLastMouseY == sEnteredY) return;
                sEntered = widget;
                sEnteredX = aManager.mLastMouseX;
                sEnteredY = aManager.mLastMouseY;
            }
            Widget scope = widget;
            while (scope.mParent is Widget parent)
            {
                scope = parent;
                if (scope is Dialog) break;
            }
            var board = (GlobalStaticVars.gSexyAppBase as ThunderballApp)?.mBoard;
            // Gameplay controls have no selection cue. Their activation sounds are separate.
            // Nor does the title screen's Press Start.
            if (scope is Board || scope is ReplayDialog || scope is LoadingScreen ||
                (board != null && (widget == board.mMenuButton || widget == board.mFireButton))) return;
            var top = MenuNav.GetTopDialog(GlobalStaticVars.gSexyAppBase);
            // The shared pack picker attaches its buttons beside the dialog. Its game buttons have no
            // selection cue; More Adventures and Back do.
            if (top is GameSelectDialog picker)
            {
                if (widget == picker.mPeggleButton || widget == picker.mNightsButton
                    || widget == picker.mExtremeButton || widget == picker.mWoWButton) return;
                if (widget == picker.mMoreButton || widget == picker.mYesButton) scope = picker;
            }
            // A dialog's Yes/No (OK/Cancel) sit beside it: Dialog adds them to the widget manager. They're its own.
            if (top is Dialog owner && (widget == owner.mYesButton || widget == owner.mNoButton)) scope = owner;
            if (top is EndLevelDialog results && widget == results.mExtraButton) scope = results;
            if (top != null && top != scope) return;
            if (scope is ThunderDialog dialog && dialog.IsScrolling()) return;
            bool newScope = scope != sScope;
            if (newScope) { sScope = scope; sSelected = null; }
            if (sSelected == widget && !pointerEnter) return;
            sSelected = widget;
            // Port: rows going by under the cursor while the list scrolls or is dragged aren't selections.
            if (widget is ConsoleLevelRow aListRow && aListRow.mList != null && aListRow.mList.IsMoving) return;
            if (newScope && !pointerEnter) return;
            if (scope is PortOptionsDialog settings && widget != settings.mPageButton && widget != settings.mDoneButton) return;
            int row = 0;
            IEnumerable<Widget> siblings = scope is GameSelectDialog pack
                ? new Widget[]{pack.mPeggleButton, pack.mNightsButton, pack.mExtremeButton, pack.mWoWButton, pack.mMoreButton, pack.mYesButton}
                : widget.mParent.mWidgets;
            foreach (Widget sibling in siblings)
                if (sibling != null && sibling != widget && sibling.mVisible && (sibling is ButtonWidget || sibling is Checkbox || sibling is Slider)
                    && (sibling.mY < widget.mY || (sibling.mY == widget.mY && sibling.mX < widget.mX))) row++;
            // LevelScreen constructors 0x367d40/0x368ab8: every level row uses
            // SOUND_TYPING at +5 semitones, independently of the menu pitch ladder. The PS3's SOUND_TYPING is
            // typing2 (typing is SOUND_STORY_TYPING), a much louder take than the PC's: level_select.ogg is the PS3's.
            if (widget is ConsoleLevelRow) Play("level_select", 5);
            // The PS3's results buttons come from the dialog-button factory (0x2a2948), whose cue is SOUND_TONELO at
            // id * 2 + 5 semitones (XBLA's 0x82215130 the same): the dialog's own buttons (ids 1000, 1001) ask for
            // about +2005, which XACT clamps to +2400 cents (0x82759a28: octaves past +-2 are held there), a high
            // tone heard nowhere else; its id-0 button plays the plain +5. Port (user, 2026-12-10): every results
            // button plays it. endlevel_select is tonelo two octaves up.
            else if (scope is EndLevelDialog) Play("endlevel_select");
            else Play(mainMenu ? "mouseoverv1" : "tonelo", pitch ?? (mainMenu ? row * 2 : 5 + row * 2));
        }

#endif

        internal static void Play(string name, double pitch = 0)
        {
            var app = GlobalStaticVars.gSexyAppBase;
            // MonoGame limits an instance to one octave. The options' native +13..+17
            // semitone rows use an octave-raised copy plus the remaining pitch.
            bool raised = name == "tonelo" && pitch > 12;
            if (raised) { name = "tonelo_up12"; pitch -= 12; }
            if (!sSounds.TryGetValue(name, out int id))
            {
                id = app.mSoundManager.GetFreeSoundId();
                if (id < 0 || !app.mSoundManager.LoadSound((uint)id, "sounds/" + name + (raised ? ".wav" : ".ogg"))) return;
                if (name == "mouseoverv1") app.mSoundManager.SetBaseVolume((uint)id, 0.3);
                sSounds[name] = id;
            }
            var instance = app.mSoundManager.GetSoundInstance((uint)id);
            if (instance == null) return;
            if (name == "mouseoverv1") instance.SetVolume(0.3);
            instance.AdjustPitch(pitch);
            instance.Play(false, true);
        }
    }
}
