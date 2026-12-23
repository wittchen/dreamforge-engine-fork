// SPDX-License-Identifier: GPL-3.0-only
// The spell panels (Simulation/Spells/SpellPanels) against revenloft-re's template tests/game/ui/t_spanel.c: the list, the
// toggle, the click grid and every cast result, case by case as the driver sets them up (its reset(), its stubs: names
// "S" + string number, clock 5000, the cast's result), compared with the readable values of spanel.txt
// (SpellPanelTemplateData.cs). Then the fixed B500, DF-E30 and DF-E31, the calls from the play screen's clicks, the
// panels the rules close, and the quick start's panel opened, scrolled and closed through the main loop.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;
using DreamForge.Tests.Items;
using DreamForge.Tests.World;
using NUnit.Framework;

namespace DreamForge.Tests.Spells
{
    public partial class SpellPanelTests
    {
        // A strings file whose entry n reads "S<n>", as the driver's res_string_get stub (entries xor 0xDC, Formats/TextFile).
        static readonly byte[] StubStrings = MakeStrings(400);

        static byte[] MakeStrings(int n)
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

        /// <summary>The driver's reset(): four cleared records (every book cell 0: known, nothing left), every item slot empty, the panels closed, the clock at 5000.</summary>
        static GameState Reset()
        {
            var g = new GameState { Spells = StrahdSpells.Tables, Art = new ScreenArt(name => name == "T" ? StubStrings : throw new FileNotFoundException(name)) };
            g.Clock.GameClock = 5000;
            for (int k = 0; k < GameState.PartySize; k++)
            {
                var c = g.Party[k] = new Character();
                Array.Clear(c.MageSpells, 0, c.MageSpells.Length);
                Array.Clear(c.PriestSpells, 0, c.PriestSpells.Length);
                for (int i = 0; i < c.Items.Length; i++) c.Items[i] = -1;
            }
            return g;
        }

        static void SetCell(byte[] book, int level, int index, int memorised, int left) => book[level * 10 + index] = SpellBooks.Cell(memorised, left);

        static string Lines(GameState g, int panel) =>
            string.Join(" ", g.SpellPanelLines[panel].Select(l => $"{l.Name}/{l.Level}.{l.Slot}.{l.Member}.{l.Kind}"));

        /// <summary>build_list: member m at level 0 to 2, mage cells known except every third (one memorised, j % 4 left), priest cells known at even j (two memorised, 1 + j % 3 left); body armour and elven chain each with and without; race 2 or elf.</summary>
        [Test]
        public void BuildList()
        {
            foreach (string c in BuildListCases)
            {
                var parts = c.Split('|');
                var v = parts[0].Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(int.Parse).ToArray();
                int m = v[0], lvl = v[1], armour = v[2], elven = v[3], race = v[4], count = v[5];
                var g = Reset();
                var armours = Enumerable.Range(0, 4).Select(i => new ItemWorld.Def(0x40 + i, armour != 0 ? ItemClass.Armour : 0)).ToArray();
                g.ItemTypes = ItemWorld.Types(armours);
                g.Items = new ItemTables { ElvenChain = elven != 0 ? new[] { 0x40, 0x41, 0x42, 0x43 } : Array.Empty<int>() };
                for (int i = 0; i < 4; i++)
                {
                    var p = g.Party[i];
                    for (int k = 0; k < 80; k++) p.MageSpells[k] = p.PriestSpells[k] = 0xff;
                    p.Race = race;
                    p.Items[PartyInventory.SlotBody] = 0x40 + i;
                }
                for (int j = 0; j < 10; j++)
                {
                    SetCell(g.Party[m].MageSpells, lvl, j, j % 3 == 0 ? 0xf : 1, j % 4);
                    SetCell(g.Party[m].PriestSpells, lvl, j, j % 2 != 0 ? 0xf : 2, 1 + j % 3);
                }
                SpellPanels.BuildList(g, m, lvl);
                Assert.That((g.SpellPanelLines[m / 2].Count, Lines(g, m / 2)), Is.EqualTo((count, parts[1].Trim())), "build_list " + parts[0]);
            }
        }

