// SPDX-License-Identifier: GPL-3.0-only
// The first test on Stone Prophet's data: every level of its LEVELS.DAT reads through the game's profile to its last byte
// (docs/formats/levels.md; docs/PUBLISHABLE_FINDINGS.md F-31). Ignored without the game's data, like the other data tests.
using System;
using System.Collections.Generic;
using DreamForge.Formats;
using DreamForge.Games;
using NUnit.Framework;

namespace DreamForge.Tests
{
    public class StoneProphetLevelTests
    {
        [Test]
        public void EveryLevelReadsToItsLastByte()
        {
            var profile = StoneProphet.Profile;
            var file = LevelsFile.Open(GameData.Require(profile.Key, "LEVELS.DAT"));
            Assert.That(file.Count, Is.EqualTo(profile.LevelCount), "levels in LEVELS.DAT");

            var problems = new List<string>();
            for (int i = 0; i < file.Count; i++)
            {
                try
                {
                    var lv = file.ReadLevel(i, profile.Levels);
                    if (lv.BytesLeftOver != 0 || lv.Warnings.Count > 0)
                        problems.Add($"level {i}: {lv.BytesLeftOver} bytes left over; {string.Join("; ", lv.Warnings)}");
                }
                catch (Exception ex)
                {
                    problems.Add($"level {i}: {ex.GetType().Name}: {ex.Message}");
                }
            }
            Assert.That(problems, Is.Empty);
        }
    }
}
