// SPDX-License-Identifier: GPL-3.0-only
// The spell books (Simulation/Spells/SpellBooks) against revenloft-re's template tests/game/spells/t_spells.c and its
// expected output tests/expected/code2/spells.txt (commit 10017b3): the slots per level, the fits after a level change, the
// books opened for a cleric and a paladin, and which class slot casts, each rebuilt case by case with the drivers' random
// books and checked by the checksums the template prints. Then the fixed B042, the scribe rule and the quick start's books.
using System;
using System.Collections.Generic;
using System.Linq;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;
using NUnit.Framework;

namespace DreamForge.Tests.Spells
{
    public class SpellBookTests
    {
        static GameState State(SpellTables tables = null)
        {
            var g = new GameState { Spells = tables ?? StrahdSpells.Tables };
            for (int k = 0; k < GameState.PartySize; k++) g.Party[k] = new Character();
            return g;
        }

        // The template's randparty: four records cleared, then per member status, first level, three classes, the ability
        // bytes 1 to 12 and the 160 bytes of both books drawn from the drivers' generator (t_spells.c:73-86).
        internal static void RandParty(GameState g, uint seed)
        {
            var r = new Template.Rand(seed);
            for (int k = 0; k < 4; k++)
            {
                var p = g.Party[k] = new Character();
                p.Status = r.Below(5) == 0 ? 0x4000 : 0;
                p.Levels[0] = r.Below(14);
                for (int c = 0; c < 3; c++) p.ClassIds[c] = r.Below(7) - 1;
                for (int j = 0; j < 12; j++)
                {
                    int b = 1 + j, v = r.Below(20);
                    if (b / 2 >= Character.Abilities) continue;      // byte 12: the exceptional strength's rolled score, which nothing here reads
                    if (b % 2 == 0) p.BaseAbility[b / 2] = v;
                    else p.Ability[b / 2] = v;
                }
                for (int j = 0; j < 160; j++)
                {
                    byte cell;
                    if (r.Below(4) == 0) cell = 0xff;
                    else if (r.Below(3) != 0) { int hi = r.Below(4); cell = (byte)(r.Below(4) | hi << 4); }
                    else cell = (byte)r.Next();
                    if (j < 80) p.MageSpells[j] = cell;
                    else p.PriestSpells[j - 80] = cell;
                }
            }
        }

        static IEnumerable<byte> Books(Character c) => c.MageSpells.Concat(c.PriestSpells);

        static string Hex(byte[] b) => string.Concat(b.Select(x => x.ToString("x2")));

        /// <summary>slots.mode*.tbl*: both modes over the three tables, rows 0 to 19, first class -1 to 4, six random parties each (seed 0 with intelligence and wisdom 0).</summary>
        [TestCase(0, 0, 0xbae0fc30u, "0807060705040303")]
        [TestCase(0, 1, 0x30bcd9feu, "0c0b0a0a07050200")]
        [TestCase(0, 2, 0x35ac7cb4u, "0605040500000000")]
        [TestCase(1, 0, 0x3ab38e56u, "0505050500000000")]
        [TestCase(1, 1, 0xf8c3e969u, "0909090800000000")]
        [TestCase(1, 2, 0xcc444c7au, "0303030300000000")]
        public void SlotsForLevel(int mode, int tb, uint crc, string last)
        {
            var g = State();
            var t = g.Spells;
            var tables = new[] { t.MageSlots, t.ClericSlots, t.PaladinSlots };
            uint c = 0;
            for (int c0 = -1; c0 <= 4; c0++)
                for (uint seed = 0; seed < 6; seed++)
                    for (int row = 0; row < 20; row++)
                    {
                        RandParty(g, (uint)(100 + seed + 6 * c0));
                        g.Party[1].ClassIds[0] = c0;
                        if (seed == 0) { g.Party[1].Ability[3] = 0; g.Party[1].Ability[4] = 0; }
                        for (int k = 0; k < 8; k++) g.SpellSlots[k] = 0x99;
                        SpellBooks.SlotsForLevel(g, mode, 1, row, tables[tb]);
                        c = Template.Crc(c, g.SpellSlots);
                    }
            Assert.That((c, Hex(g.SpellSlots)), Is.EqualTo((crc, last)), $"slots.mode{mode}.tbl{tb}");
        }

