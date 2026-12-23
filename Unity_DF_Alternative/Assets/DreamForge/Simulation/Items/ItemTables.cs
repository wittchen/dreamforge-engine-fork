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
        /// <summary>The bonus of the item in each slot, in a game whose saves hold it (M, P); null: none was read.</summary>
        public byte[] Bonus;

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

    /// <summary>What one bow shoots: only the items of <see cref="Only"/> (empty: any), and none of <see cref="Never"/>.</summary>
    public sealed class BowAmmunition
    {
        public int Bow;
        public int[] Only = Array.Empty<int>(), Never = Array.Empty<int>();
    }

    /// <summary>What one race may wear, besides the general rules (<see cref="ItemTables.RaceRules"/>).</summary>
    public sealed class RaceWear
    {
        public int Race;
        /// <summary>The only body armour the race wears; empty: any.</summary>
        public int[] OnlyArmour = Array.Empty<int>();
        /// <summary>Body armour that no other race wears.</summary>
        public int[] OwnArmour = Array.Empty<int>();
        /// <summary>Its own armour suits every class; false: the rules of the classes hold for it as well.</summary>
        public bool OwnArmourForAnyClass;
        /// <summary>The race wears no cloak (item class 8), though cloaks share the body slot with the armour.</summary>
        public bool NoCloak;
        /// <summary>The equipment slots the race does not have (PartyInventory.SlotHead, SlotKey, ...).</summary>
        public int[] BarredSlots = Array.Empty<int>();
    }

    /// <summary>The weapons of each class as Stone Prophet lists them (<see cref="ItemTables.Wields"/>).</summary>
    public sealed class WeaponLists
    {
        /// <summary>What fighters, paladins and rangers may not wield.</summary>
        public int[] FighterForbids = Array.Empty<int>();
        /// <summary>All a cleric wields besides the spell items, whatever its other classes: item classes and single items.</summary>
        public int[] ClericClasses = Array.Empty<int>(), ClericItems = Array.Empty<int>();
        /// <summary>The thrown items a thief wields, besides arrows and bullets.</summary>
        public int[] ThiefThrows = Array.Empty<int>();
    }

    /// <summary>
    /// Two blades that a certain member uses with both hands although the general rule blocks one of them. The member is
    /// known by its race, its first class and a status bit, not by its name.
    /// </summary>
    public sealed class PairedBlades
    {
        public int BladeA = -1, BladeB = -1;
        public int Race = -1, FirstClass = -1, StatusBit;
    }

    /// <summary>Two items that become a third when one is put on the other, whichever of them is in the slot.</summary>
    public readonly struct ItemJoin
    {
        public readonly int A, B, Result;
        public ItemJoin(int a, int b, int result) { A = a; B = b; Result = result; }
    }

    /// <summary>What a switched item does for the whole party while it is on.</summary>
    public enum SwitchGroup { Darkness, Protection, Light }

    /// <summary>An item that is switched on and off by hand: its number while off, its number while on, what it does.</summary>
    public readonly struct SwitchedItem
    {
        public readonly int Off, On;
        public readonly SwitchGroup Group;
        public SwitchedItem(int off, int on, SwitchGroup group) { Off = off; On = on; Group = group; }
    }

    /// <summary>The item rules' tables of one game (the program's data, not OBJECTS.DAT).</summary>
    public sealed class ItemTables
    {
        /// <summary>The kinds of container that take one class of items only (include/codes.h CONTAINER_KIND_*): sling stones, scrolls, keys, arrows; -1: none.</summary>
        public int KindStones = -1, KindScrolls = -1, KindKeys = -1, KindArrows = -1;
        /// <summary>Which kinds of container a carried container takes: entry n lists the kinds one of kind n may hold; a kind without an entry holds none (container_accepts_kind).</summary>
        public int[][] KindHolds = Array.Empty<int[]>();
        /// <summary>The container types by number (an item of class 1 names one with its sub).</summary>
        public ContainerType[] Containers = Array.Empty<ContainerType>();
        /// <summary>The charges of each kind of charged item at the start (cmbt->item_charges); the item type's sub picks one, a save holds as many bytes.</summary>
        public int[] StartCharges = Array.Empty<int>();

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
        /// <summary>Weapons that are wands as well: used from the hand they shoot (<see cref="IStoryHooks.UseItem"/>), at a figure that is clicked they strike.</summary>
        public int[] StrikingWands = System.Array.Empty<int>();
        /// <summary>Those of the spell items that count as weapons (<see cref="ItemRules.IsWeapon"/>); S: all of them.</summary>
        public int WeaponSpellFirst = -1, WeaponSpellLast = -2;
        /// <summary>Mage scrolls, priest scrolls and the one priest scroll outside their range (ITEM_SCROLL_*).</summary>
        public int MageScrollFirst = -1, MageScrollLast = -2, PriestScrollFirst = -1, PriestScrollLast = -2, PriestScrollExtra = -1;
        /// <summary>Items besides the spell items that stay in a hand once they are there.</summary>
        public int[] HandLocked = Array.Empty<int>();
        /// <summary>The race whose pack has no first four slots (M's centaur); -1: none.</summary>
        public int ShortPackRace = -1;
        /// <summary>The items that light the party's way while a member carries one (M).</summary>
        public int[] LightItems = Array.Empty<int>();
        /// <summary>The bows (ITEM_BOW), weapons of a class of their own.</summary>
        public int[] Bows = Array.Empty<int>();
        /// <summary>What a bow shoots from the quiver; a bow without an entry shoots anything (<see cref="ItemRules.BowShoots"/>).</summary>
        public BowAmmunition[] Ammunition = Array.Empty<BowAmmunition>();
        /// <summary>The slings (ITEM_SLING), and those of them that aim at a figure in view; the others shoot straight ahead (item_fire_sling).</summary>
        public int[] Slings = Array.Empty<int>(), AimingSlings = Array.Empty<int>();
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

        // ==== Stage "items and inventory": the rules only some games have (begin) ====
        // The defaults leave the general rule as it is; S has none of them.

        // Who uses what (ItemRules.CanUseItem, HandRules).
        /// <summary>Items that a click on an enemy attacks with besides weapons, throwable items and spell items (M: the slings).</summary>
        public int[] AttackItems = Array.Empty<int>();
        /// <summary>
        /// Items the rear rank uses in a dungeon besides two-handed and throwable ones. A spell item of this list also keeps
        /// its own answer in <see cref="HandRules.Usable"/>, where the rank rule overrides that of the other spell items.
        /// </summary>
        public int[] RearRankItems = Array.Empty<int>();
        /// <summary>Weapons a cleric may not use besides the edged ones.</summary>
        public int[] ClericForbids = Array.Empty<int>();
        /// <summary>The cleric's weapon rule binds only a member whose first class is cleric and whose second is none; false: every member with the class.</summary>
        public bool PureClericOnly;
        /// <summary>Scrolls anyone may read; asked before the ranges of the mage and priest scrolls.</summary>
        public int[] FreeScrolls = Array.Empty<int>();
        /// <summary>The two blades of one companion; null: none.</summary>
        public PairedBlades PairedBlades;

        // Slots, armour and weight (ItemRules.DollSlotForItem, PartyInventory).
        /// <summary>What the races wear that do not follow the general rules; a race without an entry does.</summary>
        public RaceWear[] RaceRules = Array.Empty<RaceWear>();
        /// <summary>The race whose encumbrance level counts half the weight it carries; -1: none.</summary>
        public int HalfWeightRace = -1;
        /// <summary>The items used at once when they are put on the doll's head, straight from the cursor (<see cref="IStoryHooks.UseItem"/> with hand -1).</summary>
        public int[] DrunkAtHead = Array.Empty<int>();
        /// <summary>The helms with powers, the weakest first: a helm's level is its place here + 1.</summary>
        public int[] Helms = Array.Empty<int>();
        /// <summary>The items that are put together from two (<see cref="IStoryHooks.JoinItems"/>).</summary>
        public ItemJoin[] Joins = Array.Empty<ItemJoin>();

        // Containers, scrolls, taking away.
        /// <summary>The container <see cref="AnyContainerItem"/> also takes any container itself; false: it only fits into any.</summary>
        public bool AnyContainerTakesAny;
        /// <summary>Scrolls the spell book refuses with <see cref="ItemTexts.NotScribable"/>.</summary>
        public int[] UnscribableScrolls = Array.Empty<int>();
        /// <summary>Taking an item from the party ends at the first one found; false: every one goes (<see cref="PartyInventory.RemoveItem"/>).</summary>
        public bool RemovesFirstOnly;

        // Throwing.
        /// <summary>Thrown items that are gone after any hit, whatever their return state (<see cref="HitEndsFlight"/> asks for it).</summary>
        public int[] GoneOnHit = Array.Empty<int>();
        /// <summary>Weapons of <see cref="ReturningWeapons"/> still in flight go back to their throwers before the party leaves the level; false: they stay there.</summary>
        public bool ReturnBeforeLeaving;

        /// <summary>A returning weapon on its way back is in the thrower's hand as soon as something is in its way, the party too (M); false: it flies on to its range's end (S).</summary>
        public bool ReturnEndsAtOnce;

        /// <summary>A weapon's speed is <see cref="ItemType.SpeedByte"/>, not <see cref="ItemType.Speed"/>.</summary>
        public bool SpeedInOwnByte;

        // Items switched on and off (SwitchedItems).
        /// <summary>The switched items; entry n burns down in <see cref="GameState.SwitchedBurn"/>[n].</summary>
        public SwitchedItem[] Switched = Array.Empty<SwitchedItem>();
        /// <summary>The half hours a switched item lasts while it is on, all times together.</summary>
        public int SwitchedLasts;
        // Stone Prophet's own rules; the defaults are what the other two games do.
        /// <summary>The weapons of each class by list; null: the rules of Strahd's Possession (<see cref="ItemRules.CanUseItem"/>).</summary>
        public WeaponLists Wields;
        /// <summary>The blades light enough for the other hand: beside a different one-handed weapon both hands can be used (<see cref="HandRules.Usable"/>).</summary>
        public int[] ShortBlades = Array.Empty<int>();
        /// <summary>The race that strikes from the rear rank with its bare hands and spell items; -1: none.</summary>
        public int ReachesFromBehindRace = -1;
        /// <summary>The status bits that make both hands unusable.</summary>
        public int StatusNoHands = HandRules.StatusNoHands;
        /// <summary>The status bits under which a member uses nothing at all, neither the bare hands nor what it drinks; 0: a game without.</summary>
        public int StatusUsesNothing;
        /// <summary>Items a race cannot use from a hand, and those it does not drink at the doll's head.</summary>
        public (int Item, int Race)[] NotUsedBy = Array.Empty<(int, int)>(), NotDrunkBy = Array.Empty<(int, int)>();
        /// <summary>Rings of protection of which only the first one worn counts, with what it takes from the armour class; none of them beside enchanted armour.</summary>
        public (int Ring, int Bonus)[] RankedRings = Array.Empty<(int, int)>();
        /// <summary>What the second effect word's warding takes from the armour class.</summary>
        public int WardedArmour = 3;
        /// <summary>The races with the small doll.</summary>
        public int[] SmallRaces = { PartyInventory.RaceHalfling, PartyInventory.RaceGnome, PartyInventory.RaceDwarf };
        /// <summary>The races that carry twice as much, and see it so in the heaviest load.</summary>
        public int[] DoubleLoadRaces = Array.Empty<int>();
        /// <summary>More containers that are like <see cref="AnyContainerItem"/>: they fit into any, take any and weigh nothing with what they hold.</summary>
        public int[] MoreAnyContainers = Array.Empty<int>();
        /// <summary>A container's own weight counts against its limit as if it were part of the contents taken out; false: only the contents count.</summary>
        public bool ContainerWeightOffLimit = true;
        /// <summary>Containers whose type is not the one of their record.</summary>
        public (int Item, int Type)[] ContainerOf = Array.Empty<(int, int)>();
        /// <summary><see cref="HandEffectItem"/> needs the other hand empty or with an item of less than two hands.</summary>
        public bool HandEffectBesideOneHanded;
        /// <summary>What a member wears on the head, and the effect (by its number) it has then.</summary>
        public (int Item, int Effect)[] HeadEffects = Array.Empty<(int, int)>();
        /// <summary>The item that ends its carrier's disease when the carrier changes its equipment; -1: none.</summary>
        public int CuresDiseaseItem = -1;
        /// <summary><see cref="LightItems"/> light only in a hand; and the headwear that lights.</summary>
        public bool LightOnlyInHands;
        public int LightHelm = -1;
        /// <summary>The item, wherever the party has it, and the headwear with which the party sees the invisible and through illusions (<see cref="PartyInventory.SeesHidden"/>).</summary>
        public int SeeHiddenItem = -1, SeeHiddenHelm = -1;
        /// <summary>The range of a returning weapon, the same both ways; -1: that of any item.</summary>
        public int ReturningRange = -1;
        /// <summary>A returning weapon turns or ends its flight more than so many rows or columns from the party; -1: no such limit.</summary>
        public int ReturningReach = -1;
        /// <summary>A thrown item takes one step more than its range.</summary>
        public bool ThrowsOneStepOn;
        /// <summary>The throw sound, from the world sound base.</summary>
        public int ThrowSound = 1;
        /// <summary>Whose drained strength does not come back for now; null: everybody's does.</summary>
        public Func<Formats.Character, bool> StrengthStaysAway;
        /// <summary>What the fiery oil does where it bursts; null: <see cref="CombatTables.OilMissile"/> flies.</summary>
        public Action<GameState, PlacedObject> OilBursts;
        /// <summary>The potions of fire resistance, giant strength and speed (<see cref="TimedPotions"/>).</summary>
        public int FireResistancePotion = TimedPotions.FireResistance, GiantStrengthPotion = TimedPotions.GiantStrength, SpeedPotion = TimedPotions.Speed;
        /// <summary>The status bits the ointment clears from a member, which are also those it is used for (<see cref="ItemRules.OintmentHelps"/>).</summary>
        public Func<Formats.Character, int> OintmentCures = c => ItemRules.StatusDiseased | ItemRules.StatusPoisoned;
        // ==== Stage "items and inventory": the rules only some games have (end) ====

        /// <summary>The messages of the item uses.</summary>
        public ItemTexts Texts = new ItemTexts();
    }

    /// <summary>The messages of the hands and the item uses (g_msg_inventory_full, the messages of src/game/items/use_data.c); {0} is the member's name.</summary>
    public sealed class ItemTexts
    {
        public string InventoryFull = "", NoQuiver = "", NoArrows = "", NoStones = "", NeedSlingStone = "";
        public string NoHealingNeeded = "{0}", FeelsBetter = "{0}", NoOintmentNeeded = "{0}";
        /// <summary>P: a potion that would do nothing: its drinker knows the spell already; nobody can fly here.</summary>
        public string SpellKnown = "{0}", NoRoomToFly = "";
        /// <summary>The spell book refuses a scroll of <see cref="ItemTables.UnscribableScrolls"/>.</summary>
        public string NotScribable = "";
    }
}
