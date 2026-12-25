// SPDX-License-Identifier: GPL-3.0-only
// The two hands of a party member (revenloft-re src/game/items/hands.c, and from src/game/items/use.c
// member_hand_can_attack and member_hand_usable): which hand can be used now, emptying a hand, its cooldown, healing.
using DreamForge.Core;
using DreamForge.Formats;

namespace DreamForge.Simulation
{
    public static class HandRules
    {
        /// <summary>Status bits that make both hands unusable: dead, 0x2000, paralysed, held, 0x40.</summary>
        public const int StatusNoHands = 0x4000 | 0x2000 | 0x1000 | 0x200 | 0x40;

        static ItemType Type(GameState g, int item) => g.ItemTypes?[item];

        /// <summary>Empties hand <paramref name="hand"/> of member <paramref name="who"/>.</summary>
        [PortedFrom("revenloft-re", "src/game/items/hands.c", "member_hand_clear")]
        [PortedFrom("menzo-code2", "0x0003a3a8")]
        public static void Clear(GameState g, int who, int hand)
        {
            // As in the original: the slot is already empty, so the identified bit stays (party_set_slot_identified skips empty slots).
            PartyInventory.Put(g, who, PartyInventory.SlotHand0 + hand, -1, 0);
        }

        /// <summary>
        /// Hand <paramref name="hand"/> of member <paramref name="member"/> cannot be used for <paramref name="duration"/>
        /// game ticks (nothing for 0), stretched by the hands' pace (<see cref="Paced"/>).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/items/hands.c", "member_hand_cooldown")]
        [NotOriginal(NotOriginalKind.Addition, "the busy time stretched by the hands' pace (GameState.HandPace, Paced); the original's at its pace")]
        public static void Cooldown(GameState g, int member, int hand, int duration)
        {
            if (duration != 0) g.Party[member].HandCooldown[hand] = Paced(g, duration) + g.Clock.GameClock;
        }

        /// <summary>
        /// <paramref name="ticks"/> at the hands' pace (<see cref="GameState.HandPace"/>): times 100 / pace, rounded up, for
        /// a pace of 1 to 99 (50 doubles them); unchanged at any other pace.
        /// </summary>
        [NotOriginal(NotOriginalKind.Addition, "the hands' pace, Thomas, 17.12.2026: 'die geschwindigkeit im spiel eben war viel zu hoch', 'Der ganze Kampf'")]
        public static int Paced(GameState g, int ticks)
        {
            int pace = g.HandPaceNow;
            if (pace <= 0 || pace >= 100 || ticks <= 0) return ticks;
            return (ticks * 100 + pace - 1) / pace;
        }

        /// <summary>Does member <paramref name="member"/> need healing (hit points other than the maximum)?</summary>
        [PortedFrom("revenloft-re", "src/game/items/hands.c", "member_needs_healing")]
        public static bool NeedsHealing(GameState g, int member) => g.Party[member].HitPoints != g.Party[member].MaxHitPoints;

        /// <summary>Heals member <paramref name="member"/> by <paramref name="amount"/> hit points, capped at the maximum.</summary>
        [PortedFrom("revenloft-re", "src/game/items/hands.c", "member_heal")]
        public static void Heal(GameState g, int member, int amount)
        {
            var c = g.Party[member];
            c.HitPoints += amount;
            if (c.HitPoints > c.MaxHitPoints) c.HitPoints = c.MaxHitPoints;
        }

        /// <summary>
        /// May member <paramref name="member"/> attack with hand <paramref name="hand"/>: a weapon, missile, spell item or
        /// one of <see cref="ItemTables.AttackItems"/>, or an empty hand (fists) unless the rear-rank rule blocks the member.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/items/use.c", "member_hand_can_attack")]
        [PortedFrom("menzo-code2", "0x00039ce0")]
        public static bool CanAttack(GameState g, int member, int hand)
        {
            int item = g.Party[member].Items[PartyInventory.SlotHand0 + hand];
            bool can = ItemRules.IsWeapon(g, item) || ItemRules.IsThrowable(g, item) || ItemRules.IsHandSpell(g, item)
                || System.Array.IndexOf(g.Items.AttackItems, item) >= 0;
            if (!can && item == -1) can = ItemRules.MemberCanAct(g, member);
            return can;
        }

