using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Xna.Framework.Graphics;
using Sexy.Net;

namespace Sexy
{
    /// <summary>
    /// Peg Party's results, as PeggleParty runs them (update 0x3b3180: sub-step +0x2898, its clock +0x2894; draw vf17
    /// 0x3baf00; each pod's part in PegglePartySideView 0x3d1df4 / vf16 0x3cffec / vf10 0x3cfafc).
    /// <para>A round (UI state 6): the title rises from the foot, holds in the middle and flies off the top, then
    /// drops in small at the top (200 updates); the bars slide in and grow to each player's earlier total; the best
    /// shot of the round gets the "Best Shot!" bubble and a burst of stars (0x3d17a0); each round's "+score" rises
    /// into its total, which pops (0xb1 clock: merged at 30, done at 100); the leader's trophy flies out of their pod
    /// to the middle and back (0x3cede0 / 0x3cee8c, drawn by 0x3cf574).</para>
    /// <para>The final (state 9): "Final Results", the same bars, best shot and merge; then the big trophy and
    /// "WINNER:" with the winners' names; then the 4th, 3rd and 2nd ribbons fly to their pods from last place up,
    /// 80 updates apart (0x3cef38 / 0x3cf26c), each loser saddening. Then the Winner screen (state 10): the Best Shot
    /// cam (replayframe, the winner's best round replayed in it, its round number in the dial) slides in from the
    /// right, under "WINNER:" and the names, with "Exiting in %.2d seconds".</para>
    /// </summary>
    public static partial class LanParty
    {
        private enum ResultStep { Title, Bars, BestShot, Merge, Leader, Trophy, Explode, Done }
        private static ResultStep sStep;
        private static int sStepFrames, sResultFrames;

        /// <summary>Per pod: the bar's shown total, its round's "+score" until merged, the merge clock (0xb1, -1 idle),
        /// the bars' slide-in fader (+0x18c), the ribbon given (rank, -1 none) and its fly-in clock.</summary>
        private static readonly float[] sBarShown = new float[4];
        private static readonly int[] sRoundShown = new int[4], sMerge = { -1, -1, -1, -1 }, sRibbon = { -1, -1, -1, -1 },
            sRibbonClock = new int[4], sRank = new int[4];
        private static float sBarFade;
        /// <summary>0x3b3838: the fill's step (+0x28a0, one more every update), the points since the last tick (+0x289c),
        /// the final's 50-update hold after a bar completes (sub-step 1), each bar's completion (+0x2b8).</summary>
        private static int sBarSpeed, sBarTick, sBarHold;
        private static readonly bool[] sBarDone = new bool[4], sBarGone = new bool[4];
        /// <summary>The in-play leader's ribbon (+0x828, from the last results' ranks) and the "stays" wiggle's clock
        /// (0x3d0c84, -1 idle).</summary>
        private static readonly bool[] sLeader = new bool[4];
        private static readonly int[] sStayClock = { -1, -1, -1, -1 };
        private static int sLeaderPulse;

        /// <summary>The round's leader before these results (for "the trophy changes hands").</summary>
        private static int sPrevLeader = -1;
        private static int sTrophyMode, sTrophyClock;

        /// <summary>The leaders of the last results (+0x830: rank 0 then), whose pods the trophy leaves on a change; the
        /// pods it's flying from or to just now (mode 2 out of them, mode 1 into them); held in the middle.</summary>
        private static readonly bool[] sWasLeader = new bool[4], sTrophyPods = new bool[4];
        private static bool sTrophyMiddle;

        /// <summary>0x3d17a0's bubble and stars.</summary>
        private sealed class Spark
        {
            public float mX, mY, mVX, mVY, mAngle, mSpin;
            public int mAge, mLife, mColor, mSize;
        }
        private static readonly List<Spark> sSparks = new List<Spark>();
        private static readonly int[] sBubbleClock = { -1, -1, -1, -1 };
        private const int BUBBLE_LIFE = 300;

        /// <summary>The Winner screen (state 10) and its fader (the cam slides in by (1 - fade) * 1000).</summary>
        private static bool sWinnerScreen;
        private static float sWinnerFade;
        public static bool WinnerScreen => sWinnerScreen;

        private static int PreviousTotal(int slot) => sScores[slot] - sRoundScores[slot];

        private static int BestTotal()
        {
            int best = 1;
            for (int i = 0; i < 4; i++) if (Occupied(i)) best = Math.Max(best, sScores[i]);
            return best;
        }

        private static void BeginResultsPresentation()
        {
            sStep = ResultStep.Title; sStepFrames = 0; sResultFrames = 0;
            sBarFade = 0; sBarSpeed = 0; sBarTick = 0; sBarHold = 0;
            sTrophyMode = 0; sTrophyClock = 0; sTrophyMiddle = false; Array.Clear(sTrophyPods, 0, 4);
            sWinnerScreen = false; sWinnerFade = 0;
            sSparks.Clear(); sBarFx.Clear();
            foreach (var clocks in sStyleClocks) clocks.Clear();
            // Debug aid: SEXY_PARTY_RANKS=1 ranks the slots in order, so a scripted run can film every ribbon.
            bool fakeRanks = Environment.GetEnvironmentVariable("SEXY_PARTY_RANKS") == "1";
            for (int i = 0; i < 4; i++)
            {
                sBarShown[i] = 0; sRoundShown[i] = 0; sMerge[i] = -1; sRibbon[i] = -1; sRibbonClock[i] = 0;
                sBubbleClock[i] = -1; sPodSad[i] = false; sBarDone[i] = false; sBarGone[i] = false; sStayClock[i] = -1;
                int rank = 0;
                for (int j = 0; j < 4; j++) if (Occupied(j) && sScores[j] > sScores[i]) rank++;
                sRank[i] = fakeRanks ? i : rank;
            }
        }

        public static bool ResultsSettled => sPhase == Phase.Results && sStep == ResultStep.Done;

        private static void PlayGame(int sound) { if (sound >= 0) App.PlaySample(sound); }

