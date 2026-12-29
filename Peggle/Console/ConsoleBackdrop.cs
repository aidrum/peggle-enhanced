#if PEGGLE_CONSOLE
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Sexy
{
    // Capture the actual retained widgets below a modal, including parked parent panels.
    // A separable Gaussian keeps text in the foreground sharp and the mural alive.
    internal sealed class ConsoleBackdrop : IDisposable
    {
        internal static bool Capturing { get; private set; }

        /// <summary>
        /// Port addition: Extra Options' Disable Blur (ThunderballApp, "DisableBlur"; on by default on Android): what's
        /// behind a dialog is dimmed, as the dialogs without the blur dim it, instead of captured and blurred.
        /// </summary>
        internal static bool Disabled;
        private MemoryImage mScene, mPass, mOutput;
        private SpriteBatch mBatch;
        private BlendState mBlend;
        private static readonly int[] WEIGHTS = { 1, 8, 28, 56, 69, 56, 28, 8, 1 };

        internal void Draw(Graphics g, Widget owner, float opacity)
        {
            if (Capturing) return;
            if (Disabled)
            {
                TRect aWindow = ConsoleAspect.GetWindowRect();
                g.PushState();
                g.ClearClipRect();
                g.SetColor(SexyUtil.MakeColor(0, (int)(127 * Math.Clamp(opacity, 0, 1))));
                g.FillRect(aWindow.mX - g.mTransX, aWindow.mY - g.mTransY, aWindow.mWidth, aWindow.mHeight);
                g.PopState();
                return;
            }
            var app = GlobalStaticVars.gSexyAppBase;
            // Port (dynamic aspect): the window's whole drawn area, margins included, not just the 1186x668 game.
            TRect area = ConsoleAspect.GetWindowRect();
            int width = area.mWidth, height = area.mHeight;
            if (mScene != null && (mScene.mWidth != (width + 3) / 4 || mScene.mHeight != (height + 3) / 4))
            {
                mScene.Dispose(); mPass.Dispose(); mOutput.Dispose();
                mScene = null;
            }
            if (mScene == null)
            {
                mScene = Create((width + 3) / 4, (height + 3) / 4);
                mPass = Create(mScene.mWidth, mScene.mHeight);
                mOutput = Create(mScene.mWidth, mScene.mHeight);
            }
            if (mBatch == null)
            {
                mBatch = new SpriteBatch(g.GraphicsDevice);
                mBlend = new BlendState {
                    ColorSourceBlend = Blend.One, ColorDestinationBlend = Blend.One,
                    AlphaSourceBlend = Blend.One, AlphaDestinationBlend = Blend.One
                };
            }
            var manager = app.mWidgetManager;
            manager.FlushDeferredOverlayWidgets(int.MaxValue);
            // Graphics contexts are pooled; mDestImage is not part of CopyStateFrom.
            // Restore the device's actual target, rather than a stale pooled reference.
            var targets = g.GraphicsDevice.GetRenderTargets();
            var previous = targets.Length == 0 ? null : (RenderTarget2D)targets[0].RenderTarget;
            var previousGraphics = manager.mCurG;
            Graphics offscreen = Graphics.GetNew(mScene);
            offscreen.mClipRect = area;
            // Game coordinates: the area's top left to the capture's, scaled down to it.
            XnaTransform2D aTrans = new XnaTransform2D();
            aTrans.Translate(-area.mX, -area.mY);
            aTrans.Scale(mScene.mWidth / (float)width, mScene.mHeight / (float)height);
            Graphics.PushTransform(ref aTrans, true);
            Graphics.sCaptureTarget = offscreen.mDestImage;
            Graphics.sCaptureClip = area;
            Capturing = true;
            try
            {
                manager.mCurG = offscreen;
                bool drew = false;
                foreach (Widget widget in manager.mWidgets)
                {
                    if (widget == owner) break;
                    if (!widget.mVisible) continue;
                    ModalFlags flags = default;
                    manager.InitModalFlags(ref flags);
                    flags.mIsOver = true;
                    var child = Graphics.GetNew(offscreen);
                    child.Translate(widget.mX, widget.mY);
                    // (The board as it shows: PC Board Zoom.)
                    bool aZoomed = WidgetManager.PushScreenZoom(widget);
                    widget.DrawAll(flags, child);
                    if (aZoomed)
                    {
                        Graphics.PopTransform();
                    }
                    child.PrepareForReuse();
                    drew = true;
                }
                manager.FlushDeferredOverlayWidgets(int.MaxValue);
                if (!drew) ConsoleMural.Draw(offscreen);
            }
            finally
            {
                Capturing = false;
                Graphics.sCaptureTarget = null;
                manager.mCurG = previousGraphics;
                Graphics.PopTransform();
                offscreen.EndFrame();
            }
            Blur(g, mScene, mPass, true);
            Blur(g, mPass, mOutput, false);
            g.SetRenderTarget(previous);
            // A subsequent viewport may call ClearClipRect on this pooled context.
            // Do not let it inherit the quarter-resolution capture's bounds.
            offscreen.mDestImage = null;
            offscreen.PrepareForReuse();
            g.PushState();
            g.ClearClipRect();
            g.SetDrawMode(Graphics.DrawMode.DRAWMODE_NORMAL);
            g.SetColorizeImages(true);
            g.SetColor(SexyUtil.MakeColor(0xffffff, (int)(255 * Math.Clamp(opacity, 0, 1))));
            g.DrawImage(mOutput, area.mX - g.mTransX, area.mY - g.mTransY, width, height);
            g.PopState();
        }

        private static MemoryImage Create(int width, int height)
        {
            var image = new MemoryImage(); image.Create(width, height); return image;
        }

        private void Blur(Graphics g, MemoryImage source, MemoryImage destination, bool horizontal)
        {
            g.GraphicsDevice.SetRenderTarget(destination.RenderTarget);
            g.GraphicsDevice.Clear(Color.Transparent);
            mBatch.Begin(SpriteSortMode.Deferred, mBlend, SamplerState.LinearClamp);
            var rect = new Rectangle(0, 0, source.mWidth, source.mHeight);
            for (int i = -4; i <= 4; i++)
            {
                int weight = WEIGHTS[i + 4];
                mBatch.Draw(source.Texture, rect,
                    new Rectangle(horizontal ? i : 0, horizontal ? 0 : i, source.mWidth, source.mHeight),
                    new Color(weight, weight, weight, weight));
            }
            mBatch.End();
        }

        public void Dispose()
        {
            mScene?.Dispose(); mPass?.Dispose(); mOutput?.Dispose(); mBatch?.Dispose(); mBlend?.Dispose();
        }
    }
}
#endif