        /// <summary>
        /// Can hand <paramref name="hand"/> (0 main, 1 off hand) of member <paramref name="who"/> be used now? The item must
        /// suit the member's classes; dead, held or paralysed members use none; a spell item or an empty hand needs the
        /// rear-rank rule; a hand with a cooldown is not usable. With two weapons: a two-handed one blocks both; only
        /// fighters, rangers, thieves and paladins wield two (two daggers always), and then the heavier weapon is blocked
        /// (the rules for unequal grips differ by the order of the hands, as in the original). A spell item of
        /// <see cref="ItemTables.RearRankItems"/> beside another kind of item keeps the answer for its classes; the two
        /// blades of one companion (<see cref="ItemTables.PairedBlades"/>) are both usable whenever the member can act.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/items/use.c", "member_hand_usable")]
        [PortedFrom("menzo-code2", "0x00039d80")]
        [OriginalBug("B084", "for a hand other than 0 or 1 the result was left unassigned", "such a hand is not usable", "src/game/items/use.c:281-283")]
        [OriginalBug("DF-E270", "Menzoberranzan blocked the two blades in the rear rank of a dungeon even when nobody in front could act any more",
                     "owner, 22 December 2026: fixed - the rear rank's own rule decides, as for an empty hand", "0x00039d80")]
        [OriginalBug("DF-E271", "Menzoberranzan showed the hands with the two blades as usable though the member was dead, held or paralysed; the click then did nothing",
                     "session, confirmed by the owner, 22 December 2026: the status blocks them as it blocks every hand", "0x00039d80")]
        [OriginalBug("DF-E719", "with two empty hands or two spell items the status was not asked, and a single spell item set its hand to usable after it was: a paralysed member of the front rank still struck (the fork's find, in all three games)",
                     "Thomas, 23.12.2026: fixed - the status blocks both hands whatever they hold", "src/game/items/use.c:220-234, 0x00039d80, prophet-code2 0x00045164")]
        public static bool Usable(GameState g, int who, int hand)
        {
            var c = g.Party[who];
            if ((c.Status & (g.Items.StatusUsesNothing | g.Items.StatusNoHands)) != 0) return false;     // DF-E719
            int item0 = c.Items[PartyInventory.SlotHand0], item1 = c.Items[PartyInventory.SlotHand1];
            bool usable0 = ItemRules.CanUseItem(g, who, item0, out int weapon0);
            bool usable1 = ItemRules.CanUseItem(g, who, item1, out int weapon1);
            if (item0 == -1 && item0 == item1)
            {
                if (!ItemRules.MemberCanAct(g, who)) { usable0 = false; usable1 = false; }
            }
            else if (ItemRules.IsHandSpell(g, item0) && ItemRules.IsHandSpell(g, item1))
            {
                usable1 = usable0 = true;
                if (!ItemRules.MemberCanAct(g, who)) { usable0 = false; usable1 = false; }
            }
            else
            {
                if (item0 == -1 && !ItemRules.MemberCanAct(g, who)) usable0 = false;
                if (item1 == -1 && !ItemRules.MemberCanAct(g, who)) usable1 = false;
                if (RankDecides(g, item0)) usable0 = ItemRules.MemberCanAct(g, who);
                if (RankDecides(g, item1)) usable1 = ItemRules.MemberCanAct(g, who);
                if (weapon0 != 0 && weapon1 != 0)
                {
                    var it0 = Type(g, item0);
                    var it1 = Type(g, item1);
                    bool twoWeapons = ItemRules.HasClass(g, who, ItemRules.ClassFighter) || ItemRules.HasClass(g, who, ItemRules.ClassRanger)
                                   || ItemRules.HasClass(g, who, ItemRules.ClassThief) || ItemRules.HasClass(g, who, ItemRules.ClassPaladin);
                    if (g.Items.Wields != null && ItemRules.HasClass(g, who, ItemRules.ClassCleric)) twoWeapons = false;     // 0x000454f4
                    bool twoDaggers = ItemRules.IsDagger(g, item0) && ItemRules.IsDagger(g, item1);
                    if (it0.Grip == ItemRules.TwoHanded || it1.Grip == ItemRules.TwoHanded) { usable0 = false; usable1 = false; }
                    else if (!twoWeapons)
                    {
                        if (it1.Weight >= it0.Weight) usable1 = false;
                        else usable0 = false;
                    }
                    else if (!twoDaggers)
                    {
                        if (it0.Grip == it1.Grip && ShortBladeBeside(g, who, item0, item1, ref usable0, ref usable1)) { }
                        else if (it0.Grip == it1.Grip)
                        {
                            if (it1.Weight >= it0.Weight) usable1 = false;
                            else usable0 = false;
                        }
                        else if (it0.Grip > it1.Grip)
                        {
                            if (it1.Weight >= it0.Weight) usable1 = false;
                        }
                        else if (it0.Weight == it1.Weight) usable0 = false;
                    }
                    if (it0.Grip == it1.Grip && HoldsPairedBlades(g, c)) usable0 = usable1 = ItemRules.MemberCanAct(g, who);
                }
                else if (weapon0 != 0)
                {
                    if (Type(g, item0).Grip == ItemRules.TwoHanded) usable1 = false;
                }
                else if (weapon1 != 0)
                {
                    if (Type(g, item1).Grip == ItemRules.TwoHanded) usable0 = false;
                }
            }
            if (c.HandCooldown[0] != 0) usable0 = false;
            if (c.HandCooldown[1] != 0) usable1 = false;
            if (System.Array.IndexOf(g.Items.NotUsedBy, (item0, c.Race)) >= 0) usable0 = false;
            if (System.Array.IndexOf(g.Items.NotUsedBy, (item1, c.Race)) >= 0) usable1 = false;
            bool result = false;   // B084: the original left it unassigned for a hand other than 0 and 1
            if (hand == 0) result = usable0;
            if (hand == 1) result = usable1;
            return result;
        }

