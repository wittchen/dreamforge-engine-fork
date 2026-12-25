// SPDX-License-Identifier: GPL-3.0-only
// Menzoberranzan's title and character creation: the rules that differ from Strahd's, the menu, and a new game from the first
// click to the first level, with made-up films of one picture.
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
using DreamForge.Tests.World;
using NUnit.Framework;

namespace DreamForge.Tests.Menzo
{
    public class MenzoTitleTests
    {
        static readonly GameProfile Menzo = Menzoberranzan.Profile;

        // ==== the rules ====

        static IEnumerable<int[]> ClassSets(CreationState s, int slot = 0)
        {
            var allowed = new bool[6];
            if (slot == 3 || !CreationRules.AllowedClasses(s, allowed, slot)) yield break;
            for (int c = 0; c < 6; c++)
            {
                if (!allowed[c]) continue;
                s.Current.SetClass(slot, c);
                yield return new[] { s.Current.Class(0), s.Current.Class(1), s.Current.Class(2) };
                foreach (var more in ClassSets(s, slot + 1)) yield return more;
                s.Current.SetClass(slot, -1);
            }
        }

        /// <summary>Whatever a people can be, it starts with something; what it cannot be has no row in the table.</summary>
        [Test]
        public void EveryFigureThatCanBeMadeHasEquipment()
        {
            int rows = 0;
            for (int race = 0; race < 6; race++)
            {
                var s = new CreationState(MenzoCreation.Tables, Menzo.Saves);
                CreationRules.Init(s);
                var sets = new HashSet<string>();
                CreationRules.StartMember(s, 0);
                s.Current.Race = race;
                CreationRules.ClearClasses(s);
                foreach (var set in ClassSets(s).Select(x => x.ToArray()).ToList())
                {
                    if (!sets.Add(string.Join(",", set.OrderBy(c => c)))) continue;
                    CreationRules.Init(s);
                    for (int member = 0; member < 2; member++)
                    {
                        CreationRules.StartMember(s, member);
                        s.Current.Race = race;
                        for (int k = 0; k < 3; k++) s.Current.SetClass(k, set[k]);
                        CreationRules.OrderClasses(s);
                        CreationRules.BeginReview(s, 1);
                        CreationRules.Keep(s);
                    }
                    var records = CreationRules.Finish(s, _ => 0);
                    Assert.That(records[0].Items.Count(i => i != -1), Is.GreaterThan(4), $"race {race}, classes {string.Join(",", set)}");
                    rows++;
                }
            }
            Assert.That(rows, Is.GreaterThan(30));

            var gnome = new CreationState(MenzoCreation.Tables, Menzo.Saves);
            CreationRules.Init(gnome);
            CreationRules.StartMember(gnome, 0);
            gnome.Current.Race = 3;
            CreationRules.ClearClasses(gnome);
            Assert.That(ClassSets(gnome).Select(c => string.Join(",", c.OrderBy(x => x))).Distinct(), Is.EquivalentTo(new[] { "-1,-1,0", "-1,-1,3", "-1,-1,5", "-1,0,5" }),
                "a gnome is a fighter, a cleric, a thief, or a fighter and thief");
        }

        static CreationState Figure(int cls)
        {
            var s = new CreationState(MenzoCreation.Tables, Menzo.Saves);
            CreationRules.Init(s);
            CreationRules.StartMember(s, 0);
            s.Current.Race = 0;
            CreationRules.ClearClasses(s);
            s.Current.SetClass(0, cls);
            CreationRules.BeginReview(s, 5);
            return s;
        }

