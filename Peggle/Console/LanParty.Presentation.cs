using System;
using System.Collections.Generic;

namespace Sexy
{
    public static partial class LanParty
    {
        private static Image Art(string name) => ConsoleRes.GetImageByPath("images/party/" + name);
        internal static void Center(Graphics g, Font font, string text, int x, int y, int width)
        {
            g.SetFont(font);
            int w = font.StringWidth(text);
            LanDraw.PushScale(g, w > width ? width / (float)w : 1, 1, x, y);
            g.DrawString(text, x - w / 2, y); Graphics.PopTransform();
        }

        // ---- PeggleParty camera (update 0x3bf464, draw 0x3b23f4) ----

        /// <summary>The backdrop's scroll (+0x2f74), its speed (+0x2f78) and target (+0x2f70: 0, or 668 for the round
        /// results' lounge). Each update: speed = (speed + (target - pos) * 0.01) * 0.9.</summary>
        private static float sCamY, sCamVel, sCamTarget;

        /// <summary>The board's fader (+0x2e4c, 0.02 a frame): the board slides out right by (1 - fade) * 1000.</summary>
        private static float sBoardFade = 1;

        /// <summary>The PS3 draws bg at (-208, -pos - 34) and the lounge 634 under it (both 1186x668), over the whole
        /// screen; here stretched to the window, the scroll in the same 668-high units.</summary>
        public static void DrawBackdrop(Graphics g, Board board)
        {
            if (!OnBoard) return;
            var wide = g.Create(); wide.ClearClipRect(); wide.Translate(-board.mX, -board.mY);
            TRect window = ConsoleAspect.GetWindowRect();
            wide.SetColorizeImages(false);
            // Zoom-and-crop (cover) the 1186x668 art about the window's centre instead of stretching it.
            float unit = Math.Max(window.mWidth / 1186f, window.mHeight / 668f);
            int w = (int)Math.Ceiling(1186 * unit), h = (int)Math.Ceiling(668 * unit);
            int x0 = window.mX + (window.mWidth - w) / 2, y0 = window.mY + (window.mHeight - h) / 2;
            int scroll = (int)(sCamY * unit);
            Image bg = Art("bg"), lounge = Art("lounge");
            if (bg != null && sCamY < 668)
                wide.DrawImage(bg, new TRect(x0, y0 - scroll, w, h), new TRect(0, 0, bg.mWidth, bg.mHeight));
            if (lounge != null && sCamY > 0)
                wide.DrawImage(lounge, new TRect(x0, y0 - scroll + (int)(634 * unit), w, h + (int)(34 * unit)),
                    new TRect(0, 0, lounge.mWidth, lounge.mHeight));
        }

        /// <summary>How far right the board is pushed (PeggleParty draw: (1 - fade) * 1000 past its +70 place). Port
        /// (Console, user, 2026-12-28): far enough to leave the window, however wide (an ultrawide one shows past the
        /// PS3's 1000), and BoardHidden once it is all the way out, so a window made larger later doesn't show it.</summary>
        public static int BoardSlide
        {
            get
            {
                if (!OnBoard || sBoardFade >= 1) return 0;
                int reach = 1000;
#if PEGGLE_CONSOLE
                TRect window = ConsoleAspect.GetWindowRect();
                int boardX = App.mBoard != null ? App.mBoard.mX : Constants.CONSOLE_PC_ORIGIN_X;
                // (Past the window's right edge, with room for what the board draws left of itself.)
                reach = Math.Max(reach, window.mX + window.mWidth - boardX + 100);
#endif
                return (int)((1 - sBoardFade) * reach);
            }
        }

        /// <summary>The board has slid all the way out (the lounge, the Winner screen): not drawn.</summary>
        public static bool BoardHidden => OnBoard && sBoardFade <= 0;

        /// <summary>
        /// UI state 8, the Fever Lounge (0x3b6100, from 0x3b62b4 once this device's board has cleared its last orange
        /// peg): the board fader (+0x2e4c) goes out and the camera (0x3ae934) to the lounge, where this player waits
        /// out the remaining rounds. A round's results (state 6/9) leave the board and camera where they are.
        /// </summary>
        private static bool InLounge => sFinished[LocalSlot] && (sPhase == Phase.Playing || sPhase == Phase.Results);

        private static void UpdateCamera()
        {
            sCamTarget = InLounge ? 668 : 0;
            sCamVel = (sCamVel + (sCamTarget - sCamY) * 0.01f) * 0.9f;
            sCamY += sCamVel;
            if (Math.Abs(sCamTarget - sCamY) < 0.5f && Math.Abs(sCamVel) < 0.05f) { sCamY = sCamTarget; sCamVel = 0; }
            // State 10 (the Winner screen, 0x3b5fa0) also turns the board fader off: the board slides out and the
            // backdrop (still blurred by +0x2e2c) shows under the Best Shot cam; the camera stays where it is.
            bool boardOn = !InLounge && !sWinnerScreen;
            sBoardFade = boardOn ? Math.Min(1, sBoardFade + 0.02f) : Math.Max(0, sBoardFade - 0.02f);
        }
        private static void ResetCamera() { sCamY = sCamVel = sCamTarget = 0; sBoardFade = 1; }

        // ---- PegglePartyView's master (CharacterAnim +0xfc) ----

        /// <summary>Per pod: the master's rise (+0x110/+0x120 faders, 0.02 a frame) and mood (CharacterAnim +0x4c:
        /// 0 normal, 1 sad; set by 0x3d3440 / 0x3d3468 when the ribbons are handed out).</summary>
        private static readonly float[] sPodRise = new float[4];
        /// <summary>The master's background in the view (0..1): black while the player picks, fading in as the picked
        /// master rises (tester, 2026-12-26).</summary>
        private static readonly float[] sPodBackFade = new float[4];
        private static readonly bool[] sPodSad = new bool[4];

        /// <summary>One frame of a pod master's strip (CharacterAnim, as the in-game portrait): the frame in its strip,
        /// the eye area cut out by its mask (drawn over the pupils), mask2 bounding the pupils, the eye positions.</summary>
        private sealed class PodFrame
        {
            public TRect mFrame, mCutSrc, mMask2Rect;
            public TPoint mCutPos, mMask2Pos;
            public ImageLibImage mMask2;
            public SexyVector2 mEye1, mEye2;
        }

        /// <summary>A master's normal or SadImage strip (characters.cfg: the same frames and eye positions).</summary>
        private sealed class PodStrip
        {
            public Image mBody, mCut, mEye1Image, mEye2Image;
            public PodFrame[] mFrames;
            public int mTweenSpeed, mTurnLine;
            /// <summary>CharacterAnim draw 0x1754b0: the frame at (Pos - 400 - w/2, Pos - 75 - h/2) from the anim's origin.</summary>
            public int mOffX, mOffY;
        }

