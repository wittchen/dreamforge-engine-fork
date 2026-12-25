// SPDX-License-Identifier: GPL-3.0-only
// What the party members carry (revenloft-re src/game/ui/inventory.c: the slots and their identified bits, armour
// class, weight and encumbrance, strength and the gloves, searching and taking items; src/game/items/invrules.c:
// member_slot_store, member_equipment_changed; src/game/script/dialogue.c: party_give_item, party_drop_pack,
// party_has_all_item_pieces; src/game/ui/spellpanel.c: member_give_item; src/game/party/order.c: party_members_swap).
// The game's own item numbers (given only once, kept when dropping, the pieces) stay with the game.
using System;
using DreamForge.Core;
using DreamForge.Formats;

namespace DreamForge.Simulation
{
    public static class PartyInventory
    {
        /// <summary>Inventory slots (include/chars.h SLOT_*): 0 .. 11 the pack, then the worn ones.</summary>
        public const int SlotRing0 = 12, SlotRing1 = 13, SlotHand0 = 14, SlotHand1 = 15, SlotBody = 16, SlotHead = 17,
                         SlotAmulet = 18, SlotKey = 19, SlotGloves = 20, PackSlots = 12, Slots = 21;
        /// <summary>Effect bits (include/chars.h EFFECT_*): the armor spell, dragon scales, the giant strength potion.</summary>
        public const int EffectArmour = 1, EffectDragonScales = 0x80, EffectGiantStrength = 0x800000;
        /// <summary>Bits of the second effect word (<see cref="Character.Effects2"/>): the one that takes 3 off the armour class, and the bark skin (<see cref="Character.BarkSkin"/>).</summary>
        public const int Effect2Warded = 0x80, Effect2BarkSkin = 0x400;
        /// <summary>Ability indexes (include/codes.h ABIL_*).</summary>
        public const int Strength = 0, Dexterity = 1;
        /// <summary>The highest strength an item or a spell gives.</summary>
        public const int MaxStrength = 0x14;
        /// <summary>Races (include/chars.h RACE_*) the paper doll draws small.</summary>
        public const int RaceHalfling = 2, RaceGnome = 3, RaceDwarf = 4;

        static ItemType Type(GameState g, int item) => g.ItemTypes?[item];

        /// <summary>Whether the item in slot <paramref name="slot"/> of member <paramref name="member"/> is identified (0 or 1).</summary>
        [PortedFrom("revenloft-re", "src/game/ui/inventory.c", "party_slot_identified")]
        [PortedFrom("menzo-code2", "0x00021338")]
        public static int SlotIdentified(GameState g, int member, int slot) => (g.Party[member].Identified & 1 << slot) >> slot & 1;

        /// <summary>Sets (1) or clears (0) the identified bit of slot <paramref name="slot"/>; nothing for an empty slot.</summary>
        [PortedFrom("revenloft-re", "src/game/ui/inventory.c", "party_set_slot_identified")]
        [PortedFrom("menzo-code2", "0x0002135c")]
        public static void SetSlotIdentified(GameState g, int member, int slot, int identified)
        {
            var c = g.Party[member];
            if (c.Items[slot] == -1) return;
            c.Identified &= ~(1 << slot);
            c.Identified |= identified << slot;
        }

        /// <summary>Puts <paramref name="item"/> with its identified flag and its bonus (M) into slot <paramref name="slot"/> of member <paramref name="member"/>.</summary>
        [PortedFrom("revenloft-re", "src/game/items/invrules.c", "member_slot_store")]
        public static void SlotStore(GameState g, int member, int slot, int item, int identified, int bonus = 0)
        {
            g.Party[member].Items[slot] = item;
            g.Party[member].SlotBonus[slot] = bonus;
            SetSlotIdentified(g, member, slot, identified);
        }

        /// <summary>
        /// <see cref="SlotStore"/>, then the game hears of the change (<see cref="IStoryHooks.SlotChanged"/>): the way for
        /// everything that puts an item into a slot or takes it out (-1) outside the inventory screen.
        /// </summary>
        [PortedFrom("menzo-code2", "0x00024918")]
        public static void Put(GameState g, int member, int slot, int item, int identified, int bonus = 0)
        {
            int old = g.Party[member].Items[slot];
            SlotStore(g, member, slot, item, identified, bonus);
            if (old != item) g.Story?.SlotChanged(member, slot, old, item);
        }

