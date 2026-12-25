// SPDX-License-Identifier: GPL-3.0-only
// Menzoberranzan and Stone Prophet in German (Games/GermanText.cs): the letters put into their fonts, and the engine's
// own sentences and words. The data tests name no text of the games: this repository holds none.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;
using NUnit.Framework;

namespace DreamForge.Tests
{
    public class GermanTextTests
    {
        const string Letters = "\u008e\u0099\u009a\u0084\u0094\u0081\u00e1", Bases = "AOUaouB";
        static readonly GameProfile[] Games = { Menzoberranzan.Profile, StoneProphet.Profile };

        static GameState Game(GameProfile p, bool german) =>
            GameWorld.Create(p, LevelsFile.Open(GameData.Require(p.Key, "LEVELS.DAT")), name => File.ReadAllBytes(GameData.Require(p.Key, name)), german);

        /// <summary>Every font of the two games draws each German letter, in either language, and as a letter of its own: taller or wider than its base, or with other dots.</summary>
        [TestCaseSource(nameof(Games))]
        public void EveryFontHasTheGermanLetters(GameProfile p)
        {
            var g = Game(p, false);
            int fonts = 0;
            for (int n = 0; g.Art.Font(n) is { } font; n++, fonts++)
                for (int k = 0; k < Letters.Length; k++)
                {
                    string where = $"font {n}, letter {k}";
                    Assert.That(font.Advance(Letters[k]), Is.GreaterThan(0), where);
                    Assert.That(Ink(font, Letters[k]), Is.Not.Empty.And.Not.EqualTo(Ink(font, Bases[k])), where);
                }
            Assert.That(fonts, Is.GreaterThan(9));
        }

        static List<(int, int, int)> Ink(GameFont font, char c)
        {
            var found = new List<(int, int, int)>();
            var s = font.Sheet;
            int first = GameFont.Glyph(c) * s.Width * s.Height;
            for (int k = 0; k < s.Width * s.Height; k++)
                if (s.Pixels[first + k] != s.Transparent) found.Add((k % s.Width, k / s.Width, s.Pixels[first + k]));
            return found;
        }

        static readonly string Code = Path.Combine(GameData.RepoRoot, "Unity_DF_Alternative", "Assets", "DreamForge");

        static IEnumerable<string> Sources(params string[] folders) =>
            folders.SelectMany(f => Directory.GetFiles(Path.Combine(Code, f), "*.cs", SearchOption.AllDirectories)).Where(f => !f.EndsWith("German.cs", StringComparison.Ordinal))
                .Select(f => Regex.Replace(File.ReadAllText(f), @"^\s*//.*$", "", RegexOptions.Multiline));

        // Every sentence of the game's tables, and those the code hands to Phrase as they are.
        static HashSet<string> Shown(GameProfile p, string folder)
        {
            var found = new HashSet<string>();
            var seen = new HashSet<object>();
            void Walk(object o, int depth)
            {
                if (o is string s) { found.Add(s); return; }
                if (o == null || depth > 6 || o is Delegate || o.GetType().IsPrimitive || o.GetType().IsEnum || !seen.Add(o)) return;
                if (o is Array array && array.GetType().GetElementType().IsPrimitive) return;
                if (o is IEnumerable all) { foreach (var x in all) Walk(x, depth + 1); return; }
                if (o.GetType().Namespace?.StartsWith("DreamForge") != true) return;
                foreach (var f in o.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public)) Walk(f.GetValue(o), depth + 1);
            }
            var w = p.World;
            foreach (object table in new object[] { w.Combat, w.Items, w.Spells, w.SaveScreen, w.Inventory, w.Dialogue, w.Title, w.Creation, w.Options, w.Automap, p.Clicks }) Walk(table, 0);
            foreach (string code in Sources("Simulation", folder))
                foreach (Match m in Regex.Matches(code, "Phrase\\([^;\"]*\"([^\"]+)\"")) found.Add(m.Groups[1].Value);
            return found;
        }