        /// <summary>Per pod, the CharacterAnim state (0x176538 / vf2 0x176ab0): the frame, the look target (a random
        /// point in the view every 100-115 updates, 0x3d6f.. update), the pupils converging on it, the tween wait.</summary>
        private sealed class PodAnim
        {
            public int mFrame = -1, mTween, mLookClock, mPick = -1;
            public bool mTurnedLeft, mPower;
            /// <summary>The green peg's reveal: the anim's x in the view, NaN when none runs.</summary>
            public float mRevealX = float.NaN;
            public SexyVector2 mLook, mEye1, mEye2, mCur1, mCur2;
        }

        private static readonly PodAnim[] sPodAnims = { new(), new(), new(), new() };
        private static readonly Random sPodRandom = new Random();

        private static readonly string[] MASTER_ART =
            { "horney", "hamster", "kattut", "alien", "lobster", "jack", "flower", "bunny", "dragon", "owl", "eel" };
        private static readonly Dictionary<string, PodStrip> sMasterArt = new();
#if PEGGLE_CONSOLE
        private static CharacterMgr PodCharacters => App.mCharacterMgr;
#else
        // (Off Console the board's masters are the edition's own art; the pods draw the console's PC-sized ones.)
        private static CharacterMgr sPodCharacters;
        private static CharacterMgr PodCharacters => sPodCharacters ??= CharacterMgr.LoadConsoleArt();
#endif
        private static int MasterFrames(int pick) => pick == 8 ? 4 : 3;

        private static PodStrip MasterArt(int pick, bool sad)
        {
            if (pick < 0 || pick >= MASTER_ART.Length) return null;
            string dir = "characters/" + ConsoleRes.Resolution + "/";
            string name = MASTER_ART[pick];
            string path = dir + name + (sad ? "_sad" : "");
            if (sMasterArt.TryGetValue(path, out PodStrip art)) return art;
            sMasterArt[path] = null;
            Image body = GlobalStaticVars.gSexyAppBase.GetImage(path, true);
            ImageLibImage bits = ImageLib.GetImage(path, true);
            if (body == null || bits == null) return null;
            ImageLibImage mask = null, mask2 = null;
            if (sad)
            {
                mask = ImageLib.GetImage(dir + name + "_sadmask", true) ?? ImageLib.GetImage(dir + name + "sadmask", true);
                mask2 = ImageLib.GetImage(dir + name + "_sadmask2", true);
            }
            mask ??= ImageLib.GetImage(dir + name + "mask", true);
            mask2 ??= ImageLib.GetImage(dir + name + "mask2", true);
            if (mask != null && (mask.mWidth != bits.mWidth || mask.mHeight != bits.mHeight)) mask = null;
            if (mask2 != null && (mask2.mWidth != bits.mWidth || mask2.mHeight != bits.mHeight)) mask2 = null;
            int count = MasterFrames(pick), frameH = body.mHeight / count;
            art = new PodStrip { mBody = body, mFrames = new PodFrame[count], mTweenSpeed = 6, mTurnLine = 50 };
            CharacterMgr characters = PodCharacters;
            CharacterInfo info = characters != null && pick < characters.mCharacters.Count ? characters.mCharacters[pick] : null;
            if (info != null)
            {
                art.mEye1Image = info.mEyeImage; art.mEye2Image = info.mEyeImage2;
                art.mTweenSpeed = info.mTweenSpeed; art.mTurnLine = info.mTurnLine;
                int charOffY = info.mImages.Count > 0 ? info.mImages[0].mCharOffY : 0;
                art.mOffX = (int)info.mPosX - 400 - body.mWidth / 2;
                art.mOffY = (int)info.mPosY - 75 - frameH / 2 + charOffY;
            }
            else
            {
                art.mOffX = -body.mWidth / 2; art.mOffY = -5 - frameH / 2;
            }
            // The cut-outs packed one under another, as LoadCharacterImage does.
            var borders = new TRect[count];
            int packW = 0, packH = 0;
            for (int i = 0; i < count; i++)
            {
                var frame = new PodFrame { mFrame = new TRect(0, i * frameH, body.mWidth, frameH), mEye1 = new SexyVector2(-1, -1), mEye2 = new SexyVector2(-1, -1) };
                if (info != null && i < info.mImages.Count) { frame.mEye1 = info.mImages[i].mEye1; frame.mEye2 = info.mImages[i].mEye2; }
                if (mask != null)
                {
                    borders[i] = CharacterMgr.FindAlphaBorder(mask, frame.mFrame);
                    packW = Math.Max(packW, borders[i].mWidth); packH = Math.Max(packH, borders[i].mHeight);
                }
                if (mask2 != null)
                {
                    TRect b2 = CharacterMgr.FindAlphaBorder(mask2, frame.mFrame);
                    if (b2.mWidth > 0 && b2.mHeight > 0)
                    {
                        frame.mMask2 = mask2;
                        frame.mMask2Rect = b2;
                        frame.mMask2Pos = new TPoint(b2.mX, b2.mY - frame.mFrame.mY);
                    }
                }
                art.mFrames[i] = frame;
            }
            if (mask != null && packW > 0 && packH > 0)
            {
                var pack = new ImageLibImage(packW, count * packH);
                for (int i = 0; i < count; i++)
                {
                    TRect b = borders[i];
                    if (b.mWidth < 1 || b.mHeight < 1) continue;
                    CharacterMgr.CutoutImageRectFromAlpha(bits, mask, b, pack, b.mX, b.mY, 0, i * packH);
                    art.mFrames[i].mCutSrc = new TRect(0, i * packH, b.mWidth, b.mHeight);
                    art.mFrames[i].mCutPos = new TPoint(b.mX, b.mY - art.mFrames[i].mFrame.mY);
                }
                art.mCut = pack.CreateImage();
            }
            sMasterArt[path] = art;
            return art;
        }

        /// <summary>The pod's CharacterAnim update: a new random look point every 100-115 updates (the power's icon
        /// while one is up), the pupils walking towards it inside mask2, the frame turning a step at a time.</summary>
        private static void UpdatePodAnim(int slot, PodStrip art)
        {
            PodAnim anim = sPodAnims[slot];
            if (art == null) return;
            int count = art.mFrames.Length;
            if (anim.mPick != sPicks[slot] || anim.mFrame < 0 || anim.mFrame >= count)
            {
                anim.mPick = sPicks[slot]; anim.mFrame = count / 2; anim.mTween = 0; anim.mLookClock = 0;
                anim.mLook = new SexyVector2(67, 53);
            }
            anim.mPower = sPodPowerCount[slot] > 0 || sReveal[slot] >= 0;
            anim.mRevealX = RevealX(slot);
            SexyVector2 origin = AnimOrigin(anim);
            // (0x3d6f.. update: the power's icon is looked at while it's up; otherwise a random point (x 0..99,
            // y -100..99 from the anim's origin) every 100-115 updates.)
            if (anim.mPower) anim.mLook = new SexyVector2(100, 50);
            else if (++anim.mLookClock > 100)
            {
                // (Its own generator: the game's (gCommonMTRand) belongs to the board's shots.)
                anim.mLook = origin + new SexyVector2(sPodRandom.Next(100), sPodRandom.Next(200) - 100);
                anim.mLookClock = -sPodRandom.Next(16);
            }
            if (anim.mTween > 0) anim.mTween--;
            StepPodAnim(anim, art, false);
        }

