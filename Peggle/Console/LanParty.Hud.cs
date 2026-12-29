using System;

namespace Sexy
{
    /// <summary>
    /// Peg Party's HUD (the PS3's PeggleParty draw over its board: pods, viewer, results), drawn by a widget just in
    /// front of the board so the board alone can be blurred under it. The PS3 blurs the board while the round's
    /// results are up and while another player's board is being viewed (PeggleParty +0x2e2c / +0x2e3c faders,
    /// 0x63f9c's blur amount); the pods, the viewer and the results stay sharp on top.
    /// </summary>
    public static partial class LanParty
    {
        private static LanPartyHud sHud;

        /// <summary>The blur's amount (0..1): up while the results or the viewer are up, 0.04 a frame each way.</summary>
        private static float sBlur;

        private static void UpdateHud()
        {
            Board board = App.mBoard;
            bool want = OnBoard && board != null && board.mWidgetManager != null;
            if (!want) { RemoveHud(); return; }
            WidgetManager manager = board.mWidgetManager;
            if (sHud == null)
            {
                sHud = new LanPartyHud();
                manager.AddWidget(sHud);
            }
            if (sHud.mWidgetManager == null) manager.AddWidget(sHud);
            // Right in front of the board (dialogs stay above it). On iPhone in front of the board's DialWidget too,
            // which draws the gutters, the Ball-o-tron and the dial over the board (the pods stand on them).
#if PEGGLE_IPHONE
            Widget aUnder = board.mDialWidget?.mWidgetManager == manager ? board.mDialWidget : board;
#else
            Widget aUnder = board;
#endif
            if (manager.mWidgets.Find(aUnder)?.Next?.Value != sHud) manager.PutInfront(sHud, aUnder);
            sHud.Resize(0, 0, App.mWidth, App.mHeight);
            UpdateNotice();
            bool blur = sPhase == Phase.Results || sViewFade > 0 && sViewOpen;
            sBlur = blur ? Math.Min(1, sBlur + 0.04f) : Math.Max(0, sBlur - 0.04f);
        }

        /// <summary>A notice over play ("<name> has left the game."): shown 4 seconds, fading in and out.</summary>
        private static string sNotice;
        private static int sNoticeClock;
        private const int NOTICE_LIFE = 240;

        private static void PostNotice(string text) { sNotice = text; sNoticeClock = 0; }

        private static void UpdateNotice()
        {
            if (sNotice != null && ++sNoticeClock >= NOTICE_LIFE) sNotice = null;
        }

        /// <summary>The notice centred over the board, in the board's coordinates.</summary>
        private static void DrawNotice(Graphics g, Board board)
        {
            if (sNotice == null) return;
            int t = sNoticeClock;
            int a = Math.Clamp(Math.Min(t, NOTICE_LIFE - t) * 255 / 20, 0, 255);
            Font font = LanUi.F24;
            g.PushState();
            g.SetColorizeImages(true);
            g.SetColor(SexyUtil.MakeColor(0xffffff, a));
            Center(g, font, sNotice, board.mWidth / 2, 120, board.mWidth - 40);
            g.PopState();
        }

        internal static void RemoveHud()
        {
            var hud = sHud; sHud = null; sBlur = 0;
            if (hud?.mWidgetManager != null) hud.mWidgetManager.RemoveWidget(hud);
        }

        /// <summary>The HUD's draw: the blurred board under, then the pods and the rest, in the board's coordinates.</summary>
        internal static void DrawHud(Graphics g, LanPartyHud hud)
        {
            Board board = App.mBoard;
            if (!OnBoard || board == null) return;
            var boardG = g.Create();
            boardG.Translate(board.mX, board.mY);
            if (sBlur > 0) hud.DrawBlur(g, sBlur);
            DrawPartyHud(boardG, board);
            DrawNotice(boardG, board);
        }
    }

    /// <summary>The Party HUD's widget: draws nothing itself but LanParty.DrawHud; clicks go through.</summary>
    internal sealed class LanPartyHud : Widget
    {
        private LanUi.Dim mBackdrop;

        public LanPartyHud()
        {
            mMouseVisible = false;
            mNavIgnore = true;
            mClip = false;
            mHasTransparencies = true;
        }

        public override void Update()
        {
            base.Update();
            MarkDirty();
        }

        internal void DrawBlur(Graphics g, float amount)
        {
            mBackdrop ??= new LanUi.Dim();
            mBackdrop.Draw(g, this, amount);
        }

        public override void Draw(Graphics g)
        {
            if (LanUi.Capturing) return;
            LanParty.DrawHud(g, this);
        }

        public override void Dispose()
        {
            mBackdrop?.Dispose(); mBackdrop = null;
            base.Dispose();
        }
    }
}