        private static void UpdateResultsPresentation()
        {
            UpdateSparks();
            if (sPhase == Phase.Results) UpdateStyles();
            if (sPhase != Phase.Results) { sWinnerScreen = false; sWinnerFade = 0; StopReplay(); return; }
            sStepFrames++; sResultFrames++;
            for (int i = 0; i < 4; i++)
            {
                if (sBubbleClock[i] >= 0 && ++sBubbleClock[i] >= BUBBLE_LIFE) sBubbleClock[i] = -1;
                if (sRibbon[i] >= 0) sRibbonClock[i]++;
                // vf10 0x3cfafc: the "+score" rises for 30 updates, then joins the total; the pop runs to 100.
                if (sMerge[i] >= 0)
                {
                    sMerge[i]++;
                    if (sMerge[i] == 30) { sBarShown[i] += sRoundShown[i]; sRoundShown[i] = 0; }
                    if (sMerge[i] > 100) sMerge[i] = -1;
                }
            }
            if (sStep == ResultStep.Trophy || sStep == ResultStep.Leader) sTrophyClock++;
            for (int i = 0; i < 4; i++) if (sStayClock[i] >= 0 && ++sStayClock[i] > 100) sStayClock[i] = -1;
            switch (sStep)
            {
                case ResultStep.Title:
                    if (sStepFrames == 1) ConsoleUISounds.Play("round_result_text");
                    // The final's results: the menu theme as "Final Results" comes up.
                    if (sStepFrames == 1 && sFinal) App.PlayMenuMusic();
                    if (sStepFrames > 200) Next(ResultStep.Bars, "round_result_scores_in");
                    break;
                case ResultStep.Bars:
                    UpdateBars();
                    break;
                case ResultStep.BestShot:
                    // 0x3b34a0 (50 updates on): the round's best shot (every pod with the highest "+score").
                    if (sStepFrames == 50)
                    {
                        int top = 0;
                        for (int i = 0; i < 4; i++) if (Occupied(i)) top = Math.Max(top, sRoundShown[i]);
                        if (top > 0)
                            for (int i = 0; i < 4; i++)
                                if (Occupied(i) && sRoundShown[i] >= top) BestShotBurst(i);
                    }
                    if (sStepFrames > 150)
                    {
                        for (int i = 0; i < 4; i++) if (Occupied(i)) sMerge[i] = 0;
                        Next(ResultStep.Merge, null);
                    }
                    break;
                case ResultStep.Merge:
                    if (sStepFrames <= 100) break;
                    {
                        // Sub-step 4 (0x3b3530): a new leader is one at rank 0 now who wasn't (+0x830) last time.
                        int leader = -1;
                        bool changed = false, previous = false;
                        for (int i = 0; i < 4; i++)
                        {
                            if (!Occupied(i)) continue;
                            if (sRank[i] == 0 && leader < 0) leader = i;
                            if (sWasLeader[i]) previous = true;
                            if (sRank[i] == 0 && !sWasLeader[i]) changed = true;
                        }
                        if (!changed)
                        {
                            // 0x3b3d24: the leader keeps it: TROPHY_STAY and 0x3d0c84's wiggle and stars.
                            ConsoleUISounds.Play("stars_burst");
                            for (int i = 0; i < 4; i++) if (Occupied(i) && sRank[i] == 0) LeaderStays(i);
                            Next(ResultStep.Leader, null);
                            sStepFrames = 150;
                        }
                        else
                        {
                            // The ribbons go (0x3aea1c); the trophy leaves the last leader's pod for the middle (0x3cede0,
                            // WOOSH, mode 2 over 50), sub-step 6. With no leader before (the first round), straight to
                            // the middle (sub-step 7).
                            Array.Clear(sLeader, 0, 4);
                            Next(ResultStep.Leader, null);
                            if (previous)
                            {
                                for (int i = 0; i < 4; i++) sTrophyPods[i] = Occupied(i) && sWasLeader[i];
                                sTrophyMode = 2; sTrophyClock = 0;
                                PlayGame(Res.SOUND_WOOSH);
                            }
                            else sStepFrames = 49;
                        }
                        sPrevLeader = leader;
                        for (int i = 0; i < 4; i++) sWasLeader[i] = Occupied(i) && sRank[i] == 0;
                    }
                    break;
                case ResultStep.Leader:
                    // Sub-step 6 at 50 (0x3b369c): in the middle, SOUND_AWARD (AwardFanfareV2) and the stars (0x3af1d0).
                    if (sStepFrames == 50)
                    {
                        Array.Clear(sTrophyPods, 0, 4); sTrophyMode = 0; sTrophyMiddle = true;
                        AwardBurst();
                    }
                    // Sub-step 7 at 50 more (0x3b365c): into the new leader's pod (0x3cee8c: WOOSH, mode 1 over 50).
                    if (sStepFrames == 100)
                    {
                        sTrophyMiddle = false;
                        for (int i = 0; i < 4; i++) sTrophyPods[i] = Occupied(i) && sRank[i] == 0;
                        sTrophyMode = 1; sTrophyClock = 0;
                        PlayGame(Res.SOUND_WOOSH);
                    }
                    // Sub-step 8 at 50 more (0x3b378c): home; its pod wiggles (0x3d0c84) and the ribbons take the new
                    // ranks (0x3ae9f8).
                    if (sStepFrames == 150 && sTrophyMode == 1)
                    {
                        Array.Clear(sTrophyPods, 0, 4); sTrophyMode = 0;
                        for (int i = 0; i < 4; i++)
                        {
                            sLeader[i] = Occupied(i) && sRank[i] == 0;
                            if (sLeader[i]) LeaderStays(i);
                        }
                    }
                    if (sStepFrames > 150) Next(ResultStep.Done, null);
                    break;
                case ResultStep.Trophy:
                    // Sub-step 7 (0x3b365c): the trophy held full size in the middle for 50 updates (drawn while the
                    // step is 7), then every winner's pod takes it in (0x3cee8c: state 1, WOOSH, 100 - f^2 over 50).
                    if (sStepFrames == 50)
                    {
                        PlayGame(Res.SOUND_WOOSH);
                        sTrophyMode = 1; sTrophyClock = 0;
                    }
                    // Sub-step 8 (0x3b378c), 50 later: the winners' big ribbon (0x3d0c84: its glow and wiggle, the
                    // pod's shake, TROPHY_STAY and its stars).
                    if (sStepFrames == 100)
                    {
                        sTrophyMode = 0;
                        ConsoleUISounds.Play("stars_burst");
                        for (int i = 0; i < 4; i++) if (Occupied(i) && sRank[i] == 0) { sLeader[i] = true; LeaderStays(i); }
                    }
                    if (sStepFrames > 150) Next(ResultStep.Explode, null);
                    break;
                case ResultStep.Explode:
                {
                    // Sub-step 9 (0x3b36f8): every 80 updates the lowest bar still up bursts into stars (0x3d11dc).
                    if (sStepFrames < 80) break;
                    sStepFrames = 0;
                    int lowest = -1;
                    for (int i = 0; i < 4; i++)
                        if (Occupied(i) && BarTotal(i) > 0 && (lowest < 0 || BarTotal(i) < BarTotal(lowest))) lowest = i;
                    if (lowest < 0) { Next(ResultStep.Done, null); break; }
                    int low = BarTotal(lowest);
                    for (int i = 0; i < 4; i++) if (Occupied(i) && BarTotal(i) == low) ExplodeBar(i);
                    break;
                }
                case ResultStep.Done:
                    // 0x3ae9f8: the ranks the pods' ribbon goes by in play.
                    if (sStepFrames == 1) for (int i = 0; i < 4; i++) sLeader[i] = Occupied(i) && sRank[i] == 0 && sScores[i] > 0;
                    break;
            }
            // The Winner screen comes 100 updates after the final's results settle (0x3be2c0's wait).
            if (sFinal && sStep == ResultStep.Done && sStepFrames > 100 && !sWinnerScreen) { sWinnerScreen = true; StartReplay(); }
            if (sWinnerScreen)
            {
                sWinnerFade = Math.Min(1, sWinnerFade + 0.02f);
                UpdateReplay();
            }
        }

