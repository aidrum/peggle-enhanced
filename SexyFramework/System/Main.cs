using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Microsoft.Xna.Framework.Input.Touch;

namespace Sexy
{
    /// <summary>
    /// MonoGame host for a SexyApp game. Adapted from PlantsVsZombies.NET's Lawn_PCGL Main:
    /// the WP7 GamerServices, IronPython modding and JSON config handling are removed, and the
    /// concrete app is supplied by the game through <see cref="AppFactory"/>.
    /// </summary>
    public class Main : Game
    {
        public static Graphics graphics;

        public static Func<Main, SexyAppBase> AppFactory;

        /// <summary>Full-screen platforms (Android, iOS): the screen's size in pixels, for the backbuffer.</summary>
        public static Point? NativeScreenSize;

        /// <summary>
        /// Port: phones and tablets (Android, iOS). Full screen, touch only, lazy loading and no PC Controls;
        /// desktops get a resizable window with mouse, keyboard and text input.
        /// </summary>
        public static bool IsMobile => OperatingSystem.IsAndroid() || OperatingSystem.IsIOS();

        /// <summary>Set by the platform (Android's back button); handled as a back press on the next update.</summary>
        public static volatile bool BackRequested;

        /// <summary>
        /// Set by a platform host to close the app itself. On Android, Game.Exit only moves the task to
        /// the back, so the still-running game kept exiting every time it was reopened.
        /// </summary>
        public static Action ExitHandler;

        /// <summary>
        /// Set by a platform host that opens web links itself (Android starts a view intent). Without
        /// one, SexyAppBase.OpenURL hands the link to the desktop's default browser.
        /// </summary>
        public static Action<string> OpenUrlHandler;

        /// <summary>
        /// Port addition (Android, iOS): switches the launcher icon to the alias named first (one of the second's,
        /// the app's icon aliases, which are all others disabled). Null where the platform can't. Android ends
        /// the app's task when its launcher alias changes, so the game quits (saving) to apply it.
        /// </summary>
        public static Action<string, string[]> SetAppIconHandler;

        /// <summary>Port addition (Android, iOS): which of the given icon aliases the launcher shows.</summary>
        public static Func<string[], string> GetAppIconHandler;

        /// <summary>
        /// Port addition: whether SetAppIconHandler closes the game (Android), so it's confirmed first. iOS
        /// switches the icon in place and shows its own notice.
        /// </summary>
        public static bool AppIconChangeQuits = true;

        /// <summary>Port addition: whether the transparent icons are offered (not on iOS, whose icons are opaque).</summary>
        public static bool TransparentAppIcons = true;

        public static bool LOW_MEMORY_DEVICE { get; private set; }

        public static bool DO_LOW_MEMORY_OPTIONS { get; private set; }

        public static bool IsInTrialMode => false;

        private static UI_ORIENTATION orientationUsed;

        private static bool newOrientation;

        private static bool wantToSuppressDraw;

        private MouseState previousMouseState;

        private bool mMousePolled;

        // UIKit-style tap counting (UITouch.tapCount): the game toggles its zoom on a double tap.
        private const double MULTI_TAP_SECONDS = 0.35;

        private const float MULTI_TAP_DISTANCE = 40f;

        private int mTapCount;

        private double mLastTapTime = double.NegativeInfinity;

        private CGPoint mLastTapPos;

        private int mMouseClickCount = 1;

        private KeyboardState previousKeyboardState;

        private GamePadState previousGamepadState;

        public string applicationStoragePath;

        /// <summary>Port addition: runs before MonoGame's Game constructor starts SDL (PadExtras' hints must be in by then).</summary>
        static Main()
        {
            PadExtras.SetEarlyHints();
        }

        public Main()
        {
            Main.graphics = Graphics.GetNew(this);
            Main.graphics.IsFullScreen = IsMobile;
#if PEGGLE_IPHONE
            // A full screen (Android, iOS) lays out at its own aspect, as the original did on the device; a
            // resizable window switches between the 960 and 1136 layouts (see ChooseScreenWidth).
            if (NativeScreenSize is Point aScreen)
            {
                Constants.ChooseScreenWidth(aScreen.X, aScreen.Y);
            }
            else
            {
                Constants.ChooseScreenWidth();
            }
#endif
            // A backbuffer of the game's size gets letterboxed by MonoGame Android through the
            // viewport alone, which is lost whenever a render target is unset; there the backbuffer
            // takes the whole screen and ScreenScales letterboxes, as it does in a resized window.
            Main.graphics.PreferredBackBufferWidth = NativeScreenSize?.X ?? Constants.DefaultWindowWidth;
            Main.graphics.PreferredBackBufferHeight = NativeScreenSize?.Y ?? Constants.DefaultWindowHeight;
            GraphicsState.mGraphicsDeviceManager.DeviceCreated += graphics_DeviceCreated;
            // The game renders into offscreen images mid-frame (e.g. floating texts build their
            // image lazily in Draw). With the default DiscardContents, switching back to the
            // backbuffer clears everything drawn so far, which flashes black for a frame.
            GraphicsState.mGraphicsDeviceManager.PreparingDeviceSettings += (sender, e) =>
                e.GraphicsDeviceInformation.PresentationParameters.RenderTargetUsage = RenderTargetUsage.PreserveContents;
            base.TargetElapsedTime = TimeSpan.FromSeconds(0.01);
            base.Exiting += Main_Exiting;
            Window.AllowUserResizing = true;
            base.Window.ClientSizeChanged += OnResize;
            IsMouseVisible = true;
            if (!IsMobile)
            {
                HookTextInput();
            }
            DebugScript.Init();
        }

