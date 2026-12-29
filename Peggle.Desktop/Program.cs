using System;
using System.IO;
using Sexy;

namespace Peggle.Desktop
{
    public static class Program
    {
        [STAThread]
        public static void Main(string[] args)
        {
            // Debug aid: scripted runs print what kills the game (otherwise it just closes).
            if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("SEXY_DEBUG_SCRIPT")))
            {
                AppDomain.CurrentDomain.UnhandledException += (_, e) => Console.WriteLine("[crash] " + e.ExceptionObject);
            }
            if (args.Length >= 2 && args[0] == "--test-levels")
            {
                TestLevels(args[1]);
                return;
            }
            if (args.Length >= 1 && args[0] == "--lan-selftest")
            {
                Environment.Exit(LanSelfTest() ? 0 : 1);
                return;
            }
            if (args.Length >= 2 && args[0] == "--dump-level")
            {
                DumpLevel(args[1]);
                return;
            }
            if (OperatingSystem.IsMacOS())
            {
                UseAppBundleContent();
            }
            // Debug aid: SEXY_STORAGE_DIR points saves/profiles at another folder (scripted test runs).
            string storage = Environment.GetEnvironmentVariable("SEXY_STORAGE_DIR") ?? GetDefaultStorageDir();
            Directory.CreateDirectory(storage);
            SetUpLevelPackFolders();
            Sexy.Main.AppFactory = game => new ThunderballApp(game);
            using (Sexy.Main game = new Sexy.Main())
            {
                game.applicationStoragePath = storage;
#if PEGGLE_CONSOLE
                game.Window.Title = "Peggle";
#elif PEGGLE_IPHONE
                game.Window.Title = "Peggle";
#else
                game.Window.Title = "Peggle HD";
#endif
                game.Run();
            }
        }

        /// <summary>The per-edition folder name used under the OS's application data folder.</summary>
#if PEGGLE_CONSOLE
        private const string SAVE_FOLDER_EDITION = "Console";
#elif PEGGLE_IPHONE
        private const string SAVE_FOLDER_EDITION = "iPhone";
#else
        private const string SAVE_FOLDER_EDITION = "HD";