        private static int BarTotal(int slot) => (int)sBarShown[slot] + sRoundShown[slot];

        /// <summary>Sub-step 2 (0x3b3838): the bars slide in on +0x2848 (0.8 up by 0.01); then each bar's blue part fills
        /// to its earlier total and its green part to the round's, by a step that grows by one every update
        /// (SCORE_BAR_TICK every 1,000 points, SCORE_BAR_FILL when all are full). The final's bars start from nothing,
        /// and each one's ribbon comes as it completes, the fill holding 50 updates after it (sub-step 1).</summary>
        private static void UpdateBars()
        {
            if (sStepFrames == 1)
            {
                sBarFade = 0.8f; sBarSpeed = 0; sBarTick = 0; sBarHold = 0;
                for (int i = 0; i < 4; i++)
                {
                    sBarShown[i] = sFinal ? 0 : PreviousTotal(i); sRoundShown[i] = 0; sBarDone[i] = !Occupied(i);
                }
            }
            if (sBarFade < 1) { sBarFade = Math.Min(1, sBarFade + 0.01f); return; }
            if (sBarHold > 0) { if (--sBarHold == 0) sBarSpeed = 0; return; }
            sBarSpeed++;
            int moved = 0;
            bool all = true;
            for (int i = 0; i < 4; i++)
            {
                if (sBarDone[i]) continue;
                int blue = PreviousTotal(i), round = Math.Max(0, sRoundScores[i]);
                int d;
                if (sBarShown[i] < blue) { d = Math.Min(blue - (int)sBarShown[i], sBarSpeed); sBarShown[i] += d; }
                else
                {
                    d = Math.Min(round - sRoundShown[i], sBarSpeed); sRoundShown[i] += d;
                    // (0x3cf85c: the green part's count fades the pod's pegs, then its markers.)
                    PodFadeCount(i, sRoundShown[i], StylePoints(i));
                }
                moved = Math.Max(moved, d);
                if (sBarShown[i] >= blue && sRoundShown[i] >= round) BarComplete(i);
                else all = false;
            }
            sBarTick += moved;
            if (sBarTick > 1000) { sBarTick -= 1000; ConsoleUISounds.Play("score_bar_move"); }
            if (all && sBarHold == 0)
            {
                ConsoleUISounds.Play("all_scores_fill");
                Next(sFinal ? ResultStep.Trophy : ResultStep.BestShot, null);
                if (sFinal) ConsoleUISounds.Play("stars_burst");
            }
        }

        /// <summary>0x3b3bb4: a bar is full. In the final its place's ribbon flies in (0x3cef38, RIBBON_2ND..4TH; the
        /// local loser sighs and its master saddens), and the fill holds for 50 updates.</summary>
        private static void BarComplete(int slot)
        {
            sBarDone[slot] = true;
            if (!sFinal)
            {
                // (0x3b40f4: between rounds a full bar saddens every master behind the leader, the local one
                // sighing, and cheers the leader back up: 0x3d3440 / 0x3d3468.)
                bool behind = sRank[slot] > 0;
                if (behind && !sPodSad[slot] && slot == LocalSlot) PlayGame(Res.SOUND_SIGH);
                sPodSad[slot] = behind;
                return;
            }
            int rank = sRank[slot];
            sBarHold = 50;
            // (0x3cef38 returns for first place: the winner's ribbon comes with "WINNER:", 0x3b378c.)
            if (rank <= 0) return;
            sRibbon[slot] = rank; sRibbonClock[slot] = 0;
            sPodSad[slot] = true;
            if (slot == LocalSlot) PlayGame(Res.SOUND_SIGH);
            PlayGame(Res.SOUND_TEXT_WOOSH);
            ConsoleUISounds.Play(rank >= 3 ? "4th_place_ribbon" : rank == 2 ? "3rd_place_ribbon" : "2rd_place_ribbon");
        }

        /// <summary>0x3d0c84: the leader keeps the trophy: the pod shakes 10, ten stars from its ribbon, which wiggles.</summary>
        private static void LeaderStays(int slot)
        {
            sStayClock[slot] = 0;
            sShake[slot] = Math.Max(sShake[slot], 10);
            TPoint at = TrophyHome(slot);
            for (int i = 0; i < 10; i++)
            {
                float angle = (float)(sSparkRand.NextDouble() * Math.PI * 2), speed = 2 + (float)sSparkRand.NextDouble() * 3;
                AddSpark(at.mX, at.mY, (float)Math.Cos(angle) * speed, (float)Math.Sin(angle) * speed - 1.5f,
                    sSparkRand.Next(30) + 60, sSparkRand.Next(20) + 20, SPARK_COLORS[sSparkRand.Next(SPARK_COLORS.Length)]);
            }
        }

        /// <summary>0x3af1d0: SOUND_AWARD and forty stars in a ring about the middle's trophy (280, 270), 0.157 apart, 100
        /// updates each.</summary>
        private static void AwardBurst()
        {
            PlayGame(Res.SOUND_AWARD);
            float cx = Constants.CONSOLE_PC_ORIGIN_X + 280, cy = Constants.CONSOLE_PC_ORIGIN_Y + 270;
            for (int i = 0; i < 40; i++)
            {
                float angle = i * 0.15707964f, speed = 3 + (float)sSparkRand.NextDouble() * 2;
                AddSpark(cx, cy, (float)Math.Cos(angle) * speed, (float)Math.Sin(angle) * speed, 100,
                    (sSparkRand.Next(100) + 60) / 4, SPARK_COLORS[sSparkRand.Next(SPARK_COLORS.Length)]);
            }
        }

        /// <summary>0x3d11dc: SCORE_BAR_EXPLODE (EXPLODE_WIN for the winner), stars over the bar in eight rows of ten
        /// (from x 140 along its length, y 45 to 115 in the pod's 0.9 space), and the bar's gone.</summary>
        private static void ExplodeBar(int slot)
        {
            ConsoleUISounds.Play(sRank[slot] == 0 ? "score_bar_explodes_2" : "score_bar_explodes");
            int row = Math.Max(0, PodRow(slot));
            float scale = 600f / BestTotal() * sBarFade;
            float length = BarTotal(slot) * scale;
            for (int r = 0; r < 8; r++)
                for (int k = 0; k < 10; k++)
                {
                    float x = 140 + length * k / 10, y = 45 + r * 10;
                    float angle = (float)((sSparkRand.Next(1000) / 500.0 - 1) * Math.PI);
                    float speed = 1 + (float)sSparkRand.NextDouble() * 4;
                    AddSpark(PodX + x * PodScale, PodY(row) + y * PodScale, (float)Math.Cos(angle) * speed, (float)Math.Sin(angle) * speed - 2,
                        sSparkRand.Next(30) + 100, sSparkRand.Next(30) + 20, SPARK_COLORS[sSparkRand.Next(SPARK_COLORS.Length)]);
                }
            sBarShown[slot] = 0; sRoundShown[slot] = 0; sBarGone[slot] = true;
        }

