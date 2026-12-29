using System;
using System.Collections.Generic;
using System.Text;

namespace Sexy
{
    /// <summary>
    /// Port addition (Console edition): the XBLA/PS3 art, by its original resource id (IMAGE_IP_BJORN_TOP...).
    /// tools/convert_console_assets.py writes it in the per-resolution layout (images/1280x720/..., fonts/1280x720/...,
    /// like HD's 1024x768) with an index, properties/1280x720/resources.txt ("GROUP ID path cols rows" per image,
    /// path being the content path). The edition's code (the console screens, frame and gutters)
    /// asks for images here; the HD resource maps and Res stay as they are for the shared code.
    /// Images load on first use and stay loaded; UnloadGroup frees a group's.
    /// Thread-safe: the loading thread reaches it through the resource overrides (ConsoleSprites) while the game
    /// thread draws with it. The tables are under sLock, but nothing loads while holding it: a texture made off the
    /// game thread waits for that thread (MonoGame runs GL work there), which could be waiting on the lock. Two
    /// threads loading the same entry at once each load it; the first to finish is kept, the other disposed.
    /// </summary>
    public static class ConsoleRes
    {
        private class Entry
        {
            public string mGroup;

            public string mPath;

            public int mCols;

            public int mRows;

            public AnimType mAnimType;

            public int mFrameDelay = 1;

            public List<int> mPerFrameDelay;

            public Image mImage;

            /// <summary>The files mImage was loaded from, its colour and its mask (ResolvedFiles: "&lt;lang&gt;.lproj" ones when localized).</summary>
            public string mResolved;
        }

        /// <summary>
        /// The colour file and the alpha mask an image path loads, as one key: a language can localize the mask alone
        /// (the Fever Score plaque's top is the English colour under the pak's lettering mask).
        /// </summary>
        private static string ResolvedFiles(string thePath)
        {
            return ContentFS.ResolveImage(thePath) + "|" + ImageFileLoader.FindAlphaMask(thePath);
        }

        private static readonly object sLock = new object();

        /// <summary>Sets an image's cel grid and, for an animated one, its AnimInfo (as ResourceManager does for its images).</summary>
        private static void ApplyEntry(Entry theEntry, Image anImage)
        {
            anImage.mNumCols = theEntry.mCols;
            anImage.mNumRows = theEntry.mRows;
            if (theEntry.mAnimType != AnimType.AnimType_None)
            {
                anImage.mAnimInfo = new AnimInfo();
                anImage.mAnimInfo.mAnimType = theEntry.mAnimType;
                anImage.mAnimInfo.mFrameDelay = theEntry.mFrameDelay;
                anImage.mAnimInfo.mPerFrameDelay = theEntry.mPerFrameDelay != null ? new List<int>(theEntry.mPerFrameDelay) : new List<int>();
                anImage.mAnimInfo.mFrameMap = new List<int>(anImage.mAnimInfo.mPerFrameDelay);
                anImage.mAnimInfo.Compute(Math.Max(theEntry.mCols, theEntry.mRows), 0, 0);
            }
        }

        /// <summary>The resolution folder of the console art.</summary>
        public const string Resolution = "1280x720";

        private static Dictionary<string, Entry> sEntries;

        private static readonly Dictionary<string, ImageFont> sFonts = new(StringComparer.OrdinalIgnoreCase);

        public static ImageFont GetFont(string theName)
        {
            lock (sLock)
            {
                if (sFonts.TryGetValue(theName, out ImageFont aKnown))
                {
                    return aKnown;
                }
            }
            ImageFont aFont = new ImageFont(GlobalStaticVars.gSexyAppBase, ResPath("fonts/" + theName + ".txt"));
            if (!aFont.mFontData.mInitialized)
            {
                aFont.Dispose();
                return null;
            }
            lock (sLock)
            {
                if (!sFonts.TryGetValue(theName, out ImageFont aWinner))
                {
                    sFonts.Add(theName, aFont);
                    return aFont;
                }
                aFont.Dispose();
                return aWinner;
            }
        }

