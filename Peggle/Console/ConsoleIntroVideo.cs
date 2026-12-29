#if PEGGLE_CONSOLE
using System;
using System.Diagnostics;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Audio;
using Microsoft.Xna.Framework.Input;
using NVorbis;

namespace Sexy
{
    /// <summary>
    /// Port addition (Console edition, user 2026-12-29): the Xbox 360 version's startup video
    /// (game:\PopCap_Logo_MedQual_720p.wmv, played before its loader; the PS3 has none), converted to AV1
    /// (video/intro.ivf, dav1d through Av1Video) and Ogg Vorbis (video/intro.ogg). It plays once at startup while the
    /// loading thread runs, unless Extra Options' Intro Video is off. Only these skip it (user, 2026-12-29): Enter, Space,
    /// Escape, a click, a tap, the pad's Cross, Circle or Start, the TV remote's OK or Back (not Android's volume keys, etc.).
    /// When the video can't be read or decoded, or stalls, it is skipped at once. Then the loader comes up.
    /// A window narrower than 16:9 crops the video's sides (it fills the height); in a wider one it fills the height
    /// and its edge pixels are stretched past its sides.
    /// </summary>
    internal sealed class ConsoleIntroVideo : Widget, INavHandler
    {
        private const string VIDEO_PATH = "video/intro.ivf";

        private const string AUDIO_PATH = "video/intro.ogg";

        /// <summary>Longest wait for the first frame, and for the next one, before the video counts as failed.</summary>
        private const double STALL_SECONDS = 2.0;

        /// <summary>The fade to black at its end or when skipped (the loader then fades in, LoadingScreen.VIDEO_FADE_IN).</summary>
        private const double FADE_OUT_SECONDS = 0.25;

        /// <summary>When the fade out began (playback seconds; -1 before).</summary>
        private double mFadeStart = -1;

        private float mVolume;

        private static bool sPlayed;

        private readonly ThunderballApp mApp;

        private Av1Video mVideo;

        private SoundEffect mSound;

        private SoundEffectInstance mSoundInstance;

        private readonly Stopwatch mClock = new Stopwatch();

        private double mLastFrameTime;

        private bool mDone;

        private KeyboardState mPrevKeys;

        private readonly GamePadState[] mPrevPads = new GamePadState[4];

        private bool mPrevTvOk;

        private bool mFinished;

        /// <summary>Whether the video can be played here (the decoder loads and the file is there).</summary>
        public static bool CanPlay => ContentFS.Exists(VIDEO_PATH) && Av1Video.DecoderAvailable;

        /// <summary>Puts the video up at startup; false (nothing shown) when it is off, can't play or already played.</summary>
        public static bool Show(ThunderballApp theApp)
        {
            if (sPlayed || !theApp.mIntroVideo || DebugScript.Active || Environment.GetEnvironmentVariable("SEXY_DEBUG_SCRIPT") != null)
            {
                return false;
            }
            sPlayed = true;
            ConsoleIntroVideo aWidget = null;
            try
            {
                if (!CanPlay)
                {
                    return false;
                }
                aWidget = new ConsoleIntroVideo(theApp);
            }
            catch (Exception e)
            {
                Debug.Log(DebugType.Warn, "Intro video skipped: " + e.Message);
                aWidget?.Release();
                return false;
            }
            aWidget.Resize(0, 0, theApp.mWidth, theApp.mHeight);
            theApp.mWidgetManager.AddWidget(aWidget);
            theApp.mWidgetManager.SetFocus(aWidget);
            return true;
        }

        private ConsoleIntroVideo(ThunderballApp theApp)
        {
            mApp = theApp;
            mClip = false;
            mVideo = new Av1Video(ContentFS.ReadAllBytes(VIDEO_PATH));
            mVideo.Start();
            // What the loader starts with, made ready under the video: its song (no gap in it) and its backdrop.
            try
            {
                theApp.PreloadLoaderMusic();
                ConsoleMural.Prewarm();
            }
            catch (Exception e)
            {
                Debug.Log(DebugType.Warn, "Intro video preload: " + e.Message);
            }
            // (A missing or broken soundtrack only leaves the video silent.)
            try
            {
                mSound = LoadSound();
            }
            catch (Exception e)
            {
                Debug.Log(DebugType.Warn, "Intro video sound: " + e.Message);
            }
        }