        private static void Next(ResultStep step, string sound)
        {
            sStep = step; sStepFrames = 0;
            if (sound != null) ConsoleUISounds.Play(sound);
        }

        // ---- Best Shot! (0x3d17a0: BEST_SHOT, the bubble (effect 9, 300 updates) and ten stars (effect 10)) ----

        /// <summary>(Its own generator: the boards' must not move during the results.)</summary>
        private static readonly Random sSparkRand = new Random();
        private static readonly int[] SPARK_COLORS = { 0xffff00, 0xff00ff, 0x00ff00, 0x00ffff, 0xff8000, 0xffffff };

        private static void BestShotBurst(int slot)
        {
            ConsoleUISounds.Play("stars_burst");
            sBubbleClock[slot] = 0;
            var r = sSparkRand;
            TPoint at = BarEnd(slot);
            for (int i = 0; i < 10; i++)
            {
                // Up and out: (r%1000/500 - 1) * 90 degrees either side of straight up, 5.6 +/- 0.15.
                float angle = (float)(((r.Next(1000) / 500f - 1) * 90 - 90) * Math.PI / 180);
                float speed = 5.6f + (r.Next(1000) / 500f - 1) * 0.15f * 5.6f;
                sSparks.Add(new Spark
                {
                    mX = at.mX, mY = at.mY, mVX = (float)Math.Cos(angle) * speed, mVY = (float)Math.Sin(angle) * speed,
                    mAngle = r.Next(360) * (float)Math.PI / 180, mSpin = (r.Next(1000) / 1000f * 0.1f + 0.02f) * (i % 2 == 0 ? 1 : -1),
                    mLife = r.Next(30) + 100, mSize = r.Next(30) + 20,
                    mColor = SPARK_COLORS[r.Next(SPARK_COLORS.Length)],
                });
            }
        }

        private static void AddSpark(float x, float y, float vx, float vy, int life, int size, int color)
        {
            sSparks.Add(new Spark
            {
                mX = x, mY = y, mVX = vx, mVY = vy, mAngle = sSparkRand.Next(360) * (float)Math.PI / 180,
                mSpin = (sSparkRand.Next(1000) / 1000f * 0.1f + 0.02f) * (sSparkRand.Next(2) == 0 ? 1 : -1),
                mLife = life, mSize = size, mColor = color,
            });
        }

        private static void UpdateSparks()
        {
            for (int i = sSparks.Count - 1; i >= 0; i--)
            {
                Spark s = sSparks[i];
                s.mX += s.mVX; s.mY += s.mVY; s.mVY += 0.1f; s.mVX *= 0.99f;
                if (++s.mAge >= s.mLife) sSparks.RemoveAt(i);
            }
        }

        /// <summary>Where a pod's bar ends, in the screen (the bubble's place: 0x3d17a0's total / best * 600 + 150, 130).</summary>
        private static TPoint BarEnd(int slot)
        {
            int row = Math.Max(0, PodRow(slot));
            float x = (sScores[slot] / (float)BestTotal()) * 600 + 150;
            return new TPoint(PodX + (int)(x * PodScale), PodY(row) + (int)(130 * PodScale));
        }

        // ---- The round's style shots on the bar (0x3d9278) ----

        /// <summary>Per slot: this round's style shots (their names and scores) as their board scored them.</summary>
        private static readonly List<(string mName, int mScore)>[] sStyles = { new(), new(), new(), new() };

        /// <summary>Per slot: the style shots the growing bar has reached (their clocks, from 0).</summary>
        private static readonly List<int>[] sStyleClocks = { new(), new(), new(), new() };

        /// <summary>LogicMgr.DoStyleShot on this device's board: noted for its round's results.</summary>
        public static void NoteStyleShot(LogicMgr logic, string name, int score)
        {
            if (!OnBoard || IsMirrorBoard(logic) || sPhase != Phase.Playing || sWaiting || string.IsNullOrEmpty(name)) return;
            List<(string, int)> list = sStyles[LocalSlot];
            if (list.Count < 32) list.Add((name, score));
        }

        private static void WriteStyles(BinaryWriter w, int slot)
        {
            w.Write(sStyles[slot].Count);
            foreach (var (name, score) in sStyles[slot]) { w.Write(name ?? ""); w.Write(score); }
        }

        private static void ReadStyles(int slot, BinaryReader r)
        {
            int count = r.ReadInt32();
            if (count < 0 || count > 32) throw new InvalidDataException();
            sStyles[slot].Clear();
            for (int i = 0; i < count; i++)
            {
                string name = r.ReadString(); int score = r.ReadInt32();
                if (name.Length > 64 || score < 0) throw new InvalidDataException();
                sStyles[slot].Add((name, score));
            }
        }

        private static int StylePoints(int slot)
        {
            int total = 0;
            foreach (var st in sStyles[slot]) total += st.mScore;
            return total;
        }

        /// <summary>The next round's list starts empty (its turn begins).</summary>
        private static void ClearStyles(int slot) { sStyles[slot].Clear(); sStyleClocks[slot].Clear(); }

        /// <summary>Where along the round's part of the bar the style shot's points end (a fraction of the round).</summary>
        private static float StyleAt(int slot, int index)
        {
            int round = Math.Max(1, sRoundScores[slot]), at = 0;
            // (The style points come last in the shot's score: they're laid out from the round part's end back.)
            int total = 0;
            foreach (var st in sStyles[slot]) total += st.mScore;
            int start = Math.Max(0, round - total);
            for (int i = 0; i <= index && i < sStyles[slot].Count; i++) at += sStyles[slot][i].mScore;
            return Math.Clamp((start + at) / (float)round, 0, 1);
        }

        /// <summary>0x3d9278's effects at the bar's end: IMAGE_PARTY_HALO_OVER/UNDER (type 0x13; six, 25 updates apart in
        /// pairs, 50 long, drifting back 0.5 a frame, scale 0.3 + t / 100, alpha in and out over 20) and IMAGE_SPACESTAR
        /// sparkles (type 0x14; sixty, up to 20 updates late, 30..80 long, 2..6 px, drifting right 0.3..0.9, tinted
        /// 0xffff88), at y 100 (the bar's middle) in the pod's 0.9 space.</summary>
        private sealed class BarFx
        {
            public int mSlot, mType, mClock, mLife, mSize;
            public float mX, mY, mVX, mVY;
        }
        private static readonly List<BarFx> sBarFx = new List<BarFx>();

