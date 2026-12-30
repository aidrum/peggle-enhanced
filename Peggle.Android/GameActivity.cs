using System;
using System.IO;
using System.Threading.Tasks;
using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.Graphics;
using Android.OS;
using Android.Runtime;
using Android.Views;
using Android.Widget;
using Microsoft.Xna.Framework.Input;
using Sexy;

namespace Peggle.Android
{
    // Declared in AndroidManifest.xml (not with [Activity]), under this Java name, so the launcher icon
    // aliases there can follow it; the label is the app's (ApplicationTitle).
    [Register("peggle.android.GameActivity")]
    public class GameActivity : Microsoft.Xna.Framework.AndroidGameActivity
    {
        private Sexy.Main mGame;

        /// <summary>The DualShock 4 / DualSense touchpad (pointer capture) and light bar.</summary>
        private PadExtrasAndroid mPadExtras;

        private global::Android.Net.Wifi.WifiManager.MulticastLock mMulticastLock;

        /// <summary>
        /// Port addition (LAN Duel): Android's Wi-Fi drops broadcast packets unless a multicast lock is held, so the
        /// duel host's beacon (Sexy.Net.LanDiscovery) only gets through while a browser holds one.
        /// </summary>
        private void SetUpLanMulticast()
        {
            Sexy.Net.LanDiscovery.sAcquireMulticast = () =>
            {
                try
                {
                    if (mMulticastLock == null)
                    {
                        var aWifi = (global::Android.Net.Wifi.WifiManager)ApplicationContext.GetSystemService(WifiService);
                        mMulticastLock = aWifi?.CreateMulticastLock("PeggleLanDuel");
                        mMulticastLock?.SetReferenceCounted(false);
                    }
                    mMulticastLock?.Acquire();
                }
                catch (Exception e)
                {
                    Console.WriteLine("LAN multicast lock: " + e.Message);
                }
            };
            Sexy.Net.LanDiscovery.sReleaseMulticast = () =>
            {
                try
                {
                    if (mMulticastLock != null && mMulticastLock.IsHeld)
                    {
                        mMulticastLock.Release();
                    }
                }
                catch (Exception e)
                {
                    Console.WriteLine("LAN multicast lock: " + e.Message);
                }
            };
        }

        /// <summary>
        /// Port addition: an unhandled exception (on any thread, or a faulted task nobody awaited) is appended to
        /// crash.log in the app's data folder (Android/data/&lt;package&gt;/files) and to logcat ("PeggleCrash"),
        /// so a crash on a device without a debugger can be read back.
        /// </summary>
        private static void SetUpCrashLog(string theDir)
        {
            string aPath = System.IO.Path.Combine(theDir, "crash.log");
            void Write(string theKind, object theError)
            {
                string aText = "==== " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " " + theKind + "\n" + theError + "\n";
                try
                {
                    global::Android.Util.Log.Error("PeggleCrash", aText);
                    System.IO.File.AppendAllText(aPath, aText);
                }
                catch (Exception)
                {
                }
            }
            AppDomain.CurrentDomain.UnhandledException += (s, e) => Write("unhandled", e.ExceptionObject);
            AndroidEnvironment.UnhandledExceptionRaiser += (s, e) => Write("android", e.Exception);
            TaskScheduler.UnobservedTaskException += (s, e) => Write("task", e.Exception);
        }

