using System;
using System.Collections.Generic;

namespace Sexy
{
    /// <summary>PeggleParty's listener (secondary vtable at +0xa0, 0x9ae0b0): the board's events shown on the player's
    /// pod (PegglePartyView). They come from whichever board raised them: this player's own, or the mirror simulating
    /// another player's, so every device sees every pod's effects as the shots play.</summary>
    public static partial class LanParty
    {
        /// <summary>Per pod: the green peg's master reveal clock (+0x134, -1 idle) and its rise fader (+0x120), the
        /// purple peg's overlay clock (+0x13c, -1 idle), the fever clock (+0x144, -1 idle), the pips' wave clock (+0x50)
        /// and per-pip glows (+0x58), the free-ball badge's clock and tier.</summary>
        private static readonly int[] sReveal = { -1, -1, -1, -1 }, sPurple = { -1, -1, -1, -1 }, sFever = { -1, -1, -1, -1 },
            sPipWave = new int[4], sBadge = { -1, -1, -1, -1 }, sBadgeTier = new int[4], sHitSeen = new int[4];
        private static readonly float[] sRevealRise = new float[4];
        private static readonly int[,] sPipGlow = new int[4, 25];
        /// <summary>The hit pegs' glow (each entry's +0xc, from 30 down) by their place in the list.</summary>
        private static readonly int[,] sHitGlow = new int[4, 40];
        /// <summary>The style markers (+0xe0 list): the style shot and its clock; type 0x19 stacks a count.</summary>
        private sealed class StyleMarker { public int mType, mClock, mCount = 1, mPulse, mPoints, mAfter, mFade; }
        private static readonly List<StyleMarker>[] sMarkers = { new(), new(), new(), new() };
        /// <summary>Per pod: each hit peg's points (the entry's +0x14), and in the round results each peg's fade clock
        /// (+0x8, up to 30, the peg gone at 30) and the points still to count before it fades (+0x18).</summary>
        private static readonly List<int>[] sHitPoints = { new(), new(), new(), new() };
        private static readonly int[,] sHitFade = new int[4, 40], sHitAfter = new int[4, 40];
        /// <summary>The results' fade-out is on for the pod (+0x148, 0x3d4ce8), the round points counted so far (+0x14c)
        /// and the style points (+0x150); the pegs the pod shows (frozen when the results begin).</summary>
        private static readonly bool[] sHitFading = new bool[4];
        private static readonly int[] sHitCounted = new int[4], sStyleCounted = new int[4];
        private static readonly byte[][] sFadeHits = new byte[4][];
        /// <summary>Sounds raised inside a mirror's run (whose sound is muted), played after it.</summary>
        private static readonly List<string> sPodSounds = new();

        private const int REVEAL_HOLD = 210, REVEAL_END = 0x119, PURPLE_LIFE = 300, BADGE_LIFE = 200;

        /// <summary>The pod a board's event belongs to, or -1 (not playing, a replay, or a board being set up).</summary>
        private static int PodSlot(LogicMgr logic)
        {
            if (!OnBoard || !Playing || !sInitialized || logic?.mBoard == null || sPhase != Phase.Playing) return -1;
            Board board = logic.mBoard;
            if (!board.IsMirror) return sApplying || sWaiting ? -1 : LocalSlot;
            if (sReplay != null && sReplay.mBoard == board) return -1;
            for (int i = 0; i < 4; i++) if (sMirrors[i] != null && sMirrors[i].mBoard == board) return i;
            return -1;
        }

        private static void PodSound(string name)
        {
            if (Board.sMirrorRunning) sPodSounds.Add(name); else ConsoleUISounds.Play(name);
        }

        /// <summary>vf85 (0x3d544c): a peg hit. Green (4) brings the master up beside its power (0x3cedb4's shake 20,
        /// 0x3ced0c's four green rings); purple (3) lays IMAGE_PARTY_BIGPURPLE over the view, three pink rings and
        /// forty sparks.</summary>
        public static void PodPegHit(LogicMgr logic, int type)
        {
            int slot = PodSlot(logic);
            if (slot < 0) return;
            if (sHitPoints[slot].Count < 40) sHitPoints[slot].Add(0);
            if (type == 4)
            {
                sReveal[slot] = 0;
                sShake[slot] = Math.Max(sShake[slot], 20);
                StartGlow(slot, 0x99ff7d, 4);
            }
            else if (type == 3)
            {
                sPurple[slot] = 0;
                StartGlow(slot, 0xf564ef, 3);
                PodSparks(slot);
            }
        }

