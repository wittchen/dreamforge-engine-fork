// SPDX-License-Identifier: GPL-3.0-only
// Stone Prophet's title: a new game with two figures, and one with the party of a save of Strahd's Possession.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;
using DreamForge.Tests.Creation;
using DreamForge.Tests.Films;
using NUnit.Framework;

namespace DreamForge.Tests
{
    public class StoneProphetTitleTests
    {
        static readonly GameProfile Prophet = StoneProphet.Profile;

        static byte[] Read(string name)
        {
            if (!name.Contains('/')) return File.ReadAllBytes(GameData.Require(Prophet.Key, name));
            return new DfaWriter(320, 400).Frame(DfaWriter.Palette(20), DfaWriter.Picture(new byte[320 * 400])).ToArray();
        }

        static SaveGame Start()
        {
            GameData.Require(Prophet.Key, "INIT");
            string save = TitleScreen.FindStartSave(Prophet.Key, null, ProphetTitle.Layout);
            if (save == null) Assert.Ignore("the game copy has no start save");
            return SaveGame.Open(save, Prophet.Saves);
        }

        static GameState State() => GameWorld.Create(Prophet, LevelsFile.Open(GameData.Require(Prophet.Key, "LEVELS.DAT")), Read);

        static Character[] Made(params int[][] figures)
        {
            var s = new CreationState(ProphetCreation.Tables, Prophet.Saves);
            CreationRules.Init(s);
            for (int member = 0; member < 2; member++)
            {
                CreationRules.StartMember(s, member);
                s.Current.Race = figures[member][0];
                for (int k = 0; k < 3; k++) s.Current.SetClass(k, figures[member][1 + k]);
                CreationRules.OrderClasses(s);
                CreationRules.BeginReview(s, 1);
                CreationRules.Keep(s);
            }
            return CreationRules.Finish(s, _ => 0).Take(2).ToArray();
        }

        static int Ready(Character c, byte[] book, int level) =>
            Enumerable.Range(0, c.SpellsPerLevel).Select(k => book[level * c.SpellsPerLevel + k]).Where(x => x != 0xff).Sum(x => x & 0xf);

        /// <summary>Two figures begin: in the middle places, with water, known things, spells for their level and what they cast by birth, and nothing done yet.</summary>
        [Test]
        public void ANewGamesParty()
        {
            var g = State();
            var made = Made(new[] { 5, 0, 4, 5 }, new[] { 0, 3, -1, -1 });      // an elf fighter, mage and thief; a human cleric
            foreach (var _ in ProphetTitle.NewGame(g, Start(), () => ProphetTitle.Begin(g, made), 1).Take(1)) { }
            Assert.That(g.Party.Select(c => (c.Status & Character.StatusEmpty) != 0), Is.EqualTo(new[] { true, false, false, true }));
            var (elf, cleric) = (g.Party[1], g.Party[2]);
            Assert.That((elf.Water, cleric.Water, elf.Identified, elf.BaseArmourClass), Is.EqualTo((0x30, 0x30, -1, 10)));
            Assert.That(elf.Items[0], Is.EqualTo(g.Items.MageItem));
            Assert.That(Ready(elf, elf.MageSpells, 0), Is.GreaterThan(0));
            Assert.That(Ready(cleric, cleric.PriestSpells, 0), Is.GreaterThan(0));
            int inborn = 6 * elf.SpellsPerLevel;
            Assert.That(new[] { 0, 4, 5, 6 }.Select(k => elf.MageSpells[inborn + k]), Has.None.EqualTo(0xff), "a thief's and an elf's");
            Assert.That(cleric.MageSpells[inborn + 12], Is.Not.EqualTo(0xff));
            Assert.That(g.QuestFlags, Has.All.Zero);
        }

        /// <summary>Whatever a people can be, it starts with something in its hands or its pack, and only with things the game has.</summary>
        [Test]
        public void EveryFigureHasEquipment()
        {
            var g = State();
            var s = new CreationState(ProphetCreation.Tables, Prophet.Saves);
            CreationRules.Init(s);
            var allowed = new bool[6];
            int rows = 0;
            for (int race = 0; race < 6; race++)
                for (int cls = 0; cls < 6; cls++)
                {
                    CreationRules.StartMember(s, 0);
                    s.Current.Race = race;
                    CreationRules.ClearClasses(s);
                    if (!CreationRules.AllowedClasses(s, allowed, 0) || !allowed[cls]) continue;
                    foreach (var c in Made(new[] { race, cls, -1, -1 }, new[] { race, cls, -1, -1 }))
                    {
                        var items = c.Items.Where(i => i != -1).ToArray();
                        Assert.That(items.Length, Is.GreaterThan(3), $"race {race}, class {cls}");
                        Assert.That(items, Has.All.InRange(0, g.ItemTypes.Count - 1));
                    }
                    rows++;
                }
            Assert.That(rows, Is.GreaterThan(15));
        }