        protected override void OnCreate(Bundle bundle)
        {
            base.OnCreate(bundle);
            Window.AddFlags(WindowManagerFlags.KeepScreenOn);
            // Let the game draw behind the camera cutout too; by default the window (and so the game's
            // surface) stops short of it, leaving a black band.
            if (Build.VERSION.SdkInt >= BuildVersionCodes.R)
            {
                Window.Attributes.LayoutInDisplayCutoutMode = LayoutInDisplayCutoutMode.Always;
            }
            else if (Build.VERSION.SdkInt >= BuildVersionCodes.P)
            {
                Window.Attributes.LayoutInDisplayCutoutMode = LayoutInDisplayCutoutMode.ShortEdges;
            }
            Window.Attributes = Window.Attributes;
            SetUpLanMulticast();

            // The game data is read straight from the APK's assets; resolved paths are then the asset
            // paths ("Content/...").
            ContentFS.Root = ApkContentSource.AssetRoot;
            ContentFS.Source = new ApkContentSource(this);
            // Earlier builds copied the data into app storage on first launch; free that space.
            string oldContentDir = System.IO.Path.Combine(FilesDir.AbsolutePath, "Content");
            if (Directory.Exists(oldContentDir))
            {
                Task.Run(() =>
                {
                    try
                    {
                        Directory.Delete(oldContentDir, true);
                    }
                    catch (IOException)
                    {
                    }
                });
            }

            // Saves live in the app's data folder (Android/data/<package>/files), falling back to
            // internal storage if shared storage is unavailable.
            string saveDir = GetExternalFilesDir(null)?.AbsolutePath ?? FilesDir.AbsolutePath;
            Directory.CreateDirectory(saveDir);
            SetUpCrashLog(saveDir);
            SetUpLevelPackFolder(saveDir);

            // Text fields open the system keyboard prompt, as iOS showed its keyboard.
            EditManager.TextPromptHandler = (theText, theDone) =>
                KeyboardInput.Show("Peggle", "", theText).ContinueWith(t => theDone(t.IsCompletedSuccessfully ? t.Result : null));

            ImageFileLoader.PlatformDecoder = DecodeImage;
            // StreamMusicInterface defaults to VorbisMusicPlayer (seamless NVorbis + DynamicSoundEffectInstance).
            Sexy.Main.NativeScreenSize = GetScreenSize();
            Sexy.Main.AppFactory = game => new ThunderballApp(game);
            // Quitting from the game closes the app for real (the game has already saved), so reopening
            // it starts fresh instead of resuming a game that immediately exits again.
            Sexy.Main.ExitHandler = () =>
            {
                // A pending icon change (App Icon page) is applied now, after the game has saved: switching the
                // launcher alias ends the task anyway, and the process must not live on into the next launch.
                ApplyPendingAppIcon();
                RunOnUiThread(() =>
                {
                    FinishAndRemoveTask();
                    global::Android.OS.Process.KillProcess(global::Android.OS.Process.MyPid());
                });
            };
            // Links (More Games) open in the browser or, for Google Play links, the Play Store app.
            Sexy.Main.OpenUrlHandler = theUrl => RunOnUiThread(() =>
            {
                try
                {
                    Intent intent = new Intent(Intent.ActionView, global::Android.Net.Uri.Parse(theUrl));
                    intent.AddFlags(ActivityFlags.NewTask);
                    StartActivity(intent);
                }
                catch (ActivityNotFoundException)
                {
                    Toast.MakeText(this, "No app can open " + theUrl, ToastLength.Long).Show();
                }
            });
#if !PEGGLE_CONSOLE
            // The App Icon page (Extra Options) switches the launcher between the manifest's icon aliases. (The Console
            // edition has one icon, TV/AndroidManifest.Console.xml, and no App Icon page.)
            Sexy.Main.SetAppIconHandler = SetAppIcon;
            Sexy.Main.GetAppIconHandler = GetAppIcon;
#endif
            // Extra Options' Save Data page opens and saves its files through the system's document picker.
            SetUpFilePicker();
            // Android TV / Google TV: the remote drives the game from the start (MenuNav.SetTvDevice).
            mIsTv = IsTelevision();
            if (mIsTv)
            {
                MenuNav.SetTvDevice();
            }
            // Port addition (launch target): an app that starts the game can say where it should open, with the
            // string extra "peggle_target" (ThunderballApp.sLaunchTarget). Without it nothing changes.
            ThunderballApp.sLaunchTarget = Intent?.GetStringExtra("peggle_target");
            mGame = new Sexy.Main();
            mGame.applicationStoragePath = saveDir;
            View view = (View)mGame.Services.GetService(typeof(View));
            SetContentView(view);
            HideSystemUi();
            mPadExtras = new PadExtrasAndroid(this, view);
            // The pad's family (glyphs, button names) from the device that sent the last pad input; MonoGame's name for
            // it doesn't tell a DualShock from an Xbox pad here.
            PadIdentity.PlatformPad = () => mLastPad;
            // The back button goes to the game (pause menu / quit prompt) instead of closing the activity.
            if (Build.VERSION.SdkInt >= BuildVersionCodes.Tiramisu)
            {
                OnBackInvokedDispatcher.RegisterOnBackInvokedCallback(0, new BackCallback());
            }
            mGame.Run();
        }

