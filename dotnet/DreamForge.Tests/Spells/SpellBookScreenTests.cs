// SPDX-License-Identifier: GPL-3.0-only
// The spell book screens (Simulation/Spells/SpellBookScreen) against revenloft-re's template tests/game/spells/t_spbk1.c
// (spbk1.txt, commit 10017b3): the labels and the list columns of spellbook_draw_list, the clicks of
// spellbook_adjust_count over every level's grid, the scripted mouse of spellbook_menu and the loop of the two screens
// over the casters, the ring of spell slots included. The template's call logs and its "nothing else changed" checksums
// come from its fakes and the original's memory and are not rebuilt; its readable values, the list columns' and the
// books' checksums are. Then the bright picture at the screen's edge (Thomas: as the original).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;
using DreamForge.Tests.Items;
using NUnit.Framework;

namespace DreamForge.Tests.Spells
{
    public class SpellBookScreenTests
    {
        const int FontAdvance = 6, Done = 5 + 0x42 * 4 + 1;

        // The template's party(variant): classes -1, level 2 + member + variant, the books' memorised counts by a
        // formula (nothing left), names A to D; a cleric, a mage, a paladin (level 9 in variants 1 and 2, else 5) and a
        // ranger / cleric of level 4; member 0 cannot act in variant 2; intelligence 17 for the mage, wisdom 16 and 12
        // for the clerics. Member 1 wears the ring of spell slots (the template's fake says so for member 1).
        static GameState Party(int variant)
        {
            var g = new GameState { Spells = StrahdSpells.Tables };
            g.Items.SpellSlotRing = 0x48;
            for (int i = 0; i < GameState.PartySize; i++)
            {
                var c = g.Party[i] = new Character { Name = ((char)('A' + i)).ToString() };
                for (int k = 0; k < 3; k++) c.ClassIds[k] = -1;
                c.Levels[0] = 2 + i + variant;
                for (int l = 0; l < SpellTables.Levels; l++)
                    for (int n = 0; n < 10; n++)
                    {
                        c.PriestSpells[l * 10 + n] = (byte)((i + l + n + variant) % 5 == 0 ? 0xf : (i + l * 3 + n) % 4);
                        c.MageSpells[l * 10 + n] = (byte)((i + l * 2 + n) % 6 == 0 ? 0xf : (n + l) % 3);
                    }
            }
            var p = g.Party;
            p[0].ClassIds[0] = ItemRules.ClassCleric;
            p[1].ClassIds[0] = ItemRules.ClassMage;
            p[2].ClassIds[0] = ItemRules.ClassPaladin;
            p[2].Levels[0] = variant != 0 ? 9 : 5;
            p[3].ClassIds[0] = ItemRules.ClassRanger;
            p[3].ClassIds[1] = ItemRules.ClassCleric;
            p[3].Levels[1] = 4;
            if (variant == 2) p[0].Status = 0x8000;
            p[1].Ability[3] = 17;
            p[0].Ability[4] = 16;
            p[3].Ability[4] = 12;
            p[1].Items[GameClock.SlotRing0] = 0x48;
            return g;
        }

        // Font 1 in RES0 (every glyph 8 x 8, FontAdvance columns), the strings "S<n>" in T; no pictures (no HUD base).
        static void WithFont(GameState g)
        {
            var glyphs = InventoryScreenTests.Sprites(GameFont.Characters, 8, Enumerable.Repeat((byte)FontAdvance, GameFont.Characters).ToArray());
            var files = new Dictionary<string, byte[]> { ["RES0"] = InventoryScreenTests.Res(Array.Empty<byte>(), glyphs), ["T"] = Strings(400) };
            g.Art = new ScreenArt(name => files.TryGetValue(name, out var f) ? f : throw new FileNotFoundException(name));
        }

        static byte[] Strings(int n)
        {
            var body = new List<byte>();
            var offsets = new int[n];
            int at = 4 + 4 * n;
            for (int i = 0; i < n; i++)
            {
                offsets[i] = at + body.Count;
                var s = Encoding.ASCII.GetBytes("S" + i);
                body.Add((byte)s.Length);
                body.Add(0);
                body.AddRange(s.Select(b => (byte)(b ^ 0xDC)));
            }
            var file = new List<byte>(BitConverter.GetBytes(n));
            foreach (int o in offsets) file.AddRange(BitConverter.GetBytes(o));
            file.AddRange(body);
            return file.ToArray();
        }

        // The template's book: memorised from its generator, nothing left; the slots per level.
        static byte[] Book(Template.Rand r, Func<Template.Rand, int> memorised)
        {
            var cells = new byte[SpellTables.Levels * 10];
            for (int i = 0; i < cells.Length; i++) cells[i] = (byte)memorised(r);
            return cells;
        }

