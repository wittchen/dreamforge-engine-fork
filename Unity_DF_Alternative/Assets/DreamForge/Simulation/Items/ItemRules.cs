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
        public static bool IsHandSpell(GameState g, int item) => item >= g.Items.HandSpellFirst && item <= g.Items.HandSpellLast;

        /// <summary>A weapon: a spell item, a blunt, edged or thrown weapon, or the bow.</summary>
        [PortedFrom("revenloft-re", "src/game/items/use.c", "item_is_weapon")]
        [OriginalBug("B1120", "an empty hand (-1) read the class byte of the record before the item table and could count as a weapon",
                     "-1 is no weapon", "src/game/items/use.c:65-70")]
        public static bool IsWeapon(GameState g, int item)
        {
            if (IsHandSpell(g, item)) return true;
            int cls = ClassOf(g, item);
            if (cls == ItemClass.Blunt || cls == ItemClass.Edged || cls == ItemClass.Thrown) return true;
            return item == g.Items.Bow && item != -1;
        }

        /// <summary>One of the six daggers.</summary>
        [PortedFrom("revenloft-re", "src/game/items/use.c", "item_is_dagger")]
        public static bool IsDagger(GameState g, int item) => Array.IndexOf(g.Items.Daggers, item) >= 0;

        /// <summary>A thrown or missile item: one of the game's thrown items, or an item of the arrow or bullet class.</summary>
        [PortedFrom("revenloft-re", "src/game/items/use.c", "item_is_throwable")]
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
        public static bool ThiefMayWield(GameState g, int item) =>
            IsHandSpell(g, item) || IsThrowable(g, item) || IsDagger(g, item) || Array.IndexOf(g.Items.ThiefWeapons, item) >= 0;

        /// <summary>The weapons a mage may wield: spell items, daggers and the game's list.</summary>
        [PortedFrom("revenloft-re", "src/game/items/use.c", "item_mage_may_wield")]
        public static bool MageMayWield(GameState g, int item) =>
            IsHandSpell(g, item) || IsDagger(g, item) || Array.IndexOf(g.Items.MageWeapons, item) >= 0;

        /// <summary>The items the paper doll puts into the key slot (item_is_key).</summary>
        [PortedFrom("revenloft-re", "src/game/ui/inventory.c", "item_is_key")]
        public static bool IsKeySlotItem(GameState g, int item) => Array.IndexOf(g.Items.KeySlotItems, item) >= 0;

        /// <summary>Elven chain mail, the armour a mage may wear and still cast.</summary>
        [PortedFrom("revenloft-re", "src/game/ui/inventory.c", "item_is_elven_chain")]
        public static bool IsElvenChain(GameState g, int item) => Array.IndexOf(g.Items.ElvenChain, item) >= 0;

        /// <summary>Body armour a thief may wear (elven chain and the game's list).</summary>
        [PortedFrom("revenloft-re", "src/game/ui/inventory.c", "item_is_thief_armour")]
        public static bool IsThiefArmour(GameState g, int item) => IsElvenChain(g, item) || Array.IndexOf(g.Items.ThiefArmour, item) >= 0;

        /// <summary>Whether member <paramref name="member"/> has class <paramref name="cls"/> in one of its three class slots.</summary>
        [PortedFrom("revenloft-re", "src/game/items/use.c", "member_has_class")]
        public static bool HasClass(GameState g, int member, int cls)
        {
            var c = g.Party[member].ClassIds;
            return c[0] == cls || c[1] == cls || c[2] == cls;
        }

        // The level has no sky: a dungeon (gd->level_header.sky_set == SKY_NONE).
        static bool InDungeon(GameState g) => g.Here != null && g.Here.Data.Header.Sky == ViewLayout.NoSky;

        /// <summary>
        /// The rear-rank rule: false in a level without sky for members 2 and 3 while member 0 or 1 is alive.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/items/use.c", "party_member_can_act")]
        public static bool MemberCanAct(GameState g, int member) =>
            !(InDungeon(g) && member >= 2 && (g.Party[0].Status < StatusDead || g.Party[1].Status < StatusDead));

        /// <summary>
        /// May member <paramref name="member"/> use <paramref name="item"/>? <paramref name="kind"/> is 1 for a weapon or a
        /// missile (the class and rank rules apply), else 0. Weapons: a mage without fighter, thief or paladin only its list;
        /// a mage-thief without fighter or paladin the mage's or the thief's list; a thief without fighter, paladin or
        /// cleric only its list; a cleric no edged weapon; in a dungeon a rear-rank member (2, 3; member 0 or 1 not gone)
        /// only two-handed items or missiles. Scrolls: mage scrolls a mage or a thief of level 10, priest scrolls a
        /// cleric or a thief of level 10.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/items/use.c", "member_can_use_item")]
        [OriginalBug("B1120", "an empty hand (-1) took the class byte of the record before the item table as a weapon or missile",
                     "an empty hand is neither (kind 0)", "src/game/items/use.c:144-145")]
        public static bool CanUseItem(GameState g, int member, int item, out int kind)
        {
            bool ok = true;
            kind = IsWeapon(g, item) ? 1 : 0;
            if (kind == 0) kind = IsThrowable(g, item) ? 1 : 0;
            if (kind == 1)
            {
                if (item != -1)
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
                    if (HasClass(g, member, ClassCleric) && ClassOf(g, item) == ItemClass.Edged) ok = false;
                }
                if (InDungeon(g) && member >= 2 && (g.Party[0].Status != StatusGone || g.Party[1].Status != StatusGone))
                {
                    if (item == -1) ok = false;
                    else if (Type(g, item)?.Grip != TwoHanded && !IsThrowable(g, item)) ok = false;
                }
                return ok;
            }
            var c = g.Party[member];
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
        /// hand up to column 0x28 (a key slot item the key slot), else the off hand.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/items/invrules.c", "member_doll_slot_for_item")]
        public static int DollSlotForItem(GameState g, int member, int held, int y)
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

        /// <summary>Whether the ointment is used on member <paramref name="member"/> (it then cures): when hurt, diseased or poisoned.</summary>
        [PortedFrom("revenloft-re", "src/game/items/itemrule.c", "member_ointment_helps")]
        [OriginalBug("B083", "the second test was inverted: the ointment was used when the member was hurt or NOT diseased or poisoned, and kept exactly when at full hit points and diseased or poisoned",
                     "used when the member is hurt, diseased or poisoned; kept for a healthy member (Thomas, 15.12.2026: fix)", "src/game/items/itemrule.c:87-90")]
        public static bool OintmentHelps(GameState g, int member)
        {
            var c = g.Party[member];
            return c.HitPoints != c.MaxHitPoints || (c.Status & (StatusDiseased | StatusPoisoned)) != 0;
        }
    }
}
