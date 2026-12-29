using System;
using System.Runtime.InteropServices;

namespace Sexy
{
    /// <summary>
    /// Port addition: what MonoGame's GamePad doesn't reach on a DualShock 4 / DualSense: the touchpad and the light bar.
    /// Desktop builds (DesktopGL: Windows, Linux, macOS) ask SDL2 for them, the library MonoGame already runs on, through
    /// its game-controller API (SDL 2.0.14+). A platform without SDL can give its own (PlatformTouchpad,
    /// PlatformLightBar: Android's activity); elsewhere (iOS, the web) both do nothing.
    /// The pad used is the one playing (PadPlayers.LastActive), else the first SDL has with a touchpad or a light bar; the others are white.
    /// The light bar is white; a peg hit lights it the peg's colour at once, fading back to white after a moment (as
    /// Peggle 2); Extreme Fever runs a quick rainbow until the level ends; the Ball-o-tron's free ball flickers its
    /// tier's colour over all that, with no fades (UpdateLightBar, each frame).
    /// </summary>
    public static class PadExtras
    {
        public delegate bool TouchpadReader(out bool theDown, out float theX, out bool theClick);

        /// <summary>The platform's touchpad (as GetTouchpad), in place of SDL's; null to use SDL.</summary>
        public static TouchpadReader PlatformTouchpad;

        /// <summary>The platform's light bar (a 0xRRGGBB colour), in place of SDL's; null to use SDL.</summary>
        public static Action<int> PlatformLightBar;

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int IntFn();

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int IndexFn(int theIndex);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate IntPtr OpenFn(int theIndex);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int PadFn(IntPtr thePad);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate void CloseFn(IntPtr thePad);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int FingerFn(IntPtr thePad, int theTouchpad, int theFinger, out byte theState, out float theX, out float theY, out float thePressure);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int LedFn(IntPtr thePad, byte theRed, byte theGreen, byte theBlue);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate byte ButtonFn(IntPtr thePad, int theButton);

        /// <summary>SDL_CONTROLLER_BUTTON_TOUCHPAD: the touchpad pressed in.</summary>
        private const int SDL_BUTTON_TOUCHPAD = 20;

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int HintFn([MarshalAs(UnmanagedType.LPUTF8Str)] string theName, [MarshalAs(UnmanagedType.LPUTF8Str)] string theValue);

        private static bool sLoaded;

        private static bool sAvailable;

        private static IntFn sNumJoysticks;

        private static IndexFn sIsGameController;

        private static OpenFn sOpen;

        private static PadFn sGetAttached;

        private static CloseFn sClose;

        private static PadFn sNumTouchpads;

        private static FingerFn sGetFinger;

        private static PadFn sHasLed;

        private static LedFn sSetLed;

        private static HintFn sSetHint;

        private static ButtonFn sGetButton;

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate IntPtr NameForIndexFn(int theIndex);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate ushort DeviceIdFn(int theIndex);

        private static NameForIndexFn sNameForIndex;

        private static DeviceIdFn sDeviceVendor;

        private static DeviceIdFn sDeviceProduct;

        private static IntPtr sPad;

        /// <summary>The pad playing, when it has a light bar or touchpad (GetPad); else IntPtr.Zero and sPad is used.</summary>
        private static IntPtr sActive;

        /// <summary>Updates until the next look for a pad, while there's none.</summary>
        private static int sRescan;

        /// <summary>The colour last asked for, set again on a pad that comes (or comes back).</summary>
        private static int sLight = -1;

        private static bool sLightSent;

        private static T Get<T>(IntPtr theLib, string theName) where T : Delegate
        {
            return NativeLibrary.TryGetExport(theLib, theName, out IntPtr aFn) ? Marshal.GetDelegateForFunctionPointer<T>(aFn) : null;
        }