        /// <summary>CharacterAnim 0x176538 over the pod's own state (CharacterMgr.CalcEyePos's rules).</summary>
        private static void StepPodAnim(PodAnim anim, PodStrip art, bool snap)
        {
            int count = art.mFrames.Length;
            PodFrame frame = art.mFrames[anim.mFrame];
            SexyVector2 pos = PortraitPos(art, anim);
            SexyVector2 center = new SexyVector2((frame.mEye1.x + frame.mEye2.x) / 2, (frame.mEye1.y + frame.mEye2.y) / 2);
            if (frame.mMask2 != null)
            {
                if (frame.mEye1.x >= 0 && art.mEye1Image != null)
                    anim.mEye1 = CharacterMgr.FindEyePos(frame.mMask2, art.mEye1Image, frame.mEye1, center, pos, anim.mLook, anim.mEye1,
                        false, frame.mMask2Rect, frame.mMask2Pos, 0);
                if (frame.mEye2.x >= 0 && art.mEye2Image != null)
                    anim.mEye2 = CharacterMgr.FindEyePos(frame.mMask2, art.mEye2Image, frame.mEye2, center, pos, anim.mLook, anim.mEye2,
                        false, frame.mMask2Rect, frame.mMask2Pos, 0);
            }
            else
            {
                anim.mEye1 = pos + frame.mEye1; anim.mEye2 = pos + frame.mEye2;
            }
            if (snap)
            {
                anim.mTween = count < 3 || anim.mFrame == 0 || anim.mFrame == count - 1 ? 20 : art.mTweenSpeed;
                anim.mCur1 = anim.mEye1; anim.mCur2 = anim.mEye2;
            }
            else
            {
                CharacterMgr.ConvergeVectors(ref anim.mCur1, anim.mEye1);
                CharacterMgr.ConvergeVectors(ref anim.mCur2, anim.mEye2);
            }
            if (count < 2 || anim.mTween != 0 || snap) return;
            int turnLine = (int)(pos.x + frame.mFrame.mWidth / 2) + (anim.mTurnedLeft ? art.mTurnLine : -art.mTurnLine);
            int next = anim.mFrame;
            if (turnLine <= anim.mLook.x) { if (next < count - 1) next++; }
            else if (next > 0) next--;
            if (next == anim.mFrame) return;
            anim.mTurnedLeft = anim.mLook.x < turnLine;
            anim.mFrame = next;
            StepPodAnim(anim, art, true);
        }

        /// <summary>0x3d854c: the anim's origin in the view, risen: x = w/2 + 5 (30 while a power is up), y = h - 128 + 70.</summary>
        private static SexyVector2 AnimOrigin(PodAnim anim) =>
            new SexyVector2(!float.IsNaN(anim.mRevealX) ? 125 - anim.mRevealX : anim.mPower ? 30 : 72, 106 - 128 + 70);

        /// <summary>The master's rise: waiting / results (+0x110) or the green peg's reveal (+0x120), the higher.</summary>
        private static float PodRise(int slot) => Math.Max(sPodRise[slot], sRevealRise[slot]);

        /// <summary>The master's frame in the view when fully risen.</summary>
        private static SexyVector2 PortraitPos(PodStrip art, PodAnim anim) => AnimOrigin(anim) + new SexyVector2(art.mOffX, art.mOffY);

        private static void DrawPortrait(Graphics g, PodStrip art, PodAnim anim, int x, int y)
        {
            int index = Math.Clamp(anim.mFrame, 0, art.mFrames.Length - 1);
            PodFrame frame = art.mFrames[index];
            g.DrawImage(art.mBody, x, y, frame.mFrame);
            if (art.mCut == null) return;
            SexyVector2 pos = PortraitPos(art, anim);
            float dx = x - pos.x, dy = y - pos.y;
            if (art.mEye1Image != null && frame.mEye1.x >= 0)
                g.DrawImageF(art.mEye1Image, anim.mCur1.x + dx - art.mEye1Image.mWidth / 2.0f, anim.mCur1.y + dy - art.mEye1Image.mHeight / 2.0f);
            if (art.mEye2Image != null && frame.mEye2.x >= 0)
                g.DrawImageF(art.mEye2Image, anim.mCur2.x + dx - art.mEye2Image.mWidth / 2.0f, anim.mCur2.y + dy - art.mEye2Image.mHeight / 2.0f);
            g.DrawImage(art.mCut, x + frame.mCutPos.mX, y + frame.mCutPos.mY, frame.mCutSrc);
        }

        /// <summary>The master rises while the pod's player waits for the others, and in the round results
        /// (0x3d68a8: the fader turns on while the player has no shot; 0x3cf978 turns it on for the results).</summary>
        // ---- The pod's power flashes (PeggleParty vf85 0x3b14d4 -> 0x3d544c, 0x3ced0c, 0x3cedb4) ----

        /// <summary>Per pod: the glow rings' clocks (IMAGE_PARTY_SIDEBAR_GLOW, three at once, -1 idle), their colour,
        /// the rings still to come and the wait to the next (25 updates), the shake's updates left, its offset and the
        /// power count last seen (a power coming up or running out sets them off).</summary>
        private static readonly int[,] sGlowClock = new int[4, 3];
        private static readonly int[] sGlowColor = new int[4], sGlowLeft = new int[4], sGlowWait = new int[4],
            sGlowNext = new int[4], sShake = new int[4], sShakeX = new int[4], sShakeY = new int[4];
        private const int GLOW_LIFE = 50;

        private static void ResetPodFlashes()
        {
            ClearPodEvents();
            for (int i = 0; i < 4; i++)
            {
                for (int k = 0; k < 3; k++) sGlowClock[i, k] = -1;
                sGlowLeft[i] = sGlowWait[i] = sShake[i] = sShakeX[i] = sShakeY[i] = 0;
            }
        }

        /// <summary>0x3ced0c: a ring now and theCount - 1 more, 25 updates apart.</summary>
        private static void StartGlow(int slot, int color, int count)
        {
            sGlowColor[slot] = color;
            sGlowNext[slot] = (sGlowNext[slot] + 1) % 3;
            sGlowClock[slot, sGlowNext[slot]] = 0;
            sGlowLeft[slot] = Math.Max(0, count - 1); sGlowWait[slot] = 25;
        }