        /// <summary>
        /// The console resources.xml fonts: id (without FONT_) to its descriptor and the tag its layers need. The
        /// HD fonts of the same ids are these at the HD scale; FONT_CAPTION and the coloured OVERLOAD24GRAD_* the
        /// console doesn't have.
        /// </summary>
        private static readonly Dictionary<string, (string, string)> sFontIds = new(StringComparer.OrdinalIgnoreCase)
        {
            { "BALLSLEFT", ("overload32", null) },
            { "BONK", ("bonk60", null) },
            { "BUTTON", ("button12", null) },
            { "LEVELUP", ("levelup", null) },
            { "OVERLOAD10", ("overload10", null) },
            { "OVERLOAD10OUTLINE", ("overload10", "Outline") },
            { "OVERLOAD12", ("overload12", null) },
            { "OVERLOAD12OUTLINE", ("overload12", "Outline") },
            { "OVERLOAD16", ("overload16", null) },
            { "OVERLOAD16OUTLINE", ("overload16", "Outline") },
            { "OVERLOAD16OUTLINE2", ("overload16", "Outline2") },
            { "OVERLOAD24", ("overload24", null) },
            { "OVERLOAD24GRAD1", ("overload24", "font1") },
            { "OVERLOAD24GRAD2", ("overload24", "font2") },
            { "OVERLOAD24OUTLINE", ("overload24", "outline") },
            { "OVERLOADMONO10", ("ocraextended9fat", null) },
            { "OVERLOADMONO12", ("overloadmono12", null) },
            { "PLAIN", ("neosansmedium12", null) },
            { "PLAIN2", ("italianoldstylemt13", null) },
            { "PLAIN2BIG", ("italianoldstylemt17", null) },
            { "PLAIN2BIGOUTLINE", ("italianoldstylemt17", "Outline") },
            { "PLAIN2OUTLINE", ("italianoldstylemt13", "Shadow") },
            { "PLAINOUTLINE", ("neosansmedium12", "Outline") },
            { "SCORE_DISP", ("overload18", null) },
            { "SMALL", ("tahoma8", null) },
            { "SMALLMONO", ("courierfinaldraft8", null) },
            { "SMALL_DISP", ("overload11", null) },
            { "STAGE", ("neosansmedium14", null) },
        };

        private static readonly Dictionary<string, ImageFont> sFontsById = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>A console font by its resource id ("FONT_SCORE_DISP" or "SCORE_DISP"), with its tag; null when the console has none.</summary>
        public static ImageFont GetFontById(string theId)
        {
            string anId = theId.StartsWith("FONT_", StringComparison.OrdinalIgnoreCase) ? theId.Substring(5) : theId;
            lock (sLock)
            {
                if (sFontsById.TryGetValue(anId, out ImageFont aFont))
                {
                    return aFont;
                }
            }
            if (!sFontIds.TryGetValue(anId, out (string, string) aDef))
            {
                return null;
            }
            ImageFont aBase = GetFont(aDef.Item1);
            if (aBase != null && aDef.Item2 != null)
            {
                aBase = new ImageFont(aBase);
                aBase.AddTag(aDef.Item2);
            }
            lock (sLock)
            {
                // (A tagged copy that lost the race shares the base's data; it's just dropped.)
                if (sFontsById.TryGetValue(anId, out ImageFont aWinner))
                {
                    return aWinner;
                }
                sFontsById[anId] = aBase;
                return aBase;
            }
        }

        /// <summary>A console path ("images/trophy/bjornpic") in the per-resolution layout ("images/1280x720/trophy/bjornpic").</summary>
        public static string ResPath(string thePath)
        {
            string aPath = thePath.Replace('\\', '/').ToLowerInvariant();
            int aSlash = aPath.IndexOf('/');
            return aSlash < 0 ? aPath + "/" + Resolution : aPath.Substring(0, aSlash) + "/" + Resolution + aPath.Substring(aSlash);
        }

