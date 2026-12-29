#if PEGGLE_CONSOLE
using System.Collections.Generic;

namespace Sexy
{
    /// <summary>
    /// Port addition (Console edition): the console's main menu (MainMenu, ctor 0x37801c, update 0x37a384, draw
    /// 0x3778fc) and its Single Player menu (SPMenu, ctor 0x3f643c, update 0x3f5df8), as two pages of one screen
    /// over the mural (ConsoleMural): the top page on the loader's panel, the Single Player page on Bjorn's.
    /// The top page has the console's six slots: Single Player, Multi Player, Leaderboards, Achievements, Help &amp;
    /// Options and Download Content. This port has no online play, achievements or store, so those slots open the
    /// port's local versions instead: Duel, Stats/Trophies, Replays and More Games. Quit is added at the bottom.
    /// The Single Player page has Adventure, Quick Play, Master Duel, Challenge and a Back button for
    /// the mouse (the pad uses B). Multi Player has Same Device Duel (the PS3's Same Console Duel) and LAN Duel.
    /// </summary>
    /// <summary>Port addition: the player panel's "Not You?" link, lit while a pad selects it (the panel draws the frame).</summary>
    internal sealed class ConsoleUserLink : HyperlinkWidget
    {
        public ConsoleUserLink(int theId, ButtonListener theListener) : base(theId, theListener)
        {
        }

        public override void Draw(Graphics g)
        {
            // With a pad the panel shows "Press {Triangle}" in its place (MainMenu.DrawUserPanel).
            if (!MenuNav.ControllerActive)
            {
                base.Draw(g);
            }
        }
    }

    public partial class MainMenu
    {
        private const int MAINMENU_SINGLE_PLAYER = 100;

        private const int MAINMENU_BACK = 101;

        /// <summary>The top page's Multi Player (the PS3's MPMenu); Same Device Duel is MAINMENU_DUEL.</summary>
        private const int MAINMENU_MULTI_PLAYER = 102;

        /// <summary>The PS3 Online Peg Party slot, adapted to LAN.</summary>
        public const int MAINMENU_ONLINE_PARTY = 103;

        private const int MAINMENU_ONLINE_DUEL = 104;

        /// <summary>The LAN Duel button (the PS3's Online Duel slot), for returning to it.</summary>
        public const int MAINMENU_LAN_DUEL = MAINMENU_ONLINE_DUEL;

        /// <summary>Port addition: the Multi Player page's Back, for the mouse and touch (the pad uses B).</summary>
        private const int MAINMENU_MP_BACK = 105;

        /// <summary>The Single Player page's Master Duel (SPMenu's third slot): a Duel against a computer master.</summary>
        public const int MAINMENU_MASTER_DUEL = 106;

        /// <summary>
        /// The Duel being played is Master Duel (Single Player: you against a computer master, the PS3's game mode 3
        /// with +0xd00 = 1), not Same Device Duel (Multi Player, +0xd00 = 2). Set by the menu button that starts it and
        /// kept while the Duel goes on (its replays and level changes).
        /// </summary>
        public static bool sConsoleMasterDuel;

        /// <summary>A Master Duel is on (not Same Device Duel, nor a LAN duel).</summary>
        public static bool IsConsoleMasterDuel(ThunderballApp theApp)
        {
            return theApp.mGameMode == GameMode.GAMEMODE_DUEL && sConsoleMasterDuel && !LanDuel.Active;
        }

        private BigMenuButton mMasterDuelButton;

        /// <summary>The pages (mConsolePage).</summary>
        public const int CONSOLE_PAGE_TOP = 0;

        public const int CONSOLE_PAGE_SINGLE = 1;

        public const int CONSOLE_PAGE_MULTI = 2;

        /// <summary>MPMenu's column (0x37be74): x 0x1d0, the first row at y 0x9a, each next a button's height + 5 below.</summary>
        private const int CONSOLE_MP_X = 0x1d0;

        private const int CONSOLE_MP_Y = 0x9a;

        /// <summary>The columns: x 750 and 788 at 16:9, 668 and 658 at 4:3 (0x37a384, 0x3f5df8), rows 70 px apart.</summary>
        private static int CONSOLE_TOP_X => ConsoleAspect.Lerp(0x29c, 0x2ee);

        private const int CONSOLE_TOP_Y = 0x59;