        /// <summary>An item of the container class; false for -1 (no item).</summary>
        [OriginalBug("B061", "with an empty hand the paper doll's container test after a swap read the item table at -1 and the glove effects got -1 as the new item",
                     "-1 is no item: no container, no glove (for the doll click, InventoryScreen)", "src/game/ui/inventory.c:1174")]
        public static bool IsContainer(GameState g, int item) => item != -1 && Type(g, item)?.Kind == ItemClass.Container;

        /// <summary>Does member <paramref name="member"/> wear armour (class 4) in the body slot? A cloak does not count.</summary>
        [PortedFrom("revenloft-re", "src/game/ui/inventory.c", "party_wears_body_armour")]
        [PortedFrom("menzo-code2", "0x00038dd0")]
        public static bool WearsBodyArmour(GameState g, int member)
        {
            int body = g.Party[member].Items[SlotBody];
            return body != -1 && Type(g, body).Kind == ItemClass.Armour;
        }

        /// <summary>Hit points as the health bars show them: hit points plus the temporary and the extra absorbing points.</summary>
        [PortedFrom("revenloft-re", "src/game/ui/inventory.c", "party_effective_hp")]
        public static int EffectiveHitPoints(GameState g, int member)
        {
            var c = g.Party[member];
            return c.HitPoints + c.AbsorbExtra + c.TempHitPoints;
        }

        /// <summary>The armour class bonus of an item's enchantment: minus the enchantment for shields to cloaks, else 0.</summary>
        [PortedFrom("revenloft-re", "src/game/ui/inventory.c", "item_armour_enchant_bonus")]
        [PortedFrom("menzo-code2", "0x000210b4")]
        public static int ArmourEnchantBonus(GameState g, int item)
        {
            if (item == -1) return 0;
            var t = Type(g, item);
            return t.Kind >= ItemClass.Shield && t.Kind <= ItemClass.Cloak ? -t.Enchantment : 0;
        }

        /// <summary>The armour class of one worn item: its value (+0x34) plus the enchantment bonus; 0 for no item.</summary>
        [PortedFrom("revenloft-re", "src/game/ui/inventory.c", "item_armour_ac_value")]
        public static int ArmourValue(GameState g, int item) => item == -1 ? 0 : Type(g, item).AcBonus + ArmourEnchantBonus(g, item);

        /// <summary>
        /// The armour class of member <paramref name="member"/> (lower is better): the record's base, the body slot (the bark
        /// skin when that is better), the bracers (without body armour: capped at 5, plus their own enchantment, DF-E1), the head slot, the dexterity adjustment,
        /// each hand that can be used now, +1 / +3 for the heavy and severe encumbrance bands, the armor spell capping at 6
        /// without body armour, -2 for dragon scales, -3 for the second word's warding, -1 for the ring of protection.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/ui/inventory.c", "party_armour_class")]
        [PortedFrom("menzo-code2", "0x00021124")]
        [OriginalBug("DF-E1", "the bracers added the enchantment of the body slot, not their own (the original's comment says theirs): without armour " +
                              "only a cloak can be there, and an enchanted cloak counted its enchantment twice (found in this fork's analysis, not in revenloft-re's list)",
                     "the bracers add their own enchantment (Thomas, 15.12.2026: fix)", "src/game/ui/inventory.c:109-112")]
        public static int ArmourClass(GameState g, int member)
        {
            var c = g.Party[member];
            int ac = c.BaseArmourClass;
            int body = ArmourValue(g, c.Items[SlotBody]);
            if ((c.Effects2 & Effect2BarkSkin) != 0) body = Math.Min(body, -c.BarkSkin);
            ac += body;
            if (c.Items[SlotGloves] == g.Items.Bracers && c.Items[SlotGloves] != -1 && !WearsBodyArmour(g, member))
            {
                if (ac > 5) ac = 5;
                ac += ArmourEnchantBonus(g, c.Items[SlotGloves]);   // DF-E1: the original added the body slot's
            }
            ac += ArmourValue(g, c.Items[SlotHead]);
            ac += g.Items.DexAdjust[c.Ability[Dexterity] - 1];
            if (c.Items[SlotHand0] != -1 && HandRules.Usable(g, member, 0)) ac += ArmourValue(g, c.Items[SlotHand0]);
            if (c.Items[SlotHand1] != -1 && HandRules.Usable(g, member, 1)) ac += ArmourValue(g, c.Items[SlotHand1]);
            int band = EncumbranceLevel(g, member);
            if (band == 3) ac++;
            if (band == 4) ac += 3;
            if ((c.Effects & EffectArmour) != 0 && ac > 6 && !WearsBodyArmour(g, member)) ac = 6;
            if ((c.Effects & EffectDragonScales) != 0) ac -= 2;
            if ((c.Effects2 & Effect2Warded) != 0) ac -= g.Items.WardedArmour;
            if (g.Items.ProtectionRing != -1 && GameClock.WearsRing(c, g.Items.ProtectionRing)) ac--;
            return ac - RankedRing(g, c);
        }