        /// <summary>The bar's end in the pod's 0.9 space (0x3cf8d8: its shown total / the best * 600 + 140).</summary>
        private static float BarEndX(int slot) => BarTotal(slot) / (float)BestTotal() * 600 * sBarFade + 140;

        /// <summary>As the bars grow: each style shot the green part reaches (0x3d9278: its points counted) gets the
        /// halos, the sparkles, SOUND_STYLE_SHOT_FILL, and its name and points rising in green from the bar's end.</summary>
        private static void UpdateStyles()
        {
            for (int i = sBarFx.Count - 1; i >= 0; i--)
            {
                BarFx fx = sBarFx[i];
                if (++fx.mClock < 0) continue;
                if (fx.mClock > fx.mLife) { sBarFx.RemoveAt(i); continue; }
                fx.mX += fx.mVX; fx.mY += fx.mVY;
            }
            for (int slot = 0; slot < 4; slot++)
            {
                List<int> clocks = sStyleClocks[slot];
                for (int k = 0; k < clocks.Count; k++) clocks[k]++;
                if (!Occupied(slot) || clocks.Count >= sStyles[slot].Count || sRoundShown[slot] <= 0) continue;
                float grown = sRoundScores[slot] > 0 ? sRoundShown[slot] / (float)sRoundScores[slot] : 0;
                if (sStep > ResultStep.Bars || grown >= StyleAt(slot, clocks.Count))
                {
                    clocks.Add(0);
                    ConsoleUISounds.Play("style_shots");
                    float x = BarEndX(slot);
                    for (int i = 0; i < 6; i++)
                        sBarFx.Add(new BarFx { mSlot = slot, mType = 0x13, mX = x, mY = 100, mVX = -0.5f, mLife = 50,
                            mClock = -(i / 2) * 25, mSize = i % 2 });
                    for (int i = 0; i < 60; i++)
                    {
                        float r = (sSparkRand.Next(1000) / -1000f + 0.5f) * 60;
                        sBarFx.Add(new BarFx { mSlot = slot, mType = 0x14, mX = x, mY = 100 + r, mVX = (sSparkRand.Next(60) + 30) * 0.01f,
                            mVY = r * 0.01f, mClock = -(sSparkRand.Next(20)), mLife = sSparkRand.Next(50) + 30, mSize = sSparkRand.Next(3) + 1 });
                    }
                }
            }
        }

        /// <summary>The halos and sparkles, in the pod's 0.9 space (theOver: the over-halos and sparkles, else the under).</summary>
        private static void DrawBarFx(Graphics g, int slot, bool theOver)
        {
            if (sBarFx.Count == 0) return;
            Image over = Art("halo_over"), under = Art("halo_under");
            Image star = Res.IMAGE_SPACESTAR ?? Res.IMAGE_FEVERGLOWSTAR;
            g.PushState();
            g.SetColorizeImages(true);
            g.SetDrawMode(Graphics.DrawMode.DRAWMODE_ADDITIVE);
            foreach (BarFx fx in sBarFx)
            {
                if (fx.mSlot != slot || fx.mClock < 0) continue;
                int t = fx.mClock;
                if (fx.mType == 0x13)
                {
                    if ((fx.mSize == 1) != theOver) continue;
                    Image img = fx.mSize == 1 ? over : under;
                    if (img == null) continue;
                    float a = t < 20 ? t / 20f : t > fx.mLife - 20 ? (fx.mLife - t) / 20f : 1;
                    int c = (int)(255 * a);
                    g.SetColor(new Microsoft.Xna.Framework.Color(c, c, c, 255));
                    float sc = t * 0.01f + 0.3f;
                    int w = (int)(img.mWidth * sc), h = (int)(img.mHeight * sc);
                    g.DrawImage(img, new TRect((int)fx.mX - w / 2, (int)fx.mY - h / 2, w, h), new TRect(0, 0, img.mWidth, img.mHeight));
                }
                else if (theOver && star != null)
                {
                    int a = 355 - fx.mSize * 100;
                    if (t < 20) a = t * a / 20;
                    else if (t > fx.mLife - 30) a = a * (fx.mLife - t) / 30;
                    g.SetColor(SexyUtil.MakeColor(0xffff88, Math.Clamp((int)(a * 0.9f), 0, 255)));
                    int size = fx.mSize * 2;
                    g.DrawImage(star, new TRect((int)fx.mX - fx.mSize, (int)fx.mY - fx.mSize, size, size), new TRect(0, 0, star.mWidth, star.mHeight));
                }
            }
            g.PopState();
        }

        /// <summary>The style shots' names and points (0x3d351c floating texts in 0x80ff80, 150..200 updates): each one
        /// reached rises from the bar's end, its name over its points, the newest bright and the earlier ones faded.</summary>
        private static void DrawStyles(Graphics g, int slot)
        {
            List<int> clocks = sStyleClocks[slot];
            if (clocks.Count == 0 || sRoundShown[slot] <= 0 || WinnerHide >= 1) return;
            float scale = 600f / BestTotal() * sBarFade;
            float left = 140 + 35 + sBarShown[slot] * scale, width = sRoundShown[slot] * scale;
            g.PushState();
            g.SetColorizeImages(true);
            for (int k = 0; k < clocks.Count; k++)
            {
                var (name, score) = sStyles[slot][k];
                float at = StyleAt(slot, k), from = k == 0 ? Math.Max(0, at - 0.5f) : StyleAt(slot, k - 1);
                int cx = (int)(left + width * (from + at) / 2);
                int t = clocks[k];
                int a = k == clocks.Count - 1 ? Math.Min(255, t * 255 / 15) : 90;
                a = (int)(a * (1 - WinnerHide));
                g.SetColor(SexyUtil.MakeColor(0x80ff80, a));
                Font big = LanUi.F16, small = LanUi.F12;
                g.SetFont(big);
                string title = name.ToUpperInvariant();
                g.DrawString(title, cx - big.StringWidth(title) / 2, 106);
                if (score > 0)
                {
                    string points = "+" + SexyUtil.CommaSeperate(score);
                    g.SetFont(small);
                    g.DrawString(points, cx - small.StringWidth(points) / 2, 124);
                }
            }
            g.PopState();
            g.SetColorizeImages(false);
        }

        // ---- Drawing ----

