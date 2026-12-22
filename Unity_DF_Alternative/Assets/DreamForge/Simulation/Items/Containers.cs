// SPDX-License-Identifier: GPL-3.0-only
// The containers (revenloft-re src/game/ui/inventory.c: the identified bits of a container type, item_container_holds,
// item_container_remove, item_container_weight, container_accepts_kind, container_put_item; src/game/items/invrules.c:
// container_window_accepts, container_exchange_fits, container_slot_store, container_put_slot;
// src/game/script/dialogue.c: item_count_in_container). An item of class 1 is a container; its sub names a container
// type, and the contents belong to the type (GameState.Containers): every type is in effect one container of the world.
using DreamForge.Core;
using DreamForge.Formats;

namespace DreamForge.Simulation
{
    public static class Containers
    {
        static ItemType Type(GameState g, int item) => g.ItemTypes?[item];

        static bool IsContainer(GameState g, int item) => Type(g, item) is { } t && t.Kind == ItemClass.Container && t.Sub >= 0 && t.Sub < g.Containers.Length;

        /// <summary>Whether the item in slot <paramref name="slot"/> of container type <paramref name="type"/> is identified.</summary>
        [PortedFrom("revenloft-re", "src/game/ui/inventory.c", "container_slot_identified")]
        [PortedFrom("menzo-code2", "0x00021398")]
        public static int SlotIdentified(GameState g, int type, int slot) => (g.Containers[type].Mask & 1 << slot) >> slot;

        /// <summary>Sets (1) or clears (0) the identified bit of slot <paramref name="slot"/> of container type <paramref name="type"/>.</summary>
        [PortedFrom("revenloft-re", "src/game/ui/inventory.c", "container_set_slot_identified")]
        [PortedFrom("menzo-code2", "0x000213bc")]
        public static void SetSlotIdentified(GameState g, int type, int slot, int identified)
        {
            var c = g.Containers[type];
            c.Mask = (c.Mask & ~(1 << slot) | identified << slot) & 0xFF;   // a byte, as stored
        }

        /// <summary>The bonus of the item in slot <paramref name="slot"/> of container type <paramref name="type"/> (M; 0 in the other games).</summary>
        [PortedFrom("menzo-code2", "0x000242b0")]
        public static int SlotBonus(GameState g, int type, int slot) => g.Containers[type].Bonus?[slot] ?? 0;

        /// <summary>Sets the bonus of slot <paramref name="slot"/> of container type <paramref name="type"/>, as the item in it changes.</summary>
        [PortedFrom("menzo-code2", "0x000214f8, 0x000238c0, 0x000242b0")]
        public static void SetSlotBonus(GameState g, int type, int slot, int bonus)
        {
            var c = g.Containers[type];
            if (c.Bonus == null && bonus != 0) c.Bonus = new byte[c.Slots.Length];
            if (c.Bonus != null) c.Bonus[slot] = (byte)bonus;
        }

        /// <summary>Puts <paramref name="item"/> with its identified flag and its bonus into slot <paramref name="slot"/> of container type <paramref name="type"/>.</summary>
        [PortedFrom("revenloft-re", "src/game/items/invrules.c", "container_slot_store")]
        public static void StoreSlot(GameState g, int type, int slot, int item, int identified, int bonus = 0)
        {
            g.Containers[type].Slots[slot] = item;
            SetSlotBonus(g, type, slot, bonus);
            SetSlotIdentified(g, type, slot, identified);
        }

        /// <summary>Whether <paramref name="container"/> is <paramref name="item"/> or holds it, through nested containers.</summary>
        [PortedFrom("revenloft-re", "src/game/ui/inventory.c", "item_container_holds")]
        [PortedFrom("menzo-code2", "0x00021478")]
        public static bool Holds(GameState g, int container, int item)
        {
            if (container == item) return true;
            if (!IsContainer(g, container)) return false;
            foreach (int s in g.Containers[Type(g, container).Sub].Slots)
                if (s != -1 && Holds(g, s, item)) return true;
            return false;
        }

        /// <summary>
        /// Takes <paramref name="item"/> out of <paramref name="container"/>, through nested containers: its slot becomes -1
        /// and its identified bit is cleared. True when it was found.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/ui/inventory.c", "item_container_remove")]
        [PortedFrom("menzo-code2", "0x000214f8")]
        public static bool Remove(GameState g, int container, int item)
        {
            if (!IsContainer(g, container)) return false;
            int type = Type(g, container).Sub;
            var slots = g.Containers[type].Slots;
            for (int k = 0; k < slots.Length; k++)
            {
                if (slots[k] == -1) continue;
                if (slots[k] == item)
                {
                    slots[k] = -1;
                    SetSlotIdentified(g, type, k, 0);
                    SetSlotBonus(g, type, k, 0);
                    return true;
                }
                if (Remove(g, slots[k], item)) return true;
            }
            return false;
        }

