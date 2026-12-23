// SPDX-License-Identifier: GPL-3.0-only
// Stone Prophet's window of a member's spells with the game's files, clicked through the main loop: open, tabs, pages,
// another member, a cast in which view and portraits are free, what it leaves of the book, and who may not cast.
using System.Collections.Generic;
using System.Linq;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;
using NUnit.Framework;

namespace DreamForge.Tests
{
    public class StoneProphetSpellWindowTests
    {
        const int Elf = 5, Chain = 0x81, Unread = 6;
        static readonly (int Col, int Row)[] Icon = { (28, 290), (80, 280), (238, 280), (290, 290) };
        static (int Col, int Row) Tab(int i) => (0x40 + i * 0x20, 0x28);
        static (int Col, int Row) Line(int i) => (0x60, 0x44 + i * 0x12);
        static readonly (int Col, int Row) Up = (0x88, 0xe0), Down = (0xb0, 0xe0), Nothing = (160, 100);

        /// <summary>The game at its main loop, two of the party with spells: the first a mage with twelve lines on the first level and one on the second, the fourth a priest.</summary>
        sealed class Play
        {
            public readonly GameState G = StoneProphetItemTests.Party(ItemRules.ClassMage);
            readonly SequenceRunner runner;
            /// <summary>What was cast: the number, the member, and whether the window, the menu state and the screen were out of the way.</summary>
            public readonly List<(int Spell, int Member, bool Free)> Cast = new List<(int, int, bool)>();
            public int Result = SpellCast.Cast;

            public Play()
            {
                foreach (var c in G.Party)
                {
                    c.EffectTimer = new int[StoneProphet.Profile.Saves.EffectCount];
                    c.SpellsPerLevel = StoneProphet.Profile.Saves.SpellsPerLevel;
                    c.MageSpells = Enumerable.Repeat((byte)0xff, Character.SpellLevels * c.SpellsPerLevel).ToArray();
                    c.PriestSpells = (byte[])c.MageSpells.Clone();
                }
                G.Party[0].Caster = 1;
                for (int i = 0; i < 6; i++) G.Party[0].MageSpells[i] = SpellBooks.Cell(2, 2);
                G.Party[0].MageSpells[SpellBooks.At(G.Party[0], 1, 3)] = SpellBooks.Cell(1, 1);
                G.Party[3].Caster = 2;
                G.Party[3].PriestSpells[3] = SpellBooks.Cell(1, 1);
                G.CastSpell = (g, spell, member, result) => Record(g, spell, member, result);
                runner = new SequenceRunner(StoneProphet.Profile.World.Loop(G), G);
                runner.Advance(0, null);
                Frames(2);
            }

            IEnumerable<Request> Record(GameState g, int spell, int member, Out<int> result)
            {
                Cast.Add((spell, member, !g.Screen.PageOpen && !g.MenuOpen && g.UiScreen == WorldClicks.ScreenView && g.SpellPanelOpen.All(o => o == SpellPanels.Closed)));
                result.Value = Result;
                yield return Request.Frame(1);
            }

            public void Frames(int n) { for (int i = 0; i < n; i++) runner.Advance(ProphetMainLoop.FrameTicks, null); }

            public void Click((int Col, int Row) at, int button = Mouse.ButtonLeft)
            {
                runner.Advance(1, new[] { InputEvent.Pointer(0, at.Col, at.Row) });
                runner.Advance(1, new[] { InputEvent.Pointer(button, at.Col, at.Row) });
                Frames(2);
                runner.Advance(1, new[] { InputEvent.Pointer(0, at.Col, at.Row) });
                Frames(3);
            }

            /// <summary>The member whose spells the window shows, -1 when it is closed.</summary>
            public int Shown => !G.Screen.PageOpen ? -1 : Enumerable.Range(0, GameState.PartySize).Single(m => SpellPanels.Shows(G, m));
            public (int Level, int First) Place(int member = 0) => (G.Party[member].SpellLevelShown, G.Party[member].SpellFirstShown);
        }

