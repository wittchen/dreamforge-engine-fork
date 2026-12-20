// SPDX-License-Identifier: GPL-3.0-only
// The members' hands while playing (revenloft-re src/game/combat/combat.c, src/game/world/interact.c,
// src/game/items/use.c, src/game/party/party.c): which hand is active, the clicks on the hand buttons and portraits,
// using the item in a hand (the general part; the game's own item numbers are IStoryHooks.UseItem's), the bow, the
// sling, the healing potions, the hands' busy and ready times.
using System;
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Formats;

namespace DreamForge.Simulation
{
    public static class HandUse
    {
        /// <summary>A member at or above this status cannot use a hand (MEMBER_STATE_2000).</summary>
        public const int StatusNoAction = 0x2000;
        /// <summary>Game ticks a hand stays busy after a thrown item or a charged item (HAND_COOLDOWN_CHARGED).</summary>
        public const int ChargedCooldown = 0x12;
        /// <summary>Game ticks a hand stays busy after a healing potion.</summary>
        public const int PotionCooldown = 10;
        /// <summary>The click bits of a double click of the other button on the party strip (mouse_on_event); the plain click is <see cref="Mouse.ButtonLeft"/>.</summary>
        public const int DoubleClick = 8;
        // item_fire_sling: the ammunition is the loose stone in the other hand (AMMO_IN_HAND).
        const int AmmoInHand = 99;

        static ItemType Type(GameState g, int item) => item == -1 ? null : g.ItemTypes?[item];
        static int ClassOf(GameState g, int item) => Type(g, item)?.Kind ?? -1;

        /// <summary>
        /// The active hand (0 to 7, member * 2 + hand) steps on, wrapping, to the next hand of a member below
        /// <see cref="StatusNoAction"/> whose hand is usable and empty or holds a weapon or a throwable item; it stays
        /// when no other hand qualifies.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/combat/combat.c", "party_select_next_hand")]
        [NotOriginal(NotOriginalKind.Placeholder, "the two portraits marked for redrawing (portrait_dirty) are the presentation's: the presentation draws the party strip from the state (PlayScreen.Compose with the game state) and decides when")]
        public static void SelectNextHand(GameState g)
        {
            int start = g.ActiveHand;
            do
            {
                g.ActiveHand = (g.ActiveHand + 1) & 7;
                int member = g.ActiveHand / 2, side = g.ActiveHand % 2;
                var c = g.Party[member];
                if (c == null || c.Status >= StatusNoAction || !HandRules.Usable(g, member, side)) continue;
                int item = c.Items[PartyInventory.SlotHand0 + side];
                if (item == -1 || ItemRules.IsWeapon(g, item) || ItemRules.IsThrowable(g, item)) break;
            } while (g.ActiveHand != start);
        }

        /// <summary>
        /// A click with bits <paramref name="fl"/> on hand button <paramref name="hand"/> (0 or 1) of member
        /// <paramref name="member"/>, unless the member is gone. A <see cref="DoubleClick"/> swaps the cursor's item with
        /// the hand's (nothing held takes the hand's item to the cursor), unless the hand holds a spell item, which stays
        /// there, or the cursor holds worn gear (helm, armour, cloak, amulet, gloves, ring); the hand's ready picture goes,
        /// and for the off hand the member's open container follows the container now held. A plain click uses the item
        /// in the hand (<see cref="UseHand"/>) when the member can act and the hand is usable.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/world/interact.c", "hud_click_hand")]
        [OriginalBug("B140", "the double click with nothing held read the class of item record -1 (the bytes before the item table) for the worn-gear test " +
                             "and, for the off hand, for the open container",
                     "nothing held is no worn gear and no container (the item table gives no record for -1): the hand's item goes to the cursor",
                     "src/game/world/interact.c:466-467, 486-490")]
        [NotOriginal(NotOriginalKind.Placeholder, "redrawing both hand buttons is the presentation's: the presentation draws the party strip from the state (PlayScreen.Compose with the game state) and decides when")]
        public static IEnumerable<Request> ClickHand(GameState g, int member, int hand, int fl)
        {
            var who = g.Party[member];
            if (who == null || (who.Status & ItemRules.StatusGone) != 0) yield break;
            if ((fl & DoubleClick) != 0)
            {
                int slot = PartyInventory.SlotHand0 + hand;
                int old = who.Items[slot];
                if (ItemRules.IsHandSpell(g, old)) yield break;
                int held = g.HeldItem, heldIdentified = g.HeldFlag;
                int cls = ClassOf(g, held);
                if (cls == ItemClass.Helm || cls == ItemClass.Armour || cls == ItemClass.Cloak || cls == ItemClass.Amulet || cls == ItemClass.Gloves
                    || cls == ItemClass.Ring) yield break;
                g.SetHeldItem(old, PartyInventory.SlotIdentified(g, member, slot));
                who.Items[slot] = held;
                PartyInventory.SetSlotIdentified(g, member, slot, heldIdentified);
                who.HandReady[hand] = 0;
                if (hand == 1)
                {
                    var open = g.OpenContainers[member];
                    if (open.Kind != -1) open = OpenContainer.Closed;
                    if (cls == ItemClass.Container)
                    {
                        int type = Type(g, held).Sub;
                        open = new OpenContainer { Kind = g.Items.Containers[type].Kind, Type = type, State = 3, Item = OpenContainer.StoredItem(held) };
                    }
                    g.OpenContainers[member] = open;
                }
            }
            else if ((fl & Mouse.ButtonLeft) != 0)
            {
                if ((who.Status & PartyMotion.CannotAct) == 0 && HandRules.Usable(g, member, hand)) yield return Request.Call(UseHand(g, member, hand, -1));
            }
        }