        /// <summary>
        /// The weight in half pounds of what container type <paramref name="type"/> holds, nested containers included; the
        /// game's any-container type weighs what its item weighs (the original's type 0x14 and item 0x50).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/ui/inventory.c", "item_container_weight")]
        [PortedFrom("menzo-code2", "0x00021794")]
        [PortedFrom("prophet-code2", "0x00025444")]
        [OriginalBug("DF-E354", "Stone Prophet asked for container type 0x30, a quiver, where the second bag of holding has 0x28: the bag weighed with all it held, the quiver nothing",
                     "Thomas, 22.12.2026: the bag weighs nothing, the quiver what is in it", "0x00025444")]
        public static int Weight(GameState g, int type)
        {
            if (type == g.Items.AnyContainerType) return Type(g, g.Items.AnyContainerItem).Weight;
            foreach (int any in g.Items.MoreAnyContainers) if (Type(g, any).Sub == type) return Type(g, any).Weight;
            int weight = 0;
            foreach (int s in g.Containers[type].Slots)
            {
                if (s == -1) continue;
                var t = Type(g, s);
                weight += t.Weight;
                if (t.Kind == ItemClass.Container) weight += Weight(g, t.Sub);
            }
            return weight & 0xFFFF;   // an unsigned short, as summed
        }

        /// <summary>How many times <paramref name="item"/> is <paramref name="container"/> or is found in it, through nested containers.</summary>
        [PortedFrom("revenloft-re", "src/game/script/dialogue.c", "item_count_in_container")]
        public static int Count(GameState g, int container, int item)
        {
            if (container == item) return 1;
            if (!IsContainer(g, container)) return 0;
            int n = 0;
            foreach (int s in g.Containers[Type(g, container).Sub].Slots)
                if (s != -1) n += Count(g, s, item);
            return n;
        }

        /// <summary>
        /// May a container of kind <paramref name="outer"/> hold a container of kind <paramref name="inner"/>? The game's
        /// table says so (<see cref="ItemTables.KindHolds"/>).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/ui/inventory.c", "container_accepts_kind")]
        [PortedFrom("menzo-code2", "0x00023868")]
        public static bool AcceptsKind(GameState g, int outer, int inner) =>
            outer >= 0 && outer < g.Items.KindHolds.Length && System.Array.IndexOf(g.Items.KindHolds[outer], inner) >= 0;

        static bool IsAny(GameState g, int item) => item == g.Items.AnyContainerItem || System.Array.IndexOf(g.Items.MoreAnyContainers, item) >= 0;

        // The class a kind of container takes: sling stones, scrolls, keys, arrows; -1 for the others.
        static int ClassFor(GameState g, int kind) =>
            kind == g.Items.KindStones ? ItemClass.Bullet :
            kind == g.Items.KindScrolls ? ItemClass.Scroll :
            kind == g.Items.KindKeys ? ItemClass.Key :
            kind == g.Items.KindArrows ? ItemClass.Arrow : -1;

        /// <summary>
        /// May the open container window of a container of kind <paramref name="kind"/> take <paramref name="held"/> (-1 an
        /// empty hand)? Kinds 3 to 6 take only their class; kinds 0 and 1 no two-handed item (grip 2 or more); no container
        /// takes one of its own kind.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/items/invrules.c", "container_window_accepts")]
        [PortedFrom("menzo-code2", "0x000242b0")]
        public static bool WindowAccepts(GameState g, int kind, int held)
        {
            if (held != -1)
            {
                int cls = ClassFor(g, kind);
                if (cls != -1 && Type(g, held).Kind != cls) return false;
            }
            if (kind >= 2 || held == -1 || Type(g, held).Grip < 2)
                if (held == -1 || Type(g, held).Kind != ItemClass.Container || g.Items.Containers[Type(g, held).Sub].Kind != kind) return true;
            return false;
        }

