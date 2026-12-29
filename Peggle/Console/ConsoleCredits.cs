#if PEGGLE_CONSOLE
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace Sexy
{
    /// <summary>
    /// Port addition (Console edition): the PS3's credits in place of the touch version's. Each Peggle ending in the
    /// mobile stages.cfg is its own (translated) intro, a " " line, then the touch team's list; the console's list
    /// (levels/credits_console.cfg, the PS3 stages.cfg's Credit: lines after its intro) replaces everything after that
    /// " " line. The end of Adventure (StoryScreen) and the Credits screen both read these lists.
    /// </summary>
    public static class ConsoleCredits
    {
        private static readonly Regex sLine = new Regex("^\\s*Credit:\\s*\"(.*?)\"\\s*(?:,\\s*(-?\\d+))?", RegexOptions.Compiled);

        private static List<StoryData> sConsole;

        private static List<StoryData> GetConsoleList()
        {
            if (sConsole != null)
            {
                return sConsole;
            }
            sConsole = new List<StoryData>();
            byte[] aData = ContentFS.ReadAllBytes("levels/credits_console.cfg");
            if (aData == null)
            {
                return sConsole;
            }
            foreach (string aRaw in Encoding.UTF8.GetString(aData).Split('\n'))
            {
                Match m = sLine.Match(aRaw);
                if (!m.Success)
                {
                    continue;
                }
                sConsole.Add(new StoryData
                {
                    mText = m.Groups[1].Value,
                    mParam = m.Groups[2].Success ? int.Parse(m.Groups[2].Value) : -1,
                });
            }
            return sConsole;
        }

        /// <summary>Splices the console's list into every ending of every stage that rolls the touch team's.</summary>
        public static void Apply(List<StageInfo> theStages)
        {
            List<StoryData> aConsole = GetConsoleList();
            if (aConsole.Count == 0)
            {
                return;
            }
            foreach (StageInfo aStage in theStages)
            {
                foreach (List<StoryData> aText in aStage.mStoryText)
                {
                    int aCut = aText.FindIndex(d => d.mText == " ");
                    if (aCut < 0)
                    {
                        continue;
                    }
                    // (The " " line stays: the Credits screen starts its roll after it.)
                    aCut++;
                    aText.RemoveRange(aCut, aText.Count - aCut);
                    foreach (StoryData aLine in aConsole)
                    {
                        aText.Add(new StoryData { mText = aLine.mText, mParam = aLine.mParam });
                    }
                }
            }
        }
    }
}
#endif
