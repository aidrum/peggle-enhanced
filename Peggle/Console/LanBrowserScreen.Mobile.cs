#if !PEGGLE_CONSOLE
using System;
using System.Collections.Generic;
using Sexy.Net;

namespace Sexy
{
    /// <summary>
    /// Port addition (iPhone, HD to follow): Join a Match for LAN Duel and LAN Peg Party, as the edition's own popup
    /// (full-screen, More Games' look): the matches heard in a scrolling list on the left ("Host - 2/4 Players", greyed
    /// when another version; a tap joins), Enter IP Address over Back in a panel on the right as on the Console's.
    /// Same matches and joining as the Console's screen (Console/LanBrowserScreen.cs).
    /// </summary>
    internal sealed class LanBrowserScreen : ThunderDialog, DialogListener
    {
        private const int ADDRESS_ID = 301;
        private const int BACK_ID = 302;
        private const int PANEL_W = 300;

        private readonly ThunderballApp mApp;
        private readonly bool mParty;
        private readonly LanDiscovery.Browser mBrowser = new LanDiscovery.Browser();
        private readonly MatchList mList;
        private readonly ThunderScrollWidget mScroll;
        private readonly LanButton mAddress;
        private readonly LanButton mBack;

        private sealed class Match
        {
            public string mName, mId, mVersion;
            public bool mCompatible;
            public int mPlayers, mMaxPlayers, mPort;
            public List<string> mAddresses;
        }

        private List<Match> mMatches = new List<Match>();
        private string mKey = "";
        private string mLastAddress = "";
        private int mTick;

        public static LanBrowserScreen sCurrent;

        public static bool IsUp => sCurrent != null;

        private LanBrowserScreen(ThunderballApp theApp, bool theParty)
            : base(DialogId.DIALOG_LAN_JOIN, true, SexyAppBase.Loc(theParty ? "Peg Party" : "Two Player Duel"), "", "", 0)
        {
            mApp = theApp;
            mParty = theParty;
            mCloseOnButton = false;
            mList = new MatchList(this);
            mScroll = new ThunderScrollWidget();
            mScroll.AddWidget(mList);
            AddWidget(mScroll);
            mAddress = LanUi.Button(ADDRESS_ID, this, "Enter IP Address");
            mBack = LanUi.Button(BACK_ID, this, "Back");
            AddWidget(mAddress);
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
            RemoveAllWidgets(true, false);
            base.Dispose();
        }

