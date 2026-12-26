// SPDX-License-Identifier: GPL-3.0-only
// game_text package: locks texte.txt into the package the game list offers as "Get German texts" (Formats/TextPackage,
// docs/translation.md, "The package"), then opens it with the engine's own code and compares every byte. The last line is
// the entry for the game's profile (GameProfile.GermanTexts).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;

namespace DreamForge.GameTextTool
{
    static class Packing
    {
        /// <summary>How many of the game's entries it takes together to open a package.</summary>
        const int Locks = 24;

        /// <summary>Null when the package is written and right, else what is wrong.</summary>
        public static string Run(string key, string germanFolder, string outFolder)
        {
            var profile = GameProfile.All.First(p => p.Key == key);
            string source = Path.Combine(germanFolder, GameTranslation.FileName);
            if (!File.Exists(source)) return $"no {GameTranslation.FileName} yet (game_text build {key})";
            byte[] texts = File.ReadAllBytes(source);
            GameTranslation.Parse(new UTF8Encoding(false, true).GetString(texts), key);     // throws when the game couldn't read it

            // From the installed folder only: a copy without its disc has that one too.
            string install = DataPaths.OwnFolders(DataPaths.Load(out _), key)[0];
            var files = Enumerable.Range(0, 10).Select(n => (Res: n, Path: DataPaths.FindFile(new[] { install }, "RES" + n))).Where(f => f.Path != null)
                                  .Select(f => (f.Res, File: ResFile.Open(f.Path))).ToList();
            var (entries, originals) = Choose(files);
            if (entries.Count < Locks) return $"the game's RES files have only {entries.Count} entries to lock with";

            byte[] package = TextPackage.Write(key, Notice(profile), texts, entries, originals);
            Directory.CreateDirectory(outFolder);
            string path = Path.Combine(outFolder, profile.GermanTexts.File);
            File.WriteAllBytes(path, package);
            var info = new PackageInfo { Release = profile.GermanTexts.Release, File = profile.GermanTexts.File, Size = package.Length, Sha256 = Convert.ToHexStringLower(SHA256.HashData(package)) };
            Console.WriteLine($"{key}: {texts.Length} bytes of {GameTranslation.FileName}, locked with {entries.Count} entries of {entries.Select(e => e.Res).Distinct().Count()} RES files, {info.Size} bytes as {info.File}");

            string temp = Path.Combine(Path.GetTempPath(), "dreamforge-text-package-" + Guid.NewGuid().ToString("N"));
            try
            {
                if (TextInstall.Install(path, info, key, temp) is { } problem) return "it doesn't open: " + problem;
                if (!File.ReadAllBytes(Path.Combine(temp, GameTranslation.FileName)).AsSpan().SequenceEqual(texts)) return $"{GameTranslation.FileName} came out different";
            }
            finally { if (Directory.Exists(temp)) Directory.Delete(temp, true); }
            Console.WriteLine($"{key}: opened with the game's files, {GameTranslation.FileName} came out the same, byte by byte");
            Console.WriteLine($"GermanTexts = new PackageInfo {{ Release = TextInstall.Release, File = \"{info.File}\", Size = {info.Size}, Sha256 = \"{info.Sha256}\" }},");
            return null;
        }

        /// <summary>The largest entries, taken from each RES file by turns, so that no single file opens a package.</summary>
        static (List<(int Res, int Entry)>, List<byte[]>) Choose(List<(int Res, ResFile File)> files)
        {
            var entries = new List<(int, int)>();
            var originals = new List<byte[]>();
            var largest = files.Select(f => (f.Res, f.File, Entries: f.File.Entries.Where(e => e.Kind != ResEntryKind.Invalid && e.Size >= 256).OrderByDescending(e => e.Size).ThenBy(e => e.Index).Take(Locks).ToList())).ToList();
            for (int turn = 0; turn < Locks; turn++)
                foreach (var f in largest)
                    if (turn < f.Entries.Count && entries.Count < Locks)
                    {
                        entries.Add((f.Res, f.Entries[turn].Index));
                        originals.Add(f.File.ReadEntry(f.Entries[turn]));
                    }
            return (entries, originals);
        }

        /// <summary>The text at the start of the package, which the engine also leaves beside texte.txt (TextInstall.NoteName).</summary>
        static string Notice(GameProfile game) =>
$@"Deutsche Texte für {game.Title}

Eine inoffizielle Übersetzung für die DreamForge-Engine
(https://github.com/wittchen/dreamforge-engine-fork), nicht von den Rechteinhabern des Spiels
und nicht von ihnen geprüft. Sie ist kostenlos und nicht für kommerzielle Zwecke. Das Spiel
und seine Texte gehören ihren Rechteinhabern; das Paket ist mit den Dateien des Spiels
verschlossen und geht nur neben einer eigenen Kopie des Originals auf.

German texts for {game.Title}: an unofficial translation, free of charge and not for commercial
use, neither made nor checked by the game's rights holders, to whom the game and its texts
belong. The package is locked with the game's own files and opens only beside your own copy.
";
    }
}
