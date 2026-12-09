// SPDX-License-Identifier: GPL-3.0-only
// Shared helper for tests that read the user's game data: finds data-path.txt and the local goldens file.
// Expected values derived from game data are generated on the first run and never committed (docs/architecture.md, Testing).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using DreamForge.Simulation;
using NUnit.Framework;

namespace DreamForge.Tests
{
    public static class GameData
    {
        static readonly object GoldensLock = new object();

        public static string RepoRoot => Architecture.RepoRoot.Find();

        public static string GoldensPath => Path.Combine(RepoRoot, "dotnet", "DreamForge.Tests", "goldens.local.json");

        /// <summary>Full path of a game file; the test is ignored when the data is not there.
        /// The message names only the data-path.txt keys, never the paths they hold.</summary>
        public static string Require(string game, string fileName)
        {
            DataPaths.HostCandidates = new[] { Path.Combine(RepoRoot, DataPaths.FileName) };
            string path = DataPaths.Resolve(game, fileName, null, out _);
            if (path == null)
                Assert.Ignore($"{fileName} of '{game}' not found: needs {DataPaths.FileName} at the repository root " +
                              $"with a '{game}.install' or '{game}.cd' entry (or {DataPaths.EnvVar}).");
            return path;
        }

        /// <summary>Full path of SAVE.DAT in save folder <paramref name="folder"/> of the game folder (any case); the
        /// test is ignored when it is not there.</summary>
        public static string RequireSave(string game, string folder = "SAVE01")
        {
            string dir = Path.GetDirectoryName(Require(game, "INIT"));
            string sub = Directory.GetDirectories(dir).FirstOrDefault(d => string.Equals(Path.GetFileName(d), folder, StringComparison.OrdinalIgnoreCase));
            string path = sub != null ? DataPaths.FindFile(new[] { sub }, "SAVE.DAT") : null;
            if (path == null) Assert.Ignore($"{folder}/SAVE.DAT of '{game}' not found in its game folder.");
            return path;
        }

        /// <summary>
        /// Compares <paramref name="actual"/> with the stored section. Without a stored section it is written and the
        /// test is inconclusive; afterwards every missing, extra or different item fails the test by name.
        /// </summary>
        public static void MatchGoldens(string section, IDictionary<string, string> actual)
        {
            SortedDictionary<string, SortedDictionary<string, string>> all;
            lock (GoldensLock)
            {
                string file = GoldensPath;
                all = File.Exists(file)
                    ? JsonSerializer.Deserialize<SortedDictionary<string, SortedDictionary<string, string>>>(File.ReadAllText(file))
                    : new SortedDictionary<string, SortedDictionary<string, string>>(StringComparer.Ordinal);
                if (!all.ContainsKey(section))
                {
                    all[section] = new SortedDictionary<string, string>(actual, StringComparer.Ordinal);
                    File.WriteAllText(file, JsonSerializer.Serialize(all, new JsonSerializerOptions { WriteIndented = true }) + "\n");
                    Assert.Inconclusive($"goldens for '{section}' ({actual.Count} items) written to {file}; run again to compare.");
                }
            }

            var expected = all[section];
            var problems = new List<string>();
            foreach (var kv in expected)
            {
                if (!actual.TryGetValue(kv.Key, out string got)) problems.Add($"{kv.Key}: missing (expected {kv.Value})");
                else if (got != kv.Value) problems.Add($"{kv.Key}: expected {kv.Value}, got {got}");
            }
            foreach (var key in actual.Keys.Where(k => !expected.ContainsKey(k)).OrderBy(k => k, StringComparer.Ordinal))
                problems.Add($"{key}: not in goldens (got {actual[key]})");
            if (problems.Count > 0)
                Assert.Fail($"{section}: {problems.Count} of {Math.Max(expected.Count, actual.Count)} items differ from {GoldensPath}" +
                            " (delete the section to regenerate it after an intended change):\n  " +
                            string.Join("\n  ", problems.Take(20)) + (problems.Count > 20 ? $"\n  ... {problems.Count - 20} more" : ""));
        }

        /// <summary>First 16 hex digits of SHA-256: plenty to notice a change.</summary>
        public static string Hash(byte[] data)
        {
            using var sha = SHA256.Create();
            var sb = new StringBuilder(16);
            foreach (byte b in sha.ComputeHash(data).Take(8)) sb.Append(b.ToString("x2"));
            return sb.ToString();
        }

        public static string Hash(string text) => Hash(Encoding.UTF8.GetBytes(text));
    }
}
