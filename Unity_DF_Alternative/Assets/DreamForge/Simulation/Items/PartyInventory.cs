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
        /// <summary>Ability indexes (include/codes.h ABIL_*).</summary>
        public const int Strength = 0, Dexterity = 1;
        /// <summary>The highest strength an item or a spell gives.</summary>
        public const int MaxStrength = 0x14;
        /// <summary>Races (include/chars.h RACE_*) the paper doll draws small.</summary>
        public const int RaceHalfling = 2, RaceGnome = 3, RaceDwarf = 4;

        static ItemType Type(GameState g, int item) => g.ItemTypes?[item];

        /// <summary>Whether the item in slot <paramref name="slot"/> of member <paramref name="member"/> is identified (0 or 1).</summary>
        [PortedFrom("revenloft-re", "src/game/ui/inventory.c", "party_slot_identified")]
        public static int SlotIdentified(GameState g, int member, int slot) => (g.Party[member].Identified & 1 << slot) >> slot & 1;

        /// <summary>Sets (1) or clears (0) the identified bit of slot <paramref name="slot"/>; nothing for an empty slot.</summary>
        [PortedFrom("revenloft-re", "src/game/ui/inventory.c", "party_set_slot_identified")]
        public static void SetSlotIdentified(GameState g, int member, int slot, int identified)
        {
            var c = g.Party[member];
            if (c.Items[slot] == -1) return;
            c.Identified &= ~(1 << slot);
            c.Identified |= identified << slot;
        }

        /// <summary>Puts <paramref name="item"/> with its identified flag into slot <paramref name="slot"/> of member <paramref name="member"/>.</summary>
        [PortedFrom("revenloft-re", "src/game/items/invrules.c", "member_slot_store")]
        public static void SlotStore(GameState g, int member, int slot, int item, int identified)
        {
            g.Party[member].Items[slot] = item;
            SetSlotIdentified(g, member, slot, identified);
        }

        /// <summary>An item of the container class; false for -1 (no item).</summary>
        [OriginalBug("B061", "with an empty hand the paper doll's container test after a swap read the item table at -1 and the glove effects got -1 as the new item",
                     "-1 is no item: no container, no glove (for the doll click, InventoryScreen)", "src/game/ui/inventory.c:1174")]
        public static bool IsContainer(GameState g, int item) => item != -1 && Type(g, item)?.Kind == ItemClass.Container;

        /// <summary>Does member <paramref name="member"/> wear armour (class 4) in the body slot? A cloak does not count.</summary>
        [PortedFrom("revenloft-re", "src/game/ui/inventory.c", "party_wears_body_armour")]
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
        /// The armour class of member <paramref name="member"/> (lower is better): the record's base, the body slot, the
        /// bracers (without body armour: capped at 5, plus their own enchantment, DF-E1), the head slot, the dexterity adjustment,
        /// each hand that can be used now, +1 / +3 for the heavy and severe encumbrance bands, the armor spell capping at 6
        /// without body armour, -2 for dragon scales, -1 for the ring of protection.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/ui/inventory.c", "party_armour_class")]
        [OriginalBug("DF-E1", "the bracers added the enchantment of the body slot, not their own (the original's comment says theirs): without armour " +
                              "only a cloak can be there, and an enchanted cloak counted its enchantment twice (found in this fork's analysis, not in revenloft-re's list)",
                     "the bracers add their own enchantment (Thomas, 15.12.2026: fix)", "src/game/ui/inventory.c:109-112")]
        public static int ArmourClass(GameState g, int member)
        {
            var c = g.Party[member];
            int ac = c.BaseArmourClass;
            ac += ArmourValue(g, c.Items[SlotBody]);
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
            if (g.Items.ProtectionRing != -1 && GameClock.WearsRing(c, g.Items.ProtectionRing)) ac--;
            return ac;
        }

        /// <summary>Medium (true) or small (halfling, gnome, dwarf): which paper doll and click boxes the member gets.</summary>
        [PortedFrom("revenloft-re", "src/game/ui/inventory.c", "party_race_is_medium")]
        public static bool RaceIsMedium(GameState g, int member)
        {
            int race = g.Party[member].Race;
            return race != RaceDwarf && race != RaceGnome && race != RaceHalfling;
        }

        /// <summary>Does the party hold <paramref name="item"/>: in the hand or in a slot of a member who is not gone, also inside containers?</summary>
        [PortedFrom("revenloft-re", "src/game/ui/inventory.c", "party_has_item")]
        public static bool HasItem(GameState g, int item)
        {
            if (g.HeldItem != -1 && Containers.Holds(g, g.HeldItem, item)) return true;
            for (int m = 0; m < GameState.PartySize; m++)
            {
                var c = g.Party[m];
                if (c == null || (c.Status & ItemRules.StatusGone) != 0) continue;
                for (int k = 0; k < Slots; k++)
                    if (c.Items[k] != -1 && Containers.Holds(g, c.Items[k], item)) return true;
            }
            return false;
        }

        /// <summary>
        /// Takes <paramref name="item"/> away from the party: the hand is emptied, or it is taken out of the held container;
        /// else from the members who are not gone, where every slot holding it is emptied, and the first container holding
        /// it ends the search.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/ui/inventory.c", "party_remove_item")]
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
                        // As in the original: no return here, so every slot holding the item is emptied; the identified bit stays,
                        // because party_set_slot_identified skips the slot just emptied.
                        c.Items[k] = -1;
                        SetSlotIdentified(g, m, k, 0);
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
        public static int CurrentMaxCarry(GameState g, int member) => g.Items.EncumbranceLimits[CurrentRow(g, member), 4];

        static int CurrentRow(GameState g, int member)
        {
            var c = g.Party[member];
            int strength = c.Ability[Strength];
            return Bounded(g, strength == 18 ? Row(strength, c.ExceptionalStrength) : strength - 2);
        }

        /// <summary>The encumbrance band 0 .. 4 (none, light, moderate, heavy, severe) of member <paramref name="member"/>, from the current strength.</summary>
        [PortedFrom("revenloft-re", "src/game/ui/inventory.c", "party_encumbrance_level")]
        [OriginalBug("B162", "the row of the encumbrance table had no bound: a strength above 23 read past the table",
                     "the row stays within the table (strengths 2 .. 23)", "src/game/ui/inventory.c:473-475")]
        public static int EncumbranceLevel(GameState g, int member)
        {
            int row = CurrentRow(g, member);
            int weight = CarriedWeight(g, member);
            for (int band = 0; band < 5; band++)
                if (weight <= g.Items.EncumbranceLimits[row, band]) return band;
            return 4;
        }

        /// <summary>
        /// Adds <paramref name="amount"/> to the current strength (at most 20) and returns the change made; with the
        /// strength gloves worn the change goes to the saved strength.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/ui/inventory.c", "member_add_strength")]
        [OriginalBugKept("B1104", "Items stage, 15.12.2026: kept as the original until Thomas decides (not in the stage's plan); the current strength is an " +
                                  "unsigned byte, so a strength drained below 0 becomes 255",
                         "src/game/ui/inventory.c:1093-1094")]
        public static int AddStrength(GameState g, int member, int amount)
        {
            var c = g.Party[member];
            if (c.Items[SlotGloves] == g.Items.StrengthGloves && c.Items[SlotGloves] != -1)
            {
                if (c.ItemStrengthSaved[0] + amount > MaxStrength) amount = MaxStrength - c.ItemStrengthSaved[0];
                c.ItemStrengthSaved[0] += amount;
                return amount;
            }
            if (c.Ability[Strength] + amount > MaxStrength) amount = MaxStrength - c.Ability[Strength];
            c.Ability[Strength] = (c.Ability[Strength] + amount) & 0xFF;   // B1104: an unsigned byte, as stored
            return amount;
        }

        /// <summary>The strength without the strength gloves: the saved value while they are worn, else the current.</summary>
        [PortedFrom("revenloft-re", "src/game/ui/inventory.c", "member_base_strength")]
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
        public static void EquipmentChanged(GameState g, int member, int hadRing)
        {
            var c = g.Party[member];
            int mageSlot = Array.IndexOf(c.ClassIds, ItemRules.ClassMage);      // DF-E27, DF-E28: any mage, any class slot, able to act or not
            if (!GameClock.WearsRing(c, g.Items.SpellSlotRing) && hadRing == 1 && mageSlot >= 0)
                SpellBooks.FitMageSlots(g, member, c.Levels[mageSlot]);
            int item = g.Items.HandEffectItem;
            if (item != -1 && (c.Items[SlotHand0] == item || c.Items[SlotHand1] == item)) c.Effects |= g.Items.HandItemEffect;
            else c.Effects &= ~g.Items.HandItemEffect;
        }

        // floor_item_drop(0x80, item, identified, party_x, party_y, 1, 0): the item lands 1.5 cells ahead, 10 degrees left, or at the party.
        [NotOriginal(NotOriginalKind.Placeholder, "floor_item_drop checks the seed puzzle for the marker item; these callers are no sequences, so an item " +
                                                  "the party cannot hold is dropped without the check (FloorItems.DropChecked does it)")]
        static void DropAtParty(GameState g, int item, int identified)
        {
            if (g.Here != null) FloorItems.Drop(g, FloorItems.PartyDropColumn, item, identified, g.PartyX, g.PartyY, true, false);
        }

        /// <summary>
        /// The party gets <paramref name="item"/> (the script's give): onto the cursor when it is empty, else into the first
        /// free pack slot of a member who is not gone, else it is dropped at the party.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/script/dialogue.c", "party_give_item")]
        public static void Give(GameState g, int item)
        {
            if (g.HeldItem == -1) { g.SetHeldItem(item, 0); return; }
            for (int m = 0; m < GameState.PartySize; m++)
            {
                var c = g.Party[m];
                if (c == null || (c.Status & ItemRules.StatusGone) != 0) continue;
                for (int k = 0; k < PackSlots; k++)
                {
                    if (c.Items[k] != -1) continue;
                    c.Items[k] = item;
                    SetSlotIdentified(g, m, k, 0);
                    return;
                }
            }
            DropAtParty(g, item, 0);
        }

        /// <summary>Member <paramref name="member"/> drops every item at the party, all but <paramref name="kept"/>.</summary>
        [PortedFrom("revenloft-re", "src/game/script/dialogue.c", "party_drop_pack")]
        public static void DropPack(GameState g, int member, int kept)
        {
            var c = g.Party[member];
            for (int k = 0; k < Slots; k++)
                if (c.Items[k] != -1 && c.Items[k] != kept) DropAtParty(g, c.Items[k], SlotIdentified(g, member, k));
        }

        /// <summary>
        /// Puts <paramref name="item"/> into member <paramref name="member"/>'s main hand, else the off hand, else the first
        /// free pack slot, with its identified flag; when nothing is free it is dropped at the party.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/ui/spellpanel.c", "member_give_item")]
        public static void MemberGive(GameState g, int item, int identified, int member)
        {
            var c = g.Party[member];
            int slot = -1;
            if (c.Items[SlotHand0] == -1) slot = SlotHand0;
            else if (c.Items[SlotHand1] == -1) slot = SlotHand1;
            else for (int k = 0; k < PackSlots; k++) if (c.Items[k] == -1) { slot = k; break; }
            if (slot != -1)
            {
                c.Items[slot] = item;
                SetSlotIdentified(g, member, slot, identified);
            }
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
        public static void SwapMembers(GameState g, int a, int b)
        {
            (g.Party[a], g.Party[b]) = (g.Party[b], g.Party[a]);
            for (int k = 0; k < g.MissileCount && k < g.Missiles.Count; k++) SwapOwner(g.Missiles[k], a, b);
            if (g.Here != null) foreach (var f in g.Here.FloorItems) SwapOwner(f, a, b);
        }
    }
}