        [Test]
        public void TabsAndPagesStayWithTheMember()
        {
            var p = new Play();
            p.Click(Icon[0]);
            Assert.That((p.Shown, p.Place()), Is.EqualTo((0, (0, 0))));
            p.Click(Up);
            Assert.That(p.Place(), Is.EqualTo((0, 0)), "no page before the first");
            p.Click(Down);
            p.Click(Down);
            Assert.That(p.Place(), Is.EqualTo((0, 8)), "twelve lines: two pages");
            p.Click(Icon[3]);
            Assert.That((p.Shown, p.G.SpellPanelLines[3].Count), Is.EqualTo((3, 1)), "another caster's icon");
            p.Click(Icon[1]);
            Assert.That(p.Shown, Is.EqualTo(3), "one without spells");
            p.Click(Icon[3]);
            Assert.That(p.Shown, Is.EqualTo(-1), "the own icon closes");
            p.Click(Icon[0]);
            Assert.That(p.Place(), Is.EqualTo((0, 8)), "as the member left it");
            p.Click(Tab(2));
            Assert.That((p.Place(), p.G.SpellPanelLines[0].Count), Is.EqualTo(((1, 0), 1)), "a tab begins at the first line");
            p.Click(Tab(0));
            Assert.That(p.Place(), Is.EqualTo((-1, 0)), "what is cast without a book");
            p.Click(Nothing, Mouse.ButtonRight);
            Assert.That((p.Shown, p.G.UiScreen, p.G.MenuOpen, p.Cast.Count), Is.EqualTo((-1, WorldClicks.ScreenView, false, 0)), "the right button closes");
        }

        /// <summary>The world stands while the window is open; for the cast it is gone, one copy is used and the member waits.</summary>
        [Test]
        public void ALineCastsOnceAndTheWindowIsGone()
        {
            var p = new Play();
            p.Click(Icon[0]);
            int x = p.G.PartyX, facing = p.G.Facing;
            var line = p.G.SpellPanelLines[0][9];
            p.Click(Down);
            p.Click(Line(6));
            Assert.That((p.Shown, p.Cast.Count, p.G.SpellPanelBusyUntil[0]), Is.EqualTo((0, 0, 0u)), "a line without a spell");
            p.Click(Line(1));
            Assert.That(p.Cast, Is.EqualTo(new[] { (line.Slot, 0, true) }), "the tenth line in the order of the names");
            Assert.That((p.Shown, p.G.SpellPanelLines[0].Count, SpellBooks.Left(p.G.Party[0].MageSpells[line.Slot])), Is.EqualTo((-1, 11, 1)));
            Assert.That((p.G.PartyX, p.G.Facing), Is.EqualTo((x, facing)), "no click reached the view");
            Assert.That(p.G.SpellPanelBusyUntil[0], Is.Not.Zero);
            p.Click(Icon[0]);
            p.Click(Line(0));
            Assert.That((p.Shown, p.Cast.Count), Is.EqualTo((0, 1)), "not again so soon");
            p.Click(Icon[0]);
            p.G.Clock.GameClock += p.G.Spells.Panel.BusyTicks;
            p.Frames(2);
            p.Result = SpellCast.Aborted;
            p.Click(Icon[3]);
            p.Click(Line(0));
            Assert.That(p.Cast.Last(), Is.EqualTo((p.G.Spells.PriestBase + 3, 3, true)));
            Assert.That(SpellBooks.Left(p.G.Party[3].PriestSpells[3]), Is.EqualTo(1), "given up: the copy stays");
        }

