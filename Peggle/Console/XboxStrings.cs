using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace Sexy
{
    /// <summary>
    /// Port addition: the XBLA string tables (English, French, German, Spanish, Italian), from the Xbox language paks
    /// (tools/build_console_languages.py, properties/xbox/strings_&lt;lang&gt;.xml in Content.Shared). The PS3 the
    /// Console edition follows shipped English only; the Xbox's translations of the same keys stand in for it.
    /// ConsoleStrings reads them by key, and the port's Loc falls back on them for English text the mobile tables
    /// don't translate (Apply).
    /// </summary>
    public static class XboxStrings
    {
        private static readonly Regex sEntry = new Regex("<String _locID=\"([^\"]*)\">(.*?)</String>", RegexOptions.Singleline);

        private static readonly Regex sComment = new Regex("<!--.*?-->", RegexOptions.Singleline);

        private static Dictionary<string, string> sEnglish;

        private static Dictionary<string, string> sLocal;

        private static string sLanguage;

        private static Dictionary<string, string> Read(string theLanguage)
        {
            Dictionary<string, string> aTable = new Dictionary<string, string>(StringComparer.Ordinal);
            byte[] aData = ContentFS.ReadAllBytes("properties/xbox/strings_" + theLanguage + ".xml");
            if (aData == null)
            {
                return aTable;
            }
            // (Commented-out entries are old wordings of live keys.)
            string aText = sComment.Replace(Encoding.UTF8.GetString(aData), "");
            foreach (Match m in sEntry.Matches(aText))
            {
                aTable.TryAdd(PopLoc.DecodeEntities(m.Groups[1].Value), Decode(m.Groups[2].Value));
            }
            return aTable;
        }

        private static string Decode(string theText)
        {
            // A few French strings hold a raw no-break space instead of &nbsp;; both are a space to the fonts.
            return PopLoc.DecodeEntities(theText).Replace("\\n", "\n").Replace('\u00A0', ' ');
        }

        private static void EnsureLoaded()
        {
            string aLanguage = ContentFS.Language;
            if (sLanguage == aLanguage && sEnglish != null)
            {
                return;
            }
            sEnglish ??= Read("en");
            sLocal = aLanguage == "en" ? null : Read(aLanguage);
            sLanguage = aLanguage;
        }

        private static readonly Regex sXboxLive = new Regex(@"Xbox|\bLIVE\b|Marketplace|Gamertag|Gamer ?Card", RegexOptions.IgnoreCase);

        /// <summary>
        /// Text about Xbox LIVE, its Marketplace or gamer profiles: never used (the port plays over LAN; its own strings,
        /// PortStrings.cs, say so), so a translation can't bring the Xbox's online service into a screen.
        /// </summary>
        private static bool IsXboxLive(string theEnglish, string theLocal)
        {
            return sXboxLive.IsMatch(theEnglish) || sXboxLive.IsMatch(theLocal);
        }

        /// <summary>The Xbox English text of theKey, or null.</summary>
        public static string English(string theKey)
        {
            EnsureLoaded();
            return sEnglish.TryGetValue(theKey, out string aText) ? aText : null;
        }

        /// <summary>
        /// The current language's Xbox translation of theKey, when the Xbox's English for it is theEnglish (the text
        /// the port shows in English; a key whose Xbox wording differs, "Xbox LIVE" for "PlayStation Network", a
        /// button's letter for a PS3 glyph, isn't a translation of it). False in English.
        /// </summary>
        public static bool TryTranslate(string theKey, string theEnglish, out string theText)
        {
            EnsureLoaded();
            theText = null;
            if (sLocal == null || !sLocal.TryGetValue(theKey, out string aLocal) || aLocal.Length == 0
                || !sEnglish.TryGetValue(theKey, out string anEnglish) || anEnglish != theEnglish
                || !PopLoc.SameFormatSpecs(anEnglish, aLocal) || IsXboxLive(anEnglish, aLocal))
            {
                return false;
            }
            theText = aLocal;
            return true;
        }

        /// <summary>The current language's Xbox translation of theKey whatever its English, or null.</summary>
        public static string Local(string theKey)
        {
            EnsureLoaded();
            return sLocal != null && sLocal.TryGetValue(theKey, out string aText) && aText.Length != 0
                && !IsXboxLive(English(theKey) ?? "", aText) ? aText : null;
        }

        /// <summary>
        /// Adds the Xbox translations to theStrings (English text to translation) for English text it doesn't have
        /// yet: the first key with a usable translation wins, as in LoadPopLoc.
        /// </summary>
        public static void Apply(Dictionary<string, string> theStrings)
        {
            EnsureLoaded();
            if (sLocal == null)
            {
                return;
            }
            foreach (KeyValuePair<string, string> anEntry in sEnglish)
            {
                string anEnglish = anEntry.Value;
                if (anEnglish.Length != 0 && !theStrings.ContainsKey(anEnglish) && sLocal.TryGetValue(anEntry.Key, out string aLocal)
                    && aLocal.Length != 0 && PopLoc.SameFormatSpecs(anEnglish, aLocal) && !IsXboxLive(anEnglish, aLocal))
                {
                    theStrings.Add(anEnglish, aLocal);
                }
            }
        }
    }
}