        /// <summary>
        /// Kept out of the constructor: GameWindow.TextInput only exists in the desktop MonoGame
        /// builds, so referencing it inline would fail when the constructor is compiled on Android/iOS.
        /// </summary>
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private void HookTextInput()
        {
            Window.TextInput += OnTextInput;
        }

        private void OnTextInput(object sender, TextInputEventArgs e)
        {
            // Backspace/Enter arrive as KeyDown; only printable characters are typed text.
            if (e.Character >= ' ' && GlobalStaticVars.gSexyAppBase?.mWidgetManager != null)
            {
                GlobalStaticVars.gSexyAppBase.mWidgetManager.KeyChar(new SexyChar(e.Character));
            }
        }

        public void OnResize(object sender, EventArgs e)
        {
            Rectangle bounds = Window.ClientBounds;
            if (GlobalStaticVars.gSexyAppBase != null && bounds.Width > 0 && bounds.Height > 0)
            {
                MatchBackBufferToWindow(bounds);
                GlobalStaticVars.gSexyAppBase.mScreenScales.Init(bounds.Width, bounds.Height, Constants.ScreenWidth, Constants.ScreenHeight);
                Graphics.Resized();
                mAppliedSize = new Point(bounds.Width, bounds.Height);
            }
        }

        /// <summary>The window size the screen scales were last set up for.</summary>
        private Point mAppliedSize;

        /// <summary>
        /// Port fix (desktop): a resize the game made itself (the high-DPI start size, set in Initialize) doesn't
        /// raise ClientSizeChanged, as MonoGame skips the event when the back buffer was already given the new size,
        /// and the window may only reach that size after LoadContent read it. The screen scales then stayed at the
        /// old size: the game drew small in the top left, cropped. Any size the scales, the back buffer or the
        /// viewport missed is caught here, once per frame.
        /// </summary>
        private void CheckWindowSize()
        {
            if (IsMobile || GlobalStaticVars.gSexyAppBase == null)
            {
                return;
            }
            Rectangle aBounds = Window.ClientBounds;
            if (aBounds.Width <= 0 || aBounds.Height <= 0)
            {
                return;
            }
            PresentationParameters pp = base.GraphicsDevice.PresentationParameters;
            bool aBufferWrong = !Main.graphics.GraphicsDeviceManager.IsFullScreen
                && (pp.BackBufferWidth != aBounds.Width || pp.BackBufferHeight != aBounds.Height);
            // (The viewport only counts on the back buffer; a render target has its own.)
            Viewport aView = base.GraphicsDevice.Viewport;
            bool aViewWrong = base.GraphicsDevice.RenderTargetCount == 0 && aView.X != 0 || aView.Y != 0 || aView.Width != pp.BackBufferWidth || aView.Height != pp.BackBufferHeight;
            if (!aBufferWrong && !aViewWrong && mAppliedSize == new Point(aBounds.Width, aBounds.Height))
            {
                return;
            }
            if (aBufferWrong)
            {
                Main.graphics.PreferredBackBufferWidth = aBounds.Width;
                Main.graphics.PreferredBackBufferHeight = aBounds.Height;
                Main.graphics.GraphicsDeviceManager.ApplyChanges();
                pp = base.GraphicsDevice.PresentationParameters;
            }
            base.GraphicsDevice.Viewport = new Viewport(0, 0, pp.BackBufferWidth, pp.BackBufferHeight);
            OnResize(null, null);
        }

        /// <summary>
        /// On phones and tablets the backbuffer must be exactly the surface size. Otherwise MonoGame letterboxes it
        /// through the viewport, which is lost whenever a render target is unset, so the picture shrank
        /// and later jumped (black bands at the top when the surface was smaller than the display).
        /// </summary>
        private void MatchBackBufferToWindow(Rectangle theBounds)
        {
            if (!IsMobile || theBounds.Width <= 0 || theBounds.Height <= 0)
            {
                return;
            }
            PresentationParameters pp = base.GraphicsDevice.PresentationParameters;
            if (pp.BackBufferWidth != theBounds.Width || pp.BackBufferHeight != theBounds.Height)
            {
                Main.graphics.PreferredBackBufferWidth = theBounds.Width;
                Main.graphics.PreferredBackBufferHeight = theBounds.Height;
                Main.graphics.GraphicsDeviceManager.ApplyChanges();
            }
            base.GraphicsDevice.Viewport = new Viewport(0, 0, theBounds.Width, theBounds.Height);
        }