        /// <summary>vf84: Extreme Fever. The view's rainbow and fever stars (+0x140, 0x3d4dfc) and the pips' wave (+0x50).</summary>
        public static void PodFever(LogicMgr logic)
        {
            int slot = PodSlot(logic);
            if (slot < 0) return;
            sFever[slot] = 0; sPipWave[slot] = 1;
        }

        /// <summary>vf90 (0x3da80c): a style shot's marker in the view's lower rows.</summary>
        public static void PodStyleShot(LogicMgr logic, int styleShot, int points)
        {
            int slot = PodSlot(logic);
            if (slot < 0) return;
            List<StyleMarker> list = sMarkers[slot];
            if (styleShot == 0x19)
                foreach (StyleMarker m in list)
                    if (m.mType == 0x19) { m.mCount++; m.mPoints += points; return; }
            if (list.Count < 34) list.Add(new StyleMarker { mType = styleShot, mPoints = points });
        }

        /// <summary>vf92: the shot crossed a free-ball tier. SOUND_SHOT_25K on every device, the badge in the view for
        /// 200 updates (0x3d3d24, effect 0xd at (70, 45)) and the pod shakes 40.</summary>
        public static void PodFreeBall(LogicMgr logic, int tier)
        {
            int slot = PodSlot(logic);
            if (slot < 0) return;
            sBadge[slot] = 0; sBadgeTier[slot] = Math.Clamp(tier, 0, 2);
            sShake[slot] = Math.Max(sShake[slot], 40);
            PodSound("25k_shot");
        }

        /// <summary>LogicMgr.IncShotScore: the points go to the newest hit peg's entry (+0x14).</summary>
        public static void PodShotPoints(LogicMgr logic, int points)
        {
            int slot = PodSlot(logic);
            if (slot < 0 || points <= 0) return;
            List<int> list = sHitPoints[slot];
            if (list.Count > 0) list[list.Count - 1] += points;
        }

        /// <summary>0x3cf9b4 -> 0x3d4ce8: the bar starts counting the round: from the last hit peg back, each one's
        /// threshold is the points of the pegs hit after it (+0x18); the markers' likewise from the last (+0x20).</summary>
        private static void BeginPodFade(int slot, byte[] hits)
        {
            sHitFading[slot] = true; sHitCounted[slot] = 0; sStyleCounted[slot] = 0;
            sFadeHits[slot] = hits;
            int count = Math.Min(hits?.Length ?? 0, 40), after = 0;
            List<int> points = sHitPoints[slot];
            for (int k = count - 1; k >= 0; k--)
            {
                sHitAfter[slot, k] = after; sHitFade[slot, k] = 0;
                after += k < points.Count ? points[k] : 0;
            }
            after = 0;
            List<StyleMarker> markers = sMarkers[slot];
            for (int k = markers.Count - 1; k >= 0; k--) { markers[k].mAfter = after; markers[k].mFade = 0; after += markers[k].mPoints; }
        }

        /// <summary>0x3cf85c -> 0x3d9278: the bar's counted points: the pegs' part (the round less its style points),
        /// then the style points.</summary>
        private static void PodFadeCount(int slot, int roundCounted, int stylePoints)
        {
            if (!sHitFading[slot]) return;
            int pegs = Math.Max(0, sRoundScores[slot] - stylePoints);
            sHitCounted[slot] = Math.Min(roundCounted, pegs);
            sStyleCounted[slot] = Math.Max(0, roundCounted - pegs);
        }

        /// <summary>0x3cf978 -> 0x3d7bb0: the lists empty.</summary>
        private static void EndPodFade(int slot)
        {
            sHitFading[slot] = false; sFadeHits[slot] = null; sMarkers[slot].Clear(); sHitPoints[slot].Clear();
        }

