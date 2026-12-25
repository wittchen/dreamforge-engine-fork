// SPDX-License-Identifier: GPL-3.0-only
// The player's German texts (texte.txt): what is read, what stays English, and that the companions keep their names.
// All texts here are made up.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;
using DreamForge.Tests.Items;
using DreamForge.Tests.World;
using NUnit.Framework;

namespace DreamForge.Tests
{
    public class GameTranslationTests
    {
        const string Game = "menzo";
        static readonly string[] English = { "A lamp burns.", "Second\x01line", "Nobody is here.", "BRIGHT LANTERN" };

        static GameTranslation.Entry Entry(int number, string german, string original = null, string source = GameTranslation.Strings) =>
            new GameTranslation.Entry(source, number, GameTranslation.Check(original ?? English[number]), GameFont.Coded(german));

        static ScreenArt Art(GameTranslation translation) => new ScreenArt(name => name == "T" ? T() : throw new FileNotFoundException(name)) { Translation = translation };

        // The file T with the English texts (each byte of one is xor 0xDC).
        static byte[] T()
        {
            var b = new List<byte>(BitConverter.GetBytes(English.Length));
            int at = 4 + 4 * English.Length;
            foreach (string t in English) { b.AddRange(BitConverter.GetBytes(at)); at += 2 + t.Length; }
            foreach (string t in English)
            {
                b.Add((byte)t.Length); b.Add(0);
                b.AddRange(t.Select(c => (byte)(c ^ 0xDC)));
            }
            return b.ToArray();
        }

        static GameTranslation Read(params GameTranslation.Entry[] entries) => GameTranslation.Parse(GameTranslation.Write(Game, entries), Game);

        [Test]
        public void OnlyWhatDoesNotFitStaysEnglish()
        {
            var german = Read(Entry(0, "Eine Lampe glüht."), Entry(1, "Zweite\x01Zeile"), Entry(3, "HELLE LATERNE", original: "BRIGHT LAMP"));
            var art = Art(german);
            Assert.That(art.Text(0), Is.EqualTo("Eine Lampe gl\x81ht."), "the umlaut as the game's fonts have it");
            Assert.That(art.Text(1), Is.EqualTo("Zweite\x01Zeile"));
            Assert.That(art.Text(2), Is.EqualTo(English[2]), "not in the file");
            Assert.That(art.Text(3), Is.EqualTo(English[3]), "made for another original");
            Assert.That((german.Found, german.Missing, german.Other), Is.EqualTo((2, 1, 1)));
        }

        [Test]
        public void ABrokenFileLeavesTheGameEnglishWithOneLine()
        {
            string whole = GameTranslation.Write(Game, new[] { Entry(0, "Eine Lampe glüht."), Entry(2, "Niemand ist hier.") });
            string path = Path.Combine(TestContext.CurrentContext.WorkDirectory, Guid.NewGuid() + GameTranslation.FileName);
            var log = new List<string>();
            GameTranslation Open(string text, string game = Game)
            {
                log.Clear();
                File.WriteAllText(path, text);
                try { return GameTranslation.Open(path, game, log.Add); }
                finally { File.Delete(path); }
            }
            Assert.That(Open(whole), Is.Not.Null);
            Assert.That(log, Is.Empty);
            foreach (string broken in new[] { "", whole.Substring(0, whole.Length - 4), whole.Substring(0, whole.TrimEnd().LastIndexOf('\n') + 1), whole.Replace("\t2\t", "\t0\t"), whole.Replace("\t2\t", "\tx\t") })
            {
                Assert.That(Open(broken), Is.Null);
                Assert.That(log, Has.Count.EqualTo(1));
            }
            Assert.That(Open(whole, "prophet"), Is.Null, "another game's file");
            Assert.That(log, Has.Count.EqualTo(1));
            log.Clear();
            Assert.That(GameTranslation.Open(path, Game, log.Add), Is.Null, "no file is no mistake");
            Assert.That(log, Is.Empty);
        }

        [Test]
        public void TheShortFormStandsOnlyWhereTheNameIsTooWide()
        {
            var font = GameFont.Decode(InventoryScreenTests.Sprites(GameFont.Characters, 8, Enumerable.Repeat((byte)6, GameFont.Characters).ToArray()));
            var art = Art(Read(Entry(3, "HELLE LATERNE"), Entry(3, "LATERNE", source: GameTranslation.Short)));
            int wide = font.Measure("HELLE LATERNE");
            Assert.That(art.Text(3, font, wide), Is.EqualTo("HELLE LATERNE"));
            Assert.That(art.Text(3, font, wide - 1), Is.EqualTo("LATERNE"));
            Assert.That(Art(null).Text(3, font, 1), Is.EqualTo(English[3]), "without a translation it is cut off, as in the original");
        }

        /// <summary>A companion is known by the name in the save (MenzoStory.FigurineOwner): with every figure and item renamed it is still that one.</summary>
        [Test]
        public void TheCompanionsKeepTheNamesTheEngineKnowsThemBy()
        {
            var menzo = Menzoberranzan.Profile;
            byte[] Data(string name) => File.ReadAllBytes(GameData.Require(menzo.Key, name));
            var levels = LevelsFile.Open(GameData.Require(menzo.Key, "LEVELS.DAT"));
            var save = SaveGame.Open(GameData.RequireSave(menzo.Key), menzo.Saves);
            GameState Start(GameTranslation translation)
            {
                var g = GameWorld.Create(menzo, levels, Data, translation: translation);
                TestWorld.RunClicking(g, GameWorld.Start(g, save));
                return g;
            }
            var english = Start(null);
            var entries = Enumerable.Range(0, english.MonsterTypes.Length).Where(k => english.MonsterTypes[k].Name.Trim().Length > 0)
                .Select(k => Entry(k, "FIGUR " + k, english.MonsterTypes[k].Name, GameTranslation.Figures))
                .Concat(Enumerable.Range(0, english.ItemTypes.Count).Where(k => english.ItemTypes[k].Name.Trim().Length > 0)
                    .Select(k => Entry(k, "DING " + k, english.ItemTypes[k].Name, GameTranslation.Items))).ToArray();
            var german = Start(Read(entries));

            Assert.That(german.MonsterTypes.Select(m => m.Name).Where(n => n.Trim().Length > 0), Is.All.StartsWith("FIGUR "));
            Assert.That(Enumerable.Range(0, german.ItemTypes.Count).Select(k => german.ItemTypes[k].Name).Where(n => n.Trim().Length > 0), Is.All.StartsWith("DING "));
            Assert.That(german.NpcTemplates.Select(c => c?.Name), Is.EqualTo(english.NpcTemplates.Select(c => c?.Name)).And.Contains(MenzoStory.FigurineOwner));
            Assert.That(german.Party.Select(c => c?.Name), Is.EqualTo(english.Party.Select(c => c?.Name)));
        }
    }
}