        /// <summary>DF-E438: the panel of a member who cannot act stays shut; an open one can still be closed.</summary>
        [TestCase(0x1000)] [TestCase(0x2000)]
        public void WhoCannotActOpensNoPanel(int status)
        {
            var g = Reset();
            g.Party[0].Caster = 2;
            SetCell(g.Party[0].MageSpells, 0, 0, 1, 1);
            g.Party[0].Status = status;
            bool open = SpellPanels.Shows(g, 0);
            SpellPanels.Toggle(g, 0);
            Assert.That((open, SpellPanels.Shows(g, 0)), Is.EqualTo((false, false)));
            g.Party[0].Status = 0;
            SpellPanels.Toggle(g, 0);
            Assert.That(SpellPanels.Shows(g, 0), Is.True);
            g.Party[0].Status = status;
            SpellPanels.Toggle(g, 0);
            Assert.That(SpellPanels.Shows(g, 0), Is.False);
        }

        /// <summary>toggle: member i of either panel; dead, odd status or none; caster or not; the panel open for this member or the other; level shown 0 or 1.
        /// The template's status 0x3fff would hold paralysis and petrifaction, which open no panel here (DF-E438): those bits are left out.</summary>
        [Test]
        public void Toggle()
        {
            for (int k = 0; k < 64; k++)
            {
                int i = k & 3;
                var g = Reset();
                var p = g.Party[i];
                p.Status = (k & 4) != 0 ? 0x4000 : (k & 8) != 0 ? 0x3fff & ~CombatRules.StatusCannotAct : 0;
                p.Caster = (k & 16) != 0 ? 0 : 2;
                p.SpellLevelShown = (k >> 5) != 0 ? 1 : 0;
                g.SpellPanelOpen[i / 2] = ((k >> 5) & 1) != 0 ? 1 : 0;
                g.SpellPanelMember[i / 2] = ((k >> 3) & 1) != 0 ? i : i ^ 1;
                g.SpellPanelBusyUntil[i / 2] = 99;
                for (int j = 0; j < 10; j++)
                {
                    SetCell(p.MageSpells, 0, j, 1, 1);
                    p.PriestSpells[j] = 0xf;
                }
                SpellPanels.Toggle(g, i);
                string got = $"{i} {(p.Status == (0x3fff & ~CombatRules.StatusCannotAct) ? 0x3fff : p.Status):x4} {p.Caster} {(k >> 5) & 1} {g.SpellPanelOpen[0]} {g.SpellPanelOpen[1]} {g.SpellPanelMember[0]} {g.SpellPanelMember[1]} " +
                             $"{g.SpellPanelBusyUntil[0]} {g.SpellPanelBusyUntil[1]} {g.SpellPanelLines[0].Count} {g.SpellPanelLines[1].Count}";
                Assert.That(got, Is.EqualTo(ToggleCases[k]), $"toggle case {k}");
            }
        }

        /// <summary>
        /// The driver's click setup: member 0 or 3 shows level 3 from line 0 or 6 of a list of 4 or 20 lines (line j: level
        /// j % 4, slot j % 5, kind j &amp; 1), every cell memorised once with 3 left, the cast succeeding.
        /// </summary>
        static GameState ClickSetup(int s, int v, out int member)
        {
            var g = Reset();
            int i = member = s != 0 ? 3 : 0;
            var p = g.Party[i];
            p.Name = "HERO";
            g.SpellPanelMember[s] = i;
            p.SpellLevelShown = 3;
            p.SpellFirstShown = v == 0 ? 0 : 6;
            for (int j = 0; j < (v == 0 ? 4 : 20); j++)
                g.SpellPanelLines[s].Add(new SpellPanelLine { Name = "L" + j, Level = j % 4, Slot = j % 5, Member = i, Kind = j & 1 });
            for (int j = 0; j < 8; j++)
                for (int k = 0; k < 10; k++) { SetCell(p.MageSpells, j, k, 1, 3); SetCell(p.PriestSpells, j, k, 1, 3); }
            return g;
        }

        // A cast that gives its result only when it runs as a sequence, so a call lost as a plain statement leaves 0 (failed).
        static Func<GameState, int, int, Out<int>, IEnumerable<Request>> Casting(int result, List<int> cast = null) =>
            (g, spell, member, o) => Cast(spell, o, result, cast);

        static IEnumerable<Request> Cast(int spell, Out<int> o, int result, List<int> cast)
        {
            cast?.Add(spell);
            o.Value = result;
            yield break;
        }

