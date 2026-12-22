// SPDX-License-Identifier: GPL-3.0-only
// What an item is and who may use it (revenloft-re src/game/items/use.c: the item_is_* tests, member_can_use_item,
// party_member_can_act; src/game/ui/inventory.c: item_is_key, item_is_elven_chain, item_is_thief_armour;
// src/game/items/invrules.c: member_doll_slot_for_item, member_insert_quest_piece), and the rules of the item uses
// (src/game/items/itemrule.c: charges, detect enemies, the ointment). The item numbers come from the game's tables
// (GameState.Items); a game without them has no such items.
using System;
using DreamForge.Core;
using DreamForge.Formats;

namespace DreamForge.Simulation
{
    /// <summary>Item classes (include/codes.h ITEM_CLASS_*), OBJECTS.DAT +0x2f.</summary>
    public static class ItemClass
    {
        public const int Container = 1, Shield = 2, Helm = 3, Armour = 4, Ring = 5, Amulet = 6, Gloves = 7, Cloak = 8,
                         Blunt = 9, Edged = 10, Thrown = 11, Key = 12, Bullet = 13, Scroll = 14, Arrow = 15;
    }

    public static class ItemRules
    {
        /// <summary>Character classes (include/chars.h CLASS_*), -1 none.</summary>
        public const int ClassNone = -1, ClassFighter = 0, ClassPaladin = 1, ClassRanger = 2, ClassCleric = 3, ClassMage = 4, ClassThief = 5;
        /// <summary>Status bits (include/chars.h MEMBER_*): below <see cref="StatusDead"/> alive; <see cref="StatusGone"/> an empty slot.</summary>
        public const int StatusDiseased = 0x400, StatusPoisoned = 0x800, StatusDead = 0x4000, StatusGone = 0x8000;
        /// <summary>Grip of a two-handed item (ITEM_GRIP_TWO_HANDED).</summary>
        public const int TwoHanded = 2;
        /// <summary>Effect bit of detect enemies (EFFECT_DETECT_ENEMY) and its timer slot; how long it lasts.</summary>
        public const int EffectDetectEnemy = 0x02000000, DetectEnemyTimer = 25, DetectEnemyTicks = 0x708;

        static ItemType Type(GameState g, int item) => g.ItemTypes?[item];

        // The class byte of an item; -1 for no item or one outside the table.
        static int ClassOf(GameState g, int item) => Type(g, item)?.Kind ?? -1;

        /// <summary>The spell items that work from a hand (item_is_hand_spell).</summary>
        [PortedFrom("revenloft-re", "src/game/items/use.c", "item_is_hand_spell")]
        [PortedFrom("menzo-code2", "0x00039140")]
        public static bool IsHandSpell(GameState g, int item) => item >= g.Items.HandSpellFirst && item <= g.Items.HandSpellLast;

        /// <summary>The spell items that count as weapons (<see cref="ItemTables.WeaponSpellFirst"/>).</summary>
        static bool IsWeaponSpell(GameState g, int item) => item >= g.Items.WeaponSpellFirst && item <= g.Items.WeaponSpellLast;

        /// <summary>Whether bow <paramref name="bow"/> shoots <paramref name="arrow"/> (<see cref="ItemTables.Ammunition"/>).</summary>
        public static bool BowShoots(GameState g, int bow, int arrow)
        {
            var a = Array.Find(g.Items.Ammunition, x => x.Bow == bow);
            return a == null || (a.Only.Length == 0 || Array.IndexOf(a.Only, arrow) >= 0) && Array.IndexOf(a.Never, arrow) < 0;
        }

        /// <summary>A weapon: a spell item that counts as one, a blunt, edged or thrown weapon, or a bow.</summary>
        [PortedFrom("revenloft-re", "src/game/items/use.c", "item_is_weapon")]
        [PortedFrom("menzo-code2", "0x00038fa4")]
        [OriginalBug("B1120", "an empty hand (-1) read the class byte of the record before the item table and could count as a weapon",
                     "-1 is no weapon", "src/game/items/use.c:65-70")]
        public static bool IsWeapon(GameState g, int item)
        {
            if (IsWeaponSpell(g, item)) return true;
            int cls = ClassOf(g, item);
            if (cls == ItemClass.Blunt || cls == ItemClass.Edged || cls == ItemClass.Thrown) return true;
            return Array.IndexOf(g.Items.Bows, item) >= 0;
        }

