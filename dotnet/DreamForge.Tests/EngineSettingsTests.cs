// SPDX-License-Identifier: GPL-3.0-only
// settings.json (Unity_DF_Alternative/Assets/DreamForge/Runtime/Settings/EngineSettings.cs, compiled into this project).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DreamForge.Core;
using DreamForge.Games;
using DreamForge.Settings;
using DreamForge.Simulation;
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
            Assert.That(s.Problem.English, Does.Contain(EngineSettings.FileName), "the list shows why");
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

        // The menu's settings, one after another, to compare them all at once.
        static string Menu(EngineSettings s) =>
            $"{s.Presentation.HdPictures} {s.Presentation.InBetweenFrames} {s.Presentation.FrameRate} {s.Presentation.DisplaySize} {s.Presentation.LookPercent} " +
            $"{s.Play.WalkingPace} {s.Play.Enemies} {s.Play.PauseOnSight} {s.Play.Autosave}";
        const string MenuDefaults = "True False Sixty 100 100 100 Normal False True";

        /// <summary>A value of the menu's settings that is wrong or out of its range means the default, alone and reported, whatever the others are.</summary>
        [TestCase("presentation", "\"hdPictures\": 0")]
        [TestCase("presentation", "\"frameRate\": 60")]
        [TestCase("presentation", "\"frameRate\": \"Ninety\"")]
        [TestCase("presentation", "\"displaySize\": 125")]
        [TestCase("presentation", "\"displaySize\": 74")]
        [TestCase("presentation", "\"displaySize\": \"110\"")]
        [TestCase("presentation", "\"lookSensitivity\": 0.029")]
        [TestCase("presentation", "\"lookSensitivity\": 0.37")]
        [TestCase("play", "\"walkingPace\": 49")]
        [TestCase("play", "\"walkingPace\": 99999999999999999999")]
        [TestCase("play", "\"enemies\": 1")]
        [TestCase("play", "\"pauseOnSight\": \"true\"")]
        [TestCase("play", "\"autosave\": null")]
        public void AnUnusableValueMeansTheDefault(string section, string value)
        {
            var log = new List<string>();
            Assert.That(Menu(EngineSettings.Load(FileWith("{ \"" + section + "\": { " + value + " } }"), log.Add)), Is.EqualTo(MenuDefaults));
            Assert.That(log, Has.Count.EqualTo(1));
        }

        /// <summary>The menu reads the file, changes one value and writes it: the value is there with the next start, at the ends of its range too, and all else stays.</summary>
        [Test]
        public void TheMenusSettingsAreKept()
        {
            string path = FileWith("{ \"play\": { \"later\": 7 } }");
            void Change(Action<EngineSettings> change)
            {
                var s = EngineSettings.Load(path, null);
                change(s);
                s.Save(path);
            }
            Assert.That(Menu(EngineSettings.Load(path, null)), Is.EqualTo(MenuDefaults));
            Change(s => s.Presentation.HdPictures = false);
            Change(s => s.Presentation.InBetweenFrames = true);
            Change(s => s.Presentation.FrameRate = FrameRate.Display);
            Change(s => s.Presentation.DisplaySize = 120);
            Change(s => s.Presentation.LookPercent = 300);
            Change(s => s.Play.WalkingPace = 50);
            Change(s => s.Play.Enemies = EnemyPace.VerySlow);
            Change(s => s.Play.PauseOnSight = true);
            Change(s => s.Play.Autosave = false);
            Assert.That(Menu(EngineSettings.Load(path, null)), Is.EqualTo("False True Display 120 300 50 VerySlow True False"));
            Change(s => { s.Presentation.DisplaySize = 75; s.Presentation.LookPercent = 25; s.Play.WalkingPace = 150; });
            Assert.That(Menu(EngineSettings.Load(path, null)), Is.EqualTo("False True Display 75 25 150 VerySlow True False"));
            Assert.That((int)JObject.Parse(File.ReadAllText(path))["play"]["later"], Is.EqualTo(7));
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

        /// <summary>
        /// The language is the one chosen; a file from before the common switch gives the one Strahd's Possession was played
        /// in, not the one the news were read in, and else it is English.
        /// </summary>
        [TestCase("{ \"languages\": { \"news\": \"en\", \"strahd\": \"de\" } }", "de", TestName = "Language: taken over from the game")]
        [TestCase("{ \"languages\": { \"news\": \"de\" } }", "en", TestName = "Language: the news alone don't count")]
        [TestCase("{ \"language\": \"en\", \"languages\": { \"strahd\": \"de\" } }", "en", TestName = "Language: the choice goes before the old one")]
        [TestCase("{ \"language\": \"fr\", \"languages\": { \"strahd\": \"de\" } }", "en", TestName = "Language: unknown")]
        public void TheLanguageIsTheChosenOneOrTheOldOne(string text, string language) =>
            Assert.That(EngineSettings.Load(FileWith(text), null).Language, Is.EqualTo(language));

        /// <summary>The old choice, once taken over, holds over the next save, and the old keys stay in the file for a version that reads them.</summary>
        [Test]
        public void TheOldLanguagesStayInTheFile()
        {
            string path = FileWith("{ \"languages\": { \"news\": \"de\", \"strahd\": \"de\" } }");
            EngineSettings.Load(path, null).Save(path);
            var json = JObject.Parse(File.ReadAllText(path));
            Assert.That((string)json["language"], Is.EqualTo("de"));
            Assert.That(json["languages"]?.ToString(Newtonsoft.Json.Formatting.None), Is.EqualTo("{\"news\":\"de\",\"strahd\":\"de\"}"));
        }

        /// <summary>German plays Strahd's Possession in its German edition where data-path.txt names it, and the other games as they are.</summary>
        [TestCase("de", "strahd-de")]
        [TestCase("en", "strahd")]
        public void TheLanguageChoosesTheEdition(string language, string strahd)
        {
            var before = DataPaths.Languages;
            try
            {
                var s = new EngineSettings { Language = language };
                DataPaths.Languages = s.GameLanguages();
                var map = DataPaths.Parse("strahd.install = /a\nstrahd-de.install = /b\nmenzo.install = /c\nprophet.install = /d\n");
                Assert.That(GameProfile.All.Select(p => DataPaths.EditionKey(map, p.Key)), Is.EquivalentTo(new[] { strahd, "menzo", "prophet" }));
                Assert.That(GameProfile.All.Select(s.EditionWanted), Is.EquivalentTo(new[] { strahd, "menzo", "prophet" }), "the one the list sets up");
            }
            finally { DataPaths.Languages = before; }
        }

        /// <summary>A language that can't be written is not chosen, or the next switch saved would write it without a word.</summary>
        [Test]
        public void AChoiceThatCantBeWrittenChangesNothing()
        {
            string path = FileWith(null);
            var s = EngineSettings.Load(path, null);
            Directory.CreateDirectory(path + ".part");
            Assert.That(() => ProgramText.Choose(s, ProgramText.GermanCode, path), Throws.Exception);
            Assert.That((s.Language, ProgramText.German), Is.EqualTo(("en", false)));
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
            s.Language = "de";
            s.Save(path);

            var again = EngineSettings.Load(path, null);
            Assert.That(again.Presentation.MouseLook, Is.EqualTo(MouseLook.Look));
            Assert.That(again.Presentation.LookSensitivity, Is.EqualTo(0.2));
            Assert.That(again.Presentation.Style, Is.EqualTo(PlayStyle.Original));
            Assert.That(again.Language, Is.EqualTo("de"));
            var json = JObject.Parse(File.ReadAllText(path));
            Assert.That((string)json["simulation"]["pathfinder"], Is.EqualTo("Original"));
            Assert.That((bool)json["presentation"]["later"], Is.True);
            Assert.That((string)json["presentation"]["mouseLook"], Is.EqualTo("Look"), "written by name");
        }
    }
}
