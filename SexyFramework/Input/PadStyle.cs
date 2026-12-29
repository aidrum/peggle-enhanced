using System;

namespace Sexy
{
    /// <summary>
    /// Port addition: the kind of controller in use, for its button names (all editions) and its glyphs and help
    /// diagram (Console edition). Buttons are positional everywhere: the bottom face button confirms (Cross, Xbox A,
    /// Switch B), the right one cancels, the left one is the extra action and the top one replays.
    /// </summary>
    public enum PadStyle
    {
        Xbox,
        /// <summary>DualShock 4 (PS3 glyphs, PS4 diagram).</summary>
        PlayStation,
        PS5,
        /// <summary>Switch Joy-Cons (a pair SDL combines into one pad).</summary>
        Switch,
        SwitchPro,
        Switch2,
        Switch2Pro,
        SteamDeck,
        /// <summary>A TV remote (Android TV / Google TV): arrows, OK, Back and Menu.</summary>
        TV,
        Xbox360,
        /// <summary>DualShock 3 / Sixaxis (Linux and Android drive it; Windows needs a driver such as DsHidMini).</summary>
        PS3,
        Count
    }

    /// <summary>Port addition: tells the pad's family from what the platform knows of it.</summary>
    public static class PadIdentity
    {
        /// <summary>A platform's own report of the pad used last (Android's InputDevice): its name and USB ids.</summary>
        public static Func<PadInfo> PlatformPad;

        public sealed class PadInfo
        {
            public string mName;
            public int mVendor;
            public int mProduct;
        }

        private const int SONY = 0x054c;
        private const int NINTENDO = 0x057e;
        private const int VALVE = 0x28de;
        private const int MICROSOFT = 0x045e;

        /// <summary>Steam sets SteamDeck=1 for games it runs on the Deck.</summary>
        private static readonly bool sOnSteamDeck = Environment.GetEnvironmentVariable("SteamDeck") == "1";

        public static PadStyle Detect(string theName, int theVendor, int theProduct)
        {
            string name = (theName ?? "").ToLowerInvariant();
            if (theVendor == SONY)
            {
                return theProduct == 0x0ce6 || theProduct == 0x0df2 ? PadStyle.PS5
                    : theProduct == 0x0268 ? PadStyle.PS3 : PadStyle.PlayStation;
            }
            if (theVendor == MICROSOFT)
            {
                switch (theProduct)
                {
                    case 0x028e:
                    case 0x028f:
                    case 0x0291:
                    case 0x02a1:
                    case 0x0719: return PadStyle.Xbox360;
                }
            }
            if (theVendor == NINTENDO)
            {
                switch (theProduct)
                {
                    case 0x2069: return PadStyle.Switch2Pro;
                    case 0x2066:
                    case 0x2067: return PadStyle.Switch2;
                    case 0x2009: return PadStyle.SwitchPro;
                    case 0x2006:
                    case 0x2007:
                    case 0x200e: return PadStyle.Switch;
                }
            }
            if (theVendor == VALVE && theProduct == 0x1205)
            {
                return PadStyle.SteamDeck;
            }
            if (name.Contains("dualsense") || name.Contains("ps5"))
            {
                return PadStyle.PS5;
            }
            if (name.Contains("ps3") || name.Contains("playstation(r)3") || name.Contains("playstation 3")
                || name.Contains("playstation3") || name.Contains("sixaxis") || name.Contains("dualshock 3"))
            {
                return PadStyle.PS3;
            }
            if (name.Contains("playstation") || name.Contains("dualshock") || name.Contains("sony")
                || name.Contains("ps4") || name == "wireless controller")
            {
                return PadStyle.PlayStation;
            }
            bool pro = name.Contains("pro");
            if (name.Contains("switch 2") || name.Contains("switch2") || name.Contains("joy-con 2") || name.Contains("joycon 2"))
            {
                return pro ? PadStyle.Switch2Pro : PadStyle.Switch2;
            }
            if (name.Contains("joy-con") || name.Contains("joycon"))
            {
                return PadStyle.Switch;
            }
            if (name.Contains("nintendo") || name.Contains("switch") || theVendor == NINTENDO)
            {
                return PadStyle.SwitchPro;
            }
            if (name.Contains("steam deck"))
            {
                return PadStyle.SteamDeck;
            }
            if (name.Contains("360"))
            {
                return PadStyle.Xbox360;
            }
            // On the Deck, Steam Input shows its controls as a virtual pad; a pad named as an Xbox one is a real one.
            if (sOnSteamDeck && !name.Contains("xbox") && !name.Contains("x-box"))
            {
                return PadStyle.SteamDeck;
            }
            return PadStyle.Xbox;
        }
    }
}
