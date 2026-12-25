// SPDX-License-Identifier: GPL-3.0-only
// The player's German texts for a game that never had a German edition (docs/translation.md): texte.txt, one line for each
// text with the checksum of the original it stands for, never the original itself. tools/game_text writes the file; the
// game reads it at its start (GameWorld.Create, ScreenArt.Text). It lies beside the player's game, not in this repository.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using DreamForge.Core;

namespace DreamForge.Formats
{
    [NotOriginal(NotOriginalKind.Addition, "the game's own texts in German (Thomas, 25.12.2026: 'Alles, auch Gespräche'); the original has them in English only")]
    public sealed class GameTranslation
    {
        public const string FileName = "texte.txt";
        /// <summary>Where a text comes from: the file T, the items (OBJECTS.DAT), the figures (NPCS.DAT); and the short form of a string of T for the narrow spell panel.</summary>
        public const string Strings = "T", Items = "OBJECTS", Figures = "NPCS", Short = "SHORT";
        const string Title = "DreamForge texts 1 de";

        /// <summary>A line of the file. <see cref="German"/> has the letters as the game's texts do (<see cref="GameFont.Coded"/>); an empty one says that the text stays as the original has it, on purpose (a proper name, the credits).</summary>
        public readonly struct Entry
        {
            public readonly string Source, Check, German;
            public readonly int Number;
            public Entry(string source, int number, string check, string german) => (Source, Number, Check, German) = (source, number, check, german);
        }

        readonly Dictionary<(string, int), Entry> entries = new Dictionary<(string, int), Entry>();
        readonly HashSet<int> fitting = new HashSet<int>();

        /// <summary>What <see cref="Of"/> gave so far: the texts the file has, those it lacks, those whose original is another here than the one translated.</summary>
        public int Found { get; private set; }
        public int Missing { get; private set; }
        public int Other { get; private set; }

        GameTranslation() { }

        /// <summary>The checksum of an original text: the first eight hex digits of the SHA-256 of its bytes.</summary>
        public static string Check(string original)
        {
            using var sha = SHA256.Create();
            return string.Concat(sha.ComputeHash(Encoding.GetEncoding(28591).GetBytes(original)).Take(4).Select(b => b.ToString("x2")));
        }

        /// <summary>The file at <paramref name="path"/>; null when there is none, and after one line to <paramref name="log"/> when it is broken: the game stays English.</summary>
        public static GameTranslation Open(string path, string game, Action<string> log)
        {
            if (path == null || !File.Exists(path)) return null;
            try { return Parse(new UTF8Encoding(false, true).GetString(File.ReadAllBytes(path)), game); }
            catch (Exception e)
            {
                log?.Invoke($"{FileName} is left out, the game's texts stay English: {e.GetType().Name}: {e.Message}");
                return null;
            }
        }

        /// <summary>
        /// Reads what <see cref="Write"/> writes: the title with the game's key and the number of lines, then for each text its
        /// source, number, checksum and German, parted by tabs. Anything else throws <see cref="InvalidDataException"/>, also a
        /// file that was cut off: a half one would show half a text.
        /// </summary>
        public static GameTranslation Parse(string file, string game)
        {
            var lines = file.TrimStart('\uFEFF').Replace("\r\n", "\n").Split('\n');
            string title = $"{Title} {game} ";
            if (!lines[0].StartsWith(title, StringComparison.Ordinal) || !int.TryParse(lines[0].Substring(title.Length), NumberStyles.None, CultureInfo.InvariantCulture, out int count))
                throw new InvalidDataException($"line 1 is not \"{title}<number of texts>\"");
            if (lines.Length != count + 2 || lines[count + 1].Length > 0) throw new InvalidDataException($"not the {count} texts line 1 names");
            var t = new GameTranslation();
            for (int i = 1; i <= count; i++)
            {
                var part = lines[i].Split('\t');
                if (part.Length != 4 || Array.IndexOf(new[] { Strings, Items, Figures, Short }, part[0]) < 0 || part[2].Length != 8
                    || !int.TryParse(part[1], NumberStyles.None, CultureInfo.InvariantCulture, out int number)
                    || !t.entries.TryAdd((part[0], number), new Entry(part[0], number, part[2], GameFont.Coded(Unescape(part[3])))))
                    throw new InvalidDataException($"line {i + 1} is not a source, a number of its own, a checksum and a text");
            }
            return t;
        }

        /// <summary>The two codes below the letters that the games' texts hold, written out: 1, a line's end (TextWrap), and the tab.</summary>
        public static string Escape(string text) => text.Replace("\x01", "\\n").Replace("\t", "\\t");
        public static string Unescape(string text) => text.Replace("\\n", "\x01").Replace("\\t", "\t");

        /// <summary>The file's text for <paramref name="game"/>, the letters in Unicode; the same entries give the same file.</summary>
        public static string Write(string game, IReadOnlyCollection<Entry> entries)
        {
            var o = new StringBuilder($"{Title} {game} {entries.Count}\n");
            foreach (var e in entries.OrderBy(e => e.Source, StringComparer.Ordinal).ThenBy(e => e.Number)) o.Append($"{e.Source}\t{e.Number}\t{e.Check}\t{Escape(GameFont.Unicode(e.German))}\n");
            return o.ToString();
        }

        /// <summary>
        /// Text <paramref name="number"/> of <paramref name="source"/> in German, as the game's fonts have the letters; the
        /// <paramref name="original"/> when the file lacks it or was made for another one. Each text is asked for once, at the start.
        /// </summary>
        public string Of(string source, int number, string original)
        {
            if (string.IsNullOrWhiteSpace(original)) return original;
            if (!entries.TryGetValue((source, number), out var e)) { Missing++; return original; }
            if (e.Check != Check(original)) { Other++; return original; }
            Found++;
            if (source == Strings) fitting.Add(number);
            return e.German.Length > 0 ? e.German : original;
        }

        /// <summary>Whether string <paramref name="number"/> of T was given in German (<see cref="Of"/>).</summary>
        public bool Gave(int number) => fitting.Contains(number) && entries[(Strings, number)].German.Length > 0;

        /// <summary>The short form of string <paramref name="number"/> of T; null when the file has none or the string itself stayed English.</summary>
        public string ShortOf(int number) => fitting.Contains(number) && entries.TryGetValue((Short, number), out var e) && e.German.Length > 0 ? e.German : null;

        /// <summary>What was put in place, for the log.</summary>
        public override string ToString() => $"{FileName}: {Found} texts in place; {Missing + Other} stay English, {Missing} of them not in the file, {Other} made for another edition of the game";
    }
}
