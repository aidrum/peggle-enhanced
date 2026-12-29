#if PEGGLE_CONSOLE
using System;
using System.Collections.Generic;

namespace Sexy
{
    /// <summary>
    /// Port addition (Console edition): the console LevelScreen's list (update vf10 0x36a794, draw vf14 0x36be50, input
    /// vf46 0x36ba30), shared by the level select and the Challenge browser, which on the console is the same screen.
    /// Seven ConsoleLevelRows are moved round as the list scrolls (0.2 of a row an update): five in view, one faded above
    /// and one below, the list wrapping round at its ends. The entries are the owner's (a level index, a challenge
    /// index); the owner fills a row for an entry. The scroll bar is drawn on the list's left in PC space.
    /// Port additions (user, 2026-12-10): the scroll bar's thumb and the rows themselves can be dragged (a touch, the
    /// mouse); the list follows the drag and settles on the nearest row when let go. Rows past the five fade as the
    /// console's do, by how far out they are.
    /// </summary>
    internal sealed class ConsoleLevelList
    {
        public const int ROWS = 7;

        public const int ROW_X = 0xee;

        public const int ROW_W = 0x1c2;

        public const int ROW_H = 0x56;

        public const int ROW_STEP = 90;

        /// <summary>The scroll bar, in PC space.</summary>
        public static readonly TRect TRACK = new TRect(-0x14, 0x3c, 0x28, 0x1c2);

        /// <summary>The row buttons in slot order (slot 0 above the five, slot 6 below).</summary>
        public readonly ConsoleLevelRow[] mRows = new ConsoleLevelRow[ROWS];

        private List<int> mEntries = new List<int>();

        private readonly Action<ConsoleLevelRow, int> mFill;

        private readonly int mIdBase;

        /// <summary>The list index in slot 1 (+0x110), where it scrolls to (+0x114), and the scroll (+0x10c, -1..1).</summary>
        private int mTop;

        private int mTarget;

        private float mOffset;

        /// <summary>The slot to give the focus back to when a scroll ends (+0x1b0), or -1.</summary>
        private int mRefocus = -1;

        /// <summary>Port: the wheel moved the list last (not the pad), so a focus carried past the five stays in them.</summary>
        private bool mWheel;

        /// <summary>The entry the details show: the row under the cursor, else the pad's.</summary>
        public int mDetail = -1;

        public ConsoleLevelList(WidgetContainer theParent, ButtonListener theListener, int theIdBase, Action<ConsoleLevelRow, int> theFill)
        {
            mIdBase = theIdBase;
            mFill = theFill;
            for (int i = 0; i < ROWS; i++)
            {
                ConsoleLevelRow aRow = new ConsoleLevelRow(theIdBase + i, theListener) { mList = this };
                // The intro's waits (0x2d260c, i * 0.1).
                aRow.SetWait(i * 0.1f);
                mRows[i] = aRow;
                theParent.AddWidget(aRow);
            }
        }

        public int Count => mEntries.Count;

        public bool IsIdle => mDrag == DRAG_NONE && mTarget == mTop && mOffset == 0;

        /// <summary>True while the list is between rows (scrolling or dragged).</summary>
        public bool IsMoving => mOffset != 0 || mDrag == DRAG_ROWS || mDrag == DRAG_THUMB;

        private const int DRAG_NONE = 0;

        /// <summary>A press on a row, not yet moved far enough to be a drag (it may still be a click).</summary>
        private const int DRAG_PENDING = 1;

        private const int DRAG_ROWS = 2;

        private const int DRAG_THUMB = 3;

        /// <summary>How far a press on a row moves before it drags the list instead of pressing the row.</summary>
        private const int DRAG_SLOP = 12;

        private int mDrag;

        /// <summary>Where the drag started (y in the rows' parent) and the list's position then.</summary>
        private int mDragY;

        private float mDragPos;

        /// <summary>Where in the thumb it was taken.</summary>
        private int mDragGrab;

        /// <summary>Sets the entries, opening on the group of five holding theEntry (else the top).</summary>
        public void SetEntries(List<int> theEntries, int theEntry)
        {
            mEntries = theEntries;
            int aFound = mEntries.IndexOf(theEntry);
            mTop = mTarget = aFound >= 0 ? aFound - aFound % 5 : 0;
            mOffset = 0;
            mRefocus = -1;
            for (int i = 0; i < ROWS; i++)
            {
                Fill(mRows[i], mTop + i - 1);
                SetShown(mRows[i], i == 0 || i == 6 ? 0 : 1.0f);
            }
            mDetail = aFound >= 0 ? mEntries[aFound] : mRows[1].mEntry;
            Place();
        }