        private Point mWindowedSize;

        private Point mWindowedPosition;

        private bool mWindowedMaximized;

        /// <summary>
        /// Port addition: full screen on Windows is a borderless window over the display (ToggleBorderless), so it
        /// is never the exclusive kind (the OpenGL driver may take a full-screen SDL window exclusive).
        /// </summary>
        public static bool sBorderlessFullscreen;

        /// <summary>
        /// Switches between a window and borderless full screen at the desktop resolution (no mode change),
        /// restoring the window size on the way back. Windows: a borderless window covering the window's display;
        /// elsewhere SDL's desktop full screen (already borderless there, no mode change).
        /// </summary>
        public void ToggleFullscreen()
        {
            GraphicsDeviceManager aManager = Main.graphics.GraphicsDeviceManager;
            if (OperatingSystem.IsWindows() && !aManager.IsFullScreen)
            {
                ToggleBorderless(aManager);
                SaveFullscreen();
                return;
            }
            if (!aManager.IsFullScreen)
            {
                mWindowedSize = new Point(Window.ClientBounds.Width, Window.ClientBounds.Height);
                DisplayMode aMode = GraphicsAdapter.DefaultAdapter.CurrentDisplayMode;
                aManager.HardwareModeSwitch = false;
                aManager.PreferredBackBufferWidth = aMode.Width;
                aManager.PreferredBackBufferHeight = aMode.Height;
                aManager.IsFullScreen = true;
            }
            else
            {
                aManager.IsFullScreen = false;
                if (mWindowedSize.X > 0 && mWindowedSize.Y > 0)
                {
                    aManager.PreferredBackBufferWidth = mWindowedSize.X;
                    aManager.PreferredBackBufferHeight = mWindowedSize.Y;
                }
            }
            aManager.ApplyChanges();
            OnResize(null, null);
            SaveFullscreen();
        }

        /// <summary>Port addition: the setting the next launch starts in (RestoreFullscreen).</summary>
        private static void SaveFullscreen()
        {
            GlobalStaticVars.gSexyAppBase?.RegistryWriteBoolean("Fullscreen", Main.graphics.IsFullScreen);
        }

        /// <summary>Port addition (desktops): back in full screen at launch when the game was left in it.</summary>
        public void RestoreFullscreen()
        {
            bool aFullscreen = false;
            if (IsMobile || OperatingSystem.IsBrowser() || GlobalStaticVars.gSexyAppBase == null
                || !GlobalStaticVars.gSexyAppBase.RegistryReadBoolean("Fullscreen", ref aFullscreen) || !aFullscreen
                || Main.graphics.IsFullScreen)
            {
                return;
            }
            ToggleFullscreen();
        }

        private void ToggleBorderless(GraphicsDeviceManager theManager)
        {
            IntPtr aHandle = Window.Handle;
            if (!sBorderlessFullscreen)
            {
                mWindowedMaximized = WindowAspectLock.SetMaximized(aHandle, false);
                mWindowedSize = new Point(Window.ClientBounds.Width, Window.ClientBounds.Height);
                mWindowedPosition = Window.Position;
                if (!WindowAspectLock.TryGetDisplayBounds(aHandle, out Rectangle aBounds))
                {
                    DisplayMode aMode = GraphicsAdapter.DefaultAdapter.CurrentDisplayMode;
                    aBounds = new Rectangle(0, 0, aMode.Width, aMode.Height);
                }
                sBorderlessFullscreen = true;
                Window.AllowUserResizing = false;
                Window.IsBorderless = true;
                // One row taller than the display (hanging off its bottom): a window exactly covering the screen is
                // still taken full screen by the OpenGL driver, which switches modes (a flicker) when focus leaves it.
                theManager.PreferredBackBufferWidth = aBounds.Width;
                theManager.PreferredBackBufferHeight = aBounds.Height + 1;
                theManager.ApplyChanges();
                Window.Position = new Point(aBounds.X, aBounds.Y);
            }
            else
            {
                sBorderlessFullscreen = false;
                Window.IsBorderless = false;
                Window.AllowUserResizing = true;
                if (mWindowedSize.X > 0 && mWindowedSize.Y > 0)
                {
                    theManager.PreferredBackBufferWidth = mWindowedSize.X;
                    theManager.PreferredBackBufferHeight = mWindowedSize.Y;
                }
                theManager.ApplyChanges();
                Window.Position = mWindowedPosition;
                if (mWindowedMaximized)
                {
                    WindowAspectLock.SetMaximized(aHandle, true);
                }
            }
            OnResize(null, null);
        }

        private void graphics_DeviceCreated(object sender, EventArgs e)
        {
            base.GraphicsDevice.PresentationParameters.PresentationInterval = PresentInterval.Immediate;
        }

        private bool mExiting;