        private static void Load()
        {
            if (sLoaded)
            {
                return;
            }
            sLoaded = true;
            try
            {
                if (OperatingSystem.IsBrowser() || OperatingSystem.IsAndroid() || OperatingSystem.IsIOS()
                    || !(OperatingSystem.IsWindows() || OperatingSystem.IsLinux() || OperatingSystem.IsMacOS()))
                {
                    return;
                }
                string[] aNames = OperatingSystem.IsWindows() ? new[] { "SDL2.dll", "SDL2" }
                    : OperatingSystem.IsMacOS() ? new[] { "libSDL2.dylib", "libSDL2-2.0.0.dylib", "SDL2" }
                    : new[] { "libSDL2-2.0.so.0", "libSDL2-2.0.so", "libSDL2.so", "SDL2" };
                IntPtr aLib = IntPtr.Zero;
                foreach (string aName in aNames)
                {
                    if (NativeLibrary.TryLoad(aName, typeof(PadExtras).Assembly, null, out aLib) || NativeLibrary.TryLoad(aName, out aLib))
                    {
                        break;
                    }
                }
                if (aLib == IntPtr.Zero)
                {
                    return;
                }
                sSetHint = Get<HintFn>(aLib, "SDL_SetHint");
                sNumJoysticks = Get<IntFn>(aLib, "SDL_NumJoysticks");
                sIsGameController = Get<IndexFn>(aLib, "SDL_IsGameController");
                sOpen = Get<OpenFn>(aLib, "SDL_GameControllerOpen");
                sGetAttached = Get<PadFn>(aLib, "SDL_GameControllerGetAttached");
                sClose = Get<CloseFn>(aLib, "SDL_GameControllerClose");
                sNumTouchpads = Get<PadFn>(aLib, "SDL_GameControllerGetNumTouchpads");
                sGetFinger = Get<FingerFn>(aLib, "SDL_GameControllerGetTouchpadFinger");
                sHasLed = Get<PadFn>(aLib, "SDL_GameControllerHasLED");
                sSetLed = Get<LedFn>(aLib, "SDL_GameControllerSetLED");
                sGetButton = Get<ButtonFn>(aLib, "SDL_GameControllerGetButton");
                sNameForIndex = Get<NameForIndexFn>(aLib, "SDL_GameControllerNameForIndex");
                sDeviceVendor = Get<DeviceIdFn>(aLib, "SDL_JoystickGetDeviceVendor");
                sDeviceProduct = Get<DeviceIdFn>(aLib, "SDL_JoystickGetDeviceProduct");
                sAvailable = sNumJoysticks != null && sIsGameController != null && sOpen != null && sGetAttached != null
                    && sClose != null && sNumTouchpads != null && sGetFinger != null && sHasLed != null && sSetLed != null;
            }
            catch (Exception)
            {
                sAvailable = false;
            }
        }

        /// <summary>
        /// Before SDL starts its controllers (Main's static constructor, ahead of MonoGame's Game): a PS4 pad on Bluetooth
        /// only sends its touchpad and takes light bar colours in its enhanced reports, which these turn on (PS5 too).
        /// </summary>
        public static void SetEarlyHints()
        {
            Load();
            if (sSetHint == null)
            {
                return;
            }
            try
            {
                sSetHint("SDL_JOYSTICK_HIDAPI_PS4_RUMBLE", "1");
                sSetHint("SDL_JOYSTICK_HIDAPI_PS5_RUMBLE", "1");
                // Nintendo pads by position, as every other pad: the bottom button (B) is A to the game, the right one
                // (A) is B. Their glyphs follow (PadStyle).
                sSetHint("SDL_GAMECONTROLLER_USE_BUTTON_LABELS", "0");
                // DualShock 3 through SDL's own driver (Linux, macOS; Windows with a HID driver such as DsHidMini).
                sSetHint("SDL_JOYSTICK_HIDAPI_PS3", "1");
                // A pair of Joy-Cons is one pad.
                sSetHint("SDL_JOYSTICK_HIDAPI_COMBINE_JOY_CONS", "1");
                // Full screen stays up when another window takes focus (SDL minimizes it by default).
                sSetHint("SDL_VIDEO_MINIMIZE_ON_FOCUS_LOSS", "0");
            }
            catch (Exception)
            {
            }
        }

        /// <summary>A two-pad duel's shooter's pad (the game's pad index), whose pad lights and reads; -1 none.</summary>
        private static int sSplit = -1;

