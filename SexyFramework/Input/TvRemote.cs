using System;
using System.Collections.Generic;

namespace Sexy
{
    /// <summary>
    /// Port addition (Android TV / Google TV): the remote's arrows, OK, CH+ and CH-, which the platform posts (Android's
    /// activity) instead of passing them on as keys. Back stays the system back button; Menu is the TV's. The remote is
    /// laid out as a pad: OK the bottom face button, Back the right one, CH+ the left (Square/X) and CH- the top
    /// (Triangle/Y). In menus the arrows move the selection (MenuNav.UpdateTv); in play the game takes it
    /// (SexyAppBase.TvRemoteUpdate): left/right aim, up/down fine-aim, OK shoots, CH+ held fast-forwards and CH- opens
    /// the instant replay.
    /// </summary>
    public static class TvRemote
    {
        public enum Key
        {
            Up,
            Down,
            Left,
            Right,
            Ok,
            /// <summary>CH+: the pad's Square/X (fast-forward; the level select's Random).</summary>
            ChUp,
            /// <summary>CH-: the pad's Triangle/Y (instant replay; the main menu's change player).</summary>
            ChDown,
            Count
        }

        private static readonly object sLock = new object();

        private static readonly Queue<(Key, bool, bool)> sEvents = new Queue<(Key, bool, bool)>();

        /// <summary>The key is down (its last event was a down).</summary>
        private static readonly bool[] sDown = new bool[(int)Key.Count];

        /// <summary>The time (Environment.TickCount64) of the key's last down or repeat.</summary>
        private static readonly long[] sLastDown = new long[(int)Key.Count];

        /// <summary>
        /// A key counts as held this long after its last down or repeat, even when let go: many remotes (HDMI-CEC
        /// above all) send a press as a down and an up together, and a held key as a run of such presses.
        /// </summary>
        private const long HOLD_MS = 150;

        /// <summary>
        /// From any thread: a remote key went down (theRepeat: a key held, repeating) or up. Repeats only keep it
        /// held; a down while it's held isn't a new press.
        /// </summary>
        public static void Post(Key theKey, bool theDown, bool theRepeat = false)
        {
            lock (sLock)
            {
                sEvents.Enqueue((theKey, theDown, theRepeat));
            }
        }

        public static bool IsHeld(Key theKey)
        {
            return sDown[(int)theKey] || Environment.TickCount64 - sLastDown[(int)theKey] < HOLD_MS;
        }

        public static bool AnyHeld()
        {
            for (int i = 0; i < (int)Key.Count; i++)
            {
                if (IsHeld((Key)i))
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>A key was held last update: one more update goes to the game, to let go of it.</summary>
        private static bool sWasHeld;

        /// <summary>Bit (1 &lt;&lt; Key) of a key pressed this update.</summary>
        public static bool WasPressed(int thePressed, Key theKey)
        {
            return (thePressed & (1 << (int)theKey)) != 0;
        }

        /// <summary>Once an update (Main): applies what came, then gives it to the game or the menus.</summary>
        public static void Update(SexyAppBase theApp)
        {
            int aPressed = 0;
            bool anyEvent = false;
            lock (sLock)
            {
                while (sEvents.Count > 0)
                {
                    (Key aKey, bool aDown, bool aRepeat) = sEvents.Dequeue();
                    anyEvent = true;
                    int k = (int)aKey;
                    if (aDown)
                    {
                        if (!aRepeat && !IsHeld(aKey))
                        {
                            aPressed |= 1 << k;
                        }
                        sLastDown[k] = Environment.TickCount64;
                    }
                    sDown[k] = aDown;
                }
            }
            if (anyEvent)
            {
                MenuNav.TvUsed();
            }
            bool aHeld = AnyHeld();
            if (!anyEvent && !aHeld && !sWasHeld)
            {
                return;
            }
            sWasHeld = aHeld;
            if (theApp.TvRemoteUpdate(aPressed))
            {
                MenuNav.TvTaken();
            }
            else
            {
                MenuNav.UpdateTv(theApp, aPressed);
            }
        }
    }
}
