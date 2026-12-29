#if PEGGLE_CONSOLE
using System;
using System.Collections.Generic;
using Sexy.Net;

namespace Sexy
{
    /// <summary>
    /// Port addition (tester, 2026-12-26): Join a Match for LAN Duel and LAN Peg Party. In place of the old popup the
    /// screen scrolls on left from Multi Player as Same Device Duel's level select does, onto the same mural panel, with
    /// the level select's pill list of the matches heard: the host's name on the big line, the players in the room on
    /// the small one, the room's level as the thumbnail (a custom level, whose art comes with the match, as the
    /// "750,000?" challenge's "?"), in the colour of a level without a master. No details panel, Random or page arrows;
    /// Back sits centred under where the panel was, as Challenge's. The last pill types in an address (the lobby's Room IP).
    /// </summary>
    internal sealed class LanBrowserScreen : ThunderDialog, ButtonListener, INavHandler, DialogListener
    {
        private const int ROW_ID = 300;
        private const int BACK_ID = 320;
        private const int ADDRESS_ID = 321;

        /// <summary>The Enter Address pill's entry (the matches are 0..).</summary>
        private const int ENTRY_ADDRESS = 1000;

        private readonly ThunderballApp mApp;
        private readonly bool mParty;
        private readonly LanDiscovery.Browser mBrowser = new LanDiscovery.Browser();
        private readonly ConsoleLevelList mList;
        private readonly LanButton mBack;
        private readonly LanButton mAddress;

        /// <summary>A match as listed (both modes' beacons, read alike).</summary>
        private sealed class Match
        {
            public string mName, mId, mVersion, mLevel;
            public bool mCompatible, mCustom;
            public int mPlayers, mMaxPlayers, mPort;
            public List<string> mAddresses;
        }

        private List<Match> mMatches = new List<Match>();
        private string mKey = "";
        private string mLastAddress = "";
        private int mTick;

        /// <summary>The one browser up, if any (Join a Match's).</summary>
        public static LanBrowserScreen sCurrent;

        public static bool IsUp => sCurrent != null;

        public LanBrowserScreen(ThunderballApp theApp, bool theParty)
            : base(DialogId.DIALOG_LAN_JOIN, true, "", "", "", 3)
        {
            mApp = theApp;
            mParty = theParty;
            // The level thumbnails (the level select's group).
            mApp.LoadQuickplayResources();
            if (mYesButton != null)
            {
                mYesButton.SetVisible(false);
                mYesButton.mNavIgnore = true;
            }
            ConsoleMural.SetMode(ConsoleMural.MODE_DUEL);
            mList = new ConsoleLevelList(this, this, ROW_ID, FillRow);
            mList.mNoWrapShort = true;
            // Address and Back as Quick Play's Random and Back (Address in Random's place; tester, 2026-12-26).
            mAddress = LanUi.Button(ADDRESS_ID, this, "Enter IP Address");
            AddWidget(mAddress);
            mBack = LanUi.Button(BACK_ID, this, "Back");
            AddWidget(mBack);
            Refresh(true);
        }

        public override void Dispose()
        {
            if (sCurrent == this)
            {
                sCurrent = null;
            }
            mBrowser.Dispose();
            mApp.UnloadQuickplayResources();
            base.Dispose();
        }

        /// <summary>Join a Match: the browser comes on from the left as the Multi Player page goes off to the right.</summary>
        public static void Show(bool theParty)
        {
            ThunderballApp anApp = (ThunderballApp)GlobalStaticVars.gSexyAppBase;
            if (sCurrent != null)
            {
                return;
            }
            anApp.KillDialog(DialogId.DIALOG_LAN_MENU);
            anApp.ShowLanBrowser(theParty);
        }

        // ---- The matches ----

        private List<Match> Gather()
        {
            List<Match> aList = new List<Match>();
            List<LanHostInfo> aHeard = mBrowser.GetHosts();
            if (mParty)
            {
                foreach (LanPartySession.FoundHost aHost in LanPartySession.FoundHost.Gather(aHeard))
                {
                    aList.Add(new Match
                    {
                        mName = aHost.Name, mId = aHost.Id, mVersion = aHost.Version, mLevel = aHost.Level, mCustom = aHost.Custom,
                        mCompatible = aHost.Compatible, mPlayers = aHost.Players, mMaxPlayers = LanPartySession.MAX_PLAYERS,
                        mPort = aHost.Port, mAddresses = aHost.Addresses,
                    });
                }
            }
            else
            {
                foreach (LanDuelSession.FoundHost aHost in LanDuelSession.FoundHost.Gather(aHeard))
                {
                    // (A duel is only heard while its guest's place is free.)
                    aList.Add(new Match
                    {
                        mName = aHost.mName, mId = aHost.mId, mVersion = aHost.mVersion, mLevel = aHost.mLevel, mCustom = aHost.mCustom,
                        mCompatible = aHost.mCompatible, mPlayers = 1, mMaxPlayers = 2, mPort = aHost.mInfo.mPort,
                        mAddresses = aHost.mAddresses,
                    });
                }
            }
            aList.Sort((a, b) => string.Compare(a.mName, b.mName, StringComparison.OrdinalIgnoreCase) is int c && c != 0 ? c : string.CompareOrdinal(a.mId, b.mId));
            return aList;
        }