        /// <summary>clampm.s0 to s5: the mage fit for members 0 to 3 at levels 1 to 20, first class paladin when (level + member) % 3 is 0, else level % 5.</summary>
        [TestCase(0u, 0xdb52ac28u)]
        [TestCase(1u, 0xa2623891u)]
        [TestCase(2u, 0x6deaaa9cu)]
        [TestCase(3u, 0x67bdc731u)]
        [TestCase(4u, 0x559cb83au)]
        [TestCase(5u, 0x4adaa7e3u)]
        public void FitMageSlots(uint seed, uint crc) => Assert.That(FitCrc(State(), 0, seed, SpellBooks.FitMageSlots), Is.EqualTo(crc), $"clampm.s{seed}");

        /// <summary>
        /// clampp.s0 to s5: the priest fit as the template ran it, with the original's loop over the mage spells per level
        /// (B042): the state's priest counts set to the mage ones. Everything else of the fit (the paladin's and the
        /// cleric's rows, the cells [0][7] and [0][8], the cut) is the port's.
        /// </summary>
        [TestCase(0u, 0x83577b0fu)]
        [TestCase(1u, 0xef8b1236u)]
        [TestCase(2u, 0xcfe3e2bbu)]
        [TestCase(3u, 0xf086ed87u)]
        [TestCase(4u, 0xb7a65aacu)]
        [TestCase(5u, 0xf98122cbu)]
        public void FitPriestSlotsAsTheOriginalRanIt(uint seed, uint crc)
        {
            var t = StrahdSpells.Tables;
            var original = new SpellTables
            {
                MageSlots = t.MageSlots, ClericSlots = t.ClericSlots, PaladinSlots = t.PaladinSlots, MageMaxLevelByInt = t.MageMaxLevelByInt,
                MageMaxSpellsByInt = t.MageMaxSpellsByInt, PriestBonusByWis = t.PriestBonusByWis,
                MageSpellsPerLevel = t.MageSpellsPerLevel, PriestSpellsPerLevel = t.MageSpellsPerLevel,
            };
            Assert.That(FitCrc(State(original), 1, seed, SpellBooks.FitPriestSlots), Is.EqualTo(crc), $"clampp.s{seed}");
        }

        static uint FitCrc(GameState g, int n, uint seed, Action<GameState, int, int> fit)
        {
            uint c = 0;
            for (int i = 0; i < 4; i++)
                for (int row = 1; row <= 20; row++)
                {
                    RandParty(g, (uint)(300 + seed + 6 * n));
                    g.Party[i].ClassIds[0] = (row + i) % 3 == 0 ? 1 : row % 5;
                    fit(g, i, row);
                    c = Template.Crc(c, g.SpellSlots);
                    c = Template.Crc(c, Books(g.Party[i]));
                }
            return c;
        }

        /// <summary>
        /// B042 (fixed): a cleric fitted to level 9 (level 5 prayers: 1 slot) with Flame Strike and Raise Dead (level 5,
        /// cells 2 and 3) memorised once each keeps only the first; the original's loop over the mage counts (2 at level 5)
        /// left both.
        /// </summary>
        [Test]
        public void B042PriestFitCutsEveryPrayerOfTheLevel()
        {
            var g = State();
            var c = g.Party[0];
            c.ClassIds[0] = ItemRules.ClassCleric;
            c.ClassIds[1] = c.ClassIds[2] = -1;
            c.Ability[4] = 12;
            int five = SpellBooks.At(c, 4, 0);
            c.PriestSpells[five] = c.PriestSpells[five + 1] = SpellBooks.Cell(0, 0);
            c.PriestSpells[five + 2] = c.PriestSpells[five + 3] = SpellBooks.Cell(1, 1);
            SpellBooks.FitPriestSlots(g, 0, 9);
            Assert.That(g.SpellSlots[4], Is.EqualTo(1), "level 5 slots of cleric level 9");
            Assert.That((c.PriestSpells[five + 2], c.PriestSpells[five + 3]), Is.EqualTo((SpellBooks.Cell(1, 1), SpellBooks.Cell(0, 0))), "B042");
        }

