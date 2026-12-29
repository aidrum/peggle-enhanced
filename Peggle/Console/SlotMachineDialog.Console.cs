#if PEGGLE_CONSOLE
using System;

namespace Sexy
{
    /// <summary>
    /// Port addition (Console edition): the console's Lucky Spin (PS3 SlotMachineDialog: draw vf14 0x3efc64, init 0x3f14xx,
    /// update vf10 0x3ef990), the PC wheel: IMAGE_SPIN_SPINNER (350x350) and its lit sectors (triple at (75,19), hat at
    /// (19,76), random at (72,212) with its lit label, extra ball at (206,76)), the random power's label (IMAGE_SPIN_RANDOMTEXT
    /// cel; the converter takes the PC Nights sheets, the console's nine plus Electrobolt) at (95,240), the 40 rim lights at the table at 0x8f3518 and the arrow at (130,91) turned
    /// about (44,84). Gameplay stays the port's: its wheel's fourth sector always gives a wizard hat. The spinner is the
    /// PC Nights one (user, 2026-12-10; the same 350x350 and mask), which has Magic Hat painted there; the console
    /// covered its Extra Ball with IMAGE_SPIN_EXTRABALLMASK at (227,102). Lit, it's the hat turned half round in that
    /// sector (the console's case for a game without the extra ball). Other languages: the Xbox's localized wheel with
    /// that patch (its localized one), and its Random labels (Electrobolt the PC Nights' English, the Xbox having none).
    /// </summary>
    public partial class SlotMachineDialog
    {
        private static readonly int[] CONSOLE_LIGHTS_X = { 162, 138, 114, 91, 70, 48, 35, 22, 12, 7, 4, 7, 12, 22, 35, 48, 70, 91, 114, 137,
            162, 187, 211, 234, 255, 273, 290, 303, 312, 318, 320, 318, 312, 303, 290, 274, 255, 234, 211, 187 };

        private static readonly int[] CONSOLE_LIGHTS_Y = { 4, 6, 12, 21, 34, 48, 69, 90, 113, 137, 162, 186, 211, 234, 255, 273, 290, 303, 312, 318,
            320, 318, 312, 302, 290, 272, 255, 234, 211, 187, 162, 137, 113, 90, 69, 47, 34, 22, 12, 6 };

        /// <summary>The wheel is in the board's PC space: it zooms with it (PC Board Zoom).</summary>
        public override float GetScreenZoom(out float theFromX, out float theFromY, out float theToX, out float theToY)
        {
            return mBoard.GetScreenZoom(out theFromX, out theFromY, out theToX, out theToY);
        }

        /// <summary>Init's size: the console's spinner.</summary>
        private void InitConsole()
        {
            Image aSpinner = ConsoleRes.GetImage("IMAGE_SPIN_SPINNER");
            if (aSpinner != null)
            {
                mWidth = aSpinner.mWidth;
                mHeight = aSpinner.mHeight;
            }
        }

        /// <summary>Where the board puts it: centred on the PC's 800x600 (as the shared code does on PC).</summary>
        public void PlaceConsole()
        {
            Resize(Constants.CONSOLE_PC_ORIGIN_X + (800 - mWidth) / 2, Constants.CONSOLE_PC_ORIGIN_Y + (600 - mHeight) / 2, mWidth, mHeight);
        }

        private void DrawConsole(Graphics g)
        {
            Image aSpinner = ConsoleRes.GetImage("IMAGE_SPIN_SPINNER");
            if (aSpinner == null)
            {
                return;
            }
            g.DrawImage(aSpinner, 0, 0);
            if (Constants.Language != Constants.LanguageIndex.en)
            {
                // The other languages have the Xbox wheel (tools/build_console_languages.py), whose fourth sector is
                // Extra Ball: the console's patch covers it, as the PS3 did. English keeps the PC Nights wheel, with
                // Magic Hat painted there (no patch; none ships outside the lproj folders).
                Image aPatch = ConsoleRes.GetImageByPath("images/luckyspin/extraballmask");
                if (aPatch != null)
                {
                    g.DrawImage(aPatch, 0xe3, 0x66);
                }
            }
            int aLit = mCurLight;
            if ((mDoneCount > 0 && mDoneCount / 0x14 % 2 == 0) || mStartDelay > 0)
            {
                aLit = -1;
            }
            Image aHat = ConsoleRes.GetImage("IMAGE_SPIN_HATON");
            switch (aLit)
            {
            case 0:
                DrawConsoleImage(g, "IMAGE_SPIN_TRIPLEON", 0x4b, 0x13);
                break;
            case 1:
                DrawConsoleImage(g, "IMAGE_SPIN_HATON", 0x13, 0x4c);
                break;
            case 2:
                DrawConsoleImage(g, "IMAGE_SPIN_RANDOMON", 0x48, 0xd4);
                break;
            case 3:
                if (aHat != null)
                {
                    // 0x66814 with a negative size: the hat flipped both ways, filling (206,76)-(328,274).
                    g.DrawImageRotatedF(aHat, 0xce, 0x4c, Math.PI, aHat.mWidth / 2.0f, aHat.mHeight / 2.0f);
                }
                break;
            }
            Image aRandomText = ConsoleRes.GetImage(aLit == 2 ? "IMAGE_SPIN_RANDOMTEXTON" : "IMAGE_SPIN_RANDOMTEXT");
            if (aRandomText != null && mRandomCel < aRandomText.mNumRows * aRandomText.mNumCols)
            {
                g.DrawImageCel(aRandomText, 0x5f, 0xf0, mRandomCel);
            }
            Image aRim = ConsoleRes.GetImage("IMAGE_SPIN_RIMLIGHT");
            Image aRim2 = ConsoleRes.GetImage("IMAGE_SPIN_RIMLIGHT2");
            g.SetColorizeImages(true);
            for (int i = 0; i < 0x28; i++)
            {
                if (mLights[i] == 0)
                {
                    continue;
                }
                g.SetColor(SexyUtil.MakeColor(0xffffff, mLights[i] * 0xff / 0x1e));
                if (i == 5 || i == 0xf || i == 0x19 || i == 0x23)
                {
                    if (aRim2 != null)
                    {
                        bool aMirror = i == 0x19 || i == 0x23;
                        int aCel = (i == 0xf || i == 0x19) ? 1 : 0;
                        g.DrawImageMirror(aRim2, CONSOLE_LIGHTS_X[i], CONSOLE_LIGHTS_Y[i], aRim2.GetCelRect(aCel), aMirror);
                    }
                }
                else if (aRim != null)
                {
                    g.DrawImage(aRim, CONSOLE_LIGHTS_X[i], CONSOLE_LIGHTS_Y[i]);
                }
            }
            g.SetColorizeImages(false);
            Image anArrow = ConsoleRes.GetImage("IMAGE_SPIN_ARROW");
            if (anArrow != null)
            {
                g.DrawImageRotatedF(anArrow, 130.0f, 91.0f, (double)mAngle, 44.0f, 84.0f);
            }
        }

        private static void DrawConsoleImage(Graphics g, string theId, int x, int y)
        {
            Image anImage = ConsoleRes.GetImage(theId);
            if (anImage != null)
            {
                g.DrawImage(anImage, x, y);
            }
        }
    }
}
#endif
