// SPDX-License-Identifier: GPL-3.0-only
// settings.json (Unity_DF_Alternative/Assets/DreamForge/Runtime/Settings/EngineSettings.cs, compiled into this project).
using System;
using System.Collections.Generic;
using System.IO;
using DreamForge.Settings;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace DreamForge.Tests
{
    public class EngineSettingsTests
    {
        string folder;

        [SetUp]
        public void MakeFolder()
        {
            folder = Path.Combine(Path.GetTempPath(), "dreamforge-settings-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
        }

        [TearDown]
        public void RemoveFolder() => Directory.Delete(folder, true);

        string FileWith(string text)
        {
            string path = Path.Combine(folder, EngineSettings.FileName);
            if (text != null) File.WriteAllText(path, text);
            return path;
        }

        /// <summary>Without a usable file every player starts as in the original: a free cursor, no mouse look.</summary>
        [TestCase(null, TestName = "MissingFileMeansOriginal")]
        [TestCase("{ \"presentation\": ", TestName = "BrokenFileMeansOriginal")]
        [TestCase("[ \"Look\" ]", TestName = "FileWithoutObjectMeansOriginal")]
        public void NoUsableFileMeansOriginal(string text)
        {
            var log = new List<string>();
            var s = EngineSettings.Load(FileWith(text), log.Add);
            Assert.That(s.Presentation.MouseLook, Is.EqualTo(MouseLook.Original));
            Assert.That(s.Presentation.LookSensitivity, Is.EqualTo(PresentationSettings.DefaultLookSensitivity));
            Assert.That(log, Has.Count.EqualTo(1), "one log line says why the defaults hold");
        }

        /// <summary>A file the player broke (a comma for the decimal point) is never written over: saving refuses and says why.</summary>
        [Test]
        public void ABrokenFileIsNotWrittenOver()
        {
            const string text = "{ \"presentation\": { \"lookSensitivity\": 0,2 }, \"simulation\": { } }";
            string path = FileWith(text);
            var s = EngineSettings.Load(path, null);
            Assert.That(s.Problem, Does.Contain(EngineSettings.FileName), "the list shows why");
            s.Presentation.MouseLook = MouseLook.Look;
            Assert.Throws<InvalidOperationException>(() => s.Save(path));
            Assert.That(File.ReadAllText(path), Is.EqualTo(text), "the file stays as the player wrote it");
        }

        /// <summary>A value the engine doesn't know (a typo, a number, a later version's value) falls back to the original, without an exception.</summary>
        [TestCase("\"Sideways\"")]
        [TestCase("\"1\"")]
        [TestCase("1")]
        public void UnknownValueMeansOriginal(string mouseLook)
        {
            var log = new List<string>();
            var s = EngineSettings.Load(FileWith("{ \"presentation\": { \"mouseLook\": " + mouseLook + ", \"lookSensitivity\": -1 } }"), log.Add);
            Assert.That(s.Presentation.MouseLook, Is.EqualTo(MouseLook.Original));
            Assert.That(s.Presentation.LookSensitivity, Is.EqualTo(PresentationSettings.DefaultLookSensitivity));
            Assert.That(log, Has.Count.EqualTo(2), "each unusable value is reported");
        }

        /// <summary>Smoke test: the list's switch saves, the game reads it back, and whatever else the file holds stays.</summary>
        [Test]
        public void SaveThenLoadKeepsTheValuesAndTheRest()
        {
            string path = FileWith("{ \"simulation\": { \"pathfinder\": \"Original\" }, \"presentation\": { \"later\": true } }");
            var s = EngineSettings.Load(path, null);
            s.Presentation.MouseLook = MouseLook.Look;
            s.Presentation.LookSensitivity = 0.2;
            s.Save(path);

            var again = EngineSettings.Load(path, null);
            Assert.That(again.Presentation.MouseLook, Is.EqualTo(MouseLook.Look));
            Assert.That(again.Presentation.LookSensitivity, Is.EqualTo(0.2));
            var json = JObject.Parse(File.ReadAllText(path));
            Assert.That((string)json["simulation"]["pathfinder"], Is.EqualTo("Original"));
            Assert.That((bool)json["presentation"]["later"], Is.True);
            Assert.That((string)json["presentation"]["mouseLook"], Is.EqualTo("Look"), "written by name");
        }
    }
}