        /// <summary>
        /// Does exchanging <paramref name="oldItem"/> in a slot of container type <paramref name="type"/> (the container item
        /// <paramref name="containerItem"/>) for <paramref name="held"/> keep the contents within twice the weight limit (half
        /// pounds)? Counted: the contents, less the container item's own weight, less the item taken out, plus the item put
        /// in, each with its contents when it is a container. The caller passes the item the open container keeps
        /// (<see cref="OpenContainer.StoredItem"/>, the full number since DF-E4).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/items/invrules.c", "container_exchange_fits")]
        public static bool ExchangeFits(GameState g, int type, int containerItem, int oldItem, int held)
        {
            int weight = Weight(g, type);
            if (g.Items.ContainerWeightOffLimit) weight -= Type(g, containerItem).Weight;
            if (oldItem != -1)
            {
                if (IsContainer(g, oldItem)) weight -= Weight(g, Type(g, oldItem).Sub);
                weight -= Type(g, oldItem).Weight;
            }
            if (held != -1)
            {
                if (IsContainer(g, held)) weight += Weight(g, Type(g, held).Sub);
                weight += Type(g, held).Weight;
            }
            return weight <= g.Items.Containers[type].MaxWeight * 2;
        }

        /// <summary>
        /// May <paramref name="item"/> (-1: a dry run of the rules) go into the container item
        /// <paramref name="containerItem"/> of type <paramref name="type"/> carried in an inventory slot? Kinds 3 to 6 take only their class; kinds 0 and 1 no two-handed item, as the window
        /// (<see cref="WindowAccepts"/>, DF-E3); a container only
        /// when the kind table allows its kind (the any-container item always, and with
        /// <see cref="ItemTables.AnyContainerTakesAny"/> any container goes into it); a scroll case not the game's refused items;
        /// there must be a free slot and the contents, less the container item's own weight, must stay within twice the
        /// weight limit (half pounds), as the open container window weighs them (<see cref="ExchangeFits"/>). The free slot,
        /// or -1 when a rule forbids it.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/items/invrules.c", "container_put_slot")]
        [PortedFrom("menzo-code2", "0x000238c0")]
        [OriginalBug("B060", "the weight check subtracted the weight of the item whose number equals the container type, not the container's",
                     "the container item's own weight is subtracted, as the open container window does (Thomas, 15.12.2026: fix)",
                     "src/game/items/invrules.c:145-146")]
        [OriginalBug("DF-E3", "putting an item into a carried container of kind 0 or 1 took grip 0 only, while the open window of the same container " +
                              "takes grip 1 too (long sword, mace ...) (found in this fork's analysis, not in revenloft-re's list)",
                     "one rule for both ways, the window's: no grip 2 or more (Thomas, 15.12.2026: fix)", "src/game/items/invrules.c:139 against :87")]
        public static int PutSlot(GameState g, int type, int containerItem, int item)
        {
            var ct = g.Items.Containers[type];
            if (item != -1)
            {
                int cls = ClassFor(g, ct.Kind);
                if (cls != -1 && Type(g, item).Kind != cls) return -1;
            }
            if (!(ct.Kind >= 2 || item == -1 || Type(g, item).Grip < 2)) return -1;   // DF-E3: the original asked grip 0
            if (item != -1 && IsContainer(g, item) && !IsAny(g, item) && !(g.Items.AnyContainerTakesAny && IsAny(g, containerItem))
                && !AcceptsKind(g, ct.Kind, g.Items.Containers[Type(g, item).Sub].Kind)) return -1;
            if (ct.Kind == g.Items.KindScrolls && System.Array.IndexOf(g.Items.ScrollCaseRefuses, item) >= 0) return -1;
            var slots = g.Containers[type].Slots;
            int index = System.Array.IndexOf(slots, -1);
            if (index < 0) return -1;
            int weight = Weight(g, type);
            if (g.Items.ContainerWeightOffLimit) weight -= Type(g, containerItem).Weight;   // B060: the original subtracted ITEMS[type].weight here
            if (item != -1)
            {
                if (IsContainer(g, item)) weight += Weight(g, Type(g, item).Sub);
                weight += Type(g, item).Weight;
            }
            if (weight > ct.MaxWeight * 2) return -1;
            return index;
        }

        /// <summary>
        /// Puts <paramref name="item"/> with its identified flag into the first free slot of the container carried in slot
        /// <paramref name="slot"/> of member <paramref name="member"/>. False when a rule of <see cref="PutSlot"/> forbids it.
        /// (The draw page the original sets before storing is the presentation's.)
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/ui/inventory.c", "container_put_item")]
        public static bool PutItem(GameState g, int member, int slot, int item, int identified, int bonus = 0)
        {
            int container = g.Party[member].Items[slot];
            int type = Type(g, container).Sub;
            int index = PutSlot(g, type, container, item);
            if (index == -1) return false;
            StoreSlot(g, type, index, item, identified, bonus);
            return true;
        }
    }
}
