#if !PEGGLE_CONSOLE
using System;

namespace Sexy
{
    /// <summary>
    /// Port addition (LAN Duel / Peg Party off Console): the edition's own Choose Character for an online match. Each
    /// device picks its own master alone (every master open, Random rolled here), with the Console's 30 seconds in the
    /// header (at 0 the master picked so far is taken). LAN Duel: DONE sends the pick (LanDuel.SendPick, the same CHAR
    /// message the Console's two-column select sends) and waits, the header saying so, until the other player's is in;
    /// Peg Party: DONE (or the time) hands the pick to LanParty.PickCharacter as the Console's does.
    /// </summary>
    public partial class CharacterDialog
    {
        /// <summary>This is a LAN duel's selection.</summary>
        private bool mLan;

        private const int LAN_TIME = 30;

        private long mLanTimerStart;

        private int mLanSecondsLeft = -1;

        /// <summary>The LAN duel's pick is sent; waiting for the other player's.</summary>
        private bool mLanDone;

        /// <summary>Set while closing the LAN duel's dialog itself (the DONE that closes it isn't a pick).</summary>
        private bool mLanFinishing;

        private bool mPartyTimeUp;

        private bool LanMobile => mLan || LanParty.OnBoard;

        private void CreateLanMobile()
        {
            if (!LanMobile)
            {
                return;
            }
            mLanTimerStart = Environment.TickCount64;
            mNextButton.SetVisible(false);
            mDoneButton.SetVisible(true);
            for (int i = 0; i < 0xc; i++)
            {
                mCharButtons[i].SetVisible(true);
                mCharButtons[i].SetDisabled(false);
            }
            if (mSelCharacters[0] < 0 || mSelCharacters[0] >= CHARACTER_RANDOM)
            {
                mSelCharacters[0] = 0;
            }
            UpdateLanHeader();
        }

        private void UpdateLanHeader()
        {
            string aHeader = SexyAppBase.Loc("Choose Character");
            if (mLanDone)
            {
                aHeader = SexyAppBase.Loc("Waiting for Player...");
            }
            else if (mLanSecondsLeft >= 0)
            {
                aHeader += " (" + mLanSecondsLeft + ")";
            }
            mDialogHeader = aHeader;
        }

        private void UpdateLanMobile()
        {
            if (!LanMobile || IsScrolling())
            {
                return;
            }
            int aLeft = Math.Max(0, LAN_TIME - (int)((Environment.TickCount64 - mLanTimerStart) / 1000));
            if (aLeft != mLanSecondsLeft)
            {
                mLanSecondsLeft = aLeft;
                if (aLeft > 0 && aLeft <= 5)
                {
                    ConsoleUISounds.Play("shot_clock_tick");
                }
                UpdateLanHeader();
            }
            if (aLeft <= 0 && !mLanDone && !mPartyTimeUp)
            {
                mPartyTimeUp = true;
                ButtonDepress(0x44c);
                return;
            }
            // Both in: the duel starts (the dialog closes through the normal DONE).
            if (mLan && mLanDone && LanDuel.BothPicked && !mLanFinishing)
            {
                mLanFinishing = true;
                mSelCharacters[0] = LanDuel.sPicks[0];
                mSelCharacters[1] = LanDuel.sPicks[1];
                ButtonDepress(0x44c);
            }
        }

        /// <summary>DONE in a LAN duel: the pick goes across and the dialog waits. True when handled (it stays up).</summary>
        private bool LanMobileDonePressed(int theId)
        {
            if (theId != 0x44c)
            {
                return false;
            }
            if (LanParty.OnBoard)
            {
                if (mSelCharacters[0] < 0)
                {
                    mSelCharacters[0] = CHARACTER_RANDOM;
                }
                return false;
            }
            if (!mLan || mLanFinishing)
            {
                return false;
            }
            if (mLanDone)
            {
                return true;
            }
            int aPick = mSelCharacters[0];
            if (aPick == CHARACTER_RANDOM || aPick < 0)
            {
                aPick = Math.Abs(SexyUtil.Rand()) % CHARACTER_RANDOM;
            }
            mSelCharacters[0] = aPick;
            mLanDone = true;
            PlayCharacterSound(aPick);
            LanDuel.SendPick(aPick, true);
            mDoneButton.SetDisabled(true);
            for (int i = 0; i < 0xc; i++)
            {
                mCharButtons[i].SetDisabled(true);
            }
            UpdateLanHeader();
            return true;
        }
    }
}
#endif