        /// <summary>Reads the index once; call with sLock held.</summary>
        private static void EnsureIndex()
        {
            if (sEntries != null)
            {
                return;
            }
            sEntries = new Dictionary<string, Entry>(StringComparer.OrdinalIgnoreCase);
            // The console's own index (Console edition), then the LAN screens' (Content.Shared, every edition).
            ReadIndex("properties/" + Resolution + "/resources.txt");
            ReadIndex("properties/" + Resolution + "/lan_resources.txt");
        }

        private static void ReadIndex(string theFile)
        {
            byte[] aData = ContentFS.Exists(theFile) ? ContentFS.ReadAllBytes(theFile) : null;
            if (aData == null)
            {
                return;
            }
            foreach (string aRawLine in Encoding.UTF8.GetString(aData).Split('\n'))
            {
                string aLine = aRawLine.TrimEnd('\r');
                if (aLine.Length == 0 || aLine[0] == '#')
                {
                    continue;
                }
                // GROUP ID path cols rows anim framedelay perframedelay, tab-separated (the path may hold spaces).
                string[] aParts = aLine.Split('\t');
                if (aParts.Length < 5)
                {
                    continue;
                }
                Entry anEntry = new Entry
                {
                    mGroup = aParts[0],
                    mPath = aParts[2],
                    mCols = int.TryParse(aParts[3], out int aCols) ? Math.Max(aCols, 1) : 1,
                    mRows = int.TryParse(aParts[4], out int aRows) ? Math.Max(aRows, 1) : 1,
                };
                if (aParts.Length > 6)
                {
                    anEntry.mAnimType = aParts[5] switch
                    {
                        "once" => AnimType.AnimType_Once,
                        "loop" => AnimType.AnimType_Loop,
                        "pingpong" => AnimType.AnimType_PingPong,
                        _ => AnimType.AnimType_None,
                    };
                    anEntry.mFrameDelay = int.TryParse(aParts[6], out int aDelay) ? Math.Max(aDelay, 1) : 1;
                    if (aParts.Length > 7 && aParts[7].Length != 0)
                    {
                        anEntry.mPerFrameDelay = new List<int>();
                        foreach (string aValue in aParts[7].Split(','))
                        {
                            anEntry.mPerFrameDelay.Add(int.TryParse(aValue, out int aFrame) ? aFrame : 0);
                        }
                    }
                }
                sEntries[aParts[1]] = anEntry;
            }
        }

        /// <summary>The image for theId (an original id such as "IMAGE_IP_BJORN_TOP"), or null when it isn't there.</summary>
        /// <summary>Debug aid: SEXY_RES_TRACE=file lists every console image asked for while a LAN session is up.</summary>
        private static readonly string sTrace = Environment.GetEnvironmentVariable("SEXY_RES_TRACE");
        private static readonly HashSet<string> sTraced = new HashSet<string>();

        private static void Trace(string theKey, Entry theEntry)
        {
            if (sTrace == null || LanParty.Session == null && LanDuel.Session == null) return;
            lock (sTraced)
            {
                if (sTraced.Add(theKey)) System.IO.File.AppendAllText(sTrace, theKey + " " + theEntry?.mPath + "\n");
            }
        }

        public static Image GetImage(string theId)
        {
            Entry anEntry;
            lock (sLock)
            {
                EnsureIndex();
                if (!sEntries.TryGetValue(theId, out anEntry))
                {
                    Trace(theId, null);
                    return null;
                }
                Trace(theId, anEntry);
                if (anEntry.mImage != null)
                {
                    return anEntry.mImage;
                }
            }
            return Load(anEntry);
        }