        /// <summary>
        /// A click with bits <paramref name="fl"/> at (<paramref name="x"/>, <paramref name="y"/>) on the portrait of member
        /// <paramref name="member"/>. With the spell panel of the member's pair open the click goes to the panel
        /// (<see cref="SpellPanels.Click"/>). A <see cref="DoubleClick"/> with an item held puts it away: an arrow into the first
        /// free slot of the container in the member's key slot (the quiver), a bullet into the first free slot of a sling
        /// pouch in either hand, anything else (and what did not fit) into the first free pack slot, or "not enough space"
        /// is posted. A plain click on a member who is not gone opens the inventory screen.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/world/interact.c", "hud_click_member")]
        [OriginalBug("DF-E5", "found in the fork's port, not in revenloft-re's list: an item put into a pack slot kept that slot's old identified bit (the identified flag held on the cursor was dropped, " +
                              "party_set_slot_identified was not called), so the item could turn unidentified or identified",
                     "the pack slot takes the cursor's identified flag, as the quiver and the stones pouch do", "src/game/world/interact.c:432-437")]
        [OriginalBug("DF-E6", "found in the fork's port, not in revenloft-re's list: the double click checked no MEMBER_GONE, so an item put away on the portrait of an empty or gone party place went into that record " +
                              "and was lost to the party",
                     "a double click on a gone member's portrait does nothing: the item stays on the cursor", "src/game/world/interact.c:385-440")]
        public static IEnumerable<Request> ClickMember(GameState g, int member, int x, int y, int fl)
        {
            var who = g.Party[member];
            if (who == null) yield break;
            if (SpellPanels.OpenOver(g, member))
            {
                yield return Request.Call(SpellPanels.Click(g, member / 2, x, y));
                yield break;
            }
            if ((fl & DoubleClick) != 0)
            {
                int held = g.HeldItem;
                if (held == -1 || (who.Status & ItemRules.StatusGone) != 0) yield break;
                bool needsPackSlot = true;
                int cls = ClassOf(g, held);
                if (cls == ItemClass.Arrow)
                {
                    int quiver = who.Items[PartyInventory.SlotKey];
                    if (quiver != -1 && PutInto(g, Type(g, quiver).Sub)) needsPackSlot = false;
                }
                else if (cls == ItemClass.Bullet)
                {
                    int pouch = -1;
                    for (int h = 0; h < 2 && pouch == -1; h++)
                    {
                        int item = who.Items[PartyInventory.SlotHand0 + h];
                        if (item != -1 && ClassOf(g, item) == ItemClass.Container && g.Items.Containers[Type(g, item).Sub].Kind == ItemTables.KindStones) pouch = item;
                    }
                    if (pouch != -1 && PutInto(g, Type(g, pouch).Sub)) needsPackSlot = false;
                }
                if (needsPackSlot)
                {
                    int k;
                    for (k = 0; k < PartyInventory.PackSlots; k++)
                        if (who.Items[k] == -1)
                        {
                            who.Items[k] = g.HeldItem;
                            PartyInventory.SetSlotIdentified(g, member, k, g.HeldFlag);
                            g.SetHeldItem(-1, 0);
                            break;
                        }
                    if (k == PartyInventory.PackSlots) g.PostMessage(g.Items.Texts.InventoryFull);
                }
            }
            else if ((fl & Mouse.ButtonLeft) != 0)
            {
                if ((who.Status & ItemRules.StatusGone) == 0) yield return Request.Call(InventoryScreen.Run(g));
            }
        }