        private void ExitGame()
        {
            if (ExitHandler == null)
            {
                base.Exit();
                return;
            }
            if (mExiting)
            {
                return;
            }
            mExiting = true;
            // Save and shut down as the Exiting event would, then let the host close the app.
            GlobalStaticVars.gSexyAppBase?.AppExit();
            ExitHandler();
        }

        private void Main_Exiting(object sender, ExitingEventArgs e)
        {
            GlobalStaticVars.gSexyAppBase?.AppExit();
        }

        internal string FetchApplicationStoragePath()
        {
            return applicationStoragePath ?? AppContext.BaseDirectory;
        }

        protected override void Initialize()
        {
            base.Initialize();
            ScaleWindowForDpi();
#if !PEGGLE_IPHONE
            // Port addition: an online match or lobby goes on while the window is being dragged or resized (Windows'
            // modal loop; WindowAspectLock's timer), the screen catching up once it's let go.
            WindowAspectLock.sModalTick = ModalTick;
            WindowAspectLock.sModalEnd = () => { mModalLast = 0; ResetElapsedTime(); };
#endif
#if PEGGLE_CONSOLE
            // Port addition (Console): the window can't get narrower than 4:3 (the console screen crops to its 4:3
            // middle at most); any wider shape is free.
            WindowAspectLock.Init(this, true);
#elif !PEGGLE_IPHONE
            // Port addition (HD): the window stays 4:3; full screen and maximized still letterbox.
            WindowAspectLock.Init(this);
#endif
        }

        private static readonly bool sModalTest = Environment.GetEnvironmentVariable("SEXY_MODAL_TEST") == "1";

        /// <summary>The Stopwatch time ModalTick last caught up to (0: the loop just started).</summary>
        private long mModalLast;

        /// <summary>
        /// One timer tick of the drag/resize loop: as many 10 ms game updates as the time gone by calls for (at most
        /// 10 at once), without input. Only while the game is meant to keep running in the background.
        /// </summary>
        private void ModalTick()
        {
            SexyAppBase app = GlobalStaticVars.gSexyAppBase;
            // (A scripted run's frames are its own, so it doesn't get these; SEXY_MODAL_TEST=1 lets it, to test this.)
            if (app == null || !SexyAppBase.sKeepRunningInBackground || DebugScript.Active && !sModalTest)
            {
                mModalLast = 0;
                return;
            }
            long aNow = System.Diagnostics.Stopwatch.GetTimestamp();
            long aStep = System.Diagnostics.Stopwatch.Frequency / 100;
            if (mModalLast == 0)
            {
                mModalLast = aNow - aStep;
            }
            int aSteps = (int)Math.Min(10, (aNow - mModalLast) / aStep);
            if (aSteps <= 0)
            {
                return;
            }
            mModalLast = aSteps == 10 ? aNow : mModalLast + aSteps * aStep;
            // (As Update runs it: outside the draw lock.)
            for (int i = 0; i < aSteps; i++)
            {
                app.UpdateApp();
            }
        }

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern uint GetDpiForSystem();

        /// <summary>
        /// Port addition (Windows display scaling): the exe declares itself DPI aware (app.manifest), so Windows
        /// no longer renders it small and stretches it (which looked pixelated), and window sizes are real
        /// pixels. The starting window is scaled by the display's scale (125%, 150%...) so it opens as large on
        /// screen as before, but sharp; it's kept inside the screen.
        /// </summary>
        private void ScaleWindowForDpi()
        {
            if (!OperatingSystem.IsWindows() || IsMobile)
            {
                return;
            }
            float aScale;
            try
            {
                aScale = GetDpiForSystem() / 96.0f;
            }
            catch (Exception)
            {
                return;
            }
            if (aScale <= 1.0f)
            {
                return;
            }
            int aWidth = Main.graphics.PreferredBackBufferWidth;
            int aHeight = Main.graphics.PreferredBackBufferHeight;
            if (aWidth <= 0 || aHeight <= 0)
            {
                return;
            }
            // Leave room for the taskbar and title bar.
            DisplayMode aMode = GraphicsAdapter.DefaultAdapter.CurrentDisplayMode;
            float aFit = Math.Min(aMode.Width * 0.9f / aWidth, aMode.Height * 0.85f / aHeight);
            aScale = Math.Min(aScale, aFit);
            if (aScale <= 1.0f)
            {
                return;
            }
            Main.graphics.PreferredBackBufferWidth = (int)(aWidth * aScale + 0.5f);
            Main.graphics.PreferredBackBufferHeight = (int)(aHeight * aScale + 0.5f);
            Main.graphics.GraphicsDeviceManager.ApplyChanges();
        }

        protected override void LoadContent()
        {
            GraphicsState.Init();
            GlobalStaticVars.initialize(this);
            MatchBackBufferToWindow(Window.ClientBounds);
            GlobalStaticVars.gSexyAppBase.mScreenScales.Init(Window.ClientBounds.Width, Window.ClientBounds.Height, Constants.ScreenWidth, Constants.ScreenHeight);
            Graphics.Resized();
            mAppliedSize = new Point(Window.ClientBounds.Width, Window.ClientBounds.Height);
            GlobalStaticVars.gSexyAppBase.StartLoadingThread();
        }