        /// <summary>Loads an entry's image outside sLock (see the class notes), keeping the first one made.</summary>
        private static Image Load(Entry theEntry)
        {
            string aResolved = ResolvedFiles(theEntry.mPath);
            Image anImage = GlobalStaticVars.gSexyAppBase.GetImage(theEntry.mPath, true);
            if (anImage == null)
            {
                return null;
            }
            ApplyEntry(theEntry, anImage);
            Image aWinner;
            lock (sLock)
            {
                if (theEntry.mImage == null)
                {
                    theEntry.mImage = anImage;
                    theEntry.mResolved = aResolved;
                    return anImage;
                }
                aWinner = theEntry.mImage;
            }
            anImage.Dispose();
            return aWinner;
        }

        /// <summary>An image by its original console path (e.g. "images/trophy/bjornpic", read from images/1280x720/trophy/),
        /// for art the original loads by name.</summary>
        public static Image GetImageByPath(string thePath, int theCols = 1, int theRows = 1)
        {
            string aKey = "path:" + thePath.ToLowerInvariant();
            Entry anEntry;
            lock (sLock)
            {
                EnsureIndex();
                if (!sEntries.TryGetValue(aKey, out anEntry))
                {
                    anEntry = new Entry { mGroup = "", mPath = ResPath(thePath), mCols = theCols, mRows = theRows };
                    sEntries[aKey] = anEntry;
                }
                Trace(aKey, anEntry);
                if (anEntry.mImage != null)
                {
                    return anEntry.mImage;
                }
            }
            return Load(anEntry);
        }

        /// <summary>Loads every image of a group now (e.g. "IP" before the board shows).</summary>
        public static void LoadGroup(string theGroup)
        {
            foreach (string anId in GetUnloadedImages(theGroup))
            {
                GetImage(anId);
            }
        }

        /// <summary>A snapshot for staged loading on the graphics thread.</summary>
        internal static List<string> GetUnloadedImages(string theGroup)
        {
            var result = new List<string>();
            lock (sLock)
            {
                EnsureIndex();
                foreach (KeyValuePair<string, Entry> pair in sEntries)
                    if (pair.Value.mImage == null && string.Equals(pair.Value.mGroup, theGroup, StringComparison.OrdinalIgnoreCase))
                        result.Add(pair.Key);
            }
            return result;
        }

        /// <summary>
        /// Port addition: after a language change, forgets the loaded images whose file is now another one (the new
        /// language's "&lt;lang&gt;.lproj" art, or the English after a localized one), so they load again on next use.
        /// They aren't disposed: screens and the HD resource ids may still hold them until they're rebuilt. Returns
        /// the ids (or "path:..." keys) dropped.
        /// </summary>
        public static HashSet<string> DropRelocalized()
        {
            var aDropped = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            lock (sLock)
            {
                EnsureIndex();
                foreach (KeyValuePair<string, Entry> aPair in sEntries)
                {
                    Entry anEntry = aPair.Value;
                    if (anEntry.mImage != null && !string.Equals(ResolvedFiles(anEntry.mPath), anEntry.mResolved, StringComparison.Ordinal))
                    {
                        anEntry.mImage = null;
                        anEntry.mResolved = null;
                        aDropped.Add(aPair.Key);
                    }
                }
            }
            return aDropped;
        }

        /// <summary>Frees a group's loaded images.</summary>
        public static void UnloadGroup(string theGroup)
        {
            var aFreed = new List<Image>();
            lock (sLock)
            {
                EnsureIndex();
                foreach (Entry anEntry in sEntries.Values)
                {
                    if (anEntry.mImage != null && string.Equals(anEntry.mGroup, theGroup, StringComparison.OrdinalIgnoreCase))
                    {
                        aFreed.Add(anEntry.mImage);
                        anEntry.mImage = null;
                    }
                }
            }
            foreach (Image anImage in aFreed)
            {
                anImage.Dispose();
            }
        }
    }
}