        /// <summary>
        /// Port addition: custom level packs (.pak, CustomLevelPacks) go in Android/media/&lt;package&gt;/levelpacks
        /// on shared storage: unlike Android/data, file managers and USB transfers can still reach it, and the
        /// app needs no storage permission for its own media folder. Falls back to the save folder.
        /// </summary>
        private void SetUpLevelPackFolder(string theSaveDir)
        {
            string aMediaDir = null;
            try
            {
#pragma warning disable CA1422
                Java.IO.File[] aMediaDirs = GetExternalMediaDirs();
#pragma warning restore CA1422
                if (aMediaDirs != null && aMediaDirs.Length > 0 && aMediaDirs[0] != null)
                {
                    aMediaDir = aMediaDirs[0].AbsolutePath;
                }
            }
            catch (Java.Lang.Exception)
            {
            }
            string aFolder = System.IO.Path.Combine(aMediaDir ?? theSaveDir, "levelpacks");
            try
            {
                Directory.CreateDirectory(aFolder);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
            }
            CustomLevelPacks.sFolders.Add(aFolder);
        }

        /// <summary>The app runs on a TV (Android TV / Google TV: the TV UI mode, or the leanback feature).</summary>
        private bool mIsTv;

        private bool IsTelevision()
        {
            bool aTv = false;
            try
            {
                global::Android.Content.Res.UiMode aMode = Resources.Configuration.UiMode & global::Android.Content.Res.UiMode.TypeMask;
                aTv = aMode == global::Android.Content.Res.UiMode.TypeTelevision;
            }
            catch (Java.Lang.Exception)
            {
            }
            try
            {
                aTv = aTv || PackageManager.HasSystemFeature("android.software.leanback")
                    || PackageManager.HasSystemFeature("android.hardware.type.television");
            }
            catch (Java.Lang.Exception)
            {
            }
            return aTv;
        }

        /// <summary>The gamepad that sent the last input (its name and USB ids), for PadIdentity.</summary>
        private volatile PadIdentity.PadInfo mLastPad;

        private int mLastPadId = -1;

        /// <summary>
        /// A gamepad. On a TV it must have a stick (joystick X and Y axes): remotes there may call themselves gamepads
        /// and joysticks too, for their D-pad and OK.
        /// </summary>
        private bool IsGamepad(InputDevice theDevice)
        {
            if (theDevice == null)
            {
                return false;
            }
            InputSourceType aSources = theDevice.Sources;
            bool aJoystick = (aSources & InputSourceType.Joystick) == InputSourceType.Joystick;
            bool aGamepad = (aSources & InputSourceType.Gamepad) == InputSourceType.Gamepad;
            if (mIsTv)
            {
                return (aJoystick || aGamepad) && theDevice.GetMotionRange(Axis.X, InputSourceType.Joystick) != null
                    && theDevice.GetMotionRange(Axis.Y, InputSourceType.Joystick) != null;
            }
            return aJoystick || aGamepad;
        }

        private void NotePad(InputDevice theDevice)
        {
            if (theDevice == null || theDevice.Id == mLastPadId)
            {
                return;
            }
            mLastPadId = theDevice.Id;
            mLastPad = new PadIdentity.PadInfo { mName = theDevice.Name, mVendor = theDevice.VendorId, mProduct = theDevice.ProductId };
        }

        /// <summary>
        /// Port addition (Android TV / Google TV): a remote's arrows, OK (D-pad centre or Enter), CH+ and CH- go to the
        /// game as the remote (TvRemote), not as keys; Back stays the back button and Menu the TV's. A remote is a key device that isn't a
        /// gamepad. On a TV that's all of them: HDMI-CEC remotes come through the virtual keyboard, which calls itself
        /// a typing one. Elsewhere a typing keyboard's arrows stay keys, as on a PC.
        /// </summary>
        private TvRemote.Key? RemoteKey(KeyEvent theEvent)
        {
            InputDevice aDevice = theEvent.Device;
            if (IsGamepad(aDevice) || (!mIsTv && aDevice != null && aDevice.KeyboardType == InputKeyboardType.Alphabetic))
            {
                return null;
            }
            switch (theEvent.KeyCode)
            {
                case Keycode.DpadUp: return TvRemote.Key.Up;
                case Keycode.DpadDown: return TvRemote.Key.Down;
                case Keycode.DpadLeft: return TvRemote.Key.Left;
                case Keycode.DpadRight: return TvRemote.Key.Right;
                case Keycode.DpadCenter:
                case Keycode.Enter:
                case Keycode.NumpadEnter: return TvRemote.Key.Ok;
                case Keycode.ChannelUp: return TvRemote.Key.ChUp;
                case Keycode.ChannelDown: return TvRemote.Key.ChDown;
            }
            return null;
        }