        protected override void Update(GameTime gameTime)
        {
            // Port addition: the DualShock 4 / DualSense light bar's fades and rainbow.
            PadExtras.UpdateLightBar((float)gameTime.ElapsedGameTime.TotalSeconds);
#if !PEGGLE_IPHONE
            WindowAspectLock.Update(this, gameTime);
#endif
            CheckWindowSize();
            if (!base.IsActive && !DebugScript.Active && !SexyAppBase.sKeepRunningInBackground)
            {
                return;
            }
            if (DebugScript.ShotPending)
            {
                base.Update(gameTime);
                return;
            }
            if (!DebugScript.Update(GlobalStaticVars.gSexyAppBase))
            {
                ExitGame();
                return;
            }
            if (GlobalStaticVars.gSexyAppBase.WantsToExit)
            {
                ExitGame();
                return;
            }
            // A scripted run drives all input itself; the real mouse would otherwise click into it.
            if (!DebugScript.Active)
            {
                HandleInput(gameTime);
            }
            else if (DebugScript.Pad is GamePadState aPad)
            {
                HandleGamePad(GlobalStaticVars.gSexyAppBase, aPad, gameTime);
            }
            // Port addition: held menu directions repeat, and the selection follows the screen on top.
            MenuNav.Update(GlobalStaticVars.gSexyAppBase, gameTime.ElapsedGameTime.TotalSeconds);
            long aStart = System.Diagnostics.Stopwatch.GetTimestamp();
            GlobalStaticVars.gSexyAppBase.UpdateApp();
            for (int i = 1; i < DebugScript.sSpeed && DebugScript.Active && !DebugScript.ShotPending; i++)
            {
                if (!DebugScript.Update(GlobalStaticVars.gSexyAppBase))
                {
                    ExitGame();
                    return;
                }
                GlobalStaticVars.gSexyAppBase.UpdateApp();
            }
            mPerfUpdateTicks += System.Diagnostics.Stopwatch.GetTimestamp() - aStart;
            base.Update(gameTime);
        }

        public static void SuppressNextDraw()
        {
            Main.wantToSuppressDraw = true;
        }

        public static void NeedToSetUpOrientationMatrix(UI_ORIENTATION orientation)
        {
            Main.orientationUsed = orientation;
            Main.newOrientation = true;
        }

        protected override void Draw(GameTime gameTime)
        {
            Main.newOrientation = false;
            if (Main.wantToSuppressDraw)
            {
                Main.wantToSuppressDraw = false;
                return;
            }
            lock (ResourceManager.DrawLocker)
            {
                base.GraphicsDevice.Clear(Color.Black);
                long aStart = System.Diagnostics.Stopwatch.GetTimestamp();
                GlobalStaticVars.gSexyAppBase.DrawGame(gameTime);
#if !PEGGLE_IPHONE
                ClearLetterbox();
#endif
                base.Draw(gameTime);
                if (gPerf)
                {
                    PerfFrame(System.Diagnostics.Stopwatch.GetTimestamp() - aStart);
                }
                DebugScript.AfterDraw(base.GraphicsDevice);
            }
        }

#if !PEGGLE_IPHONE
        /// <summary>
        /// Port addition (HD; Console: only a window narrower than 4:3's bands, see ScreenScales.GetDrawRect): blacks out the letterbox bars around the 4:3 game after it has drawn. The clip rect
        /// (Graphics.ClearClipRect) keeps plain image draws inside the game, but rotated and transformed ones (the
        /// main menu's sun glow) aren't clipped by it, so anything that still reached the bars is covered here.
        /// </summary>
        private void ClearLetterbox()
        {
            SexyAppBase app = GlobalStaticVars.gSexyAppBase;
            GraphicsDevice aDevice = base.GraphicsDevice;
            if (app == null || aDevice.GetRenderTargets().Length != 0)
            {
                return;
            }
            int aScreenW = aDevice.PresentationParameters.BackBufferWidth;
            int aScreenH = aDevice.PresentationParameters.BackBufferHeight;
#if PEGGLE_CONSOLE
            TRect aGame = app.mScreenScales.Scale(app.mScreenScales.GetDrawRect(app.mWidth, app.mHeight));
#else
            TRect aGame = app.mScreenScales.Scale(new TRect(0, 0, app.mWidth, app.mHeight));
#endif
            int aLeft = Math.Clamp(aGame.mX, 0, aScreenW);
            int aTop = Math.Clamp(aGame.mY, 0, aScreenH);
            int aRight = Math.Clamp(aGame.mX + aGame.mWidth, aLeft, aScreenW);
            int aBottom = Math.Clamp(aGame.mY + aGame.mHeight, aTop, aScreenH);
            if (aLeft == 0 && aTop == 0 && aRight == aScreenW && aBottom == aScreenH)
            {
                return;
            }
            if (mLetterboxBatch == null)
            {
                mLetterboxBatch = new SpriteBatch(aDevice);
                mLetterboxPixel = new Texture2D(aDevice, 1, 1);
                mLetterboxPixel.SetData(new[] { Color.White });
            }
            // Backbuffer pixels, over the whole screen whatever viewport the game left set.
            Viewport aViewport = aDevice.Viewport;
            aDevice.Viewport = new Viewport(0, 0, aScreenW, aScreenH);
            mLetterboxBatch.Begin(SpriteSortMode.Deferred, BlendState.Opaque, SamplerState.PointClamp,
                DepthStencilState.None, RasterizerState.CullNone);
            FillBlack(0, 0, aLeft, aScreenH);
            FillBlack(aRight, 0, aScreenW - aRight, aScreenH);
            FillBlack(aLeft, 0, aRight - aLeft, aTop);
            FillBlack(aLeft, aBottom, aRight - aLeft, aScreenH - aBottom);
            mLetterboxBatch.End();
            aDevice.Viewport = aViewport;
        }