        private static int CONSOLE_SP_X => ConsoleAspect.Lerp(0x292, 0x454 - BigMenuButton.WIDTH);

        private const int CONSOLE_SP_Y = 0xd6;

        private const int CONSOLE_ROW = 0x46;

        private BigMenuButton mSinglePlayerButton;

        private BigMenuButton mBackButton;

        private BigMenuButton[] mTopButtons;

        private BigMenuButton[] mSPButtons;

        private BigMenuButton mMultiPlayerButton;

        /// <summary>The Multi Player page, top down: Online Peg Party, LAN Duel, Same Device Duel (mDuelButton).</summary>
        private BigMenuButton[] mMPButtons;

        /// <summary>
        /// Port addition: Back at the foot of the Multi Player page, shown only with the mouse or touch (as the level
        /// select's Random and Back), since that page has no Back in its column as Single Player has.
        /// </summary>
        private BigMenuButton mMPBackButton;

        private ConsoleTooltip mConsoleTip;

        private bool mConsoleTipWasModal;

        /// <summary>The page shown: CONSOLE_PAGE_TOP, _SINGLE or _MULTI.</summary>
        private int mConsolePage;

        /// <summary>
        /// Where the next main menu opens: B on the level select goes back to the menu it came from (0x29d0a8),
        /// the Single Player page for Quick Play and Challenge. The button to select there, or -1.
        /// </summary>
        public static int sConsoleReturnPage;

        public static int sConsoleReturnButton = -1;

        private BigMenuButton MakeBig(int theId, string theLabel, string theTip, int theOrder)
        {
            BigMenuButton aButton = new BigMenuButton(theId, this, theLabel, theOrder);
            aButton.SetFont(Res.FONT_OVERLOAD24OUTLINE);
            aButton.mTipKey = theTip;
            AddWidget(aButton);
            return aButton;
        }