        public override bool DispatchKeyEvent(KeyEvent e)
        {
            bool aGamepad = IsGamepad(e.Device);
            TvRemote.Key? aRemote = aGamepad ? null : RemoteKey(e);
            if (aGamepad)
            {
                NotePad(e.Device);
            }
            else if (aRemote is TvRemote.Key aKey)
            {
                if (e.Action == KeyEventActions.Down)
                {
                    TvRemote.Post(aKey, true, e.RepeatCount > 0);
                }
                else if (e.Action == KeyEventActions.Up)
                {
                    TvRemote.Post(aKey, false);
                }
                return true;
            }
            return base.DispatchKeyEvent(e);
        }

        public override bool DispatchGenericMotionEvent(MotionEvent e)
        {
            if (IsGamepad(e.Device) && (e.Source & InputSourceType.Joystick) == InputSourceType.Joystick)
            {
                NotePad(e.Device);
            }
            return base.DispatchGenericMotionEvent(e);
        }

        // ---------------------------------------------------------------- port addition: file pickers (Save Data Options)

        private const int REQUEST_OPEN_FILE = 0x5e01;

        private const int REQUEST_SAVE_FILE = 0x5e02;

        /// <summary>The open picker's callback, while it's up.</summary>
        private Action<FilePickResult, byte[], string> mOpenFileDone;

        /// <summary>The save picker's callback and the bytes to write, while it's up.</summary>
        private Action<FilePickResult> mSaveFileDone;

        private byte[] mSaveFileData;

        /// <summary>
        /// Sexy.NativeFilePicker's handlers: ACTION_OPEN_DOCUMENT to open any file (".peggle" has no MIME type), and
        /// ACTION_CREATE_DOCUMENT to save one under the suggested name. No storage permission is needed for either.
        /// </summary>
        private void SetUpFilePicker()
        {
            NativeFilePicker.OpenHandler = (theExtension, theDone) => RunOnUiThread(() =>
            {
                try
                {
                    Intent anIntent = new Intent(Intent.ActionOpenDocument);
                    anIntent.AddCategory(Intent.CategoryOpenable);
                    anIntent.SetType("*/*");
                    mOpenFileDone = theDone;
                    StartActivityForResult(anIntent, REQUEST_OPEN_FILE);
                }
                catch (Exception e)
                {
                    // (Some TVs have no document picker.)
                    Console.WriteLine("Open document picker: " + e.Message);
                    mOpenFileDone = null;
                    theDone(FilePickResult.Failed, null, null);
                }
            });
            NativeFilePicker.SaveHandler = (theName, theData, theDone) => RunOnUiThread(() =>
            {
                try
                {
                    Intent anIntent = new Intent(Intent.ActionCreateDocument);
                    anIntent.AddCategory(Intent.CategoryOpenable);
                    anIntent.SetType("application/octet-stream");
                    anIntent.PutExtra(Intent.ExtraTitle, theName);
                    mSaveFileDone = theDone;
                    mSaveFileData = theData;
                    StartActivityForResult(anIntent, REQUEST_SAVE_FILE);
                }
                catch (Exception e)
                {
                    Console.WriteLine("Save document picker: " + e.Message);
                    mSaveFileDone = null;
                    mSaveFileData = null;
                    theDone(FilePickResult.Failed);
                }
            });
        }

