// SPDX-License-Identifier: GPL-3.0-only
// The check before the game list (Simulation.GameCheck; docs/data-setup.md, section 3), on empty stand-in files.
using System;
using System.Collections.Generic;
using System.IO;
using DreamForge.Simulation;
using NUnit.Framework;

namespace DreamForge.Tests
{
    public class GameCheckTests
    {
        const string Key = "game";
        string folder;

        [SetUp]
        public void MakeFolder()
        {
            folder = Path.Combine(Path.GetTempPath(), "dreamforge-gamecheck-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
        }

        [TearDown]
        public void RemoveFolder() => Directory.Delete(folder, true);

        Dictionary<string, string> Map() => DataPaths.Parse($"{Key}.install = {folder}\n");

        void Files(params string[] names)
        {
            foreach (string name in names) File.WriteAllBytes(Path.Combine(folder, name), Array.Empty<byte>());
        }

        static int Count32(string path) => 32;

        [Test]
        public void NoLineForTheGameIsMissing()
        {
            var result = GameCheck.Check(DataPaths.Parse("other.install = /nowhere\n"), Key, 32, Count32);
            Assert.That(result.Readiness, Is.EqualTo(GameReadiness.Missing));
            Assert.That(result.Message, Does.Contain($"'{Key}.install'"));
        }

        /// <summary>An unreadable data-path.txt is not reported as a missing one.</summary>
        [Test]
        public void AnUnreadableDataPathIsNotCalledMissing()
        {
            Assert.That(GameCheck.Check(null, Key, 32, Count32).Message, Does.StartWith("no "));
            var result = GameCheck.Check(null, Key, 32, Count32, "UnauthorizedAccessException: denied");
            Assert.That(result.Readiness, Is.EqualTo(GameReadiness.Missing));
            Assert.That(result.Message, Is.EqualTo($"{DataPaths.FileName} can't be read"));
        }

        [Test]
        public void AMissingFileIsNamed()
        {
            Files("levels.dat", "COLORS");   // any case counts; RES4 is missing
            var result = GameCheck.Check(Map(), Key, 32, Count32);
            Assert.That(result.Readiness, Is.EqualTo(GameReadiness.Missing));
            Assert.That(result.Message, Does.StartWith("RES4 not found"));
        }

        [Test]
        public void WrongLevelCountIsAWarningAndStartable()
        {
            Files(GameCheck.RequiredFiles);
            var result = GameCheck.Check(Map(), Key, 32, path => 31);
            Assert.That(result.Readiness, Is.EqualTo(GameReadiness.Warning));
            Assert.That(result.CanStart, Is.True);
            Assert.That(result.Message, Is.EqualTo("LEVELS.DAT has 31 levels, 32 expected"));
        }

        /// <summary>
        /// A game whose profile names a file of sky pictures (S: RES8) warns when it is missing and stays startable; a
        /// game without one (M, P) is not checked for it.
        /// </summary>
        [Test]
        public void MissingSkyPicturesAreAWarningAndStartable()
        {
            Files(GameCheck.RequiredFiles);
            var result = GameCheck.Check(Map(), Key, 32, Count32, skyPictures: "RES8");
            Assert.That(result.Readiness, Is.EqualTo(GameReadiness.Warning));
            Assert.That(result.CanStart, Is.True);
            Assert.That(result.Message, Is.EqualTo("RES8 not found: the sky has no clouds, sun, moon or mountains"));
            Assert.That(GameCheck.Check(Map(), Key, 32, Count32).Readiness, Is.EqualTo(GameReadiness.Ready), "no sky file named");
            Assert.That(GameCheck.Check(Map(), Key, 32, path => 31, skyPictures: "RES8").Message,
                        Is.EqualTo("LEVELS.DAT has 31 levels, 32 expected; RES8 not found: the sky has no clouds, sun, moon or mountains"),
                        "both warnings");

            Files("res8");   // any case counts
            Assert.That(GameCheck.Check(Map(), Key, 32, Count32, skyPictures: "RES8").Readiness, Is.EqualTo(GameReadiness.Ready));
        }

        /// <summary>
        /// A game that takes its party from a save (its world on the simulation) is missing without INIT, without a SAVEnn
        /// folder with a SAVE.DAT beside it, or when no SAVE.DAT reads; a game that takes none is not checked for it.
        /// </summary>
        [Test]
        public void AGameThatTakesItsPartyFromASaveNeedsOneThatReads()
        {
            Files(GameCheck.RequiredFiles);
            Action<string> reads = path => { };
            Assert.That(GameCheck.Check(Map(), Key, 32, Count32).Readiness, Is.EqualTo(GameReadiness.Ready), "no save asked for");
            var result = GameCheck.Check(Map(), Key, 32, Count32, readSave: reads);
            Assert.That((result.Readiness, result.Message), Is.EqualTo((GameReadiness.Missing, $"INIT not found in: {folder}")));

            Files("init");   // any case counts
            Directory.CreateDirectory(Path.Combine(folder, "SAVE01"));
            result = GameCheck.Check(Map(), Key, 32, Count32, readSave: reads);
            Assert.That((result.Readiness, result.Message),
                        Is.EqualTo((GameReadiness.Missing, "no SAVEnn folder with a SAVE.DAT beside INIT: the game takes its party from a save")),
                        "a SAVEnn folder without a SAVE.DAT gives none");

            File.WriteAllBytes(Path.Combine(folder, "SAVE01", "save.dat"), Array.Empty<byte>());
            result = GameCheck.Check(Map(), Key, 32, Count32, readSave: path => throw new InvalidDataException("too short"));
            Assert.That((result.Readiness, result.Message),
                        Is.EqualTo((GameReadiness.Missing, "no SAVE.DAT can be read (1 found; the last: InvalidDataException: too short)")));

            var read = new List<string>();
            result = GameCheck.Check(Map(), Key, 32, Count32, readSave: read.Add);
            Assert.That((result.Readiness, read.Count, Path.GetFileName(Path.GetDirectoryName(read[0]))), Is.EqualTo((GameReadiness.Ready, 1, "SAVE01")),
                        "the save that reads makes the game ready");
        }

        [Test]
        public void UnreadableLevelsFileIsMissing()
        {
            Files(GameCheck.RequiredFiles);
            var result = GameCheck.Check(Map(), Key, 32, path => throw new InvalidDataException("too short"));
            Assert.That(result.Readiness, Is.EqualTo(GameReadiness.Missing));
            Assert.That(result.Message, Does.StartWith("LEVELS.DAT can't be read: InvalidDataException"));
        }

        [Test]
        public void ReadyWithTheRightCount()
        {
            Files(GameCheck.RequiredFiles);
            string counted = null;
            var result = GameCheck.Check(Map(), Key, 32, path => { counted = path; return 32; });
            Assert.That(result.Readiness, Is.EqualTo(GameReadiness.Ready));
            Assert.That(Path.GetFileName(counted), Is.EqualTo("LEVELS.DAT"), "the count comes from LEVELS.DAT");
        }
    }
}