        /// <summary>vf81 -> 0x3d6794: a new turn clears the view's lists and effects. Port (user, 2026-12-28): a pod's
        /// Extreme Fever (its rainbow and stars) stays to the end of the game; only a new match (theKeepFever false)
        /// clears it.</summary>
        private static void ClearPodEvents(bool theKeepFever = false)
        {
            for (int i = 0; i < 4; i++)
            {
                sReveal[i] = sPurple[i] = sBadge[i] = -1;
                if (!theKeepFever) sFever[i] = -1;
                sPipWave[i] = sHitSeen[i] = 0; sRevealRise[i] = 0;
                for (int k = 0; k < 25; k++) sPipGlow[i, k] = 0;
                for (int k = 0; k < 40; k++) sHitGlow[i, k] = 0;
                sMarkers[i].Clear();
                sHitPoints[i].Clear(); sHitFading[i] = false; sFadeHits[i] = null;
            }
            sPodSounds.Clear();
        }

        private static void UpdatePodEvents(int slot)
        {
            if (slot == 0 && sPodSounds.Count > 0)
            {
                foreach (string name in sPodSounds) ConsoleUISounds.Play(name);
                sPodSounds.Clear();
            }
            if (sReveal[slot] >= 0 && ++sReveal[slot] > REVEAL_END) sReveal[slot] = -1;
            bool revealUp = sReveal[slot] >= 0 && sReveal[slot] < REVEAL_HOLD;
            sRevealRise[slot] = revealUp ? Math.Min(1, sRevealRise[slot] + 0.02f) : Math.Max(0, sRevealRise[slot] - 0.02f);
            if (sPurple[slot] >= 0 && ++sPurple[slot] > PURPLE_LIFE) sPurple[slot] = -1;
            if (sFever[slot] >= 0) sFever[slot]++;
            if (sBadge[slot] >= 0 && ++sBadge[slot] > BADGE_LIFE) sBadge[slot] = -1;
            // (0x3d68a8: a marker's pulse +0x14 runs a frame an update, two in the results; its fade (+0xc) from 30 once
            // the style points counted pass its threshold, the marker gone at 30.)
            List<StyleMarker> markers = sMarkers[slot];
            for (int k = markers.Count - 1; k >= 0; k--)
            {
                StyleMarker m = markers[k];
                m.mClock++;
                m.mPulse += sHitFading[slot] ? 2 : 1;
                if (sHitFading[slot] && m.mAfter < sStyleCounted[slot] && ++m.mFade >= 30) markers.RemoveAt(k);
            }
            if (sHitFading[slot])
            {
                byte[] shown = sFadeHits[slot];
                for (int k = 0; k < Math.Min(shown?.Length ?? 0, 40); k++)
                    if (sHitFade[slot, k] < 30 && sHitAfter[slot, k] < sHitCounted[slot]) sHitFade[slot, k]++;
            }
            // The pips' wave: a glow (20 updates) runs along the lit pips, again and again while the fever lasts.
            for (int k = 0; k < 25; k++) if (sPipGlow[slot, k] > 0) sPipGlow[slot, k]--;
            if (sPipWave[slot] > 0)
            {
                int head = sPipWave[slot]++ / 2 % 40;
                if (head < 25) sPipGlow[slot, head] = 20;
            }
            // New hit pegs come in glowing (30 down).
            byte[] hits = sPodHits[slot];
            int count = hits?.Length ?? 0;
            if (count < sHitSeen[slot]) sHitSeen[slot] = 0;
            for (int k = sHitSeen[slot]; k < Math.Min(count, 40); k++) sHitGlow[slot, k] = 30;
            sHitSeen[slot] = count;
            for (int k = 0; k < 40; k++) if (sHitGlow[slot, k] > 0) sHitGlow[slot, k]--;
        }

        /// <summary>The master's x in the view while the green peg's reveal runs (0x3d854c: 100 - cos(t/100 * pi/2) * 100,
        /// from the view's left to its power), or NaN.</summary>
        private static float RevealX(int slot)
        {
            int t = sReveal[slot];
            if (t < 0) return float.NaN;
            if (t >= 100) return 100;
            return 100 - (float)Math.Cos(t / 100.0 * Math.PI * 0.5) * 100;
        }

