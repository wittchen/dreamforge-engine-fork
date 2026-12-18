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

        /// <summary>A level with S's header (texture tables) shows the fields read from it, not M's left empty.</summary>
        [Test]
        public void AHeaderOfTextureTablesShowsItsOwnFields()
        {
            var lv = new Level
            {
                Header = new LevelHeader
                {
                    Width = 1, Height = 1, Format = LevelHeaderFormat.TextureTables, CeilingTexture = 5, FloorTexture = 6, WallHeightClass = 2,
                    Sky = 0xFF, CeilingColour = 3, FloorColour = 4, Music = 7, FogRange = 9, RespawnTypes = new short[] { 0x10, 0x11, -1 },
                },
                Cells = new[] { new Cell(0, 0) },
                TriggerLists = Array.Empty<TriggerList>(),
                Automap = Array.Empty<byte>(),
            };
            Assert.That(LevelReport.Format(lv).Split('\n')[1],
                        Is.EqualTo("header ceiling_texture 5 floor_texture 6 wall_height_class 2 sky 255 colours 3 4 music 7 fog_range 9 respawn_types 16,17,-1"));
        }
    }
}
