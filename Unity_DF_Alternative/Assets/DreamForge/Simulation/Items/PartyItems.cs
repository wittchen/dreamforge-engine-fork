// SPDX-License-Identifier: GPL-3.0-only
using DreamForge.Formats;

using DreamForge.Core;

namespace DreamForge.Simulation
{
    /// <summary>Where an item is: a character's backpack slot (0-11), or an entry of the shared inventory.</summary>
    public readonly struct ItemPlace
    {
        public const int Shared = -1;
        /// <summary>Party slot 0-3, or <see cref="Shared"/>.</summary>
        public readonly int Character;
        /// <summary>Backpack slot 0-11; for the shared inventory, the index in its list (-1 = append).</summary>
        public readonly int Slot;

        public ItemPlace(int character, int slot) { Character = character; Slot = slot; }
        public static ItemPlace InShared(int index) => new ItemPlace(Shared, index);
        public bool IsShared => Character == Shared;
        public override string ToString() => IsShared ? $"shared #{Slot}" : $"character {Character} backpack {Slot}";
    }

    /// <summary>
    /// Moves items between party members' backpacks and the shared inventory (the one E fills). Moves keep the
    /// item: nothing is created or lost. Only backpack slots take part; equipping is not done here.
    /// NOT FROM DATA: the game's own rules (weight, containers, who may carry what) aren't known yet, so any
    /// item may go into any empty backpack slot.
    /// </summary>
    public static class PartyItems
    {
        [NotOriginal(NotOriginalKind.Placeholder, "the game's own carrying rules are not known yet")]
        public static bool Move(SaveGame save, Inventory shared, ItemPlace from, ItemPlace to, out string error)
        {
            error = null;
            if (save == null || shared == null) { error = "no party or no shared inventory"; return false; }
            if (!Valid(save, shared, from, true, out error) || !Valid(save, shared, to, false, out error)) return false;
            if (from.IsShared && to.IsShared) { error = "the item is in the shared inventory already"; return false; }
            if (!from.IsShared && !to.IsShared && from.Character == to.Character && from.Slot == to.Slot) { error = "same slot"; return false; }

            int item = from.IsShared ? shared.Items[from.Slot] : save.Party[from.Character].Items[from.Slot];
            if (to.IsShared)
            {
                save.Party[from.Character].Items[from.Slot] = -1;
                shared.Add(item);
                return true;
            }
            int slot = to.Slot >= 0 ? to.Slot : FirstFree(save.Party[to.Character]);
            if (slot < 0) { error = $"{save.Party[to.Character].Name}'s backpack is full"; return false; }
            if (from.IsShared) shared.RemoveAt(from.Slot);
            else save.Party[from.Character].Items[from.Slot] = -1;
            save.Party[to.Character].Items[slot] = item;
            return true;
        }

        public static int FirstFree(Character c)
        {
            for (int s = 0; s < Character.BackpackSlots; s++) if (c.Items[s] < 0) return s;
            return -1;
        }

        /// <summary>Items in all party backpacks and the shared inventory (a move never changes it).</summary>
        public static int Count(SaveGame save, Inventory shared)
        {
            int n = shared?.Items.Count ?? 0;
            if (save != null)
                foreach (var c in save.Party)
                    if (!c.IsEmpty)
                        for (int s = 0; s < Character.BackpackSlots; s++) if (c.Items[s] >= 0) n++;
            return n;
        }

        /// <summary>Whether pack slot <paramref name="slot"/> of member <paramref name="member"/> exists: one race's pack lacks the first four (<see cref="ItemTables.ShortPackRace"/>).</summary>
        [PortedFrom("menzo-code2", "0x00035e50, 0x00024624")]
        public static bool HasPackSlot(GameState g, int member, int slot) =>
            slot > 3 || g.Items.ShortPackRace == -1 || g.Party[member].Race != g.Items.ShortPackRace;

        /// <summary>
        /// The item on the pointer and the one in slot <paramref name="slot"/> (pack or worn) of member
        /// <paramref name="member"/> change places with their identified flags; either may be none. Nothing happens when a
        /// slot rule forbids it (<paramref name="refusal"/> says why, null when there is nothing to say).
        /// </summary>
        [NotOriginal(NotOriginalKind.Placeholder, "for the engine's own character sheet, until the game's inventory screen is built; the slot rules are EquipRules'")]
        public static bool SwapWithPointer(GameState g, int member, int slot, bool enforceClassRules, out string refusal)
        {
            refusal = null;
            var who = member >= 0 && member < GameState.PartySize ? g.Party[member] : null;
            if (who == null || (who.Status & ItemRules.StatusGone) != 0 || slot < 0 || slot >= who.Items.Length) return false;
            int held = g.HeldItem, old = who.Items[slot];
            if (held == -1 && old == -1) return false;
            if (EquipRules.IsHand(slot) && HandUse.StaysInHand(g, old)) return false;
            if (held != -1)
            {
                if (!HasPackSlot(g, member, slot)) return false;
                refusal = EquipRules.Refusal(who, g.ItemTypes?[held], slot, enforceClassRules);
                if (refusal != null) return false;
            }
            int heldIdentified = g.HeldFlag, heldBonus = g.HeldBonus;
            g.SetHeldItem(old, old == -1 ? 0 : PartyInventory.SlotIdentified(g, member, slot));
            g.HeldBonus = who.SlotBonus[slot];
            PartyInventory.SetSlotIdentified(g, member, slot, 0);
            PartyInventory.Put(g, member, slot, held, heldIdentified, heldBonus);
            if (EquipRules.IsHand(slot)) who.HandReady[slot - EquipRules.RightHand] = 0;
            return true;
        }

        static bool Valid(SaveGame save, Inventory shared, ItemPlace p, bool source, out string error)
        {
            error = null;
            if (p.IsShared)
            {
                if (source && (p.Slot < 0 || p.Slot >= shared.Items.Count)) error = $"no shared item #{p.Slot}";
                if (!source && p.Slot != -1) error = "items go to the end of the shared inventory";
                return error == null;
            }
            if (p.Character < 0 || p.Character >= save.Party.Length || save.Party[p.Character].IsEmpty) { error = $"no character in slot {p.Character}"; return false; }
            if (p.Slot < (source ? 0 : -1) || p.Slot >= Character.BackpackSlots) { error = $"no backpack slot {p.Slot}"; return false; }
            var items = save.Party[p.Character].Items;
            if (source && items[p.Slot] < 0) error = "that slot is empty";
            if (!source && p.Slot >= 0 && items[p.Slot] >= 0) error = "that slot is taken";
            return error == null;
        }
    }
}
