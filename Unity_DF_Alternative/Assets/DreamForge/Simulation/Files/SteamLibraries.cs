// SPDX-License-Identifier: GPL-3.0-only
// Finds Steam's libraries and an installed app's folder on Windows, Linux and macOS (docs/first-time-setup.md, "Steam").
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using DreamForge.Core;

namespace DreamForge.Simulation
{
    public enum SteamPlatform { Windows, Linux, MacOS, Other }

    /// <summary>
    /// Steam's folders on this computer: the client's own folder (the first library, with steamapps/libraryfolders.vdf
    /// listing the others) and each library's steamapps/appmanifest_&lt;appid&gt;.acf, whose "installdir" names the
    /// app's folder under steamapps/common. Paths after steamlocate-rs and GameFinder (docs/first-time-setup.md).
    /// Nothing here writes, and nothing throws for a missing or broken file: it is left out.
    /// </summary>
    [NotOriginal(NotOriginalKind.Addition, "finds the Steam release of a game; the original knows no Steam")]
    public static class SteamLibraries
    {
        /// <summary>Where Steam keeps its settings on Windows: the current user's SteamPath, then the machine's InstallPath (32- and 64-bit views).</summary>
        static readonly (string Key, string Name)[] WindowsRegistry =
        {
            (@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath"),
            (@"HKEY_LOCAL_MACHINE\SOFTWARE\Wow6432Node\Valve\Steam", "InstallPath"),
            (@"HKEY_LOCAL_MACHINE\SOFTWARE\Valve\Steam", "InstallPath"),
        };

        /// <summary>Folders below a Windows drive's root where Steam or a Steam library often is.</summary>
        static readonly string[] WindowsDriveFolders = { "Steam", "SteamLibrary", @"Program Files (x86)\Steam", @"Program Files\Steam", @"Games\Steam", @"Games\SteamLibrary" };

        public static SteamPlatform CurrentPlatform =>
            RuntimeInformation.IsOSPlatform(OSPlatform.Windows) ? SteamPlatform.Windows
          : RuntimeInformation.IsOSPlatform(OSPlatform.OSX) ? SteamPlatform.MacOS
          : RuntimeInformation.IsOSPlatform(OSPlatform.Linux) ? SteamPlatform.Linux
          : SteamPlatform.Other;

        /// <summary>The places on this computer that may hold Steam or a Steam library, in lookup order (<see cref="Candidates"/>).</summary>
        public static List<string> Candidates() => Candidates(CurrentPlatform, Environment.GetEnvironmentVariable, Home(), RegistryValue, DriveRoots());

        /// <summary>
        /// The places that may hold Steam or a Steam library on <paramref name="platform"/>, in lookup order, without
        /// looking whether they exist. Windows: the registry (<paramref name="registry"/>: key, value name to the value
        /// or null), then Steam's default folder under Program Files, then common folders on each drive in
        /// <paramref name="drives"/>. Linux: the native, Flatpak and Snap folders under <paramref name="home"/>
        /// (XDG_DATA_HOME from <paramref name="env"/>). macOS: Application Support.
        /// </summary>
        public static List<string> Candidates(SteamPlatform platform, Func<string, string> env, string home, Func<string, string, string> registry, IEnumerable<string> drives)
        {
            var list = new List<string>();
            void Add(string p)
            {
                if (string.IsNullOrWhiteSpace(p)) return;
                p = p.Trim();
                foreach (string have in list)
                    if (string.Equals(have, p, platform == SteamPlatform.Linux ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase)) return;
                list.Add(p);
            }
            switch (platform)
            {
                case SteamPlatform.Windows:
                    foreach (var (key, name) in WindowsRegistry) Add(registry?.Invoke(key, name)?.Replace('/', '\\'));
                    foreach (string pf in new[] { "ProgramFiles(x86)", "ProgramFiles" })
                    {
                        string root = env?.Invoke(pf);
                        if (!string.IsNullOrWhiteSpace(root)) Add(root.TrimEnd('\\') + @"\Steam");
                    }
                    if (drives != null)
                        foreach (string drive in drives)
                            foreach (string folder in WindowsDriveFolders) Add(drive.TrimEnd('\\') + @"\" + folder);
                    break;
                case SteamPlatform.Linux:
                    if (string.IsNullOrEmpty(home)) break;
                    string data = env?.Invoke("XDG_DATA_HOME");
                    Add(Path.Combine(string.IsNullOrWhiteSpace(data) ? Path.Combine(home, ".local", "share") : data, "Steam"));
                    Add(Path.Combine(home, ".local", "share", "Steam"));
                    Add(Path.Combine(home, ".steam", "steam"));
                    Add(Path.Combine(home, ".steam", "root"));
                    Add(Path.Combine(home, ".steam", "debian-installation"));
                    Add(Path.Combine(home, ".var", "app", "com.valvesoftware.Steam", ".local", "share", "Steam"));
                    Add(Path.Combine(home, ".var", "app", "com.valvesoftware.Steam", "data", "Steam"));
                    Add(Path.Combine(home, "snap", "steam", "common", ".local", "share", "Steam"));
                    break;
                case SteamPlatform.MacOS:
                    if (!string.IsNullOrEmpty(home)) Add(Path.Combine(home, "Library", "Application Support", "Steam"));
                    break;
            }
            return list;
        }

        /// <summary>
        /// The Steam libraries in or listed by <paramref name="places"/>: each place that has a steamapps folder, and
        /// after it each library its libraryfolders.vdf lists (in steamapps/ and in config/) that has one too. In order,
        /// each once.
        /// </summary>
        public static List<string> Libraries(IEnumerable<string> places)
        {
            var list = new List<string>();
            void Add(string p)
            {
                if (string.IsNullOrWhiteSpace(p)) return;
                string full;
                try { full = Path.GetFullPath(p.Trim()).TrimEnd('/', '\\'); }
                catch (Exception) { return; }
                if (full.Length == 0) full = p.Trim();
                if (list.Exists(have => string.Equals(have, full, StringComparison.Ordinal))) return;
                if (FindChild(full, "steamapps", true) == null) return;
                list.Add(full);
            }
            foreach (string place in places)
            {
                Add(place);
                foreach (string vdf in new[] { Path.Combine(place, "steamapps", "libraryfolders.vdf"), Path.Combine(place, "config", "libraryfolders.vdf") })
                    foreach (string library in ListedLibraries(vdf)) Add(library);
            }
            return list;
        }

        /// <summary>
        /// The libraries a libraryfolders.vdf lists: the "path" of each numbered block, or (older Steam) the numbered
        /// value itself. Empty when the file is missing or broken.
        /// </summary>
        public static List<string> ListedLibraries(string vdfFile)
        {
            var list = new List<string>();
            Dictionary<string, object> root;
            try
            {
                if (!File.Exists(vdfFile)) return list;
                root = ValveKeyValues.Parse(File.ReadAllText(vdfFile));
            }
            catch (Exception) { return list; }
            var folders = ValveKeyValues.Section(root, "libraryfolders");
            if (folders == null) return list;
            foreach (var pair in folders)
            {
                if (!int.TryParse(pair.Key, out _)) continue;
                string path = pair.Value as string ?? ValveKeyValues.Text(pair.Value as Dictionary<string, object>, "path");
                if (!string.IsNullOrWhiteSpace(path)) list.Add(path);
            }
            return list;
        }

        /// <summary>
        /// The folder of the installed app <paramref name="appId"/>: in the first of <paramref name="libraries"/> whose
        /// steamapps holds appmanifest_&lt;appId&gt;.acf, steamapps/common/&lt;installdir&gt;, if that folder exists.
        /// Null with <paramref name="problem"/> when no library has it.
        /// </summary>
        public static string AppFolder(IEnumerable<string> libraries, uint appId, out string problem)
        {
            problem = null;
            string manifestName = $"appmanifest_{appId}.acf";
            var looked = new List<string>();
            foreach (string library in libraries)
            {
                looked.Add(library);
                string steamapps = FindChild(library, "steamapps", true);
                string manifest = steamapps == null ? null : FindChild(steamapps, manifestName, false);
                if (manifest == null) continue;
                string installdir;
                try { installdir = ValveKeyValues.Text(ValveKeyValues.Section(ValveKeyValues.Parse(File.ReadAllText(manifest)), "AppState"), "installdir"); }
                catch (Exception e)
                {
                    problem = $"{manifest} can't be read: {e.GetType().Name}: {e.Message}";
                    continue;
                }
                if (string.IsNullOrWhiteSpace(installdir) || installdir.IndexOfAny(new[] { '/', '\\', ':' }) >= 0 || installdir.Trim('.').Length == 0)
                {
                    problem = $"{manifest} names no usable install folder";
                    continue;
                }
                string common = FindChild(steamapps, "common", true);
                string folder = common == null ? null : FindChild(common, installdir, true);
                if (folder != null) return folder;
                problem = $"{manifest} names the folder \"{installdir}\", which isn't there";
            }
            problem ??= looked.Count == 0 ? "no Steam library found" : $"app {appId} is not installed in a Steam library (looked in: {string.Join("; ", looked)})";
            return null;
        }

        /// <summary>The file or folder <paramref name="name"/> in <paramref name="folder"/>, ignoring case; null if there is none.</summary>
        public static string FindChild(string folder, string name, bool directory)
        {
            try
            {
                if (!Directory.Exists(folder)) return null;
                string exact = Path.Combine(folder, name);
                if (directory ? Directory.Exists(exact) : File.Exists(exact)) return exact;
                foreach (string f in directory ? Directory.EnumerateDirectories(folder) : Directory.EnumerateFiles(folder))
                    if (string.Equals(Path.GetFileName(f), name, StringComparison.OrdinalIgnoreCase)) return f;
            }
            catch (Exception) { }
            return null;
        }

        static string Home()
        {
            string home = Environment.GetEnvironmentVariable("HOME");
            if (!string.IsNullOrWhiteSpace(home)) return home;
            try { return Environment.GetFolderPath(Environment.SpecialFolder.UserProfile); }
            catch (Exception) { return null; }
        }

        // Windows: the roots of the fixed and removable drives; network and optical drives can block each look for seconds.
        static IEnumerable<string> DriveRoots()
        {
            var roots = new List<string>();
            if (CurrentPlatform != SteamPlatform.Windows) return roots;
            try
            {
                foreach (var d in DriveInfo.GetDrives())
                {
                    try { if (d.DriveType == DriveType.Fixed || d.DriveType == DriveType.Removable) roots.Add(d.RootDirectory.FullName); }
                    catch (Exception) { }
                }
            }
            catch (Exception) { }
            return roots;
        }

        /// <summary>
        /// A registry value on Windows, or null. The API level of the Unity project (.NET Standard 2.1) has no registry
        /// types, but Mono's mscorlib on Windows (and .NET's Microsoft.Win32.Registry) has them, so they are looked up
        /// by name; where they are missing or stripped this gives null and the default folders are searched.
        /// </summary>
        static string RegistryValue(string key, string name)
        {
            try
            {
                var type = Type.GetType("Microsoft.Win32.Registry, Microsoft.Win32.Registry") ?? Type.GetType("Microsoft.Win32.Registry");
                var get = type?.GetMethod("GetValue", new[] { typeof(string), typeof(string), typeof(object) });
                return get?.Invoke(null, new object[] { key, name, null }) as string;
            }
            catch (Exception) { return null; }
        }
    }
}
