#if PEGGLE_CONSOLE
using System;

namespace Sexy
{
    /// <summary>
    /// Port addition (Console edition): the animated scenery either side of the board, one per master (the PS3
    /// EBOOT's BoardGutter* classes, draws at 0x219d2c..0x21b72c). Board::Draw (0x2180bc) draws it first, before
    /// the shake, in board coordinates: the screen spans x -208..978 and y -34..634.
    /// The moving layers are the console's static tables {start, end, speed, t}: t advances by speed on every draw
    /// and wraps in [0, 1]; the layer sits at start + (end - start) * t. They are static there too, so the
    /// scenery carries on where it was from one level to the next.
    /// </summary>
    public static class ConsoleGutter
    {
        private const int LEFT = -0xd0;
        private const int TOP = -0x22;
        private const int RIGHT = 0x3d2;
        private const int BOTTOM = 0x27a;

        private class Layer
        {
            public float mStart, mEnd, mSpeed, mT;

            public Layer(float theStart, float theEnd, float theSpeed, float theT)
            {
                mStart = theStart;
                mEnd = theEnd;
                mSpeed = theSpeed;
                mT = theT;
            }

            /// <summary>Advances t by the speed, wrapped into [0, 1], and gives the layer's position.</summary>
            public int Step()
            {
                return (int)StepF();
            }

            public float StepF()
            {
                mT += mSpeed;
                while (mT > 1.0f)
                {
                    mT -= 1.0f;
                }
                while (mT < 0.0f)
                {
                    mT += 1.0f;
                }
                return (mEnd - mStart) * mT + mStart;
            }
        }

        private static Layer[] Three(float theStart, float theEnd, float theSpeed)
        {
            return new[]
            {
                new Layer(theStart, theEnd, theSpeed, 0.0f),
                new Layer(theStart, theEnd, theSpeed, 0.33333f),
                new Layer(theStart, theEnd, theSpeed, 0.66667f),
            };
        }

        private static readonly Layer[] sBjorn = Three(-1394.0f, 2372.0f, 0.00017f);
        private static readonly Layer[] sClaude = Three(-1186.0f, 2372.0f, 0.00017f);
        private static readonly Layer[] sKatTut = Three(-1460.0f, 2504.0f, 0.00017f);
        private static readonly Layer[] sRenfield =
        {
            new Layer(-1920.0f, 1920.0f, -4e-05f, 0.0f), new Layer(-1920.0f, 1920.0f, -4e-05f, 0.33333f),
            new Layer(-1920.0f, 1920.0f, -4e-05f, 0.66667f), new Layer(-1920.0f, 1920.0f, 8e-05f, 0.0f),
            new Layer(-1920.0f, 1920.0f, 8e-05f, 0.33333f), new Layer(-1920.0f, 1920.0f, 8e-05f, 0.66667f),
        };
        private static readonly Layer[] sJimmy =
        {
            new Layer(333.4f, 634.0f, 0.00017f, 0.0f), new Layer(333.4f, 634.0f, 0.00017f, 0.33333f),
            new Layer(333.4f, 634.0f, 0.00017f, 0.66667f), new Layer(333.4f, 634.0f, 0.00017f, 1.0f),
        };
        /// <summary>Splork's nebula turns once round every 6000 draws (0x21b2f0).</summary>
        private static readonly Layer sSplorkNebula = new Layer(0.0f, 6.2831855f, 1.0f / 6000.0f, 0.0f);
        /// <summary>Marina's jellyfish clock, advanced by 0.001 per update (her gutter's vf2), not per draw.</summary>
        private static float sMarinaT;

        private static Image Img(string theId)
        {
            return ConsoleRes.GetImage(theId);
        }

        /// <summary>The two backdrops every gutter starts with: left at the screen's top left, right at its top right.</summary>
        private static void DrawBacks(Graphics g, string thePrefix)
        {
            g.DrawImage(Img(thePrefix + "_BG_LEFT"), LEFT, TOP);
            Image aRight = Img(thePrefix + "_BG_RIGHT");
            g.DrawImage(aRight, RIGHT - aRight.mWidth, TOP);
        }

        private static void DrawBottomLeft(Graphics g, Image theImage)
        {
            g.DrawImage(theImage, LEFT, BOTTOM - theImage.mHeight);
        }

        private static void DrawBottomRight(Graphics g, Image theImage)
        {
            g.DrawImage(theImage, RIGHT - theImage.mWidth, BOTTOM - theImage.mHeight);
        }