        private static void UpdatePodFlashes(int slot)
        {
            // (The rings and the shake are set off by the board's peg hits: LanParty.PodEvents.cs.)
            for (int k = 0; k < 3; k++)
                if (sGlowClock[slot, k] >= 0 && ++sGlowClock[slot, k] > GLOW_LIFE) sGlowClock[slot, k] = -1;
            if (sGlowLeft[slot] > 0 && --sGlowWait[slot] <= 0)
            {
                sGlowLeft[slot]--; sGlowWait[slot] = 25;
                sGlowNext[slot] = (sGlowNext[slot] + 1) % 3;
                sGlowClock[slot, sGlowNext[slot]] = 0;
            }
            // (vf10 0x3d0... : +-2 a frame while the shake lasts.)
            if (sShake[slot] > 0) { sShake[slot]--; sShakeX[slot] = sPodRandom.Next(5) - 2; sShakeY[slot] = sPodRandom.Next(5) - 2; }
            else sShakeX[slot] = sShakeY[slot] = 0;
        }

        /// <summary>0x3d1df4's first pass: each ring grows from the shell out (190 + 60t wide, about the shell's middle
        /// (75, 87)), fading as it goes, additive and drawn twice.</summary>
        private static void DrawPodGlow(Graphics g, int slot)
        {
            Image glow = Art("party_bar_glow");
            if (glow == null) return;
            int c = sGlowColor[slot];
            for (int k = 0; k < 3; k++)
            {
                int t = sGlowClock[slot, k];
                if (t < 0) continue;
                float f = t / (float)GLOW_LIFE;
                float grow = (float)Math.Sqrt(f) * 60 + 4;
                int a = (int)((1 - f) * 255);
                int w = (int)(190 + grow), h = (int)(170 + grow);
                g.PushState();
                g.SetColorizeImages(true);
                g.SetDrawMode(Graphics.DrawMode.DRAWMODE_ADDITIVE);
                g.SetColor(SexyUtil.MakeColor(c, a));
                var rect = new TRect(75 - w / 2, 87 - h / 2, w, h);
                g.DrawImage(glow, rect, new TRect(0, 0, glow.mWidth, glow.mHeight));
                g.DrawImage(glow, rect, new TRect(0, 0, glow.mWidth, glow.mHeight));
                g.PopState();
            }
        }

        /// <summary>The power's sparks (0x3d544c's forty), from the view's power icon, in the screen.</summary>
        private static void PodSparks(int slot)
        {
            int row = PodRow(slot);
            if (row < 0) return;
            float cx = PodX + (8 + 100) * PodScale, cy = PodY(row) + (52 + 50) * PodScale;
            for (int i = 0; i < 40; i++)
            {
                float angle = (float)(sPodRandom.NextDouble() * Math.PI * 2);
                float speed = 1.5f + (float)sPodRandom.NextDouble() * 3;
                AddSpark(cx, cy, (float)Math.Cos(angle) * speed, (float)Math.Sin(angle) * speed - 1.5f,
                    sPodRandom.Next(30) + 40, sPodRandom.Next(12) + 10, 0x99ff7d);
            }
        }

        /// <summary>Per pod, the focus glow's fader (+0xa8) and the pods' clock (+0xa0).</summary>
        private static readonly float[] sPodFocus = new float[4];
        private static int sPodFocusClock;

        /// <summary>0x3d1df4 for the focused pod (+0x59): IMAGE_PARTY_SIDEBAR_GLOW over the shell, additive, in 0x60affe
        /// at (sin(t * 0.1) * 0.2 + 0.8) * fader. Port: the pad's focus is the viewer's target, shown while the pad's in use.</summary>
        private static void DrawPodFocus(Graphics g, int slot)
        {
            float f = sPodFocus[slot];
            Image glow = Art("party_bar_glow");
            if (f <= 0 || glow == null) return;
            int a = Math.Clamp((int)(f * ((float)Math.Sin(sPodFocusClock * 0.1f) * 0.2f + 0.8f) * 255), 0, 255);
            g.PushState();
            g.SetColorizeImages(true);
            g.SetDrawMode(Graphics.DrawMode.DRAWMODE_ADDITIVE);
            g.SetColor(SexyUtil.MakeColor(0x60affe, a));
            g.DrawImage(glow, new TRect(-20, 2, 190, 170), new TRect(0, 0, glow.mWidth, glow.mHeight));
            g.PopState();
        }

        private static void UpdatePods()
        {
            for (int i = 0; i < 4; i++)
            {
                bool ready = sPhase == Phase.Results && sFinal && sWinnerScreen && sContinued[i] && Occupied(i);
                sReadyClock[i] = ready ? sReadyClock[i] + 1 : -1;
            }
            sLeaderPulse++;
            sPodFocusClock++;
            bool padFocus = sPhase == Phase.Playing && InputText.Current == InputText.Mode.Pad;
            for (int slot = 0; slot < 4; slot++)
            {
                bool focused = padFocus && slot == sViewTarget && slot != LocalSlot;
                sPodFocus[slot] = focused ? Math.Min(1, sPodFocus[slot] + 0.1f) : Math.Max(0, sPodFocus[slot] - 0.1f);
            }
            for (int slot = 0; slot < 4; slot++)
            {
                UpdatePodFlashes(slot);
                UpdatePodEvents(slot);
                // (0x3d5408 raises the master as the round starts, vf85 0x3d544c drops it at the shot's first hit and
                // 0x3d3490 brings it back when the shot's done: it's up under the status line while they aim.)
                bool up = sPhase == Phase.Results || sPhase == Phase.Playing && (sReported[slot] || PodAiming(slot)) ||
                    sPhase == Phase.Characters && sPicks[slot] >= 0;
                sPodRise[slot] = up ? Math.Min(1, sPodRise[slot] + 0.02f) : Math.Max(0, sPodRise[slot] - 0.02f);
                // (At the rise's pace; once in, it stays for the match.)
                sPodBackFade[slot] = sPicks[slot] < 0 ? 0 : Math.Min(1, sPodBackFade[slot] + 0.02f);
                if (sPhase != Phase.Results) sPodSad[slot] = false;
                if (PodRise(slot) > 0) UpdatePodAnim(slot, MasterArt(sPicks[slot], sPodSad[slot]));
                UpdatePodName(slot);
            }
        }

        /// <summary>Per pod, the name's ticker (0x3d1df4: a name wider than 130 slides 0.2 a frame each way, holding
        /// 50 at the start and 25 past its end).</summary>
        private static readonly float[] sNameScroll = new float[4], sNameSpeed = { -0.2f, -0.2f, -0.2f, -0.2f };

        private static void UpdatePodName(int slot)
        {
            int over = LanUi.F16.StringWidth(GetName(slot)) - 130;
            if (over < 1) { sNameScroll[slot] = 0; return; }
            float value = sNameScroll[slot] + sNameSpeed[slot];
            sNameScroll[slot] = value;
            if (value < -25 - over) sNameSpeed[slot] = 0.2f;
            else if (value > 50) sNameSpeed[slot] = -0.2f;
        }