        /// <summary>One of the six daggers.</summary>
        [PortedFrom("revenloft-re", "src/game/items/use.c", "item_is_dagger")]
        [PortedFrom("menzo-code2", "0x000390b4")]
        public static bool IsDagger(GameState g, int item) => Array.IndexOf(g.Items.Daggers, item) >= 0;

        /// <summary>A thrown or missile item: one of the game's thrown items, or an item of the arrow or bullet class.</summary>
        [PortedFrom("revenloft-re", "src/game/items/use.c", "item_is_throwable")]
        [PortedFrom("menzo-code2", "0x00039160")]
        [OriginalBug("B1120", "an empty hand (-1) read the class byte of the record before the item table",
                     "-1 is not throwable", "src/game/items/use.c:106")]
        public static bool IsThrowable(GameState g, int item)
        {
            if (Array.IndexOf(g.Items.ThrowableItems, item) >= 0) return true;
            int cls = ClassOf(g, item);
            return cls == ItemClass.Arrow || cls == ItemClass.Bullet;
        }

        /// <summary>The weapons a thief may wield: spell items, missiles, daggers and the game's list.</summary>
        [PortedFrom("revenloft-re", "src/game/items/use.c", "item_thief_may_wield")]
        [PortedFrom("menzo-code2", "0x0003987c")]
        public static bool ThiefMayWield(GameState g, int item) =>
            IsHandSpell(g, item) || IsThrowable(g, item) || IsDagger(g, item) || Array.IndexOf(g.Items.ThiefWeapons, item) >= 0;

        /// <summary>The weapons a mage may wield: spell items, daggers and the game's list.</summary>
        [PortedFrom("revenloft-re", "src/game/items/use.c", "item_mage_may_wield")]
        [PortedFrom("menzo-code2", "0x00039930, 0x0003910c")]
        public static bool MageMayWield(GameState g, int item) =>
            IsHandSpell(g, item) || IsDagger(g, item) || Array.IndexOf(g.Items.MageWeapons, item) >= 0;

        /// <summary>The items the paper doll puts into the key slot (item_is_key).</summary>
        [PortedFrom("revenloft-re", "src/game/ui/inventory.c", "item_is_key")]
        [PortedFrom("menzo-code2", "0x00038e04")]
        public static bool IsKeySlotItem(GameState g, int item) => Array.IndexOf(g.Items.KeySlotItems, item) >= 0;

        /// <summary>Elven chain mail, the armour a mage may wear and still cast.</summary>
        [PortedFrom("revenloft-re", "src/game/ui/inventory.c", "item_is_elven_chain")]
        [PortedFrom("menzo-code2", "0x00038eb0")]
        public static bool IsElvenChain(GameState g, int item) => Array.IndexOf(g.Items.ElvenChain, item) >= 0;

        /// <summary>Body armour a thief may wear (elven chain and the game's list).</summary>
        [PortedFrom("revenloft-re", "src/game/ui/inventory.c", "item_is_thief_armour")]
        [PortedFrom("menzo-code2", "0x00024a3c")]
        public static bool IsThiefArmour(GameState g, int item) => IsElvenChain(g, item) || Array.IndexOf(g.Items.ThiefArmour, item) >= 0;

        /// <summary>Whether member <paramref name="member"/> has class <paramref name="cls"/> in one of its three class slots.</summary>
        [PortedFrom("revenloft-re", "src/game/items/use.c", "member_has_class")]
        [PortedFrom("menzo-code2", "0x00039008")]
        public static bool HasClass(GameState g, int member, int cls)
        {
            var c = g.Party[member].ClassIds;
            return c[0] == cls || c[1] == cls || c[2] == cls;
        }

        // The level has no sky: a dungeon (gd->level_header.sky_set == SKY_NONE).
        static bool InDungeon(GameState g) => g.Here != null && g.Here.Data.Header.Sky == ViewLayout.NoSky;

        /// <summary>
        /// The rear-rank rule: false in a level without sky for the members of the rear rank (<see cref="WorldNumbers.RearRank"/>)
        /// while one of the front rank is alive.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/items/use.c", "party_member_can_act")]
        public static bool MemberCanAct(GameState g, int member) =>
            StandsFree(g, member) || g.Items.ReachesFromBehindRace != -1 && g.Party[member].Race == g.Items.ReachesFromBehindRace;

        // The rule without the race that reaches past the front rank: that one still needs a long weapon there.
        static bool StandsFree(GameState g, int member) => !(InDungeon(g) && InRearRank(g, member) && FrontRankHas(g, s => s < StatusDead));

