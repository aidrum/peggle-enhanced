using System;
using System.Reflection;
using System.Runtime.InteropServices;
using Microsoft.Xna.Framework;

namespace Sexy
{
    /// <summary>
    /// Port addition (HD edition, desktop window): keeps the window's client area at the game's 4:3, so it
    /// never shows letterbox bars. Full screen and a maximized window still take any size and letterbox.
    /// <list type="bullet">
    /// <item>Windows: the window's WM_SIZING is hooked, so the frame keeps 4:3 while it is dragged.</item>
    /// <item>Elsewhere (and after a Windows resize the hook doesn't see, such as Aero Snap): once the size has
    /// settled, the window is resized to 4:3 through SDL, which leaves it where it is.</item>
    /// </list>
    /// Does nothing when SDL can't be reached (another backend, e.g. the web).
    /// Windows also: while the window is dragged or resized, Windows runs its own modal loop and MonoGame doesn't
    /// tick; when the game must keep running (SexyAppBase.sKeepRunningInBackground: an online match or lobby), a
    /// timer in that loop calls sModalTick so the game goes on updating (the picture catches up afterwards).
    /// Console edition (Init with theMinimumOnly): 4:3 is only the narrowest the window may be (the console screen
    /// crops to its 4:3 middle at most); any wider shape is left alone.
    /// </summary>
    internal static unsafe class WindowAspectLock
    {
        private const int ASPECT_W = 4;

        private const int ASPECT_H = 3;

        /// <summary>How long the size must stay unchanged before it is snapped to 4:3.</summary>
        private const double SETTLE_SECONDS = 0.35;

        private const uint SDL_WINDOW_FULLSCREEN = 0x00000001;

        private const uint SDL_WINDOW_MAXIMIZED = 0x00000080;

        private const uint SDL_WINDOW_MINIMIZED = 0x00000040;

        private static bool sEnabled;

        /// <summary>Only keep the window from getting narrower than 4:3 (Console), rather than holding it at 4:3.</summary>
        private static bool sMinimumOnly;

        private static IntPtr sSdlWindow;

        private static delegate* unmanaged[Cdecl]<IntPtr, uint> sGetWindowFlags;

        private static delegate* unmanaged[Cdecl]<IntPtr, int, int, void> sSetWindowSize;

        private static Point sLastSize;

        private static double sStableSeconds;