        // The best ring of protection a member wears; none works beside enchanted body armour, a cloak doesn't matter.
        [PortedFrom("prophet-code2", "0x00024c54")]
        static int RankedRing(GameState g, Character c)
        {
            var body = Type(g, c.Items[SlotBody]);
            if (body != null && body.Enchantment != 0 && body.Kind != ItemClass.Cloak) return 0;
            foreach (var (ring, bonus) in g.Items.RankedRings)
                if (GameClock.WearsRing(c, ring)) return bonus;
            return 0;
        }

        /// <summary>
        /// Whether the party sees invisible figures and also through walls that are illusions: by a spell, by an item one of them (or
        /// the pointer) has, or by what a member able to act wears on the head.
        /// </summary>
        [PortedFrom("prophet-code2", "0x000444fc")]
        public static bool SeesHidden(GameState g)
        {
            if (g.SeeIllusions != 0) return true;
            var t = g.Items;
            return t.SeeHiddenItem != -1 && HasItem(g, t.SeeHiddenItem) || t.SeeHiddenHelm != -1 && WearsHelm(g, t.SeeHiddenHelm);
        }

        /// <summary>Whether the party sees invisible figures: with all that shows what is hidden, or by a spell that shows nothing else (<see cref="CombatTables.SeesInvisibleEffect"/>).</summary>
        [PortedFrom("prophet-code2", "0x00057a00")]
        public static bool SeesInvisible(GameState g) =>
            SeesHidden(g) || g.Combat.SeesInvisibleEffect >= 0 && MemberEffects.Works(g, g.Combat.SeesInvisibleEffect);

        /// <summary>Whether a member able to act wears <paramref name="helm"/>.</summary>
        [PortedFrom("prophet-code2", "0x000445d0")]
        public static bool WearsHelm(GameState g, int helm)
        {
            foreach (var c in g.Party)
                if (c != null && c.Status < HandUse.StatusNoAction && c.Items[SlotHead] == helm) return true;
            return false;
        }

        /// <summary>Medium (true) or small (halfling, gnome, dwarf): which paper doll and click boxes the member gets.</summary>
        [PortedFrom("revenloft-re", "src/game/ui/inventory.c", "party_race_is_medium")]
        [PortedFrom("menzo-code2", "0x00021448")]
        [PortedFrom("prophet-code2", "0x00025018")]
        public static bool RaceIsMedium(GameState g, int member)
        {
            const int age = 0x18;
            var r = Array.IndexOf(g.Items.SmallRaces, Ageless) < 0 ? null : g.Party[member].Record;
            return Array.IndexOf(g.Items.SmallRaces, g.Party[member].Race) < 0 && !(r != null && r[age] == 0xff && r[age + 1] == 0xff);
        }

        /// <summary>Among <see cref="ItemTables.SmallRaces"/>: whoever has an age of -1 is small, whatever the race (P: one companion).</summary>
        public const int Ageless = -1;

        /// <summary>
        /// Does the party hold <paramref name="item"/>: on the cursor or in a slot of a member who is not gone, also inside
        /// containers? With <paramref name="member"/> only that member is asked besides the cursor (-1: all four).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/ui/inventory.c", "party_has_item")]
        [PortedFrom("menzo-code2", "0x000215c0")]
        public static bool HasItem(GameState g, int item, int member = -1)
        {
            if (g.HeldItem != -1 && Containers.Holds(g, g.HeldItem, item)) return true;
            for (int m = 0; m < GameState.PartySize; m++)
            {
                var c = g.Party[m];
                if (member != -1 && m != member || c == null || (c.Status & ItemRules.StatusGone) != 0) continue;
                for (int k = 0; k < Slots; k++)
                    if (c.Items[k] != -1 && Containers.Holds(g, c.Items[k], item)) return true;
            }
            return false;
        }

