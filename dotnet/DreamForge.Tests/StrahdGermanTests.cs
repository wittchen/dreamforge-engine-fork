// SPDX-License-Identifier: GPL-3.0-only
// The German edition of Strahd's Possession (docs/data-setup.md, "The German edition"): the German letters in font and
// typing, the program's sentences (Games/Strahd/StrahdGerman.cs) and the screens' other places. The data tests need
// 'strahd-de.install' in data-path.txt and name no German text: this repository holds none.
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
using DreamForge.Tests.Items;
using DreamForge.Tests.World;
using NUnit.Framework;

namespace DreamForge.Tests
{
    public class StrahdGermanTests
    {
        const string Key = "strahd-de";

        static ScreenArt Art(int umlautWidth)
        {
            var widths = Enumerable.Repeat((byte)6, GameFont.Characters).ToArray();
            for (int k = 25; k < 32; k++) widths[k] = (byte)umlautWidth;
            var res0 = InventoryScreenTests.Res(InventoryScreenTests.Sprites(GameFont.Characters, 8, widths));
            return new ScreenArt(name => name == "RES0" ? res0 : throw new FileNotFoundException(name));
        }

        /// <summary>A German letter (code page 437, as the texts hold it) is drawn with its own glyph and moves the pen by that glyph's width; a code without a glyph draws nothing.</summary>
        [Test]
        public void AGermanLetterIsDrawnWithItsGlyph()
        {
            var canvas = new IndexedCanvas(100, 10);
            int end = canvas.Text(Art(9).Font(0), "A\u009a\u00e1\u00ff", 0, 0);
            Assert.That(canvas.Ops.Where(o => o.What == IndexedCanvas.Op.Kind.Draw).Select(o => (o.X, o.Picture.Frame)), Is.EqualTo(new[] { (0, 65), (6, 27), (15, 31) }));
            Assert.That(end, Is.EqualTo(24));
        }

        /// <summary>A typed German letter goes into a save's name when the game's font has it; in an edition without it the key does nothing.</summary>
        [TestCase(9, 0x9a)]
        [TestCase(0, 0)]
        public void AGermanLetterIsTypedWhereTheFontHasIt(int umlautWidth, int code)
        {
            var g = new GameState { Art = Art(umlautWidth) };
            TextEntry.Typed(g, 0x9a);
            int read = Keyboard.NextEvent(g, true);
            Assert.That(read, Is.EqualTo(code));
            var editor = new NameEditor("", 10, 100, s => 0);
            if (read != 0) editor.Key(read);
            Assert.That(editor.Text, Is.EqualTo(code == 0 ? "" : "\u009a"));
        }

        // Every string of letters in the tables the engine's screens and rules take their sentences from.
        static HashSet<string> TableStrings()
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
            var w = StrahdsPossession.Profile.World;
            foreach (object table in new object[] { w.Combat, w.Items, w.Spells, w.SaveScreen, w.Inventory, w.Dialogue, w.Title, w.Creation, StrahdsPossession.Profile.Clicks }) Walk(table, 0);
            return found;
        }

        /// <summary>
        /// The table of the German sentences goes by the English ones: each of them is a sentence the engine shows, and each
        /// sentence in the engine's tables is in it, but for the words both editions share. A sentence changed on one side only would stay English.
        /// </summary>
        [Test]
        public void EverySentenceOfTheEngineHasItsPlaceInTheGermanProgram()
        {
            var shown = TableStrings();
            shown.Add(StrahdMainLoop.TimeOfDayFormat);
            shown.Add("Game is paused...Press 'P' to continue");                                        // GamePause names another key
            var mapped = StrahdGerman.Edition.Programs.SelectMany(p => p.Phrases).Select(p => p.English).ToList();
            Assert.That(mapped.Except(shown), Is.Empty, "in the German table, but not shown");
            var same = new[] { "({0} MAX)", "MIN", "MAX", "QUICKSAVE", "GAME.OPT", "SAVE.DAT", "SAVE01" };
            Assert.That(shown.Where(s => Regex.IsMatch(s, "[A-Za-z]{2}")).Except(mapped).Except(same), Is.Empty, "shown, but not in the German table");
        }

        static GameState German() => Game(Key);

        static GameState Game(string key)
        {
            var p = StrahdsPossession.Profile;
            return GameWorld.Create(p, LevelsFile.Open(GameData.Require(key, "LEVELS.DAT")), name => File.ReadAllBytes(GameData.Require(key, name)));
        }

        /// <summary>With the German files each sentence comes from their program, whole and with the places the English one has; with the English files none does.</summary>
        [Test]
        public void TheSentencesComeFromTheGermanProgram()
        {
            var g = German();
            Assert.That(g.Art.HasUmlauts, "the German fonts have the letters");
            Assert.Multiple(() =>
            {
                foreach (var p in StrahdGerman.Edition.Programs.SelectMany(p => p.Phrases))
                {
                    string s = g.Phrase(p.English);
                    Assert.That(s, Is.Not.EqualTo(p.English), p.English);
                    Assert.That(s.All(c => c >= ' ' && GameFont.Glyph(c) >= 0), p.English + ": only letters the font has");
                    Assert.That(Places(s), Is.EqualTo(Places(p.English)), p.English);
                }
            });
            Assert.That((g.InventoryLayout.ThirdClassRow, g.DialogueLayout.AnswerStep), Is.EqualTo((0x7e, 0x14)));

            var english = Game("strahd");
            Assert.That((english.Art.Phrases, english.Art.HasUmlauts, english.InventoryLayout, english.DialogueLayout),
                        Is.EqualTo(((object)null, false, StrahdInventoryLayout.Layout, StrahdDialogueLayout.Layout)));
        }