        /// <summary>The list again when the matches heard change (who, how many, their level).</summary>
        private void Refresh(bool theForce)
        {
            List<Match> aMatches = Gather();
            string aKey = "";
            foreach (Match aMatch in aMatches)
            {
                aKey += aMatch.mId + "/" + aMatch.mPlayers + "/" + aMatch.mLevel + "/" + aMatch.mCompatible + ";";
            }
            if (!theForce && aKey == mKey)
            {
                return;
            }
            bool aCountChanged = aMatches.Count != mMatches.Count;
            mKey = aKey;
            int aShown = mList.mDetail;
            string aShownId = aShown >= 0 && aShown < mMatches.Count ? mMatches[aShown].mId : null;
            mMatches = aMatches;
            List<int> anEntries = new List<int>();
            for (int i = 0; i < mMatches.Count; i++)
            {
                anEntries.Add(i);
            }
            if (theForce || aCountChanged)
            {
                int aKeep = aShownId != null ? mMatches.FindIndex(m => m.mId == aShownId) : -1;
                mList.SetEntries(anEntries, aKeep);
            }
            else
            {
                // The same matches, something on them changed: the rows in place, refilled.
                foreach (ConsoleLevelRow aRow in mList.mRows)
                {
                    if (aRow.mEntry >= 0)
                    {
                        FillRow(aRow, aRow.mEntry);
                    }
                }
            }
        }

        /// <summary>A pill: the host's name, "N/M Players", the level's thumbnail; no master (the plain colour).</summary>
        private void FillRow(ConsoleLevelRow theRow, int theEntry)
        {
            theRow.mMaster = -1;
            theRow.mHideEtching = true;
            theRow.mLevelLocked = false;
            theRow.mCleared = theRow.mAced = false;
            theRow.mChallengeWon = false;
            Match aMatch = mMatches[theEntry];
            theRow.mIndex = 0;
            theRow.mName = aMatch.mName;
            theRow.mSub = aMatch.mCompatible
                ? aMatch.mPlayers + "/" + aMatch.mMaxPlayers + " " + SexyAppBase.Loc("Players")
                : SexyAppBase.Loc("Different version") + " (" + aMatch.mVersion + ")";
            theRow.mLevelLocked = !aMatch.mCompatible;
            string aLevel = aMatch.mLevel;
            bool aCustom = aMatch.mCustom;
            theRow.mDrawThumbnail = (g, r) => DrawMatchThumbnail(g, r, aLevel, aCustom);
        }

        /// <summary>The room's level, or (a custom level, or none known) the "750,000?" challenge's picture.</summary>
        private void DrawMatchThumbnail(Graphics g, TRect theRect, string theLevel, bool theCustom)
        {
            LevelInfo anInfo = !theCustom && !string.IsNullOrEmpty(theLevel) ? mApp.mStageMgr.GetLevelInfoByName(theLevel) : null;
            if (anInfo == null || CustomLevelPacks.GetLevel(anInfo.mName) != null)
            {
                DrawQuestion(g, theRect);
                return;
            }
            g.PushState();
            g.SetColorizeImages(false);
            SexyUtil.DrawLevelThumbnail(g, anInfo.mStage, anInfo.mLevel, theRect);
            g.PopState();
        }

        /// <summary>The level-of-your-choice challenge's picture (IMAGE_LS_RANDOMLEVEL's first cel, as "750,000?").</summary>
        private static void DrawQuestion(Graphics g, TRect theRect)
        {
            Image aRandom = ConsoleRes.GetImage("IMAGE_LS_RANDOMLEVEL");
            g.PushState();
            g.SetColorizeImages(false);
            if (aRandom != null)
            {
                g.DrawImage(aRandom, theRect, aRandom.GetCelRect(0));
            }
            g.PopState();
        }