        /// <summary>
        /// The German sentences go by the English ones: each sentence the engine shows has one, and each one is for a sentence
        /// that is still in the engine. A sentence new or changed on one side only would stay English without a word.
        /// </summary>
        [Test]
        public void EverySentenceHasItsGerman()
        {
            var same = new[] { "QUICKSAVE", "Ver 1.10", "SAVE.DAT", "SAVE01", "GAME.OPT", "AUTOMAPS\\AUTO???.MAP" };
            foreach (var (p, folder) in new[] { (Games[0], Path.Combine("Games", "Menzo")), (Games[1], Path.Combine("Games", "Prophet")) })
                Assert.That(Shown(p, folder).Where(s => Regex.IsMatch(s, "[A-Za-z]{2}")).Except(p.World.German.Sentences.Keys).Except(same), Is.Empty, p.Key + ": shown, but without German");
            string code = string.Concat(Sources("Simulation", "Games"));
            Assert.That(Games.SelectMany(p => p.World.German.Sentences.Keys).Where(s => !code.Contains('"' + s.Replace("\"", "\\\"") + '"')), Is.Empty, "German for a sentence nobody shows");
        }

        /// <summary>German is spoken when it is asked for, whole, with the places the English has and in letters the font has; the words stand in the place of the game's own.</summary>
        [Test]
        public void TheGameSpeaksGermanWhenAsked()
        {
            var words = new Dictionary<string, string>();
            foreach (var p in Games)
            {
                GameState english = Game(p, false), g = Game(p, true);
                Assert.That((english.Art.Phrases, english.Art.Words, english.InventoryLayout), Is.EqualTo(((object)null, (object)null, p.World.Inventory)));
                bool Readable(string s) => s.All(c => c < GameFont.Characters && c >= ' ' || Letters.Contains(c));
                foreach (var (sentence, german) in p.World.German.Sentences)
                {
                    Assert.That(g.Phrase(sentence), Is.EqualTo(german));
                    Assert.That(Places(german), Is.EqualTo(Places(sentence)), sentence);
                    Assert.That(Readable(german), sentence);
                }
                foreach (var (number, german) in p.World.German.Words)
                {
                    Assert.That(g.Art.Text(number), Is.EqualTo(german));
                    Assert.That(Readable(german), $"{p.Key} {number}");
                    // A row of words that slipped by one would call an elf a dwarf: a word both games have, or one of them twice, is the same in German.
                    string own = english.Art.Text(number);
                    Assert.That(own, Is.Not.Empty, $"{p.Key} {number}");
                    if (german == "Leicht") continue;       // the game has one word for this load and a spell
                    if (!words.TryAdd(own, german)) Assert.That(german, Is.EqualTo(words[own]), $"{p.Key} {number}");
                }
            }
        }

        /// <summary>
        /// The words in the pictures: each fits its place, changes nothing beside it, and its picture goes without its name,
        /// or the HD picture of that name would lie over it with the English word. The other pictures keep theirs.
        /// </summary>
        [TestCaseSource(nameof(Games))]
        public void ThePicturesHaveGermanWords(GameProfile p)
        {
            GameState english = Game(p, false), g = Game(p, true);
            var words = p.World.German.Painted;
            Assert.That(words, Is.Not.Empty);
            foreach (var picture in words.GroupBy(w => (w.Group, Entry: w.Entry + (w.Group == 0 ? g.Art.HudBase : 0), w.Frame)))
            {
                string where = $"{p.Key} {picture.Key}";
                Picture before = english.Art.Sprite(picture.Key.Group, picture.Key.Entry, picture.Key.Frame), after = g.Art.Sprite(picture.Key.Group, picture.Key.Entry, picture.Key.Frame);
                Assert.That((before.Res, after.Res), Is.EqualTo(("RES" + picture.Key.Group, (string)null)), where);
                foreach (var w in picture) Assert.That(g.Art.Font(w.Letters.Font).Measure(GameFont.Coded(w.Word)) * w.Letters.Wide, Is.LessThanOrEqualTo(w.Box.W + 1), $"{where} {w.Word}");
                var changed = Enumerable.Range(0, before.Width * before.Height).Where(k => before.Pixels[before.Start + k] != after.Pixels[after.Start + k]).Select(k => (X: k % before.Width, Y: k / before.Width)).ToList();
                Assert.That(changed, Is.Not.Empty, where);
                Assert.That(changed.Where(at => !picture.Any(w => w.Box.Contains(at.X, at.Y))), Is.Empty, where + ": beside the words");
            }
            var plain = words.First(w => w.CleanEntry >= 0);
            Assert.That(g.Art.Sprite(0, g.Art.HudBase + plain.CleanEntry, 0).Res, Is.EqualTo("RES0"), "a button without a word");
        }

        static string Places(string s) => string.Join(" ", Regex.Matches(s, @"\{\d\}").Select(m => m.Value).OrderBy(m => m));
    }
}
