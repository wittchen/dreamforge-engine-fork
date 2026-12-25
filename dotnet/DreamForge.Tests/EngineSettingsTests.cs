// SPDX-License-Identifier: GPL-3.0-only
// settings.json (Unity_DF_Alternative/Assets/DreamForge/Runtime/Settings/EngineSettings.cs, compiled into this project).
using System;
using System.Collections.Generic;
using System.IO;
using DreamForge.Core;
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

        /// <summary>The news open by themselves once after an update, also from a version that noted none, and not after the first installation.</summary>
        [TestCase(null, false, false, TestName = "News: installed for the first time")]
        [TestCase("{ }", true, true, TestName = "News: updated from a version that noted none")]
        [TestCase("{ \"newsShown\": \"0.5.9\" }", true, true, TestName = "News: updated")]
        public void TheNewsOpenOnceAfterAnUpdate(string text, bool usedBefore, bool due)
        {
            string path = FileWith(text);
            var s = EngineSettings.Load(path, null);
            Assert.That(s.NewsDue("0.6.0", usedBefore, path), Is.EqualTo(due));
            Assert.That(EngineSettings.Load(path, null).NewsDue("0.6.0", true, path), Is.False, "the second start");
        }

        /// <summary>A write that fails (here the file beside it can't be made; a full disk) leaves the old settings whole.</summary>
        [Test]
        public void AFailedSaveLeavesTheOldFile()
        {
            const string text = "{ \"languages\": { \"strahd\": \"de\" } }";
            string path = FileWith(text);
            var s = EngineSettings.Load(path, null);
            Directory.CreateDirectory(path + ".part");
            Assert.That(() => s.Save(path), Throws.Exception);
            Assert.That(File.ReadAllText(path), Is.EqualTo(text));
        }

        /// <summary>News that weren't shown because the file couldn't be written are due again, also after a later save that works.</summary>
        [TestCase("{ }")]
        [TestCase("{ \"newsShown\": \"0.5.9\" }")]
        public void NewsThatCouldNotBeNotedAreDueAgain(string text)
        {
            string path = FileWith(text);
            var s = EngineSettings.Load(path, null);
            Directory.CreateDirectory(path + ".part");
            Assert.That(() => s.NewsDue("0.6.0", true, path), Throws.Exception);
            Directory.Delete(path + ".part");
            s.Save(path);   // the player flips a switch
            Assert.That(EngineSettings.Load(path, null).NewsDue("0.6.0", true, path), Is.True);
        }

        /// <summary>Smoke test: the list's switch saves, the game reads it back, and whatever else the file holds stays.</summary>
        [Test]
        public void SaveThenLoadKeepsTheValuesAndTheRest()
        {
            string path = FileWith("{ \"simulation\": { \"pathfinder\": \"Original\" }, \"presentation\": { \"later\": true } }");
            var s = EngineSettings.Load(path, null);
            s.Presentation.MouseLook = MouseLook.Look;
            s.Presentation.LookSensitivity = 0.2;
            s.Presentation.Style = PlayStyle.Original;
            s.Languages["strahd"] = "de";
            s.Save(path);

            var again = EngineSettings.Load(path, null);
            Assert.That(again.Presentation.MouseLook, Is.EqualTo(MouseLook.Look));
            Assert.That(again.Presentation.LookSensitivity, Is.EqualTo(0.2));
            Assert.That(again.Presentation.Style, Is.EqualTo(PlayStyle.Original));
            Assert.That(again.Languages, Is.EqualTo(new Dictionary<string, string> { ["strahd"] = "de" }));
            var json = JObject.Parse(File.ReadAllText(path));
            Assert.That((string)json["simulation"]["pathfinder"], Is.EqualTo("Original"));
            Assert.That((bool)json["presentation"]["later"], Is.True);
            Assert.That((string)json["presentation"]["mouseLook"], Is.EqualTo("Look"), "written by name");
        }
    }
}