        /// <summary>Marina's gutter update (vf2): the jellyfish clock runs with the game, not the draws.</summary>
        public static void Update(int theMaster)
        {
            if (theMaster == 10)
            {
                sMarinaT += 0.001f;
            }
        }

        /// <summary>
        /// Draws the master's gutter (masters in the console's border order: Bjorn, Jimmy, KatTut, Splork, Claude,
        /// Renfield, Tula, Warren, Cinderbottom, Hu, Marina). Port (dynamic aspect, experimental): in a window wider
        /// than 16:9 the whole scene is zoomed about the window's centre to cover it (as the menu skies are), on an
        /// unclipped copy so it reaches the side margins; the board drawn over it isn't.
        /// </summary>
        public static void Draw(Graphics theG, int theMaster)
        {
            Graphics g = theG.Create();
            g.ClearClipRect();
            bool aZoomed = ConsoleAspect.PushCover(GlobalStaticVars.gSexyAppBase.mWidth, GlobalStaticVars.gSexyAppBase.mHeight, GetMaxZoom());
            DrawScene(g, theMaster);
            if (aZoomed)
            {
                Graphics.PopTransform();
            }
        }

        /// <summary>Every master's two backdrops are 296 px wide (fully opaque), at the screen's left and right edges.</summary>
        private const int BACK_W = 296;

        /// <summary>
        /// Where the board's frame is opaque in every row on screen, in screen x: from 186 on its left side (its top
        /// corner's rounding is the narrowest; the border piece is at 66) to 1033 on its right. Every master's border
        /// has the same outline.
        /// </summary>
        private const float FRAME_LEFT = 186.0f;

        private const float FRAME_RIGHT = 1033.0f;

        /// <summary>
        /// The most the scene may be zoomed (about the window's centre) before a backdrop's inner edge comes out from
        /// behind the frame and the gap between them shows: about 1.37, the left side first (the board is 15 px right
        /// of the screen's centre). A wider window keeps that zoom, its margins past it showing the scene's edge.
        /// </summary>
        private static float GetMaxZoom()
        {
            TRect aWindow = ConsoleAspect.GetWindowRect();
            float aCX = aWindow.mX + aWindow.mWidth / 2.0f;
            float aRightBack = GlobalStaticVars.gSexyAppBase.mWidth - BACK_W;
            float aLeft = aCX > BACK_W ? (aCX - FRAME_LEFT) / (aCX - BACK_W) : float.MaxValue;
            float aRight = aRightBack > aCX ? (FRAME_RIGHT - aCX) / (aRightBack - aCX) : float.MaxValue;
            return Math.Max(1.0f, Math.Min(aLeft, aRight));
        }

        private static void DrawScene(Graphics g, int theMaster)
        {
            g.SetColorizeImages(false);
            switch (theMaster)
            {
                case 0:
                    DrawBacks(g, "IMAGE_IP_BJORN_GUTTER");
                    foreach (Layer aLayer in sBjorn)
                    {
                        g.DrawImage(Img("IMAGE_IP_BJORN_GUTTER_CLOUDS"), aLayer.Step(), TOP);
                    }
                    DrawBottomLeft(g, Img("IMAGE_IP_BJORN_GUTTER_HILL"));
                    DrawBottomRight(g, Img("IMAGE_IP_BJORN_GUTTER_TREE"));
                    break;
                case 1:
                    DrawJimmy(g);
                    break;
                case 2:
                    DrawBacks(g, "IMAGE_IP_KATTUT_GUTTER");
                    foreach (Layer aLayer in sKatTut)
                    {
                        g.DrawImage(Img("IMAGE_IP_KATTUT_GUTTER_CLOUDS"), aLayer.Step(), TOP);
                    }
                    break;
                case 3:
                    DrawSplork(g);
                    break;
                case 4:
                    DrawBacks(g, "IMAGE_IP_CLAUDE_GUTTER");
                    for (int i = 0; i < 3; i++)
                    {
                        // The console draws the first fish image for all three shoals.
                        g.DrawImage(Img("IMAGE_IP_CLAUDE_GUTTER_BIG_FISH1"), sClaude[i].Step(), TOP + 0x3c * i);
                    }
                    DrawBottomLeft(g, Img("IMAGE_IP_CLAUDE_GUTTER_L_KELP"));
                    DrawBottomRight(g, Img("IMAGE_IP_CLAUDE_GUTTER_R_KELP"));
                    break;
                case 5:
                    DrawBacks(g, "IMAGE_IP_RENFIELD_GUTTER");
                    Image aMist = Img("IMAGE_IP_RENFIELD_GUTTER_MIST");
                    foreach (Layer aLayer in sRenfield)
                    {
                        g.DrawImage(aMist, aLayer.Step(), BOTTOM - aMist.mHeight);
                    }
                    break;
                case 6:
                    DrawBacks(g, "IMAGE_IP_TULA_GUTTER");
                    break;
                case 7:
                    DrawBacks(g, "IMAGE_IP_WARREN_GUTTER");
                    break;
                case 8:
                    DrawBacks(g, "IMAGE_IP_CINDERBOTTOM_GUTTER");
                    break;
                case 9:
                    DrawBacks(g, "IMAGE_IP_MASTERHU_GUTTER");
                    DrawBottomLeft(g, Img("IMAGE_IP_MASTERHU_GUTTER_L_HILL"));
                    DrawBottomRight(g, Img("IMAGE_IP_MASTERHU_GUTTER_R_HILL"));
                    break;
                case 10:
                    DrawMarina(g);
                    break;
            }
        }