        // ---- Update, layout ----

        public override void Update()
        {
            base.Update();
            mTick++;
            if (mTick % 15 == 0)
            {
                Refresh(false);
            }
            mBack.SetVisible(!MenuNav.ControllerActive);
            mAddress.SetVisible(!MenuNav.ControllerActive);
            ConsoleMural.Update();
            mList.Update();
            MarkDirty();
        }

        public override void Resize(int theX, int theY, int theWidth, int theHeight)
        {
            base.Resize(theX, theY, theWidth, theHeight);
            mList?.Place();
            if (mBack != null)
            {
                // Enter IP Address over Back, both across the room Quick Play's Random and Back share (x + 2 .. + 298;
                // tester, 2026-12-26); Back on Quick Play's row.
                int aPanelX = Constants.CONSOLE_PC_ORIGIN_X + 500;
                int aButtonY = Constants.CONSOLE_PC_ORIGIN_Y + 0x23c;
                const int BUTTON_W = 296;
                mBack.Resize(aPanelX + 2, aButtonY, BUTTON_W, mBack.mHeight);
                mAddress.Resize(aPanelX + 2, aButtonY - mAddress.mHeight - 8, BUTTON_W, mAddress.mHeight);
            }
        }

        public override int GetPreferredHeight(int theWidth)
        {
            return mApp.mHeight;
        }

        // ---- Input ----

        private void Join(int theEntry)
        {
            if (mScrollingOff || theEntry < 0)
            {
                return;
            }
            if (theEntry == ENTRY_ADDRESS)
            {
                EditDialog aDialog = new EditDialog(DialogId.DIALOG_LAN_ADDRESS, SexyAppBase.Loc("Enter Address"),
                    SexyAppBase.Loc("The Room IP the host's lobby shows:"), false);
                aDialog.mDialogListener = this;
                aDialog.SetString(mLastAddress);
                aDialog.mYesButton.mLabel = SexyAppBase.Loc("Join");
                aDialog.mNoButton.mLabel = SexyAppBase.Loc("Cancel");
                aDialog.PositionConsole();
                mApp.AddDialog(aDialog.mId, aDialog);
                return;
            }
            if (theEntry >= mMatches.Count || !mMatches[theEntry].mCompatible || Connecting)
            {
                mApp.PlaySample(Res.SOUND_PENALTY);
                return;
            }
            Match aMatch = mMatches[theEntry];
            StartJoining(aMatch.mAddresses, aMatch.mPort);
        }

        private bool Connecting => mParty ? LanParty.Session != null : LanDuel.Session != null;

        private void StartJoining(List<string> theAddresses, int thePort)
        {
            mApp.PlaySample(Res.SOUND_BUTTON1);
            if (mParty)
            {
                LanParty.StartJoining(theAddresses, thePort);
            }
            else
            {
                LanDuel.StartJoining(theAddresses, thePort);
            }
        }

        private void Back()
        {
            if (mScrollingOff)
            {
                return;
            }
            // A join still connecting is called off.
            if (mParty) LanParty.End(null, false);
            else LanDuel.End(null, false);
            MainMenu.sConsoleReturnPage = MainMenu.CONSOLE_PAGE_MULTI;
            MainMenu.sConsoleReturnButton = mParty ? MainMenu.MAINMENU_ONLINE_PARTY : MainMenu.MAINMENU_LAN_DUEL;
            mApp.DoToMenu();
        }

        public override void ButtonDepress(int theId)
        {
            if (mList.OwnsId(theId))
            {
                Join(mList.EntryForId(theId));
                return;
            }
            if (theId == BACK_ID)
            {
                Back();
                return;
            }
            if (theId == ADDRESS_ID)
            {
                Join(ENTRY_ADDRESS);
                return;
            }
            base.ButtonDepress(theId);
        }

        public override void MouseWheel(int theDelta)
        {
            mList.MouseWheel(theDelta);
        }

        public override void MouseDown(int x, int y, int theClickCount)
        {
            if (mList.MouseDown(x, y))
            {
                return;
            }
            base.MouseDown(x, y, theClickCount);
        }

        public override void MouseDrag(int x, int y)
        {
            if (mList.MouseDrag(y))
            {
                return;
            }
            base.MouseDrag(x, y);
        }

        public override void MouseUp(int x, int y, int theBtnNum, int theClickCount)
        {
            mList.MouseUp();
            base.MouseUp(x, y, theBtnNum, theClickCount);
        }

        NavTarget INavHandler.NavDefault() => mMatches.Count == 0 ? new NavTarget(mAddress) : mList.NavDefault();

