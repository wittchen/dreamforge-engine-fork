// SPDX-License-Identifier: GPL-3.0-only
// Finds a game file that lies in a folder of the game's own, as the .DFA films do ("CINE/NAME.DFA"): DataPaths looks only
// into the game's folders themselves.
using System;
using System.Collections.Generic;
using System.IO;
using DreamForge.Core;

namespace DreamForge.Simulation
{
    public static class FilmFiles
    {
        /// <summary>
        /// The path of game file <paramref name="name"/>, "FILE" or "FOLDER/FILE", in <paramref name="overrideFolder"/> if
        /// given, else in the game's folders from data-path.txt, whatever the case of the names. Null with an
        /// <paramref name="error"/> that names no path when it is not there.
        /// </summary>
        [NotOriginal(NotOriginalKind.Addition, "the original opens the film below the drive of the CD its configuration names")]
        public static string Resolve(string game, string name, string overrideFolder, out string error)
        {
            int slash = name.IndexOf('/');
            if (slash < 0) return DataPaths.Resolve(game, name, overrideFolder, out error);
            error = null;
            var folders = string.IsNullOrWhiteSpace(overrideFolder)
                ? DataPaths.GameFolders(DataPaths.Load(out _), game)
                : new List<string> { overrideFolder.Trim() };
            string folder = name.Substring(0, slash), file = name.Substring(slash + 1);
            foreach (string dir in folders)
            {
                if (!Directory.Exists(dir)) continue;
                foreach (string sub in Directory.EnumerateDirectories(dir))
                {
                    if (!string.Equals(Path.GetFileName(sub), folder, StringComparison.OrdinalIgnoreCase)) continue;
                    string path = DataPaths.FindFile(new[] { sub }, file);
                    if (path != null) return path;
                }
            }
            error = $"{name} of '{game}' not found in the game's folders";
            return null;
        }
    }
}