        /// <summary>Strahd's save with somebody at the first and the last place, a companion between them.</summary>
        static SaveGame StrahdSave()
        {
            var strahd = StrahdsPossession.Profile;
            var save = SaveGame.Open(GameData.RequireSave(strahd.Key), strahd.Saves);
            var mage = save.Party.First(c => (c.Status & Character.StatusEmpty) == 0).Copy();
            mage.Name = "ANNA";
            mage.Status = 4;
            for (int k = 0; k < 3; k++) (mage.ClassIds[k], mage.Levels[k]) = (k == 0 ? CreationRules.ClassMage : -1, k == 0 ? 5 : 0);
            mage.Ability[1] = mage.BaseAbility[1] = 16;
            for (int k = 0; k < mage.Items.Length; k++) mage.Items[k] = -1;
            mage.Items[0] = 0x1a;
            mage.Items[3] = 0x23;
            mage.Identified = 1;
            for (int k = 0; k < mage.MageSpells.Length; k++) mage.MageSpells[k] = 0xff;
            mage.MageSpells[mage.SpellsPerLevel] = 0x12;
            var bert = mage.Copy();
            bert.Name = "BERT";
            bert.Status = 0;
            bert.ClassIds[0] = 0;
            var companion = mage.Copy();
            companion.Status = 0x80;
            save.Party[0] = mage;
            save.Party[1] = companion;
            save.Party[2] = new Character { Status = Character.StatusEmpty };
            save.Party[3] = bert;
            return save;
        }

        /// <summary>Who comes along, where they stand and what they keep: name, level, known things and spells; the companion stays.</summary>
        [Test]
        public void StrahdsPartyInANewGame()
        {
            var (g, save) = (State(), StrahdSave());
            foreach (var _ in ProphetTitle.NewGame(g, Start(), () => ProphetStrahdParty.Begin(g, ProphetStrahdParty.Party(save), save.ItemCharges), 1).Take(1)) { }
            Assert.That(g.Party.Select(c => (c.Status & Character.StatusEmpty) != 0), Is.EqualTo(new[] { true, false, false, true }));
            var (anna, bert) = (g.Party[1], g.Party[2]);
            Assert.That((anna.Name, anna.Status, anna.Levels[0], bert.Name), Is.EqualTo(("ANNA", 0, 5, "BERT")));
            Assert.That(anna.Items[0], Is.EqualTo(g.Items.MageItem), "the book in the first place");
            int moved = Array.IndexOf(anna.Items, 0x6b);
            Assert.That(moved, Is.GreaterThan(0), "what lay there has moved");
            Assert.That(anna.Identified & 1 << moved, Is.Not.Zero, "and is still known");
            Assert.That(anna.Items[3], Is.EqualTo(0x15), "the third of a run of things");
            Assert.That((bert.Items[0], bert.Identified & 1), Is.EqualTo((0x6b, 1)), "no mage, no book");
            Assert.That(anna.MageSpells[anna.SpellsPerLevel], Is.EqualTo(0x12), "a known spell with its readied number");
            Assert.That(anna.MageSpells.Take(anna.SpellsPerLevel), Has.All.EqualTo(0xff), "no starting spells");
        }

        /// <summary>From the title over a save slot and the sheets into the game; an empty slot beeps, the right button leads back, and nothing is written.</summary>
        [Test]
        public void FromTheTitleWithStrahdsParty()
        {
            var store = new MemorySaveStore();
            store.ReplaceSlot(2, new Dictionary<string, byte[]> { [SaveGames.SaveFile] = StrahdSave().ToBytes(StrahdsPossession.Profile.Saves) });
            var start = Start();
            var p = new TitlePlayer(Prophet, Read, g => ProphetTitle.Run(g, start, new ProgramConfig { IntroDone = true, PartySaves = store }));
            const int row = 0x15 + 10, col = 0x14 + 20, step = 0x25;
            p.Wait(20);
            Assert.That((p.G.Screen.FullOpen, p.G.ScreenPalette), Is.EqualTo((true, 3)), "the title");
            p.Click(334, 100);
            p.Wait(40);
            p.Click(row, col);              // an empty slot
            Assert.That(p.Events.Any(e => e.Kind == GameEventKind.Beep), Is.True);
            p.Click(row + step, col);
            p.Wait(60);
            Assert.That(p.G.ScreenPalette, Is.EqualTo(9), "the sheets");
            p.Click(100, 100, Mouse.ButtonRight);
            p.Wait(60);
            Assert.That(p.G.ScreenPalette, Is.EqualTo(4), "the slots again");
            p.Click(row + step, col);
            p.Wait(60);
            p.Click(100, 100);
            p.Wait(600);
            Assert.That(p.Done, Is.True, "the game stands");
            Assert.That((p.G.Level, p.G.Screen.FullOpen, p.G.Clock.TimeOfDay), Is.EqualTo((start.Level, false, (uint)0x70000)));
            Assert.That(p.G.Party[1].Name, Is.EqualTo("ANNA"));
            Assert.That(p.G.SheetMode, Has.All.Zero);
        }