        void INavHandler.NavSelectionChanged()
        {
        }

        bool INavHandler.NavAction(NavAction theAction)
        {
            switch (theAction)
            {
                case NavAction.Back:
                    Back();
                    return true;
                case NavAction.Extra:
                    // X/Square, as Quick Play's Random.
                    Join(ENTRY_ADDRESS);
                    return true;
                case NavAction.Up:
                case NavAction.Down:
                    // Between the two buttons when on them (Enter IP Address over Back).
                    if (MenuNav.Selected.mWidget == mAddress || MenuNav.Selected.mWidget == mBack)
                    {
                        MenuNav.Select(new NavTarget(theAction == NavAction.Up ? mAddress : mBack));
                        return true;
                    }
                    mList.NavUpDown(theAction == NavAction.Up);
                    return true;
                case NavAction.Left:
                case NavAction.Right:
                    if (MenuNav.ControllerActive || MenuNav.TvActive) return true;
                {
                    // The list, then the buttons right of it.
                    Widget aSel = MenuNav.Selected.mWidget;
                    if (mList.FocusSlot() >= 0)
                    {
                        if (theAction == NavAction.Right) MenuNav.Select(new NavTarget(mAddress));
                    }
                    else if ((aSel == mAddress || aSel == mBack) && theAction == NavAction.Left && mMatches.Count > 0)
                    {
                        MenuNav.Select(mList.NavDefault());
                    }
                    return true;
                }
            }
            return false;
        }

        void DialogListener.DialogButtonPress(int theDialogId, int theButtonId)
        {
        }

        void DialogListener.DialogButtonDepress(int theDialogId, int theButtonId)
        {
            if (theDialogId != DialogId.DIALOG_LAN_ADDRESS)
            {
                return;
            }
            EditDialog aDialog = mApp.GetDialog(DialogId.DIALOG_LAN_ADDRESS) as EditDialog;
            string aText = aDialog?.mEditWidget.mString.Trim() ?? "";
            mApp.KillDialog(DialogId.DIALOG_LAN_ADDRESS);
            if (theButtonId != (int)Dialog.DialogResult.ID_YES || aText.Length == 0)
            {
                return;
            }
            mLastAddress = aText;
            // "address" or "address:port".
            int aPort = LanHost.DEFAULT_PORT;
            int aColon = aText.LastIndexOf(':');
            if (aColon > 0 && aText.IndexOf(':') == aColon && int.TryParse(aText.Substring(aColon + 1), out int aParsed))
            {
                aPort = aParsed;
                aText = aText.Substring(0, aColon);
            }
            StartJoining(new List<string> { aText }, aPort);
        }

        // ---- Drawing ----

        public override void Draw(Graphics g)
        {
            ConsoleMural.Draw(g, this);
            g.PushState();
            g.Translate(Constants.CONSOLE_PC_ORIGIN_X, Constants.CONSOLE_PC_ORIGIN_Y);
            mList.DrawTrack(g);
            g.PopState();
            ConsoleTitleBar.Draw(g, SexyAppBase.Loc(mParty ? "Peg Party" : "Two Player Duel"), 0x26c, -500, 1200);
            if (Connecting)
            {
                // A join under way: said under the list.
                Font aFont = Res.FONT_OVERLOAD16OUTLINE;
                string aText = SexyAppBase.Loc("Connecting...");
                g.SetFont(aFont);
                g.SetColor(SexyUtil.MakeColor(0xffffff, 0xff));
                g.DrawString(aText, ConsoleLevelList.ROW_X + 0x1e, Constants.CONSOLE_PC_ORIGIN_Y + (mMatches.Count == 0 ? 0x5a : 0x1f0));
            }
            else if (mMatches.Count == 0)
            {
                Font aFont = Res.FONT_OVERLOAD16OUTLINE;
                string aText = SexyAppBase.Loc(mBrowser.mError != null ? "Can't look for matches on this network." : "Looking for matches...");
                g.SetFont(aFont);
                g.SetColor(SexyUtil.MakeColor(0xffffff, 0xff));
                g.DrawString(aText, ConsoleLevelList.ROW_X + 0x1e, Constants.CONSOLE_PC_ORIGIN_Y + (mMatches.Count == 0 ? 0x5a : 0x1f0));
            }
            DeferOverlay(0);
        }

        public override void DrawOverlay(Graphics g)
        {
            ConsoleHelpBar.Draw(g, mHeight, (0, "Join"), (1, "Back"), (2, "Enter IP Address"));
        }
    }
}
#endif
