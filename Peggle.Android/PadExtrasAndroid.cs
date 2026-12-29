using System;
using Android.App;
using Android.Hardware.Input;
using Android.Hardware.Lights;
using Android.OS;
using Android.Views;
using Sexy;

namespace Peggle.Android
{
    /// <summary>
    /// Port addition: the DualShock 4 / DualSense's touchpad and light bar on Android (PadExtras' platform hooks).
    /// Android makes the touchpad a mouse: while a Sony pad with one is connected the game's view takes pointer
    /// capture (API 26), so no cursor shows and the pad's finger comes here instead (SOURCE_TOUCHPAD, absolute; or,
    /// should a device give a relative mouse, its moves added up), for the board's touchpad aim. A real mouse is
    /// captured too while that pad is connected; the touchscreen isn't. The light bar is the pad's RGB light through
    /// LightsManager (API 31); older Androids have no way to set it.
    /// </summary>
    internal sealed class PadExtrasAndroid : Java.Lang.Object, InputManager.IInputDeviceListener, View.IOnCapturedPointerListener
    {
        private const int SONY_VENDOR = 0x054c;

        private readonly Activity mActivity;

        private readonly View mView;

        private readonly InputManager mInputManager;

        private readonly object mLock = new object();

        /// <summary>The finger: on the pad, and where across it (0..1).</summary>
        private bool mDown;

        private float mX;

        /// <summary>The touchpad pressed in (its primary button, on the captured events).</summary>
        private bool mClick;

        /// <summary>A relative mouse's "finger": down while it moves, up a little after it stops.</summary>
        private long mRelativeUntil;

        private bool mWantCapture;

        private int mLight = -1;

        private LightsManager.LightsSession mLightSession;

        private int mLightDevice = -1;

        public PadExtrasAndroid(Activity theActivity, View theView)
        {
            mActivity = theActivity;
            mView = theView;
            mInputManager = (InputManager)theActivity.GetSystemService(global::Android.Content.Context.InputService);
            mInputManager?.RegisterInputDeviceListener(this, null);
            if (OperatingSystem.IsAndroidVersionAtLeast(26))
            {
                mView.SetOnCapturedPointerListener(this);
            }
            PadExtras.PlatformTouchpad = ReadTouchpad;
            PadExtras.PlatformLightBar = SetLight;
            PadExtras.PlatformHasLightBar = HasLight;
            Refresh();
        }

        private static bool IsSony(InputDevice theDevice)
        {
            return theDevice != null && theDevice.VendorId == SONY_VENDOR;
        }

        private static bool HasSource(InputDevice theDevice, InputSourceType theSource)
        {
            return (theDevice.Sources & theSource) == theSource;
        }

        /// <summary>A Sony pad's touchpad: its pointer device (a mouse or a touchpad to Android), not the gamepad.</summary>
        private static bool IsSonyTouchpad(InputDevice theDevice)
        {
            return IsSony(theDevice) && (HasSource(theDevice, InputSourceType.Touchpad) || HasSource(theDevice, InputSourceType.Mouse)
                || (OperatingSystem.IsAndroidVersionAtLeast(26) && HasSource(theDevice, InputSourceType.MouseRelative)));
        }

        /// <summary>Looks at the connected devices again: capture while a Sony touchpad is there; the light on its pad.</summary>
        private void Refresh()
        {
            bool aTouchpad = false;
            foreach (int anId in InputDevice.GetDeviceIds() ?? Array.Empty<int>())
            {
                if (IsSonyTouchpad(InputDevice.GetDevice(anId)))
                {
                    aTouchpad = true;
                }
            }
            mWantCapture = aTouchpad;
            UpdateCapture();
            ApplyLight();
        }

        /// <summary>Takes or lets go of pointer capture (it only holds while the window has focus; the activity calls this again).</summary>
        public void UpdateCapture()
        {
            if (!OperatingSystem.IsAndroidVersionAtLeast(26))
            {
                return;
            }
            mView.Post(() =>
            {
                if (!OperatingSystem.IsAndroidVersionAtLeast(26))
                {
                    return;
                }
                try
                {
                    if (mWantCapture && !mView.HasPointerCapture && mView.HasWindowFocus)
                    {
                        mView.RequestPointerCapture();
                    }
                    else if (!mWantCapture && mView.HasPointerCapture)
                    {
                        mView.ReleasePointerCapture();
                    }
                }
                catch (Java.Lang.Exception)
                {
                }
            });
            if (!mWantCapture)
            {
                lock (mLock)
                {
                    mDown = false;
                    mClick = false;
                }
            }
        }