        /// <summary>Makes the console's buttons (the ctor's part from the buttons to the menu's music).</summary>
        private void CreateConsole()
        {
            ConsoleRes.LoadGroup("MainMenu");
            mSinglePlayerButton = MakeBig(MAINMENU_SINGLE_PLAYER, "Single Player", "main_menu_sp_tip", 0);
            mMultiPlayerButton = MakeBig(MAINMENU_MULTI_PLAYER, "Multi Player", "main_menu_mp_tip", 1);
            mStatsButton = MakeBig(MAINMENU_STATS, "Stats", "sp_menu_stats_tip", 2);
            mReplaysButton = MakeBig(MAINMENU_REPLAYS, "Replays", null, 3);
            mOptionsButton = MakeBig(MAINMENU_OPTIONS, "Help & Options", "main_menu_options_tip", 4);
            mMoreGamesButton = MakeBig(MAINMENU_MORE_GAMES, "More Games", "main_menu_download_tip", 5);
            mQuitButton = MakeBig(MAINMENU_QUIT, "Quit", "main_menu_quit_tip", 6);
            mTopButtons = new[]
            {
                mSinglePlayerButton, mMultiPlayerButton, (BigMenuButton)mStatsButton, (BigMenuButton)mReplaysButton,
                (BigMenuButton)mOptionsButton, (BigMenuButton)mMoreGamesButton, (BigMenuButton)mQuitButton,
            };
            mAdventureButton = MakeBig(MAINMENU_ADVENTURE, "Adventure", "sp_menu_adventure_tip", 0);
            mQuickPlayButton = MakeBig(MAINMENU_QUICKPLAY, "Quick Play", "sp_menu_quick_tip", 1);
            // SPMenu's order (0x3f643c): Adventure, Quick Play, Master Duel, Challenge.
            mMasterDuelButton = MakeBig(MAINMENU_MASTER_DUEL, "Master Duel", "sp_menu_duel_tip", 2);
            mChallengeButton = MakeBig(MAINMENU_CHALLENGE, "Challenge", "sp_menu_challenge_tip", 3);
            mBackButton = MakeBig(MAINMENU_BACK, "Back", null, 4);
            mSPButtons = new[]
            {
                (BigMenuButton)mAdventureButton, (BigMenuButton)mQuickPlayButton, mMasterDuelButton,
                (BigMenuButton)mChallengeButton, mBackButton,
            };
            // The PS3's MPMenu (ctor 0x37c114's caller): its "Xbox LIVE" Party and Duel are the PS3 table's "Online Peg
            // Party" and "Online Duel"; both use LAN here. Same Device Duel is selected first.
            BigMenuButton anOnlineParty = MakeBig(MAINMENU_ONLINE_PARTY, "LAN Peg Party", "party_tooltip", 0);
            // Port: the PS3's Online Duel slot is the LAN Duel (references/PeggleConsole/LAN_DUEL_PLAN.md).
            BigMenuButton anOnlineDuel = MakeBig(MAINMENU_ONLINE_DUEL, "LAN Duel", "lan_duel_tooltip", 1);
            mDuelButton = MakeBig(MAINMENU_DUEL, "Same Device Duel", "duel_tooltip", 2);
            mMPButtons = new[] { anOnlineParty, anOnlineDuel, (BigMenuButton)mDuelButton };
            mMPBackButton = BigMenuButton.MakeDialogButton(MAINMENU_MP_BACK, this, "Back");
            mMPBackButton.mNavIgnore = true;
            mMPBackButton.SetVisible(false);
            AddWidget(mMPBackButton);
            mConsoleTip = new ConsoleTooltip();
            AddWidget(mConsoleTip);
            PlaceConsoleColumns();

            mChangeUserLink = new ConsoleUserLink(MAINMENU_CHANGE_USER, this);
            mChangeUserLink.SetFont(Res.FONT_OVERLOAD16OUTLINE);
            mChangeUserLink.mColor = SexyUtil.MakeColor(0xffffff);
            mChangeUserLink.mOverColor = SexyUtil.MakeColor(0xfff600);
            mChangeUserLink.mDoFinger = true;
            // The PC's wording (the console had no such link).
            mChangeUserLink.mLabel = SexyAppBase.Loc("Not You? Click Here");
            mChangeUserLink.mUnderlineSize = 1;
            mChangeUserLink.mUnderlineOffset = 1;
            // Not in the pad's selection: Triangle opens the player selector from anywhere on the top page (user,
            // 2026-12-10); the mouse still clicks the link.
            mChangeUserLink.mNavIgnore = true;
            PlaceConsoleColumns();
            mChangeUserLink.SetVisible(true);
            AddWidget(mChangeUserLink);

            mApp.PlayMainMenuMusic(MusicNights, mWoW);
            mIntF0 = 0;
            mLastLevel = 0;
            mLastStage = 0;
            mNightsLastStage = 0xb;
            mNightsLastLevel = 0;
            ShowConsolePage(sConsoleReturnPage, false);
            if (sConsoleReturnButton >= 0 && MenuNav.ControllerActive)
            {
                foreach (BigMenuButton aButton in ConsolePageButtons)
                {
                    if (aButton.mId == sConsoleReturnButton)
                    {
                        MenuNav.Select(new NavTarget(aButton));
                    }
                }
            }
            sConsoleReturnPage = 0;
            sConsoleReturnButton = -1;
        }

        /// <summary>Shows a page: its buttons come in again and the mural pans to its panel.</summary>
        private void ShowConsolePage(int thePage, bool thePlaySound)
        {
            ConsoleUISounds.ResetSelection();
            mConsolePage = thePage;
            BigMenuButton[] aShown = PageButtons(thePage);
            foreach (BigMenuButton[] aPage in new[] { mTopButtons, mSPButtons, mMPButtons })
            {
                if (aPage != aShown)
                {
                    foreach (BigMenuButton aButton in aPage)
                    {
                        aButton.SetVisible(false);
                    }
                }
            }
            for (int i = 0; i < aShown.Length; i++)
            {
                aShown[i].SetVisible(true);
                // The factory's id is the order: 0.. on the top page and Multi Player, 1.. on Single Player (0x3f643c).
                aShown[i].Restart(thePage == CONSOLE_PAGE_SINGLE ? i + 1 : i);
                aShown[i].mSelectionPitch = i * 2;
            }
            if (!thePlaySound)
            {
                // Opening on a page (the menu made afresh): no slide.
                mPageSlide = PageSlidePos(thePage);
            }
            mChangeUserLink.SetVisible(ShowsUserPanel);
            ConsoleMural.SetMode(thePage == CONSOLE_PAGE_SINGLE ? ConsoleMural.MODE_SINGLE
                : thePage == CONSOLE_PAGE_MULTI ? ConsoleMural.MODE_MULTI : ConsoleMural.MODE_LOADER);
            // The tip's place is the page's (MPMenu's below its buttons, 0x37cdb8).
            if (thePage == CONSOLE_PAGE_MULTI) mConsoleTip.Place(0x122, 0x140, true);
            else if (mExtreme) mConsoleTip.PlaceExtreme();
            else mConsoleTip.Place(0xf0, 0x50);
            if (thePage == CONSOLE_PAGE_TOP) mConsoleTip.HideTip();
            else mConsoleTip.SetTip(PageDefault(thePage).mTipKey, true);
            // The console plays SOUND_SCREEN_MOVE here, which isn't in the converted set; the button's click plays.
            if (MenuNav.ControllerActive)
            {
                MenuNav.Select(new NavTarget(PageDefault(thePage)));
            }
        }