        /// <summary>A fighter's strength goes on past 18 in its percentile and comes back the same way; a thief's ends at 18; Shift goes to the end.</summary>
        [Test]
        public void StrengthGoesOnPastEighteen()
        {
            const int rolled = CreationRules.Rolled, percent = CreationRules.AbilityStrengthPercent;
            var s = Figure(CreationRules.ClassFighter);
            (int, int) Strength() => (s.Current.Ability(0, rolled), s.Current.Ability(percent, rolled));
            MenzoCreation.AdjustStat(s, 0, Mouse.ButtonLeft, true);
            Assert.That(Strength(), Is.EqualTo((18, 100)));
            MenzoCreation.AdjustStat(s, 0, Mouse.ButtonRight, false);
            Assert.That(Strength(), Is.EqualTo((18, 99)));
            s.Current.SetAbility(percent, rolled, 1);
            MenzoCreation.AdjustStat(s, 0, Mouse.ButtonRight, false);
            Assert.That(Strength(), Is.EqualTo((17, 0)), "the last point takes the score along");
            MenzoCreation.AdjustStat(s, 0, Mouse.ButtonLeft, false);
            Assert.That(Strength(), Is.EqualTo((18, 1)), "the limits give an 18 its first point");

            s = Figure(CreationRules.ClassThief);
            MenzoCreation.AdjustStat(s, 0, Mouse.ButtonLeft, true);
            Assert.That(Strength(), Is.EqualTo((18, 0)));
        }

        /// <summary>A click turns a ring to the next alignment that is allowed, over the others, and not at all when there is none.</summary>
        [Test]
        public void TheRingsStopAtWhatIsAllowed()
        {
            string Way(int law, int good, bool outer, params int[] allowed) =>
                string.Join(" ", MenzoCreation.Turns(new MenzoCreation.Rings(law, good), outer, Enumerable.Range(0, 6).Select(k => allowed.Contains(k)).ToArray()).Select(r => r.Alignment));
            Assert.That(Way(2, 0, true, 0, 1, 2, 3, 4, 5), Is.EqualTo("4"), "lawful good to chaotic good");
            Assert.That(Way(2, 0, true, 0, 2), Is.EqualTo("4 2"), "over chaotic good");
            Assert.That(Way(2, 0, true, 0), Is.Empty);
            Assert.That(Way(2, 0, false, 0, 1), Is.EqualTo("1"));
            Assert.That(Way(2, 0, false, 0, 2), Is.Empty);
        }

        // ==== the screens, on the game's data ====

        static byte[] Read(string name)
        {
            if (!name.Contains('/')) return File.ReadAllBytes(GameData.Require(Menzo.Key, name));
            var film = new DfaWriter(320, 400);
            int pictures = name.EndsWith("CGEN00.DFA", StringComparison.Ordinal) ? 12 : 1;      // the film before the first page lasts two seconds
            for (int k = 0; k < pictures; k++) film.Frame(DfaWriter.Palette(20), DfaWriter.Picture(new byte[320 * 400]));
            return film.ToArray();
        }

        sealed class Player : TitlePlayer
        {
            public Player(Func<GameState, IEnumerable<Request>> sequence) : base(Menzo, Read, sequence) { }

            /// <summary>A figure from the choice of its sex to its name: a man, the race at the place, a fighter, the alignment offered first.</summary>
            public void Figure(string name, int row, int col)
            {
                Wait(45);
                Click(100, 60);
                Click(row, col);
                Wait(20);
                Click(150, 230);
                Click(390, 160);        // no second class
                Wait(60);
                Click(390, 160);        // the alignment
                Wait(40);
                Click(90, 120);
                Wait(60);
                Click(390, 160);        // the scores
                Wait(20);
                Type(name);
                Wait(10);
            }
        }

        static SaveGame Start() => SaveGame.Open(GameData.RequireSave(Menzo.Key), Menzo.Saves);