        private SpriteBatch mLetterboxBatch;

        private Texture2D mLetterboxPixel;

        private void FillBlack(int x, int y, int w, int h)
        {
            if (w > 0 && h > 0)
            {
                mLetterboxBatch.Draw(mLetterboxPixel, new Rectangle(x, y, w, h), Color.Black);
            }
        }
#endif

        public void HandleInput(GameTime gameTime)
        {
            SexyAppBase app = GlobalStaticVars.gSexyAppBase;
            ScreenScales s = app.mScreenScales;
            // Mobile input is touch only (below); polling the mouse there too would double taps.
            MouseState msstate = IsMobile ? previousMouseState : Mouse.GetState();
            // Port addition: the first poll isn't a move (the cursor "moving" from (0, 0) to where it is), which would
            // count as the mouse being used before anything was (MenuNav.InputSeen).
            if (!mMousePolled)
            {
                mMousePolled = true;
                previousMouseState = msstate;
            }
            CGPoint mouse = s.InvMapTouch(new CGPoint(msstate.Position.X, msstate.Position.Y));
            int mx = (int)mouse.x;
            int my = (int)mouse.y;
            if (previousMouseState.Position != msstate.Position)
            {
                MenuNav.PointerUsed();
                MenuNav.Cancel();
                app.mWidgetManager.MouseMove(mx, my);
            }
            // Port addition: any click or wheel turn hides the menu selection too.
            if ((msstate.LeftButton == ButtonState.Pressed && previousMouseState.LeftButton == ButtonState.Released) ||
                (msstate.RightButton == ButtonState.Pressed && previousMouseState.RightButton == ButtonState.Released) ||
                (msstate.MiddleButton == ButtonState.Pressed && previousMouseState.MiddleButton == ButtonState.Released) ||
                msstate.ScrollWheelValue != previousMouseState.ScrollWheelValue)
            {
                MenuNav.PointerUsed();
                MenuNav.Cancel();
            }
            if (msstate.LeftButton == ButtonState.Pressed && previousMouseState.LeftButton == ButtonState.Released)
            {
                // Click count 3 means the middle button to WidgetManager, so mouse clicks cycle 1,2,1,2...
                mMouseClickCount = CountTap(mouse, gameTime.TotalGameTime.TotalSeconds);
                if (mMouseClickCount > 2)
                {
                    mMouseClickCount = mTapCount = 1;
                }
                app.mWidgetManager.MouseDown(mx, my, mMouseClickCount);
            }
            else if (msstate.LeftButton == ButtonState.Released && previousMouseState.LeftButton == ButtonState.Pressed)
            {
                app.mWidgetManager.MouseUp(mx, my, mMouseClickCount);
            }
            if (msstate.RightButton == ButtonState.Pressed && previousMouseState.RightButton == ButtonState.Released)
            {
                app.mWidgetManager.MouseDown(mx, my, -1);
            }
            else if (msstate.RightButton == ButtonState.Released && previousMouseState.RightButton == ButtonState.Pressed)
            {
                app.mWidgetManager.MouseUp(mx, my, -1);
            }
            // Click count 3 is the middle button to WidgetManager (Widget.MouseDown passes it as button 2).
            if (msstate.MiddleButton == ButtonState.Pressed && previousMouseState.MiddleButton == ButtonState.Released)
            {
                app.mWidgetManager.MouseDown(mx, my, 3);
            }
            else if (msstate.MiddleButton == ButtonState.Released && previousMouseState.MiddleButton == ButtonState.Pressed)
            {
                app.mWidgetManager.MouseUp(mx, my, 3);
            }
            if (msstate.ScrollWheelValue != previousMouseState.ScrollWheelValue)
            {
                app.mWidgetManager.MouseWheel(msstate.ScrollWheelValue - previousMouseState.ScrollWheelValue);
            }
            // Port addition: pads one and two; the game is given pad one, or in a two-pad duel the pads routed (PadPlayers).
            PadPlayers.Poll();
            GamePadState pad = PadPlayers.Compose(app.GetPadRoute());
            KeyboardState keys = Keyboard.GetState();
            if ((keys.IsKeyDown(Keys.Escape) && previousKeyboardState.IsKeyUp(Keys.Escape)) || BackRequested)
            {
                BackRequested = false;
                app.BackButtonPress();
            }
            if (PadPlayers.Captured)
            {
                // A screen reads both pads itself (the two-pad character select); only its back press comes here.
                previousGamepadState = pad;
                if (PadPlayers.TakeBackRequest())
                {
                    app.BackButtonPress();
                }
            }
            else
            {
                PadPlayers.TakeBackRequest();
                HandleGamePad(app, pad, gameTime);
            }
            // Port addition: the TV remote's arrows, OK and Menu (Android TV), posted by the platform.
            TvRemote.Update(app);
            bool began = false;
            foreach (TouchLocation touchLocation in TouchPanel.GetState())
            {
                // Port addition: a finger is the pointer in use (InputText.Current, PC Controls off).
                if (touchLocation.State == TouchLocationState.Pressed || touchLocation.State == TouchLocationState.Moved)
                {
                    MenuNav.TouchUsed();
                }
                _Touch touch = default(_Touch);
                touch.location.mX = s.InvMapTouchX(touchLocation.Position.X);
                touch.location.mY = s.InvMapTouchY(touchLocation.Position.Y);
                if (touchLocation.TryGetPreviousLocation(out TouchLocation prev))
                {
                    touch.previousLocation = s.InvMapTouch(new CGPoint(prev.Position.X, prev.Position.Y));
                }
                else
                {
                    touch.previousLocation = touch.location;
                }
                touch.timestamp = gameTime.TotalGameTime.TotalSeconds;
                if (touchLocation.State == TouchLocationState.Pressed && !began)
                {
                    mTouchTapCount = CountTap(touch.location, touch.timestamp);
                }
                touch.tapCount = mTouchTapCount;
                if (touchLocation.State == TouchLocationState.Pressed && !began)
                {
                    MenuNav.Cancel();
                    app.TouchBegan(touch);
                    began = true;
                }
                else if (touchLocation.State == TouchLocationState.Moved)
                {
                    app.TouchMoved(touch);
                }
                else if (touchLocation.State == TouchLocationState.Released)
                {
                    app.TouchEnded(touch);
                }
                else if (touchLocation.State == TouchLocationState.Invalid)
                {
                    app.TouchesCanceled();
                }
            }
            // Port addition: Alt+Enter toggles full screen on desktops; the Enter press isn't passed on.
            bool aAltEnter = !IsMobile && (keys.IsKeyDown(Keys.LeftAlt) || keys.IsKeyDown(Keys.RightAlt)) &&
                keys.IsKeyDown(Keys.Enter) && previousKeyboardState.IsKeyUp(Keys.Enter);
            if (aAltEnter)
            {
                ToggleFullscreen();
            }
            // Port addition: the menus take the arrows/WASD, Space/Z/Enter and Q/E (MenuNav) unless text is typed.
            // On a TV the remote's keys are the remote's (TvRemote): should any come as keys too, they're left out.
            if (MenuNav.TvDevice)
            {
                keys = new KeyboardState(Array.FindAll(keys.GetPressedKeys(), k => !IsTvRemoteKey(k)));
            }
            MenuNav.UpdateKeys(app, keys);
            foreach (Keys k in keys.GetPressedKeys())
            {
                if (previousKeyboardState.IsKeyUp(k) && !(aAltEnter && k == Keys.Enter) && !MenuNav.KeyDown(app, k))
                {
                    app.mWidgetManager.KeyDown((KeyCode)k);
                    if (IsRepeatKey(k))
                    {
                        mRepeatKey = k;
                        mRepeatWait = KEY_REPEAT_DELAY;
                    }
                }
            }
            // Port addition: a held Backspace/Delete repeats as the OS's text boxes do (the press edge
            // above only sends it once).
            if (mRepeatKey != Keys.None)
            {
                if (keys.IsKeyUp(mRepeatKey))
                {
                    mRepeatKey = Keys.None;
                }
                else
                {
                    mRepeatWait -= gameTime.ElapsedGameTime.TotalSeconds;
                    while (mRepeatWait <= 0)
                    {
                        app.mWidgetManager.KeyDown((KeyCode)mRepeatKey);
                        mRepeatWait += KEY_REPEAT_RATE;
                    }
                }
            }
            foreach (Keys k in previousKeyboardState.GetPressedKeys())
            {
                if (keys.IsKeyUp(k))
                {
                    app.mWidgetManager.KeyUp((KeyCode)k);
                }
            }
            previousMouseState = msstate;
            previousKeyboardState = keys;
        }