        static void Allocate(GameState g)
        {
            for (int k = 0; k < SpellBookScreen.Levels; k++) g.SpellBook.Rows[k] = new SpellBookColumn[10];
        }

        // Runs a sequence with the game state to its end; each wait passes its ticks.
        static void Run(GameState g, IEnumerable<Request> sequence)
        {
            var runner = new SequenceRunner(sequence, g);
            int guard = 0;
            for (var r = runner.Advance(0, null); r.Kind != RequestKind.Done; r = runner.Advance(r.WaitTicks, null))
                if (++guard > 10000) Assert.Fail("the sequence never ends");
        }

        // The template's rowscrc: the six levels' ten columns, id and count each.
        static uint RowsCrc(GameState g)
        {
            uint c = 0;
            foreach (var row in g.SpellBook.Rows) c = Template.Crc(c, row.SelectMany(k => new[] { (byte)k.Id, (byte)k.Count }));
            return c;
        }

        // The labels text_draw_centred wrote, in order: the runs of glyphs on the buttons' rows and the lists' title rows.
        static string Labels(IndexedCanvas c)
        {
            var l = StrahdSpells.Tables.Book;
            var rows = new HashSet<int> { 1, 2 };
            foreach (int r in l.ListRows) { rows.Add(r + 2); rows.Add(r + 0xe); }
            var runs = new List<(int Row, int Col, string Text)>();
            foreach (var o in c.Ops.Where(o => o.What == IndexedCanvas.Op.Kind.Draw && o.Picture.Res == "RES0" && rows.Contains(o.Y)))
            {
                char ch = (char)o.Picture.Frame;
                if (runs.Count > 0 && runs[^1].Row == o.Y && runs[^1].Col + runs[^1].Text.Length * FontAdvance == o.X)
                    runs[^1] = (o.Y, runs[^1].Col, runs[^1].Text + ch);
                else runs.Add((o.Y, o.X, ch.ToString()));
            }
            return string.Concat(runs.Select(r => r.Text + "|"));
        }

        // ------------------------------------------------------------------ spellbook_draw_list

        /// <summary>
        /// spbk1 drawlist.v0..v2 and drawlist.text.v0..v2: the buttons of the casters (a paladin from level 9, not one who
        /// cannot act) and "done", the six levels' titles and slots, and the list columns (rows crc).
        /// </summary>
        [TestCase(0, 0, "A|D|done|LEVEL 1|(2 MAX)|LEVEL 2|(2 MAX)|LEVEL 3|(4 MAX)|LEVEL 4|(2 MAX)|LEVEL 5|(0 MAX)|LEVEL 6|(1 MAX)|", 0xff27190eu)]
        [TestCase(0, 1, "B|done|LEVEL 1|(2 MAX)|LEVEL 2|(2 MAX)|LEVEL 3|(4 MAX)|LEVEL 4|(2 MAX)|LEVEL 5|(0 MAX)|LEVEL 6|(1 MAX)|", 0x9add0c9eu)]
        [TestCase(1, 0, "A|C|D|done|LEVEL 1|(0 MAX)|LEVEL 2|(2 MAX)|LEVEL 3|(1 MAX)|LEVEL 4|(2 MAX)|LEVEL 5|(3 MAX)|LEVEL 6|(3 MAX)|", 0x13abd30du)]
        [TestCase(1, 1, "B|done|LEVEL 1|(0 MAX)|LEVEL 2|(2 MAX)|LEVEL 3|(1 MAX)|LEVEL 4|(2 MAX)|LEVEL 5|(3 MAX)|LEVEL 6|(3 MAX)|", 0xf4e54e4cu)]
        [TestCase(2, 0, "C|D|done|LEVEL 1|(3 MAX)|LEVEL 2|(0 MAX)|LEVEL 3|(2 MAX)|LEVEL 4|(3 MAX)|LEVEL 5|(1 MAX)|LEVEL 6|(0 MAX)|", 0xa9c85474u)]
        [TestCase(2, 1, "B|done|LEVEL 1|(3 MAX)|LEVEL 2|(0 MAX)|LEVEL 3|(2 MAX)|LEVEL 4|(3 MAX)|LEVEL 5|(1 MAX)|LEVEL 6|(0 MAX)|", 0xcaf54b9eu)]
        public void TheListIsDrawnAsTheOriginals(int variant, int kind, string labels, uint rowsCrc)
        {
            var g = Party(variant);
            WithFont(g);
            var r = new Template.Rand((uint)(variant + 5));
            var cells = Book(r, x => x.Below(7) == 0 ? 0xf : x.Below(4));
            var points = Enumerable.Range(0, 8).Select(_ => (byte)r.Below(5)).ToArray();
            Allocate(g);
            Run(g, SpellBookScreen.DrawList(g, kind, variant + kind, 4 + 8 * variant, 20 + variant, cells, points, 0x42 + 0x50 * kind));
            Assert.That((Labels(g.Screen.Full), RowsCrc(g)), Is.EqualTo((labels, rowsCrc)));
            Assert.That((g.ScreenPalette, g.ScreenPaletteDimmed, g.PaletteFadesOut, g.PaletteFadesIn), Is.EqualTo((20 + variant, true, 1, 1)), "shown dimmed after a fade out and in");
        }