        /// <summary>
        /// From the title through the creation of both figures into the game: they stand in the middle, in the first level, at
        /// nine in the evening, with nothing done yet. Esc ends a film between two pages and no more. A name of the game's own people is not taken, Esc at the first page
        /// leads back to the title, at a later one to the page before, and a figure can be deleted and made again.
        /// </summary>
        [Test]
        public void ANewGameFromTheTitle()
        {
            var save = Start();
            var p = new Player(g => MenzoTitle.Run(g, save, new ProgramConfig { IntroDone = true }));
            p.Wait(20);
            Assert.That((p.G.Screen.FullOpen, p.G.ScreenPalette), Is.EqualTo((true, 0x18)), "the title");
            p.Click(330, 100);
            p.Escape();                 // over the introduction
            p.Escape();                 // over the film before the first page
            p.Wait(12);
            Assert.That(p.G.FilmPalette, Is.Not.Null, "the creation");
            p.Escape();
            p.Wait(200);
            Assert.That((p.G.FilmPalette, p.G.ScreenPalette), Is.EqualTo(((byte[])null, 0x18)), "the title again");

            p.Click(330, 100);
            p.Escape();
            p.Figure("GONE", 80, 160);
            p.Click(200, 160);          // deleted
            p.Figure(save.BuiltIn.First(c => !string.IsNullOrEmpty(c?.Name)).Name.ToUpperInvariant(), 80, 160);
            Assert.That(p.G.Level, Is.EqualTo(-1));
            for (int k = 0; k < 12; k++) p.Wait(2, InputEvent.Key(TextEntry.Backspace));
            p.Type("ANNA");
            p.Click(60, 100);
            p.Wait(45);
            p.Click(100, 250);          // a woman
            p.Wait(20);
            p.Escape();                 // from the race back to the sex
            p.Figure("J\u009aRG", 200, 235);     // a German letter goes in too
            p.Click(60, 100);
            p.Wait(400);
            Assert.That(p.Done, Is.True, "the game stands");
            var g = p.G;
            Assert.That((g.Level, g.PartyX >> 16, g.PartyY >> 16, g.Facing), Is.EqualTo((save.Level, (int)save.X, (int)save.Y, (int)save.Angle)));
            Assert.That((g.Clock.TimeOfDay, g.Screen.FullOpen, g.ScreenPalette), Is.EqualTo(((uint)0x150000, false, SpellBookScreen.NoPalette)));
            Assert.That(g.QuestFlags, Has.All.Zero);
            Assert.That(g.Party.Select(c => (c.Status & Character.StatusEmpty) != 0), Is.EqualTo(new[] { true, false, false, true }));
            Assert.That((g.Party[1].Name, g.Party[1].Race, g.Party[2].Name, g.Party[2].Race, g.Party[2].Sex), Is.EqualTo(("ANNA", 0, "J\u009aRG", 1, 0)));
            Assert.That(g.Party[1].Items.Count(i => i != -1), Is.GreaterThan(4));
        }

        /// <summary>A new game begins where the program does, with nothing done and nothing open, also when somebody has saved over the copy's own save.</summary>
        [Test]
        public void ANewGameFromASaveSomebodyWrote()
        {
            var (clean, used) = (Start(), Start());
            foreach (int at in new[] { 0x5a, 0x62, 0x66, 0x7a, 0x2f12, 0x2f1a, 0x2f22, 0x2f3e, 0x2f40, 0x2f44, 0x2f4a, 0x2f4c, 0x2f4d, 0x2f55, 0x2f56, 0x2f57, 0x2f58, 0x2f5a, 0x2f5d, 0x2f6c }) used.Front[at] = 7;
            (used.Level, used.X, used.Y, used.Angle, used.HeldItem) = (18, 2.5, 3.5, 90, 0x6b);
            for (int k = 0; k < used.ItemCharges.Length; k++) used.ItemCharges[k] = 1;
            Array.Fill(used.ContainerBlock, (byte)0xff);
            Array.Clear(used.OpenContainers, 4, 4);
            used.Party[1].Effects2 |= 1 << MenzoHeight.LevitateEffect - Character.FirstWordEffects;
            (string, string) Begun(SaveGame save)
            {
                var g = GameWorld.Create(Menzo, LevelsFile.Open(GameData.Require(Menzo.Key, "LEVELS.DAT")), Read);
                TestWorld.RunClicking(g, MenzoTitle.NewGame(g, save, new[] { save.BuiltIn[0], save.BuiltIn[1] }));
                g.Party[1].Effects2 |= 1 << MenzoHeight.LevitateEffect - Character.FirstWordEffects;
                return (string.Join(",", g.OpenContainers.Select(o => o.Kind)), Convert.ToHexString(SaveGames.Files(g, "")[SaveGames.SaveFile]));
            }
            Assert.That(Begun(used), Is.EqualTo(Begun(clean)));
            Assert.That((clean.Level, clean.X, clean.Y, clean.Angle, Convert.ToBase64String(clean.Front)), Is.EqualTo((Start().Level, Start().X, Start().Y, Start().Angle, Convert.ToBase64String(Start().Front))));
        }