        /// <summary>
        /// Takes <paramref name="item"/> away from the party: the hand is emptied, or it is taken out of the held container;
        /// else from the members who are not gone, where every slot holding it is emptied (with
        /// <see cref="ItemTables.RemovesFirstOnly"/> only the first), and the first container holding it ends the search.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/ui/inventory.c", "party_remove_item")]
        [PortedFrom("menzo-code2", "0x00021694")]
        public static void RemoveItem(GameState g, int item)
        {
            if (g.HeldItem != -1)
            {
                if (g.HeldItem == item) { g.SetHeldItem(-1, 0); return; }
                if (Containers.Remove(g, g.HeldItem, item)) return;
            }
            for (int m = 0; m < GameState.PartySize; m++)
            {
                var c = g.Party[m];
                if (c == null || (c.Status & ItemRules.StatusGone) != 0) continue;
                for (int k = 0; k < Slots; k++)
                {
                    if (c.Items[k] == -1) continue;
                    if (c.Items[k] == item)
                    {
                        // As in S's original: no return here, so every slot holding the item is emptied; the identified bit stays,
                        // because party_set_slot_identified skips the slot just emptied.
                        Put(g, m, k, -1, 0);
                        if (k == SlotHand1 && g.OpenContainers[m].Item == item) g.OpenContainers[m] = OpenContainer.Closed;     // P 0x000252e8; S and M left the window of a hand now empty open
                        if (g.Items.RemovesFirstOnly) return;
                    }
                    else if (Containers.Remove(g, c.Items[k], item)) return;
                }
            }
        }

        /// <summary>How often the party holds <paramref name="item"/>: the held item counts once if it holds it, each slot of a member who is not gone with every copy in it.</summary>
        [PortedFrom("revenloft-re", "src/game/script/dialogue.c", "party_has_all_item_pieces")]
        public static int CountItem(GameState g, int item)
        {
            int n = 0;
            if (g.HeldItem != -1 && Containers.Holds(g, g.HeldItem, item)) n++;
            for (int m = 0; m < GameState.PartySize; m++)
            {
                var c = g.Party[m];
                if (c == null || (c.Status & ItemRules.StatusGone) != 0) continue;
                for (int k = 0; k < Slots; k++)
                    if (c.Items[k] != -1) n += Containers.Count(g, c.Items[k], item);
            }
            return n;
        }

        /// <summary>The weight member <paramref name="member"/> carries, in pounds: half the sum of the 21 slots' half pounds, containers with their contents.</summary>
        [PortedFrom("revenloft-re", "src/game/ui/inventory.c", "party_carried_weight")]
        [PortedFrom("menzo-code2", "0x00021f5c")]
        public static int CarriedWeight(GameState g, int member)
        {
            int sum = 0;
            foreach (int item in g.Party[member].Items)
            {
                if (item == -1) continue;
                var t = Type(g, item);
                sum += t.Weight;
                if (t.Kind == ItemClass.Container) sum += Containers.Weight(g, t.Sub);
            }
            return sum / 2;
        }

        // The row of the encumbrance table for a strength and its percentile: one to five rows up for an exceptional
        // strength (1-50, 51-75, 76-90, 91-99, 100), less 2.
        static int Row(int strength, int percentile)
        {
            if (percentile >= 1 && percentile <= 0x32) strength += 1;
            if (percentile >= 0x33 && percentile <= 0x4B) strength += 2;
            if (percentile >= 0x4C && percentile <= 0x5A) strength += 3;
            if (percentile >= 0x5B && percentile <= 0x63) strength += 4;
            if (percentile == 100) strength += 5;
            return strength - 2;
        }

        // B162: the row stays within the table.
        static int Bounded(GameState g, int row) => System.Math.Max(0, System.Math.Min(row, g.Items.EncumbranceLimits.GetLength(0) - 1));

        /// <summary>
        /// The heaviest load (pounds) member <paramref name="member"/> carries without being slowed, as the original's
        /// heaviest load line in the inventory shows it: from the rolled strength and percentile, while the band uses the current ones (B064:
        /// the display takes <see cref="CurrentMaxCarry"/>).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/ui/inventory.c", "party_max_carry")]
        [PortedFrom("menzo-code2", "0x00021fb8")]
        [OriginalBug("B162", "the row of the encumbrance table had no bound: a strength above 23 read past the table",
                     "the row stays within the table (strengths 2 .. 23)", "src/game/ui/inventory.c:454")]
        public static int MaxCarry(GameState g, int member)
        {
            var c = g.Party[member];
            return g.Items.EncumbranceLimits[Bounded(g, Row(c.BaseAbility[Strength], c.BaseExceptionalStrength)), 4];
        }