        protected override void OnActivityResult(int requestCode, [GeneratedEnum] Result resultCode, Intent data)
        {
            base.OnActivityResult(requestCode, resultCode, data);
            global::Android.Net.Uri aUri = resultCode == Result.Ok ? data?.Data : null;
            if (requestCode == REQUEST_OPEN_FILE)
            {
                Action<FilePickResult, byte[], string> aDone = mOpenFileDone;
                mOpenFileDone = null;
                if (aDone == null)
                {
                    return;
                }
                if (aUri == null)
                {
                    aDone(FilePickResult.Cancelled, null, null);
                    return;
                }
                try
                {
                    using (Stream anInput = ContentResolver.OpenInputStream(aUri))
                    using (MemoryStream aBytes = new MemoryStream())
                    {
                        anInput.CopyTo(aBytes);
                        aDone(FilePickResult.Done, aBytes.ToArray(), GetDisplayName(aUri));
                    }
                }
                catch (Exception e)
                {
                    Console.WriteLine("Could not read the picked file: " + e.Message);
                    aDone(FilePickResult.Failed, null, null);
                }
            }
            else if (requestCode == REQUEST_SAVE_FILE)
            {
                Action<FilePickResult> aDone = mSaveFileDone;
                byte[] aData = mSaveFileData;
                mSaveFileDone = null;
                mSaveFileData = null;
                if (aDone == null)
                {
                    return;
                }
                if (aUri == null)
                {
                    aDone(FilePickResult.Cancelled);
                    return;
                }
                try
                {
                    // "wt" truncates a file picked to be replaced; not every provider takes it.
                    Stream anOutput;
                    try
                    {
                        anOutput = ContentResolver.OpenOutputStream(aUri, "wt");
                    }
                    catch (Java.Lang.Exception)
                    {
                        anOutput = ContentResolver.OpenOutputStream(aUri, "w");
                    }
                    using (anOutput)
                    {
                        anOutput.Write(aData, 0, aData.Length);
                    }
                    aDone(FilePickResult.Done);
                }
                catch (Exception e)
                {
                    Console.WriteLine("Could not write the picked file: " + e.Message);
                    aDone(FilePickResult.Failed);
                }
            }
        }

        /// <summary>The picked document's file name (the import names a raw .dat player after it).</summary>
        private string GetDisplayName(global::Android.Net.Uri theUri)
        {
            try
            {
                using (global::Android.Database.ICursor aCursor = ContentResolver.Query(theUri,
                    new[] { "_display_name" /* OpenableColumns.DISPLAY_NAME */ }, null, null, null))
                {
                    if (aCursor != null && aCursor.MoveToFirst())
                    {
                        string aName = aCursor.GetString(0);
                        if (!string.IsNullOrEmpty(aName))
                        {
                            return aName;
                        }
                    }
                }
            }
            catch (Java.Lang.Exception)
            {
            }
            return theUri.LastPathSegment ?? "";
        }

#pragma warning disable CA1422, CS0672
        public override void OnBackPressed()
        {
            Sexy.Main.BackRequested = true;
        }
#pragma warning restore CA1422, CS0672

        private class BackCallback : Java.Lang.Object, global::Android.Window.IOnBackInvokedCallback
        {
            public void OnBackInvoked()
            {
                Sexy.Main.BackRequested = true;
            }
        }

        public override void OnWindowFocusChanged(bool hasFocus)
        {
            base.OnWindowFocusChanged(hasFocus);
            if (hasFocus)
            {
                HideSystemUi();
                // Pointer capture ends with the window's focus; take it again.
                mPadExtras?.UpdateCapture();
            }
        }

        /// <summary>
        /// Decodes an image file's bytes on the CPU with BitmapFactory (as MonoGame's Android FromStream
        /// does, but without uploading to the GPU and reading back). Pixels stay straight alpha, packed as
        /// SurfaceFormat.Color (ABGR in a uint).
        /// </summary>
        private static uint[] DecodeImage(byte[] theFileData, out int theWidth, out int theHeight)
        {
            theWidth = 0;
            theHeight = 0;
            BitmapFactory.Options options = new BitmapFactory.Options
            {
                InScaled = false,
                InDither = false,
                InPremultiplied = false,
                InPreferredConfig = Bitmap.Config.Argb8888
            };
            using (Bitmap bitmap = BitmapFactory.DecodeByteArray(theFileData, 0, theFileData.Length, options))
            {
                if (bitmap == null)
                {
                    return null;
                }
                theWidth = bitmap.Width;
                theHeight = bitmap.Height;
                int[] argb = new int[theWidth * theHeight];
                bitmap.GetPixels(argb, 0, theWidth, 0, 0, theWidth, theHeight);
                uint[] pixels = new uint[argb.Length];
                for (int i = 0; i < argb.Length; i++)
                {
                    uint p = (uint)argb[i];
                    // ARGB -> ABGR: swap red and blue.
                    pixels[i] = (p & 0xFF00FF00u) | ((p >> 16) & 0xFFu) | ((p & 0xFFu) << 16);
                }
                return pixels;
            }
        }

