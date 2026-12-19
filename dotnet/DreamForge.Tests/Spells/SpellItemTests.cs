// SPDX-License-Identifier: GPL-3.0-only
// The spells from items in Strahd's item use (Games/Strahd/StrahdItemUse.cs): the scrolls (spell_cast_from_scroll,
// revenloft-re src/game/items/use.c:677) and their table with the fix DF-E23, and keoghtom's ointment (use.c:1003-1013),
// checked by their effects. The wands, the staff and the fan of rays pick their target through the rules of SpellRules
// (SpellRulePathTests).
using System.Collections.Generic;
using DreamForge.Games;
using DreamForge.Simulation;
using DreamForge.Tests.Items;
using NUnit.Framework;
using static DreamForge.Tests.World.TestWorld;

namespace DreamForge.Tests.Spells
{
    public class SpellItemTests
    {
        const int Hand0 = PartyInventory.SlotHand0;

        /// <summary>The spell world with the scrolls' item records and a cast that returns <paramref name="result"/> and writes down what it was asked.</summary>
        static GameState World(List<(int spell, int member)> casts, int result = SpellCast.Cast)
        {
            var g = SpellCastTests.World();
            var defs = new List<ItemWorld.Def>();
            foreach (int scroll in StrahdItemUse.ScrollSpells.Keys) defs.Add(new ItemWorld.Def(scroll, ItemClass.Scroll));
            g.ItemTypes = ItemWorld.Types(defs.ToArray());
            g.CastSpell = (state, spell, member, r) => Casting(casts, spell, member, r, result);
            return g;
        }

        static IEnumerable<Request> Casting(List<(int, int)> casts, int spell, int member, Out<int> r, int result)
        {
            casts.Add((spell, member));
            r.Value = result;
            yield break;
        }

        static void Use(GameState g, int member, int hand) => Run(StrahdItemUse.Use(g, member, hand, -1, new Out<int>()));

        /// <summary>
        /// DF-E23: the priest's scroll of Hold Person (0xd3) casts the priest's Hold Person (0x5c), whose branch takes the
        /// cleric level; the original cast the mage's (0x19), as the mage's scroll (0xb9) does.
        /// </summary>
        [Test]
        public void DfE23ThePriestScrollOfHoldPersonCastsThePrayer()
        {
            var casts = new List<(int, int)>();
            var g = World(casts);
            g.Party[2].Items[Hand0 + 1] = 0xd3;
            g.Party[1].Items[Hand0] = 0xb9;
            Use(g, 2, 1);
            Use(g, 1, 0);
            Assert.That(casts, Is.EqualTo(new[] { (0x5c, 2), (0x19, 1) }));
            Assert.That(StrahdSpells.Tables.Branches[0x5c].Duration.Class, Is.EqualTo(ItemRules.ClassCleric), "the prayer's hold runs by the cleric level");
        }

        /// <summary>
        /// spell_cast_from_scroll: a cast or a failed cast uses the scroll up (its line in the message line); an aborted cast
        /// puts it back into the hand with its identified flag. (The flag of the emptied hand is not cleared: the original's
        /// party_set_slot_identified leaves an empty slot alone, inventory.c:157.)
        /// </summary>
        [Test]
        public void AScrollIsUsedUpUnlessTheCastIsAborted()
        {
            foreach (var (result, message, kept) in new[]
            {
                (SpellCast.Cast, "HeroA CASTS ", false), (SpellCast.Failed, "THE INCANTATION FAILS", false),
                (SpellCast.Aborted, "THE SPELL IS ABORTED", true), (SpellCast.CastNotUsed, "HeroA CASTS ", false),   // B085: -2 as a cast
            })
            {
                var g = World(new List<(int, int)>(), result);
                var c = g.Party[0];
                c.Items[Hand0] = 0xac;
                c.Identified = 1 << Hand0;
                Use(g, 0, 0);
                Assert.That((g.MessageText, c.Items[Hand0]), Is.EqualTo((message, kept ? 0xac : -1)), $"result {result}");
                if (kept) Assert.That(PartyInventory.SlotIdentified(g, 0, Hand0), Is.EqualTo(1), "its identified flag back");
            }
        }

        /// <summary>
        /// keoghtom's ointment (B083 fixed before): a hurt member is healed by the potion's cure (1d4 + 8, never past the
        /// maximum) and the ointment is used up; a healthy member keeps it.
        /// </summary>
        [Test]
        public void TheOintmentHealsAHurtMemberAndStaysWithAHealthyOne()
        {
            var g = SpellCastTests.World();
            var c = g.Party[3];
            c.Items[Hand0] = 0x42;
            c.HitPoints = 1;
            c.MaxHitPoints = 30;
            Use(g, 3, 0);
            Assert.That((c.HitPoints, c.Items[Hand0], g.MessageText), Is.EqualTo((c.HitPoints, -1, "HeroD feels better.")));
            Assert.That(c.HitPoints, Is.InRange(10, 13), "1d4 + 8");
            c.Items[Hand0] = 0x42;
            c.HitPoints = 30;
            Use(g, 3, 0);
            Assert.That((c.Items[Hand0], g.MessageText), Is.EqualTo((0x42, "HeroD does not need keoghtom's ointment")));
        }
    }
}
