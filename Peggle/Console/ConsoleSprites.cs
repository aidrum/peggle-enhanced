#if PEGGLE_CONSOLE
using System.Collections.Generic;

namespace Sexy
{
    /// <summary>
    /// Port addition (Console edition): gameplay sprites use XBLA/PS3 art, with PC Nights pegs and bricks.
    /// The shared code binds HD ids
    /// (Res.IMAGE_BALLPEG0...); ResourceManager.sImageOverride hands out the console art for those ids instead,
    /// from ConsoleRes. Only art drawn in board space is swapped: with SexyUtil.gPhysicalDisplayHeight at 600 the
    /// board draws one pixel per PC unit, the console art's own scale. The HUD, frame, dialogs and menus keep their
    /// HD ids until their console screens replace them (their HD layouts place HD-size art).
    ///
    /// HD cuts the peg and brick sheets into one image per cel. The PC Nights overrides keep eight-row sheets:
    /// mType - 1 (unlit), mType + 3 (lit), matching the shared ids directly. PS3's extra fifth row is unused.
    /// The large pegs (*_LARGE) retain iPad HD art for zoom and the High Quality Pegs option.
    /// </summary>
    public static class ConsoleSprites
    {
        /// <summary>HD id: (console id, cel or -1 for the whole image).</summary>
        private static readonly Dictionary<string, (string, int)> sMap = BuildMap();

        private static readonly Dictionary<string, Image> sCels = new Dictionary<string, Image>();

        /// <summary>The console images handed out for HD ids: already at board scale (see PhysObj.PushHDArtScale).</summary>
        private static readonly HashSet<Image> sConsoleArt = new HashSet<Image>();

        public static bool IsConsoleArt(Image theImage)
        {
            lock (sConsoleArt)
            {
                return sConsoleArt.Contains(theImage);
            }
        }

        private static Image Mark(Image theImage)
        {
            if (theImage != null)
            {
                lock (sConsoleArt)
                {
                    sConsoleArt.Add(theImage);
                }
            }
            return theImage;
        }

        /// <summary>
        /// Port addition: after ConsoleRes dropped theConsoleIds (a language change), forgets the cels cut from them and
        /// returns the HD ids handed those images, whose Res fields need extracting again.
        /// </summary>
        public static List<string> Forget(HashSet<string> theConsoleIds)
        {
            List<string> anHdIds = new List<string>();
            foreach (KeyValuePair<string, (string, int)> aPair in sMap)
            {
                if (theConsoleIds.Contains(aPair.Value.Item1))
                {
                    anHdIds.Add(aPair.Key);
                }
            }
            lock (sCels)
            {
                List<string> aStale = new List<string>();
                foreach (string aKey in sCels.Keys)
                {
                    if (theConsoleIds.Contains(aKey.Substring(0, aKey.LastIndexOf('#'))))
                    {
                        aStale.Add(aKey);
                    }
                }
                foreach (string aKey in aStale)
                {
                    sCels.Remove(aKey);
                }
            }
            return anHdIds;
        }

        /// <summary>Hooks the swap into the resource manager (once, at startup).</summary>
        public static void Init()
        {
            ResourceManager.sImageOverride = GetOverride;
            // The HD art this edition never draws isn't in its build (Directory.Build.props ConsoleHDExclude); the
            // shared code still loads the groups holding it, which then leave those images null.
            ResourceManager.sAllowMissingFiles = true;
            // The fonts too: the console's PC-size ones under the same ids (the board and screens are at that scale).
            ResourceManager.sFontOverride = ConsoleRes.GetFontById;
        }