        /// <summary>Whether member <paramref name="member"/> stands behind the others (<see cref="WorldNumbers.RearRank"/>).</summary>
        public static bool InRearRank(GameState g, int member) => Array.IndexOf(g.Numbers.RearRank, member) >= 0;

        // Whether the status of a member of the front rank is such a one.
        static bool FrontRankHas(GameState g, Func<int, bool> status)
        {
            for (int m = 0; m < GameState.PartySize; m++)
                if (!InRearRank(g, m) && status(g.Party[m].Status)) return true;
            return false;
        }

        /// <summary>
        /// May member <paramref name="member"/> use <paramref name="item"/>? <paramref name="kind"/> is 1 for a weapon or a
        /// missile (the class and rank rules apply), else 0. Weapons: a mage without fighter, thief or paladin only its list;
        /// a mage-thief without fighter or paladin the mage's or the thief's list; a thief without fighter, paladin or
        /// cleric only its list; a cleric no edged weapon and none of <see cref="ItemTables.ClericForbids"/> (in M only one
        /// without a second class, <see cref="ItemTables.PureClericOnly"/>); in a dungeon a rear-rank member (while one of the front rank lives)
        /// only two-handed items, missiles or those of <see cref="ItemTables.RearRankItems"/>. Scrolls: mage scrolls a mage or a thief of level 10, priest scrolls a
        /// cleric or a thief of level 10, <see cref="ItemTables.FreeScrolls"/> anyone.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/items/use.c", "member_can_use_item")]
        [PortedFrom("menzo-code2", "0x00039988")]
        [OriginalBug("B1120", "an empty hand (-1) took the class byte of the record before the item table as a weapon or missile",
                     "an empty hand is neither (kind 0)", "src/game/items/use.c:144-145")]
        [OriginalBug("DF-E373", "with the whole front row dead, not gone, the rear row could not use a one-handed weapon or shield, though it could its bare hands",
                     "Thomas, 22.12.2026: fixed in both games - with nobody alive in the front row the rear row strikes as the front row does", "src/game/items/use.c, member_can_use_item")]
        public static bool CanUseItem(GameState g, int member, int item, out int kind)
        {
            bool ok = true;
            kind = IsWeapon(g, item) ? 1 : 0;
            if (kind == 0) kind = IsThrowable(g, item) || IsHandSpell(g, item) ? 1 : 0;
            if (kind == 1)
            {
                if (item != -1 && g.Items.Wields != null) ok = ListAllows(g, member, item, g.Items.Wields);
                else if (item != -1)
                {
                    if (HasClass(g, member, ClassMage))
                    {
                        if (!HasClass(g, member, ClassFighter) && !HasClass(g, member, ClassThief) && !HasClass(g, member, ClassPaladin)) ok = MageMayWield(g, item);
                        if (HasClass(g, member, ClassThief) && !HasClass(g, member, ClassFighter) && !HasClass(g, member, ClassPaladin))
                            ok = MageMayWield(g, item) | ThiefMayWield(g, item);
                    }
                    else if (HasClass(g, member, ClassThief))
                    {
                        if (!HasClass(g, member, ClassFighter) && !HasClass(g, member, ClassPaladin) && !HasClass(g, member, ClassCleric)) ok = ThiefMayWield(g, item);
                    }
                    if (BoundAsCleric(g, member) && (ClassOf(g, item) == ItemClass.Edged || Array.IndexOf(g.Items.ClericForbids, item) >= 0)) ok = false;
                }
                if (!StandsFree(g, member))
                {
                    if (item == -1) ok = MemberCanAct(g, member);
                    else if (Type(g, item)?.Grip != TwoHanded && !IsThrowable(g, item) && Array.IndexOf(g.Items.RearRankItems, item) < 0) ok = false;
                }
                return ok;
            }
            var c = g.Party[member];
            if (Array.IndexOf(g.Items.FreeScrolls, item) >= 0) return ok;
            if (item >= g.Items.MageScrollFirst && item <= g.Items.MageScrollLast)
            {
                if (!HasClass(g, member, ClassMage) && !ThiefOfLevel10(c)) ok = false;
            }
            else if (item >= g.Items.PriestScrollFirst && item <= g.Items.PriestScrollLast || item == g.Items.PriestScrollExtra && item != -1)
            {
                if (!HasClass(g, member, ClassCleric) && !ThiefOfLevel10(c)) ok = false;
            }
            return ok;
        }

