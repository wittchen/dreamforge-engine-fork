// SPDX-License-Identifier: GPL-3.0-only
// The system's own dialog for choosing a folder, for the game list's first-time setup (docs/first-time-setup.md, "The
// screen"): Windows' "Select Folder" dialog, macOS's through osascript, Linux's through zenity or kdialog. Unity has no
// folder dialog in a player, and no extra library is taken for it.
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using DreamForge.Core;

namespace DreamForge.Launcher
{
    [NotOriginal(NotOriginalKind.Addition, "the folder dialog of the first-time setup; the original is installed from its disc by its own installer")]
    static class FolderDialog
    {
        /// <summary>True on the systems this class has a dialog for: Windows, macOS and Linux.</summary>
        public static bool Available =>
            RuntimeInformation.IsOSPlatform(OSPlatform.Windows) || RuntimeInformation.IsOSPlatform(OSPlatform.OSX) || RuntimeInformation.IsOSPlatform(OSPlatform.Linux);

        static readonly object running = new object();
        static Process open;

        /// <summary>
        /// The window the dialog belongs to, for <see cref="Choose"/>: on Windows the app's own, elsewhere none (the dialog
        /// is another program's). Call it on the main thread: Windows only names a window of the calling thread.
        /// </summary>
        public static IntPtr Owner() => RuntimeInformation.IsOSPlatform(OSPlatform.Windows) ? Windows.GetActiveWindow() : IntPtr.Zero;