        private BigMenuButton[] PageButtons(int thePage)
        {
            return thePage == CONSOLE_PAGE_SINGLE ? mSPButtons : thePage == CONSOLE_PAGE_MULTI ? mMPButtons : mTopButtons;
        }

        /// <summary>The button a page selects first: its first, Multi Player's Same Device Duel (MPMenu +0xa4).</summary>
        private BigMenuButton PageDefault(int thePage)
        {
            return thePage == CONSOLE_PAGE_MULTI ? (BigMenuButton)mDuelButton : PageButtons(thePage)[0];
        }

        /// <summary>Where a page is in the slide: Multi Player left of the top page (-1), Single Player right (1).</summary>
        private static float PageSlidePos(int thePage)
        {
            return thePage == CONSOLE_PAGE_MULTI ? -1 : thePage == CONSOLE_PAGE_SINGLE ? 1 : 0;
        }

        /// <summary>The page buttons; false for the rest, which the shared switch handles.</summary>
        private bool ConsoleButtonDepress(int theId)
        {
            switch (theId)
            {
                case MAINMENU_SINGLE_PLAYER:
                    ShowConsolePage(CONSOLE_PAGE_SINGLE, true);
                    return true;
                case MAINMENU_MULTI_PLAYER:
                    ShowConsolePage(CONSOLE_PAGE_MULTI, true);
                    return true;
                case MAINMENU_BACK:
                case MAINMENU_MP_BACK:
                    ShowConsolePage(CONSOLE_PAGE_TOP, true);
                    return true;
                case MAINMENU_ONLINE_PARTY:
                    sConsoleMasterDuel = false;
                    LanParty.ShowMenu();
                    return true;
                case MAINMENU_ONLINE_DUEL:
                    // The LAN Duel (Console/LanDuel.cs).
                    sConsoleMasterDuel = false;
                    LanDuel.ShowMenu();
                    return true;
                case MAINMENU_MASTER_DUEL:
                    // The shared Duel start (MAINMENU_DUEL), as a Master Duel.
                    sConsoleMasterDuel = true;
                    mApp.mGameMode = GameMode.GAMEMODE_DUEL;
                    mRandomLevel = mMasterDuelButton.mTouchCancelled;
                    if (!mApp.CheckSaveGame(true, false))
                    {
                        StartGame();
                    }
                    return true;
                case MAINMENU_DUEL:
                    // Same Device Duel: the shared switch starts it.
                    sConsoleMasterDuel = false;
                    return false;
            }
            return false;
        }