        private int mTouchTapCount = 1;

        private const double KEY_REPEAT_DELAY = 0.5;
        private const double KEY_REPEAT_RATE = 0.035;
        private Keys mRepeatKey = Keys.None;
        private double mRepeatWait;

        private static bool IsRepeatKey(Keys theKey)
        {
            return theKey == Keys.Back || theKey == Keys.Delete;
        }

        /// <summary>Keys a TV remote's arrows, OK and CH+/- could come as.</summary>
        private static bool IsTvRemoteKey(Keys theKey)
        {
            return theKey == Keys.Up || theKey == Keys.Down || theKey == Keys.Left || theKey == Keys.Right
                || theKey == Keys.Enter || theKey == Keys.Space || theKey == Keys.PageUp || theKey == Keys.PageDown;
        }

        /// <summary>
        /// Circle/B cancels. The game gets Select/View before menu Back handling, so gameplay
        /// can use that physical button for zoom without changing Escape or system Back.
        /// </summary>
        private void HandleGamePad(SexyAppBase theApp, GamePadState thePad, GameTime theTime)
        {
            if (thePad.Buttons.B == ButtonState.Pressed && previousGamepadState.Buttons.B == ButtonState.Released)
            {
                theApp.BackButtonPress();
            }
            if (theApp.GamePadUpdate(thePad, previousGamepadState))
            {
                MenuNav.PadTaken(thePad);
            }
            else
            {
                if (thePad.Buttons.Back == ButtonState.Pressed && previousGamepadState.Buttons.Back == ButtonState.Released)
                    theApp.BackButtonPress();
                MenuNav.UpdatePad(theApp, thePad, previousGamepadState);
            }
            previousGamepadState = thePad;
        }