        private static Dictionary<string, (string, int)> BuildMap()
        {
            Dictionary<string, (string, int)> aMap = new Dictionary<string, (string, int)>();
            // The same id on both.
            foreach (string anId in new[]
            {
                "ALPHABALL", "BALL", "BALLSHADOW", "BONUSGLOW", "BONUSGLOW_BLUE", "BONUSGLOW_GREEN", "BONUSHALO", "BUBBLES",
                "CATCHERGLOW", "CIRCLE", "EMBER", "FEVERGLOWSTAR", "FEVERRAINBOW", "FEVERRAY", "FEVERSTAR_BLUE",
                "FEVERSTAR_GREEN", "FEVERSTAR_RED", "FEVERTRAIL", "FIREBALL", "FIREBALLFIRE", "FLAMETRAIL", "FLECK", "FLOWER",
                "GUIDEARROW", "GUIDEHIT", "GUIDEPOINT", "GUIDERECT", "GUIDERECT2", "HAT", "LIGHTNING_BACK",
                "LIGHTNING_BALLSPARK", "LIGHTNING_FRONT", "LIGHTNING_FRONT_SMALL", "LIGHTNING_ROD", "LIGHTNING_ROD_ON",
                "LIGHTNING_ROD_RING_BACK", "LIGHTNING_ROD_RING_FRONT", "LIGHTNING_ROD_ZAP", "LIGHTNING_SPARK", "MAGICHAT",
                "PYRAMIDBALL", "PYRAMIDRAY", "SMOKE", "SPACEBUBBLE", "SPACEBURST", "SPACEHALO", "SPACESTAR", "SPARKLE",
                "SPOOKYEYES", "SPOOKYGHOST", "SPOOKYPOOF1", "SPOOKYPOOF2", "SPOOKYTRAIL", "STREAK", "YINYANG",
                "XFEVER", "XFEVERGLOW", "FEVERCAM", "JIMMY", "JIMMYSPEECH",
                // The free-ball coin and the fever score plaque (PC-size art, drawn in board units).
                "COINHEADS", "COINTAILS", "COINHILIGHT", "FEVERSCORE", "FEVERSCORETOP",
            })
            {
                aMap["IMAGE_" + anId] = ("IMAGE_" + anId, -1);
            }
            // The dialog frame, buttons and widgets: the console's dialogs are the PC ones (ThunderDialog with its
            // image-box frame and three-state buttons), laid out at the console's (PC) scale.
            foreach (string anId in new[]
            {
                "DLG_DIALOGBOX", "DLG_BUTTON1", "DLG_BUTTON2", "DLG_BUTTON3", "DLG_SLIDER", "DLG_SLIDERHILIGHT", "DLG_SLIDERORB",
                "DLG_TEXTBOX", "DLG_SELECTORFRAME", "DLG_BLUEFRAME", "DLG_TEXTRECT",
            })
            {
                aMap["IMAGE_" + anId] = ("IMAGE_" + anId, -1);
            }
            // The loader (the PC one, drawn in PC units at the console origin).
            foreach (string anId in new[]
            {
                "LOAD_BACK", "LOAD_HILL", "LOAD_LOGO", "LOAD_SHADOW", "LOAD_SUNHEAD", "LOAD_LIGHTS", "LOAD_OVERLAY", "LOAD_BALL",
                "LOAD_TM", "LOAD_PLAYNOW",
            })
            {
                aMap["IMAGE_" + anId] = ("IMAGE_" + anId, -1);
            }
            aMap["IMAGE_LOAD_SUNGLOW_LOAD"] = ("IMAGE_SUNGLOW", -1);
            for (int i = 1; i <= 6; i++)
            {
                aMap["IMAGE_CHR_NIGHTS_PARTICLE" + i] = ("IMAGE_CHR_PARTICLE" + i, -1);
            }
            // Nights trophy-room art, including its shared speech bubbles and reveal effects.
            foreach (string aName in new[] { "TROPHYROOM_SCREEN", "CURTAIN", "CURTAIN_L", "CURTAIN_R", "PARTICLE_WHITE_MED_ROUND",
                "MASTER1", "MASTER2", "MASTER3", "ADV", "HOLE", "TABLE_BOTTOM", "SPOTLIGHT", "EXIT_BUTTON", "SPARKLE",
                "SPEECH_BR", "SPEECH_BL", "SPEECH_B", "SPEECH_BP", "SPEECH_C", "SPEECH_L", "SPEECH_R", "SPEECH_LP",
                "SPEECH_RP", "SPEECH_T", "SPEECH_TL", "SPEECH_TP", "SPEECH_TR", "PARTICLE1", "PARTICLE2", "PARTICLE3",
                "PARTICLE4", "PARTICLE5", "PARTICLE6" })
                aMap["IMAGE_TR_NIGHTS_" + aName] = ("IMAGE_TROPHY_" + aName, -1);
            for (int i = 1; i <= 11; i++)
            {
                aMap[$"IMAGE_TR_NIGHTS_PORTRAIT_{i:00}"] = ("IMAGE_TROPHY_PORTRAIT_" + i, -1);
                aMap[$"IMAGE_TR_NIGHTS_PORTRAIT_HIDDEN_{i:00}"] = ("IMAGE_TROPHY_PORTRAIT_HIDDEN_" + i, -1);
            }
            aMap["IMAGE_STORY_TROPHYREVEAL"] = ("IMAGE_MM_TROPHYREVEAL", -1);
            // HD renamed these with numeric prefixes.
            aMap["IMAGE_01_PULSE_NORMAL"] = ("IMAGE_PULSE_NORMAL", -1);
            aMap["IMAGE_02_PULSE_GOAL"] = ("IMAGE_PULSE_GOAL", -1);
            aMap["IMAGE_03_PULSE_SCORE"] = ("IMAGE_PULSE_SCORE", -1);
            aMap["IMAGE_04_PULSE_POWERUP"] = ("IMAGE_PULSE_POWERUP", -1);
            aMap["IMAGE_05_PULSE2_POWERUP"] = ("IMAGE_PULSE2_POWERUP", -1);
            string[] aBonus = { "100000", "50000", "25000", "10000", "5000" };
            for (int i = 0; i < aBonus.Length; i++)
            {
                aMap[$"IMAGE_BONUS_{i:00}_{aBonus[i]}LIGHT"] = ($"IMAGE_BONUS{aBonus[i]}LIGHT", -1);
                aMap[$"IMAGE_BONUS_{i + 5:00}_{aBonus[i]}"] = ($"IMAGE_BONUS{aBonus[i]}", -1);
            }
            // User choice: PC Nights pegs/bricks. Their eight-row sheets have the same four
            // normal/four lit ordering as the shared HD ids (the console sheets had a fifth colour).
            aMap["IMAGE_TINYBLUERIBBON"] = ("IMAGE_TINYBLUERIBBON", -1);
            aMap["IMAGE_TINYACEDRIBBON"] = ("IMAGE_TINYACED", -1);
            for (int i = 0; i < 8; i++)
            {
                int aCel = i;
                aMap["IMAGE_BALLPEG" + i] = ("IMAGE_BALLPEG", aCel);
                aMap["IMAGE_BALLPEGCB" + i] = ("IMAGE_BALLPEGCB", aCel);
                aMap["IMAGE_BRICK" + i] = ("IMAGE_BRICK", aCel);
                aMap["IMAGE_BRICKCB" + i] = ("IMAGE_BRICKCB", aCel);
            }
            return aMap;
        }