        /// <summary>The power icon's alpha during the reveal (255 to 200, out by 230), -1 when no reveal runs.</summary>
        private static int RevealIconAlpha(int slot)
        {
            int t = sReveal[slot];
            if (t < 0) return -1;
            if (t <= 200) return 255;
            return Math.Max(0, (230 - t) * 255 / 30);
        }

        /// <summary>Inside the view's clip, over the pegs (0x3d854c): the fever (behind the pegs), the style markers,
        /// the purple overlay and the free-ball badge.</summary>
        private static void DrawPodFever(Graphics g, int slot) => DrawPodFever(g, slot, sFever[slot]);

        /// <summary>Per pod, updates since its player readied on the Winner screen (-1 not).</summary>
        private static readonly int[] sReadyClock = { -1, -1, -1, -1 };

        /// <summary>
        /// The Winner screen: a player who's Ready gets the Xbox version's stamp in their pod (tester, 2026-12-26: its
        /// picture) over the Extreme Fever rainbow and stars; the stamp comes in as the PS3's READY effect does
        /// (0x1dd970: 2.15 down to 1.15 over 30, fading in), tilted.
        /// </summary>
        private static void DrawPodReady(Graphics g, int slot)
        {
            int t = sReadyClock[slot];
            if (t < 0) return;
            g.PushState();
            g.ClipRect(8, 52, 134, 104);
            // Over the master (still seen through it, tester's Xbox picture): the rainbow and stars at half alpha,
            // fading in with the stamp.
            int fade = Math.Min(255, t * 255 / 30);
            DrawPodFever(g, slot, t + 200, fade / 2);
            Image stamp = Art("ready");
            if (stamp != null)
            {
                // Duel's READY (CharacterDialog.DrawLanStamp): spins down from 2.15x to 1.15x over 30 updates, here
                // settling at the Xbox pods' tilt, sized for the pod.
                float scale = (t < 30 ? (30 - t) / 30f + 1.15f : 1.15f) * 0.75f;
                g.SetColorizeImages(true);
                g.SetColor(SexyUtil.MakeColor(0xffffff, 0xff));
                var tr = new Transform();
                tr.Scale(scale, scale);
                tr.RotateRad(0.5f + (t < 30 ? (30 - t) * 0.1f : 0));
                g.DrawImageTransform(stamp, tr, new TRect(0, 0, stamp.mWidth, stamp.mHeight), 8 + 67, 52 + 52);
            }
            g.PopState();
        }

        private static void DrawPodFever(Graphics g, int slot, int clock, int alpha = 0xff)
        {
            if (clock < 0) return;
            const float w = 134, h = 104, ox = 8, oy = 52;
            g.PushState();
            g.SetColorizeImages(true);
            g.SetColor(SexyUtil.MakeColor(0xffffff, alpha));
            g.SetDrawMode(Graphics.DrawMode.DRAWMODE_NORMAL);
            Image rainbow = Res.IMAGE_FEVERRAINBOW;
            if (rainbow != null)
            {
                // (In the PS3 view's 160x140, mapped onto ours: outer arc 0.65w wide and h tall about (w/2, h + 10),
                // inner radius 20.)
                float u = (clock / 2 % 50 + 0.5f) / 50, sx = w / 160, sy = h / 140;
                TriVertex V(double a, float rx, float ry, float v) =>
                    new TriVertex(ox + (80 + (float)Math.Cos(a) * rx) * sx, oy + (150 - (float)Math.Sin(a) * ry) * sy, u, v);
                for (int i = 0; i < 10; i++)
                {
                    double a0 = i * 0.2199115 + 0.4712389, a1 = i * 0.2199115 + 0.6911504;
                    TriVertex outer0 = V(a0, 104, 140, 0), inner0 = V(a0, 20, 20, 1), outer1 = V(a1, 104, 140, 0), inner1 = V(a1, 20, 20, 1);
                    g.DrawTriangleTex(rainbow, outer0, inner0, outer1);
                    g.DrawTriangleTex(rainbow, inner0, outer1, inner1);
                }
            }
            int[] xs = { 10, 130, 5, 15, 135, 125 }, ys = { 80, 80, 76, 84, 76, 84 };
            float[] speeds = { 0.01f, -0.01f, 0.01f, -0.01f, 0.01f, -0.01f };
            for (int i = 0; i < 6; i++)
            {
                Image star = (i % 3) switch { 1 => Res.IMAGE_FEVERSTAR_GREEN, 2 => Res.IMAGE_FEVERSTAR_BLUE, _ => Res.IMAGE_FEVERSTAR_RED };
                if (star == null) continue;
                var t = new Transform();
                t.Scale(0.4f, 0.4f);
                t.RotateRad(i * 50 + clock * speeds[i]);
                g.DrawImageTransform(star, t, new TRect(0, 0, star.mWidth, star.mHeight), ox + xs[i] * w / 160, oy + ys[i] * h / 140);
            }
            g.PopState();
        }

