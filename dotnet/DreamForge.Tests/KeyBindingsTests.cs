// SPDX-License-Identifier: GPL-3.0-only
// The keys the player can change: the section "keys" of settings.json (Runtime/Settings/KeyBindings.cs, EngineSettings.cs).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DreamForge.Settings;
using DreamForge.World;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace DreamForge.Tests
{
    public class KeyBindingsTests
    {
        string path;

        [SetUp]
        public void NewFile() => path = Path.Combine(Path.GetTempPath(), "dreamforge-keys-" + Guid.NewGuid().ToString("N") + ".json");

        [TearDown]
        public void RemoveFile() => File.Delete(path);

        EngineSettings Read(string keys, Action<string> log = null)
        {
            File.WriteAllText(path, "{ \"keys\": " + keys + " }");
            return EngineSettings.Load(path, log);
        }

        static IEnumerable<GameKey> All => Enumerable.Range(0, KeyBindings.Count).Select(i => (GameKey)i);
        static string Of(KeyBindings k, GameKey what) => string.Join(" ", Enumerable.Range(0, KeyBindings.Slots).Select(s => k.Key(what, s)).Where(key => key != null));
        static string Text(KeyBindings k) => string.Join(", ", All.Select(what => $"{what} {Of(k, what)}"));
        static readonly string Defaults = Text(new KeyBindings());

        /// <summary>What can't be used in the file is passed over and reported, and the default holds instead; the player's other keys stay.</summary>
        [TestCase("{}", "B", 0)]
        [TestCase("{ \"pause\": [\"N\"] }", "N", 0)]
        [TestCase("{ \"pause\": [\"n\", \"F5\"] }", "N F5", 0)]
        [TestCase("{ \"pause\": \"N\" }", "N", 0)]
        [TestCase("{ \"pause\": [\"Nonsense\"] }", "B", 1)]
        [TestCase("{ \"pause\": [\"Nonsense\", \"N\"] }", "N", 1)]
        [TestCase("{ \"pause\": [\"N\", \"N\"] }", "N", 1)]
        [TestCase("{ \"pause\": [\"N\", \"J\", \"K\"] }", "N J", 1)]
        [TestCase("{ \"pause\": [\"Escape\"] }", "B", 1)]
        [TestCase("{ \"pause\": [\"UpArrow\"] }", "B", 1)]
        [TestCase("{ \"pause\": [] }", "B", 0)]
        [TestCase("{ \"pause\": 5 }", "B", 1)]
        [TestCase("{ \"pause\": null }", "B", 1)]
        [TestCase("7", "B", 0)]
        public void WhatIsWrongInTheFileMeansTheDefault(string keys, string pause, int reported)
        {
            var log = new List<string>();
            var k = Read(keys, log.Add).Keys;
            Assert.That((Of(k, GameKey.Pause), log.Count), Is.EqualTo((pause, reported)));
        }

        /// <summary>A key named twice belongs to the first action; one the player gave away is no default any more, so an action that came later has none until it is free.</summary>
        [Test]
        public void ThePlayersKeysComeBeforeTheDefaults()
        {
            var k = Read("{ \"pause\": [\"T\"], \"frame\": [\"T\"], \"turnLeft\": [\"A\"] }").Keys;
            Assert.That((Of(k, GameKey.Pause), Of(k, GameKey.Frame), Of(k, GameKey.TimeOfDay)), Is.EqualTo(("T", "H", "")));
            Assert.That((k.Lacks(GameKey.TimeOfDay), k.Lacks(GameKey.Frame), k.Lacks(GameKey.TurnRight)), Is.EqualTo((true, false, false)), "shown as without a key; turning needs none");
            Assert.That((Of(k, GameKey.TurnLeft), Of(k, GameKey.StepLeft)), Is.EqualTo(("A", "LeftArrow")), "the rest of the default holds");
            k.Set(GameKey.Pause, 0, "N");
            Assert.That(Of(k, GameKey.TimeOfDay), Is.EqualTo("T"), "free again");
        }

        /// <summary>The file holds only what differs from the defaults, gives the same keys again, and keeps the actions of a later version.</summary>
        [Test]
        public void TheFileHoldsWhatWasChanged()
        {
            var s = Read("{ \"jump\": [\"J\"], \"pause\": [\"N\"] }");
            s.Keys.Set(GameKey.Pause, 0, "B");
            s.Keys.Set(GameKey.Frame, 1, "F9");
            s.Keys.Clear(GameKey.Forward, 1);
            s.Save(path);
            Assert.That(JObject.Parse(File.ReadAllText(path))["keys"].ToString(Newtonsoft.Json.Formatting.None), Is.EqualTo("{\"jump\":[\"J\"],\"forward\":[\"W\"],\"frame\":[\"H\",\"F9\"]}"));
            Assert.That(Text(EngineSettings.Load(path, null).Keys), Is.EqualTo(Text(s.Keys)));
            File.Delete(path);
            new EngineSettings().Save(path);
            Assert.That(JObject.Parse(File.ReadAllText(path)).ContainsKey("keys"), Is.False, "nothing changed, nothing written");
        }

        /// <summary>A key pressed for an action that is another's: exchanged for the one replaced, given up by an action that has a second one or needs none, refused when it is the only one.</summary>
        [TestCase(GameKey.Pause, 0, "N", KeyAnswer.Free, GameKey.Pause, "N", "N")]
        [TestCase(GameKey.Pause, 1, "N", KeyAnswer.Free, GameKey.Pause, "B N", "B N")]
        [TestCase(GameKey.Pause, 0, "T", KeyAnswer.Swap, GameKey.TimeOfDay, "T", "B")]
        [TestCase(GameKey.Pause, 0, "S", KeyAnswer.Swap, GameKey.Back, "S", "B DownArrow")]
        [TestCase(GameKey.TurnLeft, 0, "S", KeyAnswer.GivenUp, GameKey.Back, "S", "DownArrow")]
        [TestCase(GameKey.TurnLeft, 1, "Q", KeyAnswer.OnlyKey, GameKey.QuickSave, "", "Q")]
        [TestCase(GameKey.Forward, 1, "T", KeyAnswer.OnlyKey, GameKey.TimeOfDay, "W UpArrow", "T")]
        [TestCase(GameKey.Forward, 0, "UpArrow", KeyAnswer.Free, GameKey.Forward, "UpArrow W", "UpArrow W")]
        [TestCase(GameKey.Forward, 0, "W", KeyAnswer.Free, GameKey.Forward, "W UpArrow", "W UpArrow")]
        [TestCase(GameKey.Pause, 1, "B", KeyAnswer.Free, GameKey.Pause, "B", "B")]
        [TestCase(GameKey.TurnLeft, 0, "UpArrow", KeyAnswer.GivenUp, GameKey.Forward, "UpArrow", "W")]
        [TestCase(GameKey.Pause, 0, "UpArrow", KeyAnswer.OnlyMoves, GameKey.Pause, "B", "B")]
        public void AKeyOfAnother(GameKey what, int slot, string key, KeyAnswer answer, GameKey owner, string mine, string theirs)
        {
            var k = new KeyBindings();
            Assert.That(k.Ask(what, slot, key), Is.EqualTo((answer, owner)));
            Assert.That(k.Set(what, slot, key), Is.EqualTo(answer <= KeyAnswer.GivenUp));
            Assert.That((Of(k, what), Of(k, owner)), Is.EqualTo((mine, theirs)));
            k.Reset();
            Assert.That(Text(k), Is.EqualTo(Defaults));
        }

        /// <summary>Nobody locks himself out: the keys that lead through the menu, end a text or do something on the keypad can't be given away, and the last key of an action that has one by default can't be taken from it.</summary>
        [Test]
        public void NobodyIsLockedOut()
        {
            var k = new KeyBindings();
            foreach (string key in SimulationKeys.Fixed.Select(e => e.Key).Concat(new[] { "Enter", "NumpadEnter", "Backspace", "LeftMeta", "RightMeta", "None", null }))
                Assert.That((k.Ask(GameKey.Forward, 0, key).Answer, k.Set(GameKey.Forward, 0, key)), Is.EqualTo((KeyAnswer.Fixed, false)), key);
            foreach (var what in All)
            {
                k.Clear(what, 1);
                Assert.That(k.Clear(what, 0), Is.False, $"{what}");
            }
            Assert.That(All.Where(what => k.Key(what) == null), Is.EqualTo(new[] { GameKey.TurnLeft, GameKey.TurnRight, GameKey.Raise, GameKey.Lower }), "without a key by default");
            k.Set(GameKey.TurnLeft, 0, "Comma");
            Assert.That((k.Clear(GameKey.TurnLeft, 0), k.Key(GameKey.TurnLeft)), Is.EqualTo((true, (string)null)));
        }
    }
}
