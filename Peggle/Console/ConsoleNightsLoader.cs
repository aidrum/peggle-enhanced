#if PEGGLE_CONSOLE
using System.Collections.Generic;

namespace Sexy
{
    /// <summary>
    /// PS3 NightsLoader: constructor 0x390504, draw 0x38fa5c, update 0x38fc44,
    /// load thread 0x38fcf4. A modal loading message and mirrored corner Jimmy over
    /// the existing mural, loading NightsPDLC_Loading, MainMenu and Trophy, then
    /// returning to the menu. Enhanced stages GPU uploads on its graphics thread.
    /// The PS3's separate NightsMenu and its mural transition remain deferred.
    /// </summary>
    internal sealed class ConsoleNightsLoader : ThunderDialog, INavHandler
    {
        private readonly ThunderballApp mApp;
        private readonly Queue<string> mImages = new Queue<string>();
        private readonly Image mJimmy;
        private bool mFinished;

        internal static bool TryShow(ThunderballApp app)
        {
            if (!app.mNightsMode || app.mConsoleNightsResourcesReady) return false;
            if (app.GetDialog(DialogId.DIALOG_CONSOLE_NIGHTS_LOADER) == null)
            {
                app.CleanupScreens(true, true);
                var loader = new ConsoleNightsLoader(app);
                loader.Resize(0, 0, app.mWidth, app.mHeight);
                app.AddDialog(DialogId.DIALOG_CONSOLE_NIGHTS_LOADER, loader);
            }
            return true;
        }

        /// <summary>
        /// Port: loads the Nights images at once, on the game thread, with no loader shown; the game freezes for a
        /// moment, as the other editions do when the Menu Theme option switches the look (user, 2026-12-11).
        /// </summary>
        internal static void LoadNow(ThunderballApp app)
        {
            if (!app.mNightsMode || app.mConsoleNightsResourcesReady) return;
            foreach (string id in GetUnloadedImages()) ConsoleRes.GetImage(id);
            app.mConsoleNightsResourcesReady = true;
        }

        internal ConsoleNightsLoader(ThunderballApp app)
            : base(DialogId.DIALOG_CONSOLE_NIGHTS_LOADER, true, "", "", "", 0)
        {
            mApp = app;
            mJimmy = ConsoleRes.GetImage("IMAGE_JIMMY");
            ConsoleMural.SetMode(ConsoleMural.MODE_LOADER);
            foreach (string id in GetUnloadedImages()) mImages.Enqueue(id);
        }

        /// <summary>The ids of the groups' images not loaded yet (also warmed by the PC Nights intro at boot).</summary>
        internal static List<string> GetUnloadedImages()
        {
            var result = new List<string>();
            foreach (string group in new[] { "NightsPDLC_Loading", "NightsPDLC_MainMenu", "NightsPDLC_Trophy" })
                result.AddRange(ConsoleRes.GetUnloadedImages(group));
            return result;
        }

        public override void Update()
        {
            base.Update();
            ConsoleMural.Update();
            MarkDirty();
            if (mFinished) return;
            // Give the native loading label a frame before starting resource uploads.
            if (mUpdateCnt < 2) return;
            if (mImages.Count > 0)
            {
                ConsoleRes.GetImage(mImages.Dequeue());
                return;
            }
            mFinished = true;
            mApp.mConsoleNightsResourcesReady = true;
            mApp.KillDialog(mId);
            mApp.ShowMainMenu();
        }

        public override void Draw(Graphics g)
        {
            ConsoleMural.Draw(g);
            g.PushState();
            g.SetColorizeImages(false);
            // Native draw (0x38fa5c): right = 943 wide-screen, 800 at 4:3 (slid between by aspect), Jimmy's right
            // edge = right + 40, baseline 570, bottom 634, all in the 1186x668 screen's coordinates.
            int aRight = ConsoleAspect.Lerp(800, 943);
            if (mJimmy != null)
            {
                g.DrawImageMirror(mJimmy, aRight - mJimmy.mWidth + 40, 634 - mJimmy.mHeight);
                Font font = Res.FONT_OVERLOAD24OUTLINE;
                if (font != null)
                {
                    string text = SexyAppBase.Loc("Loading...");
                    g.SetFont(font); g.SetColor(SexyUtil.MakeColor(0xffffff));
                    g.DrawString(text, aRight - font.StringWidth(text) - mJimmy.mWidth - 10, 570);
                }
            }
            g.PopState();
        }

        bool INavHandler.NavAction(NavAction action) => true;
    }

    public partial class ThunderballApp
    {
        internal bool mConsoleNightsResourcesReady;
    }
}
#endif