        // ------------------------------------------------------------------ spellbook_adjust_count

        /// <summary>
        /// spbk1 adjust.ch0 / ch1: clicks at 9 x 10 offsets, plain and with the columns shifted, over the six lists: how
        /// many changed a count (drawn), the book's checksum after every click (sk-crc) and the columns at the end (rows).
        /// </summary>
        [TestCase(0, 49, 0xd64127e6u, 0x5582529au)]
        [TestCase(1, 29, 0x7b4d3622u, 0x72bc1c69u)]
        public void TheClicksChangeTheCountsAsTheOriginals(int kind, int drawn, uint cellsCrc, uint rowsCrc)
        {
            int[] dx = { 0x2d, 0x2e, 0x30, 0x3a, 0x3b, 0x47, 0x80, 0xa4, 0xa5 }, dy = { 0, 1, 2, 9, 10, 12, 13, 21, 22, 40 };
            var g = Party(0);
            var r = new Template.Rand((uint)(33 + kind));
            var cells = Book(r, x => x.Below(5) == 0 ? 0xf : x.Below(3));
            var points = Enumerable.Range(0, 8).Select(_ => (byte)(1 + r.Below(4))).ToArray();
            Allocate(g);
            Run(g, SpellBookScreen.DrawList(g, kind, 0, 0, 20, cells, points, 0x42));
            var l = StrahdSpells.Tables.Book;
            uint cs = 0;
            int changed = 0;
            for (int level = 0; level < 6; level++)
                for (int k = 0; k < 2; k++)
                    for (int x = 0; x < 9; x++)
                        for (int y = 0; y < 10; y++)
                        {
                            var before = (byte[])cells.Clone();
                            SpellBookScreen.AdjustCount(g, kind, l.ListRows[level] + dx[x] + (k != 0 ? 12 * (x % 3) : 0), l.ListCols[level] + dy[y], 0x32, cells, points, 0x42);
                            if (!before.SequenceEqual(cells)) changed++;
                            cs = Template.Crc(cs, cells);
                        }
            Assert.That((changed, cs, RowsCrc(g)), Is.EqualTo((drawn, cellsCrc, rowsCrc)));
        }

        // ------------------------------------------------------------------ spellbook_menu and the screens

        // The template's scripted mouse: each entry (pressed, row, column) is what the next poll finds; here an entry
        // stands from one tick's wait to the next (a press is found by the poll that takes it and the poll that waits
        // for its release, as the original's next poll would). After the script the pointer is on "done", pressed and
        // released in turn. Returns how many entries were used.
        static int Scripted(GameState g, IEnumerable<Request> sequence, (int Pressed, int Row, int Col)[] script)
        {
            int pos = 0, ended = 0;
            void Next()
            {
                if (pos >= script.Length)
                {
                    ended++;
                    (g.Input.Buttons, g.Input.PointerRow, g.Input.PointerCol) = (ended & 1, 5, Done);
                }
                else (g.Input.Buttons, g.Input.PointerRow, g.Input.PointerCol) = script[pos++];
            }
            Next();
            var runner = new SequenceRunner(sequence, g);
            int guard = 0;
            for (var r = runner.Advance(0, null); r.Kind != RequestKind.Done; r = runner.Advance(r.WaitTicks, null))
            {
                if (++guard > 10000) Assert.Fail("the screen never ends");
                if (r.WaitTicks == 1) Next();
            }
            return pos;
        }

        static readonly (int, int, int)[][] MenuScripts =
        {
            new[] { (0, 0, 0), (0, 0x18f, 20), (0, 5, 0x13f), (1, 100, 8 + 5), (0, 0, 0), (1, 5, 5 + 0x42 * 2 + 3) },
            new[] { (1, 5, 5 + 3), (0, 0, 0), (1, 5, 5 + 0x42 * 1 + 0x30), (0, 0, 0), (1, 5, 5 + 0x42 * 3 + 4), (1, 5, 5 + 0x42 * 4) },
            new[] { (1, 20, 20), (0, 0, 0), (1, 9999, 9999) },
            new[] { (0, 5, 0x13f), (0, 0, 0), (0, 0x18f, 0) },
            new[] { (1, 5, 2), (0, 0, 0) },
        };