        /// <summary>
        /// Whether the lists of the member's classes hold a weapon: the cleric's alone, if it is one; else that of fighters,
        /// paladins and rangers, or else the thief's; the mage's is added to either.
        /// </summary>
        [PortedFrom("prophet-code2", "0x00044dd8, 0x00044c48, 0x00044be0, 0x00044c84, 0x00044d70, 0x00043cc4")]
        static bool ListAllows(GameState g, int member, int item, WeaponLists w)
        {
            int cls = ClassOf(g, item);
            if (HasClass(g, member, ClassCleric))
                return IsHandSpell(g, item) || Array.IndexOf(w.ClericClasses, cls) >= 0 || Array.IndexOf(w.ClericItems, item) >= 0;
            if (HasClass(g, member, ClassMage) && MageMayWield(g, item)) return true;
            if (HasClass(g, member, ClassFighter) || HasClass(g, member, ClassPaladin) || HasClass(g, member, ClassRanger))
                return !IsHandSpell(g, item) && Array.IndexOf(w.FighterForbids, item) < 0;
            return HasClass(g, member, ClassThief)
                && (IsHandSpell(g, item) || Array.IndexOf(w.ThiefThrows, item) >= 0 || cls == ItemClass.Arrow || cls == ItemClass.Bullet
                    || IsDagger(g, item) || Array.IndexOf(g.Items.ThiefWeapons, item) >= 0);
        }

        // Whether the cleric's weapon rule binds the member: with the class in any slot, or (PureClericOnly) as its only class.
        static bool BoundAsCleric(GameState g, int member)
        {
            var c = g.Party[member].ClassIds;
            return g.Items.PureClericOnly ? c[0] == ClassCleric && c[1] == ClassNone : HasClass(g, member, ClassCleric);
        }

        // A thief class slot of level 10 or more.
        static bool ThiefOfLevel10(Character c)
        {
            for (int k = 0; k < 3; k++) if (c.ClassIds[k] == ClassThief && c.Levels[k] >= 10) return true;
            return false;
        }

        /// <summary>
        /// The equipment slot an item from the hand goes to when dropped on member <paramref name="member"/>'s paper doll at
        /// column <paramref name="y"/> of the doll: helm the head; armour the body (-1 for a pure mage, and for a thief unless thief
        /// armour); cloak the body; amulet; gloves; a ring ring 0 up to column 0x28, else ring 1; anything else the main
        /// hand up to column 0x28 (a key slot item the key slot), else the off hand. What a race does not wear
        /// (<see cref="ItemTables.RaceRules"/>) gives -1; its rules come on top of those of the class, neither lifts the other.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/items/invrules.c", "member_doll_slot_for_item")]
        [PortedFrom("menzo-code2", "0x00024ac0")]
        public static int DollSlotForItem(GameState g, int member, int held, int y)
        {
            foreach (var r in g.Items.RaceRules)
                if (r.OwnArmourForAnyClass && r.Race == g.Party[member].Race && Array.IndexOf(r.OwnArmour, held) >= 0) return PartyInventory.SlotBody;
            int slot = ClassSlotForItem(g, member, held, y);
            return slot == -1 || RaceWears(g, g.Party[member].Race, held, slot) ? slot : -1;
        }

        // Whether race <paramref name="race"/> wears <paramref name="item"/> in <paramref name="slot"/>.
        static bool RaceWears(GameState g, int race, int item, int slot)
        {
            int cls = ClassOf(g, item);
            foreach (var r in g.Items.RaceRules)
            {
                if (r.Race != race)
                {
                    if (cls == ItemClass.Armour && Array.IndexOf(r.OwnArmour, item) >= 0) return false;
                    continue;
                }
                if (Array.IndexOf(r.BarredSlots, slot) >= 0 || r.NoCloak && cls == ItemClass.Cloak) return false;
                if (cls == ItemClass.Armour && r.OnlyArmour.Length > 0 && Array.IndexOf(r.OnlyArmour, item) < 0) return false;
            }
            return true;
        }

        // The slot by the item's class and the member's classes.
        static int ClassSlotForItem(GameState g, int member, int held, int y)
        {
            var c = g.Party[member];
            switch (ClassOf(g, held))
            {
                case ItemClass.Helm: return PartyInventory.SlotHead;
                case ItemClass.Armour:
                    int slot = PartyInventory.SlotBody;
                    if (c.ClassIds[0] == ClassMage && c.ClassIds[1] == ClassNone) slot = -1;
                    if (HasClass(g, member, ClassThief) && !IsThiefArmour(g, held)) slot = -1;
                    return slot;
                case ItemClass.Cloak: return PartyInventory.SlotBody;
                case ItemClass.Amulet: return PartyInventory.SlotAmulet;
                case ItemClass.Gloves: return PartyInventory.SlotGloves;
                case ItemClass.Ring: return y <= 0x28 ? PartyInventory.SlotRing0 : PartyInventory.SlotRing1;
                default:
                    if (y <= 0x28) return IsKeySlotItem(g, held) ? PartyInventory.SlotKey : PartyInventory.SlotHand0;
                    return PartyInventory.SlotHand1;
            }
        }