        // The cursor's item into the first free slot of container type `type`; the slot's old item (-1) goes to the cursor.
        static bool PutInto(GameState g, int type)
        {
            var slots = g.Containers[type].Slots;
            for (int k = 0; k < g.Items.Containers[type].Capacity; k++)
                if (slots[k] == -1)
                {
                    slots[k] = g.HeldItem;
                    Containers.SetSlotIdentified(g, type, k, g.HeldFlag);
                    g.SetHeldItem(-1, 0);
                    return true;
                }
            return false;
        }

        /// <summary>Hand <paramref name="hand"/> of member <paramref name="who"/> is emptied.</summary>
        [PortedFrom("revenloft-re", "src/game/items/use.c", "hud_clear_hand")]
        [NotOriginal(NotOriginalKind.Placeholder, "redrawing the hand button is the presentation's: the presentation draws the party strip from the state (PlayScreen.Compose with the game state) and decides when")]
        public static void ClearHand(GameState g, int who, int hand) => HandRules.Clear(g, who, hand);

        /// <summary>
        /// Hand <paramref name="hand"/> of member <paramref name="member"/> is busy for <paramref name="duration"/> game
        /// ticks (none for 0). The hand button shows its state from the hand's busy time.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/items/use.c", "hud_set_hand_cooldown")]
        [NotOriginal(NotOriginalKind.Placeholder, "the hand button drawn in a given state is the presentation's: the hand's state comes from its busy time (PlayScreen.HandState)")]
        public static void SetHandCooldown(GameState g, int member, int hand, int duration) => HandRules.Cooldown(g, member, hand, duration);

        /// <summary>The busy times of the hands and the ready times (the damage pictures) of the members not gone that have passed are cleared.</summary>
        [PortedFrom("revenloft-re", "src/game/party/party.c", "party_expire_hand_timers")]
        [NotOriginal(NotOriginalKind.Placeholder, "the portraits marked for redrawing (portrait_dirty) are the presentation's: the presentation draws the party strip from the state (PlayScreen.Compose with the game state) and decides when")]
        public static void ExpireTimers(GameState g)
        {
            uint now = (uint)g.Clock.GameClock;
            for (int member = 0; member < GameState.PartySize; member++)
            {
                var p = g.Party[member];
                if (p == null || (p.Status & ItemRules.StatusGone) != 0) continue;
                for (int slot = 0; slot < 2; slot++)
                    if (p.HandCooldown[slot] != 0 && (uint)p.HandCooldown[slot] <= now) p.HandCooldown[slot] = 0;
                for (int slot = 0; slot < 3; slot++)
                    if (p.HandReady[slot] != 0 && (uint)p.HandReady[slot] <= now) p.HandReady[slot] = 0;
            }
        }

        /// <summary>
        /// The first pack slot (0 to 11) of member <paramref name="member"/> holding <paramref name="item"/> gives it to
        /// hand <paramref name="hand"/> with its identified bit, and is emptied.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/items/use.c", "member_rearm_hand")]
        [NotOriginal(NotOriginalKind.Placeholder, "the portrait marked for redrawing (portrait_dirty) is the presentation's")]
        public static void RearmHand(GameState g, int member, int hand, int item)
        {
            var c = g.Party[member];
            for (int k = 0; k < PartyInventory.PackSlots; k++)
                if (c.Items[k] == item)
                {
                    c.Items[PartyInventory.SlotHand0 + hand] = item;
                    c.Items[k] = -1;
                    PartyInventory.SetSlotIdentified(g, member, PartyInventory.SlotHand0 + hand, PartyInventory.SlotIdentified(g, member, k));
                    PartyInventory.SetSlotIdentified(g, member, k, 0);
                    return;
                }
        }