        /// <summary>0x3cf01c from (140, 55) in the pod's 0.9 space, before the pod: the round in its size's colour
        /// (cel 0/100/200/300 over 25,000 / 75,000 / 125,000) from the total's end, then the total in blue on top.</summary>
        private static void DrawResultBar(Graphics g, int slot)
        {
            Image bar = Art("resultsbar");
            if (bar == null || WinnerHide >= 1 || sBarGone[slot] && sPhase == Phase.Results) return;
            // (0x3d1df4 draws it always: out of the results at no width, its green end peeking out from behind the pod.)
            float fade = sPhase == Phase.Results ? sBarFade : 0;
            float scale = 600f / BestTotal() * fade * (1 - WinnerHide);
            int prevW = (int)(sBarShown[slot] * scale), roundW = (int)(sRoundShown[slot] * scale);
            int round = sRoundShown[slot];
            int cel = round > 125000 ? 300 : round > 75000 ? 200 : round > 25000 ? 100 : 0;
            int rx = prevW - 50, rw = roundW + 50;
            if (roundW > 49) { rx = prevW - 17; rw = roundW + 17; }
            if (prevW <= 0) { rx -= 25; rw += 25; }
            g.SetColorizeImages(false);
            if (sPhase == Phase.Results) DrawBarFx(g, slot, false);
            if (roundW > 0 || prevW <= 0) g.DrawImageBox(new TRect(0, cel, 75, 98), new TRect(140 + 35 + rx, 56, Math.Max(rw, 50), 97), bar);
            if (prevW > 0) g.DrawImageBox(new TRect(0, 400, 75, 98), new TRect(140 - 15, 55, prevW + 50, 98), bar);
            if (sPhase == Phase.Results) DrawBarFx(g, slot, true);
        }

        /// <summary>0x3d1df4's text past the pod: the total (24 pt at (170, 105), popping as the round joins it) and the
        /// "+score" (16 pt at (170, 135), rising 30 onto the total as it merges); then the ribbon flying to its place.</summary>
        private static void DrawResultScores(Graphics g, int slot)
        {
            if (sBarFade <= 0 || WinnerHide >= 1) return;
            DrawStyles(g, slot);
            int a = (int)(255 * (1 - WinnerHide));
            g.SetColorizeImages(true);
            g.SetColor(SexyUtil.MakeColor(0xffffff, a));
            int t = sMerge[slot];
            if (sRoundShown[slot] > 0 && !sFinal)
            {
                g.SetFont(LanUi.F16);
                g.DrawString("+" + SexyUtil.CommaSeperate(sRoundShown[slot]), 170, 135 - (t >= 0 && t < 30 ? t : 0));
            }
            int total = (int)sBarShown[slot] + (sFinal ? sRoundShown[slot] : 0);
            if (total > 0)
            {
                Font font = LanUi.F24;
                string text = SexyUtil.CommaSeperate(total);
                g.SetFont(font);
                if (t >= 30)
                {
                    // The pop: sin(t / 4) * 0.3 * (100 - t) / 100 + 1, about the text's middle.
                    float s = (float)Math.Sin(t * 0.25f) * 0.3f * (100 - t) / 100f + 1;
                    LanDraw.PushScale(g, 2 - s, s, 170 + font.StringWidth(text) / 2, 75);
                    g.DrawString(text, 170, 105);
                    Graphics.PopTransform();
                }
                else g.DrawString(text, 170, 105);
            }
            if (sRibbon[slot] >= 0)
            {
                Image ribbon = Art(new[] { "ribbon1st", "ribbon2nd", "ribbon3rd", "ribbon4th" }[sRibbon[slot]]);
                if (ribbon != null)
                {
                    // 0x3cf26c (mode 5, p = 100 - f^2 * 100, f the clock * 2 over 100), in the screen's space: from
                    // (100, the pod's y + 50), 83 wide, straight to its place beside the name, (110 + w/2, 40 + h/2) of
                    // the pod, at 0.8 its size. Here in the pod's 0.9 space (the pods at x 172).
                    Image first = Art("ribbon1st") ?? ribbon;
                    float f = Math.Min(1, sRibbonClock[slot] * 2 / 100f), p = 1 - f * f;
                    float endX = 110 + first.mWidth / 2f, endY = 40 + first.mHeight / 2f;
                    float startX = (100 - PodX) / PodScale, startY = 50 / PodScale;
                    float endW = ribbon.mWidth * 0.8f / PodScale, startW = 83 / PodScale;
                    float w = endW + (startW - endW) * p, h = w * ribbon.mHeight / ribbon.mWidth;
                    float cx = endX + (startX - endX) * p, cy = endY + (startY - endY) * p;
                    g.SetColor(SexyUtil.MakeColor(0xffffff, a));
                    g.DrawImage(ribbon, new TRect((int)(cx - w / 2), (int)(cy - h / 2), (int)w, (int)h), new TRect(0, 0, ribbon.mWidth, ribbon.mHeight));
                }
            }
            g.SetColorizeImages(false);
        }

        /// <summary>0x3cf574: the trophy and its additive glow, from theFrom (size 0) to the middle-left at (280, 300),
        /// 300 across, by thePercent.</summary>
        private static void DrawTrophy(Graphics g, TPoint theFrom, float thePercent)
        {
            Image trophy = Art("trophy"), glow = Art("tfx_glow");
            float f = Math.Clamp(thePercent / 100f, 0, 1);
            if (f <= 0) return;
            float size = 300 * f * 0.9f;
            // (Its goal in the PS3's 800x600 space, from the board's (208, 34).)
            float gx = Constants.CONSOLE_PC_ORIGIN_X + 280, gy = Constants.CONSOLE_PC_ORIGIN_Y + 300;
            float cx = theFrom.mX + (gx - theFrom.mX) * f, cy = theFrom.mY + (gy - theFrom.mY) * f;
            var rect = new TRect((int)(cx - size / 2), (int)(cy - size / 2), (int)size, (int)size);
            g.PushState();
            g.SetColorizeImages(true);
            if (glow != null)
            {
                g.SetDrawMode(Graphics.DrawMode.DRAWMODE_ADDITIVE);
                int a = (int)(f * 255);
                g.SetColor(new Microsoft.Xna.Framework.Color(a, a, a, a));
                g.DrawImage(glow, rect, new TRect(0, 0, glow.mWidth, glow.mHeight));
                g.SetDrawMode(Graphics.DrawMode.DRAWMODE_NORMAL);
            }
            g.SetColor(SexyUtil.MakeColor(0xffffff));
            if (trophy != null) g.DrawImage(trophy, rect, new TRect(0, 0, trophy.mWidth, trophy.mHeight));
            g.PopState();
        }

        private static TPoint TrophyHome(int slot)
        {
            int row = Math.Max(0, PodRow(slot));
            // (ribbon1st's middle + (120, 40) in the pod's 0.9 space.)
            return new TPoint(PodX + (int)((18 + 120) * PodScale), PodY(row) + (int)((21 + 40) * PodScale));
        }