        /// <summary>
        /// spbk1 menu.v0..v4: idle at the edges, a click in a list, on the shown member's button, past a button, on a
        /// member who casts no priest spells, above the first button, then "done": the button returned, the script used
        /// and the book's checksum.
        /// </summary>
        [TestCase(0, 4, 6, 0x162cf75du)]
        [TestCase(1, 3, 5, 0xbec02d83u)]
        [TestCase(2, 4, 3, 0xbc80e81fu)]
        [TestCase(3, 4, 3, 0xb677a28au)]
        [TestCase(4, 4, 2, 0x8210f430u)]
        public void TheMenuAnswersTheMouseAsTheOriginals(int variant, int returned, int used, uint cellsCrc)
        {
            var g = Party(0);
            var r = new Template.Rand((uint)variant);
            var cells = Book(r, x => x.Below(3));
            var points = Enumerable.Repeat((byte)3, 8).ToArray();
            g.SpellBook.Bright = (variant & 1) != 0;
            var clicked = new Out<int>();
            int u = Scripted(g, SpellBookScreen.Menu(g, SpellBooks.Priest, 0, 4, 20, cells, points, 0x42, clicked), MenuScripts[variant]);
            Assert.That((clicked.Value, u, Template.Crc(0, cells)), Is.EqualTo((returned, used, cellsCrc)));
            Assert.That(g.SpellBook.Rows.All(row => row == null), "the columns freed");
        }

        /// <summary>
        /// spbk1 screen.priest / screen.mage v0..v2: the first caster's list, a click on a member who does not cast that
        /// kind, then on a caster (priest) or another non-caster (mage), then "done": shown, the script used, the last
        /// slots and the third level's, doubled for the mage with the ring.
        /// </summary>
        [TestCase(0, false, 3, 2, 0)]
        [TestCase(0, true, 2, 1, 0)]
        [TestCase(1, false, 3, 2, 0)]
        [TestCase(1, true, 3, 2, 0)]
        [TestCase(2, false, 3, 2, 0)]
        [TestCase(2, true, 4, 2, 2)]
        public void TheScreensGoOverTheCastersAsTheOriginals(int variant, bool mage, int slots0, int slots1, int slots2)
        {
            var g = Party(variant);
            var script = new[] { (1, 5, 5 + 0x42 * 2 + 1), (0, 0, 0), (1, 5, 5 + 0x42 * (mage ? 0 : 3) + 1), (0, 0, 0) };
            var shown = new Out<int>();
            int used = Scripted(g, mage ? SpellBookScreen.ScreenMage(g, shown) : SpellBookScreen.ScreenPriest(g, shown), script);
            Assert.That((shown.Value, used, g.SpellSlots[0], g.SpellSlots[1], g.SpellSlots[2]), Is.EqualTo((1, 4, slots0, slots1, slots2)));
            Assert.That(g.Screen.FullOpen, Is.False, "the screen's layer closed");
        }

        /// <summary>No member casts: nothing is shown and the screen's layer never opens.</summary>
        [Test]
        public void WithoutCastersNothingIsShown()
        {
            var g = Party(0);
            g.Party[1].ClassIds[0] = ItemRules.ClassFighter;
            var shown = new Out<int>();
            Run(g, SpellBookScreen.ScreenMage(g, shown));
            Assert.That((shown.Value, g.Screen.FullOpen, g.PaletteFadesOut), Is.EqualTo((0, false, 0)));
        }

        // ------------------------------------------------------------------ the edge (Thomas, 18.12.2026: as the original)

        /// <summary>
        /// With no button held the pointer at the bottom row or the right column shows the screen's picture bright; away
        /// from the edge the list stands dimmed again. A press dims it too.
        /// </summary>
        [Test]
        public void TheEdgeShowsTheBrightPicture()
        {
            var g = Party(0);
            var cells = new byte[80];
            var points = Enumerable.Repeat((byte)3, 8).ToArray();
            var clicked = new Out<int>();
            var runner = new SequenceRunner(SpellBookScreen.Menu(g, SpellBooks.Mage, 1, 4, 11, cells, points, 0x42, clicked), g);
            var r = runner.Advance(0, null);
            while (r.WaitTicks != 1) r = runner.Advance(r.WaitTicks, null);       // the fades
            var seen = new List<(bool Dimmed, int Page)>();
            foreach (var (row, col) in new[] { (0x18f, 100), (100, 100), (100, 0x13f), (100, 0x13e) })
            {
                (g.Input.PointerRow, g.Input.PointerCol) = (row, col);
                r = runner.Advance(1, null);
                seen.Add((g.ScreenPaletteDimmed, g.Screen.Pages.ShowPage));
            }
            Assert.That(seen, Is.EqualTo(new[] { (false, 1), (true, 0), (false, 1), (true, 0) }), "bright at the edge, the page flipped each time");
            Assert.That(g.ScreenPalette, Is.EqualTo(11));
        }
    }
}