        /// <summary>The waiting player's pad in a two-pad duel (lit plain white); -1 none.</summary>
        private static int sSplitOther = -1;

        /// <summary>The game controllers in SDL's order (MonoGame's PlayerIndex order), for sSplit and WakeOtherPads.</summary>
        private static readonly IntPtr[] sSplitPads = new IntPtr[8];

        /// <summary>How many of sSplitPads are open.</summary>
        private static int sSplitFound;

        private static int sSplitRescan;

        private static bool sOtherWhite;

        /// <summary>
        /// Port addition: in a duel with a pad each, the light bar effects and the touchpad are thePad's (the
        /// shooter's, a game pad index), theOther's light bar white; -1 goes back to the one pad.
        /// </summary>
        public static void SetSplitPad(int thePad, int theOther)
        {
            if (thePad < 0)
            {
                theOther = -1;
            }
            if (thePad == sSplit && theOther == sSplitOther)
            {
                return;
            }
            sSplit = thePad;
            sSplitOther = theOther;
            sSplitRescan = 0;
            sLightSent = false;
            sOtherWhite = false;
            Array.Clear(sWoke);
            if (sLight >= 0 && PlatformLightBar == null)
            {
                SendLight(sLight);
            }
        }

        /// <summary>The game controllers SDL has now.</summary>
        private static int CountGameControllers()
        {
            int aCount = 0;
            int aJoysticks = sNumJoysticks();
            for (int i = 0; i < aJoysticks; i++)
            {
                if (sIsGameController(i) != 0)
                {
                    aCount++;
                }
            }
            return aCount;
        }

        /// <summary>The game's pad thePad (an index) through SDL, opened; IntPtr.Zero when there's none.</summary>
        private static IntPtr GetSplitPad(int thePad)
        {
            // Looked for again once a second when the pads SDL has aren't the ones open (one came or went).
            if (--sSplitRescan <= 0)
            {
                sSplitRescan = 60;
                bool aStale = false;
                for (int i = 0; i < sSplitFound; i++)
                {
                    aStale |= sSplitPads[i] == IntPtr.Zero || sGetAttached(sSplitPads[i]) == 0;
                }
                int aControllers = CountGameControllers();
                if (aStale || (sSplitFound < sSplitPads.Length ? aControllers != sSplitFound : aControllers < sSplitFound))
                {
                    for (int i = 0; i < sSplitPads.Length; i++)
                    {
                        if (sSplitPads[i] != IntPtr.Zero)
                        {
                            sClose(sSplitPads[i]);
                            sSplitPads[i] = IntPtr.Zero;
                        }
                    }
                    sSplitFound = 0;
                    int aCount = sNumJoysticks();
                    for (int i = 0; i < aCount && sSplitFound < sSplitPads.Length; i++)
                    {
                        if (sIsGameController(i) == 0)
                        {
                            continue;
                        }
                        IntPtr aPad = sOpen(i);
                        if (aPad != IntPtr.Zero)
                        {
                            sSplitPads[sSplitFound++] = aPad;
                        }
                    }
                    sLightSent = false;
                    sOtherWhite = false;
                    Array.Clear(sWoke);
                }
            }
            // The waiting player's pad: plain white, once (again after the shooter changes or the pads are looked for).
            IntPtr anOther = sSplit >= 0 && sSplitOther >= 0 && sSplitOther < sSplitFound ? sSplitPads[sSplitOther] : IntPtr.Zero;
            if (!sOtherWhite && anOther != IntPtr.Zero)
            {
                sOtherWhite = true;
                if (sHasLed(anOther) != 0)
                {
                    SetLed(anOther, LIGHT_WHITE);
                }
            }
            return thePad >= 0 && thePad < sSplitFound ? sSplitPads[thePad] : IntPtr.Zero;
        }