        public static void Show(bool theParty)
        {
            ThunderballApp anApp = (ThunderballApp)GlobalStaticVars.gSexyAppBase;
            if (sCurrent != null)
            {
                return;
            }
            anApp.KillDialog(DialogId.DIALOG_LAN_MENU);
            sCurrent = new LanBrowserScreen(anApp, theParty);
            sCurrent.Resize(0, 0, anApp.mWidth, anApp.mHeight);
            anApp.AddDialog(sCurrent.mId, sCurrent);
        }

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
                        mName = aHost.Name, mId = aHost.Id, mVersion = aHost.Version, mCompatible = aHost.Compatible,
                        mPlayers = aHost.Players, mMaxPlayers = LanPartySession.MAX_PLAYERS, mPort = aHost.Port, mAddresses = aHost.Addresses,
                    });
                }
            }
            else
            {
                foreach (LanDuelSession.FoundHost aHost in LanDuelSession.FoundHost.Gather(aHeard))
                {
                    aList.Add(new Match
                    {
                        mName = aHost.mName, mId = aHost.mId, mVersion = aHost.mVersion, mCompatible = aHost.mCompatible,
                        mPlayers = 1, mMaxPlayers = 2, mPort = aHost.mInfo.mPort, mAddresses = aHost.mAddresses,
                    });
                }
            }
            aList.Sort((a, b) => string.Compare(a.mName, b.mName, StringComparison.OrdinalIgnoreCase) is int c && c != 0 ? c : string.CompareOrdinal(a.mId, b.mId));
            return aList;
        }

        private void Refresh(bool theForce)
        {
            List<Match> aMatches = Gather();
            string aKey = "";
            foreach (Match aMatch in aMatches)
            {
                aKey += aMatch.mId + "/" + aMatch.mPlayers + "/" + aMatch.mCompatible + ";";
            }
            if (!theForce && aKey == mKey)
            {
                return;
            }
            mKey = aKey;
            mMatches = aMatches;
            mList.mMatches = aMatches;
            if (mWidth > 0)
            {
                mList.Resize(0, 0, mScroll.mWidth, mList.GetPreferredHeight());
            }
        }

        public override void Update()
        {
            base.Update();
            if (++mTick % 30 == 0)
            {
                Refresh(false);
            }
        }

        /// <summary>The list's box (left) and the buttons' column (right, unboxed), in the dialog.</summary>
        private TRect ListRect
        {
            get
            {
                int x = mBackgroundInsets.mLeft + 0x20, y = GetTop() - mY + 0x10;
                return new TRect(x, y, mWidth - x - mBackgroundInsets.mRight - 0x20 - PANEL_W - 0x18, mHeight - y - mBackgroundInsets.mBottom - 0x20);
            }
        }

        private TRect PanelRect
        {
            get
            {
                TRect aList = ListRect;
                return new TRect(aList.mX + aList.mWidth + 0x18, aList.mY, PANEL_W, aList.mHeight);
            }
        }

        public override void Resize(int theX, int theY, int theWidth, int theHeight)
        {
            base.Resize(theX, theY, theWidth, theHeight);
            TRect aList = ListRect;
            mScroll.Resize(aList.mX + 8, aList.mY + 8, aList.mWidth - 16, aList.mHeight - 16);
            mList.Resize(0, 0, mScroll.mWidth, mList.GetPreferredHeight());
            // Enter IP Address over Back at the panel's foot, as on the Console's.
            TRect aPanel = PanelRect;
            int aButtonW = aPanel.mWidth - 0x20, aButtonX = aPanel.mX + 0x10;
            int aBackY = aPanel.mY + aPanel.mHeight - 0x10 - mBack.mHeight;
            mBack.Resize(aButtonX, aBackY, aButtonW, mBack.mHeight);
            mAddress.Resize(aButtonX, aBackY - mAddress.mHeight - 0x0c, aButtonW, mAddress.mHeight);
        }

        public override void Draw(Graphics g)
        {
            base.Draw(g);
            // (More Games' list box: the text rect, half-dark. The buttons sit beside it with no box of their own.)
            g.SetColorizeImages(true);
            g.SetColor(SexyUtil.MakeColor(0, 0x7f));
            SexyUtil.MyDrawImageBox(g, ListRect, Res.IMAGE_DLG_TEXTRECT);
            g.SetColorizeImages(false);
        }

        public override int GetPreferredHeight(int theWidth)
        {
            return Sexy.Layout.SCREEN_HEIGHT;
        }

        private bool Connecting => mParty ? LanParty.Session != null : LanDuel.Session != null;

        private void Join(int theIndex)
        {
            if (theIndex < 0 || theIndex >= mMatches.Count || !mMatches[theIndex].mCompatible || Connecting)
            {
                mApp.PlaySample(Res.SOUND_PENALTY);
                return;
            }
            StartJoining(mMatches[theIndex].mAddresses, mMatches[theIndex].mPort);
        }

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

        private void AskAddress()
        {
            EditDialog aDialog = new EditDialog(DialogId.DIALOG_LAN_ADDRESS, SexyAppBase.Loc("Enter Address"),
                SexyAppBase.Loc("The Room IP the host's lobby shows:"), false);
            aDialog.mDialogListener = this;
            aDialog.SetString(mLastAddress);
            aDialog.mYesButton.mLabel = SexyAppBase.Loc("Join");
            aDialog.mNoButton.mLabel = SexyAppBase.Loc("Cancel");
            SexyUtil.PositionDialog(aDialog, Sexy.Layout.SCREEN_WIDTH, false, -1);
            mApp.AddDialog(aDialog.mId, aDialog);
        }

        /// <summary>Cancel: a join still connecting is called off, and the popup goes.</summary>
        private void Back()
        {
            if (mParty) LanParty.End(null, false);
            else LanDuel.End(null, false);
            mApp.KillDialog(this);
        }

        public override void ButtonDepress(int theId)
        {
            if (theId == ADDRESS_ID)
            {
                AskAddress();
                return;
            }
            if (theId == BACK_ID)
            {
                Back();
                return;
            }
            base.ButtonDepress(theId);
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
            int aPort = LanHost.DEFAULT_PORT;
            int aColon = aText.LastIndexOf(':');
            if (aColon > 0 && aText.IndexOf(':') == aColon && int.TryParse(aText.Substring(aColon + 1), out int aParsed))
            {
                aPort = aParsed;
                aText = aText.Substring(0, aColon);
            }
            StartJoining(new List<string> { aText }, aPort);
        }

        /// <summary>The matches as rounded boxes (the list's group rect, always shown): the host on the first line, the
        /// players (or the other version) under it; a tap on one joins it. "Looking for matches..." while there are none.</summary>
        private sealed class MatchList : Widget
        {
            private const int ROW_GAP = 8;
            private readonly LanBrowserScreen mScreen;
            public List<Match> mMatches = new List<Match>();
            private int mPressed = -1;

            public MatchList(LanBrowserScreen theScreen)
            {
                mScreen = theScreen;
            }

            private static Font NameFont => SexyUtil.GetFontById(6);
            private static Font InfoFont => Res.FONT_PLAINOUTLINE;
            private static int RowHeight => NameFont.GetHeight() + InfoFont.GetHeight() + 0x18;

            public int GetPreferredHeight() => Math.Max(1, mMatches.Count) * (RowHeight + ROW_GAP);

            private int RowAt(int y)
            {
                int aRow = y / (RowHeight + ROW_GAP);
                return y >= 0 && aRow < mMatches.Count && y - aRow * (RowHeight + ROW_GAP) < RowHeight ? aRow : -1;
            }

            public override void Draw(Graphics g)
            {
                if (mMatches.Count == 0)
                {
                    g.SetFont(NameFont);
                    g.SetColor(SexyUtil.MakeColor(0xc0c0c0));
                    string aText = SexyAppBase.Loc("Looking for matches...");
                    g.DrawString(aText, (mWidth - NameFont.StringWidth(aText)) / 2, 0x10 + NameFont.GetAscent());
                    return;
                }
                for (int i = 0; i < mMatches.Count; i++)
                {
                    Match aMatch = mMatches[i];
                    int y = i * (RowHeight + ROW_GAP);
                    bool aLit = i == mPressed && mIsDown;
                    g.SetColorizeImages(true);
                    g.SetColor(SexyUtil.MakeColor(aLit ? 0x2a6cff : aMatch.mCompatible ? 0x1a3a9a : 0x3a3a3a));
                    SexyUtil.MyDrawImageBox(g, new TRect(0, y, mWidth, RowHeight), Res.IMAGE_DLG_GROUPRECT);
                    g.SetColorizeImages(false);
                    int x = 0x14, aTop = y + 0x0c;
                    g.SetFont(NameFont);
                    g.SetColor(SexyUtil.MakeColor(aMatch.mCompatible ? 0xffff50 : 0x909090));
                    g.DrawString(aMatch.mName, x, aTop + NameFont.GetAscent());
                    g.SetFont(InfoFont);
                    g.SetColor(SexyUtil.MakeColor(aMatch.mCompatible ? 0xffffff : 0x909090));
                    string anInfo = aMatch.mCompatible
                        ? aMatch.mPlayers + "/" + aMatch.mMaxPlayers + " " + SexyAppBase.Loc("Players")
                        : SexyAppBase.Loc("Different version") + " (" + aMatch.mVersion + ")";
                    g.DrawString(anInfo, x, aTop + NameFont.GetHeight() + InfoFont.GetAscent());
                }
            }

            public override void MouseDown(int x, int y, int theClickCount)
            {
                base.MouseDown(x, y, theClickCount);
                // (ScrollWidget hands the press over in its own space; the release in this one.)
                mPressed = RowAt(y - mY);
                MarkDirty();
            }

            public override void MouseUp(int x, int y, int theClickCount)
            {
                base.MouseUp(x, y, theClickCount);
                int aRow = RowAt(y);
                bool aTap = aRow >= 0 && aRow == mPressed;
                mPressed = -1;
                MarkDirty();
                // One tap joins (no Join button).
                if (aTap) mScreen.Join(aRow);
            }
        }
    }
}
#endif