        /// <summary>resetp.s* (InitCleric) and resetc.s* (InitPaladin): members 0 and 3 at levels 1 to 20, three random books each.</summary>
        [TestCase(0, 0u, 0xbeb9ed85u)]
        [TestCase(0, 1u, 0x1b073004u)]
        [TestCase(0, 2u, 0x4aa801ecu)]
        [TestCase(1, 0u, 0xff2d9dafu)]
        [TestCase(1, 1u, 0x2001aec2u)]
        [TestCase(1, 2u, 0x03b50a3cu)]
        public void InitBooks(int n, uint seed, uint crc)
        {
            var g = State();
            uint c = 0;
            for (int i = 0; i < 4; i += 3)
                for (int lv = 1; lv <= 20; lv++)
                {
                    RandParty(g, (uint)(900 + seed + 3 * n));
                    if (n == 0) SpellBooks.InitCleric(g, i, lv);
                    else SpellBooks.InitPaladin(g, i, lv);
                    c = Template.Crc(c, Books(g.Party[i]));
                }
            Assert.That(c, Is.EqualTo(crc), $"{(n == 0 ? "resetp" : "resetc")}.s{seed}");
        }

        /// <summary>resetp.shown*, resetc.shown*: an all-zero and an all-0xff book opened at cleric level 1 and 10 and paladin level 2 and 4; the first two cells of each level.</summary>
        [TestCase(0, "0000 ffff ffff ffff ffff ffff 0000 0000", "ffff ffff ffff ffff ffff ffff 0000 0000")]
        [TestCase(1, "0000 ffff ffff ffff ffff ffff ffff ffff", "ffff ffff ffff ffff ffff ffff ffff ffff")]
        [TestCase(2, "0000 0000 0000 0000 0000 ffff 0000 0000", "ffff ffff ffff ffff ffff ffff 0000 0000")]
        [TestCase(3, "0000 0000 0000 0000 0000 ffff ffff ffff", "ffff ffff ffff ffff ffff ffff ffff ffff")]
        public void InitBooksShown(int n, string cleric, string paladin)
        {
            Assert.That(Shown(n, (g, m, lv) => SpellBooks.InitCleric(g, m, lv), n < 2 ? 1 : 10), Is.EqualTo(cleric), $"resetp.shown{n}");
            Assert.That(Shown(n, (g, m, lv) => SpellBooks.InitPaladin(g, m, lv), n < 2 ? 2 : 4), Is.EqualTo(paladin), $"resetc.shown{n}");
        }

        static string Shown(int n, Action<GameState, int, int> init, int level)
        {
            var g = State();
            var c = g.Party[1];
            byte fill = (n & 1) != 0 ? (byte)0xff : (byte)0;
            for (int i = 0; i < 80; i++) c.MageSpells[i] = c.PriestSpells[i] = fill;
            for (int k = 0; k < 3; k++) { c.ClassIds[k] = (sbyte)fill; c.Levels[k] = (short)(fill * 0x101); }
            init(g, 1, level);
            return string.Join(" ", Enumerable.Range(0, 8).Select(k => $"{c.PriestSpells[k * 10]:x2}{c.PriestSpells[k * 10 + 1]:x2}"));
        }