        /// <summary>Port: a list of five or fewer doesn't wrap round (Join a Match's few matches): its rows past the end are empty.</summary>
        public bool mNoWrapShort;

        /// <summary>The entry at theIndex, wrapping round.</summary>
        private int At(int theIndex)
        {
            int aCount = mEntries.Count;
            if (aCount == 0)
            {
                return -1;
            }
            if (mNoWrapShort && aCount <= 5 && (theIndex < 0 || theIndex >= aCount))
            {
                return -1;
            }
            return mEntries[((theIndex % aCount) + aCount) % aCount];
        }

        private void Fill(ConsoleLevelRow theRow, int theListIndex)
        {
            int anEntry = At(theListIndex);
            theRow.mEntry = anEntry;
            if (anEntry < 0)
            {
                theRow.mIndex = -1;
                theRow.mName = theRow.mSub = "";
                theRow.mMaster = -1;
                return;
            }
            mFill(theRow, anEntry);
        }

        /// <summary>The list's position: the list index in slot 1, fractional while it moves.</summary>
        private float Position => mTop - mOffset;

        /// <summary>How much of a row is in the five's view (0..1): it fades by that.</summary>
        private static void SetShown(ConsoleLevelRow theRow, float theShown)
        {
            theRow.mShown = theShown;
            theRow.mFade = theShown;
        }

        /// <summary>
        /// Moves the list to thePos (the vf10 scroll, at any position): rows going past the ends come round to the
        /// other end refilled.
        /// </summary>
        private void SetPosition(float thePos)
        {
            while (thePos - mTop >= 1.0f)
            {
                // The top row goes round to the bottom, refilled with the next entry.
                mTop++;
                ConsoleLevelRow aRow = mRows[0];
                Array.Copy(mRows, 1, mRows, 0, ROWS - 1);
                mRows[ROWS - 1] = aRow;
                Fill(aRow, mTop + 5);
            }
            while (thePos - mTop <= -1.0f)
            {
                mTop--;
                ConsoleLevelRow aRow = mRows[ROWS - 1];
                Array.Copy(mRows, 0, mRows, 1, ROWS - 1);
                mRows[0] = aRow;
                Fill(aRow, mTop - 1);
            }
            mOffset = mTop - thePos;
            if (Math.Abs(mOffset) < 0.0001f)
            {
                mOffset = 0;
            }
            for (int i = 0; i < ROWS; i++)
            {
                // A row's place in slots: 1..5 in view.
                float aSlot = i + mOffset;
                SetShown(mRows[i], Math.Clamp(Math.Min(aSlot, 6 - aSlot), 0, 1));
            }
        }

        /// <summary>Lays the slots out (vf10): 450x86 at x 238, 90 apart from y 6, moved by the scroll.</summary>
        public void Place()
        {
            float aY = mOffset * ROW_STEP + 4;
            for (int i = 0; i < ROWS; i++)
            {
                mRows[i].Resize(ROW_X, (int)aY + 2, ROW_W, ROW_H);
                aY += ROW_STEP;
            }
        }

        /// <summary>The slot of the row with the pad's focus, or -1.</summary>
        public int FocusSlot()
        {
            for (int i = 0; i < ROWS; i++)
            {
                if (MenuNav.Selected.mWidget == mRows[i])
                {
                    return i;
                }
            }
            return -1;
        }

        /// <summary>Starts a scroll of theRows (a group: 5), keeping the focus on its slot (0x362ea8/0x362f48).</summary>
        public void ScrollBy(int theRows)
        {
            if (mEntries.Count <= 5 || mDrag != DRAG_NONE)
            {
                return;
            }
            int aSlot = FocusSlot();
            if (aSlot >= 1 && aSlot <= 5)
            {
                mRefocus = aSlot;
            }
            mTarget += theRows;
        }

        /// <summary>The entry of a row button, if it is in view; else -1.</summary>
        public int EntryForId(int theId)
        {
            if (theId < mIdBase || theId >= mIdBase + ROWS)
            {
                return -1;
            }
            foreach (ConsoleLevelRow aRow in mRows)
            {
                if (aRow.mId == theId && aRow.mShown > 0.5f)
                {
                    return aRow.mEntry;
                }
            }
            return -1;
        }

        public bool OwnsId(int theId) => theId >= mIdBase && theId < mIdBase + ROWS;

