// SPDX-License-Identifier: GPL-3.0-only
// The game list of the launcher in Steam's collections of old D&D games, Launcher/contents.json (docs/first-time-setup.md).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using DreamForge.Core;

namespace DreamForge.Simulation
{
    /// <summary>One game in a collection's launcher catalog.</summary>
    public sealed class LauncherGame
    {
        /// <summary>The game's Steam app (the DLC's id, as in GameProfile.SteamAppId).</summary>
        public uint AppId;
        /// <summary>The collection's Steam app.</summary>
        public uint ParentAppId;
        public string Title;
        /// <summary>
        /// The game's folder for each language the catalog lists ("English", "Deutsch", ...), as a full path under the
        /// collection's folder; null where the catalog's path is unusable or the folder isn't there.
        /// </summary>
        public readonly Dictionary<string, string> Folders = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Reads the catalog of the launcher that Steam's collections "Dungeons &amp; Dragons: Ravenloft Series" and
    /// "Forgotten Realms: The Archives" carry in Launcher/contents.json: groups of games, each game with its Steam app id
    /// ("ID"), its collection ("ParentID") and one folder per language ("Languages": "English" to "/games/…/"). The
    /// launcher starts the language a player chooses from this list, so it says which folder holds which language.
    /// </summary>
    [NotOriginal(NotOriginalKind.Addition, "reads the Steam release's own list of its games and their languages; the original knows no Steam")]
    public static class SteamLauncherCatalog
    {
        public const string Folder = "Launcher", FileName = "contents.json";
        /// <summary>The catalog's name of the language the engine is written for.</summary>
        public const string English = "English";

        /// <summary>The catalog file of the collection at <paramref name="collectionFolder"/>, ignoring case; null if there is none.</summary>
        public static string FindFile(string collectionFolder)
        {
            string launcher = SteamLibraries.FindChild(collectionFolder, Folder, true);
            return launcher == null ? null : SteamLibraries.FindChild(launcher, FileName, false);
        }

        /// <summary>The games of the collection at <paramref name="collectionFolder"/>; null with <paramref name="problem"/> when its catalog is missing or broken.</summary>
        public static List<LauncherGame> Read(string collectionFolder, out string problem)
        {
            problem = null;
            string file = FindFile(collectionFolder);
            if (file == null)
            {
                problem = $"no {Folder}/{FileName} in {collectionFolder}";
                return null;
            }
            try { return Parse(File.ReadAllText(file), collectionFolder); }
            catch (Exception e)
            {
                problem = $"{file} can't be read: {e.GetType().Name}: {e.Message}";
                return null;
            }
        }

        /// <summary>The games in the catalog text <paramref name="json"/>, folders resolved under <paramref name="collectionFolder"/>. Throws <see cref="FormatException"/> on broken JSON.</summary>
        public static List<LauncherGame> Parse(string json, string collectionFolder)
        {
            var list = new List<LauncherGame>();
            if (!(MiniJson.Parse(json) is Dictionary<string, object> groups)) throw new FormatException("the catalog is no JSON object");
            foreach (var group in groups.Values)
            {
                if (!(group is Dictionary<string, object> g) || !(g.TryGetValue("Games", out object gs) && gs is Dictionary<string, object> games)) continue;
                foreach (var pair in games)
                {
                    if (!(pair.Value is Dictionary<string, object> entry)) continue;
                    var game = new LauncherGame { Title = pair.Key, AppId = Id(entry, "ID"), ParentAppId = Id(entry, "ParentID") };
                    if (game.AppId == 0) continue;
                    if (entry.TryGetValue("Languages", out object langs) && langs is Dictionary<string, object> languages)
                        foreach (var lang in languages)
                            game.Folders[lang.Key] = lang.Value is string rel ? Under(collectionFolder, rel) : null;
                    list.Add(game);
                }
            }
            return list;
        }

        /// <summary>The game with app id <paramref name="appId"/> in <paramref name="games"/>, or null.</summary>
        public static LauncherGame Find(IEnumerable<LauncherGame> games, uint appId)
        {
            if (games != null)
                foreach (var g in games)
                    if (g.AppId == appId) return g;
            return null;
        }

        static uint Id(Dictionary<string, object> entry, string key) =>
            entry.TryGetValue(key, out object v) && v is double d && d > 0 && d <= uint.MaxValue && d == Math.Floor(d) ? (uint)d : 0;