        /// <summary>
        /// The two button columns (and the change-user link under the top one), placed every update as the console's
        /// are (0x37a384, 0x3f5df8), so they follow the window's aspect.
        /// </summary>
        private void PlaceConsoleColumns()
        {
            int aTopX = CONSOLE_TOP_X;
            for (int i = 0; i < mTopButtons.Length; i++)
            {
                mTopButtons[i].Resize(aTopX, CONSOLE_TOP_Y + CONSOLE_ROW * i, BigMenuButton.WIDTH, BigMenuButton.HEIGHT);
            }
            int aSPX = CONSOLE_SP_X;
            for (int i = 0; i < mSPButtons.Length; i++)
            {
                mSPButtons[i].Resize(aSPX, CONSOLE_SP_Y + CONSOLE_ROW * i, BigMenuButton.WIDTH, BigMenuButton.HEIGHT);
            }
            for (int i = 0; i < mMPButtons.Length; i++)
            {
                mMPButtons[i].Resize(CONSOLE_MP_X, CONSOLE_MP_Y + (BigMenuButton.HEIGHT + 5) * i, BigMenuButton.WIDTH, BigMenuButton.HEIGHT);
            }
            if (mMPBackButton != null)
            {
                // Under the column, at the screen's foot (the level select's Back size), moving with the page as it slides.
                const int BACK_W = 0x91;
                mMPBackButton.Resize(CONSOLE_MP_X + (BigMenuButton.WIDTH - BACK_W) / 2 + Page2X, mHeight - mMPBackButton.mHeight - 12,
                    BACK_W, mMPBackButton.mHeight);
                // Shown on the Multi Player page, and while it slides away, with a pointer only.
                mMPBackButton.SetVisible(!MenuNav.ControllerActive && (mConsolePage == CONSOLE_PAGE_MULTI || mPageSlide < 0));
            }
            if (mChangeUserLink != null)
            {
                // In the player panel, at its foot.
                TRect aPanel = GetUserPanelRect();
                int aLinkW = mChangeUserLink.mFont.StringWidth(mChangeUserLink.mLabel);
                int aLinkH = mChangeUserLink.mFont.GetHeight();
                mChangeUserLink.Resize(aPanel.mX + (aPanel.mWidth - aLinkW) / 2, aPanel.mY + aPanel.mHeight - USER_PANEL_PAD - aLinkH,
                    aLinkW, aLinkH);
            }
        }

        /// <summary>
        /// Port addition: the player panel (the welcome, the player's name and "Not You? Click Here"), at the bottom
        /// left of the top page. The console has none (its profile is the console's); the mobile and PC menus greet
        /// the player in Bjorn's speech bubble.
        /// </summary>
        private const int USER_PANEL_W = 360;

        private const int USER_PANEL_H = 140;

        private const int USER_PANEL_PAD = 22;

        private bool ShowsUserPanel => System.Math.Abs(mPageSlide) < 1 && mApp.mPlayerInfo != null && mApp.mPlayerInfo.mName.Length != 0;

        /// <summary>
        /// Port: the pages' slide, 0 the top page shown to 1 Single Player. On the PS3 the two are screens of their
        /// own, switched by the screen mover (0x29d0a8 moves the main menu out left, type 1, and SPMenu in from the
        /// right; ShowMainMenu 0x2899c8 the other way, type 2): 20 frames, linear (0x2a8768). The buttons keep their
        /// own entrance (BigMenuButton); the rest of each page (the logo, the player panel, Single Player's title bar)
        /// slides with it.
        /// </summary>
        private float mPageSlide;

        /// <summary>How far a page slides: off the screen, or the window where it is wider.</summary>
        private float PageSlideWidth => System.Math.Max(mWidth, ConsoleAspect.GetWindowRect().mWidth);

        /// <summary>The top page's x offset (0 shown, off to the left on Single Player).</summary>
        private int Page0X => (int)(-mPageSlide * PageSlideWidth);

        /// <summary>The Single Player page's x offset (0 shown, off to the right on the top page).</summary>
        private int Page1X => (int)((1 - mPageSlide) * PageSlideWidth);

        /// <summary>The Multi Player page's x offset (0 shown, off to the left on the top page).</summary>
        private int Page2X => (int)((-1 - mPageSlide) * PageSlideWidth);

        /// <summary>
        /// The panel's place: its art's left edge (2 px into dialogbox_plain) under the Peggle logo's (1 px into
        /// peggleloader, drawn at 0xd0), at any aspect (user, 2026-12-10; that's inside the 4:3 view already); its foot
        /// 12 above the controller bar's place (71 tall), whether or not that shows.
        /// </summary>
        private TRect GetUserPanelRect()
        {
            const int aX = 0xd0 + 1 - 2;
            return new TRect(aX + Page0X, mHeight - 71 - 12 - USER_PANEL_H, USER_PANEL_W, USER_PANEL_H);
        }

        private void UpdateUserPanel()
        {
            mChangeUserLink.SetVisible(ShowsUserPanel);
        }