        public void Update()
        {
            // The focus past the five scrolls a group (vf10).
            if (IsIdle && mEntries.Count > 5)
            {
                int aSlot = FocusSlot();
                if (mWheel && (aSlot == 0 || aSlot == 6))
                {
                    MenuNav.Select(new NavTarget(mRows[aSlot == 0 ? 1 : 5]));
                }
                else if (aSlot == 0)
                {
                    mTarget -= 5;
                }
                else if (aSlot == 6)
                {
                    mTarget += 5;
                }
            }

            if (mDrag == DRAG_ROWS || mDrag == DRAG_THUMB)
            {
                // The drag sets the position (MouseDrag).
            }
            else if (Position != mTarget)
            {
                // 0.2 of a row an update toward the target, as the console's.
                float aPos = Position;
                SetPosition(mTarget > aPos ? Math.Min(mTarget, aPos + 0.2f) : Math.Max(mTarget, aPos - 0.2f));
            }
            else if (mRefocus >= 0)
            {
                MenuNav.Select(new NavTarget(mRows[mRefocus]));
                mRefocus = -1;
            }
            foreach (ConsoleLevelRow aRow in mRows)
            {
                aRow.mMouseVisible = aRow.mShown > 0.5f && aRow.mEntry >= 0;
                aRow.mDisabled = aRow.mEntry < 0;
                if (mNoWrapShort)
                {
                    aRow.SetVisible(aRow.mEntry >= 0);
                }
            }
            Place();

            // The details follow the row under the cursor, else the pad's.
            ConsoleLevelRow aShown = null;
            foreach (ConsoleLevelRow aRow in mRows)
            {
                if (aRow.mIsOver && aRow.mMouseVisible)
                {
                    aShown = aRow;
                }
            }
            int aFocus = FocusSlot();
            if (aShown == null && aFocus >= 0)
            {
                aShown = mRows[aFocus];
            }
            if (aShown != null && aShown.mEntry >= 0)
            {
                mDetail = aShown.mEntry;
            }
        }

        /// <summary>Port: a row a notch, adding up while it scrolls (the console has no wheel).</summary>
        public void MouseWheel(int theDelta)
        {
            if (theDelta != 0 && mEntries.Count > 5 && mDrag == DRAG_NONE)
            {
                mRefocus = -1;
                mWheel = true;
                mTarget += theDelta > 0 ? -1 : 1;
            }
        }

        /// <summary>A click on the scroll bar, above or below its thumb, scrolls a group. True when it was on the bar.</summary>
        public bool MouseDown(int x, int y)
        {
            if (mEntries.Count <= 5 || mDrag != DRAG_NONE)
            {
                return false;
            }
            TRect aTrack = TRACK;
            aTrack.Offset(Constants.CONSOLE_PC_ORIGIN_X, Constants.CONSOLE_PC_ORIGIN_Y);
            if (!aTrack.Contains(x, y))
            {
                return false;
            }
            TRect aThumb = Thumb();
            aThumb.Offset(Constants.CONSOLE_PC_ORIGIN_X, Constants.CONSOLE_PC_ORIGIN_Y);
            if (y >= aThumb.mY && y < aThumb.mY + aThumb.mHeight)
            {
                // Port: the thumb is taken to drag.
                mDrag = DRAG_THUMB;
                mDragGrab = y - aThumb.mY;
                mRefocus = -1;
                mWheel = true;
                return true;
            }
            if (!IsIdle)
            {
                return true;
            }
            if (y < aThumb.mY)
            {
                ScrollBy(-5);
            }
            else if (y >= aThumb.mY + aThumb.mHeight)
            {
                ScrollBy(5);
            }
            return true;
        }

        /// <summary>Port: a press on a row (theY in the rows' parent): it may become a drag of the list.</summary>
        public void RowDown(int theY)
        {
            if (mEntries.Count <= 5 || mDrag != DRAG_NONE)
            {
                return;
            }
            mDrag = DRAG_PENDING;
            mDragY = theY;
        }

        /// <summary>
        /// Port: the mouse moved with a row or the thumb held (theY in the rows' parent, as MouseDown's). True while the
        /// list is being dragged, so the row's press is off.
        /// </summary>
        public bool MouseDrag(int theY)
        {
            switch (mDrag)
            {
                case DRAG_PENDING:
                    if (Math.Abs(theY - mDragY) < DRAG_SLOP)
                    {
                        return false;
                    }
                    mDrag = DRAG_ROWS;
                    mRefocus = -1;
                    mWheel = true;
                    // From here, so the list doesn't jump by the slop.
                    mDragY = theY;
                    mDragPos = Position;
                    return true;
                case DRAG_ROWS:
                    // The rows follow the finger: down the screen goes back up the list.
                    SetPosition(mDragPos - (theY - mDragY) / (float)ROW_STEP);
                    Place();
                    return true;
                case DRAG_THUMB:
                {
                    TRect aTrack = TRACK;
                    aTrack.Inflate(-6, -6);
                    int aCount = Math.Max(mEntries.Count, 1);
                    int aH = Thumb().mHeight;
                    int aTop = theY - Constants.CONSOLE_PC_ORIGIN_Y - mDragGrab;
                    float aFrac = Math.Clamp((aTop - aTrack.mY) / (float)Math.Max(aTrack.mHeight - aH, 1), 0, 1);
                    float aWanted = aFrac * Math.Max(aCount - 5, 0);
                    // The list wraps round: the same place in the turn the list is on now.
                    float aTurn = (float)Math.Floor((Position - aWanted) / aCount + 0.5f) * aCount;
                    SetPosition(aWanted + aTurn);
                    Place();
                    return true;
                }
            }
            return false;
        }