        // The driver's text buffer: only the cast messages are written into it (sprintf), the others are posted directly.
        static string TextBuffer(GameState g, string before) => g.MessageText.Contains(" CASTS ") ? g.MessageText : before;

        /// <summary>
        /// The click grid: both panels, eight rows (the tabs' first and last row, around the scroll strip's middle, the
        /// first spell line and two lower ones), nine columns, three lists. The cases whose tab lies outside the books
        /// (DF-E31: the template shows levels -13 to 13 there) are not compared.
        /// </summary>
        [Test]
        public void ClickGrid()
        {
            int[] xs = { 0x146, 0x15f, 0x160, 0x136, 0x146, 0x147, 0x147 + 11 * 2 + 3, 0x147 + 11 * 5 };
            int[] ys = { 0, 2, 8, 9, 0xd5, 0xd5 + 6, 0xd5 + 7, 40, 100 };
            string text = "";
            int n = 0, compared = 0;
            for (int s = 0; s < 2; s++)
                for (int a = 0; a < 8; a++)
                    for (int b = 0; b < 9; b++)
                        for (int v = 0; v < 3; v++, n++)
                        {
                            var g = ClickSetup(s, v, out int i);
                            g.CastSpell = Casting(1);
                            int col0 = s != 0 ? 0xd5 : 2;
                            bool scroll = col0 <= ys[b] && col0 + 6 >= ys[b];
                            int tab = (ys[b] - (col0 + 10)) / 16;
                            bool outside = !scroll && xs[a] >= 0x136 && xs[a] <= 0x146 && (tab < 0 || tab >= 8);
                            g.MessageText = text;
                            TestWorld.Run(SpellPanels.Click(g, s, xs[a], ys[b]));
                            text = TextBuffer(g, text);
                            var p = g.Party[i];
                            var expected = ClickCases[n].Split('|');
                            if (outside)
                            {
                                Assert.That((p.SpellLevelShown, g.SpellPanelOpen[s]), Is.EqualTo((3, 0)), "DF-E31: a tab outside the books does nothing, case " + expected[0]);
                                text = expected[1].Trim();      // the template's text buffer goes on from its own value
                                continue;
                            }
                            string got = $"{s} {xs[a]:x} {ys[b]} {v} {g.SpellPanelOpen[0]} {g.SpellPanelOpen[1]} {p.SpellFirstShown} {p.SpellLevelShown} {g.SpellPanelBusyUntil[s]} {g.SpellPanelLines[s].Count}";
                            Assert.That((got, text), Is.EqualTo((expected[0].Trim(), expected[1].Trim())), $"click case {n}");
                            compared++;
                        }
            Assert.That((n, compared), Is.EqualTo((432, 351)), "click grid cases=432, 81 with the tab outside the books");
        }

        /// <summary>A spell line (line 2: level 2, slot 3) with each result of the cast (1, 0, -2, 5, -1), a mage and a priest line, a dead member, a busy panel.</summary>
        [Test]
        public void CastResults()
        {
            int[] results = { 1, 0, -2, 5, -1 };
            string text = "";
            for (int k = 0; k < 40; k++)
            {
                var g = Reset();
                int s = 1, i = 3;
                var p = g.Party[i];
                p.Name = "PRIEST";
                g.SpellPanelMember[s] = i;
                p.SpellFirstShown = 0;
                p.SpellLevelShown = 1;
                p.Status = (k & 8) != 0 ? 0x4000 : 0;
                g.SpellPanelBusyUntil[s] = ((k >> 4) & 1) != 0 ? 77u : 0u;
                for (int j = 0; j < 8; j++)
                    for (int a = 0; a < 10; a++) { SetCell(p.MageSpells, j, a, 1, 3); SetCell(p.PriestSpells, j, a, 1, 3); }
                for (int j = 0; j < 6; j++)
                    g.SpellPanelLines[s].Add(new SpellPanelLine { Name = "N" + j, Level = 2, Slot = 1 + j, Member = i, Kind = (k >> 2) & 1 });
                g.CastSpell = Casting(results[k % 5]);
                g.MessageText = text;
                TestWorld.Run(SpellPanels.Click(g, s, 0x147 + 11 * 2, 100));
                text = TextBuffer(g, text);
                string got = $"{results[k % 5]} {(k >> 2) & 1} {(k >> 3) & 1} {(k >> 4) & 1} {g.SpellPanelOpen[0]} {g.SpellPanelOpen[1]} {g.SpellPanelBusyUntil[s]} " +
                             $"{g.SpellPanelLines[s].Count} {SpellBooks.Left(p.MageSpells[23])} {SpellBooks.Left(p.PriestSpells[23])}";
                var expected = CastCases[k].Split('|');
                Assert.That((got, text), Is.EqualTo((expected[0].Trim(), expected[1].Trim())), $"click cast case {k}");
            }
        }