        private void DrawUserPanel(Graphics g)
        {
            if (!ShowsUserPanel)
            {
                return;
            }
            TRect aPanel = GetUserPanelRect();
            // (Unclipped, so it slides out through a wide window's margin.)
            g = g.Create();
            g.ClearClipRect();
            g.PushState();
            g.SetColorizeImages(false);
            // The console dialog box without its title strip: its bottom half mirrored over the top
            // (dialogbox_plain, made from dialogbox by tools/build_console_plain_box.py).
            BigMenuButton.DrawStretchedBox(g, aPanel, ConsoleRes.GetImageByPath("images/dialog/dialogbox_plain"));
            if (MenuNav.ControllerActive)
            {
                // In the link's place, with the pad's Triangle (Y) drawn as its button.
                Font aLinkFont = mChangeUserLink.mFont;
                string aPrompt = SexyAppBase.Loc("Not You? Press {Triangle}");
                g.SetFont(aLinkFont);
                g.SetColor(SexyUtil.MakeColor(0xffffff));
                InputText.Draw(g, aPrompt, aPanel.mX + (aPanel.mWidth - InputText.Width(aLinkFont, aPrompt)) / 2,
                    mChangeUserLink.mY + aLinkFont.GetAscent());
            }
            // The mobile menu's greeting (MainMenu.DrawSpeechBubble): "Welcome to Peggle," for a new player.
            PlayerInfo aPlayer = mApp.mPlayerInfo;
            string aGreeting = aPlayer.GetmLastStageStage() < 0 ? SexyAppBase.Loc("Welcome to Peggle,") : SexyAppBase.Loc("Welcome Back,");
            Font aSmall = Res.FONT_OVERLOAD16OUTLINE;
            g.SetFont(aSmall);
            g.SetColor(SexyUtil.MakeColor(0xffffff));
            int y = aPanel.mY + USER_PANEL_PAD + aSmall.GetAscent() - aSmall.GetAscentPadding();
            g.DrawString(aGreeting, aPanel.mX + (aPanel.mWidth - aSmall.StringWidth(aGreeting)) / 2, y);
            string aName = aPlayer.mName + SexyAppBase.Loc("!");
            Font aBig = Res.FONT_OVERLOAD24OUTLINE;
            int aNameW = aBig.StringWidth(aName);
            float aScale = System.Math.Min(1.0f, (aPanel.mWidth - 40) / (float)System.Math.Max(1, aNameW));
            int aCX = aPanel.mX + aPanel.mWidth / 2;
            y += aSmall.GetHeight() - aSmall.GetAscent() + 6 + aBig.GetAscent() - aBig.GetAscentPadding();
            BigMenuButton.PushScale(g, aScale, aScale, aCX, y);
            g.SetFont(aBig);
            g.SetColor(SexyUtil.MakeColor(0xfff600));
            g.DrawString(aName, aCX - aNameW / 2, y);
            Graphics.PopTransform();
            g.PopState();
        }

        private void UpdateConsole()
        {
            ConsoleMural.Update();
            float aStep = 1.0f / WidgetMover.FRAMES;
            float aSlideTo = PageSlidePos(mConsolePage);
            mPageSlide = mPageSlide < aSlideTo ? System.Math.Min(aSlideTo, mPageSlide + aStep)
                : System.Math.Max(aSlideTo, mPageSlide - aStep);
            UpdateUserPanel();
            PlaceConsoleColumns();
            UpdateConsoleLocks();
            UpdateConsoleNightsLogo();
            if (mConsolePage != CONSOLE_PAGE_TOP)
            {
                if (mApp.GetDialogCount() != 0 || mApp.mHelpScreen != null)
                {
                    mConsoleTipWasModal = true;
                    mConsoleTip.SetVisible(false);
                }
                else
                {
                    if (mConsoleTipWasModal) { mConsoleTipWasModal = false; mConsoleTip.SetTip(PageDefault(mConsolePage).mTipKey, true); }
                    BigMenuButton shown = null;
                    foreach (BigMenuButton button in ConsolePageButtons)
                        if (MenuNav.Active ? MenuNav.Selected.mWidget == button : button.mIsOver) { shown = button; break; }
                    if (shown != null) mConsoleTip.SetTip(shown.mTipKey);
                }
            }
            MarkDirty();
        }

        /// <summary>The Nights logo's glow is on (PS3 BigNightsButton +0x394, pushed to its parent's +0x350).</summary>
        private bool mNightsLogoLit;

        /// <summary>Updates until the glow toggles (+0x398).</summary>
        private int mNightsLogoTimer;

        /// <summary>Updates left in the flicker burst (+0x3d0).</summary>
        private int mNightsLogoBurst;