        // SEXY_PERF=1 (port debug aid): logs average update/draw CPU time and GPU draw calls once a second.
        private static readonly bool gPerf = Environment.GetEnvironmentVariable("SEXY_PERF") == "1";

        private long mPerfUpdateTicks;

        private long mPerfDrawTicks;

        private long mPerfDrawCalls;

        private long mPerfPrimitives;

        private long mPerfMaxDrawTicks;

        private int mPerfFrames;

        private int mPerfGCs;

        private void PerfFrame(long theDrawTicks)
        {
            GraphicsMetrics aMetrics = base.GraphicsDevice.Metrics;
            mPerfDrawTicks += theDrawTicks;
            mPerfMaxDrawTicks = Math.Max(mPerfMaxDrawTicks, theDrawTicks);
            mPerfDrawCalls += aMetrics.DrawCount;
            mPerfPrimitives += aMetrics.PrimitiveCount;
            if (++mPerfFrames < 60)
            {
                return;
            }
            double aMs = 1000.0 / System.Diagnostics.Stopwatch.Frequency / mPerfFrames;
            int aGCs = GC.CollectionCount(0);
            Console.WriteLine($"[perf] update {mPerfUpdateTicks * aMs:F2}ms draw {mPerfDrawTicks * aMs:F2}ms (max {mPerfMaxDrawTicks * aMs * mPerfFrames:F2}) " +
                $"calls {mPerfDrawCalls / mPerfFrames} prims {mPerfPrimitives / mPerfFrames} gc0 {aGCs - mPerfGCs} alloc {GC.GetTotalAllocatedBytes() / 1024}K f{DebugScript.Frame}");
            mPerfGCs = aGCs;
            mPerfUpdateTicks = mPerfDrawTicks = mPerfDrawCalls = mPerfPrimitives = mPerfMaxDrawTicks = 0;
            mPerfFrames = 0;
        }

        private int CountTap(CGPoint thePos, double theTime)
        {
            float dx = thePos.X - mLastTapPos.X;
            float dy = thePos.Y - mLastTapPos.Y;
            if (theTime - mLastTapTime <= MULTI_TAP_SECONDS && dx * dx + dy * dy <= MULTI_TAP_DISTANCE * MULTI_TAP_DISTANCE)
            {
                mTapCount++;
            }
            else
            {
                mTapCount = 1;
            }
            mLastTapTime = theTime;
            mLastTapPos = thePos;
            return mTapCount;
        }

        protected override void OnActivated(object sender, EventArgs args)
        {
            SexyAppBase app = GlobalStaticVars.gSexyAppBase;
            // Scripted runs ignore real focus changes (their blur/focus steps simulate them).
            if (app != null && !DebugScript.Active)
            {
                app.GotFocus();
                if (!app.mMusicInterface.isStopped)
                {
                    app.mMusicInterface.ResumeMusic();
                }
            }
            base.OnActivated(sender, args);
        }

        protected override void OnDeactivated(object sender, EventArgs args)
        {
            SexyAppBase app = GlobalStaticVars.gSexyAppBase;
            // Scripted runs ignore real focus changes (their blur/focus steps simulate them).
            if (app != null && !DebugScript.Active)
            {
                app.LostFocus();
                if (!app.mMusicInterface.isStopped)
                {
                    app.mMusicInterface.PauseMusic();
                }
                app.AppEnteredBackground();
            }
            base.OnDeactivated(sender, args);
        }
    }
}