        /// <summary>The view's markers and the purple peg (0x3d854c): each style marker (0x3d7cb8), then over all of them
        /// their pulses (0x3d4544: IMAGE_PULSE_GOAL, the orange peg's flame, at half size); the hit pegs' pulses
        /// (0x3d4618: their own type's); then IMAGE_PARTY_BIGPURPLE at (45, 15) 50x50 for the purple peg, its pulse
        /// (IMAGE_PULSE_SCORE, reversed) at (70, 40) for its first 100 updates.</summary>
        private static void DrawPodEvents(Graphics g, int slot)
        {
            const int ox = 8, oy = 52;
            Image pegs = Art("ballpeg");
            List<StyleMarker> markers = sMarkers[slot];
            if (pegs != null && markers.Count > 0)
            {
                g.PushState();
                g.SetColorizeImages(true);
                int row = 0, column = 0;
                foreach (StyleMarker m in markers)
                {
                    int x = ((row & 1) == 0 ? 13 : 20) + column * 14, y = 75 + row * 14;
                    // (Its alpha: in over 30 (+0x8), out over the results' 30 (+0xc).)
                    int a = Math.Min(255, m.mClock * 255 / 30) * (30 - Math.Min(30, m.mFade)) / 30;
                    g.SetDrawMode(Graphics.DrawMode.DRAWMODE_NORMAL);
                    g.SetColor(SexyUtil.MakeColor(0xffffff, a));
                    if (m.mType == 0x19 && Res.IMAGE_BALL != null)
                    {
                        g.DrawImage(Res.IMAGE_BALL, new TRect(ox + x - 7, oy + y - 7, 14, 14), new TRect(0, 0, Res.IMAGE_BALL.mWidth, Res.IMAGE_BALL.mHeight));
                        g.SetFont(LanUi.F12);
                        g.DrawString(m.mCount.ToString(), ox + x + 7, oy + y + 7);
                    }
                    else
                    {
                        g.DrawImage(pegs, new TRect(ox + x - 7, oy + y - 7, 14, 14), new TRect(0, 80, 20, 20));
                        // (0x3d68a8: the lit star (+0x10) starts at 30 and only counts down once the marker's fade-in (+8)
                        // has reached 30: it's fully lit as it comes in, then dims to the plain star.)
                        int glow = Math.Clamp(60 - m.mClock, 0, 30);
                        if (glow > 0)
                        {
                            g.SetColor(SexyUtil.MakeColor(0xffffff, glow * 255 / 30 * a / 255));
                            g.DrawImage(pegs, new TRect(ox + x - 7, oy + y - 7, 14, 14), new TRect(0, 180, 20, 20));
                        }
                    }
                    if (++column >= ((row & 1) == 0 ? 9 : 8)) { column = 0; row++; }
                    if (row >= 3) break;
                }
                // The flames, over the markers.
                row = 0; column = 0;
                foreach (StyleMarker m in markers)
                {
                    int x = ((row & 1) == 0 ? 13 : 20) + column * 14, y = 75 + row * 14;
                    DrawPodPulse(g, 1, ox + x, oy + y, m.mPulse, false, true);
                    if (++column >= ((row & 1) == 0 ? 9 : 8)) { column = 0; row++; }
                    if (row >= 3) break;
                }
                g.PopState();
            }
            // The purple peg (+0x139): IMAGE_PARTY_BIGPURPLE at its own size, in over 50 updates; its pulse for 100.
            int t = sPurple[slot];
            if (t >= 0)
            {
                Image purple = Art("bigpurple");
                g.PushState();
                g.SetColorizeImages(true);
                if (purple != null)
                {
                    g.SetColor(SexyUtil.MakeColor(0xffffff, Math.Min(255, t * 255 / 50)));
                    g.DrawImage(purple, new TRect(ox + 45, oy + 15, 50, 50), new TRect(0, 0, purple.mWidth, purple.mHeight));
                }
                if (t < 100) DrawPodPulse(g, 2, ox + 70, oy + 40, t, true, false);
                g.PopState();
            }
        }