        /// <summary>Port: let go: a dragged list settles on the nearest row. True when it was a drag (not a click).</summary>
        public bool MouseUp()
        {
            bool aDragged = mDrag == DRAG_ROWS || mDrag == DRAG_THUMB;
            mDrag = DRAG_NONE;
            if (aDragged)
            {
                mTarget = (int)Math.Round(Position);
            }
            return aDragged;
        }

        /// <summary>True while the list is being dragged (a row's press doesn't count).</summary>
        public bool IsDragging => mDrag == DRAG_ROWS || mDrag == DRAG_THUMB;

        /// <summary>The row of the entry shown, else the first of the five.</summary>
        public NavTarget NavDefault()
        {
            for (int i = 1; i <= 5; i++)
            {
                if (mRows[i].mEntry >= 0 && mRows[i].mEntry == mDetail)
                {
                    return new NavTarget(mRows[i]);
                }
            }
            return new NavTarget(mRows[1]);
        }

        /// <summary>Up/down on the pad: along the rows; from a button outside the list, to its last or first row.</summary>
        public void NavUpDown(bool theUp)
        {
            mWheel = false;
            int aSlot = FocusSlot();
            if (aSlot < 0)
            {
                MenuNav.Select(new NavTarget(mRows[theUp ? 5 : 1]));
                return;
            }
            int aNew = aSlot + (theUp ? -1 : 1);
            if (mEntries.Count <= 5)
            {
                // A short list doesn't scroll: the focus stays on its rows.
                aNew = Math.Clamp(aNew, 1, Math.Max(1, mEntries.Count));
            }
            if (aNew >= 0 && aNew < ROWS)
            {
                MenuNav.Select(new NavTarget(mRows[aNew]));
            }
        }

        /// <summary>The scroll bar's thumb in PC space: the five in view out of the list.</summary>
        private TRect Thumb()
        {
            TRect aTrack = TRACK;
            aTrack.Inflate(-6, -6);
            int aCount = Math.Max(mEntries.Count, 1);
            int aH = Math.Max(0x10, Math.Min(aTrack.mHeight, aTrack.mHeight * 5 / aCount));
            float aPos = mTop - mOffset;
            aPos = ((aPos % aCount) + aCount) % aCount;
            int aY = aTrack.mY + (int)((aTrack.mHeight - aH) * Math.Min(aPos / Math.Max(aCount - 5, 1), 1.0f));
            return new TRect(aTrack.mX, aY, aTrack.mWidth, aH);
        }

        /// <summary>The scroll bar (vf14), in PC space: a dark well, the yellow thumb and a selector frame.</summary>
        public void DrawTrack(Graphics g)
        {
            if (mEntries.Count <= 5)
            {
                return;
            }
            TRect aWell = TRACK;
            aWell.Inflate(-6, -6);
            g.SetColor(SexyUtil.MakeColor(0, 0x80));
            g.FillRect(aWell);
            g.SetColor(SexyUtil.MakeColor(0xfee715, 0xff));
            g.FillRect(Thumb());
            g.SetColorizeImages(false);
            BigMenuButton.DrawStretchedBox(g, TRACK, ConsoleRes.GetImage("IMAGE_DLG_SELECTORFRAME"));
        }

        /// <summary>
        /// Port addition: the logo of the pack shown (the page arrows' logo, without the arrow), centred over the list in
        /// the room between the top pipe and the first row, so the page is known with the arrows hidden for the pad.
        /// </summary>
        public static void DrawPackLogo(Graphics g, int theLogo)
        {
            Image aSheet = GameArrowButton.GetSheet();
            if (aSheet == null)
            {
                return;
            }
            TRect aSrc = GameArrowButton.GetLogoRect(theLogo);
            const int HEIGHT = 74;
            const int BOTTOM = 0x5e;
            int aW = aSrc.mWidth * HEIGHT / Math.Max(aSrc.mHeight, 1);
            g.SetColorizeImages(false);
            g.DrawImage(aSheet, new TRect(ROW_X + ROW_W / 2 - aW / 2, BOTTOM - HEIGHT, aW, HEIGHT), aSrc);
        }
    }
}
#endif
