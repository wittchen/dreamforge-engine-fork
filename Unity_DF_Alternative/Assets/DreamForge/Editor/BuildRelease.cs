// SPDX-License-Identifier: GPL-3.0-only
// What sets a release build apart, the build that is passed on (PlayerBuild.Release*): it carries nothing of Steam. Valve's
// Steamworks libraries are proprietary, and whether a build with them may be passed on under the GPL is not settled
// (NOTICE). No Unity in here, so the tests run it.
using System;
using System.Collections.Generic;
using System.IO;

namespace DreamForge.Build
{
    /// <summary>The Steam parts a release build leaves out, and the check of a finished release build.</summary>
    public static class BuildRelease
    {
        /// <summary>
        /// The scripting define of a release build. The Steam module's assembly definition has "!DREAMFORGE_RELEASE" as
        /// its define constraint, so a release build doesn't compile it.
        /// </summary>
        public const string Define = "DREAMFORGE_RELEASE";

        /// <summary>The Unity package of Steamworks.NET, whose assembly and native libraries a release build leaves out.</summary>
        public const string SteamPackage = "com.rlabrecque.steamworks.net";

        /// <summary>
        /// True for a file or folder name of Steam: every name with "steam" in it (Valve's libraries steam_api.dll,
        /// steam_api64.dll, libsteam_api.so, steam_api.bundle, steamclient; Steamworks.NET's assembly under its package
        /// name or as Steamworks.NET.dll and the note its build step writes, Steamworks.NET.txt; the Steam module's
        /// DreamForge.Steam.dll; steam_appid.txt), and Valve's sdkencryptedappticket libraries. Case is ignored. No file of
        /// the engine's own has "steam" in its name.
        /// </summary>
        public static bool IsSteamName(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            string n = name.ToLowerInvariant();
            return n.Contains("steam") || n.StartsWith("sdkencryptedappticket");
        }

        /// <summary>
        /// Every file and folder below <paramref name="folder"/> whose name is one of Steam (<see cref="IsSteamName"/>),
        /// relative to it with forward slashes, sorted; a Steam folder is listed once, without its contents. Empty for a
        /// release build that is right.
        /// </summary>
        public static List<string> SteamFiles(string folder)
        {
            var found = new List<string>();
            Walk(Path.GetFullPath(folder), Path.GetFullPath(folder), found);
            found.Sort(StringComparer.Ordinal);
            return found;
        }

        static void Walk(string root, string folder, List<string> found)
        {
            foreach (string file in Directory.GetFiles(folder))
                if (IsSteamName(Path.GetFileName(file))) found.Add(Relative(root, file));
            foreach (string sub in Directory.GetDirectories(folder))
            {
                if (IsSteamName(Path.GetFileName(sub))) found.Add(Relative(root, sub) + "/");
                else if ((File.GetAttributes(sub) & FileAttributes.ReparsePoint) == 0) Walk(root, sub, found);   // no link loops
            }
        }

        static string Relative(string root, string path) =>
            path.Substring(root.Length).TrimStart(Path.DirectorySeparatorChar, '/').Replace(Path.DirectorySeparatorChar, '/');

        /// <summary>
        /// The folder a build at <paramref name="output"/> fills: the app bundle itself for macOS (ending in .app), the
        /// executable's folder otherwise.
        /// </summary>
        public static string BuildFolder(string output)
        {
            string full = Path.GetFullPath(output);
            return full.EndsWith(".app") ? full : Path.GetDirectoryName(full);
        }
    }
}