        /// <summary>
        /// Shows the dialog with <paramref name="title"/> and waits for the player. Returns the chosen folder's full path,
        /// or null: when the player cancelled (<paramref name="error"/> null) or when no dialog could be shown
        /// (<paramref name="error"/> says why). On Windows it stays in front of <paramref name="owner"/> (<see cref="Owner"/>),
        /// which takes no clicks meanwhile. Blocks until the dialog closes: call it off the main thread. Never throws.
        /// </summary>
        public static string Choose(string title, IntPtr owner, out BothLanguages error)
        {
            error = null;
            try
            {
                if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows)) return Windows.Choose(title, owner, out error);
                if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
                    // AppleScript's own quotes: the title is the engine's text, without a double quote or a backslash.
                    return Run(OsaScript, $"-e \"POSIX path of (choose folder with prompt \\\"{Plain(title)}\\\")\"", out error);
                if (RuntimeInformation.IsOSPlatform(OSPlatform.Linux))
                {
                    // GNOME's zenity, else KDE's kdialog; whichever the desktop has.
                    string chosen = Run("zenity", $"--file-selection --directory --title=\"{Plain(title)}\"", out error);
                    if (error != Missing) return chosen;
                    chosen = Run("kdialog", $"--getexistingdirectory \"{Plain(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile))}\" --title \"{Plain(title)}\"", out error);
                    if (error == Missing) error = new BothLanguages("this computer has no folder dialog (zenity or kdialog)", "dieser Rechner hat keinen Dialog zur Ordnerwahl (zenity oder kdialog)");
                    return chosen;
                }
                error = new BothLanguages("this system has no folder dialog here", "auf diesem System gibt es hier keinen Dialog zur Ordnerwahl");
                return null;
            }
            catch (Exception e)
            {
                error = Failed(e);
                return null;
            }
        }

        /// <summary>Closes a dialog of another program that is still open (the program quits); Windows' own dialog runs in this program and ends with it.</summary>
        public static void Close()
        {
            lock (running)
            {
                try { if (open != null && !open.HasExited) open.Kill(); }
                catch (Exception) { }
            }
        }

        static readonly BothLanguages Missing = BothLanguages.Same("no such program");
        const string OsaScript = "/usr/bin/osascript";

        static BothLanguages Failed(Exception e) =>
            new BothLanguages($"the folder dialog failed: {e.GetType().Name}: {e.Message}", $"der Dialog zur Ordnerwahl ist fehlgeschlagen: {e.GetType().Name}: {e.Message}");

        static string Plain(string text) => text.Replace("\\", "").Replace("\"", "");

        // Runs a dialog program and reads the folder from its first line. Exit code 1 is a cancel for zenity and kdialog;
        // osascript ends with 1 for every error, and names a cancel by its number, -128.
        static string Run(string program, string arguments, out BothLanguages error)
        {
            error = null;
            var start = new ProcessStartInfo(program, arguments)
            {
                UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true,
                // Not the locale's: an app started from the Finder has none, and a folder's name may hold any letter.
                StandardOutputEncoding = new UTF8Encoding(false), StandardErrorEncoding = new UTF8Encoding(false),
            };
            Process p;
            try { p = Process.Start(start); }
            catch (Win32Exception) { error = Missing; return null; }
            using (p)
            {
                lock (running) open = p;
                var stderr = p.StandardError.ReadToEndAsync();
                string output = p.StandardOutput.ReadToEnd();
                p.WaitForExit();
                lock (running) open = null;
                if (p.ExitCode == 1 && (program != OsaScript || stderr.Result.Contains("(-128)"))) return null;
                if (p.ExitCode != 0)
                {
                    error = new BothLanguages($"the folder dialog ended with {p.ExitCode}: {stderr.Result.Trim()}", $"der Dialog zur Ordnerwahl endete mit {p.ExitCode}: {stderr.Result.Trim()}");
                    return null;
                }
                string line = output.Split('\n')[0].Trim();
                return line.Length == 0 ? null : Full(line);
            }
        }

        static string Full(string folder)
        {
            string path = Path.GetFullPath(folder);
            string root = Path.GetPathRoot(path) ?? "";
            string trimmed = path.TrimEnd('/', '\\');
            return trimmed.Length < root.Length ? root : trimmed;
        }

        // Windows: the Explorer's "Select Folder" dialog (IFileOpenDialog), else the older "Browse For Folder" dialog. Both
        // want a thread of their own in a single-threaded COM apartment.
        static class Windows
        {
            public static string Choose(string title, IntPtr owner, out BothLanguages error)
            {
                string chosen = null;
                BothLanguages problem = null;
                var thread = new Thread(() =>
                {
                    int com = CoInitializeEx(IntPtr.Zero, CoInitApartmentThreaded);
                    if (com < 0)
                    {
                        problem = new BothLanguages($"the folder dialog can't be shown (COM: 0x{com:X8})", $"der Dialog zur Ordnerwahl lässt sich nicht zeigen (COM: 0x{com:X8})");
                        return;
                    }
                    try
                    {
                        try { chosen = SelectFolder(title, owner); }
                        catch (Exception e) when (!(e is OperationCanceledException))
                        {
                            UnityEngine.Debug.LogWarning($"[Setup] the Select Folder dialog can't be shown ({e.GetType().Name}: {e.Message}); the older dialog instead");
                            chosen = BrowseForFolder(title, owner);
                        }
                    }
                    catch (OperationCanceledException) { chosen = null; }
                    catch (Exception e) { problem = Failed(e); }
                    finally { CoUninitialize(); }
                });
                try { thread.SetApartmentState(ApartmentState.STA); }
                catch (Exception) { }   // CoInitializeEx on the thread sets it anyway
                thread.Start();
                thread.Join();
                error = problem;
                return chosen;
            }

            const uint FosPickFolders = 0x20, FosForceFileSystem = 0x40;
            const uint SigdnFileSysPath = 0x80058000;
            const int ErrorCancelled = unchecked((int)0x800704C7);
            const uint CoInitApartmentThreaded = 2;

            static string SelectFolder(string title, IntPtr owner)
            {
                var dialog = (IFileDialog)new FileOpenDialog();
                try
                {
                    dialog.GetOptions(out uint options);
                    dialog.SetOptions(options | FosPickFolders | FosForceFileSystem);
                    dialog.SetTitle(title);
                    int hr = dialog.Show(owner);
                    if (hr == ErrorCancelled) throw new OperationCanceledException();
                    Marshal.ThrowExceptionForHR(hr);
                    dialog.GetResult(out IShellItem item);
                    try
                    {
                        item.GetDisplayName(SigdnFileSysPath, out IntPtr name);
                        try { return Marshal.PtrToStringUni(name); }
                        finally { Marshal.FreeCoTaskMem(name); }
                    }
                    finally { Marshal.ReleaseComObject(item); }
                }
                finally { Marshal.ReleaseComObject(dialog); }
            }

            const uint BifReturnOnlyFsDirs = 0x1, BifNewDialogStyle = 0x40;

            static string BrowseForFolder(string title, IntPtr owner)
            {
                var info = new BrowseInfo { Owner = owner, Title = title, Flags = BifReturnOnlyFsDirs | BifNewDialogStyle };
                IntPtr list = SHBrowseForFolderW(ref info);
                if (list == IntPtr.Zero) return null;   // cancelled
                try
                {
                    var path = new StringBuilder(32768);
                    return SHGetPathFromIDListEx(list, path, path.Capacity, 0) ? path.ToString() : null;
                }
                finally { Marshal.FreeCoTaskMem(list); }
            }

            [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
            struct BrowseInfo
            {
                public IntPtr Owner, Root, DisplayName;
                [MarshalAs(UnmanagedType.LPWStr)] public string Title;
                public uint Flags;
                public IntPtr Callback, Param;
                public int Image;
            }

            [DllImport("user32.dll")] public static extern IntPtr GetActiveWindow();
            [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SHBrowseForFolderW(ref BrowseInfo info);
            [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern bool SHGetPathFromIDListEx(IntPtr list, StringBuilder path, int size, int options);
            [DllImport("ole32.dll")] static extern int CoInitializeEx(IntPtr reserved, uint mode);
            [DllImport("ole32.dll")] static extern void CoUninitialize();

            // Made with new, not Type.GetTypeFromCLSID: Unity's Mono throws "Unmanaged activation is not supported" there.
            [ComImport, Guid("DC1C5A9C-E88A-4dde-A5A1-60F82A20AEF7")]
            class FileOpenDialog { }

            // The parts of IFileDialog and IShellItem used here; the methods before them hold the table's places.
            [ComImport, Guid("42f85136-db7e-439c-85f1-e4075d135fc8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
            interface IFileDialog
            {
                [PreserveSig] int Show(IntPtr parent);
                void SetFileTypes(uint count, IntPtr types);
                void SetFileTypeIndex(uint index);
                void GetFileTypeIndex(out uint index);
                void Advise(IntPtr events, out uint cookie);
                void Unadvise(uint cookie);
                void SetOptions(uint options);
                void GetOptions(out uint options);
                void SetDefaultFolder(IntPtr item);
                void SetFolder(IntPtr item);
                void GetFolder(out IntPtr item);
                void GetCurrentSelection(out IntPtr item);
                void SetFileName([MarshalAs(UnmanagedType.LPWStr)] string name);
                void GetFileName(out IntPtr name);
                void SetTitle([MarshalAs(UnmanagedType.LPWStr)] string title);
                void SetOkButtonLabel([MarshalAs(UnmanagedType.LPWStr)] string text);
                void SetFileNameLabel([MarshalAs(UnmanagedType.LPWStr)] string label);
                void GetResult(out IShellItem item);
            }

            [ComImport, Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
            interface IShellItem
            {
                void BindToHandler(IntPtr context, ref Guid handler, ref Guid interfaceId, out IntPtr result);
                void GetParent(out IShellItem parent);
                void GetDisplayName(uint kind, out IntPtr name);
            }
        }
    }
}