        private static SoundEffect LoadSound()
        {
            if (!ContentFS.Exists(AUDIO_PATH))
            {
                return null;
            }
            using var aReader = new VorbisReader(ContentFS.OpenRead(AUDIO_PATH), true);
            if (aReader.Channels < 1 || aReader.Channels > 2)
            {
                return null;
            }
            float[] aSamples = new float[4096 * aReader.Channels];
            var aPcm = new System.Collections.Generic.List<byte>((int)(aReader.TotalSamples * aReader.Channels * 2));
            int aCount;
            while ((aCount = aReader.ReadSamples(aSamples, 0, aSamples.Length)) > 0)
            {
                for (int i = 0; i < aCount; i++)
                {
                    short aValue = (short)(Math.Clamp(aSamples[i], -1f, 1f) * short.MaxValue);
                    aPcm.Add((byte)aValue);
                    aPcm.Add((byte)(aValue >> 8));
                }
            }
            return new SoundEffect(aPcm.ToArray(), aReader.SampleRate, aReader.Channels == 1 ? AudioChannels.Mono : AudioChannels.Stereo);
        }

        /// <summary>The skip buttons pressed since the last update (polled, so no other key or button counts).</summary>
        private bool PollSkip(bool theFirst)
        {
            bool aSkip = false;
            KeyboardState aKeys = Keyboard.GetState();
            if (!theFirst)
            {
                aSkip |= Pressed(aKeys, Keys.Enter) || Pressed(aKeys, Keys.Space) || Pressed(aKeys, Keys.Escape);
            }
            mPrevKeys = aKeys;
            for (int i = 0; i < mPrevPads.Length; i++)
            {
                GamePadState aPad;
                try
                {
                    aPad = GamePad.GetState((PlayerIndex)i);
                }
                catch (Exception)
                {
                    continue;
                }
                if (!theFirst && aPad.IsConnected)
                {
                    aSkip |= Pressed(aPad, i, Buttons.A) || Pressed(aPad, i, Buttons.B) || Pressed(aPad, i, Buttons.Start);
                }
                mPrevPads[i] = aPad;
            }
            bool aTvOk = TvRemote.IsHeld(TvRemote.Key.Ok);
            aSkip |= !theFirst && aTvOk && !mPrevTvOk;
            mPrevTvOk = aTvOk;
            return aSkip;
        }

        private bool Pressed(KeyboardState theKeys, Keys theKey)
        {
            return theKeys.IsKeyDown(theKey) && !mPrevKeys.IsKeyDown(theKey);
        }

        private bool Pressed(GamePadState thePad, int theIndex, Buttons theButton)
        {
            return thePad.IsButtonDown(theButton) && !mPrevPads[theIndex].IsButtonDown(theButton);
        }

        public override void Update()
        {
            base.Update();
            if (mFinished)
            {
                return;
            }
            try
            {
                if (PollSkip(!mClock.IsRunning))
                {
                    mDone = true;
                }
                if (!mClock.IsRunning)
                {
                    mClock.Start();
                    if (mSound != null)
                    {
                        mSoundInstance = mSound.CreateInstance();
                        mVolume = mApp.mMusicEnabled ? (float)Math.Clamp(mApp.GetMusicVolume(), 0, 1) : 0f;
                        mSoundInstance.Volume = mVolume;
                        mSoundInstance.Play();
                    }
                }
                double aTime = mClock.Elapsed.TotalSeconds;
                if (mVideo.Update(aTime))
                {
                    mLastFrameTime = aTime;
                }
                // (An error ends it at once, without the fade.)
                if (mVideo.Failed || (mFadeStart < 0 && !mVideo.Finished && aTime - mLastFrameTime > STALL_SECONDS))
                {
                    Debug.Log(DebugType.Warn, "Intro video skipped: " + (mVideo.Failed ? "decode error" : "stalled"));
                    Finish();
                    return;
                }
                // Skipped, or near its end (the fade then ends with it): to black, the sound with it.
                if (mFadeStart < 0 && (mDone || aTime >= mVideo.Duration - FADE_OUT_SECONDS))
                {
                    mFadeStart = aTime;
                }
                if (mFadeStart >= 0)
                {
                    float aFade = FadeAmount(aTime);
                    if (mSoundInstance != null)
                    {
                        mSoundInstance.Volume = mVolume * (1.0f - aFade);
                    }
                    if (aFade >= 1.0f)
                    {
                        Finish();
                        return;
                    }
                }
            }
            catch (Exception e)
            {
                Debug.Log(DebugType.Warn, "Intro video skipped: " + e.Message);
                Finish();
                return;
            }
            MarkDirty();
        }