        /// <summary>
        /// The table of pictures an English HD picture must not replace is exactly what differs between the two editions'
        /// files, and it holds for the German files only.
        /// </summary>
        [Test]
        public void TheGermanPicturesAreTheOnesThatDiffer()
        {
            var differ = new Dictionary<string, int[]>();
            for (int group = 0; group <= 9; group++)
            {
                string name = "RES" + group;
                var english = ResFile.Open(GameData.Require("strahd", name));
                var german = ResFile.Open(GameData.Require(Key, name));
                Assert.That(german.Entries.Count, Is.EqualTo(english.Entries.Count), name);
                var own = Enumerable.Range(0, english.Entries.Count)
                    .Where(i => !english.ReadEntry(english.Entries[i]).AsSpan().SequenceEqual(german.ReadEntry(german.Entries[i]))).ToArray();
                if (own.Length > 0) differ[name] = own;
            }
            Assert.That(StrahdGerman.Edition.Pictures, Is.EqualTo(differ));
            IReadOnlyDictionary<string, int[]> Own(string key) => StrahdGerman.Edition.OwnPictures(name => File.ReadAllBytes(GameData.Require(key, name)));
            Assert.That((Own(Key), Own("strahd")), Is.EqualTo((StrahdGerman.Edition.Pictures, (object)null)));
        }

        /// <summary>
        /// Both editions play the same saves: a game begun with one edition's files, saved in another level under a name with
        /// a German letter, then loaded and saved at once, gives the same files byte for byte with the other's as with its own.
        /// </summary>
        [TestCase("strahd", Key)]
        [TestCase(Key, "strahd")]
        public void ASaveOfOneEditionIsKeptByTheOther(string begun, string played)
        {
            const string name = "\u009aber";
            var g = Game(begun);
            TestWorld.RunClicking(g, GameWorld.Start(g, SaveGame.Open(GameData.RequireSave(begun), StrahdsPossession.Profile.Saves)));
            TestWorld.RunClicking(g, LevelEntry.Enter(g, 10));
            var store = new MemorySaveStore();
            Assert.That(SaveGames.Save(g, store, 2, name), Is.True);
            IReadOnlyDictionary<string, byte[]> Again(string key)
            {
                var again = Game(key);
                var loaded = new Out<bool>();
                TestWorld.RunClicking(again, SaveGames.Load(again, store, 2, loaded));
                Assert.That(loaded.Value, Is.True);
                return SaveGames.Files(again, name);
            }
            // Loading turns some figures and lets the clock run on, in either edition: the measure is the edition's own load.
            var (own, other) = (Again(begun), Again(played));
            Assert.That(own.Keys, Is.SupersetOf(new[] { SaveGames.SaveFile, SaveGames.LevelFile(10), SaveGames.LevelFile(22) }));
            Assert.That(other.Keys, Is.EquivalentTo(own.Keys));
            foreach (string file in own.Keys) Assert.That(other[file].AsSpan().SequenceEqual(own[file]), Is.True, file);
        }

        static string Places(string s) => string.Join(" ", Regex.Matches(s, @"\{\d\}").Select(m => m.Value));

        /// <summary>The film the German disc holds cut off is the English one, whole; any other is the German.</summary>
        [Test]
        public void TheCutFilmIsTheEnglishOne()
        {
            var g = German();
            byte[] Played(int n) { using (var film = (MemoryStream)g.FilmSource(n)) return film.ToArray(); }
            byte[] cut = File.ReadAllBytes(GameData.Require(Key, "CINE11.ANM")), whole = File.ReadAllBytes(GameData.Require("strahd", "CINE11.ANM"));
            Assert.That(Played(11).AsSpan().SequenceEqual(whole) && whole.Length > cut.Length, "the cut one");
            Assert.That(Played(10).AsSpan().SequenceEqual(File.ReadAllBytes(GameData.Require(Key, "CINE10.ANM"))), "another");
        }

        /// <summary>The German credits: every line up to the last has a text of the German file, and the headings are underlined, none of them empty.</summary>
        [Test]
        public void TheGermanCreditsRunToTheirLastLine()
        {
            var g = German();
            string Line(int n) => g.Art.Text(StrahdCredits.FirstString + n);
            Assert.That(StrahdGerman.CreditsUnderlined.Select(Line), Has.None.EqualTo(""));
            var lines = StrahdCredits.NewLines();
            StrahdCredits.ScrollIn(g, lines, StrahdGerman.CreditsLines - 1);
            StrahdCredits.ScrollIn(g, lines, StrahdGerman.CreditsLines);
            Assert.That(lines.Skip(StrahdCredits.Buffers - 2), Is.EqualTo(new[] { Line(StrahdGerman.CreditsLines - 1), Line(0) }));
        }
    }
}