        /// <summary>The pad with a touchpad or light bar, opened; IntPtr.Zero when there's none.</summary>
        private static IntPtr GetPad()
        {
            Load();
            if (!sAvailable)
            {
                return IntPtr.Zero;
            }
            if (sSplit >= 0)
            {
                return GetSplitPad(sSplit);
            }
            // The pad playing (the last used: any pad plays, and that can change mid-level) takes the effects and its
            // touchpad reads; the others are white (WakeOtherPads). Not one with a light or touchpad: the first that has.
            IntPtr anActive = GetSplitPad(PadPlayers.LastActive);
            if (anActive != IntPtr.Zero && (sNumTouchpads(anActive) > 0 || sHasLed(anActive) != 0))
            {
                if (anActive != sActive)
                {
                    sActive = anActive;
                    sLightSent = false;
                    Array.Clear(sWoke);
                }
                if (!sLightSent && sLight >= 0)
                {
                    sLightSent = true;
                    SetLed(sActive, sLight);
                }
                return sActive;
            }
            if (sActive != IntPtr.Zero)
            {
                sActive = IntPtr.Zero;
                sLightSent = false;
                Array.Clear(sWoke);
            }
            if (sPad != IntPtr.Zero && sGetAttached(sPad) == 0)
            {
                sClose(sPad);
                sPad = IntPtr.Zero;
                sLightSent = false;
            }
            if (sPad == IntPtr.Zero)
            {
                if (--sRescan > 0)
                {
                    return IntPtr.Zero;
                }
                sRescan = 60;
                int aCount = sNumJoysticks();
                for (int i = 0; i < aCount && sPad == IntPtr.Zero; i++)
                {
                    if (sIsGameController(i) == 0)
                    {
                        continue;
                    }
                    IntPtr aPad = sOpen(i);
                    if (aPad == IntPtr.Zero)
                    {
                        continue;
                    }
                    if (sNumTouchpads(aPad) > 0 || sHasLed(aPad) != 0)
                    {
                        sPad = aPad;
                    }
                    else
                    {
                        sClose(aPad);
                    }
                }
            }
            if (sPad != IntPtr.Zero && !sLightSent && sLight >= 0)
            {
                sLightSent = true;
                SetLed(sPad, sLight);
            }
            return sPad;
        }

        // ---------------------------------------------------------------- brightness

        /// <summary>
        /// Port addition: the Lightbar Brightness option, 0 to 1: every colour sent is scaled by it (the pad shows
        /// its raw colour at full strength, brighter than a PS4/PS5's own default). Set by the app from its save.
        /// </summary>
        public static float Brightness { get; private set; } = DEFAULT_BRIGHTNESS;

        /// <summary>The default: about a PS4's Medium light bar, not the raw full colour.</summary>
        public const float DEFAULT_BRIGHTNESS = 0.4f;

        /// <summary>The lowest the option goes: a dim but still lit bar.</summary>
        private const float MIN_BRIGHTNESS = 0.05f;

        /// <summary>Sets the brightness (0..1, the slider's value) and sends the colour again at once.</summary>
        public static void SetBrightness(float theBrightness)
        {
            float aValue = Math.Clamp(theBrightness, 0, 1);
            if (aValue == Brightness)
            {
                return;
            }
            Brightness = aValue;
            sOtherWhite = false;
            Array.Clear(sWoke);
            if (sLight >= 0)
            {
                SendLight(sLight);
            }
        }

        /// <summary>theColor (0xRRGGBB) at the Brightness option.</summary>
        private static int Dim(int theColor)
        {
            float aScale = MIN_BRIGHTNESS + (1 - MIN_BRIGHTNESS) * Brightness;
            int r = (int)Math.Round((theColor >> 16 & 0xff) * aScale);
            int g = (int)Math.Round((theColor >> 8 & 0xff) * aScale);
            int b = (int)Math.Round((theColor & 0xff) * aScale);
            return r << 16 | g << 8 | b;
        }

        private static void SetLed(IntPtr thePad, int theColor)
        {
            int aColor = Dim(theColor);
            sSetLed(thePad, (byte)(aColor >> 16), (byte)(aColor >> 8), (byte)aColor);
        }

        /// <summary>The platform's answer to HasLightBar (Android: a Sony pad with an RGB light); null to ask SDL.</summary>
        public static Func<bool> PlatformHasLightBar;