        /// <summary>B500 (fixed): a click above the first line outside the tabs (row 0x130, line -2) casts nothing and uses nothing; the original cast through the line before the list.</summary>
        [Test]
        public void B500AClickAboveTheLinesDoesNothing()
        {
            var g = ClickSetup(0, 0, out int i);
            var cast = new List<int>();
            g.CastSpell = Casting(1, cast);
            TestWorld.Run(SpellPanels.Click(g, 0, 0x130, 40));
            Assert.That((cast.Count, g.SpellPanelBusyUntil[0], g.SpellPanelOpen[0]), Is.EqualTo((0, 0u, 0)), "B500");
        }

        /// <summary>DF-E30 (fixed): a first line past the list's end (a shorter list after a lost level) draws no line; the original drew stale ones.</summary>
        [Test]
        public void DfE30NothingIsDrawnBehindTheList()
        {
            var g = ClickSetup(0, 1, out int i);       // first line 6 ...
            g.SpellPanelLines[0].RemoveRange(4, 16);     // ... of a list built again with four lines
            g.SpellPanelOpen[0] = SpellPanels.Drawn;
            var canvas = new IndexedCanvas(PlayScreenLayout.Width, PlayScreenLayout.Height);
            Assert.DoesNotThrow(() => SpellPanels.Draw(canvas, g, 0, 0, (group, entry) => null, row => null), "DF-E30");
        }

        // ---- the callers

        /// <summary>The play screen's clicks: the caster icon (case 2) opens member 0's panel, the strip between the portraits (case 17) and a portrait (case 4) go to the open panel and scroll it; the icon again closes it.</summary>
        [Test]
        public void ThePlayScreensClicksReachThePanel()
        {
            var g = Reset();
            g.Controls = StrahdsPossession.Profile.Screen.Controls;
            var p = g.Party[0];
            p.Caster = 2;
            for (int j = 0; j < 7; j++) SetCell(p.MageSpells, 0, j, 2, 2);     // 14 lines at level 1
            TestWorld.Run(WorldClicks.Click(g, 290, 28, 1));                    // the caster icon of member 0
            Assert.That((g.SpellPanelOpen[0], g.SpellPanelMember[0], g.SpellPanelLines[0].Count), Is.EqualTo((SpellPanels.Redraw, 0, 14)), "case 2: spellpanel_toggle");
            TestWorld.Run(HandUse.ClickMember(g, 0, 380, 5, 1));                // the scroll strip's lower half over portrait 0: down
            Assert.That(p.SpellFirstShown, Is.EqualTo(6), "case 4: hud_click_member hands the click to the panel");
            TestWorld.Run(WorldClicks.Click(g, 316, 54, 1));                    // the tab row in the strip: level 3
            Assert.That((p.SpellLevelShown, p.SpellFirstShown), Is.EqualTo((2, 0)), "case 17: spellpanel_click");
            TestWorld.Run(WorldClicks.Click(g, 290, 28, 1));
            Assert.That(g.SpellPanelOpen[0], Is.EqualTo(SpellPanels.Closed), "case 2 again: closed");
        }

