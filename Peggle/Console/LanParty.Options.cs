using System;

namespace Sexy
{
    /// <summary>PartyOptionsDialog (PS3 0x3a31ac, 0x3a3ec0): 330x150 level selector,
    /// clock slider, rounds slider, Random Characters checkbox, Done. The level selector opens
    /// Enhanced's existing level list, as LAN Duel does, to accommodate all Enhanced packs.</summary>
    internal sealed class LanPartyOptionsDialog : LanListDialog, SliderListener, CheckboxListener
    {
        private readonly Slider mClock, mRounds;
        private readonly Checkbox mRandom;
        private bool mSetting;
        private int mDraftClock = LanParty.sShotClock, mDraftRounds = LanParty.sRounds;
        private bool mDraftRandom = LanParty.sRandomCharacters;

        public LanPartyOptionsDialog() : base(DialogId.DIALOG_LAN_OPTIONS, ConsoleStrings.Get("PARTY OPTIONS"))
        {
            AddRow(new LanLevelOption(this, LanParty.GetLobbyLevel));
            mClock = AddRow(LanUi.Slider(1, this, 5));
            mRounds = AddRow(LanUi.Slider(2, this, 14));
            mRandom = AddRow(LanUi.Checkbox(3, this, "Random Characters"));
            AddRow(LanUi.OptionsDone(4, this, "DONE"));
            mSetting = true;
            mClock.SetValue(Array.IndexOf(LanParty.SHOT_CLOCKS, LanParty.sShotClock) / 5.0);
            mRounds.SetValue((LanParty.sRounds - 1) / 14.0);
            mRandom.mChecked = LanParty.sRandomCharacters;
            mSetting = false;
            Labels();
        }
        private void Labels()
        {
            LanUi.SetSliderLabel(mClock, LanUi.ClockSliderLabel(mDraftClock));
            LanUi.SetSliderLabel(mRounds, SexyAppBase.Loc("Rounds") + ": " + mDraftRounds);
        }
        public void SliderVal(int id, double val)
        {
            if (mSetting) return;
            mSetting = true;
            if (id == 1)
            {
                int index = Math.Clamp((int)Math.Round(val * 5), 0, 5);
                int clock = LanParty.SHOT_CLOCKS[index];
                if (clock != mDraftClock) ConsoleUISounds.Play("shot_clock_change");
                mDraftClock = clock; mClock.SetValue(index / 5.0);
            }
            else if (id == 2)
            {
                int rounds = Math.Clamp((int)Math.Round(val * 14) + 1, 1, 15);
                if (rounds != mDraftRounds) ConsoleUISounds.Play("num_rounds_change");
                mDraftRounds = rounds; mRounds.SetValue((rounds - 1) / 14.0);
            }
            Labels(); mSetting = false;
        }
        public void CheckboxChecked(int id, bool value)
        {
            if (!mSetting && mDraftRandom != value)
            {
                mDraftRandom = value;
                ConsoleUISounds.Play(value ? "all_random_button" : "all_random_off");
            }
        }
        public override void ButtonDepress(int id)
        {
            if (IsScrolling()) return;
            if (id == 0 || id == 4) LanParty.SetOptions(mDraftClock, mDraftRounds, mDraftRandom);
            if (id == 0) LanParty.ChooseLevel();
            else if (id == 4) Close();
        }
    }
}

namespace Sexy
{
    /// <summary>
    /// The options' level selector (LevelSelectButton 0x370264, arrow-layout branch), Peg Party's and the duel's: the
    /// lobby level's preview (61,6,w-122,h-12), gloss, blue frame and hover selector, its name centred over the
    /// preview. Pressed (id 0) it opens the level select. Off Console it keeps the PS3's 330 width (wider, the
    /// preview stretches).
    /// </summary>
    internal sealed class LanLevelOption : ThunderButton, LanUi.IFixedWidthRow
    {
        private readonly Func<LevelInfo> mLevel;

        public int RowWidth => 330;

        public LanLevelOption(ButtonListener listener, Func<LevelInfo> theLevel) : base(null, 0, listener)
        {
            mLevel = theLevel;
            mHeight = 150;
        }

        public override void Draw(Graphics g)
        {
            LevelInfo level = mLevel();
            TRect preview = new TRect(61, 6, mWidth - 122, mHeight - 12);
            if (level != null)
                SexyUtil.DrawLevelThumbnail(g, level.mStage, level.mLevel, preview);
            Image gloss = ConsoleRes.GetImage("IMAGE_DLG_GLOSS");
            if (gloss != null) g.DrawImage(gloss, preview, new TRect(0, 0, gloss.mWidth, gloss.mHeight));
            TRect frame = new TRect(55, 0, mWidth - 110, mHeight);
            LanDraw.DrawStretchedBox(g, frame, ConsoleRes.GetImage("IMAGE_DLG_BLUEFRAME"));
            if (mIsOver || MenuNav.IsHighlighted(this))
                LanDraw.DrawStretchedBox(g, frame, ConsoleRes.GetImage("IMAGE_DLG_SELECTORFRAME"));
            g.SetColor(SexyUtil.MakeColor(0xffffff));
            if (level != null)
                LanParty.Center(g, LanUi.F16, level.mDisplayName.Length == 0 ? level.mName : level.mDisplayName,
                    mWidth / 2, mHeight - 36, preview.mWidth - 12);
        }
    }
}