        private static bool sHasLightBar;

        private static int sHasLightBarCheck;

        /// <summary>
        /// Port addition: a pad whose light bar the game sets is connected (a DualShock 4 / DualSense through SDL's
        /// enhanced reports, or Android's lights), for the Lightbar Brightness option. Looked at once a second.
        /// </summary>
        public static bool HasLightBar()
        {
            if (--sHasLightBarCheck > 0)
            {
                return sHasLightBar;
            }
            sHasLightBarCheck = 60;
            if (PlatformLightBar != null)
            {
                sHasLightBar = PlatformHasLightBar != null && PlatformHasLightBar();
                return sHasLightBar;
            }
            sHasLightBar = false;
            try
            {
                IntPtr aPad = GetPad();
                sHasLightBar = aPad != IntPtr.Zero && sHasLed(aPad) != 0;
                for (int i = 0; i < sSplitFound && !sHasLightBar; i++)
                {
                    sHasLightBar = sSplitPads[i] != IntPtr.Zero && sHasLed(sSplitPads[i]) != 0;
                }
            }
            catch (Exception)
            {
                sAvailable = false;
            }
            return sHasLightBar;
        }

        /// <summary>Each other pad's light bar was set white (since the pads were last looked for).</summary>
        private static readonly bool[] sWoke = new bool[8];

        /// <summary>
        /// Port addition: with one pad lit (the one playing, or sPad), every other pad is lit plain white as soon as it's there,
        /// not only once a two-pad duel starts (a PlayStation pad's bar stays its startup colour until a game sets it).
        /// </summary>
        private static void WakeOtherPads()
        {
            if (sSplit >= 0)
            {
                return;
            }
            GetPad();
            for (int i = 0; i < sSplitPads.Length; i++)
            {
                IntPtr aPad = i < sSplitFound ? sSplitPads[i] : IntPtr.Zero;
                if (aPad == IntPtr.Zero)
                {
                    sWoke[i] = false;
                }
                else if (!sWoke[i] && aPad != (sActive != IntPtr.Zero ? sActive : sPad))
                {
                    sWoke[i] = true;
                    if (sHasLed(aPad) != 0)
                    {
                        SetLed(aPad, LIGHT_WHITE);
                    }
                }
            }
        }

        /// <summary>
        /// The touchpad's first finger: theDown while it touches, theX across the pad (0 left .. 1 right), and theClick
        /// while the pad is pressed in. False when there is no touchpad to read.
        /// </summary>
        /// <summary>
        /// Port addition: the USB vendor and product ids of the game controller SDL names theName (MonoGame's
        /// DisplayName for it), 0 when there's none or no SDL.
        /// </summary>
        public static void GetPadIds(string theName, out int theVendor, out int theProduct)
        {
            theVendor = 0;
            theProduct = 0;
            Load();
            if (sNumJoysticks == null || sIsGameController == null || sNameForIndex == null || sDeviceVendor == null
                || sDeviceProduct == null || string.IsNullOrEmpty(theName))
            {
                return;
            }
            try
            {
                int aCount = sNumJoysticks();
                for (int i = 0; i < aCount; i++)
                {
                    if (sIsGameController(i) == 0 || Marshal.PtrToStringUTF8(sNameForIndex(i)) != theName)
                    {
                        continue;
                    }
                    theVendor = sDeviceVendor(i);
                    theProduct = sDeviceProduct(i);
                    return;
                }
            }
            catch (Exception)
            {
            }
        }

        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
        private static extern int CM_Get_Device_ID_List_SizeW(out uint theLength, string theFilter, uint theFlags);

        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
        private static extern int CM_Get_Device_ID_ListW(string theFilter, char[] theBuffer, uint theLength, uint theFlags);

        private const uint CM_GETIDLIST_FILTER_PRESENT = 0x100;