        /// <summary>caster.mode0, caster.mode1: every state word of the template, every class triple of -1 to 5, five first levels.</summary>
        [TestCase(0, 0xac690715u, 1486)]
        [TestCase(1, 0x78391186u, 1270)]
        public void CasterSlot(int mode, uint crc, int casters)
        {
            int[] fl = { 0, 0x80, 0x40, 0x200, 0x1000, 0x2000, 0x4000, 0x8000, 0xf240 };
            int[] cv = { -1, 0, 1, 2, 3, 4, 5 };
            int[] lv0 = { 0, 8, 9, 10, 300 };
            var g = State();
            uint c = 0;
            int count = 0;
            foreach (int f in fl)
                foreach (int a in cv) foreach (int b in cv) foreach (int d in cv)
                            foreach (int lv in lv0)
                            {
                                var p = g.Party[2] = new Character();
                                p.Status = f;
                                p.ClassIds[0] = a; p.ClassIds[1] = b; p.ClassIds[2] = d;
                                p.Levels[0] = lv;
                                int r = SpellBooks.CasterSlot(g, mode, 2);
                                c = Template.CrcLong(c, r);
                                if (r >= 0) count++;
                            }
            Assert.That((c, count), Is.EqualTo((crc, casters)), $"caster.mode{mode}");
        }

        /// <summary>
        /// The scribe rule (member_scribe_check): a scroll of a level whose known spells reach the intelligence's limit
        /// exactly is not understood (the original compares with ==, so a book past the limit takes a new spell); a known
        /// spell is known; else new. Intelligence 17 allows 14 (the bytes behind revenloft-re's cut of the table).
        /// </summary>
        [Test]
        public void ScribeCheck()
        {
            var g = State();
            var c = g.Party[0];
            c.ClassIds[0] = ItemRules.ClassMage;
            c.Ability[3] = 9;      // limit 6
            int lvl3 = SpellBooks.At(c, 2, 0);
            for (int k = 0; k < 6; k++) c.MageSpells[lvl3 + k] = SpellBooks.Cell(0, 0);
            Assert.That((SpellBooks.ScribeCheck(g, 0, 180 + 7, out int level, out int index), level, index), Is.EqualTo((SpellBooks.ScribeNotUnderstood, 2, 7)), "6 known of 6");
            c.MageSpells[lvl3 + 6] = SpellBooks.Cell(0, 0);
            Assert.That(SpellBooks.ScribeCheck(g, 0, 180 + 7, out _, out _), Is.EqualTo(SpellBooks.ScribeNew), "7 known of 6: == lets it through");
            Assert.That(SpellBooks.ScribeCheck(g, 0, 180 + 6, out _, out _), Is.EqualTo(SpellBooks.ScribeKnown), "cell 6 known");
            c.Ability[3] = 17;
            Assert.That(g.Spells.MageMaxSpellsByInt[17], Is.EqualTo(14), "intelligence 17");
            Assert.That((SpellBooks.ScribeCheck(g, 0, 167, out level, out index), level, index), Is.EqualTo((SpellBooks.ScribeNew, 0, 0)), "the first mage scroll");
            SpellBooks.LearnSpell(g, 0, level, index);
            Assert.That(c.MageSpells[0], Is.EqualTo(0), "learned: 0 memorised, 0 left");
        }

        /// <summary>A cleric companion of level 4 joins: its priest book opens for levels 1 and 2 (cleric row 4: 3, 2 slots), the turning cell 1 / 1, level 3 stays unknown (party_load_npc_template).</summary>
        [Test]
        public void AJoiningClericGetsItsBook()
        {
            var g = Items.ItemWorld.New(Items.ItemWorld.Types());
            g.Spells = StrahdSpells.Tables;
            g.Combat = StrahdCombat.Tables;
            var t = Items.ItemWorld.Member(ItemRules.ClassCleric);
            t.Levels[0] = 4;
            g.NpcTemplates = new[] { t };
            g.Dialogue.Script = new ushort[] { 5, 0 };
            g.Dialogue.Pc = 1;
            Assert.That(Companions.LoadTemplate(g, 2), Is.True);
            var c = g.Party[2];
            Assert.That(c.PriestSpells.Take(7).Concat(c.PriestSpells.Skip(10).Take(6)).All(b => b == 0), Is.True, "levels 1 and 2 known, 0 / 0");
            Assert.That((c.PriestSpells[SpellBooks.TurnUndeadCell], c.PriestSpells[20]), Is.EqualTo(((byte)0x11, (byte)0xff)), "turning 1 / 1, level 3 unknown");
        }