        /// <summary>The name, left-aligned at x 7, baseline 44, in (7, 22, 130, 32) (0x3d1df4).</summary>
        private static void DrawPodName(Graphics g, int slot)
        {
            Font font = LanUi.F16;
            string name = GetName(slot);
            int over = font.StringWidth(name) - 130;
            int x = over < 1 ? 0 : Math.Max(-over - 5, Math.Min(0, (int)sNameScroll[slot]));
            g.PushState();
            g.ClipRect(7, 22, 130, 32);
            // (0x3d1df4 via 0x2a1688: the name green, 0x54b529, in a dark green outline, 0x303a0d.)
            LanDraw.DrawGradientString(g, font, name, 7 + x, 44, 0x303a0d, 0x54b529, 0xff);
            g.PopState();
        }

        /// <summary>PegglePartySideView draw 0x3d1df4: 0.9 scale, 190x170 shell at (-20,2),
        /// name in (7,22,130,32), the view (0x3d854c) in (8,52,134,106), fever at (4,147).</summary>
        internal static void DrawPod(Graphics g, int slot, bool selected, int score, int orange, int width = 150)
        {
            g.PushState();
            g.Translate(sShakeX[slot], sShakeY[slot]);
            DrawPodBody(g, slot, selected, score, orange);
            g.PopState();
        }

        private static void DrawPodBody(Graphics g, int slot, bool selected, int score, int orange)
        {
            g.SetColorizeImages(false);
            int pick = sPicks[slot];
            // PegglePartyView 0x3d854c: master's background, hit pegs in staggered rows and active power.
            Image backgrounds = pick == 10 ? ConsoleRes.GetImage("IMAGE_MARINA_BG") : Art("char_backgrounds");
            g.PushState(); g.ClipRect(8, 52, 134, 104);
            // Black while the player picks; the picked master's background fades in over it.
            g.SetColor(SexyUtil.MakeColor(0x000000, 0xff));
            g.FillRect(8, 50, 134, 108);
            if (backgrounds != null && pick >= 0 && sPodBackFade[slot] > 0)
            {
                int h = pick == 10 ? backgrounds.mHeight : backgrounds.mHeight / 10;
                g.PushState();
                g.SetColorizeImages(true);
                g.SetColor(SexyUtil.MakeColor(0xffffff, (int)(sPodBackFade[slot] * 255)));
                g.DrawImage(backgrounds, new TRect(8, 50, 134, 108), new TRect(0, pick == 10 ? 0 : pick * h, backgrounds.mWidth, h));
                g.PopState();
            }
            DrawPodFever(g, slot);
            Image pegs = Art("ballpeg");
            // (In the round results, the pegs as the results found them, fading out as the bar counts them.)
            byte[] hits = sHitFading[slot] ? sFadeHits[slot] : sPodHits[slot];
            if (pegs != null && hits != null)
            {
                int row = 0, column = 0, index = 0;
                foreach (byte type in hits)
                {
                    int x = 13 + ((row & 1) == 0 ? 0 : 7) + column * 14;
                    int y = 14 + row * 14;
                    int cel = Math.Clamp(type - 1, 0, 4);
                    // (0x3d35f8: 14x14 about its place, from the 20x20 cel, at (30 - fade) / 30.)
                    var dest = new TRect(8 + x - 7, 52 + y - 7, 14, 14);
                    int fade = index < 40 && sHitFading[slot] ? sHitFade[slot, index] : 0;
                    if (fade < 30)
                    {
                        g.PushState();
                        g.SetColorizeImages(true);
                        g.SetColor(SexyUtil.MakeColor(0xffffff, (30 - fade) * 255 / 30));
                        g.DrawImage(pegs, dest, new TRect(0, cel * 20, 20, 20));
                        g.PopState();
                        DrawHitGlow(g, pegs, slot, index, cel, dest);
                    }
                    index++;
                    if (++column >= ((row & 1) == 0 ? 9 : 8)) { column = 0; row++; }
                    if (row >= 4) break;
                }
            }
            DrawPodEvents(g, slot);
            int iconAlpha = RevealIconAlpha(slot);
            if ((sPodPowerCount[slot] > 0 || iconAlpha > 0) && pick >= 0)
            {
                Image powers = pick == 10 ? ConsoleRes.GetImage("IMAGE_PARTY_BOLT_EN") : Art("powerups");
                // (0x3d8fe0: at (60, 10) in the view, 80x80; during the green peg's reveal it fades from 200 to 230.)
                g.PushState();
                g.SetColorizeImages(true);
                g.SetColor(SexyUtil.MakeColor(0xffffff, sPodPowerCount[slot] > 0 && sReveal[slot] < 0 ? 255 : Math.Max(0, iconAlpha)));
                if (powers != null) g.DrawImage(powers, new TRect(8 + 60, 52 + 10, 80, 80),
                    pick == 10 ? new TRect(0, 0, powers.mWidth, powers.mHeight) : new TRect(0, pick * 100, 100, 100));
                g.PopState();
            }
            // The master (0x1754b0 at 0x3d854c's end): the anim's origin at (w/2 + 5, h - 128 * rise + 70) in the
            // view, so it comes up from under the pod's lower edge; its sad frames once it lost the round.
            float rise = PodRise(slot);
            if (rise > 0)
            {
                PodStrip master = MasterArt(pick, sPodSad[slot]);
                if (master != null)
                {
                    PodAnim anim = sPodAnims[slot];
                    SexyVector2 pos = PortraitPos(master, anim);
                    DrawPortrait(g, master, anim, 8 + (int)pos.x, 52 + (int)pos.y + (int)(128 * (1 - rise)));
                }
            }
            // The view's top effect layer (0x1e1fc8 layer 1, after the master): the free-ball badge over everything in
            // the portrait, clipped to it (0x3d854c's ClipRect(0, 0, 134, 104)), under the shell.
            DrawPodBadge(g, slot);
            DrawPodReady(g, slot);
            g.PopState();
            // PegglePartyView 0x3d4940 (before the shell, whose dividers go over it): 6px pips (lit cel 0, unlit cel 6) at 5px steps,
            // gaps at multiplier boundaries.
            Image pips = Art("pips");
            int litPegs = Math.Clamp(25 - orange, 0, 25);
            void DrawPips()
            {
                if (pips == null) return;
                int x = 5;
                for (int i = 0; i < 25; i++)
                {
                    g.DrawImage(pips, x, 147, new TRect(i < litPegs ? 0 : 6, 0, 6, 16));
                    if (i < litPegs) DrawPipGlow(g, pips, slot, i, x, 147);
                    x += 5;
                    if (i == 9 || i == 14 || i == 18 || i == 21) x += 4;
                }
            }
            // (party_bar's strip is a faint gloss over the pips; party_bar_selected's is opaque, its own unlit pips
            // painted in, so there the pips go on top, its dividers showing between the groups: tester, 2026-12-26.)
            if (!selected) DrawPips();
            DrawPodGlow(g, slot);
            Image shell = Art(selected ? "party_bar_selected" : "party_bar");
            if (shell != null) g.DrawImage(shell, -20, 2, 190, 170);
            if (selected) DrawPips();
            DrawPodFocus(g, slot);
            if (slot == LocalSlot)
            {
                Image local = Art("party_bar_player");
                if (local != null) g.DrawImage(local, -20, 2, 190, 170);
            }
            g.SetColor(SexyUtil.MakeColor(0xffffff));
            DrawPodName(g, slot);
            // (0x3d1df4 formats the total but never draws it: tester, 2026-12-26.) Its last line is the player's
            // status (0x3b78ac) in OVERLOAD12OUTLINE, centred in (0, 66, 150, 16) (tester, matched to the PS3: 0x3b78ac): their master's verb while they aim.
            DrawPodStatus(g, slot);
            int mult = litPegs >= 22 ? 3 : litPegs >= 19 ? 2 : litPegs >= 15 ? 1 : litPegs >= 10 ? 0 : -1;
            Image markers = Art("fevermarkers");
            if (mult >= 0 && markers != null)
                g.DrawImage(markers, 4 + new[] { 44, 72, 96, 114 }[mult], 127, new TRect(mult * 20, 0, 20, 40));
            // The leader's ribbon (0x3d1df4: IMAGE_PARTY_RIBBON1ST at (120, 40) for rank +0x828 == 0, the ranks of the last
            // results, not the live scores), with IMAGE_PARTY_TFX_GLOW behind it pulsing (0.5 - 0.5 cos(t * 0.02)).
            // While the trophy flies for them it's the trophy instead; in the final's results the ribbons fly in.
            // (The final's results: only the winner's, once "WINNER:" gives it.)
            if (sLeader[slot] &&
                !(sFinal && sPhase == Phase.Results && (sStep < ResultStep.Trophy || sStep == ResultStep.Trophy && sStepFrames < 100)))
                DrawLeaderRibbon(g, slot);
        }