        public static void Init(Game theGame, bool theMinimumOnly = false)
        {
            sMinimumOnly = theMinimumOnly;
            if (Main.IsMobile || OperatingSystem.IsBrowser())
            {
                return;
            }
            try
            {
                if (!LoadSdl(out IntPtr aLib))
                {
                    return;
                }
                sSdlWindow = theGame.Window.Handle;
                if (sSdlWindow == IntPtr.Zero)
                {
                    return;
                }
                sGetWindowFlags = (delegate* unmanaged[Cdecl]<IntPtr, uint>)NativeLibrary.GetExport(aLib, "SDL_GetWindowFlags");
                sSetWindowSize = (delegate* unmanaged[Cdecl]<IntPtr, int, int, void>)NativeLibrary.GetExport(aLib, "SDL_SetWindowSize");
                sEnabled = true;
                if (OperatingSystem.IsWindows())
                {
                    HookWindowsSizing(aLib);
                }
            }
            catch (Exception)
            {
                sEnabled = false;
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct SdlRect
        {
            public int x, y, w, h;
        }

        /// <summary>
        /// Port addition (borderless full screen): the bounds of the display the window is on, in desktop
        /// coordinates; false when SDL can't be reached.
        /// </summary>
        public static bool TryGetDisplayBounds(IntPtr theWindow, out Rectangle theBounds)
        {
            theBounds = Rectangle.Empty;
            try
            {
                if (theWindow == IntPtr.Zero || !LoadSdl(out IntPtr aLib))
                {
                    return false;
                }
                var aIndexOf = (delegate* unmanaged[Cdecl]<IntPtr, int>)NativeLibrary.GetExport(aLib, "SDL_GetWindowDisplayIndex");
                var aBoundsOf = (delegate* unmanaged[Cdecl]<int, SdlRect*, int>)NativeLibrary.GetExport(aLib, "SDL_GetDisplayBounds");
                int aIndex = aIndexOf(theWindow);
                if (aIndex < 0)
                {
                    return false;
                }
                SdlRect aRect;
                if (aBoundsOf(aIndex, &aRect) != 0 || aRect.w <= 0 || aRect.h <= 0)
                {
                    return false;
                }
                theBounds = new Rectangle(aRect.x, aRect.y, aRect.w, aRect.h);
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>
        /// Port addition (borderless full screen): un-maximizes the window (theRestore) or maximizes it again;
        /// returns whether it was maximized before.
        /// </summary>
        public static bool SetMaximized(IntPtr theWindow, bool theMaximize)
        {
            try
            {
                if (theWindow == IntPtr.Zero || !LoadSdl(out IntPtr aLib))
                {
                    return false;
                }
                var aFlagsOf = (delegate* unmanaged[Cdecl]<IntPtr, uint>)NativeLibrary.GetExport(aLib, "SDL_GetWindowFlags");
                bool aWas = (aFlagsOf(theWindow) & SDL_WINDOW_MAXIMIZED) != 0;
                if (theMaximize && !aWas)
                {
                    ((delegate* unmanaged[Cdecl]<IntPtr, void>)NativeLibrary.GetExport(aLib, "SDL_MaximizeWindow"))(theWindow);
                }
                else if (!theMaximize && aWas)
                {
                    ((delegate* unmanaged[Cdecl]<IntPtr, void>)NativeLibrary.GetExport(aLib, "SDL_RestoreWindow"))(theWindow);
                }
                return aWas;
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>The SDL library MonoGame DesktopGL already loaded, by the names it ships under.</summary>
        private static bool LoadSdl(out IntPtr theLib)
        {
            string aName = OperatingSystem.IsWindows() ? "SDL2.dll"
                : OperatingSystem.IsMacOS() ? "libSDL2-2.0.0.dylib"
                : "libSDL2-2.0.so.0";
            Assembly aMonoGame = typeof(Game).Assembly;
            return NativeLibrary.TryLoad(aName, aMonoGame, null, out theLib)
                || NativeLibrary.TryLoad(aName, out theLib);
        }

        /// <summary>Called every frame: snaps a resized window to 4:3 once its size has settled.</summary>
        public static void Update(Game theGame, GameTime theTime)
        {
            if (!sEnabled)
            {
                return;
            }
            try
            {
                Rectangle aBounds = theGame.Window.ClientBounds;
                Point aSize = new Point(aBounds.Width, aBounds.Height);
                if (aSize != sLastSize)
                {
                    sLastSize = aSize;
                    sStableSeconds = 0;
                    return;
                }
                if (sStableSeconds >= SETTLE_SECONDS)
                {
                    return;
                }
                sStableSeconds += theTime.ElapsedGameTime.TotalSeconds;
                if (sStableSeconds < SETTLE_SECONDS)
                {
                    return;
                }
                uint aFlags = sGetWindowFlags(sSdlWindow);
                if ((aFlags & (SDL_WINDOW_FULLSCREEN | SDL_WINDOW_MAXIMIZED | SDL_WINDOW_MINIMIZED)) != 0
                    || Main.graphics.IsFullScreen || aSize.X <= 0 || aSize.Y <= 0)
                {
                    return;
                }
                Point aFixed = Fit(aSize.X, aSize.Y);
                if (Math.Abs(aFixed.X - aSize.X) > 1 || Math.Abs(aFixed.Y - aSize.Y) > 1)
                {
                    sSetWindowSize(sSdlWindow, aFixed.X, aFixed.Y);
                }
            }
            catch (Exception)
            {
                sEnabled = false;
            }
        }

        /// <summary>
        /// The 4:3 size closest to w x h in area, so neither side jumps far. With sMinimumOnly a size at least as
        /// wide as 4:3 stays as it is.
        /// </summary>
        private static Point Fit(int w, int h)
        {
            if (sMinimumOnly && (long)w * ASPECT_H >= (long)h * ASPECT_W)
            {
                return new Point(w, h);
            }
            double aUnit = Math.Sqrt((double)w * h / (ASPECT_W * ASPECT_H));
            int aWidth = (int)Math.Round(aUnit * ASPECT_W);
            return new Point(aWidth, (int)Math.Round(aWidth * (double)ASPECT_H / ASPECT_W));
        }

        // ---------------------------------------------------------------- Windows: WM_SIZING

        private const int GWLP_WNDPROC = -4;

        private const uint WM_SIZING = 0x0214;

        private const int WMSZ_LEFT = 1;

        private const int WMSZ_RIGHT = 2;

        private const int WMSZ_TOP = 3;

        private const int WMSZ_TOPLEFT = 4;

        private const int WMSZ_TOPRIGHT = 5;

        private const int WMSZ_BOTTOM = 6;

        private const int WMSZ_BOTTOMLEFT = 7;

        private const int WMSZ_BOTTOMRIGHT = 8;

        private const int SDL_SYSWM_WINDOWS = 1;

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int Left;

            public int Top;

            public int Right;

            public int Bottom;
        }

        private static IntPtr sOldWndProc;

        private const uint WM_TIMER = 0x0113;

        private const uint WM_ENTERSIZEMOVE = 0x0231;

        private const uint WM_EXITSIZEMOVE = 0x0232;

        private static readonly IntPtr MODAL_TIMER = (IntPtr)0x5e47;

        private static bool sInModalLoop;

        /// <summary>Runs the game's updates for the time gone by; called from the drag/resize loop's timer.</summary>
        public static Action sModalTick;

        /// <summary>Called when the drag/resize loop ends after sModalTick ran (the game resets its clock).</summary>
        public static Action sModalEnd;

        [DllImport("user32.dll")]
        private static extern IntPtr SetTimer(IntPtr hWnd, IntPtr nIDEvent, uint uElapse, IntPtr lpTimerFunc);

        [DllImport("user32.dll")]
        private static extern bool KillTimer(IntPtr hWnd, IntPtr uIDEvent);

        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
        private static extern IntPtr SetWindowLongPtr(IntPtr hWnd, int nIndex, IntPtr dwNewLong);

        [DllImport("user32.dll", EntryPoint = "CallWindowProcW")]
        private static extern IntPtr CallWindowProc(IntPtr lpPrevWndFunc, IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

        [DllImport("user32.dll")]
        private static extern bool GetClientRect(IntPtr hWnd, out RECT lpRect);

        /// <summary>Finds the window's HWND through SDL_GetWindowWMInfo and puts OnWndProc in front of SDL's.</summary>
        private static void HookWindowsSizing(IntPtr theLib)
        {
            var aGetVersion = (delegate* unmanaged[Cdecl]<byte*, void>)NativeLibrary.GetExport(theLib, "SDL_GetVersion");
            var aGetWMInfo = (delegate* unmanaged[Cdecl]<IntPtr, byte*, int>)NativeLibrary.GetExport(theLib, "SDL_GetWindowWMInfo");
            // SDL_SysWMinfo: SDL_version (3 bytes), subsystem (int, at 4), then the union (8-aligned): win.window first.
            byte* anInfo = stackalloc byte[256];
            new Span<byte>(anInfo, 256).Clear();
            aGetVersion(anInfo);
            if (aGetWMInfo(sSdlWindow, anInfo) == 0 || *(int*)(anInfo + 4) != SDL_SYSWM_WINDOWS)
            {
                return;
            }
            IntPtr aHwnd = *(IntPtr*)(anInfo + 8);
            if (aHwnd == IntPtr.Zero)
            {
                return;
            }
            delegate* unmanaged<IntPtr, uint, IntPtr, IntPtr, IntPtr> aProc = &OnWndProc;
            sOldWndProc = SetWindowLongPtr(aHwnd, GWLP_WNDPROC, (IntPtr)aProc);
        }

        [UnmanagedCallersOnly]
        private static IntPtr OnWndProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
        {
            if (msg == WM_ENTERSIZEMOVE && SexyAppBase.sKeepRunningInBackground && sModalTick != null)
            {
                sInModalLoop = true;
                SetTimer(hWnd, MODAL_TIMER, 10, IntPtr.Zero);
            }
            else if (msg == WM_TIMER && wParam == MODAL_TIMER)
            {
                if (sInModalLoop)
                {
                    try
                    {
                        sModalTick();
                    }
                    catch (Exception e)
                    {
                        Debug.Log(DebugType.Error, "Modal tick: " + e);
                    }
                }
                return IntPtr.Zero;
            }
            else if (msg == WM_EXITSIZEMOVE && sInModalLoop)
            {
                sInModalLoop = false;
                KillTimer(hWnd, MODAL_TIMER);
                try
                {
                    sModalEnd?.Invoke();
                }
                catch (Exception)
                {
                }
            }
            IntPtr aResult = CallWindowProc(sOldWndProc, hWnd, msg, wParam, lParam);
            if (msg == WM_SIZING && lParam != IntPtr.Zero)
            {
                try
                {
                    KeepAspect(hWnd, (int)wParam, (RECT*)lParam);
                    return (IntPtr)1;
                }
                catch (Exception)
                {
                }
            }
            return aResult;
        }

        /// <summary>Adjusts the dragged window rect so its client area is 4:3, moving the edge being dragged.</summary>
        private static void KeepAspect(IntPtr hWnd, int theEdge, RECT* theRect)
        {
            if (!GetWindowRect(hWnd, out RECT aWindow) || !GetClientRect(hWnd, out RECT aClient))
            {
                return;
            }
            // The frame (borders, title bar) around the client area.
            int aFrameW = (aWindow.Right - aWindow.Left) - (aClient.Right - aClient.Left);
            int aFrameH = (aWindow.Bottom - aWindow.Top) - (aClient.Bottom - aClient.Top);
            int aClientW = Math.Max(1, theRect->Right - theRect->Left - aFrameW);
            int aClientH = Math.Max(1, theRect->Bottom - theRect->Top - aFrameH);
            if (sMinimumOnly)
            {
                // Only a shape narrower than 4:3 is corrected: dragging a side, the bottom comes up to meet it;
                // dragging the top, the bottom or a corner, the width goes out to the height's 4:3.
                if ((long)aClientW * ASPECT_H >= (long)aClientH * ASPECT_W)
                {
                    return;
                }
                if (theEdge == WMSZ_LEFT || theEdge == WMSZ_RIGHT)
                {
                    theRect->Bottom = theRect->Top + aFrameH + aClientW * ASPECT_H / ASPECT_W;
                }
                else
                {
                    int aW = (aClientH * ASPECT_W + ASPECT_H - 1) / ASPECT_H;
                    if (theEdge == WMSZ_TOPLEFT || theEdge == WMSZ_BOTTOMLEFT)
                    {
                        theRect->Left = theRect->Right - aFrameW - aW;
                    }
                    else
                    {
                        theRect->Right = theRect->Left + aFrameW + aW;
                    }
                }
                return;
            }
            switch (theEdge)
            {
                case WMSZ_LEFT:
                case WMSZ_RIGHT:
                    // Width leads; the bottom follows.
                    theRect->Bottom = theRect->Top + aFrameH + aClientW * ASPECT_H / ASPECT_W;
                    break;
                case WMSZ_TOP:
                case WMSZ_BOTTOM:
                    // Height leads; the right edge follows.
                    theRect->Right = theRect->Left + aFrameW + aClientH * ASPECT_W / ASPECT_H;
                    break;
                default:
                {
                    // A corner: the side that moved more leads, and the dragged corner's edges move.
                    int aW = aClientW;
                    int aH = aClientH;
                    if ((long)aW * ASPECT_H >= (long)aH * ASPECT_W)
                    {
                        aH = aW * ASPECT_H / ASPECT_W;
                    }
                    else
                    {
                        aW = aH * ASPECT_W / ASPECT_H;
                    }
                    if (theEdge == WMSZ_TOPLEFT || theEdge == WMSZ_BOTTOMLEFT)
                    {
                        theRect->Left = theRect->Right - aFrameW - aW;
                    }
                    else
                    {
                        theRect->Right = theRect->Left + aFrameW + aW;
                    }
                    if (theEdge == WMSZ_TOPLEFT || theEdge == WMSZ_TOPRIGHT)
                    {
                        theRect->Top = theRect->Bottom - aFrameH - aH;
                    }
                    else
                    {
                        theRect->Bottom = theRect->Top + aFrameH + aH;
                    }
                    break;
                }
            }
        }
    }
}