        /// <summary>
        /// The heaviest load as the encumbrance band reads it: from the current strength (refined by the percentile only
        /// at 18). What the inventory's heaviest load line shows (B064).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/ui/inventory.c", "party_encumbrance_level")]
        [OriginalBug("B064", "the inventory's heaviest load line read the rolled strength and percentile while the encumbrance band reads the current ones, so strength spells, potions and gloves changed the band but not the line",
                     "the limit of the band's own row (Thomas, 15.12.2026: fix; the inventory screen shows it)", "src/game/ui/inventory.c:445-455")]
        [PortedFrom("prophet-code2", "0x00025c60")]
        public static int CurrentMaxCarry(GameState g, int member) => g.Items.EncumbranceLimits[CurrentRow(g, member), 4] * (CarriesDouble(g, member) ? 2 : 1);

        static bool CarriesDouble(GameState g, int member) => Array.IndexOf(g.Items.DoubleLoadRaces, g.Party[member].Race) >= 0;

        [OriginalBug("DF-E620", "the rows of the exceptional strengths are those of 19 to 23 as well, so a member whom a spell, a potion or an item raised from 18/51 or more to 19 could carry less",
                     "above 18 the row of 18/00, in all three games (Thomas, 23.12.2026)", "src/game/ui/inventory.c:473-475")]
        static int CurrentRow(GameState g, int member)
        {
            var c = g.Party[member];
            int strength = c.Ability[Strength];
            return Bounded(g, strength > 18 ? Row(18, 100) : strength == 18 ? Row(strength, c.ExceptionalStrength) : strength - 2);
        }

        /// <summary>The pounds the encumbrance band counts for member <paramref name="member"/>: what it carries, half of it for <see cref="ItemTables.HalfWeightRace"/>.</summary>
        [PortedFrom("menzo-code2", "0x0002201c")]
        public static int CountedWeight(GameState g, int member)
        {
            int weight = CarriedWeight(g, member);
            return g.Items.HalfWeightRace != -1 && g.Party[member].Race == g.Items.HalfWeightRace ? weight / 2 : weight;
        }

        /// <summary>The encumbrance band 0 .. 4 (none, light, moderate, heavy, severe) of member <paramref name="member"/>, from the current strength.</summary>
        [PortedFrom("revenloft-re", "src/game/ui/inventory.c", "party_encumbrance_level")]
        [PortedFrom("menzo-code2", "0x0002201c")]
        [OriginalBug("B162", "the row of the encumbrance table had no bound: a strength above 23 read past the table",
                     "the row stays within the table (strengths 2 .. 23)", "src/game/ui/inventory.c:473-475")]
        public static int EncumbranceLevel(GameState g, int member)
        {
            int row = CurrentRow(g, member);
            int weight = CountedWeight(g, member);
            if (CarriesDouble(g, member)) weight /= 2;     // prophet-code2 0x00025cf0
            for (int band = 0; band < 5; band++)
                if (weight <= g.Items.EncumbranceLimits[row, band]) return band;
            return 4;
        }

        /// <summary>
        /// Adds <paramref name="amount"/> to the current strength (0 to 20) and returns the change made; with the
        /// strength gloves worn the change goes to the saved strength.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/ui/inventory.c", "member_add_strength")]
        [PortedFrom("menzo-code2", "0x000246bc")]
        [PortedFrom("prophet-code2", "0x00028aa0")]
        [OriginalBug("B1104", "the current strength is an unsigned byte, so a strength drained below 0 became 255 (Stone Prophet stops at 0, but not under the strength gloves)",
                     "Thomas, 22.12.2026, for all three games: it stops at 0", "src/game/ui/inventory.c:1093-1094")]
        public static int AddStrength(GameState g, int member, int amount)
        {
            var c = g.Party[member];
            if (c.Items[SlotGloves] == g.Items.StrengthGloves && c.Items[SlotGloves] != -1)
            {
                amount = Math.Max(0, Math.Min(c.ItemStrengthSaved[0] + amount, MaxStrength)) - c.ItemStrengthSaved[0];
                c.ItemStrengthSaved[0] += amount;
                return amount;
            }
            amount = Math.Max(0, Math.Min(c.Ability[Strength] + amount, MaxStrength)) - c.Ability[Strength];
            c.Ability[Strength] += amount;
            return amount;
        }

        /// <summary>The strength without the strength gloves: the saved value while they are worn, else the current.</summary>
        [PortedFrom("revenloft-re", "src/game/ui/inventory.c", "member_base_strength")]
        [PortedFrom("menzo-code2", "0x00024728")]
        public static int BaseStrength(GameState g, int member)
        {
            var c = g.Party[member];
            return c.Items[SlotGloves] == g.Items.StrengthGloves && c.Items[SlotGloves] != -1 ? c.ItemStrengthSaved[0] : c.Ability[Strength];
        }