        /// <summary>A game loaded from the title keeps its level's music, also after the opening film a game that has not seen it shows first.</summary>
        [TestCase(true)]
        [TestCase(false)]
        public void ALoadedGameHasItsMusic(bool seen)
        {
            var start = Start();
            if (seen) start.QuestFlags[0xb5 >> 3] |= 1 << (0xb5 & 7);
            else start.QuestFlags[0xb5 >> 3] &= unchecked((byte)~(1 << (0xb5 & 7)));
            IEnumerable<Request> Load(GameState g, Out<int> loaded)
            {
                yield return Request.Call(g.ReadSave(start));
                loaded.Value = 1;
            }
            var p = new TitlePlayer(Prophet, Read, g => ProphetTitle.Run(g, start, new ProgramConfig { IntroDone = true }, Load));
            p.Wait(20);
            p.Click(ProphetTitle.Layout.Items[ProphetTitle.Load].LastRow - 3, 160);
            p.Wait(4000);
            Assert.That((p.Done, p.G.Level, p.G.Screen.FullOpen), Is.EqualTo((true, start.Level, false)));
            Assert.That(p.Events.Any(e => e.Kind == GameEventKind.Scene && e.Value == 1), Is.EqualTo(!seen), "the opening film");
            Assert.That(p.G.Music.Group, Is.Not.EqualTo(MusicState.None).And.Not.EqualTo(ProphetTitle.MusicGroup), "neither silence nor the title's");
            Assert.That((p.G.Music.Playing, p.G.Music.Volume), Is.EqualTo((true, 100)));
        }

        /// <summary>A new game begins where the program does, with nothing done, also when somebody has saved over the copy's own save.</summary>
        [Test]
        public void ANewGameFromASaveSomebodyWrote()
        {
            var (clean, used) = (Start(), Start());
            foreach (int at in new[] { 0x66, 0x3622, 0x364e, 0x3666, 0x366e, 0x367a, 0x3682, 0x368a, 0x368e, 0x3692, 0x369e, 0x36a2, 0x36a6, 0x36c6, 0x36c7, 0x36c8, 0x5a, 0x3656 }) used.Front[at] = 7;
            (used.Level, used.X, used.Y, used.Angle, used.HeldItem) = (3, 9.5, 9.5, 180, 0x6b);
            for (int k = 0; k < used.ItemCharges.Length; k++) used.ItemCharges[k] = 1;
            Array.Fill(used.OpenContainers, 1);
            object Begun(SaveGame save)
            {
                var g = State();
                foreach (var _ in ProphetTitle.NewGame(g, save, () => { }, 1).Take(1)) { }
                return (g.PartyX, g.PartyY, g.Facing, g.HeldItem, save.Level, string.Join(",", g.ItemCharges), string.Join(",", g.OpenContainers.Select(c => c.Kind)), Convert.ToBase64String(save.Front, 0x52, save.Front.Length - 0x52));
            }
            Assert.That(Begun(used), Is.EqualTo(Begun(clean)));
            Assert.That((clean.Level, clean.X, clean.Y, clean.Angle), Is.EqualTo((Start().Level, Start().X, Start().Y, Start().Angle)));
        }

        /// <summary>The screen before the first film turns white from the dark, and every pixel of it shows that.</summary>
        [Test]
        public void TheScreenTurnsWhiteBeforeTheFirstFilm()
        {
            var g = State();
            var seen = ProphetTitle.ToWhite(g).Select(_ => (int)g.FilmPalette.Distinct().Single()).ToList();
            Assert.That((seen, seen[seen.Count - 1]), Is.EqualTo((seen.OrderBy(v => v).ToList(), 0x3f)));
            Assert.That((g.Screen.FullOpen, g.Screen.Full.Px.Any(p => p == IndexedCanvas.Clear)), Is.EqualTo((true, false)), "nothing see-through");
        }