        // The catalog's "/games/<folder>/" as an existing folder under the collection, each part found ignoring case; null otherwise.
        static string Under(string collectionFolder, string relative)
        {
            string at = collectionFolder;
            foreach (string part in relative.Split(new[] { '/', '\\' }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (part == "." || part == ".." || part.IndexOf(':') >= 0) return null;
                at = SteamLibraries.FindChild(at, part, true);
                if (at == null) return null;
            }
            return at == collectionFolder ? null : at;
        }
    }

    /// <summary>
    /// A small JSON reader for the launcher's catalog (the Unity-free layers have no JSON library): objects become maps
    /// whose keys keep their case, arrays lists, numbers doubles, and true, false and null themselves.
    /// </summary>
    static class MiniJson
    {
        const int MaxDepth = 64;

        public static object Parse(string text)
        {
            int pos = 0;
            object value = Value(text, ref pos, 0);
            Space(text, ref pos);
            if (pos != text.Length) throw new FormatException($"text after the value at {pos}");
            return value;
        }

        static object Value(string s, ref int pos, int depth)
        {
            if (depth > MaxDepth) throw new FormatException($"nested deeper than {MaxDepth}");
            Space(s, ref pos);
            if (pos >= s.Length) throw new FormatException("the text ends where a value should be");
            char c = s[pos];
            if (c == '{')
            {
                pos++;
                var map = new Dictionary<string, object>();
                Space(s, ref pos);
                if (pos < s.Length && s[pos] == '}') { pos++; return map; }
                while (true)
                {
                    Space(s, ref pos);
                    if (pos >= s.Length || s[pos] != '"') throw new FormatException($"a key expected at {pos}");
                    string key = Str(s, ref pos);
                    Space(s, ref pos);
                    Expect(s, ref pos, ':');
                    map[key] = Value(s, ref pos, depth + 1);
                    Space(s, ref pos);
                    if (pos < s.Length && s[pos] == ',') { pos++; continue; }
                    Expect(s, ref pos, '}');
                    return map;
                }
            }
            if (c == '[')
            {
                pos++;
                var list = new List<object>();
                Space(s, ref pos);
                if (pos < s.Length && s[pos] == ']') { pos++; return list; }
                while (true)
                {
                    list.Add(Value(s, ref pos, depth + 1));
                    Space(s, ref pos);
                    if (pos < s.Length && s[pos] == ',') { pos++; continue; }
                    Expect(s, ref pos, ']');
                    return list;
                }
            }
            if (c == '"') return Str(s, ref pos);
            if (Word(s, ref pos, "true")) return true;
            if (Word(s, ref pos, "false")) return false;
            if (Word(s, ref pos, "null")) return null;
            int start = pos;
            while (pos < s.Length && "+-0123456789.eE".IndexOf(s[pos]) >= 0) pos++;
            if (pos > start && double.TryParse(s.Substring(start, pos - start), NumberStyles.Float, CultureInfo.InvariantCulture, out double d)) return d;
            throw new FormatException($"no value at {start}");
        }

        static string Str(string s, ref int pos)
        {
            pos++;   // the opening quote
            var sb = new StringBuilder();
            while (true)
            {
                if (pos >= s.Length) throw new FormatException("a string is not closed");
                char c = s[pos++];
                if (c == '"') return sb.ToString();
                if (c != '\\') { sb.Append(c); continue; }
                if (pos >= s.Length) throw new FormatException("a string is not closed");
                char e = s[pos++];
                switch (e)
                {
                    case '"': case '\\': case '/': sb.Append(e); break;
                    case 'b': sb.Append('\b'); break;
                    case 'f': sb.Append('\f'); break;
                    case 'n': sb.Append('\n'); break;
                    case 'r': sb.Append('\r'); break;
                    case 't': sb.Append('\t'); break;
                    case 'u':
                        if (pos + 4 > s.Length || !int.TryParse(s.Substring(pos, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int u))
                            throw new FormatException($"a broken \\u escape at {pos}");
                        sb.Append((char)u);
                        pos += 4;
                        break;
                    default: throw new FormatException($"an unknown escape \\{e} at {pos - 1}");
                }
            }
        }

        static bool Word(string s, ref int pos, string word)
        {
            if (string.CompareOrdinal(s, pos, word, 0, word.Length) != 0) return false;
            pos += word.Length;
            return true;
        }

        static void Expect(string s, ref int pos, char c)
        {
            if (pos >= s.Length || s[pos] != c) throw new FormatException($"'{c}' expected at {pos}");
            pos++;
        }

        static void Space(string s, ref int pos)
        {
            while (pos < s.Length && (char.IsWhiteSpace(s[pos]) || s[pos] == '\uFEFF')) pos++;
        }
    }
}