        /// <summary>
        /// A cleric of level 3 (prayer levels 1 and 2) gains level 4 by experience: its book opens prayer level 2's cells
        /// already open and keeps level 3 closed (party_award_xp); drained back to 3 with level 2 prayers memorised beyond
        /// the slots, the fit cuts them (advance_drain_level).
        /// </summary>
        [Test]
        public void AGainedLevelOpensAndALostLevelFitsTheBook()
        {
            var g = Items.ItemWorld.New(Items.ItemWorld.Types());
            g.Spells = StrahdSpells.Tables;
            g.Combat = StrahdCombat.Tables;
            var c = g.Party[0] = Items.ItemWorld.Member(ItemRules.ClassCleric);
            c.Levels[0] = 1;
            c.Experience[0] = 0;
            int lvl2 = SpellBooks.At(c, 1, 0);
            Assert.That(c.PriestSpells[lvl2], Is.EqualTo(0xff), "level 2 prayers unknown before");
            CombatRules.AwardXp(g, 4 * 1000000);
            Assert.That(c.Levels[0], Is.GreaterThan(3), "the cleric rose");
            Assert.That(c.PriestSpells[lvl2], Is.EqualTo(0), "party_award_xp: the new prayer level opened");

            for (int k = 0; k < 6; k++) c.PriestSpells[lvl2 + k] = SpellBooks.Cell(3, 3);
            c.Levels[0] = 3;
            c.ClassIds[1] = c.ClassIds[2] = -1;
            Advancement.DrainLevel(g, 0);
            Assert.That(c.Levels[0], Is.EqualTo(2), "drained");
            Assert.That(Enumerable.Range(0, 6).Sum(k => SpellBooks.Memorised(c.PriestSpells[lvl2 + k])), Is.EqualTo(g.SpellSlots[1]), "advance_drain_level: the book cut to the level 2 slots");
        }

        /// <summary>DF-E27 (fixed): a fighter takes the spell slot ring off; the original fitted a mage book with the level before the levels, which C# cannot read; nothing changes.</summary>
        [Test]
        public void DfE27ARingOffAFighterFitsNothing()
        {
            var g = Items.ItemWorld.New(Items.ItemWorld.Types());
            g.Spells = StrahdSpells.Tables;
            var before = Books(g.Party[0]).ToArray();
            Assert.DoesNotThrow(() => PartyInventory.EquipmentChanged(g, 0, 1), "DF-E27");
            Assert.That(Books(g.Party[0]), Is.EqualTo(before));
        }

        // A mage of level 5 (level 3 slots: 1) with two level 3 spells memorised once each, as the ring's doubled slots allow.
        static GameState RingWorld(int[] classes, int status, out Character c)
        {
            var g = Items.ItemWorld.New(Items.ItemWorld.Types());
            g.Spells = StrahdSpells.Tables;
            c = g.Party[0] = Items.ItemWorld.Member(classes);
            c.Status = status;
            int three = SpellBooks.At(c, 2, 0);
            c.MageSpells[three] = c.MageSpells[three + 1] = SpellBooks.Cell(1, 1);
            return g;
        }

        static int LevelThree(Character c) => SpellBooks.Memorised(c.MageSpells[SpellBooks.At(c, 2, 0)]) + SpellBooks.Memorised(c.MageSpells[SpellBooks.At(c, 2, 1)]);

        /// <summary>DF-E28 (fixed, Thomas 18.12.2026): a mage in the first class slot takes the ring off and keeps only the level 3 spells its slots allow; the original kept both.</summary>
        [Test]
        public void DfE28APureMageLosesTheRingsSpells()
        {
            var g = RingWorld(new[] { ItemRules.ClassMage }, 0, out var c);
            PartyInventory.EquipmentChanged(g, 0, 1);
            Assert.That(LevelThree(c), Is.EqualTo(1), "DF-E28");
        }