        /// <summary>
        /// A change in the glove slot: taking off the strength gloves restores the saved strength, putting them on saves it
        /// and sets 20; the dexterity gloves give +1 dexterity while worn.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/ui/inventory.c", "party_glove_item_effects")]
        [PortedFrom("menzo-code2", "0x00024750")]
        public static void GloveItemEffects(GameState g, int member, int oldItem, int newItem)
        {
            var c = g.Party[member];
            int strengthGloves = g.Items.StrengthGloves, dexterityGloves = g.Items.DexterityGloves;
            if (oldItem == strengthGloves && oldItem != -1) c.Ability[Strength] = c.ItemStrengthSaved[0] & 0xFF;   // unsigned bytes, as stored
            if (newItem == strengthGloves && newItem != -1)
            {
                int strength = c.Ability[Strength];
                c.Ability[Strength] = MaxStrength;
                c.ItemStrengthSaved[0] = strength;
            }
            if (oldItem == dexterityGloves && oldItem != -1) c.Ability[Dexterity] = (c.Ability[Dexterity] - 1) & 0xFF;
            if (newItem == dexterityGloves && newItem != -1) c.Ability[Dexterity] = (c.Ability[Dexterity] + 1) & 0xFF;
        }

        /// <summary>
        /// After a change of member <paramref name="member"/>'s equipment: taking off the spell slot ring (worn before,
        /// <paramref name="hadRing"/> 1) fits a mage's book to the slots of its mage level (<see cref="SpellBooks.FitMageSlots"/>),
        /// whichever class slot the mage class is in and whether the mage can act or not; then the game's hand item in either
        /// hand sets its effect bit (cleared otherwise).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/items/invrules.c", "member_equipment_changed")]
        [OriginalBug("DF-E27", "found in the fork's port, not in revenloft-re's list: the mage slot is tested as a truth value, so a member for whom it is -1 was fitted with the field before " +
                               "the levels (the maximum hit points) as its mage level: without a mage class its cells are unknown or 0 / 0 and nothing changed, but a mage who cannot act " +
                               "(dead, paralysed) had its book cut to the slots of a row picked by its hit points",
                     "Thomas, 18.12.2026: a mage who cannot act is fitted to its mage level like a living one; a member without a mage class is not fitted", "src/game/items/invrules.c:40-41")]
        [OriginalBug("DF-E28", "found in the fork's port, not in revenloft-re's list: the mage slot is tested as a truth value, so a mage in the first class slot (slot 0) kept the level 3 " +
                               "spells the ring's doubled slots let it memorise after taking the ring off",
                     "Thomas, 18.12.2026: fixed - every mage's book is fitted, the mage class in any class slot", "src/game/items/invrules.c:40-41")]
        [PortedFrom("prophet-code2", "0x00027ebc")]
        public static void EquipmentChanged(GameState g, int member, int hadRing)
        {
            var c = g.Party[member];
            int mageSlot = Array.IndexOf(c.ClassIds, ItemRules.ClassMage);      // DF-E27, DF-E28: any mage, any class slot, able to act or not
            if (!GameClock.WearsRing(c, g.Items.SpellSlotRing) && hadRing == 1 && mageSlot >= 0)
                SpellBooks.FitMageSlots(g, member, c.Levels[mageSlot]);
            HandEffect(g, member);
            if (c.Status < ItemRules.StatusDead) foreach (var (helm, effect) in g.Items.HeadEffects) SetEffect(c, effect, c.Items[SlotHead] == helm);
            if (g.Items.CuresDiseaseItem != -1 && (c.Status & ItemRules.StatusDiseased) != 0 && HasItem(g, g.Items.CuresDiseaseItem, member)) c.Status &= ~ItemRules.StatusDiseased;
        }

        /// <summary>The game's hand item in either hand of member <paramref name="member"/> sets its effect bit; without it the bit goes.</summary>
        [PortedFrom("prophet-code2", "0x00027ebc, 0x0003f0c4")]
        public static void HandEffect(GameState g, int member)
        {
            var c = g.Party[member];
            int item = g.Items.HandEffectItem;
            bool held = item != -1 && (c.Items[SlotHand0] == item || c.Items[SlotHand1] == item);
            if (held && g.Items.HandEffectBesideOneHanded && (Type(g, c.Items[c.Items[SlotHand0] == item ? SlotHand1 : SlotHand0])?.Grip ?? 0) >= ItemRules.TwoHanded) held = false;
            if (held) c.Effects |= g.Items.HandItemEffect;
            else c.Effects &= ~g.Items.HandItemEffect;
        }