        /// <summary>
        /// The flicker runs only on the Nights menu's top page with nothing over it (user, 2026-12-10): a page slide, a
        /// dialog (options, scores, change user...) or the help screen pauses it, the glow held on as the PS3 holds it.
        /// </summary>
        private bool ConsoleNightsLogoActive => mApp.mNightsMode && mConsolePage == 0 && mPageSlide == 0 &&
            mApp.GetDialogCount() == 0 && mApp.mHelpScreen == null && !ConsoleScreenOver;

        /// <summary>A screen that opens over the menu (which stays, updating, under it): the trophy rooms and the like.</summary>
        private bool ConsoleScreenOver => mApp.mTrophyRoom != null || mApp.mProgressScreen != null ||
            mApp.mTrophyScreen != null || mApp.mAdventureScreen != null || mApp.mLevelScreen != null ||
            mApp.mMoreGamesScreen != null;

        /// <summary>
        /// PS3 BigNightsButton::Update (0x2dae88), Nights DLC branch (app +0x1102, always so here): the logo stays lit
        /// 400-599 updates, then goes out with SOUND_NEON_FLICKER and, for a 30-update burst, toggles every 10-19
        /// updates; when the burst is over the next lighting is a long one again. (Without the DLC it blinks slowly,
        /// 50-99 updates each way, which this port never shows.)
        /// </summary>
        /// <summary>
        /// SPMenu/MPMenu's update (0x3f5f30, 0x390f30): the modes still locked get the locked button (grey, the padlock,
        /// button+0x348), set again every update. Port: by Enhanced's own unlocks, the ones their presses check
        /// (MainMenu.StartGame, MAINMENU_CHALLENGE): Duel after Stage 1 of either Adventure, Challenge after either's win.
        /// </summary>
        private void UpdateConsoleLocks()
        {
            PlayerInfo aPlayer = mApp.mPlayerInfo;
            bool anOpen = aPlayer == null || PlayerInfo.gDebugUnlockAll;
            bool aDuelLocked = !anOpen && aPlayer.mMaxStage < 1 && aPlayer.mNightsMaxStage < 0xc;
            bool aChallengeLocked = !anOpen && aPlayer.mAdventureWins < 1 && aPlayer.mNightsAdventureWins < 1;
            mMasterDuelButton.mLocked = aDuelLocked;
            ((BigMenuButton)mDuelButton).mLocked = aDuelLocked;
            ((BigMenuButton)mChallengeButton).mLocked = aChallengeLocked;
        }

        private void UpdateConsoleNightsLogo()
        {
            if (!ConsoleNightsLogoActive)
            {
                // Port: paused, lit; back on the page it runs from a new lit spell (not straight into a flicker).
                mNightsLogoLit = true;
                mNightsLogoBurst = 0;
                mNightsLogoTimer = 0;
                return;
            }
            if (mNightsLogoLit && mNightsLogoTimer == 0)
            {
                mNightsLogoTimer = System.Math.Abs(SexyUtil.Rand()) % 200 + 400;
            }
            mNightsLogoBurst--;
            if (--mNightsLogoTimer > 0)
            {
                return;
            }
            int aRand = System.Math.Abs(SexyUtil.Rand());
            if (!mNightsLogoLit)
            {
                mNightsLogoLit = true;
                mNightsLogoTimer = mNightsLogoBurst < 1 ? aRand % 200 + 400 : aRand % 10 + 10;
            }
            else
            {
                mNightsLogoLit = false;
                mNightsLogoTimer = aRand % 10 + 10;
                if (mNightsLogoBurst < 1)
                {
                    ConsoleUISounds.Play("neonflicker");
                    mNightsLogoBurst = 30;
                }
            }
        }