        private float FadeAmount(double theTime)
        {
            return mFadeStart < 0 ? 0.0f : (float)Math.Clamp((theTime - mFadeStart) / FADE_OUT_SECONDS, 0.0, 1.0);
        }

        public override void Draw(Graphics g)
        {
            TRect aWindow = ConsoleAspect.GetWindowRect();
            g.SetColor(Microsoft.Xna.Framework.Color.Black);
            g.FillRect(aWindow);
            Image anImage = mVideo?.Image;
            if (anImage == null || mFinished)
            {
                return;
            }
            int w = anImage.mWidth, h = anImage.mHeight;
            g.SetColor(Microsoft.Xna.Framework.Color.White);
            if (aWindow.mWidth * h < w * aWindow.mHeight)
            {
                // Narrower than the video: fill the height, crop the sides.
                int aSrcW = Math.Max(1, Math.Min(w, (int)Math.Round(aWindow.mWidth * h / (double)aWindow.mHeight)));
                g.DrawImage(anImage, aWindow, new TRect((w - aSrcW) / 2, 0, aSrcW, h));
                DrawFade(g, aWindow);
                return;
            }
            float aScale = Math.Min(aWindow.mWidth / (float)w, aWindow.mHeight / (float)h);
            int dw = (int)Math.Round(w * aScale), dh = (int)Math.Round(h * aScale);
            int dx = aWindow.mX + (aWindow.mWidth - dw) / 2, dy = aWindow.mY + (aWindow.mHeight - dh) / 2;
            int aRight = aWindow.mX + aWindow.mWidth, aBottom = aWindow.mY + aWindow.mHeight;
            g.DrawImage(anImage, new TRect(dx, dy, dw, dh), new TRect(0, 0, w, h));
            // The margins: the edge rows and columns stretched out, the corners' pixels in the corners.
            int aLeftW = dx - aWindow.mX, aRightW = aRight - (dx + dw), aTopH = dy - aWindow.mY, aBottomH = aBottom - (dy + dh);
            if (aLeftW > 0)
            {
                g.DrawImage(anImage, new TRect(aWindow.mX, dy, aLeftW, dh), new TRect(0, 0, 1, h));
            }
            if (aRightW > 0)
            {
                g.DrawImage(anImage, new TRect(dx + dw, dy, aRightW, dh), new TRect(w - 1, 0, 1, h));
            }
            if (aTopH > 0)
            {
                g.DrawImage(anImage, new TRect(aWindow.mX, aWindow.mY, aWindow.mWidth, aTopH), new TRect(0, 0, w, 1));
            }
            if (aBottomH > 0)
            {
                g.DrawImage(anImage, new TRect(aWindow.mX, dy + dh, aWindow.mWidth, aBottomH), new TRect(0, h - 1, w, 1));
            }
            DrawFade(g, aWindow);
        }

        private void DrawFade(Graphics g, TRect theWindow)
        {
            float aFade = FadeAmount(mClock.Elapsed.TotalSeconds);
            if (aFade > 0.0f)
            {
                g.SetColor(SexyUtil.MakeColor(0, (int)(aFade * 255)));
                g.FillRect(theWindow);
            }
        }

        public override void MouseDown(int x, int y, int theBtnNum, int theClickCount)
        {
            mDone = true;
        }

        public override void TouchBegan(_Touch touch)
        {
            mDone = true;
        }

        /// <summary>The menus' actions are taken (nothing else gets them) but only the remote's Back skips; the
        /// buttons are polled in Update.</summary>
        bool INavHandler.NavAction(NavAction theAction)
        {
            if (theAction == NavAction.Back && MenuNav.TvDevice)
            {
                mDone = true;
            }
            return true;
        }

        /// <summary>Stops the video and its sound, takes the screen down and brings up the loader (past its PopCap logo,
        /// which the video replaces).</summary>
        private void Finish()
        {
            if (mFinished)
            {
                return;
            }
            mFinished = true;
            Release();
            mApp.mWidgetManager.RemoveWidget(this);
            mApp.SafeDeleteWidget(this);
            mApp.ShowLoadingScreen(true);
        }

        private void Release()
        {
            try
            {
                mSoundInstance?.Stop();
                mSoundInstance?.Dispose();
                mSound?.Dispose();
            }
            catch (Exception)
            {
            }
            mSoundInstance = null;
            mSound = null;
            mVideo?.Dispose();
            mVideo = null;
        }

        public override void Dispose()
        {
            Release();
            base.Dispose();
        }
    }
}
#endif