        /// <summary>0x3d1df4's ribbon: IMAGE_PARTY_RIBBON1ST about (120 + w/2, 40 + h/2) over IMAGE_PARTY_TFX_GLOW (1.2x the
        /// ribbon's height), the glow pulsing (0.5 - 0.5 cos(t * 0.02)). In state 4 (0x3d0c84, 100 updates) both turn
        /// by sin(t * 0.05) * 0.2 * (100 - t) / 100, the ribbon added once more over itself and the glow at
        /// (100 - t) / 100 * (sin(t * 0.08) * 0.25 + 0.7).</summary>
        private static void DrawLeaderRibbon(Graphics g, int slot)
        {
            Image lead = Art("ribbon1st"), glow = Art("tfx_glow");
            if (lead == null) return;
            float cx = 120 + lead.mWidth / 2f, cy = 40 + lead.mHeight / 2f;
            int t = sStayClock[slot];
            g.PushState();
            g.SetColorizeImages(true);
            float angle = t >= 0 ? (float)Math.Sin(t * 0.05) * 0.2f * (100 - t) / 100f : 0;
            if (glow != null)
            {
                float gs = lead.mHeight / (float)glow.mHeight * 1.2f;
                int a = t >= 0 ? (int)((100 - t) / 100f * ((float)Math.Sin(t * 0.08) * 0.25f + 0.7f) * 255)
                    : (int)((0.5 - 0.5 * Math.Cos(sLeaderPulse * 0.02)) * 255);
                a = Math.Clamp(a, 0, 255);
                g.SetDrawMode(Graphics.DrawMode.DRAWMODE_ADDITIVE);
                g.SetColor(new Microsoft.Xna.Framework.Color(a, a, a, a));
                var tg = new Transform(); tg.Scale(gs, gs); tg.RotateRad(angle);
                g.DrawImageTransform(glow, tg, new TRect(0, 0, glow.mWidth, glow.mHeight), cx, cy);
                g.SetDrawMode(Graphics.DrawMode.DRAWMODE_NORMAL);
            }
            g.SetColor(SexyUtil.MakeColor(0xffffff));
            var tr = new Transform(); tr.RotateRad(angle);
            g.DrawImageTransform(lead, tr, new TRect(0, 0, lead.mWidth, lead.mHeight), cx, cy);
            if (t >= 0)
            {
                g.SetDrawMode(Graphics.DrawMode.DRAWMODE_ADDITIVE);
                g.DrawImageTransform(lead, tr, new TRect(0, 0, lead.mWidth, lead.mHeight), cx, cy);
                g.SetDrawMode(Graphics.DrawMode.DRAWMODE_NORMAL);
            }
            g.PopState();
        }

        /// <summary>The sidebar's pods, as PeggleParty draw (0x3b23f4) places them: 0x3af3b0 stacks them 142 apart from
        /// y 20 (this player's first), x measured from the PS3 (the pods over the board's left pipe, its green tab, the
        /// results bar's end, against it).</summary>
#if PEGGLE_CONSOLE
        private const int PodX = 172;
        private const float PodScale = 0.9f;
        private static int PodY(int row) => row * 142 + 20;
#elif !PEGGLE_IPHONE
        /// <summary>
        /// HD (iPad, user 2026-12-27): the board moved aside (Board.PARTY_SHIFT) in the Console's party frame; the
        /// pods stand from the screen's edge to the playfield's, over the frame's pipe as on the Console, sized to
        /// that room (at most the Console's 0.9). Left Handed Mode puts them on the right; PC Controls always left.
        /// </summary>
        private static float PodScale
        {
            get
            {
                float aScale = SexyUtil.gPhysicalDisplayHeight / 600.0f;
                // (The playfield's edge: PC x 75, at the board's scale, from the board's move.)
                int aRoom = Board.PARTY_SHIFT + (int)(75 * aScale) - 4 - 2;
                return Math.Min(0.9f, aRoom / (float)POD_ART_W);
            }
        }

        /// <summary>The pod art's span in its own units (-20 to 170, PodAt's rect).</summary>
        private const int POD_ART_LEFT = -20, POD_ART_W = 190;

        private static bool PodsOnRight => Board.PartyPodsOnRight(App);

        private static int PodX
        {
            get
            {
                int aW = (int)(POD_ART_W * PodScale);
                int anArt = (int)(POD_ART_LEFT * PodScale);
                return (PodsOnRight ? App.mWidth - 4 - aW : 4) - anArt;
            }
        }

        private static int PodY(int row) => (int)(row * 142 * PodScale / 0.9f) + 12;
#else
        /// <summary>
        /// Off Console (iPhone; HD to follow) the pods stand beside the Ball-o-tron, outside the board (user,
        /// 2026-12-27): on a wide screen wholly past it, in the gutter; on a narrower one they cover more and more of
        /// it, never the board. Left-handed (the dial and fire button on the left) they are on the right instead,
        /// against the Fevermeter. The Console's size (0.9 of the art): at 16:9 they cover a little of the
        /// Ball-o-tron (user, 2026-12-27: most phones are wider).
        /// </summary>
        private const float PodScale = 0.9f;

        /// <summary>The pod art's span in its own units (-20 to 170, PodAt's rect).</summary>
        private const int POD_ART_LEFT = -20, POD_ART_W = 190;