        /// <summary>0x3d42e0 / 0x3d46f4: a peg pulse (IMAGE_PULSE_NORMAL + theType, its anim's cel for theFrame, reversed
        /// if theReverse), additive, about (theX, theY), at half size if theHalf.</summary>
        private static void DrawPodPulse(Graphics g, int theType, int theX, int theY, int theFrame, bool theReverse, bool theHalf)
        {
            Image image = Res.GetImageById((ResourceId)((int)ResourceId.IMAGE_01_PULSE_NORMAL_ID + theType));
            if (image == null) return;
            int cel;
            if (image.mAnimInfo == null)
            {
                cel = theFrame / 2;
                if (cel >= image.mNumCols * image.mNumRows) return;
            }
            else
            {
                if (image.mAnimInfo.mTotalAnimTime < theFrame) return;
                cel = image.GetAnimCel(theFrame);
            }
            int cels = image.mNumCols * image.mNumRows;
            if (theReverse) cel = cels - cel - 1;
            if (cel < 0 || cel >= cels) return;
            int w = image.GetCelWidth(), h = image.GetCelHeight();
            g.PushState();
            g.SetColorizeImages(true);
            g.SetColor(SexyUtil.MakeColor(0xffffff, 255));
            g.SetDrawMode(Graphics.DrawMode.DRAWMODE_ADDITIVE);
            if (theHalf) g.DrawImage(image, new TRect(theX - w / 4, theY - h / 4, w / 2, h / 2), image.GetCelRect(cel));
            else g.DrawImage(image, new TRect(theX - w / 2, theY - h / 2, w, h), image.GetCelRect(cel));
            g.PopState();
        }

        /// <summary>The free-ball badge (0x1de92c, effect 0xd): IMAGE_INT_FBLIGHTUP at 2.4 and IMAGE_INT_FBPOINTS at 1.3
        /// about (70, 45), turning in over its first 30 updates, blinking every 15, the tier's IMAGE_INT_FBGLOW added.</summary>
        private static void DrawPodBadge(Graphics g, int slot)
        {
            int t = sBadge[slot];
            if (t < 0) return;
            Image lightUp = ConsoleRes.GetImage("IMAGE_INT_FBLIGHTUP"), points = ConsoleRes.GetImage("IMAGE_INT_FBPOINTS"),
                glow = ConsoleRes.GetImage("IMAGE_INT_FBGLOW");
            if (lightUp == null || points == null) return;
            int tier = sBadgeTier[slot];
            int alpha = t < 10 ? t * 255 / 10 : t > BADGE_LIFE - 20 ? Math.Max(0, (BADGE_LIFE - t) * 255 / 20) : 255;
            float angle = t < 30 ? (30 - t) * 0.1f : 0;
            int col = t / 15 % 2;
            const float cx = 8 + 70, cy = 52 + 45;
            g.PushState();
            g.SetColorizeImages(true);
            g.SetColor(SexyUtil.MakeColor(0xffffff, alpha));
            var tl = new Transform(); tl.Scale(2.4f, 2.4f); tl.RotateRad(angle);
            g.DrawImageTransform(lightUp, tl, lightUp.GetCelRect(tier), cx, cy);
            var tp = new Transform(); tp.Scale(1.3f, 1.3f); tp.RotateRad(angle);
            g.DrawImageTransform(points, tp, points.GetCelRect(col, tier), cx, cy);
            if (glow != null)
            {
                int color = tier == 0 ? 0x88ff88 : tier == 1 ? 0xff44ff : 0xffff44;
                int glowAlpha = col != 0 ? alpha * 254 / 255 : alpha * 128 / 255;
                g.SetDrawMode(Graphics.DrawMode.DRAWMODE_ADDITIVE);
                g.SetColor(SexyUtil.MakeColor(color, glowAlpha));
                var tg = new Transform(); tg.Scale(1.3f, 1.3f); tg.RotateRad(angle);
                g.DrawImageTransform(glow, tg, new TRect(0, 0, glow.mWidth, glow.mHeight), cx, cy);
                // (PopState doesn't put the device's blend back: left additive, the next offscreen draw, the
                // board viewer's mirror, would add onto its black and wash every peg out.)
                g.SetDrawMode(Graphics.DrawMode.DRAWMODE_NORMAL);
            }
            g.PopState();
        }