        [System.ThreadStatic] private static bool sBypass;

        private static readonly Dictionary<string, Image> sHDImages = new Dictionary<string, Image>();

        /// <summary>
        /// Port addition: the edition's own (HD) image for an id the console art replaces, e.g. the HD bricks for
        /// High Quality Pegs (pegs have *_LARGE ids for that; bricks don't). Null when it isn't loaded.
        /// </summary>
        public static Image GetHDImage(string theId)
        {
            lock (sHDImages)
            {
                if (sHDImages.TryGetValue(theId, out Image aKnown))
                {
                    return aKnown;
                }
            }
            // Loaded outside the lock (as ConsoleRes does): a texture made off the game thread waits for it.
            Image anImage;
            sBypass = true;
            try
            {
                anImage = GlobalStaticVars.gSexyAppBase.mResourceManager.GetAtlasImageThrow(theId);
            }
            catch (System.Exception)
            {
                anImage = null;
            }
            finally
            {
                sBypass = false;
            }
            lock (sHDImages)
            {
                if (sHDImages.TryGetValue(theId, out Image aWinner))
                {
                    return aWinner;
                }
                if (anImage != null)
                {
                    sHDImages[theId] = anImage;
                }
                return anImage;
            }
        }

        /// <summary>The console art for an HD id, or null to keep the HD resource.</summary>
        public static Image GetOverride(string theId)
        {
            if (sBypass)
            {
                return null;
            }
            if (!sMap.TryGetValue(theId, out (string, int) anEntry))
            {
                // The bucket: HD's art is cut for its 1024x768 board, 1.28 times the board space the console draws
                // in; the console's own (images/levels/catcher*, loaded by name) is at that scale.
                if (theId.StartsWith("IMAGE_LEVEL_CATCHER"))
                {
                    return Mark(ConsoleRes.GetImageByPath("images/levels/" + theId.Substring("IMAGE_LEVEL_".Length).ToLowerInvariant()));
                }
                return null;
            }
            (string aConsoleId, int aCel) = anEntry;
            Image aSheet = ConsoleRes.GetImage(aConsoleId);
            if (aSheet == null || aCel < 0)
            {
                return Mark(aSheet);
            }
            lock (sCels)
            {
                string aKey = aConsoleId + "#" + aCel;
                if (!sCels.TryGetValue(aKey, out Image aCelImage))
                {
                    TRect r = aSheet.GetCelRect(aCel);
                    aCelImage = new Image(aSheet, aSheet.mS + r.mX, aSheet.mT + r.mY, r.mWidth, r.mHeight);
                    sCels[aKey] = aCelImage;
                }
                return Mark(aCelImage);
            }
        }
    }
}
#endif