        /// <summary>The iPhone board's Ball-o-tron (its meter's left, as InterfaceMgr draws it, less a gap) and wall,
        /// from the 960 board's left (the right side mirrors them).</summary>
        private static int BALLOTRON_LEFT => Sexy.Layout.INTERFACE_BALLOTRON_OFFSET_X - 1 - 4;
        private const int BOARD_WALL = 135;

        private static bool PodsOnRight => App.IsLeftHanded();

        /// <summary>
        /// The pods' art left (x of their own -20): their outer edge at the window's edge (its margin past the game
        /// included) or, when the Ball-o-tron leaves more room, flush against the Ball-o-tron; never past the board's
        /// wall (the pods then cover the Ball-o-tron, not the board).
        /// </summary>
        private static int PodX
        {
            get
            {
                int aW = (int)(POD_ART_W * PodScale);
                int anArt = (int)(POD_ART_LEFT * PodScale);
                LanUi.WindowMargins(out int aMarginL, out int aMarginR);
                int aGutter = SexyUtil.gGutterWidth;
                if (!PodsOnRight)
                {
                    int aLeft = Math.Max(-aMarginL + 4, aGutter + BALLOTRON_LEFT - aW);
                    aLeft = Math.Min(aLeft, aGutter + BOARD_WALL - aW);
                    return aLeft - anArt;
                }
                int aRightEdge = App.mWidth - aGutter;
                int aRight = Math.Min(App.mWidth + aMarginR - 4, aRightEdge - BALLOTRON_LEFT + aW);
                aRight = Math.Max(aRight, aRightEdge - BOARD_WALL + aW);
                return aRight - aW - anArt;
            }
        }

        private static int PodY(int row) => row * 142 + 12;
#endif

        /// <summary>A point of the board's PC 800x600 space on the screen (the HUD's wide coordinates).</summary>
        internal static TPoint BoardToScreen(float x, float y)
        {
            Board board = App.mBoard;
            float scale = SexyUtil.gPhysicalDisplayHeight / 600.0f;
#if PEGGLE_CONSOLE
            scale = 1;
#endif
            return new TPoint((int)((board?.mX ?? 0) + x * scale), (int)((board?.mY ?? 0) + y * scale));
        }

        /// <summary>The pods' order (0x3af3b0): this player's first, then the others in slot order.</summary>
        private static IEnumerable<int> PodSlots()
        {
            if (Occupied(LocalSlot)) yield return LocalSlot;
            for (int i = 0; i < 4; i++) if (i != LocalSlot && Occupied(i)) yield return i;
        }

        private static int PodRow(int slot)
        {
            int row = 0;
            foreach (int i in PodSlots()) { if (i == slot) return row; row++; }
            return -1;
        }

        /// <summary>The board's own overlay: only the shot clock and the round's coin (board space). The pods and the
        /// rest are the HUD's (LanParty.Hud.cs), in front of the board's blur.</summary>
        public static void DrawBoardOverlay(Graphics g, Board board)
        {
            if (!OnBoard || board.IsMirror) return;
            // PeggleParty vf93 (0x3aff80): the round's coin over the board, in its own coordinates (the clock itself is
            // drawn under the pegs, DrawShotClockBack).
            if (sInitialized && !sWaiting && sPhase == Phase.Playing)
            {
                var boardG = g.Create();
                boardG.Translate(BoardSlide, 0);
                bool scaled = LanDraw.PushBoardSpace(boardG);
                DrawShotClock(boardG, board, false);
                if (scaled) Graphics.PopTransform();
            }
        }

        /// <summary>From Board.DrawBoard, after the background layer: the shot clock while this board aims.</summary>
        public static void DrawShotClockBack(Graphics g, Board board)
        {
            if (!OnBoard || board.IsMirror || !sInitialized || sWaiting || sPhase != Phase.Playing) return;
            if (board.mLogicMgr.mState != LogicMgr.STATE_AIMING) return;
            bool scaled = LanDraw.PushBoardSpace(g);
            DrawShotClockOnly(g);
            if (scaled) Graphics.PopTransform();
        }

        /// <summary>PeggleParty draw's pods (0x3b23f4 from (-208, -34)), the viewer and the results, theG in the board's
        /// coordinates (from the HUD widget).</summary>
        private static void DrawPartyHud(Graphics g, Board board)
        {
            var wide = g.Create(); wide.ClearClipRect(); wide.Translate(-board.mX, -board.mY);
            int row = 0, viewRow = -1;
            foreach (int slot in PodSlots())
            {
                if (slot == sViewTarget) viewRow = row;
                wide.PushState(); wide.Translate(PodX, PodY(row));
#if !PEGGLE_CONSOLE && !PEGGLE_IPHONE
                // (A clip is taken before the pod's scale: the screen's own, scaled about a pod near the right edge,
                // would cut it short. The pods' own clips are in their own units, so they still hold.)
                wide.mClipRect = new TRect(-4096, -4096, 8192, 8192);
#endif
                LanDraw.PushScale(wide, PodScale, PodScale, 0, 0);
                DrawResultBar(wide, slot);
                int score = slot == LocalSlot && !sWaiting ? board.mLogicMgr.mScore[0] : sDisplayScores[slot];
                int orange = slot == LocalSlot && !sWaiting ? board.mLogicMgr.mGoalPegs.Count : sDisplayOrange[slot];
                DrawPod(wide, slot, Viewing == slot && sPhase != Phase.Results, score, orange);
                if (sPhase == Phase.Results) DrawResultScores(wide, slot);
                Graphics.PopTransform();
                wide.PopState(); row++;
            }
            if (sPhase == Phase.Results)
            {
                RenderReplay(g);
                DrawResultsOverlay(wide);
                DrawSparks(wide);
                return;
            }
            DrawSparks(wide);
            if ((!sInitialized || sWaiting) && !sViewOpen)
            {
                string message = !sInitialized ? ConsoleStrings.Get("Selecting Characters") :
                    InputText.Pick(SexyAppBase.Loc("Tap a player to view their board."), SexyAppBase.Loc("Hover a player to view their board."),
                        ConsoleStrings.Get("Waiting for players"));
                DrawWaitMessage(wide, message);
            }
            DrawViewer(wide, g, viewRow);
            // (No help bar in play: tester, 2026-12-26. The character select keeps its own.)
        }


