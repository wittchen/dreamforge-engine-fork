// SPDX-License-Identifier: GPL-3.0-only
// The tables the item rules read that stand in the original program, not in a data file (revenloft-re
// src/game/ui/inventory_data.c, src/game/combat/cmbtable.c): the container types, the charges at the start. A game
// gives its own (Games/<game>/...Items), the state keeps what changes (GameState.Containers, ItemCharges).
using System;

namespace DreamForge.Simulation
{
    /// <summary>One container type (struct container_type): the program's part; the contents are the state's.</summary>
    public sealed class ContainerType
    {
        /// <summary>Slots, slots per column (columns 0x22 apart), weight limit in half pounds (0x7f: none), row of the first slot in the panel, kind.</summary>
        public int Capacity, SlotsPerColumn, MaxWeight, SlotY0, Kind;
        /// <summary>The slot list at the start (item types, -1 empty), <see cref="Capacity"/> entries; a save replaces it.</summary>
        public int[] StartSlots = Array.Empty<int>();
        /// <summary>The identified mask at the start (bit n: slot n's item is identified).</summary>
        public int StartMask;
    }

    /// <summary>What a container type holds now: its slot list and identified mask (the slots and id_mask of g_container_types, saved).</summary>
    public sealed class ContainerContents
    {
        /// <summary>Item type per slot, -1 empty.</summary>
        public int[] Slots;
        /// <summary>Bit n: the item in slot n is identified.</summary>
        public int Mask;

        public ContainerContents(int[] slots, int mask) { Slots = slots; Mask = mask; }
    }

    /// <summary>
    /// The container window open on a member's off hand (struct open_container): kind, type, state, item, each a signed
    /// byte as stored; all -1 when closed.
    /// </summary>
    public struct OpenContainer
    {
        public int Kind, Type, State, Item;

        public static OpenContainer Closed => new OpenContainer { Kind = -1, Type = -1, State = -1, Item = -1 };
    }

    /// <summary>The item rules' tables of one game (the program's data, not OBJECTS.DAT).</summary>
    public sealed class ItemTables
    {
        /// <summary>Kinds of container (include/codes.h CONTAINER_KIND_*): 3 sling stones, 4 scrolls, 5 keys, 6 arrows.</summary>
        public const int KindStones = 3, KindScrolls = 4, KindKeys = 5, KindArrows = 6;
        /// <summary>Bytes of item charges a save holds (the item type's sub picks one).</summary>
        public const int ChargeCount = 15;

        /// <summary>The container types by number (an item of class 1 names one with its sub).</summary>
        public ContainerType[] Containers = Array.Empty<ContainerType>();
        /// <summary>The charges of each kind of charged item at the start (cmbt->item_charges).</summary>
        public int[] StartCharges = new int[ChargeCount];
    }
}