        /// <summary>
        /// Port addition (Windows): a DualShock 3 is plugged in (USB) or paired through BthPS3 (its SIXAXIS service).
        /// DsHidMini's XInput mode shows it to SDL as a generic XInput pad (045e:02ff), with nothing to tell it from
        /// an Xbox one; the device list still has it.
        /// </summary>
        public static bool WindowsDualShock3Present()
        {
            if (!OperatingSystem.IsWindows())
            {
                return false;
            }
            try
            {
                if (CM_Get_Device_ID_List_SizeW(out uint aLength, null, CM_GETIDLIST_FILTER_PRESENT) != 0 || aLength == 0)
                {
                    return false;
                }
                char[] aBuffer = new char[aLength];
                if (CM_Get_Device_ID_ListW(null, aBuffer, aLength, CM_GETIDLIST_FILTER_PRESENT) != 0)
                {
                    return false;
                }
                string anIds = new string(aBuffer).ToUpperInvariant();
                return anIds.Contains("VID_054C&PID_0268")
                    || (anIds.Contains("BTHPS3BUS\\") && anIds.Contains("53F88889-1AAF-4353-A047-556B69EC6DA6"));
            }
            catch (Exception)
            {
                return false;
            }
        }

        public static bool GetTouchpad(out bool theDown, out float theX, out bool theClick)
        {
            theDown = false;
            theX = 0;
            theClick = false;
            if (PlatformTouchpad != null)
            {
                return PlatformTouchpad(out theDown, out theX, out theClick);
            }
            try
            {
                IntPtr aPad = GetPad();
                if (aPad == IntPtr.Zero || sNumTouchpads(aPad) < 1)
                {
                    return false;
                }
                if (sGetFinger(aPad, 0, 0, out byte aState, out float aX, out _, out _) != 0)
                {
                    return false;
                }
                theDown = aState != 0;
                theX = aX;
                theClick = sGetButton != null && sGetButton(aPad, SDL_BUTTON_TOUCHPAD) != 0;
                return true;
            }
            catch (Exception)
            {
                sAvailable = false;
                return false;
            }
        }

        // ---------------------------------------------------------------- the light bar

        private const int LIGHT_WHITE = 0xffffff;

        /// <summary>How long a peg's colour holds before going back to white, in seconds.</summary>
        private const float FLASH_HOLD = 0.35f;

        /// <summary>The fade between colours: the time constant of an exponential ease, in seconds (about 0.1s to settle).</summary>
        private const float FADE_TIME = 0.03f;

        /// <summary>Extreme Fever's rainbow: once round the colours a second.</summary>
        private const float RAINBOW_SPEED = 1.0f;

        /// <summary>The fewest seconds between two colours sent (Android's go through a system service).</summary>
        private const float SEND_INTERVAL = 1.0f / 40;

        private static int sFlashColor;

        private static float sFlashLeft;

        private static bool sRainbow;

        private static float sRainbowHue;

        /// <summary>The colour shown, easing toward the wanted one.</summary>
        private static float sShownR = 255, sShownG = 255, sShownB = 255;

        private static float sSinceSend = SEND_INTERVAL;

        /// <summary>A colour over everything else, shown and dropped with no fade (the Ball-o-tron's flicker); -1 none.</summary>
        private static int sOverride = -1;

        private static bool sOverrideWas;

        private static void Snap(int theColor)
        {
            sShownR = theColor >> 16 & 0xff;
            sShownG = theColor >> 8 & 0xff;
            sShownB = theColor & 0xff;
            sSinceSend = SEND_INTERVAL;
        }

        /// <summary>Port addition: while set, the light bar calls are ignored (a hidden board's update).</summary>
        public static bool sLightBarSuppressed;

        /// <summary>A peg was hit: the light shows theColor (0xRRGGBB) a moment, then goes back to white. Not in a rainbow.</summary>
        public static void FlashLightBar(int theColor)
        {
            if (sLightBarSuppressed) return;
            sFlashColor = theColor & 0xffffff;
            sFlashLeft = FLASH_HOLD;
            // At once (only its way back to white fades).
            if (sOverride < 0 && !sRainbow)
            {
                Snap(sFlashColor);
            }
        }