        /// <summary>PeggleParty draw (0x3b27c0): the message (0x3b7f34) in IMAGE_DLG_TEXTRECT, black at 100/255, its
        /// text's size plus 40 centred on the PS3's x 480 from y 200, the text white in OVERLOAD16OUTLINE 20 inside (the
        /// PS3's 800x600 space, from the board's (208, 34)).</summary>
        private static void DrawWaitMessage(Graphics wide, string message)
        {
            Font font = LanUi.F16;
            int w = Math.Min(400, InputText.Width(font, message)), h = font.GetHeight();
#if PEGGLE_CONSOLE
            int ox = Constants.CONSOLE_PC_ORIGIN_X, oy = Constants.CONSOLE_PC_ORIGIN_Y;
            var box = new TRect(ox + 480 - (w + 40) / 2, oy + 200, w + 40, h + 40);
#else
            // (Off Console centred on the playfield: its PC 400 in the screen's terms, the PS3's y 200.)
            TPoint at = BoardToScreen(400, 200);
            var box = new TRect(at.mX - (w + 40) / 2, at.mY, w + 40, h + 40);
#endif
            wide.PushState();
            wide.SetColorizeImages(true);
            Image rect = ConsoleRes.GetImage("IMAGE_DLG_TEXTRECT");
            if (rect != null)
            {
                wide.SetColor(SexyUtil.MakeColor(0, 100));
                LanDraw.DrawStretchedBox(wide, box, rect);
            }
            wide.SetFont(font);
            wide.SetColor(SexyUtil.MakeColor(0xffffff));
            InputText.Draw(wide, message, box.mX + 20, box.mY + 20 + font.GetAscent());
            wide.PopState();
        }
    }

    /// <summary>Input for the round results, which PeggleParty draws on the board's own screen (camera in the lounge,
    /// pods' bars): only the Continue footer and pad handling. Draws nothing of its own but the footer.</summary>
    internal sealed class LanPartyResultsDialog : ThunderDialog, INavHandler
    {
        private readonly LanButton mContinue;
        /// <summary>The Winner screen's Quit (tester, 2026-12-26): leaves the party for the menu.</summary>
        private readonly LanButton mQuit;
        private readonly bool mFinal;
        /// <summary>Updates since the sequence settled (PeggleParty +0x2890 / the Winner screen's clock start).</summary>
        private int mSettledFor;
        private long mExitStart;
        private int mExitLeft = EXIT_TIME;
        private const int EXIT_TIME = 30;
        public LanPartyResultsDialog(bool final) : base(DialogId.DIALOG_PARTY_RESULTS, true, "", "", "", 0)
        {
            mClip = false;
            mFinal = final;
            mContinue = LanUi.Button(0, this, "Continue");
            AddWidget(mContinue);
            mQuit = LanUi.Button(1, this, "Quit");
            AddWidget(mQuit);
        }
        public override void Resize(int x, int y, int width, int height)
        {
            base.Resize(x, y, width, height);
            // (Inside the 4:3 view: the PS3's 800x600 from the board's (208, 34), the button at its lower right.)
            // (Off Console wider, in the main menu button's proportions, still at the 800x600 view's bottom right.)
            int aW = LanUi.RowButtonWidth(2 * 230 + 12, 2, 12, 170), aH = LanUi.ButtonHeight(aW);
            int aY = Constants.CONSOLE_PC_ORIGIN_Y + 600 - 12 - aH, aX = Constants.CONSOLE_PC_ORIGIN_X + 800 - 20 - aW;
            mContinue?.Resize(aX, aY, aW, aH);
            mQuit?.Resize(aX - aW - 12, aY, aW, aH);
        }
        public override void Update()
        {
            base.Update();
            mContinue.SetDisabled(LanParty.Continued || !LanParty.ResultsSettled);
            // A round's results go on by themselves (no button, no help bar); only the Winner screen waits for Ready.
            mContinue.SetVisible(mFinal && LanParty.WinnerScreen && !MenuNav.ControllerActive && !LanParty.Continued);
            mQuit.SetVisible(mFinal && LanParty.WinnerScreen && !MenuNav.ControllerActive);
            // (The Winner screen's "Press A When Ready": the pointer's button says the same.)
            if (mFinal && LanParty.WinnerScreen) mContinue.mLabel = SexyAppBase.Loc("Ready");
            if (LanParty.ResultsSettled)
            {
                mSettledFor++;
                if (!mFinal)
                {
                    // 0x3be2c0: 100 updates after the round's results settle, the next round begins by itself.
                    if (mSettledFor > 100) LanParty.Continue();
                }
                else if (LanParty.WinnerScreen)
                {
                    // State 10 (the Winner screen): "Exiting in %.2d seconds" from 30, then back to the lobby.
                    if (mExitStart == 0) mExitStart = Environment.TickCount64;
                    mExitLeft = Math.Max(0, EXIT_TIME - (int)((Environment.TickCount64 - mExitStart) / 1000));
                    if (mExitLeft <= 0) LanParty.Continue();
                }
            }
            MarkDirty();
        }
        public override void Draw(Graphics g)
        {
            if (!LanParty.ResultsSettled) return;
            if (mFinal && LanParty.WinnerScreen)
            {
                // The Winner screen's lines (x 400 of the PS3's 800, y 510 and 540, OVERLOAD24OUTLINE).
                Font font = LanUi.F24;
                g.SetColor(SexyUtil.MakeColor(0xffffff, 0xff));
                // (In the board's PS3 space, from its (208, 34).)
                LanParty.Center(g, font, SexyAppBase.Loc("Exiting in %.2d seconds").Replace("%.2d", mExitLeft.ToString("D2")), Constants.CONSOLE_PC_ORIGIN_X + 400, Constants.CONSOLE_PC_ORIGIN_Y + 510, 800);
                if (!LanParty.Continued)
                {
                    // The pad's own confirm glyph ({Cross}); with the pointer or a finger, the button's word.
                    string aText = InputText.Pick(SexyAppBase.Loc("Tap Ready When Ready"), SexyAppBase.Loc("Click Ready When Ready"),
                        SexyAppBase.Loc("Press {Cross} When Ready"));
                    g.SetFont(font);
                    InputText.Draw(g, aText, Constants.CONSOLE_PC_ORIGIN_X + 400 - InputText.Width(font, aText) / 2, Constants.CONSOLE_PC_ORIGIN_Y + 540);
                }
            }
            if (!mFinal || !LanParty.WinnerScreen) return;
            if (LanParty.Continued)
                LanParty.Center(g, LanUi.F16, SexyAppBase.Loc("Waiting for Player..."), mWidth / 2 + 120, mHeight - 40, 600);
#if PEGGLE_CONSOLE
            else if (MenuNav.ControllerActive) ConsoleHelpBar.Draw(g, mHeight, (0, "Ready"), (1, "Quit"));
            if (LanParty.Continued && MenuNav.ControllerActive) ConsoleHelpBar.Draw(g, mHeight, (1, "Quit"));
#endif
        }
        public override void ButtonDepress(int id)
        {
            if (id == 0 && LanParty.ResultsSettled && (!mFinal || LanParty.WinnerScreen)) LanParty.Continue();
            if (id == 1 && mFinal && LanParty.WinnerScreen) LanParty.Leave();
        }
        NavTarget INavHandler.NavDefault() => new NavTarget(mContinue);
        bool INavHandler.NavAction(NavAction action)
        {
            if (action == NavAction.Confirm) ButtonDepress(0);
            else if (action == NavAction.Back) ButtonDepress(1);
            else if (action == NavAction.Start) ((ThunderballApp)GlobalStaticVars.gSexyAppBase).DoOptionsDialog();
            return true;
        }
    }
}