        /// <summary>1dedac: the bubble fades in over 20 and out over the last 80; it pops up from its foot (a quick
        /// overshoot for 30 updates, then a slow wobble, sin(t * 0.075) * 0.05 + 1).</summary>
        private static void DrawBubble(Graphics g, int slot)
        {
            int t = sBubbleClock[slot];
            Image bubble = Art("bestshot");
            if (t < 0 || bubble == null) return;
            int a = t < 20 ? t * 255 / 20 : t > BUBBLE_LIFE - 80 ? (BUBBLE_LIFE - t) * 255 / 80 : 255;
            float pop = t < 30 ? (float)Math.Sin(Math.Min(1, t / 20f) * Math.PI * 0.75) / 0.7071f : 1;
            float wobble = (float)Math.Sin(t * 0.075f) * 0.05f + 1;
            float s = t < 30 ? pop : t < 40 ? pop + (wobble - pop) * (t - 30) / 10f : wobble;
            TPoint at = BarEnd(slot);
            // (1dedac: the art at its own size, y by the pop, in the pod's 0.9 space.)
            int w = (int)(bubble.mWidth * PodScale), h = (int)(bubble.mHeight * PodScale * s);
            g.PushState();
            g.SetColorizeImages(true);
            g.SetColor(SexyUtil.MakeColor(0xffffff, Math.Clamp(a, 0, 255)));
            g.DrawImage(bubble, new TRect(at.mX - w / 2, at.mY - h, w, h), new TRect(0, 0, bubble.mWidth, bubble.mHeight));
            g.PopState();
        }

        private static void DrawSparks(Graphics g)
        {
            Image star = Res.IMAGE_FEVERGLOWSTAR;
            if (star == null || sSparks.Count == 0) return;
            g.PushState();
            g.SetColorizeImages(true);
            g.SetDrawMode(Graphics.DrawMode.DRAWMODE_ADDITIVE);
            foreach (Spark s in sSparks)
            {
                float fade = s.mLife - s.mAge < 50 ? (s.mLife - s.mAge) / 50f : 1;
                var tr = new Transform();
                tr.RotateRad(s.mAngle + s.mSpin * s.mAge);
                float sc = s.mSize / (float)star.mWidth;
                tr.Scale(sc, sc);
                g.SetColor(SexyUtil.MakeColor(((int)((s.mColor >> 16 & 0xff) * fade) << 16) | ((int)((s.mColor >> 8 & 0xff) * fade) << 8) | (int)((s.mColor & 0xff) * fade)));
                g.DrawImageTransform(star, tr, s.mX, s.mY);
            }
            g.PopState();
        }

        /// <summary>How far the Winner screen has hidden the bars (they leave as the cam comes in).</summary>
        private static float WinnerHide => sWinnerScreen ? sWinnerFade : 0;

        /// <summary>vf17 0x3baf00 in the PS3's 800x600 space (here translated to the board's (208, 34)).</summary>
        private static void DrawResultsOverlay(Graphics wide)
        {
            var g = wide.Create();
            g.Translate(Constants.CONSOLE_PC_ORIGIN_X, Constants.CONSOLE_PC_ORIGIN_Y);
            Font levelUp = (Font)ConsoleRes.GetFontById("LEVELUP") ?? LanUi.F24;
            if (sWinnerScreen) DrawBestShotCam(g);
            else DrawResultsTitle(g, levelUp);
            if (sFinal && (sStep >= ResultStep.Trophy || sWinnerScreen)) DrawWinners(g, levelUp);
            if (sStep == ResultStep.Trophy && !sWinnerScreen)
            {
                // (0x3bb93c: full size in the middle while the step is 7; then 0x3d02xx's state 1 into each winner.)
                if (sStepFrames < 50)
                    DrawTrophy(wide, new TPoint(Constants.CONSOLE_PC_ORIGIN_X + 280, Constants.CONSOLE_PC_ORIGIN_Y + 300), 100);
                else if (sTrophyMode == 1)
                {
                    float f = Math.Min(1, sTrophyClock * 2 / 100f);
                    for (int i = 0; i < 4; i++)
                        if (Occupied(i) && sRank[i] == 0) DrawTrophy(wide, TrophyHome(i), 100 - f * f * 100);
                }
            }
            if (sStep == ResultStep.Leader && !sWinnerScreen)
            {
                // vf16 0x3cffec: mode 2 out of the pod (sqrt), mode 1 into it (1 - f^2), f the clock * 2 over 100.
                if (sTrophyMiddle)
                    DrawTrophy(wide, new TPoint(Constants.CONSOLE_PC_ORIGIN_X + 280, Constants.CONSOLE_PC_ORIGIN_Y + 300), 100);
                else if (sTrophyMode != 0)
                {
                    float f = Math.Min(1, sTrophyClock * 2 / 100f);
                    float p = sTrophyMode == 2 ? (float)Math.Sqrt(f) * 100 : 100 - f * f * 100;
                    for (int i = 0; i < 4; i++) if (sTrophyPods[i]) DrawTrophy(wide, TrophyHome(i), p);
                }
            }
            for (int i = 0; i < 4; i++) if (Occupied(i)) DrawBubble(wide, i);
        }

        /// <summary>The title in FONT_LEVELUP, centred on x 480: up from 600 over 50 updates, held at 300 to 130, off the
        /// top by 180, then at 0.6 down to 30 by 200, where it stays.</summary>
        private static void DrawResultsTitle(Graphics g, Font font)
        {
            string title = sFinal ? SexyAppBase.Loc("Final Results") : SexyAppBase.Loc("Round %d Results").Replace("%d", sRound.ToString());
            int w = font.StringWidth(title);
            int t = sResultFrames;
            g.SetColorizeImages(true);
            g.SetColor(SexyUtil.MakeColor(0xffffff));
            g.SetFont(font);
            if (t < 180)
            {
                int y = t < 50 ? 600 - t * 6 : t < 130 ? 300 : 300 - (t - 130) * 370 / 50;
                g.DrawString(title, 480 - w / 2, y);
            }
            else
            {
                int y = t < 200 ? (t - 180) * 5 - 70 : 30;
                LanDraw.PushScale(g, 0.6f, 0.6f, 480, y);
                g.DrawString(title, 480 - w / 2, y);
                Graphics.PopTransform();
            }
        }

        /// <summary>"WINNER:" at 0.8 about (480, 100), then each winner's name 60 apart from 165 (fitted to 500).</summary>
        private static void DrawWinners(Graphics g, Font font)
        {
            g.SetColorizeImages(true);
            g.SetColor(SexyUtil.MakeColor(0xffffff));
            g.SetFont(font);
            string label = SexyAppBase.Loc("WINNER:");
            LanDraw.PushScale(g, 0.8f, 0.8f, 480, 100);
            g.DrawString(label, 480 - font.StringWidth(label) / 2, 100);
            Graphics.PopTransform();
            int y = 105;
            for (int i = 0; i < 4; i++)
            {
                if (!Occupied(i) || sRank[i] != 0) continue;
                y += 60;
                string name = GetName(i);
                int w = font.StringWidth(name);
                float s = w > 500 ? 500f / w : 1;
                LanDraw.PushScale(g, s, s, 480, y);
                g.DrawString(name, 480 - w / 2, y);
                Graphics.PopTransform();
            }
        }