        /// <summary>One Escape ends all the films before a new game, not only the one that plays.</summary>
        [Test]
        public void OneEscapeEndsTheFilmsBeforeANewGame()
        {
            var start = Start();
            var film = new DfaWriter(320, 400);
            for (int k = 0; k < 40; k++) film.Frame(DfaWriter.Palette(20), DfaWriter.Picture(new byte[320 * 400]));
            var p = new TitlePlayer(Prophet, n => n.Contains('/') ? film.ToArray() : Read(n), g => ProphetTitle.NewGame(g, start, () => { }, 0xf, 1));
            p.Wait(10);
            p.Wait(6, InputEvent.KeyDown(1));       // a film asks once a picture
            p.Wait(200, InputEvent.KeyUp(1));
            Assert.That(p.Events.Where(e => e.Kind == GameEventKind.Scene).Select(e => e.Value), Is.EqualTo(new[] { 0xf }));
            Assert.That((p.Done, p.G.Level), Is.EqualTo((true, start.Level)));
        }

        /// <summary>With the music off in the options no song plays in a new game, though the creation before it has the music on.</summary>
        [Test]
        public void TheMusicStaysOffAfterTheCreation()
        {
            var start = Start();
            var t = ProphetCreation.Tables;
            var p = new TitlePlayer(Prophet, Read, g =>
            {
                g.Options.Music = 0;
                return ProphetTitle.Run(g, start, new ProgramConfig { IntroDone = true });
            });
            void Card(int card)
            {
                p.Click(t.CardRow[card] + 5, t.CardColumn[card] + 5);
                p.Wait(300);        // the cards turn
            }
            p.Wait(20);
            p.Click(316, 100);
            p.Wait(300);
            foreach (int member in new[] { 0, 1 })
            {
                foreach (int card in new[] { 2 + member, 2, 0, 0, 0, member, 7, 2 }) Card(card);        // male, human, fighter, lawful good, a face, accepted, kept
                p.Type("MEMBER" + member);
                p.Wait(300);
            }
            p.Escape();
            p.Wait(4000);
            Assert.That((p.Done, p.G.Party[1].Name, p.G.Party[2].Name), Is.EqualTo((true, "MEMBER0", "MEMBER1")), "a new game with the two made");
            Assert.That((p.G.Music.Enabled, p.G.Music.Playing), Is.EqualTo((false, false)));
        }

        /// <summary>The film before the cards shows: the title went dark before it, and a dark window lights up only with a fade in.</summary>
        [Test]
        public void TheFilmBeforeTheCardsIsSeen()
        {
            var start = Start();
            var film = new DfaWriter(320, 400);
            for (int k = 0; k < 40; k++) film.Frame(DfaWriter.Palette(20), DfaWriter.Picture(new byte[320 * 400]));
            var p = new TitlePlayer(Prophet, n => n.Contains('/') ? film.ToArray() : Read(n), g => ProphetTitle.Run(g, start, new ProgramConfig { IntroDone = true }));
            p.Wait(20);
            p.Click(316, 100);
            for (int k = 0; k < 200 && p.G.FilmPalette == null; k++) p.Wait(1);
            Assert.That(p.G.FilmPalette, Is.Not.Null, "the film runs");
            Assert.That(p.G.PaletteFadesOut, Is.GreaterThan(0), "the title went dark");
            Assert.That(p.G.PaletteFadesIn, Is.GreaterThan(p.G.PaletteFadesOut), "the film is seen");
        }

        /// <summary>The creation opens after its film, and Escape leads back to the title; quit ends the program.</summary>
        [Test]
        public void TheCreationAndBack()
        {
            var start = Start();
            var p = new TitlePlayer(Prophet, Read, g => ProphetTitle.Run(g, start, new ProgramConfig { IntroDone = true }));
            p.Wait(20);
            p.Click(316, 100);
            p.Wait(200);
            Assert.That((p.Done, p.G.ScreenPalette), Is.EqualTo((false, 2)), "the cards");
            p.Escape();
            p.Wait(200);
            Assert.That((p.Done, p.G.ScreenPalette), Is.EqualTo((false, 3)), "the title again");
            p.Click(370, 100);
            p.Wait(200);
            Assert.That(p.Events.Any(e => e.Kind == GameEventKind.Exit), Is.True);
        }
    }
}