#endif

        /// <summary>
        /// Where saves live when SEXY_STORAGE_DIR isn't set:
        /// <list type="bullet">
        /// <item>Windows: next to the executable, like the original PC release.</item>
        /// <item>macOS: ~/Library/Application Support/Peggle Enhanced/&lt;edition&gt;, as a .app bundle is read-only
        /// (and may run from a randomized, translocated path).</item>
        /// <item>Linux: $XDG_DATA_HOME (~/.local/share)/Peggle Enhanced/&lt;edition&gt;, as the install folder may be
        /// read-only (an AppImage always is). Saves already next to the executable keep being used.</item>
        /// </list>
        /// </summary>
        private static string GetDefaultStorageDir()
        {
            if (OperatingSystem.IsMacOS())
            {
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                    "Library", "Application Support", "Peggle Enhanced", SAVE_FOLDER_EDITION);
            }
            if (OperatingSystem.IsLinux() && !HasSaves(AppContext.BaseDirectory))
            {
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData,
                    Environment.SpecialFolderOption.Create), "Peggle Enhanced", SAVE_FOLDER_EDITION);
            }
            ImportOldSaves(AppContext.BaseDirectory);
            return AppContext.BaseDirectory;
        }

        /// <summary>
        /// Port addition: where custom level packs (.pak) are found (CustomLevelPacks); the first folder is
        /// created so it's there to drop packs into. Shared by both editions.
        /// <list type="bullet">
        /// <item>Windows: "levelpacks" next to the executable.</item>
        /// <item>macOS: ~/Library/Application Support/Peggle Enhanced/levelpacks (a .app bundle is read-only).</item>
        /// <item>Linux: $XDG_DATA_HOME (~/.local/share)/Peggle Enhanced/levelpacks, and also "levelpacks" next to
        /// the executable when that folder exists (portable installs).</item>
        /// </list>
        /// SEXY_LEVELPACKS_DIR replaces them with one folder.
        /// </summary>
        private static void SetUpLevelPackFolders()
        {
            string anOverride = Environment.GetEnvironmentVariable("SEXY_LEVELPACKS_DIR");
            string aBesideExe = Path.Combine(AppContext.BaseDirectory, "levelpacks");
            if (!string.IsNullOrEmpty(anOverride))
            {
                CustomLevelPacks.sFolders.Add(anOverride);
            }
            else if (OperatingSystem.IsMacOS())
            {
                CustomLevelPacks.sFolders.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                    "Library", "Application Support", "Peggle Enhanced", "levelpacks"));
            }
            else if (OperatingSystem.IsLinux())
            {
                CustomLevelPacks.sFolders.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData,
                    Environment.SpecialFolderOption.Create), "Peggle Enhanced", "levelpacks"));
                if (Directory.Exists(aBesideExe))
                {
                    CustomLevelPacks.sFolders.Add(aBesideExe);
                }
            }
            else
            {
                CustomLevelPacks.sFolders.Add(aBesideExe);
            }
            try
            {
                Directory.CreateDirectory(CustomLevelPacks.sFolders[0]);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
            }
        }

        /// <summary>
        /// In a macOS .app the game data lives in Contents/Resources/Content (codesign rejects data folders such
        /// as en.lproj next to the executable in Contents/MacOS); a plain build keeps it next to the executable.
        /// </summary>
        private static void UseAppBundleContent()
        {
            string aBundleContent = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "Resources", "Content"));
            if (!Directory.Exists(Path.Combine(AppContext.BaseDirectory, "Content")) && Directory.Exists(aBundleContent))
            {
                ContentFS.Root = aBundleContent;
            }
        }

        /// <summary>Whether a folder holds the game's saves (registry and/or profiles).</summary>
        private static bool HasSaves(string theDir)
        {
            return File.Exists(Path.Combine(theDir, "registry.txt")) || Directory.Exists(Path.Combine(theDir, "userdata"));
        }

        /// <summary>
        /// Earlier builds saved to %AppData%\PeggleClassic. If the install folder has no saves yet,
        /// those are copied over (the old folder is left as it was).
        /// </summary>
        private static void ImportOldSaves(string theDir)
        {
            string oldDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "PeggleClassic");
            if (!Directory.Exists(oldDir) || HasSaves(theDir))
            {
                return;
            }
            try
            {
                foreach (string file in Directory.GetFiles(oldDir, "*", SearchOption.AllDirectories))
                {
                    string target = Path.Combine(theDir, Path.GetRelativePath(oldDir, file));
                    Directory.CreateDirectory(Path.GetDirectoryName(target));
                    File.Copy(file, target, false);
                }
            }
            catch (Exception e)
            {
                Console.WriteLine("Could not import saves from " + oldDir + ": " + e.Message);
            }
        }

        /// <summary>Debug aid: lists each object of a level file with its position, brick shape, flags and mover.</summary>
        private static void DumpLevel(string theFile)
        {
            PhysObj.mFastLoad = true;
            var objs = new System.Collections.Generic.List<PhysObj>();
            Board.LoadLevelBase(File.ReadAllBytes(theFile), objs);
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            foreach (PhysObj obj in objs)
            {
                string anExtra = "";
                if (obj is Brick aBrick)
                {
                    anExtra = string.Format(inv, " type {0} angle {1} sweep {2} inner {3} width {4} curve {5} rot {6} rotvel {7} mover {8} center {9},{10} offset {11},{12} anchorL {13} anchorR {14} tflip {15} corners {16}", aBrick.mBrickType, aBrick.mAngle, aBrick.mSweepAngle, aBrick.mInnerRadius, aBrick.mWidth, aBrick.mCurvePoints, aBrick.mRotation, aBrick.mRotVel, aBrick.mMover != null, aBrick.mCenterX, aBrick.mCenterY, aBrick.mOffsetX, aBrick.mOffsetY, aBrick.mAnchorLeft, aBrick.mAnchorRight, aBrick.mTextureFlip, string.Join(".", aBrick.mCorners));
                }
                anExtra += string.Format(inv, " | flags col{0} vis{1} mov{2} bg{3} base{4} f29{5} sort{6} stop{7} fg{8} dfloat{9} f30{10} shadow{11} sub{12} flip{13} bouncy{14} rolly{15} img'{16}' logic'{17}' id'{18}' peg{19}",
                    obj.mCollidable ? 1 : 0, obj.mVisible ? 1 : 0, obj.mMoving ? 1 : 0, obj.mBackground ? 1 : 0, obj.mBaseObject ? 1 : 0, obj.mFlag29 ? 1 : 0, obj.mDrawSort ? 1 : 0, obj.mBallStopReset ? 1 : 0,
                    obj.mForeground ? 1 : 0, obj.mDrawFloat ? 1 : 0, obj.mFlag30 ? 1 : 0, obj.mShadow ? 1 : 0, obj.mSubId, obj.mFlipperFlags, obj.mBouncy, obj.mRolly, obj.mImageName, obj.mLogic, obj.mId, obj.mPegInfo != null ? 1 : 0);
                if (obj is Poly aPoly)
                {
                    aPoly.EnsureLines();
                    var aPts = new System.Collections.Generic.List<string>();
                    foreach (Line aLine in aPoly.mLines)
                    {
                        aPts.Add(string.Format(inv, "{0},{1}", aLine.mX1, aLine.mY1));
                    }
                    anExtra += " | lines " + string.Join(";", aPts);
                }
                Mover m = obj.mMover;
                if (m != null)
                {
                    anExtra += string.Format(inv, " | mover type {0} anchor {1},{2} period {3} toff {4} r1 {5} phase {6} moverot {7} r2 {8} p1 {9}/{10} p2 {11}/{12} maxang {13} rot {14} baserot {15} pos {16},{17}",
                        m.mType, m.mAnchorX, m.mAnchorY, m.mPeriod, m.mTimeOffset, m.mRadius1, m.mPhase, m.mMoveRotation, m.mRadius2, m.mPause1, m.mPhase1, m.mPause2, m.mPhase2, m.mMaxAngle, m.mRotation, m.mBaseRotation, m.mX, m.mY);
                }
                Console.WriteLine(obj.GetType().Name + " " + obj.GetXPos().ToString(inv) + " " + obj.GetYPos().ToString(inv) + anExtra);
            }
        }

        /// <summary>
        /// Debug aid (LAN Duel): a host and a client in this one process, over loopback: the beacon is heard, the client
        /// connects, the handshake passes, a duel message crosses each way, and the client's leave reaches the host.
        /// </summary>
        private static bool LanSelfTest()
        {
            bool Wait(Func<bool> theDone, LanDuelSession[] theSessions, int theMs = 8000)
            {
                var aWatch = System.Diagnostics.Stopwatch.StartNew();
                while (!theDone())
                {
                    foreach (LanDuelSession aSession in theSessions)
                    {
                        aSession.Update();
                    }
                    if (aWatch.ElapsedMilliseconds > theMs)
                    {
                        return false;
                    }
                    System.Threading.Thread.Sleep(10);
                }
                return true;
            }
            bool Check(bool theOk, string theStep)
            {
                Console.WriteLine((theOk ? "ok   " : "FAIL ") + theStep);
                return theOk;
            }
            using var aBrowser = new Sexy.Net.LanDiscovery.Browser();
            LanDuelSession aHost = LanDuelSession.Host("HostPlayer");
            if (!Check(aHost.mState == LanDuelSession.State.Hosting, "host listening on port " + aHost.HostPort + " " + aHost.mError))
            {
                return false;
            }
            LanDuelSession.FoundHost aFound = null;
            bool aHeard = Wait(() =>
            {
                foreach (var anInfo in aBrowser.GetHosts())
                {
                    var aRead = LanDuelSession.ReadBeacon(anInfo);
                    if (aRead != null && aRead.mInfo.mPort == aHost.HostPort)
                    {
                        aFound = aRead;
                    }
                }
                return aFound != null;
            }, new[] { aHost }, 4000);
            Check(aHeard, "beacon heard" + (aHeard ? " from " + aFound.mInfo.mAddress + " (" + aFound.mName + ", v" + aFound.mVersion + ", compatible " + aFound.mCompatible + ")"
                : " (blocked broadcast is not fatal: joining by address still works)" + (aBrowser.mError != null ? ": " + aBrowser.mError : "")));
            LanDuelSession aClient = LanDuelSession.Join("ClientPlayer", "127.0.0.1", aHost.HostPort);
            LanDuelSession[] aBoth = { aHost, aClient };
            if (!Check(Wait(() => aHost.mState == LanDuelSession.State.Connected && aClient.mState == LanDuelSession.State.Connected, aBoth),
                "handshake: host sees '" + aHost.mPeerName + "', client sees '" + aClient.mPeerName + "' " + aHost.mError + aClient.mError))
            {
                return false;
            }
            aClient.Send(LanDuelSession.TYPE_GAME, w => w.Write("ping from client"));
            aHost.Send(LanDuelSession.TYPE_GAME + 1, w => w.Write(12345));
            Sexy.Net.LanMessage aAtHost = null, aAtClient = null;
            bool aExchanged = Wait(() =>
            {
                aAtHost ??= aHost.Poll();
                aAtClient ??= aClient.Poll();
                return aAtHost != null && aAtClient != null;
            }, aBoth);
            if (!Check(aExchanged && aAtHost.Reader().ReadString() == "ping from client" && aAtClient.Reader().ReadInt32() == 12345, "messages both ways"))
            {
                return false;
            }
            aClient.Leave("Client left.");
            bool aLeft = Wait(() => { aHost.Poll(); return aHost.mState == LanDuelSession.State.Closed; }, new[] { aHost });
            if (!Check(aLeft && aHost.mError == "Client left.", "leave reaches the host: '" + aHost.mError + "'"))
            {
                return false;
            }
            Console.WriteLine("LAN self-test passed");
            return true;
        }

        /// <summary>Debug aid: parses every level file in a folder and reports object counts or errors.</summary>
        private static void TestLevels(string theDir)
        {
            PhysObj.mFastLoad = true;
            int lastClass = 0;
            PhysObj.mDebugFactoryHook = c => lastClass = c;
            int ok = 0;
            foreach (string file in Directory.GetFiles(theDir, "*.dat"))
            {
                try
                {
                    var objs = new System.Collections.Generic.List<PhysObj>();
                    Board.LoadLevelBase(File.ReadAllBytes(file), objs);
                    var counts = new System.Collections.Generic.SortedDictionary<string, int>();
                    foreach (PhysObj obj in objs)
                    {
                        string key = obj.GetType().Name;
                        counts[key] = counts.TryGetValue(key, out int c) ? c + 1 : 1;
                    }
                    Console.WriteLine(Path.GetFileName(file) + ": " + string.Join(", ", counts));
                    ok++;
                }
                catch (Exception e)
                {
                    Console.WriteLine(Path.GetFileName(file) + ": FAILED (last class " + lastClass + ") " + e.GetType().Name + " " + e.Message);
                }
            }
            Console.WriteLine(ok + " ok");
        }
    }
}