        /// <summary>
        /// The quest book in a slot takes one of its pieces from the hand: the piece's quest flag (piece - first) is set.
        /// True when the piece went in (the caller empties the hand).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/items/invrules.c", "member_insert_quest_piece")]
        public static bool InsertQuestPiece(GameState g, int slotItem, int heldItem)
        {
            if (slotItem != g.Items.QuestBook || slotItem == -1 || heldItem < g.Items.QuestPieceFirst || heldItem > g.Items.QuestPieceLast) return false;
            g.SetQuestFlag(heldItem - g.Items.QuestPieceFirst);
            return true;
        }

        /// <summary>Whether the charged item <paramref name="item"/> has a charge left (the charges slot its sub names).</summary>
        [PortedFrom("revenloft-re", "src/game/items/itemrule.c", "item_charge_left")]
        [NotOriginal(NotOriginalKind.Addition, "a sub outside the charges slots has no charge left, where the original reads past them; the game's charged items all name a slot")]
        public static bool ChargeLeft(GameState g, int item)
        {
            int sub = Type(g, item).Sub;
            return HasChargeSlot(g, sub) && g.ItemCharges[sub] != 0;
        }

        /// <summary>Spends one charge of <paramref name="item"/>; true when it was the last (the item is used up).</summary>
        [PortedFrom("revenloft-re", "src/game/items/itemrule.c", "item_charge_spend")]
        [NotOriginal(NotOriginalKind.Addition, "a sub outside the charges slots spends nothing, where the original writes past them; the game's charged items all name a slot")]
        public static bool SpendCharge(GameState g, int item)
        {
            int sub = Type(g, item).Sub;
            if (!HasChargeSlot(g, sub)) return false;
            g.ItemCharges[sub] = (g.ItemCharges[sub] - 1) & 0xFF;   // an unsigned byte, as stored
            return g.ItemCharges[sub] == 0;
        }

        static bool HasChargeSlot(GameState g, int sub) => sub >= 0 && sub < g.ItemCharges.Length;

        /// <summary>Member <paramref name="member"/> uses the detect enemies charge: the effect for 0x708 game ticks, one more detecting member unless the member detected already.</summary>
        [PortedFrom("revenloft-re", "src/game/items/itemrule.c", "member_detect_enemies")]
        [OriginalBug("DF-E55", "found by the review of the fork's code, not in revenloft-re's list: each use raised the party's counter and the effect's end lowered it once, " +
                               "so a second use before the end left the counter raised for good (the map then shows the figures for good)",
                     "the counter rises only when the member's effect was not on yet (Thomas, 18.12.2026: fix)", "src/game/items/itemrule.c:41-46")]
        public static void DetectEnemies(GameState g, int member)
        {
            var c = g.Party[member];
            if ((c.Effects & EffectDetectEnemy) == 0) g.DetectEnemies++;      // DF-E55: the original counted every use
            c.Effects |= EffectDetectEnemy;
            c.EffectTimer[DetectEnemyTimer] = g.Clock.GameClock + DetectEnemyTicks;
        }

        /// <summary>Whether the ointment is used on member <paramref name="member"/> (it then cures): when hurt, diseased or poisoned, or whatever else it cures in the game (<see cref="ItemTables.OintmentCures"/>).</summary>
        [PortedFrom("revenloft-re", "src/game/items/itemrule.c", "member_ointment_helps")]
        [PortedFrom("prophet-code2", "0x00046e7c")]
        [OriginalBug("B083", "the second test was inverted: the ointment was used when the member was hurt or NOT diseased or poisoned, and kept exactly when at full hit points and diseased or poisoned",
                     "used when the member is hurt, diseased or poisoned; kept for a healthy member (Thomas, 15.12.2026: fix)", "src/game/items/itemrule.c:87-90")]
        public static bool OintmentHelps(GameState g, int member)
        {
            var c = g.Party[member];
            return c.HitPoints != c.MaxHitPoints || (c.Status & g.Items.OintmentCures(c)) != 0;
        }
    }
}