        /// <summary>Jimmy's waterfalls (0x21a4cc): four falls sliding down, the left two at x 0, the right two
        /// against the right backdrop's inner edge.</summary>
        private static void DrawJimmy(Graphics g)
        {
            DrawBacks(g, "IMAGE_IP_JIMMY_GUTTER");
            int aRightX = RIGHT - Img("IMAGE_IP_JIMMY_GUTTER_BG_RIGHT").mWidth;
            g.DrawImage(Img("IMAGE_IP_JIMMY_GUTTER_L_FALL1"), 0, sJimmy[0].Step());
            g.DrawImage(Img("IMAGE_IP_JIMMY_GUTTER_L_FALL2"), 0, sJimmy[1].Step());
            g.DrawImage(Img("IMAGE_IP_JIMMY_GUTTER_R_FALL1"), aRightX, sJimmy[2].Step());
            g.DrawImage(Img("IMAGE_IP_JIMMY_GUTTER_R_FALL2"), aRightX, sJimmy[3].Step());
            DrawBottomLeft(g, Img("IMAGE_IP_JIMMY_GUTTER_L_FOREGROUND"));
            DrawBottomRight(g, Img("IMAGE_IP_JIMMY_GUTTER_R_FOREGROUND"));
        }

        /// <summary>Splork's gutter (0x21b33c): the nebula turning additively round (385, 300), then the planets.
        /// The planets are placed by Bjorn's hill height and tree width, as on the console.</summary>
        private static void DrawSplork(Graphics g)
        {
            DrawBacks(g, "IMAGE_IP_SPLORK_GUTTER");
            Image aNebula = Img("IMAGE_IP_SPLORK_GUTTER_NEBULA");
            float anAngle = sSplorkNebula.StepF();
            g.SetDrawMode(Graphics.DrawMode.DRAWMODE_ADDITIVE);
            g.DrawImageRotatedF(aNebula, aNebula.mWidth * -0.5f + 385.0f, aNebula.mHeight * -0.5f + 300.0f, anAngle,
                aNebula.mWidth * 0.5f, aNebula.mHeight * 0.5f);
            g.SetDrawMode(Graphics.DrawMode.DRAWMODE_NORMAL);
            g.DrawImage(Img("IMAGE_IP_SPLORK_GUTTER_L_PLANETS"), LEFT, BOTTOM - Img("IMAGE_IP_BJORN_GUTTER_HILL").mHeight);
            g.DrawImage(Img("IMAGE_IP_SPLORK_GUTTER_R_PLANETS"), RIGHT - Img("IMAGE_IP_BJORN_GUTTER_TREE").mWidth, TOP);
        }

        /// <summary>Marina's gutter (0x21ad24): two jellyfish bobbing out of step.</summary>
        private static void DrawMarina(Graphics g)
        {
            g.DrawImage(Img("IMAGE_IP_MARINA_GUTTER_LEFT"), LEFT, TOP);
            Image aRight = Img("IMAGE_IP_MARINA_GUTTER_RIGHT");
            g.DrawImage(aRight, RIGHT - aRight.mWidth, TOP);
            g.DrawImage(Img("IMAGE_IP_MARINA_GUTTER_JELLYFISH1"), -0xc6,
                (int)(Math.Sin((float)(sMarinaT * 0.95 + 421.0)) * 80.0) + 0x10);
            Image aJelly2 = Img("IMAGE_IP_MARINA_GUTTER_JELLYFISH2");
            g.DrawImage(aJelly2, 0x3c8 - aJelly2.mWidth, (int)(Math.Sin(sMarinaT) * 80.0) + 0x10);
        }
    }
}
#endif
