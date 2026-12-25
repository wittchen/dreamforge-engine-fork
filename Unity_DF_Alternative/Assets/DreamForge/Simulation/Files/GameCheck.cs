// SPDX-License-Identifier: GPL-3.0-only
// Checks one game's files before it can be started from the game list (docs/data-setup.md, section 3).
using System;
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Formats;

namespace DreamForge.Simulation
{
    public enum GameReadiness
    {
        /// <summary>Everything found; the game can start.</summary>
        Ready,
        /// <summary>The game can start, but something differs from the known release (for example the level count).</summary>
        Warning,
        /// <summary>The game can't start: no entry in data-path.txt, or a file is missing or unreadable.</summary>
        Missing,
    }

    /// <summary>The outcome of <see cref="GameCheck.Check"/>: the state and, unless the game is ready, one sentence why.</summary>
    public sealed class GameCheckResult
    {
        public GameReadiness Readiness;
        public BothLanguages Message;
        public bool CanStart => Readiness != GameReadiness.Missing;

        public GameCheckResult(GameReadiness readiness, BothLanguages message)
        {
            Readiness = readiness;
            Message = message;
        }
    }

    [NotOriginal(NotOriginalKind.Addition, "the check before the game list; the original starts each game with its own program")]
    public static class GameCheck
    {
        public const string LevelsFileName = "LEVELS.DAT";

        /// <summary>The files every game needs to start a level: its levels, its palettes and its wall textures.</summary>
        public static readonly string[] RequiredFiles = { LevelsFileName, "COLORS", "RES4" };

        /// <summary>
        /// Checks the game with data-path.txt key <paramref name="key"/> in the loaded data-path.txt (<paramref name="map"/>,
        /// null when there is none or, with <paramref name="mapError"/>, when it couldn't be read): its folders,
        /// <see cref="RequiredFiles"/> found in them ignoring case, and the number of levels in LEVELS.DAT, counted by
        /// <paramref name="countLevels"/> (the game: LevelsFile.Open(path).Count), against
        /// <paramref name="expectedLevels"/> (0: not checked). A different count is a warning; the game stays startable,
        /// because other releases may differ. So is a missing <paramref name="skyPictures"/>, the file of the sky's
        /// clouds, sun, moon and mountains (the profile's ViewLayout.SkyPictures; null: not checked): the sky is then
        /// drawn without them. A game that takes its party from a save (its world runs on the simulation) passes
        /// <paramref name="readSave"/> (the game: SaveGame.Open(path, its SaveLayout); null: not checked): it needs an INIT
        /// file and beside it a SAVEnn folder whose SAVE.DAT reads without an exception (<see cref="DataPaths.SaveFiles"/>),
        /// else it is missing. Never throws.
        /// </summary>
        public static GameCheckResult Check(Dictionary<string, string> map, string key, int expectedLevels, Func<string, int> countLevels,
                                            BothLanguages mapError = null, string skyPictures = null, Action<string> readSave = null)
        {
            if (map == null) return mapError != null ? Missing($"{DataPaths.FileName} can't be read", $"{DataPaths.FileName} lässt sich nicht lesen")
                                                : Missing($"no {DataPaths.FileName} found", $"keine {DataPaths.FileName} gefunden");
            var folders = DataPaths.GameFolders(map, key);
            if (folders.Count == 0) return Missing($"{DataPaths.FileName} has no '{key}.install' or '{key}.cd' line", $"in {DataPaths.FileName} fehlt eine Zeile '{key}.install' oder '{key}.cd'");

            string levels = null;
            foreach (string name in RequiredFiles)
            {
                string path;
                try { path = DataPaths.FindFile(folders, name); }
                catch (Exception e) { return Missing($"{name} can't be looked for: {e.GetType().Name}: {e.Message}", $"{name} lässt sich nicht suchen: {e.GetType().Name}: {e.Message}"); }
                if (path == null) return Missing($"{name} not found in: {string.Join("; ", folders)}", $"{name} nicht gefunden in: {string.Join("; ", folders)}");
                if (name == LevelsFileName) levels = path;
            }

            int count;
            try { count = countLevels(levels); }
            catch (Exception e) { return Missing($"{LevelsFileName} can't be read: {e.GetType().Name}: {e.Message}", $"{LevelsFileName} lässt sich nicht lesen: {e.GetType().Name}: {e.Message}"); }
            if (readSave != null)
            {
                var noSave = NoSave(folders, readSave);
                if (noSave != null) return new GameCheckResult(GameReadiness.Missing, noSave);
            }
            var warnings = new List<BothLanguages>();
            if (expectedLevels > 0 && count != expectedLevels)
                warnings.Add(new BothLanguages($"{LevelsFileName} has {count} levels, {expectedLevels} expected", $"{LevelsFileName} hat {count} Level, erwartet sind {expectedLevels}"));
            if (skyPictures != null)
            {
                string sky = null;
                var why = new BothLanguages("not found", "nicht gefunden");
                try { sky = DataPaths.FindFile(folders, skyPictures); }
                catch (Exception e) { why = new BothLanguages($"can't be looked for ({e.GetType().Name}: {e.Message})", $"lässt sich nicht suchen ({e.GetType().Name}: {e.Message})"); }
                if (sky == null)
                    warnings.Add(new BothLanguages($"{skyPictures} {why.English}: the sky has no clouds, sun, moon or mountains",
                                                   $"{skyPictures} {why.German}: Am Himmel fehlen Wolken, Sonne, Mond und Berge"));
            }
            return warnings.Count > 0 ? new GameCheckResult(GameReadiness.Warning, new BothLanguages(string.Join("; ", warnings.ConvertAll(w => w.English)), string.Join("; ", warnings.ConvertAll(w => w.German))))
                                      : new GameCheckResult(GameReadiness.Ready, null);
        }

        // Why no save can give the party, or null when one reads: INIT found, a SAVEnn folder beside it whose SAVE.DAT reads.
        static BothLanguages NoSave(List<string> folders, Action<string> readSave)
        {
            List<string> saves;
            try
            {
                string init = DataPaths.FindFile(folders, "INIT");
                if (init == null) return new BothLanguages($"INIT not found in: {string.Join("; ", folders)}", $"INIT nicht gefunden in: {string.Join("; ", folders)}");
                saves = DataPaths.SaveFiles(init, folders);
            }
            catch (Exception e) { return new BothLanguages($"the saves can't be looked for: {e.GetType().Name}: {e.Message}", $"die Spielstände lassen sich nicht suchen: {e.GetType().Name}: {e.Message}"); }
            if (saves.Count == 0)
                return new BothLanguages("no SAVEnn folder with a SAVE.DAT beside INIT: the game takes its party from a save",
                                         "neben INIT fehlt ein Ordner SAVEnn mit einer SAVE.DAT: Das Spiel nimmt seine Gruppe aus einem Spielstand");
            string last = null;
            foreach (string save in saves)
            {
                try
                {
                    readSave(save);
                    return null;
                }
                catch (Exception e) { last = $"{e.GetType().Name}: {e.Message}"; }
            }
            return new BothLanguages($"no SAVE.DAT can be read ({saves.Count} found; the last: {last})", $"keine SAVE.DAT lässt sich lesen ({saves.Count} gefunden; die letzte: {last})");
        }

        static GameCheckResult Missing(string english, string german) => new GameCheckResult(GameReadiness.Missing, new BothLanguages(english, german));
    }
}