        private void DrawConsole(Graphics g)
        {
            ConsoleMural.Draw(g, this);
            DrawUserPanel(g);
            ConsoleHelpBar.Draw(g, mHeight, mConsolePage != 0);
            if (mPageSlide > 0)
            {
                int aOff = Page1X;
                ConsoleTitleBar.Draw(g, SexyAppBase.Loc("Single Player"), ConsoleAspect.Lerp(0x260, 0x2c4) + aOff, 500 + aOff, 2000 + aOff);
            }
            if (mPageSlide < 0)
            {
                // MPMenu's title bar (its ctor: "MultiPlayer" at 0x184, from -500 to 1100).
                int aOff = Page2X;
                ConsoleTitleBar.Draw(g, SexyAppBase.Loc("MultiPlayer"), 0x184 + aOff, -500 + aOff, 1100 + aOff);
            }
            if (System.Math.Abs(mPageSlide) < 1)
            {
                // The logo (0x3778fc). Port: without its TM, as the other editions (user, 2026-12-10).
                int aOff = Page0X;
                Graphics aWide = g.Create();
                aWide.ClearClipRect();
                aWide.SetColorizeImages(false);
                Image aNightsLogo = mApp.mNightsMode ? ConsoleRes.GetImage("IMAGE_MM_NIGHTS_LOGO") : null;
                if (aNightsLogo != null)
                {
                    DrawConsoleNightsLogo(aWide, aNightsLogo, aOff);
                }
                else
                {
                    Image aLogo = ConsoleRes.GetImage("IMAGE_LOAD_LOGO");
                    if (aLogo != null)
                    {
                        aWide.DrawImage(aLogo, 0xd0 + aOff, 0x55);
                        if (mExtreme)
                        {
                            // Port addition (Extreme theme): Peggle Extreme's logo, as its loader leaves it.
                            ConsoleExtreme.DrawLogoMarks(aWide, 0xd0 + aOff, 0x55);
                        }
                    }
                }
            }
        }

        /// <summary>
        /// Port (user, 2026-12-10): the Nights menu shows the PC Nights intro's logo in place of the Peggle logo (its
        /// LOGO cel with "Nights" at 0x77, 0xbd, cut from images/pc/nights_loading), lit up: the intro's GLOW cel at
        /// 0x1c, 0x22, additive at the glow curve's resting value (its last point, 47/90). Both are pre-scaled by
        /// 425/505 so its "Peggle" (505 px wide at PC size) matches IMAGE_LOAD_LOGO's (425), and the glow is on a canvas
        /// the logo's size so the two line up. "Peggle"'s top-left, (12, 13) in the image, goes where the day logo's is.
        /// </summary>
        private void DrawConsoleNightsLogo(Graphics g, Image theLogo, int theOff)
        {
            int x = 0xd0 + 1 - 12 + theOff;
            int y = 0x55 - 13;
            g.DrawImage(theLogo, x, y);
            Image aGlow = mNightsLogoLit ? ConsoleRes.GetImage("IMAGE_MM_NIGHTS_LOGO_GLOW") : null;
            if (aGlow != null)
            {
                g.SetColorizeImages(true);
                g.SetDrawMode(Graphics.DrawMode.DRAWMODE_ADDITIVE);
                g.SetColor(SexyUtil.MakeColor(0xffffff, 47 * 255 / 90));
                g.DrawImage(aGlow, x, y);
                g.SetDrawMode(Graphics.DrawMode.DRAWMODE_NORMAL);
                g.SetColorizeImages(false);
                g.SetColor(SexyUtil.MakeColor(0xffffff));
            }
        }

        private BigMenuButton[] ConsolePageButtons => PageButtons(mConsolePage);

        private NavTarget ConsoleNavDefault()
        {
            return new NavTarget(PageDefault(mConsolePage));
        }

        /// <summary>The console's chain: up and down through the page's column, B back to the top page.</summary>
        private bool ConsoleNavAction(NavAction theAction)
        {
            if (theAction == NavAction.Back && mConsolePage != 0)
            {
                ShowConsolePage(0, true);
                return true;
            }
            // Triangle (Y): the player selector, whatever is selected, while the player panel shows.
            if (theAction == NavAction.Triangle)
            {
                if (mConsolePage == 0 && mPageSlide == 0 && ShowsUserPanel)
                {
                    ButtonDepress(MAINMENU_CHANGE_USER);
                }
                return true;
            }
            if (theAction != NavAction.Up && theAction != NavAction.Down)
            {
                return theAction == NavAction.Left || theAction == NavAction.Right;
            }
            List<Widget> aList = new List<Widget>();
            foreach (BigMenuButton aButton in ConsolePageButtons)
            {
                if (MenuNav.IsTarget(aButton))
                {
                    aList.Add(aButton);
                }
            }
            if (aList.Count == 0)
            {
                return false;
            }
            int anIndex = aList.IndexOf(MenuNav.Selected.mWidget);
            anIndex = anIndex < 0 ? 0 : (anIndex + (theAction == NavAction.Down ? 1 : aList.Count - 1)) % aList.Count;
            MenuNav.Select(new NavTarget(aList[anIndex]));
            return true;
        }
    }
}
#endif
