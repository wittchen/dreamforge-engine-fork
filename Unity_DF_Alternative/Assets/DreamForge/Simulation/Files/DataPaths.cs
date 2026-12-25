// SPDX-License-Identifier: GPL-3.0-only
// Finds the user's game folders, as specified in docs/data-setup.md.
using System;
using System.Collections.Generic;
using System.IO;
using DreamForge.Core;

namespace DreamForge.Simulation
{
    public static class DataPaths
    {
        public const string FileName = "data-path.txt";
        public const string EnvVar = "DREAMFORGE_DATA_PATH";

        /// <summary>
        /// Further data-path.txt locations the host knows (Unity: its persistent data folder and, in the editor,
        /// the top of the repository). Set once at start-up by the host; empty in tests.
        /// </summary>
        public static string[] HostCandidates = Array.Empty<string>();

        /// <summary>
        /// The language a game is played in, by the game's key, where the player chose another than English ("strahd":
        /// "de"; settings.json). Its files stand in data-path.txt under "strahd-de" (<see cref="EditionKey"/>). The host
        /// sets it, a new dictionary for each change.
        /// </summary>
        [NotOriginal(NotOriginalKind.Addition, "one engine for both editions of a game; the original's German edition is a program of its own")]
        public static IReadOnlyDictionary<string, string> Languages = new Dictionary<string, string>();

        /// <summary>
        /// The key whose folders hold <paramref name="game"/>'s files: the edition in the player's language when
        /// <paramref name="map"/> names it, else the game's own key; when only another edition is named, that one.
        /// </summary>
        public static string EditionKey(IReadOnlyDictionary<string, string> map, string game)
        {
            if (map == null) return game;
            if (Languages.TryGetValue(game, out string language) && IsNamed(map, game + "-" + language)) return game + "-" + language;
            if (IsNamed(map, game)) return game;
            foreach (string key in map.Keys)
                if (key.StartsWith(game + "-", StringComparison.OrdinalIgnoreCase) && key.EndsWith(".install", StringComparison.OrdinalIgnoreCase))
                    return key.Substring(0, key.Length - ".install".Length);
            return game;
        }

        /// <summary>True when <paramref name="map"/> has a line for the folders of <paramref name="key"/>, a game's or an edition's.</summary>
        public static bool IsNamed(IReadOnlyDictionary<string, string> map, string key) => map != null && (map.ContainsKey(key + ".install") || map.ContainsKey(key + ".cd"));

        /// <summary>Candidate data-path.txt locations, in lookup order.</summary>
        public static IEnumerable<string> Candidates()
        {
            string env = Environment.GetEnvironmentVariable(EnvVar);
            if (!string.IsNullOrWhiteSpace(env))
                yield return env;
            foreach (string c in HostCandidates)
                yield return c;
        }

        /// <summary>
        /// The HD override folder for <paramref name="game"/> (docs/hd-textures.md): the "game.hd" line of
        /// data-path.txt if there is one, otherwise a folder next to the game folder named after it with "_hd"
        /// (for example D:\Games\menzo -> D:\Games\menzo_hd). Null if neither can be worked out. The folder need
        /// not exist; it lives outside the repository and is never committed. All editions of a game share it: it goes by the
        /// folder of the game's own (<see cref="OwnFolders"/>).
        /// </summary>
        public static string HdFolder(string game, string overrideFolder)
        {
            var map = Load(out _);
            if (map != null && map.TryGetValue(game + ".hd", out string hd) && hd.Length > 0) return hd;
            return Beside(map, game, overrideFolder, "_hd");
        }

        /// <summary>
        /// The folder of the German texts for <paramref name="game"/> (docs/translation.md): next to the game folder, named
        /// after it with "_de" (D:\Games\menzo -> D:\Games\menzo_de). Null if it can't be worked out; it need not exist, lies
        /// outside the repository and is never committed.
        /// </summary>
        [NotOriginal(NotOriginalKind.Addition, "the game's own texts in German; the original has them in English only")]
        public static string GermanFolder(string game, string overrideFolder) => Beside(Load(out _), game, overrideFolder, "_de");

        static string Beside(Dictionary<string, string> map, string game, string overrideFolder, string ending)
        {
            string install = !string.IsNullOrWhiteSpace(overrideFolder) ? overrideFolder.Trim()
                           : map != null ? OwnFolders(map, game).Find(d => d.Length > 0) : null;
            if (string.IsNullOrEmpty(install)) return null;
            install = install.TrimEnd('/', '\\');
            return install + ending;
        }

