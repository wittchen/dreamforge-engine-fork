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