        /// <summary>A colour over the rest (0xRRGGBB), with no fade in or out; -1 lets go (the Ball-o-tron's flicker).</summary>
        public static void SetLightBarOverride(int theColor)
        {
            if (sLightBarSuppressed) return;
            sOverride = theColor < 0 ? -1 : theColor & 0xffffff;
        }

        /// <summary>Extreme Fever: the rainbow, until ResetLightBar.</summary>
        public static void StartLightBarRainbow()
        {
            if (sLightBarSuppressed) return;
            if (!sRainbow)
            {
                sRainbow = true;
                sRainbowHue = 0;
            }
        }

        /// <summary>Back to white (a new level; leaving the board).</summary>
        public static void ResetLightBar()
        {
            if (sLightBarSuppressed) return;
            sRainbow = false;
            sFlashLeft = 0;
            sOverride = -1;
        }

        /// <summary>Each frame (Main.Update): eases the colour toward the wanted one and sends it when it changes.</summary>
        public static void UpdateLightBar(float theSeconds)
        {
            theSeconds = Math.Clamp(theSeconds, 0, 0.1f);
            int aWanted;
            if (sOverride >= 0)
            {
                aWanted = sOverride;
            }
            else if (sRainbow)
            {
                sRainbowHue = (sRainbowHue + theSeconds * RAINBOW_SPEED) % 1.0f;
                aWanted = HueToRgb(sRainbowHue);
            }
            else if (sFlashLeft > 0)
            {
                aWanted = sFlashColor;
            }
            else
            {
                aWanted = LIGHT_WHITE;
            }
            if (sFlashLeft > 0)
            {
                sFlashLeft -= theSeconds;
            }
            // The override comes and goes with no fade, both ways.
            bool anOverride = sOverride >= 0;
            if (anOverride || sOverrideWas)
            {
                Snap(aWanted);
            }
            sOverrideWas = anOverride;
            float anEase = 1.0f - (float)Math.Exp(-theSeconds / FADE_TIME);
            sShownR += ((aWanted >> 16 & 0xff) - sShownR) * anEase;
            sShownG += ((aWanted >> 8 & 0xff) - sShownG) * anEase;
            sShownB += ((aWanted & 0xff) - sShownB) * anEase;
            int aColor = (int)Math.Round(sShownR) << 16 | (int)Math.Round(sShownG) << 8 | (int)Math.Round(sShownB);
            if (PlatformLightBar == null)
            {
                Load();
                if (sAvailable)
                {
                    try
                    {
                        WakeOtherPads();
                    }
                    catch (Exception)
                    {
                        sAvailable = false;
                    }
                }
            }
            sSinceSend += theSeconds;
            // Sent when it changed, no faster than SEND_INTERVAL (the colour it settles on always gets there).
            if ((aColor != sLight || !sLightSent) && (sSinceSend >= SEND_INTERVAL || aColor == aWanted))
            {
                sSinceSend = 0;
                SendLight(aColor);
            }
        }

        /// <summary>A hue (0..1) at full saturation and brightness, as 0xRRGGBB.</summary>
        private static int HueToRgb(float theHue)
        {
            float h = theHue * 6;
            int i = (int)h % 6;
            float f = h - (int)h;
            int up = (int)(255 * f), down = 255 - up;
            switch (i)
            {
                case 0: return 0xff0000 | up << 8;
                case 1: return down << 16 | 0xff00;
                case 2: return 0xff00 | up;
                case 3: return down << 8 | 0xff;
                case 4: return up << 16 | 0xff;
                default: return 0xff0000 | down;
            }
        }

        /// <summary>Sets the light bar to theColor (0xRRGGBB), now if there's a pad, else when one comes.</summary>
        private static void SendLight(int theColor)
        {
            sLight = theColor & 0xffffff;
            sLightSent = false;
            if (PlatformLightBar != null)
            {
                sLightSent = true;
                PlatformLightBar(Dim(sLight));
                return;
            }
            try
            {
                IntPtr aPad = GetPad();
                if (aPad != IntPtr.Zero && sHasLed(aPad) != 0)
                {
                    SetLed(aPad, sLight);
                    sLightSent = true;
                }
            }
            catch (Exception)
            {
                sAvailable = false;
            }
        }
    }
}
