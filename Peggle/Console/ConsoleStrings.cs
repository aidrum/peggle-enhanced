using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace Sexy
{
    /// <summary>
    /// Port addition (Console edition): the console UI's string table. The XBLA/PS3 code asks for strings by key
    /// (0x128bc8 in the PS3 EBOOT), some of them its own ("small_total_score0" is "Total"); the English tables are
    /// properties/strings.xml and strings_nights.xml (tools/convert_console_assets.py). Get gives the English text
    /// passed through the port's localisation, so a string the port also has comes out in the player's language.
    /// </summary>
    public static class ConsoleStrings
    {
        private static Dictionary<string, string> sStrings;

        /// <summary>Port addition: strings for the port's own console UI, which the console's tables don't have.</summary>
        private static readonly Dictionary<string, string> sPortStrings = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "lan_duel_tooltip", "Duel a friend on the same network!" },
        };

        private static readonly Regex sEntry = new Regex("<String _locID=\"([^\"]*)\">(.*?)</String>", RegexOptions.Singleline);

        private static readonly Regex sComment = new Regex("<!--.*?-->", RegexOptions.Singleline);

        private static void EnsureLoaded()
        {
            if (sStrings != null)
            {
                return;
            }
            sStrings = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (string aFile in new[] { "properties/strings.xml", "properties/strings_nights.xml" })
            {
                byte[] aData = ContentFS.ReadAllBytes(aFile);
                if (aData == null)
                {
                    continue;
                }
                // (Commented-out entries are old wordings of live keys.)
                foreach (Match m in sEntry.Matches(sComment.Replace(Encoding.UTF8.GetString(aData), "")))
                {
                    sStrings.TryAdd(Unescape(m.Groups[1].Value), Unescape(m.Groups[2].Value));
                }
            }
        }

        private static string Unescape(string theText)
        {
            return theText.Replace("&lt;", "<").Replace("&gt;", ">").Replace("&quot;", "\"").Replace("&apos;", "'")
                .Replace("&amp;", "&").Replace("\\n", "\n");
        }

        /// <summary>Keys whose Xbox wording differs from the PS3's only in form ("Multi Player" / "Multiplayer").</summary>
        private static readonly HashSet<string> sXboxAnyway = new HashSet<string>(StringComparer.Ordinal) { "Multi Player" };

        /// <summary>
        /// The console string for theKey: the Xbox translation of the key when the Xbox's English is the PS3's (the
        /// PS3 shipped English only), else the English through the port's localisation (whose tables give the
        /// PS3 wordings with glyphs, "Press {Cross} to Flip", their Xbox translation with the glyph put back).
        /// </summary>
        public static string Get(string theKey)
        {
            EnsureLoaded();
            string anEnglish = sStrings.TryGetValue(theKey, out string aValue) ? aValue
                : sPortStrings.TryGetValue(theKey, out aValue) ? aValue : theKey;
            if (XboxStrings.TryTranslate(theKey, anEnglish, out string aLocal))
            {
                return aLocal;
            }
            if (sXboxAnyway.Contains(theKey) && XboxStrings.Local(theKey) is string anyLocal)
            {
                return anyLocal;
            }
            return SexyAppBase.Loc(anEnglish);
        }
    }
}