        /// <summary>Parses "key = path" lines; '#' starts a comment line. Keys are case-insensitive.</summary>
        public static Dictionary<string, string> Parse(string text)
        {
            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (string raw in text.Split('\n'))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line[0] == '#') continue;
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;
                map[line.Substring(0, eq).Trim()] = line.Substring(eq + 1).Trim();
            }
            return map;
        }

        /// <summary>
        /// The text of a data-path.txt with <paramref name="entries"/> set, for <see cref="Parse"/> to read: each line whose
        /// key matches an entry's (ignoring case) gets the entry's path in its place, or goes when the entry's path is
        /// null; every other line, comments included, stays as it was; entries not there yet are added at the end.
        /// <paramref name="existing"/> may be null (no file yet). Throws <see cref="ArgumentException"/> for an entry Parse
        /// couldn't read back: a key that is empty, starts or ends with a space, holds '=' or starts with '#', a path that
        /// is empty or starts or ends with a space, or either with a line break.
        /// </summary>
        public static string Merge(string existing, IEnumerable<KeyValuePair<string, string>> entries)
        {
            var wanted = new List<KeyValuePair<string, string>>();
            foreach (var e in entries)
            {
                string key = e.Key, path = e.Value;
                if (string.IsNullOrWhiteSpace(key) || key.Trim() != key || key.IndexOf('=') >= 0 || key[0] == '#' || key.IndexOfAny(new[] { '\n', '\r' }) >= 0)
                    throw new ArgumentException($"'{key}' can't be a {FileName} key");
                if (path != null && (string.IsNullOrWhiteSpace(path) || path.Trim() != path || path.IndexOfAny(new[] { '\n', '\r' }) >= 0))
                    throw new ArgumentException($"'{path}' can't be written as the path of '{key}'");
                wanted.RemoveAll(w => string.Equals(w.Key, key, StringComparison.OrdinalIgnoreCase));
                wanted.Add(new KeyValuePair<string, string>(key, path));
            }
            var lines = new List<string>(string.IsNullOrEmpty(existing) ? Array.Empty<string>() : existing.Replace("\r\n", "\n").Split('\n'));
            if (lines.Count > 0 && lines[lines.Count - 1].Length == 0) lines.RemoveAt(lines.Count - 1);
            var written = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < lines.Count; i++)
            {
                string line = lines[i].Trim();
                if (line.Length == 0 || line[0] == '#') continue;
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;
                string key = line.Substring(0, eq).Trim();
                int at = wanted.FindIndex(w => string.Equals(w.Key, key, StringComparison.OrdinalIgnoreCase));
                if (at < 0) continue;
                written.Add(key);
                if (wanted[at].Value == null) lines.RemoveAt(i--);
                else lines[i] = $"{wanted[at].Key} = {wanted[at].Value}";
            }
            foreach (var w in wanted)
                if (w.Value != null && !written.Contains(w.Key)) lines.Add($"{w.Key} = {w.Value}");
            return lines.Count == 0 ? "" : string.Join("\n", lines) + "\n";
        }

        static readonly object SaveLock = new object();

        /// <summary>
        /// Sets <paramref name="entries"/> in the data-path.txt at <paramref name="file"/> (<see cref="Merge"/>), creating
        /// the file and its folder when they don't exist; a new file starts from the text of <paramref name="startFrom"/>
        /// (the data-path.txt the engine reads now, so its lines aren't lost), if given and there. Written whole
        /// (<see cref="WriteWhole"/>), one save at a time. False with <paramref name="error"/> when it can't.
        /// </summary>
        public static bool Save(string file, IEnumerable<KeyValuePair<string, string>> entries, out string error, string startFrom = null)
        {
            error = null;
            lock (SaveLock)
            {
                try
                {
                    string existing = File.Exists(file) ? File.ReadAllText(file)
                                    : startFrom != null && File.Exists(startFrom) ? File.ReadAllText(startFrom) : null;
                    WriteWhole(file, Merge(existing, entries));
                    return true;
                }
                catch (Exception e)
                {
                    error = $"{file} can't be written: {e.GetType().Name}: {e.Message}";
                    return false;
                }
            }
        }

        /// <summary>
        /// Writes <paramref name="text"/> to <paramref name="file"/>, creating its folder when there is none. The text goes to a
        /// file beside it first, which then replaces the old one, so a failed write leaves the old file whole; a file that
        /// is a link is written through, so the link stays. Throws what the disk throws.
        /// </summary>
        public static void WriteWhole(string file, string text)
        {
            string part = file + ".part";
            try
            {
                string folder = Path.GetDirectoryName(Path.GetFullPath(file));
                if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);
                using (var to = new FileStream(part, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    byte[] bytes = new System.Text.UTF8Encoding(false).GetBytes(text);
                    to.Write(bytes, 0, bytes.Length);
                    to.Flush(true);
                }
                if (File.Exists(file) && (File.GetAttributes(file) & FileAttributes.ReparsePoint) != 0)
                {
                    File.Copy(part, file, true);   // through the link, which stays
                    File.Delete(part);
                }
                else if (File.Exists(file)) File.Replace(part, file, null);
                else File.Move(part, file);
            }
            catch (Exception)
            {
                try { if (File.Exists(part)) File.Delete(part); } catch (Exception) { }
                throw;
            }
        }

        /// <summary>Loads the first data-path.txt that exists. Returns null if none does.</summary>
        public static Dictionary<string, string> Load(out string usedFile)
        {
            foreach (string candidate in Candidates())
            {
                if (File.Exists(candidate))
                {
                    usedFile = candidate;
                    return Parse(File.ReadAllText(candidate));
                }
            }
            usedFile = null;
            return null;
        }

        /// <summary>The folders of the edition of <paramref name="game"/> that is played (<see cref="EditionKey"/>), in search order: "install" first, then "cd".</summary>
        public static List<string> GameFolders(Dictionary<string, string> map, string game) => FoldersOf(map, EditionKey(map, game));

        /// <summary>The folders of the game's own edition, the English one, whatever is played; the other edition's when only that is there.</summary>
        public static List<string> OwnFolders(Dictionary<string, string> map, string game) => FoldersOf(map, OwnKey(map, game));

        /// <summary>The key of the edition whose folders <see cref="OwnFolders"/> gives.</summary>
        public static string OwnKey(IReadOnlyDictionary<string, string> map, string game) => IsNamed(map, game) ? game : EditionKey(map, game);

        static List<string> FoldersOf(Dictionary<string, string> map, string of)
        {
            var dirs = new List<string>();
            foreach (string key in new[] { of + ".install", of + ".cd" })
                if (map != null && map.TryGetValue(key, out string dir) && dir.Length > 0)
                    dirs.Add(dir);
            return dirs;
        }

        /// <summary>
        /// Finds one game file: in <paramref name="overrideFolder"/> if given, otherwise in the game's
        /// folders from data-path.txt. Returns null and sets <paramref name="error"/> if it can't.
        /// </summary>
        public static string Resolve(string game, string fileName, string overrideFolder, out string error)
        {
            error = null;
            List<string> folders;
            if (!string.IsNullOrWhiteSpace(overrideFolder))
            {
                folders = new List<string> { overrideFolder.Trim() };
            }
            else
            {
                var map = Load(out string used);
                if (map == null)
                {
                    error = $"No {FileName} found. Looked in: {string.Join("; ", Candidates())}";
                    return null;
                }
                folders = GameFolders(map, game);
                if (folders.Count == 0)
                {
                    error = $"{used} has no '{game}.install' or '{game}.cd' entry.";
                    return null;
                }
            }
            string path = FindFile(folders, fileName);
            if (path == null)
                error = $"{fileName} not found in: {string.Join("; ", folders)}";
            return path;
        }

        /// <summary>
        /// The saves beside a game's INIT file at <paramref name="initPath"/>: the SAVE.DAT (any case) of each SAVE* folder
        /// in its folder, in the folders' order ignoring case. The game list's check and the start take their party's
        /// save from this list. A game whose installed files lie apart from its saves (P: the program's folder) has them in another
        /// of its <paramref name="folders"/>, looked through when there is none beside INIT.
        /// </summary>
        public static List<string> SaveFiles(string initPath, IEnumerable<string> folders)
        {
            var list = SaveFiles(initPath);
            foreach (string f in folders)
            {
                if (list.Count > 0) break;
                if (Directory.Exists(f)) list = SaveFiles(Path.Combine(f, "INIT"));
            }
            return list;
        }

        /// <summary>The folders <see cref="Resolve"/> looks in, none when the game has no entry.</summary>
        public static List<string> Folders(string game, string overrideFolder) =>
            string.IsNullOrWhiteSpace(overrideFolder) ? GameFolders(Load(out _), game) : new List<string> { overrideFolder.Trim() };

        /// <summary>The saves beside <paramref name="initPath"/> alone.</summary>
        public static List<string> SaveFiles(string initPath)
        {
            var list = new List<string>();
            var folders = Directory.GetDirectories(Path.GetDirectoryName(initPath), "SAVE*");
            Array.Sort(folders, StringComparer.OrdinalIgnoreCase);
            foreach (var f in folders)
            {
                var save = FindFile(new[] { f }, "SAVE.DAT");
                if (save != null) list.Add(save);
            }
            return list;
        }

        /// <summary>Finds a file by name, ignoring case, in the given folders in order. Returns null if absent.</summary>
        public static string FindFile(IEnumerable<string> folders, string name)
        {
            foreach (string dir in folders)
            {
                if (!Directory.Exists(dir)) continue;
                foreach (string f in Directory.EnumerateFiles(dir))
                    if (string.Equals(Path.GetFileName(f), name, StringComparison.OrdinalIgnoreCase))
                        return f;
            }
            return null;
        }
    }
}