        static void SetEffect(Character c, int effect, bool on)
        {
            int bit = 1 << (effect < Character.FirstWordEffects ? effect : effect - Character.FirstWordEffects);
            if (effect < Character.FirstWordEffects) c.Effects = on ? c.Effects | bit : c.Effects & ~bit;
            else c.Effects2 = on ? c.Effects2 | bit : c.Effects2 & ~bit;
        }

        // floor_item_drop(0x80, item, identified, party_x, party_y, 1, 0): the item lands 1.5 cells ahead, 10 degrees left, or at the party.
        [NotOriginal(NotOriginalKind.Addition, "floor_item_drop checks the seed puzzle for the marker item; these callers are no sequences, so of what the game does " +
                                               "for an item put down the part that takes no frames runs here and the rest in the main loop (FloorItems.CheckDropped)")]
        static void DropAtParty(GameState g, int item, int identified)
        {
            if (g.Here == null) return;
            FloorItems.Drop(g, g.Numbers.AheadColumn, item, identified, g.PartyX, g.PartyY, true, false);
            FloorItems.DroppedAtOnce(g, item);
        }

        /// <summary>The first free pack slot of member <paramref name="member"/> that its race has (<see cref="PartyItems.HasPackSlot"/>); -1: none.</summary>
        [OriginalBug("DF-E272", "Menzoberranzan put an item that came back from a throw into the first four pack slots of the race whose screen does not show them, where it was lost",
                     "owner, 22 December 2026: fixed - only the slots the race has, on every way into the pack", "0x00033ce0")]
        public static int FreePackSlot(GameState g, int member)
        {
            for (int k = 0; k < PackSlots; k++)
                if (g.Party[member].Items[k] == -1 && PartyItems.HasPackSlot(g, member, k)) return k;
            return -1;
        }

        /// <summary>
        /// Member <paramref name="member"/> puts the item on the cursor away: an arrow into the container in its key slot, a
        /// stone into a pouch of stones in either hand, anything else and what finds no room there into the first free pack
        /// slot. Without one a message says so and the item stays on the cursor.
        /// </summary>
        [PortedFrom("prophet-code2", "0x0003eb00")]
        [OriginalBug("DF-E356", "a stone never went into the pouch of stones: the part of the program that should do it cannot be reached",
                     "Thomas, 22.12.2026: it goes into a pouch in either hand, as with a double click on the portrait", "0x0003eb00")]
        [OriginalBug("DF-E364", "the item's own bonus was not written, so it took over whatever the slot had held before",
                     "session, 22 December 2026: the bonus goes along, as on every other way", "0x0003eb00")]
        public static void StowHeld(GameState g, int member)
        {
            var c = g.Party[member];
            int held = g.HeldItem;
            if (held == -1 || c == null || (c.Status & ItemRules.StatusGone) != 0) return;
            int container = -1;
            if (Type(g, held).Kind == ItemClass.Arrow) container = c.Items[SlotKey];
            else if (Type(g, held).Kind == ItemClass.Bullet)
                foreach (int item in new[] { c.Items[SlotHand0], c.Items[SlotHand1] })
                    if (container == -1 && IsContainer(g, item) && g.Items.Containers[Type(g, item).Sub].Kind == g.Items.KindStones) container = item;
            int type = IsContainer(g, container) ? Type(g, container).Sub : -1, free = type == -1 ? -1 : Array.IndexOf(g.Containers[type].Slots, -1);
            if (free != -1) Containers.StoreSlot(g, type, free, held, g.HeldFlag, g.HeldBonus);
            else
            {
                int slot = FreePackSlot(g, member);
                if (slot == -1)
                {
                    g.PostMessage(g.Phrase(g.Items.Texts.InventoryFull));
                    return;
                }
                Put(g, member, slot, held, g.HeldFlag, g.HeldBonus);
            }
            g.SetHeldItem(-1, 0);
        }

        /// <summary>
        /// The party gets <paramref name="item"/> (the script's give): onto the cursor when it is empty, else into the first
        /// free pack slot of a member who is not gone, else it is dropped at the party.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/script/dialogue.c", "party_give_item")]
        [PortedFrom("menzo-code2", "0x000293f4")]
        public static void Give(GameState g, int item)
        {
            if (g.HeldItem == -1) { g.SetHeldItem(item, 0); return; }
            for (int m = 0; m < GameState.PartySize; m++)
            {
                var c = g.Party[m];
                if (c == null || (c.Status & ItemRules.StatusGone) != 0) continue;
                int slot = FreePackSlot(g, m);
                if (slot == -1) continue;
                Put(g, m, slot, item, 0);
                return;
            }
            DropAtParty(g, item, 0);
        }