        /// <summary>
        /// A healing potion in hand <paramref name="hand"/> heals member <paramref name="member"/> by
        /// <paramref name="amount"/> (up to the maximum): the drinking sound, "... feels better.", the hand emptied and
        /// busy for <see cref="PotionCooldown"/> ticks. At full hit points "... does not need healing." and the potion stays.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/items/use.c", "item_potion_heal")]
        public static void PotionHeal(GameState g, int member, int hand, int amount)
        {
            var c = g.Party[member];
            if (!HandRules.NeedsHealing(g, member))
            {
                g.PostMessage(string.Format(g.Items.Texts.NoHealingNeeded, c.Name));
                return;
            }
            SoundQueue.Queue(g, g.WorldSoundBase + 2, SoundQueue.FullVolume, 1, 1);
            g.PostMessage(string.Format(g.Items.Texts.FeelsBetter, c.Name));
            HandRules.Heal(g, member, amount);
            ClearHand(g, member, hand);
            SetHandCooldown(g, member, hand, PotionCooldown);
        }

        /// <summary>
        /// Member <paramref name="member"/> shoots the bow: the first arrow in the quiver (the container in the key slot)
        /// flies straight ahead with the bow's sound and leaves the quiver. "No quiver" or "no arrows" otherwise. A sequence:
        /// the arrow's first steps can hit (<see cref="ThrownItems.Throw"/>).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/items/use.c", "item_shoot_bow")]
        public static IEnumerable<Request> ShootBow(GameState g, int member)
        {
            int quiver = g.Party[member].Items[PartyInventory.SlotKey];
            if (quiver == -1)
            {
                g.PostMessage(g.Items.Texts.NoQuiver);
                yield break;
            }
            int type = Type(g, quiver).Sub;
            var slots = g.Containers[type].Slots;
            int capacity = g.Items.Containers[type].Capacity, k;
            for (k = 0; k < capacity; k++)
                if (slots[k] != -1)
                {
                    SoundQueue.Queue(g, g.WorldSoundBase + 8, SoundQueue.FullVolume, 1, 2);
                    yield return Request.Call(ThrownItems.Throw(g, slots[k], Containers.SlotIdentified(g, type, k), ThrownItems.StraightAhead, member));
                    slots[k] = -1;
                    Containers.SetSlotIdentified(g, type, k, 0);
                    break;
                }
            if (k == capacity) g.PostMessage(g.Items.Texts.NoArrows);
        }

        /// <summary>
        /// Member <paramref name="member"/> fires sling <paramref name="slingItem"/>; the stone is a bullet held in hand
        /// <paramref name="slot"/> or the first stone of a sling pouch held there. <see cref="ItemTables.Sling"/> shoots
        /// straight ahead, the other slings at the nearest figure of the last frame's draw list (<see cref="GameState.DrawList"/>)
        /// whose type <paramref name="aimsAt"/> takes (the game's figure types), towards its column; with none in view
        /// nothing flies and the stone stays. The stone is used up (the hand emptied or the pouch's slot). "No stones" for
        /// an empty pouch, "hold a stone" when the hand holds neither. A sequence: the stone's first steps can hit
        /// (<see cref="ThrownItems.Throw"/>).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/items/use.c", "item_fire_sling")]
        [OriginalBug("DF-E15", "found in the fork's port, not in revenloft-re's list: the target's column is read unsigned (draw_entry col), so for a figure whose middle lies left of the window " +
                               "thrown_item_throw's angle ends far below 0 (its one +360 does not lift it) and the stone flies in a direction outside 0 to 7",
                     "the column is read signed, as the hand button's target (DF-E11): the stone flies to the left of the facing (the lead, 17.12.2026)", "src/game/items/use.c:546")]
        public static IEnumerable<Request> FireSling(GameState g, int member, int slingItem, int slot, Func<int, bool> aimsAt)
        {
            int source = -1, ammo = -1, ammoIdentified = 0, type = -1;
            int held = g.Party[member].Items[PartyInventory.SlotHand0 + slot];
            if (held == -1)
            {
                g.PostMessage(g.Items.Texts.NeedSlingStone);
                yield break;
            }
            bool found = false;
            int cls = ClassOf(g, held);
            if (cls == ItemClass.Bullet)
            {
                found = true;
                ammo = held;
                ammoIdentified = PartyInventory.SlotIdentified(g, member, PartyInventory.SlotHand0 + slot);
                source = AmmoInHand;
            }
            else if (cls == ItemClass.Container)
            {
                type = Type(g, held).Sub;
                if (g.Items.Containers[type].Kind == ItemTables.KindStones)
                {
                    var slots = g.Containers[type].Slots;
                    for (int k = 0; k < g.Items.Containers[type].Capacity; k++)
                        if (slots[k] != -1)
                        {
                            found = true;
                            ammo = slots[k];
                            ammoIdentified = Containers.SlotIdentified(g, type, k);
                            source = k;
                            break;
                        }
                }
            }
            if (!found)
            {
                g.PostMessage(g.Items.Texts.NoStones);
                yield break;
            }
            if (slingItem == g.Items.Sling) yield return Request.Call(ThrownItems.Throw(g, ammo, ammoIdentified, ThrownItems.StraightAhead, member));
            else
            {
                int at = SlingTarget(g, aimsAt);
                if (at != -1) yield return Request.Call(ThrownItems.Throw(g, ammo, ammoIdentified, g.DrawList[at].Column, member));
                else source = -1;   // no figure in view: nothing thrown
            }
            if (source == AmmoInHand)
            {
                ClearHand(g, member, slot);
                yield break;
            }
            if (source == -1) yield break;
            g.Containers[type].Slots[source] = -1;
            Containers.SetSlotIdentified(g, type, source, 0);
        }