        /// <summary>A death and a level drain that kills close the member's open panel; a lost level marks it to be drawn again; the busy time runs out in the main loop's step.</summary>
        [Test]
        public void TheRulesCloseAndRefreshThePanel()
        {
            var g = ItemWorld.New(ItemWorld.Types());
            g.Spells = StrahdSpells.Tables;
            g.Combat = StrahdCombat.Tables;
            g.SpellPanelMember[0] = 1;
            g.SpellPanelOpen[0] = SpellPanels.Drawn;
            CombatRules.MemberDied(g, 0);
            Assert.That(g.SpellPanelOpen[0], Is.EqualTo(SpellPanels.Drawn), "another member's death");
            CombatRules.MemberDied(g, 1);
            Assert.That(g.SpellPanelOpen[0], Is.EqualTo(SpellPanels.Closed), "combat_member_died");

            g.SpellPanelOpen[0] = SpellPanels.Drawn;
            g.Party[1].Levels[0] = 6;
            Advancement.DrainLevel(g, 1);
            Assert.That(g.SpellPanelOpen[0], Is.EqualTo(SpellPanels.Redraw), "advance_drain_level");
            g.Party[1].Levels[0] = 1;
            Advancement.DrainLevel(g, 1);
            Assert.That((g.Party[1].Status & CombatRules.StatusDead, g.SpellPanelOpen[0]), Is.EqualTo((CombatRules.StatusDead, SpellPanels.Closed)), "advance_drain_level: drained to death");

            g.SpellPanelBusyUntil[0] = 100;
            g.Clock.GameClock = 99;
            SpellPanels.ExpireBusy(g);
            Assert.That(g.SpellPanelBusyUntil[0], Is.EqualTo(100u), "not yet");
            g.SpellPanelOpen[0] = SpellPanels.Drawn;
            g.Clock.GameClock = 100;
            SpellPanels.ExpireBusy(g);
            Assert.That((g.SpellPanelBusyUntil[0], g.SpellPanelOpen[0]), Is.EqualTo((0u, SpellPanels.Redraw)), "hud_expire_spell_panels");
        }

        /// <summary>
        /// Smoke on the quick start through the main loop: member 0's caster icon opens her panel, the scroll strip pages it
        /// (the test gives her eight casts left at level 1, the quick start has none memorised), the icon closes it.
        /// </summary>
        [Test]
        public void TheQuickStartsPanelOpensScrollsAndCloses()
        {
            var strahd = StrahdsPossession.Profile;
            var levels = LevelsFile.Open(GameData.Require(strahd.Key, "LEVELS.DAT"));
            var g = GameWorld.Create(strahd, levels, name => File.ReadAllBytes(GameData.Require(strahd.Key, name)));
            var save = SaveGame.Open(GameData.RequireSave(strahd.Key), strahd.Saves);
            IEnumerable<Request> StartThenLoop()
            {
                yield return Request.Call(GameWorld.Start(g, save));
                yield return Request.Call(strahd.World.Loop(g));
            }
            var runner = new SequenceRunner(StartThenLoop(), g);
            runner.Advance(0, Array.Empty<InputEvent>());
            void Click(int col, int row)
            {
                runner.Advance(0, new[] { InputEvent.Pointer(1, col, row) });
                runner.Advance(3, null);
                runner.Advance(0, new[] { InputEvent.Pointer(0, col, row) });
                Frames(2);
            }
            void Frames(int n) { for (int i = 0; i < n; i++) runner.Advance(StrahdMainLoop.FrameTicks, null); }

            Frames(7);
            if (g.Screen.PageOpen) Click(160, 132);       // the quick start's remark
            var e = g.Party[0];
            Assert.That(SpellBooks.CasterSlot(g, SpellBooks.Mage, 0), Is.GreaterThanOrEqualTo(0), "member 0 casts mage spells");
            int known = 0;
            for (int k = 0; k < 10 && known < 4; k++)
            {
                int i = SpellBooks.At(e, 0, k);
                if (SpellBooks.Memorised(e.MageSpells[i]) == SpellBooks.NotKnown) continue;
                e.MageSpells[i] = SpellBooks.Cell(2, 2);
                known++;
            }
            e.SpellLevelShown = 0;
            e.SpellFirstShown = 0;
            Click(28, 290);
            Assert.That((g.SpellPanelOpen[0], g.SpellPanelMember[0], g.SpellPanelLines[0].Count), Is.EqualTo((SpellPanels.Drawn, 0, 2 * known)), "opened and drawn");
            Click(5, 380);
            Assert.That(e.SpellFirstShown, Is.EqualTo(6), "scrolled down");
            Click(5, 330);
            Assert.That(e.SpellFirstShown, Is.EqualTo(0), "scrolled up");
            Click(28, 290);
            Assert.That(g.SpellPanelOpen[0], Is.EqualTo(SpellPanels.Closed), "closed");
        }
    }
}
