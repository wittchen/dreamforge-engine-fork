// SPDX-License-Identifier: GPL-3.0-only
// A new party's set-up (Simulation/Items/NewParty, revenloft-re src/game/party/newparty.c party_init_new and
// party_clear_start_spells), after revenloft-re's tests/expected/code2/ldr1.txt "init_new sample 1": member 0 paladin,
// mage and cleric, member 1 cleric; its log calls thac0 and the books of both, and its changed byte ranges show members
// 0 and 1 cleared to the record's end, members 2 and 3 only in their status, books, extra hit points, armour pool,
// identified marks and hands' times. The template prints checksums over its stubs' random fill; the effects are compared.
using System.Linq;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;
using NUnit.Framework;

namespace DreamForge.Tests.Items
{
    public class NewPartyTests
    {
        // A member with classes `classes` at level 3 each, every run-time field and book cell set, so what is cleared shows.
        static Character Member(params int[] classes)
        {
            var c = new Character { Name = "M", Status = 0x4000, BaseArmourClass = 4, Thac0 = 99, Caster = 0x70, TempHitPoints = 7, ArmourAbsorb = 6,
                                    Identified = 0x1F, Effects = 5, StrengthBoost = 3 };
            for (int k = 0; k < Character.Classes; k++)
            {
                c.ClassIds[k] = k < classes.Length ? classes[k] : -1;
                c.Levels[k] = k < classes.Length ? 3 : 0;
            }
            for (int i = 0; i < Character.Abilities; i++) c.Ability[i] = c.BaseAbility[i] = 12;
            for (int i = 0; i < c.Items.Length; i++) c.Items[i] = 0x10 + i;
            c.HandReady[0] = c.HandReady[1] = c.HandReady[2] = 9;
            for (int i = 0; i < c.MageSpells.Length; i++) c.MageSpells[i] = c.PriestSpells[i] = 0x11;
            return c;
        }

        [Test]
        public void TheNewPartyIsSetUpAsTheOriginalSetsIt()
        {
            var g = new GameState { Spells = StrahdSpells.Tables, Combat = StrahdCombat.Tables };
            g.SetItemTables(StrahdItems.Tables);
            g.Party[0] = Member(ItemRules.ClassPaladin, ItemRules.ClassMage, ItemRules.ClassCleric);
            g.Party[1] = Member(ItemRules.ClassCleric);
            g.Party[2] = Member(ItemRules.ClassFighter);
            g.Party[3] = Member(ItemRules.ClassMage);
            NewParty.Init(g, StrahdTitle.MageStartSpells);

            Assert.That(g.Party.Select(c => c.Status), Is.EqualTo(new[] { 0, 0, 0x8000, 0x8000 }), "members 0 and 1 present, 2 and 3 empty");
            var m0 = g.Party[0];
            Assert.That((m0.BaseArmourClass, m0.Thac0, m0.Caster), Is.EqualTo((10, Advancement.Thac0(g, 0), 4 | 2 | 1)), "member 0: armour class 10, THAC0, paladin, mage and priest");
            Assert.That(m0.Items[0], Is.EqualTo(0xA6), "the mage's spell book item in pack slot 0");
            int[] known = StrahdTitle.MageStartSpells.SelectMany((row, level) => row.Where(s => s != -1).Select(s => level * m0.SpellsPerLevel + s)).ToArray();
            Assert.That(known.Length, Is.EqualTo(13), "13 starting spells");
            Assert.That(Enumerable.Range(0, m0.MageSpells.Length).Select(i => m0.MageSpells[i]),
                        Is.EqualTo(Enumerable.Range(0, m0.MageSpells.Length).Select(i => known.Contains(i) ? (byte)0 : (byte)0xFF)), "the mage book: the starting spells known, the rest unknown");
            Assert.That(m0.PriestSpells.Count(b => b != 0xFF), Is.GreaterThan(0), "the paladin's and the cleric's book opened");
            Assert.That((m0.Effects, m0.StrengthBoost, m0.TempHitPoints, m0.HandReady.Sum()), Is.EqualTo((0, 0, 0, 0)), "member 0's run-time part cleared");

            var m1 = g.Party[1];
            Assert.That((m1.Caster, m1.Items[0], m1.MageSpells.All(b => b == 0xFF)), Is.EqualTo((1, 0x10, true)), "member 1: a priest, no mage item, no mage book");
            Assert.That((m1.Effects, m1.StrengthBoost), Is.EqualTo((0, 0)), "member 1's run-time part cleared");

            foreach (var m in new[] { g.Party[2], g.Party[3] })
            {
                Assert.That((m.TempHitPoints, m.ArmourAbsorb, m.Identified, m.HandReady.Sum()), Is.EqualTo((0, 0, 0, 0)), "an empty member's extra hit points, armour pool, marks and hands' times cleared");
                Assert.That(m.MageSpells.Concat(m.PriestSpells).All(b => b == 0xFF), Is.True, "and its books emptied");
                Assert.That((m.Effects, m.StrengthBoost, m.BaseArmourClass, m.Thac0, m.Caster, m.Items[0]), Is.EqualTo((5, 3, 4, 99, 0x70, 0x10)), "the rest of an empty member stays");
            }
        }
    }
}