        /// <summary>
        /// Member <paramref name="member"/> drops every item at the party, all but <paramref name="kept"/>. A helm with
        /// powers goes to another member instead (<see cref="HandOverHelm"/>); an item that cannot be put down stays, with
        /// its story event. The slots are not emptied, only that of a helm handed over.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/script/dialogue.c", "party_drop_pack")]
        [PortedFrom("menzo-code2", "0x00028db0")]
        public static void DropPack(GameState g, int member, int kept)
        {
            var c = g.Party[member];
            for (int k = 0; k < Slots; k++)
            {
                int item = c.Items[k], identified = SlotIdentified(g, member, k);
                if (item == -1 || item == kept) continue;
                if (Array.IndexOf(g.Items.Helms, item) < 0)
                {
                    if (!FloorItems.Refuses(g, item)) DropAtParty(g, item, identified);
                }
                else
                {
                    Put(g, member, k, -1, 0);
                    HandOverHelm(g, member, item, identified);
                }
            }
        }

        /// <summary>
        /// A helm with powers that member <paramref name="giver"/> cannot keep goes on the head of the first other member
        /// who is not gone when that is free and the member may wear it, else into a pack, the same member's first; with
        /// every pack full it lies at the party, though such a helm cannot be put down by hand.
        /// </summary>
        [PortedFrom("menzo-code2", "0x00028d70")]
        [OriginalBug("DF-E273", "Menzoberranzan put the helm handed over on the head whatever was there, so the helm worn before was lost and the new one gave nothing until it was taken off, " +
                               "which then took away what had never been given",
                     "owner, 22 December 2026: fixed - a head with a helm keeps it, the one handed over goes into the pack; put on a head it gives what it gives", "0x00028d70")]
        [NotOriginal(NotOriginalKind.Addition, "session, 22 December 2026: with every pack full the helm lies at the party instead of being lost")]
        public static void HandOverHelm(GameState g, int giver, int item, int identified)
        {
            bool first = true;
            for (int m = 0; m < GameState.PartySize; m++)
            {
                var c = g.Party[m];
                if (m == giver || c == null || (c.Status & ItemRules.StatusGone) != 0) continue;
                int slot = first && c.Items[SlotHead] == -1 ? ItemRules.DollSlotForItem(g, m, item, 0) : -1;
                first = false;
                if (slot == -1) slot = FreePackSlot(g, m);
                if (slot == -1) continue;
                Put(g, m, slot, item, identified);
                return;
            }
            if (g.Here != null) FloorItems.Drop(g, g.Numbers.AheadColumn, item, identified, g.PartyX, g.PartyY, true, false);
        }

        /// <summary>
        /// Puts <paramref name="item"/> into member <paramref name="member"/>'s main hand, else the off hand, else the first
        /// free pack slot, with its identified flag; when nothing is free it is dropped at the party.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/ui/spellpanel.c", "member_give_item")]
        [PortedFrom("menzo-code2", "0x00033ce0")]
        public static void MemberGive(GameState g, int item, int identified, int member)
        {
            var c = g.Party[member];
            int slot = -1;
            if (c.Items[SlotHand0] == -1) slot = SlotHand0;
            else if (c.Items[SlotHand1] == -1) slot = SlotHand1;
            else slot = FreePackSlot(g, member);
            if (slot != -1) Put(g, member, slot, item, identified);
            else DropAtParty(g, item, identified);
        }

        // The thrower of a missile or thrown item (struct placed_object owner, bits 11 .. 13 of the state word).
        const int OwnerShift = 11, OwnerMask = 7 << OwnerShift;

        static void SwapOwner(PlacedObject o, int a, int b)
        {
            int owner = (o.StateBits & OwnerMask) >> OwnerShift;
            if (owner == a) owner = b;
            else if (owner == b) owner = a;
            else return;
            o.StateBits = o.StateBits & ~OwnerMask | owner << OwnerShift;
        }

        /// <summary>
        /// Members <paramref name="a"/> and <paramref name="b"/> change places: their records are exchanged, and so is the
        /// thrower of every missile in flight and every floor item.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/party/order.c", "party_members_swap")]
        [PortedFrom("menzo-code2", "0x00024f00")]
        public static void SwapMembers(GameState g, int a, int b)
        {
            (g.Party[a], g.Party[b]) = (g.Party[b], g.Party[a]);
            for (int k = 0; k < g.MissileCount && k < g.Missiles.Count; k++) SwapOwner(g.Missiles[k], a, b);
            if (g.Here != null) foreach (var f in g.Here.FloorItems) SwapOwner(f, a, b);
        }
    }
}
