// SPDX-License-Identifier: GPL-3.0-only
// The potions whose effect lasts a while (revenloft-re src/game/items/itemrule.c, item_potion_drink). Two games share
// their numbers.
using DreamForge.Core;

namespace DreamForge.Simulation
{
    public static class TimedPotions
    {
        /// <summary>The potions of fire resistance, giant strength and speed in the first two games (<see cref="ItemTables.FireResistancePotion"/>).</summary>
        public const int FireResistance = 0x3D, GiantStrength = 0x3E, Speed = 0x40;
        const int FireResistEffect = 0x80000, SpeedEffect = 0x1000000, TicksPerTenHours = 0x2A30;

        /// <summary>
        /// Member <paramref name="member"/> drinks <paramref name="item"/>: fire resistance, giant strength (strength up by
        /// at most 20 points, the change saved to be taken back; a second potion adds to it) or speed, each for 1d4+4 times ten hours. The dice are
        /// rolled before the clock is read, as in the original.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/items/itemrule.c", "item_potion_drink")]
        [OriginalBug("DF-E52", "the fork's find (review N8): a second potion of giant strength while the first works saves the strength it adds, 0 at the top, " +
                               "in place of the first's boost, so the strength gained stays for good when the effect ends",
                     "the second potion keeps the first's boost and adds what it adds; the effect ends with the strength from before (Thomas, 18.12.2026: fix)",
                     "src/game/items/itemrule.c:71")]
        public static void Drink(GameState g, int member, int item)
        {
            var c = g.Party[member];
            var t = g.Items;
            switch (item == t.FireResistancePotion ? FireResistance : item == t.GiantStrengthPotion ? GiantStrength : item == t.SpeedPotion ? Speed : -1)
            {
                case FireResistance:
                    c.Effects |= FireResistEffect;
                    c.EffectTimer[19] = Dice.Roll(g.Random, 1, 4, 0, 4) * TicksPerTenHours + g.Clock.GameClock;
                    break;
                case GiantStrength:
                {
                    int added = PartyInventory.AddStrength(g, member, 0x14);
                    // DF-E52: a second potion while the first works keeps the first's boost and adds what it adds (0 at the top)
                    c.GiantStrengthSaved = (c.Effects & PartyInventory.EffectGiantStrength) != 0 ? c.GiantStrengthSaved + added : added;
                    c.Effects |= PartyInventory.EffectGiantStrength;
                    c.EffectTimer[23] = Dice.Roll(g.Random, 1, 4, 0, 4) * TicksPerTenHours + g.Clock.GameClock;
                    break;
                }
                case Speed:
                    c.Effects |= SpeedEffect;
                    c.EffectTimer[24] = Dice.Roll(g.Random, 1, 4, 0, 4) * TicksPerTenHours + g.Clock.GameClock;
                    break;
            }
        }
    }
}