        /// <summary>
        /// Two weapons of one grip, at least one of them a short blade: with one of them both hands stay as they are, with two
        /// the second is blocked. A thief who is no fighter gets both only with another weapon a thief may wield.
        /// </summary>
        [PortedFrom("prophet-code2", "0x00045164, 0x000449c8")]
        [OriginalBug("DF-E355", "the rule set both hands to usable: a short sword beside another weapon lifted paralysis, the class's ban and the rear rank's",
                     "Thomas, 22.12.2026: it only keeps the second hand from being blocked", "0x0004549e")]
        static bool ShortBladeBeside(GameState g, int who, int item0, int item1, ref bool usable0, ref bool usable1)
        {
            bool short0 = System.Array.IndexOf(g.Items.ShortBlades, item0) >= 0, short1 = System.Array.IndexOf(g.Items.ShortBlades, item1) >= 0;
            if (!short0 && !short1) return false;
            bool onlyThief = ItemRules.HasClass(g, who, ItemRules.ClassThief) && !ItemRules.HasClass(g, who, ItemRules.ClassFighter);
            if (short0 != short1 && (!onlyThief || ItemRules.ThiefMayWield(g, short0 ? item1 : item0))) return true;
            if (short0) usable1 = false;
            else usable0 = false;
            return true;
        }

        // A spell item whose hand the rank rule alone decides on.
        static bool RankDecides(GameState g, int item) => ItemRules.IsHandSpell(g, item) && System.Array.IndexOf(g.Items.RearRankItems, item) < 0;

        // Whether the member is the companion with the two blades and holds both, in either order.
        [NotOriginal(NotOriginalKind.Addition, "session, 22 December 2026: the original knows the companion by its name; here by race, first class and the companion's status bit")]
        static bool HoldsPairedBlades(GameState g, Character c)
        {
            var p = g.Items.PairedBlades;
            if (p == null || c.Race != p.Race || c.ClassIds[0] != p.FirstClass || (c.Status & p.StatusBit) == 0) return false;
            int item0 = c.Items[PartyInventory.SlotHand0], item1 = c.Items[PartyInventory.SlotHand1];
            return item0 == p.BladeA && item1 == p.BladeB || item0 == p.BladeB && item1 == p.BladeA;
        }
    }
}
