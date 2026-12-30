using System;
using System.Collections.Concurrent;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace Sexy
{
    /// <summary>
    /// Port addition: the host's own file pickers, to open a file for reading (its bytes and file name) or to save
    /// bytes under a name the user picks. A platform host sets OpenHandler/SaveHandler (Android's document picker,
    /// iOS's UIDocumentPickerViewController); without one the desktop's own dialog is used: the common dialog on
    /// Windows, zenity or kdialog on Linux, AppleScript on macOS. The picker runs off the game thread, so the game
    /// keeps drawing; its result is handed back on the game thread by Update.
    /// </summary>
    /// <summary>Port addition: how a file picker ended.</summary>
    public enum FilePickResult
    {
        /// <summary>The user closed the picker without picking a file.</summary>
        Cancelled,

        /// <summary>The file was read or written.</summary>
        Done,

        /// <summary>A file was picked but couldn't be read or written (or the picker couldn't open).</summary>
        Failed,
    }

    public static class NativeFilePicker
    {
        /// <summary>
        /// Opens a file: the extension (".peggle") the picker should offer first, and the callback, given how it
        /// ended, the file's bytes and its name (no folder; null when not Done). May call back on any thread.
        /// </summary>
        public static Action<string, Action<FilePickResult, byte[], string>> OpenHandler;

        /// <summary>
        /// Saves a file: the suggested name ("Bob.peggle"), its bytes, and the callback, given how it ended. May
        /// call back on any thread.
        /// </summary>
        public static Action<string, byte[], Action<FilePickResult>> SaveHandler;

        private static readonly ConcurrentQueue<Action> sResults = new ConcurrentQueue<Action>();

        private static volatile bool sBusy;

        /// <summary>A picker is open (another can't be opened until it closes).</summary>
        public static bool IsBusy => sBusy;

        /// <summary>Runs the pickers' callbacks; call it every update, on the game thread.</summary>
        public static void Update()
        {
            while (sResults.TryDequeue(out Action aResult))
            {
                aResult();
            }
        }

        /// <summary>Picks a file to open; theDone (on the game thread) gets how it ended, its bytes and name. False if a picker is already open.</summary>
        public static bool Open(string theExtension, Action<FilePickResult, byte[], string> theDone)
        {
            if (sBusy)
            {
                return false;
            }
            sBusy = true;
            int aCalled = 0;
            Action<FilePickResult, byte[], string> aDone = (theResult, theData, theName) =>
            {
                if (Interlocked.Exchange(ref aCalled, 1) != 0)
                {
                    return;
                }
                sResults.Enqueue(() =>
                {
                    sBusy = false;
                    theDone(theResult, theResult == FilePickResult.Done ? theData : null, theResult == FilePickResult.Done ? theName : null);
                });
            };
            try
            {
                if (OpenHandler != null)
                {
                    OpenHandler(theExtension, aDone);
                }
                else
                {
                    RunOffThread(() =>
                    {
                        string aPath = DesktopPick(false, theExtension, null, out bool aFailed);
                        if (aPath == null)
                        {
                            aDone(aFailed ? FilePickResult.Failed : FilePickResult.Cancelled, null, null);
                            return;
                        }
                        try
                        {
                            aDone(FilePickResult.Done, File.ReadAllBytes(aPath), Path.GetFileName(aPath));
                        }
                        catch (Exception e)
                        {
                            Debug.Log(DebugType.Error, "Could not read " + aPath + ": " + e.Message);
                            aDone(FilePickResult.Failed, null, null);
                        }
                    });
                }
            }
            catch (Exception e)
            {
                Debug.Log(DebugType.Error, "File picker failed: " + e.Message);
                aDone(FilePickResult.Failed, null, null);
            }
            return true;
        }

        /// <summary>Saves theData under a name the user picks (theName suggested); theDone (on the game thread) gets how it ended. False if a picker is already open.</summary>
        public static bool Save(string theName, byte[] theData, Action<FilePickResult> theDone)
        {
            if (sBusy)
            {
                return false;
            }
            sBusy = true;
            int aCalled = 0;
            Action<FilePickResult> aDone = theResult =>
            {
                if (Interlocked.Exchange(ref aCalled, 1) != 0)
                {
                    return;
                }
                sResults.Enqueue(() =>
                {
                    sBusy = false;
                    theDone(theResult);
                });
            };
            try
            {
                if (SaveHandler != null)
                {
                    SaveHandler(theName, theData, aDone);
                }
                else
                {
                    RunOffThread(() =>
                    {
                        string aPath = DesktopPick(true, Path.GetExtension(theName), theName, out bool aFailed);
                        if (aPath == null)
                        {
                            aDone(aFailed ? FilePickResult.Failed : FilePickResult.Cancelled);
                            return;
                        }
                        try
                        {
                            File.WriteAllBytes(aPath, theData);
                            aDone(FilePickResult.Done);
                        }
                        catch (Exception e)
                        {
                            Debug.Log(DebugType.Error, "Could not write " + aPath + ": " + e.Message);
                            aDone(FilePickResult.Failed);
                        }
                    });
                }
            }
            catch (Exception e)
            {
                Debug.Log(DebugType.Error, "File picker failed: " + e.Message);
                aDone(FilePickResult.Failed);
            }
            return true;
        }

        /// <summary>The Windows common dialog needs a single-threaded apartment of its own; the others just block a thread.</summary>
        private static void RunOffThread(Action theWork)
        {
            if (OperatingSystem.IsWindows())
            {
                sGameWindow = GetForegroundWindow();
            }
            Thread aThread = new Thread(() => theWork()) { IsBackground = true, Name = "FilePicker" };
            if (OperatingSystem.IsWindows())
            {
                aThread.SetApartmentState(ApartmentState.STA);
            }
            aThread.Start();
        }

        /// <summary>The desktop's dialog: the path picked, or null when cancelled (or there's no dialog to show).</summary>
        private static string DesktopPick(bool theSave, string theExtension, string theName, out bool theFailed)
        {
            theFailed = false;
            try
            {
                if (OperatingSystem.IsWindows())
                {
                    return WindowsPick(theSave, theExtension, theName);
                }
                if (OperatingSystem.IsMacOS())
                {
                    return MacPick(theSave, theName);
                }
                return LinuxPick(theSave, theExtension, theName);
            }
            catch (Exception e)
            {
                // (No dialog could be shown, e.g. Linux without zenity or kdialog.)
                Debug.Log(DebugType.Error, "File dialog failed: " + e.Message);
                theFailed = true;
                return null;
            }
        }

        // ---------------------------------------------------------------- Windows (comdlg32)

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct OPENFILENAME
        {
            public int lStructSize;
            public IntPtr hwndOwner;
            public IntPtr hInstance;
            public string lpstrFilter;
            public IntPtr lpstrCustomFilter;
            public int nMaxCustFilter;
            public int nFilterIndex;
            public IntPtr lpstrFile;
            public int nMaxFile;
            public IntPtr lpstrFileTitle;
            public int nMaxFileTitle;
            public string lpstrInitialDir;
            public string lpstrTitle;
            public int Flags;
            public short nFileOffset;
            public short nFileExtension;
            public string lpstrDefExt;
            public IntPtr lCustData;
            public IntPtr lpfnHook;
            public IntPtr lpTemplateName;
            public IntPtr pvReserved;
            public int dwReserved;
            public int FlagsEx;
        }

        [DllImport("comdlg32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool GetOpenFileNameW(ref OPENFILENAME theOfn);

        [DllImport("comdlg32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool GetSaveFileNameW(ref OPENFILENAME theOfn);

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        private const int OFN_OVERWRITEPROMPT = 0x2;
        private const int OFN_NOCHANGEDIR = 0x8;
        private const int OFN_PATHMUSTEXIST = 0x800;
        private const int OFN_FILEMUSTEXIST = 0x1000;
        private const int OFN_EXPLORER = 0x80000;

        /// <summary>The game's window (the foreground one when the picker was asked for), the dialog's owner: it stays on top of the game.</summary>
        private static IntPtr sGameWindow;

        private static string WindowsPick(bool theSave, string theExtension, string theName)
        {
            const int MAX_PATH = 4096;
            string anExt = (theExtension ?? "").TrimStart('.');
            string aFilter = anExt.Length > 0
                ? "Peggle Save (*." + anExt + ")\0*." + anExt + "\0" + (theSave ? "" : "Peggle Data (*.dat)\0*.dat\0") + "All Files (*.*)\0*.*\0\0"
                : "All Files (*.*)\0*.*\0\0";
            IntPtr aBuffer = Marshal.AllocHGlobal(MAX_PATH * 2);
            try
            {
                byte[] anInitial = new byte[MAX_PATH * 2];
                if (theName != null)
                {
                    byte[] aNameBytes = Encoding.Unicode.GetBytes(theName);
                    Array.Copy(aNameBytes, anInitial, Math.Min(aNameBytes.Length, anInitial.Length - 2));
                }
                Marshal.Copy(anInitial, 0, aBuffer, anInitial.Length);
                OPENFILENAME anOfn = new OPENFILENAME
                {
                    lStructSize = Marshal.SizeOf<OPENFILENAME>(),
                    hwndOwner = sGameWindow,
                    lpstrFilter = aFilter,
                    nFilterIndex = 1,
                    lpstrFile = aBuffer,
                    nMaxFile = MAX_PATH,
                    lpstrDefExt = anExt.Length > 0 ? anExt : null,
                    Flags = OFN_EXPLORER | OFN_NOCHANGEDIR | OFN_PATHMUSTEXIST |
                        (theSave ? OFN_OVERWRITEPROMPT : OFN_FILEMUSTEXIST),
                };
                bool anOk = theSave ? GetSaveFileNameW(ref anOfn) : GetOpenFileNameW(ref anOfn);
                return anOk ? Marshal.PtrToStringUni(aBuffer) : null;
            }
            finally
            {
                Marshal.FreeHGlobal(aBuffer);
            }
        }

        // ---------------------------------------------------------------- macOS (AppleScript)

        private static string MacPick(bool theSave, string theName)
        {
            string aScript = theSave
                ? "POSIX path of (choose file name with prompt \"Export Save Data\" default name \"" + EscapeAppleScript(theName) + "\")"
                : "POSIX path of (choose file with prompt \"Import Save Data\")";
            System.Diagnostics.ProcessStartInfo anInfo = new System.Diagnostics.ProcessStartInfo("osascript");
            anInfo.ArgumentList.Add("-e");
            anInfo.ArgumentList.Add(aScript);
            return RunForPath(anInfo);
        }

        private static string EscapeAppleScript(string theText)
        {
            return (theText ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"");
        }

        // ---------------------------------------------------------------- Linux (zenity, else kdialog)

        private static string LinuxPick(bool theSave, string theExtension, string theName)
        {
            string anExt = (theExtension ?? "").TrimStart('.');
            System.Diagnostics.ProcessStartInfo aZenity = new System.Diagnostics.ProcessStartInfo("zenity");
            aZenity.ArgumentList.Add("--file-selection");
            aZenity.ArgumentList.Add(theSave ? "--title=Export Save Data" : "--title=Import Save Data");
            if (theSave)
            {
                aZenity.ArgumentList.Add("--save");
                aZenity.ArgumentList.Add("--confirm-overwrite");
                aZenity.ArgumentList.Add("--filename=" + Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), theName ?? ""));
            }
            if (anExt.Length > 0)
            {
                aZenity.ArgumentList.Add("--file-filter=Peggle Save | *." + anExt + (theSave ? "" : " *.dat"));
                aZenity.ArgumentList.Add("--file-filter=All Files | *");
            }
            if (TryRun(aZenity, out string aPath))
            {
                return aPath;
            }
            System.Diagnostics.ProcessStartInfo aKDialog = new System.Diagnostics.ProcessStartInfo("kdialog");
            aKDialog.ArgumentList.Add(theSave ? "--getsavefilename" : "--getopenfilename");
            aKDialog.ArgumentList.Add(theSave
                ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), theName ?? "")
                : Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
            if (anExt.Length > 0)
            {
                aKDialog.ArgumentList.Add("*." + anExt + (theSave ? "" : " *.dat") + "|Peggle Save");
            }
            if (!TryRun(aKDialog, out aPath))
            {
                throw new InvalidOperationException("no file dialog program (zenity or kdialog) was found");
            }
            return aPath;
        }

        /// <summary>Runs a dialog program; false only when it couldn't be started (so another can be tried).</summary>
        private static bool TryRun(System.Diagnostics.ProcessStartInfo theInfo, out string thePath)
        {
            thePath = null;
            try
            {
                thePath = RunForPath(theInfo);
                return true;
            }
            catch (System.ComponentModel.Win32Exception)
            {
                return false;
            }
        }

        /// <summary>The program's first output line, the path picked; null when it was cancelled (a non-zero exit).</summary>
        private static string RunForPath(System.Diagnostics.ProcessStartInfo theInfo)
        {
            theInfo.UseShellExecute = false;
            theInfo.RedirectStandardOutput = true;
            theInfo.RedirectStandardError = true;
            using (System.Diagnostics.Process aProcess = System.Diagnostics.Process.Start(theInfo))
            {
                string anOut = aProcess.StandardOutput.ReadToEnd();
                aProcess.WaitForExit();
                if (aProcess.ExitCode != 0)
                {
                    return null;
                }
                string aPath = anOut.Split('\n')[0].Trim('\r', ' ');
                return aPath.Length > 0 ? aPath : null;
            }
        }
    }
}