        // item_fire_sling's search: the draw list's entries from the front (the last drawn) back, the first figure whose type
        // aimsAt takes; -1 for none. The ranks stop where DrawList.Rank stops them (B631): a rank without a drawn entry is
        // skipped, so the original's read of entry `count` does not arise, and an entry not drawn (its order from an
        // earlier build) is never taken.
        static int SlingTarget(GameState g, Func<int, bool> aimsAt)
        {
            var list = g.DrawList;
            var monsters = g.Here.Monsters;
            for (int order = list.Count - 1; order >= 0; order--)
            {
                int k;
                for (k = 0; k < list.Count; k++)
                    if (list[k].Order == order && IsDrawn(list, list[k])) break;
                if (k == list.Count) continue;   // B631: no drawn entry of this rank
                var e = list[k];
                if (e.Kind == SpriteKind.Monster && e.Index < monsters.Count && aimsAt != null && aimsAt(monsters[e.Index].Type)) return k;
            }
            return -1;
        }

        // An entry the last draw pass ranked: the list gives a scale only for those (DrawList.ScaleOf; one entry per figure, fixture, item or missile).
        static bool IsDrawn(DrawList list, DrawEntry e) => list.ScaleOf(e.Kind, e.Index) >= 0;

        /// <summary>
        /// Member <paramref name="member"/> uses the item in hand <paramref name="hand"/> (<paramref name="target"/>: the
        /// attack's direction or target). The clock stands meanwhile; a busy hand does nothing. A thrown or missile item
        /// flies straight ahead, the hand takes the next one of the same kind from the pack and is busy for
        /// <see cref="ChargedCooldown"/> ticks; weapons and an empty hand attack (<see cref="CombatFlow.PartyAttack"/>; with
        /// <paramref name="target"/> -1 the hand button's choice from the last frame's draw list, <see cref="DrawList.PickTarget"/>,
        /// none without a list); everything else is the game's
        /// (<see cref="IStoryHooks.UseItem"/>: scrolls, spell items, wands, potions, the bow and slings, documents, story items).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/items/use.c", "item_use_hand")]
        [OriginalBug("B520", "a click on a busy hand returned with the clock still stopped (clock_state_push without its clock_state_pop): each such click left one more " +
                             "stopped level on the clock stack, so the clock stood until as many pops elsewhere had run",
                     "the busy hand's return pops the clock state too", "src/game/items/use.c:781")]
        public static IEnumerable<Request> UseHand(GameState g, int member, int hand, int target)
        {
            Ticks.Push(g, 0);
            var c = g.Party[member];
            if (c.HandCooldown[hand] != 0)
            {
                Ticks.Pop(g);
                yield break;
            }
            int slot = PartyInventory.SlotHand0 + hand;
            int id = c.Items[slot];
            int cls = id == -1 ? ItemClass.Edged : ClassOf(g, id);
            if (ItemRules.IsThrowable(g, id))
            {
                yield return Request.Call(ThrownItems.Throw(g, id, PartyInventory.SlotIdentified(g, member, slot), ThrownItems.StraightAhead, member));
                ClearHand(g, member, hand);
                RearmHand(g, member, hand, id);
                SetHandCooldown(g, member, hand, ChargedCooldown);
            }
            else if (cls == ItemClass.Blunt || cls == ItemClass.Edged || cls == ItemClass.Thrown)
                yield return Request.Call(CombatFlow.PartyAttack(g, member, hand, id, target, m => g.DrawList.PickTarget(g.Here.Monsters, m)));
            else if (g.Story != null)
            {
                var handled = new Out<int>();
                yield return Request.Call(g.Story.UseItem(member, hand, target, handled));
            }
            Ticks.Pop(g);
        }
    }
}