        /// <summary>A mage and a priest begin with spells ready to cast, no more than their level has places for; a gnome casts its own.</summary>
        [Test]
        public void TheFirstSpells()
        {
            var g = GameWorld.Create(Menzo, LevelsFile.Open(GameData.Require(Menzo.Key, "LEVELS.DAT")), Read);
            var s = new CreationState(MenzoCreation.Tables, Menzo.Saves);
            CreationRules.Init(s);
            int[][] made = { new[] { 1, 0, 4, 3 }, new[] { 3, 3, -1, -1 } };       // race and classes: a half-elf fighter, mage and cleric, a gnome cleric
            for (int member = 0; member < 2; member++)
            {
                CreationRules.StartMember(s, member);
                s.Current.Race = made[member][0];
                for (int k = 0; k < 3; k++) s.Current.SetClass(k, made[member][1 + k]);
                CreationRules.OrderClasses(s);
                CreationRules.BeginReview(s, 1);
                CreationRules.Keep(s);
            }
            var records = CreationRules.Finish(s, _ => 0);
            foreach (var _ in new[] { MenzoTitle.NewGame(g, Start(), new[] { records[0], records[1] }).First() }) { }
            int Ready(byte[] book, int level) => Enumerable.Range(0, g.Party[1].SpellsPerLevel).Select(k => book[level * g.Party[1].SpellsPerLevel + k]).Where(c => c != 0xff).Sum(c => c & 0xf);
            var (first, gnome) = (g.Party[1], g.Party[2]);
            Assert.That((first.Caster, gnome.Caster, first.Items[0]), Is.EqualTo((0xb, 9, 0x34)), "8: spells they were born with");
            Assert.That(Ready(first.MageSpells, 0), Is.GreaterThan(0));
            int mage = first.Levels[Enumerable.Range(0, 3).First(k => first.ClassIds[k] == CreationRules.ClassMage)];
            Assert.That(mage, Is.InRange(3, 4));
            Assert.That(Ready(first.MageSpells, 2), Is.Zero, "no place for a spell of the third level yet");
            Assert.That(Ready(first.PriestSpells, 0), Is.GreaterThan(0));
            Assert.That(Ready(gnome.PriestSpells, 2), Is.GreaterThan(0));
            Assert.That(gnome.PriestSpells.Take(gnome.SpellsPerLevel).Count(c => c != 0xff), Is.GreaterThan(3), "a priest knows every prayer of its levels");
        }

        /// <summary>The menu: loading leaves it only with a game, the intro and the credits come back to it, quit ends the program.</summary>
        [Test]
        public void TheMenusEntries()
        {
            int loads = 0;
            IEnumerable<Request> Load(GameState g, Out<int> loaded)
            {
                loaded.Value = loads++;
                yield return Request.Frame(1);
            }
            var save = Start();
            var p = new Player(g => MenzoTitle.Run(g, save, new ProgramConfig { IntroDone = true }, Load));
            p.Wait(20);
            p.Click(300, 100);
            p.Wait(200);
            Assert.That(p.Events.Where(e => e.Kind == GameEventKind.Scene).Select(e => e.Value), Is.EqualTo(new[] { 0, 1, 0x10, 0x11 }), "the intro");
            Assert.That(p.G.ScreenPalette, Is.EqualTo(0x18));
            p.Click(345, 100);
            Assert.That(p.G.Music.Group, Is.EqualTo(0x28), "the credits");
            p.Escape();
            p.Wait(300);
            p.Click(315, 100);
            p.Wait(60);
            Assert.That((loads, p.Done, p.G.ScreenPalette), Is.EqualTo((1, false, 0x18)), "no game was chosen");
            p.Click(315, 100);
            p.Wait(60);
            Assert.That((loads, p.Done, p.G.Screen.FullOpen), Is.EqualTo((2, true, false)));

            p = new Player(g => MenzoTitle.Run(g, save, new ProgramConfig { IntroDone = true }, Load));
            p.Wait(20);
            p.Click(370, 100);
            p.Wait(200);
            Assert.That(p.Events.Any(e => e.Kind == GameEventKind.Exit), Is.True);
        }
    }
}