        /// <summary>DF-E27 (Thomas 18.12.2026): a paralysed fighter / mage is fitted to its mage level like a living one.</summary>
        [Test]
        public void DfE27AParalysedMageIsFittedLikeALivingOne()
        {
            var g = RingWorld(new[] { ItemRules.ClassFighter, ItemRules.ClassMage }, CombatRules.StatusParalysed, out var c);
            PartyInventory.EquipmentChanged(g, 0, 1);
            Assert.That(LevelThree(c), Is.EqualTo(1), "DF-E27");
        }

        /// <summary>
        /// DF-E29 (fixed, Thomas 18.12.2026): a fighter / cleric whose fighter class rises to level 6 while the cleric stays
        /// at 3 keeps level 3 prayers closed (cleric row 3: 2, 1, 0 slots); the original opened them with the fighter's level.
        /// </summary>
        [Test]
        public void DfE29TheBookOpensByTheClericsLevel()
        {
            var g = Items.ItemWorld.New(Items.ItemWorld.Types());
            g.Spells = StrahdSpells.Tables;
            g.Combat = StrahdCombat.Tables;
            var c = g.Party[0] = Items.ItemWorld.Member(ItemRules.ClassFighter, ItemRules.ClassCleric);
            var table = g.Items.XpTable;
            uint At(int cls, int level) { for (uint t = 0; ; t++) { int l = 0; while (l < 20 && table[cls, l] <= t) l++; if (l == level) return t * 1000; } }
            c.Experience[0] = At(ItemRules.ClassFighter, 6);
            c.Experience[1] = At(ItemRules.ClassCleric, 3);
            c.Levels[0] = 5;
            c.Levels[1] = 3;
            CombatRules.AwardXp(g, 4);
            Assert.That((c.Levels[0], c.Levels[1]), Is.EqualTo((6, 3)), "the fighter rose, the cleric did not");
            Assert.That(c.PriestSpells[SpellBooks.At(c, 2, 0)], Is.EqualTo(0xff), "DF-E29: level 3 prayers stay closed");
        }

        /// <summary>
        /// Smoke: the quick start's books read through the game's layout. Its values are the game's data, so they are
        /// compared with the local goldens: the known cells per member and book, the cells memorised, the spell panel
        /// fields and the Stoneskin counters, and the slots of each caster's level.
        /// </summary>
        [Test]
        public void TheQuickStartsBooks()
        {
            var s = SaveGame.Open(GameData.RequireSave(StrahdsPossession.Profile.Key), StrahdsPossession.Profile.Saves);
            var g = State();
            var actual = new Dictionary<string, string>();
            for (int m = 0; m < 2; m++)
            {
                var c = g.Party[m] = s.Party[m];
                actual[$"m{m}.mage.known"] = c.MageSpells.Count(b => SpellBooks.Memorised(b) != SpellBooks.NotKnown).ToString();
                actual[$"m{m}.priest.known"] = c.PriestSpells.Count(b => SpellBooks.Memorised(b) != SpellBooks.NotKnown).ToString();
                actual[$"m{m}.books"] = Hex(c.MageSpells) + Hex(c.PriestSpells);
                actual[$"m{m}.panel"] = $"{c.SpellLevelShown},{c.SpellFirstShown},{c.StoneskinCount}";
                for (int kind = 0; kind < 2; kind++)
                {
                    int slot = SpellBooks.CasterSlot(g, kind, m);
                    if (slot < 0) continue;
                    if (kind == SpellBooks.Mage) SpellBooks.SlotsForLevel(g, kind, m, c.Levels[slot] - 1, g.Spells.MageSlots);
                    else SpellBooks.SlotsForLevel(g, kind, m, c.Levels[slot] - 1, g.Spells.ClericSlots);
                    actual[$"m{m}.slots{kind}"] = Hex(g.SpellSlots);
                }
            }
            Assert.That(actual.ContainsKey("m0.slots1") && actual.ContainsKey("m1.slots0"), Is.True, "the quick start has a mage and a priest");
            GameData.MatchGoldens("spells.quickstart", actual);
        }
    }
}