        [System.Runtime.Versioning.SupportedOSPlatform("android26.0")]
        public bool OnCapturedPointer(View theView, MotionEvent theEvent)
        {
            InputDevice aDevice = theEvent.Device;
            lock (mLock)
            {
                // The pad pressed in, on any of its events (the press and release come as their own actions too).
                mClick = (theEvent.ButtonState & MotionEventButtonState.Primary) != 0;
                if ((theEvent.Source & InputSourceType.Touchpad) == InputSourceType.Touchpad)
                {
                    InputDevice.MotionRange aRange = aDevice?.GetMotionRange(Axis.X, theEvent.Source);
                    float aMin = aRange?.Min ?? 0;
                    float aSpan = aRange != null && aRange.Range > 0 ? aRange.Range : 1;
                    MotionEventActions anAction = theEvent.ActionMasked;
                    if (anAction == MotionEventActions.Up || anAction == MotionEventActions.Cancel)
                    {
                        mDown = false;
                    }
                    else
                    {
                        // The first finger is the one followed.
                        mDown = true;
                        mX = Math.Clamp((theEvent.GetX(0) - aMin) / aSpan, 0, 1);
                    }
                    return true;
                }
                if ((theEvent.Source & InputSourceType.MouseRelative) == InputSourceType.MouseRelative)
                {
                    // A relative pointer: its moves across, about the touchpad's width in a 1000 counts.
                    float aDx = theEvent.GetAxisValue(Axis.RelativeX);
                    if (aDx == 0)
                    {
                        aDx = theEvent.GetX();
                    }
                    if (aDx != 0)
                    {
                        if (!mDown)
                        {
                            mX = 0.5f;
                        }
                        mDown = true;
                        mX += aDx / 1000.0f;
                        mRelativeUntil = SystemClock.UptimeMillis() + 80;
                    }
                    return true;
                }
            }
            return false;
        }

        private bool ReadTouchpad(out bool theDown, out float theX, out bool theClick)
        {
            lock (mLock)
            {
                if (mDown && mRelativeUntil != 0 && SystemClock.UptimeMillis() > mRelativeUntil)
                {
                    mDown = false;
                    mRelativeUntil = 0;
                }
                theDown = mDown;
                theX = mX;
                theClick = mWantCapture && mClick;
                return mWantCapture;
            }
        }

        // ---------------------------------------------------------------- the light bar

        /// <summary>A Sony pad with an RGB light is connected (API 31; older Androids can't set it).</summary>
        private static bool HasLight()
        {
            if (!OperatingSystem.IsAndroidVersionAtLeast(31))
            {
                return false;
            }
            try
            {
                foreach (int anId in InputDevice.GetDeviceIds() ?? Array.Empty<int>())
                {
                    InputDevice aDevice = InputDevice.GetDevice(anId);
                    if (!IsSony(aDevice) || aDevice.LightsManager == null)
                    {
                        continue;
                    }
                    foreach (Light aLight in aDevice.LightsManager.Lights)
                    {
                        if (aLight.HasRgbControl)
                        {
                            return true;
                        }
                    }
                }
            }
            catch (Java.Lang.Exception)
            {
            }
            return false;
        }

        private void SetLight(int theColor)
        {
            mLight = theColor;
            ApplyLight();
        }

        private void ApplyLight()
        {
            if (!OperatingSystem.IsAndroidVersionAtLeast(31) || mLight < 0)
            {
                return;
            }
            int aColor = mLight;
            mActivity.RunOnUiThread(() =>
            {
                if (!OperatingSystem.IsAndroidVersionAtLeast(31))
                {
                    return;
                }
                try
                {
                    InputDevice aPad = null;
                    Light anRgb = null;
                    foreach (int anId in InputDevice.GetDeviceIds() ?? Array.Empty<int>())
                    {
                        InputDevice aDevice = InputDevice.GetDevice(anId);
                        if (!IsSony(aDevice) || aDevice.LightsManager == null)
                        {
                            continue;
                        }
                        foreach (Light aLight in aDevice.LightsManager.Lights)
                        {
                            if (aLight.HasRgbControl)
                            {
                                aPad = aDevice;
                                anRgb = aLight;
                                break;
                            }
                        }
                        if (anRgb != null)
                        {
                            break;
                        }
                    }
                    if (anRgb == null)
                    {
                        CloseLightSession();
                        return;
                    }
                    if (mLightSession == null || mLightDevice != aPad.Id)
                    {
                        CloseLightSession();
                        // The session holds the colour: closing it gives the light back to the system.
                        mLightSession = aPad.LightsManager.OpenSession();
                        mLightDevice = aPad.Id;
                    }
                    LightState aState = new LightState.Builder().SetColor(new global::Android.Graphics.Color(unchecked((int)0xff000000) | aColor)).Build();
                    mLightSession.RequestLights(new LightsRequest.Builder().AddLight(anRgb, aState).Build());
                }
                catch (Java.Lang.Exception)
                {
                }
            });
        }

        [System.Runtime.Versioning.SupportedOSPlatform("android31.0")]
        private void CloseLightSession()
        {
            try
            {
                mLightSession?.Close();
            }
            catch (Java.Lang.Exception)
            {
            }
            mLightSession = null;
            mLightDevice = -1;
        }

        // ---------------------------------------------------------------- InputManager.IInputDeviceListener

        public void OnInputDeviceAdded(int theDeviceId)
        {
            Refresh();
        }

        public void OnInputDeviceChanged(int theDeviceId)
        {
            Refresh();
        }

        public void OnInputDeviceRemoved(int theDeviceId)
        {
            if (theDeviceId == mLightDevice && OperatingSystem.IsAndroidVersionAtLeast(31))
            {
                mActivity.RunOnUiThread(CloseLightSession);
            }
            Refresh();
        }
    }
}