        /// <summary>DF-E438: the paralysed and the petrified cast nothing; the stunned do.</summary>
        [TestCase(0x1000, false)]
        [TestCase(0x2000, false)]
        [TestCase(0x4000, false)]
        [TestCase(0x100, true)]
        public void WhoCannotActHasNoWindow(int status, bool opens)
        {
            var p = new Play();
            p.G.Party[0].Status |= status;
            p.Click(Icon[0]);
            Assert.That(p.Shown, Is.EqualTo(opens ? 0 : -1));
            if (!opens) p.Click(Icon[3]);
            p.Click(Icon[opens ? 3 : 0]);
            Assert.That(p.Shown, Is.EqualTo(3), "from another's window");
        }

        /// <summary>Armour keeps a mage's spells away, but not from an elf in the one light mail, nor what is cast without a book.</summary>
        [Test]
        public void ArmourAndTheMagesSpells()
        {
            var g = new Play().G;
            var c = g.Party[0];
            c.MageSpells[SpellBooks.At(c, Unread, 4)] = SpellBooks.Cell(1, 1);
            int other = Enumerable.Range(0, g.ItemTypes.Count).First(i => i != Chain && g.ItemTypes[i]?.Kind == ItemClass.Armour);
            int Count(int race, int body, int level)
            {
                (c.Race, c.Items[PartyInventory.SlotBody]) = (race, body);
                SpellPanels.BuildList(g, 0, level);
                return g.SpellPanelLines[0].Count;
            }
            Assert.That((Count(Elf, Chain, 0), Count(1, Chain, 0), Count(Elf, other, 0), Count(1, -1, 0)), Is.EqualTo((12, 0, 0, 12)));
            Assert.That(Count(1, other, Unread), Is.EqualTo(1));
        }

        /// <summary>The first that fits: a people's own, a class's, the priest's, the mage's.</summary>
        [Test]
        public void TheNamesColours()
        {
            byte Of(int slot, int race, int cls, int level = Unread, int kind = 0) =>
                ProphetSpellWindow.NameColour(new Character { Race = race, ClassIds = new[] { cls, -1, -1 } }, new SpellPanelLine { Level = level, Slot = slot, Kind = kind });
            const int human = 0, thief = ItemRules.ClassThief, paladin = ItemRules.ClassPaladin, ranger = ItemRules.ClassRanger, cleric = ItemRules.ClassCleric;
            Assert.That(new[] { Of(1, 8, thief), Of(9, 3, thief), Of(9, 2, thief), Of(4, 5, thief), Of(4, 1, thief), Of(7, 7, thief) }, Is.EqualTo(new byte[] { 0xb8, 0xec, 0xef, 0xe6, 0xe4, 0xaa }));
            Assert.That(new[] { Of(6, human, thief), Of(6, human, ranger), Of(11, human, ranger), Of(2, human, paladin), Of(12, human, paladin), Of(12, human, cleric), Of(1, human, thief) },
                        Is.EqualTo(new byte[] { 0x6a, 0x78, 0x78, 0x0f, 0x0f, 0xea, 0xe0 }));
            Assert.That(new[] { Of(6, human, thief, 0), Of(6, human, thief, 0, 1) }, Is.EqualTo(new byte[] { 0xe0, 0xea }), "from a book");
        }

        /// <summary>The panel over the portrait never shows; only the caster icon tells whose window it is.</summary>
        [Test]
        public void OnlyTheIconChangesOnThePlayScreen()
        {
            var p = new Play();
            IndexedCanvas Screen() => PlayScreen.Compose(ProphetScreen.Layout, p.G.PictureSet, p.G.Art.Sheet, p.G.Party, _ => -1, StoneProphet.Profile.Text, p.G);
            var closed = Screen();
            p.Click(Icon[3]);
            var open = Screen();
            var icon = p.G.Controls.Areas.First(a => a.Action == ScreenAction.Caster && a.Member == 3).Box;
            var changed = Enumerable.Range(0, open.Px.Length).Where(i => open.Px[i] != closed.Px[i]).ToArray();
            Assert.That(changed, Is.Not.Empty);
            Assert.That(changed.All(i => icon.Contains(i % open.Width, i / open.Width)), Is.True);
        }
    }
}
