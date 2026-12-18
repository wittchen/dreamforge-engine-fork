// SPDX-License-Identifier: GPL-3.0-only
// The tables the item rules read that stand in the original program, not in a data file (revenloft-re
// src/game/ui/inventory_data.c, src/game/combat/cmbtable.c): the container types, the charges at the start, the
// dexterity, encumbrance and experience tables, the paper doll's click boxes, and the item numbers the rules name. A
// game gives its own (Games/<game>/...Items), the state keeps what changes (GameState.Containers, ItemCharges).
using System;
using DreamForge.Core;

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
    /// The container window open on a member's off hand (struct open_container): kind, type, state, each a signed byte as
    /// stored, and the container item, its full number (DF-E4; the save keeps its low byte); all -1 when closed.
    /// </summary>
    public struct OpenContainer
    {
        public int Kind, Type, State, Item;

        public static OpenContainer Closed => new OpenContainer { Kind = -1, Type = -1, State = -1, Item = -1 };

        /// <summary>The container item as the open container keeps it (inventory_open_container_anim, hud_click_hand): the full number.</summary>
        [OriginalBug("DF-E4", "the open container kept the container item as a signed byte, so a container item above 0x7F became its low byte and the " +
                              "window's weight check (container_exchange_fits) subtracted the weight of another item, the limit too wide or too narrow (found in this fork's analysis, not in revenloft-re's list)",
                     "the full number while the game runs, the save keeps the low byte (Thomas, 15.12.2026: fix)",
                     "include/records.h:135, src/game/ui/inventory.c:768, src/game/world/interact.c:490")]
        public static int StoredItem(int item) => item;

        /// <summary>
        /// The container item of an open container read from a save, which holds its low byte only: the item in the member's
        /// off hand (<paramref name="offHandItem"/>, where the open container always is) when its low byte matches, else the
        /// byte as read.
        /// </summary>
        [NotOriginal(NotOriginalKind.Addition, "DF-E4: the save keeps the low byte of the container item; loading takes the full number from the off hand")]
        public static int Restore(int saved, int offHandItem) =>
            saved != -1 && offHandItem != -1 && (sbyte)offHandItem == saved ? offHandItem : saved;
    }

    /// <summary>One click box of the paper doll (struct doll_hotspot): the equipment slot, the mouse buttons, the box (x0, y0) .. (x1, y1).</summary>
    public sealed class DollHotspot
    {
        public int Slot, Mask, X0, Y0, X1, Y1;

        public DollHotspot(int slot, int mask, int x0, int y0, int x1, int y1) { Slot = slot; Mask = mask; X0 = x0; Y0 = y0; X1 = x1; Y1 = y1; }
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

        /// <summary>Armour class change by dexterity: entry n - 1 for a dexterity of n (g_dex_adj).</summary>
        public int[] DexAdjust = Array.Empty<int>();
        /// <summary>
        /// The five encumbrance limits in pounds per strength row (g_encumbrance_limits): row = strength - 2, for an 18 moved
        /// on by the exceptional strength (1 for 1-50, 2 for 51-75, 3 for 76-90, 4 for 91-99, 5 for 100).
        /// </summary>
        public int[,] EncumbranceLimits = new int[0, 5];
        /// <summary>Experience points in thousands needed per level, one row per class table (g_xp_table).</summary>
        public int[,] XpTable = new int[0, 20];
        /// <summary>The paper doll's click boxes for the medium and the small races (g_doll_hotspots_medium, _small).</summary>
        public DollHotspot[] DollMedium = Array.Empty<DollHotspot>(), DollSmall = Array.Empty<DollHotspot>();

        // The item numbers the rules name (include/codes.h ITEM_*, and the lists of the item_is_* tests). -1 or empty: the
        // game has no such item.
        /// <summary>The spell items that work from a hand, <see cref="HandSpellFirst"/> .. <see cref="HandSpellLast"/> (ITEM_SPELL_FIRST, _LAST).</summary>
        public int HandSpellFirst = -1, HandSpellLast = -2;
        /// <summary>Mage scrolls, priest scrolls and the one priest scroll outside their range (ITEM_SCROLL_*).</summary>
        public int MageScrollFirst = -1, MageScrollLast = -2, PriestScrollFirst = -1, PriestScrollLast = -2, PriestScrollExtra = -1;
        /// <summary>The bow (ITEM_BOW), a weapon of its own class.</summary>
        public int Bow = -1;
        /// <summary>The sling that shoots straight ahead (ITEM_SLING); the game's other slings aim at a figure in view (item_fire_sling).</summary>
        public int Sling = -1;
        /// <summary>The glove slot's items: bracers (armour class 5 without body armour), dexterity +1, strength 20 (ITEM_BRACERS, ITEM_DEXTERITY_GLOVES, ITEM_STRENGTH_GLOVES).</summary>
        public int Bracers = -1, DexterityGloves = -1, StrengthGloves = -1;
        /// <summary>The ring of protection (-1 armour class) and the ring that refits the mage spell slots (ITEM_RING_ARMOUR, ITEM_RING_SPELL_SLOTS).</summary>
        public int ProtectionRing = -1, SpellSlotRing = -1;
        /// <summary>The item that sets <see cref="HandItemEffect"/> while it is in a hand (member_equipment_changed).</summary>
        public int HandEffectItem = -1;
        /// <summary>The effect bit <see cref="HandEffectItem"/> gives.</summary>
        public int HandItemEffect;
        /// <summary>The container item that fits into any container, and the container type whose weight is that item's (item_container_weight).</summary>
        public int AnyContainerItem = -1, AnyContainerType = -1;
        /// <summary>The quest item that takes the pieces <see cref="QuestPieceFirst"/> .. <see cref="QuestPieceLast"/>, piece n setting quest flag n - first (member_insert_quest_piece).</summary>
        public int QuestBook = -1, QuestPieceFirst = -1, QuestPieceLast = -2;
        /// <summary>The item a mage companion gets in pack slot 0 when it joins, which a pack dropped or handed over never passes on (party_load_npc_template, party_drop_pack, party_receive_handed_items).</summary>
        public int MageItem = -1;
        /// <summary>The six daggers (item_is_dagger).</summary>
        public int[] Daggers = Array.Empty<int>();
        /// <summary>The thrown items by number; items of the arrow and bullet classes count too (item_is_throwable).</summary>
        public int[] ThrowableItems = Array.Empty<int>();
        /// <summary>The weapons a thief may wield besides the spell items, the throwable items and the daggers (item_thief_may_wield).</summary>
        public int[] ThiefWeapons = Array.Empty<int>();
        /// <summary>The weapons a mage may wield besides the spell items and the daggers (item_mage_may_wield).</summary>
        public int[] MageWeapons = Array.Empty<int>();
        /// <summary>The items the paper doll puts into the key slot, not the main hand (item_is_key).</summary>
        public int[] KeySlotItems = Array.Empty<int>();
        /// <summary>The elven chain mails (item_is_elven_chain) and all armour a thief may wear (item_is_thief_armour).</summary>
        public int[] ElvenChain = Array.Empty<int>(), ThiefArmour = Array.Empty<int>();
        /// <summary>The items a scroll case refuses (container_put_slot).</summary>
        public int[] ScrollCaseRefuses = Array.Empty<int>();
        /// <summary>The returning weapons (ITEM_RETURNING_AXE, ITEM_RETURNING_DAGGER): thrown, they turn round and come back to the thrower.</summary>
        public int[] ReturningWeapons = Array.Empty<int>();
        /// <summary>The fiery oil (ITEM_FIERY_OIL): thrown, it bursts where it lands.</summary>
        public int FieryOil = -1;
        /// <summary>The two items next to the returning weapons whose hit ends their flight while their return state is 1 (thrown_item_step; meaning not established).</summary>
        public int[] HitEndsFlight = Array.Empty<int>();
        /// <summary>The thrown items drawn facing the other way (thrown_item_launch); arrows are too.</summary>
        public int[] ReversedInFlight = Array.Empty<int>();
        /// <summary>The messages of the item uses.</summary>
        public ItemTexts Texts = new ItemTexts();
    }

    /// <summary>The messages of the hands and the item uses (g_msg_inventory_full, the messages of src/game/items/use_data.c); {0} is the member's name.</summary>
    public sealed class ItemTexts
    {
        public string InventoryFull = "", NoQuiver = "", NoArrows = "", NoStones = "", NeedSlingStone = "";
        public string NoHealingNeeded = "{0}", FeelsBetter = "{0}", NoOintmentNeeded = "{0}";
    }
}
