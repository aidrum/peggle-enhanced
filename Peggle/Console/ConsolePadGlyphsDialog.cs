#if PEGGLE_CONSOLE
using System.Collections.Generic;

namespace Sexy
{
    /// <summary>
    /// Port addition (Console edition): Extra Options' Controller Glyphs picker, a list like the Language one: Auto (the
    /// pad's own, or the TV remote's while it's used) or one controller's glyphs and help diagram always. The TV remote is
    /// offered on Android only. Saved as PadGlyphs (MenuNav.StyleOverride, -1 Auto).
    /// </summary>
    internal sealed class ConsolePadGlyphsDialog : ConsoleListDialog
    {
        private const int ID_BACK = 1000;

        private const int ROW_HEIGHT = 44;

        private const int COLUMN_GAP = 10;

        /// <summary>The choices: -1 Auto, else a PadStyle.</summary>
        private readonly List<int> mChoices = new List<int>();

        /// <summary>The right-hand button of each two-column row, keyed by its left-hand one (a row of the list).</summary>
        private readonly Dictionary<BigMenuButton, BigMenuButton> mPairs = new Dictionary<BigMenuButton, BigMenuButton>();

        public static string GetLabel(int theChoice)
        {
            switch (theChoice)
            {
                case (int)PadStyle.Xbox360: return "Xbox 360";
                case (int)PadStyle.Xbox: return "Xbox Series";
                case (int)PadStyle.PS3: return "PlayStation 3";
                case (int)PadStyle.PlayStation: return "PlayStation 4";
                case (int)PadStyle.PS5: return "PlayStation 5";
                case (int)PadStyle.Switch: return "Switch Joy-Con";
                case (int)PadStyle.SwitchPro: return "Switch Pro Controller";
                case (int)PadStyle.Switch2: return "Switch 2 Joy-Con";
                case (int)PadStyle.Switch2Pro: return "Switch 2 Pro Controller";
                case (int)PadStyle.SteamDeck: return "Steam Deck";
                case (int)PadStyle.TV: return "Android TV Remote";
                default: return "Auto";
            }
        }

        public ConsolePadGlyphsDialog() : base(DialogId.DIALOG_CONSOLE_PAD_GLYPHS, "Controller Glyphs")
        {
            // (User, 2026-12-29: two columns, Auto and Back across both.)
            PadStyle[] anOrder =
            {
                PadStyle.Xbox360, PadStyle.Xbox, PadStyle.PS3, PadStyle.PlayStation, PadStyle.PS5, PadStyle.SteamDeck,
                PadStyle.Switch, PadStyle.SwitchPro, PadStyle.Switch2, PadStyle.Switch2Pro, PadStyle.TV,
            };
            mChoices.Add(-1);
            foreach (PadStyle aStyle in anOrder)
            {
                if (aStyle != PadStyle.TV || System.OperatingSystem.IsAndroid())
                {
                    mChoices.Add((int)aStyle);
                }
            }
            AddShortRow(BigMenuButton.MakeDialogButton(0, this, GetLabel(mChoices[0])));
            for (int i = 1; i < mChoices.Count; i += 2)
            {
                BigMenuButton aLeft = AddShortRow(BigMenuButton.MakeDialogButton(i, this, GetLabel(mChoices[i])));
                if (i + 1 < mChoices.Count)
                {
                    BigMenuButton aRight = BigMenuButton.MakeDialogButton(i + 1, this, GetLabel(mChoices[i + 1]));
                    aRight.mHeight = ROW_HEIGHT;
                    AddWidget(aRight);
                    mPairs[aLeft] = aRight;
                }
            }
            AddShortRow(BigMenuButton.MakeDialogButton(ID_BACK, this, "Back"));
        }

        private BigMenuButton AddShortRow(BigMenuButton theButton)
        {
            theButton.mHeight = ROW_HEIGHT;
            return AddRow(theButton);
        }

        public override void Resize(int theX, int theY, int theWidth, int theHeight)
        {
            base.Resize(theX, theY, theWidth, theHeight);
            foreach (KeyValuePair<BigMenuButton, BigMenuButton> aPair in mPairs)
            {
                BigMenuButton aLeft = aPair.Key;
                int aHalf = (aLeft.mWidth - COLUMN_GAP) / 2;
                aPair.Value.Resize(aLeft.mX + aLeft.mWidth - aHalf, aLeft.mY, aHalf, aLeft.mHeight);
                aLeft.Resize(aLeft.mX, aLeft.mY, aHalf, aLeft.mHeight);
            }
        }

        public override void ButtonDepress(int theId)
        {
            if (IsScrolling())
            {
                return;
            }
            if (theId >= 0 && theId < mChoices.Count)
            {
                int aChoice = mChoices[theId];
                MenuNav.StyleOverride = aChoice;
                ThunderballApp app = (ThunderballApp)GlobalStaticVars.gSexyAppBase;
                app.RegistryWriteInteger("PadGlyphs", aChoice);
                (app.GetDialog(DialogId.DIALOG_PORT_OPTIONS) as PortOptionsDialog)?.UpdatePadGlyphsLabel();
            }
            Close();
        }
    }
}
#endif
