// SPDX-License-Identifier: GPL-3.0-only
// Test form of Runtime/Diagnostics/LevelMapLogger: every level of Menzoberranzan's LEVELS.DAT parsed and
// summarised (LevelReport map and records, record kinds, warnings), hashed and compared with local goldens.
// The logger shows one level; all of them are checked here, since parsing them all takes a moment.
using System;
using System.Collections.Generic;
using System.Linq;
using DreamForge.Formats;
using DreamForge.Games;
using NUnit.Framework;

namespace DreamForge.Tests
{
    public class LevelMapTests
    {
        [Test]
        public void MenzoLevelsParseAsBefore()
        {
            var file = LevelsFile.Open(GameData.Require("menzo", "LEVELS.DAT"));
            var items = new Dictionary<string, string>();
            for (int i = 0; i < file.Count; i++)
            {
                string value;
                try
                {
                    var lv = file.ReadLevel(i, Menzoberranzan.Profile.Levels);
                    var kinds = lv.Records.GroupBy(r => r.Kind).OrderBy(g => g.Key).Select(g => $"{g.Key}={g.Count()}");
                    string summary = LevelReport.Format(lv) + "\nkinds " + string.Join(", ", kinds) +
                                     "\nwarnings\n" + string.Join("\n", lv.Warnings);
                    value = $"{lv.Width}x{lv.Height} {lv.Records.Count} records {lv.Warnings.Count} warnings {GameData.Hash(summary)}";
                }
                catch (Exception ex)
                {
                    value = $"error {ex.GetType().Name}: {ex.Message}";
                }
                items[$"level {i:D2}"] = value;
            }
            Assert.That(items, Is.Not.Empty, "LEVELS.DAT has no levels");
            GameData.MatchGoldens("menzo levels", items);
        }
    }
}