        private ComponentName GetIconComponent(string theAlias)
        {
            // The aliases are named relative to the package (".IconIOS"), which differs per edition.
            return new ComponentName(PackageName, PackageName + "." + theAlias);
        }

        private string mPendingIconAlias;

        private string[] mPendingIconAll;

        /// <summary>
        /// Switches the launcher to theAlias's entry. Android ends the task when the alias it was launched from is
        /// disabled, and a process left behind would start the next launch without sound and then crash, so the
        /// game quits first (saving, as QUIT does) and the switch happens in ExitHandler, before the process ends.
        /// </summary>
        private void SetAppIcon(string theAlias, string[] theAll)
        {
            mPendingIconAlias = theAlias;
            mPendingIconAll = theAll;
            if (GlobalStaticVars.gSexyAppBase != null)
            {
                GlobalStaticVars.gSexyAppBase.WantsToExit = true;
            }
        }

        /// <summary>
        /// Enables the pending alias's launcher entry and disables the other icon aliases. The launcher may take a
        /// moment to show the new icon, and home-screen shortcuts to the old one may be removed.
        /// </summary>
        private void ApplyPendingAppIcon()
        {
            string theAlias = mPendingIconAlias;
            if (theAlias == null)
            {
                return;
            }
            mPendingIconAlias = null;
            try
            {
                // The new entry first, so the app always has a launcher entry.
                PackageManager.SetComponentEnabledSetting(GetIconComponent(theAlias), ComponentEnabledState.Enabled, ComponentEnableOption.DontKillApp);
                foreach (string anAlias in mPendingIconAll)
                {
                    if (anAlias != theAlias)
                    {
                        PackageManager.SetComponentEnabledSetting(GetIconComponent(anAlias), ComponentEnabledState.Disabled, ComponentEnableOption.DontKillApp);
                    }
                }
            }
            catch (Java.Lang.Exception e)
            {
                global::Android.Util.Log.Warn("Peggle", "Could not switch the app icon: " + e.Message);
            }
        }

        /// <summary>The icon alias the launcher shows: one enabled explicitly, else the manifest's default (the first).</summary>
        private string GetAppIcon(string[] theAll)
        {
            foreach (string anAlias in theAll)
            {
                try
                {
                    if (PackageManager.GetComponentEnabledSetting(GetIconComponent(anAlias)) == ComponentEnabledState.Enabled)
                    {
                        return anAlias;
                    }
                }
                catch (Java.Lang.Exception)
                {
                }
            }
            return theAll.Length != 0 ? theAll[0] : null;
        }

        /// <summary>The whole display in landscape (the system bars are hidden while playing).</summary>
        private Microsoft.Xna.Framework.Point GetScreenSize()
        {
            int w, h;
            if (Build.VERSION.SdkInt >= BuildVersionCodes.R)
            {
                var bounds = WindowManager.MaximumWindowMetrics.Bounds;
                w = bounds.Width();
                h = bounds.Height();
            }
            else
            {
#pragma warning disable CA1422
                var metrics = new global::Android.Util.DisplayMetrics();
                WindowManager.DefaultDisplay.GetRealMetrics(metrics);
#pragma warning restore CA1422
                w = metrics.WidthPixels;
                h = metrics.HeightPixels;
            }
            return new Microsoft.Xna.Framework.Point(Math.Max(w, h), Math.Min(w, h));
        }

        private void HideSystemUi()
        {
            // The insets controller needs the window's DecorView; only call this after SetContentView.
            if (Window.DecorView == null)
            {
                return;
            }
            if (Build.VERSION.SdkInt >= BuildVersionCodes.R)
            {
                Window.SetDecorFitsSystemWindows(false);
                IWindowInsetsController controller = Window.InsetsController;
                if (controller != null)
                {
                    controller.Hide(WindowInsets.Type.SystemBars());
                    controller.SystemBarsBehavior = (int)WindowInsetsControllerBehavior.ShowTransientBarsBySwipe;
                }
            }
            else
            {
#pragma warning disable CA1422
                Window.DecorView.SystemUiVisibility = (StatusBarVisibility)(SystemUiFlags.LayoutStable |
                    SystemUiFlags.LayoutHideNavigation | SystemUiFlags.LayoutFullscreen | SystemUiFlags.HideNavigation |
                    SystemUiFlags.Fullscreen | SystemUiFlags.ImmersiveSticky);
#pragma warning restore CA1422
            }
        }
    }
}