        /// <summary>The pips' wave glow (0x3d4940: additive, grey 0xaa scaled by the pip's glow / 20).</summary>
        private static void DrawPipGlow(Graphics g, Image pips, int slot, int pip, int x, int y)
        {
            int v = sPipGlow[slot, pip];
            if (v <= 0) return;
            int c = v * 0xaa / 20;
            g.PushState();
            g.SetColorizeImages(true);
            g.SetDrawMode(Graphics.DrawMode.DRAWMODE_ADDITIVE);
            g.SetColor(SexyUtil.MakeColor(c, c, c, 255));
            g.DrawImage(pips, x, y, new TRect(0, 0, 6, 16));
            g.PopState();
        }

        /// <summary>A hit peg's glow (its sheet cel 100 down, alpha glow / 30, additive).</summary>
        private static void DrawHitGlow(Graphics g, Image pegs, int slot, int index, int cel, TRect dest)
        {
            if (index >= 40) return;
            int v = sHitGlow[slot, index];
            if (v <= 0) return;
            g.PushState();
            g.SetColorizeImages(true);
            g.SetDrawMode(Graphics.DrawMode.DRAWMODE_ADDITIVE);
            g.SetColor(SexyUtil.MakeColor(0xffffff, v * 255 / 30));
            g.DrawImage(pegs, dest, new TRect(0, 100 + cel * 20, 20, 20));
            g.PopState();
        }

        /// <summary>0x3b78ac's verbs by master (the PS3 order: Bjorn, Jimmy, Kat Tut, Splork, Claude, Renfield, Tula,
        /// Warren, Cinderbottom, Master Hu; Marina's falls to the default "Aiming").</summary>
        private static readonly string[] AIM_VERBS =
            { "Pointing", "Plotting", "Attempting", "Calculating", "Casting", "Planning", "Designing", "Directing", "Targeting", "Sighting" };

        /// <summary>The PS3 cases by our picks (Bjorn 0, Jimmy 1, Kat Tut 2, Splork 3, Claude 4, Renfield 5, Tula 6,
        /// Warren 7, Cinderbottom 8, Master Hu 9): the same order.</summary>
        private static string AimVerb(int pick) => pick >= 0 && pick < AIM_VERBS.Length ? AIM_VERBS[pick] : "Aiming";

        /// <summary>0x3b78ac: the pod's status line while its player aims (their board, or their mirror, in
        /// STATE_AIMING and their shot not yet in), centred in (0, 74, 150, 16) in OVERLOAD12OUTLINE.</summary>
        /// <summary>The pod's player is aiming (their own board, or their mirror, in STATE_AIMING).</summary>
        private static bool PodAiming(int slot)
        {
            if (sPhase != Phase.Playing || !sInitialized || sReported[slot]) return false;
            LogicMgr logic = slot == LocalSlot ? (sWaiting ? null : App.mBoard?.mLogicMgr) : sMirrors[slot]?.mBoard?.mLogicMgr;
            return logic != null && logic.mState == LogicMgr.STATE_AIMING;
        }

        private static void DrawPodStatus(Graphics g, int slot)
        {
            if (!PodAiming(slot)) return;
            string text = SexyAppBase.Loc(AimVerb(sPicks[slot]));
            Font font = LanUi.F12;
            g.SetFont(font);
            g.SetColor(SexyUtil.MakeColor(0xffffff));
            int w = font.StringWidth(text);
            g.DrawString(text, (150 - w) / 2, 66 + (16 + font.GetAscent()) / 2 - 1);
        }
    }
}