        /// <summary>State 10: the replay at (280, 200) 400x300, replayframe at (230, 150), the round in the dial
        /// (FONT_BALLSLEFT centred on 699, 526), all pushed right by (1 - fade) * 1000.</summary>
        private static void DrawBestShotCam(Graphics g)
        {
            int dx = (int)((1 - sWinnerFade) * 1000);
            g.SetColorizeImages(false);
            g.SetColor(SexyUtil.MakeColor(0xffffff));
            if (sReplayImage != null && sReplay != null)
                g.DrawImage(sReplayImage, new TRect(dx + 280, 200, 400, 300), new TRect(0, 0, sReplayImage.mWidth, sReplayImage.mHeight));
            else
            {
                g.SetColor(new Microsoft.Xna.Framework.Color(0, 0, 0, 255));
                g.FillRect(dx + 280, 200, 400, 300);
            }
            Image frame = Art("replayframe");
            if (frame != null) g.DrawImage(frame, dx + 230, 150);
            if (sReplayRound > 0)
            {
                Font font = (Font)ConsoleRes.GetFontById("BALLSLEFT") ?? LanUi.F24;
                string text = sReplayRound.ToString();
                g.SetFont(font);
                g.SetColor(SexyUtil.MakeColor(0xffffff));
                g.DrawString(text, dx + 699 - font.StringWidth(text) / 2, 526);
            }
        }

        private static LanPartyResultsDialog sResults;
        internal static void RemoveResults()
        {
            var result = sResults; sResults = null;
            if (result != null) App.KillDialog(DialogId.DIALOG_PARTY_RESULTS);
        }

        // ---- The Best Shot cam's replay ----

        /// <summary>Per slot: the messages of the shot in progress (SHOT and what follows it), and of their best round
        /// so far (the highest "+score"), with its round and score.</summary>
        private static readonly List<LanMessage>[] sShotRec = { new(), new(), new(), new() };
        private static readonly List<LanMessage>[] sBestShot = new List<LanMessage>[4];
        private static readonly int[] sBestShotRound = new int[4], sBestShotScore = { -1, -1, -1, -1 };

        private static Mirror sReplay;
        private static readonly Queue<LanMessage> sReplayQueue = new Queue<LanMessage>();
        private static MemoryImage sReplayImage;
        private static int sReplayRound, sReplayHold, sReplaySlot = -1;

        private static void ClearBestShots()
        {
            for (int i = 0; i < 4; i++) { sShotRec[i].Clear(); sBestShot[i] = null; sBestShotRound[i] = 0; sBestShotScore[i] = -1; }
            StopReplay();
        }

        /// <summary>A game message of slot's shot (theirs as it comes, this device's as it goes).</summary>
        private static void RecordShot(int slot, byte type, byte[] data)
        {
            if (slot < 0 || slot > 3) return;
            if (type == SHOT) sShotRec[slot].Clear();
            else if (sShotRec[slot].Count == 0) return;
            if (type == SHOT || type == CLICK || type == SPIN || type == ZEN || type == ZENDONE)
                sShotRec[slot].Add(new LanMessage { mType = type, mData = data });
        }

        /// <summary>The shot's score is in: it becomes the slot's best if no round scored more.</summary>
        private static void NoteShotScore(int slot, int roundScore)
        {
            if (sShotRec[slot].Count == 0) return;
            if (roundScore > sBestShotScore[slot])
            {
                sBestShotScore[slot] = roundScore; sBestShotRound[slot] = sRound;
                sBestShot[slot] = new List<LanMessage>(sShotRec[slot]);
            }
            sShotRec[slot].Clear();
        }

        /// <summary>Sends a game message and keeps it for this device's own Best Shot.</summary>
        private static void SendShotMessage(byte type, Action<BinaryWriter> write)
        {
            using var stream = new MemoryStream();
            using (var w = new BinaryWriter(stream, System.Text.Encoding.UTF8, true)) write(w);
            byte[] data = stream.ToArray();
            RecordShot(LocalSlot, type, data);
            Session.Send(type, w => w.Write(data));
        }

        private static void StartReplay()
        {
            StopReplay();
            int winner = -1;
            for (int i = 0; i < 4; i++) if (Occupied(i) && sRank[i] == 0 && sBestShot[i] != null) { winner = i; break; }
            if (winner < 0 || sInitial == null) return;
            sReplaySlot = winner; sReplayRound = sBestShotRound[winner];
            var m = new Mirror();
            Board.sMirrorCtor = true; SoundManager.sSuppressed = true;
            try { m.mBoard = new Board(App); }
            finally { Board.sMirrorCtor = false; SoundManager.sSuppressed = false; }
            RunMirror(m, () =>
            {
                m.mBoard.Reset();
                Restore(m.mBoard, sInitial);
                SetCharacter(m.mBoard, winner);
            });
            sReplay = m;
            RestartReplay();
        }

        private static void RestartReplay()
        {
            sReplayQueue.Clear();
            foreach (LanMessage message in sBestShot[sReplaySlot]) sReplayQueue.Enqueue(message);
            sReplay.mAtGate = false; sReplayHold = 0;
        }

        private static void StopReplay()
        {
            sReplay = null; sReplaySlot = -1; sReplayRound = 0; sReplayQueue.Clear();
        }

        private static void UpdateReplay()
        {
            Mirror m = sReplay;
            if (m == null) return;
            RunMirror(m, () =>
            {
                ProcessMirrorQueue(m, sReplayQueue, sBestShotRound[sReplaySlot]);
                if (MirrorSpinHolds(m)) return;
                // (At its turn gate the logic holds, as the players' mirrors' do; the board goes on, so the shot's
                // score captions, the pegs' removal and the Fever's rainbow play out: tester, 2026-12-26.)
                m.mBoard.UpdateMirror(false);
            });
            // The shot and its show over: hold it two seconds, then again from the start.
            if (m.mAtGate && (sReplayHold > 0 || ShotPresentationFinished(m.mBoard.mLogicMgr)) && ++sReplayHold > 200) RestartReplay();
        }

        /// <summary>The replay drawn into its image (the board's playfield, (80, 50) 640x480 of it).</summary>
        private static void RenderReplay(Graphics g)
        {
            Mirror m = sReplay;
            if (m == null || LanUi.Capturing) return;
            if (sReplayImage == null) { sReplayImage = new MemoryImage(); sReplayImage.Create(640, 480); }
            RenderMirrorInto(g, m, sReplayImage);
        }
    }
}
