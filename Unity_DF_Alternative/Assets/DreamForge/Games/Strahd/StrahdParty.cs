// SPDX-License-Identifier: GPL-3.0-only
// The party as Strahd's story rules ask about it (revenloft-re src/game/party/party.c, src/game/script/dialogue.c):
// the status bits of a member, a random member able to act, the first member meeting a story condition, a companion by
// name, a member's spoken line, the items the dialogues give, take and count. What needs the combat rules stands here as a
// marked placeholder.
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public static class StrahdParty
    {
        // Status bits of a member (include/chars.h).
        public const int State40 = 0x40, Guest = 0x80, Possessed = 0x100, Paralysed = 0x1000, State2000 = 0x2000, Dead = 0x4000, Gone = 0x8000,
                         CannotAct = 0xF240, Down = 0xD040;
        const int Size = 4;

        /// <summary>The status word of member <paramref name="i"/>; an empty slot counts as gone.</summary>
        [NotOriginal(NotOriginalKind.Addition, "before a save is read the party has no records: an empty slot reads as gone")]
        public static int Status(GameState g, int i) => g.Party[i]?.Status ?? Gone;

        /// <summary>
        /// A random member able to act, preferring members who are not companions: from a random start the first such
        /// member, else from there the first who can act.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/party/party.c", "party_random_able_member")]
        [OriginalBug("B080", "the loop never ended when nobody could act", "-1 (nobody); the caller says nothing", "src/game/party/party.c:43")]
        public static int RandomAbleMember(GameState g)
        {
            int start = g.Random.Next() * 4 >> 15, member = start;
            do
            {
                if ((Status(g, member) & Guest) == 0 && (Status(g, member) & CannotAct) == 0) break;
                member = (member + 1) % Size;
            } while (member != start);
            for (int tried = 0; (Status(g, member) & CannotAct) != 0; member = (member + 1) % Size)
                if (++tried == Size) return -1;
            return member;
        }

        /// <summary>
        /// The first member able to act who meets story condition <paramref name="condition"/>, or -1: 0-5 an alignment,
        /// 6-17 a high (above 16) or low (below 10) ability, 18-24 a race, 25-30 a class, 31-32 a sex, 34 a companion.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/party/party.c", "party_find_by_condition")]
        public static int FindByCondition(GameState g, int condition)
        {
            for (int i = 0; i < Size; i++)
            {
                if ((Status(g, i) & CannotAct) != 0) continue;
                if (Meets(g.Party[i], Status(g, i), condition)) return i;
            }
            return -1;
        }

        // Alignments, abilities, races and classes as numbered in include/chars.h.
        static readonly int[] ConditionAlignment = { 0, 2, 4, 1, 3, 5 };                 // LG, NG, CG, LN, TN, CN
        static readonly int[] ConditionAbility = { 5, 5, 0, 0, 3, 3, 1, 1, 2, 2, 4, 4 }; // CHA, STR, INT, DEX, CON, WIS: high, low

        static bool Meets(Formats.Character c, int status, int condition)
        {
            if (condition == 34) return (status & Guest) != 0;
            if (condition >= 0 && condition <= 5) return c.Alignment == ConditionAlignment[condition];
            if (condition >= 6 && condition <= 17)
            {
                int ability = c.Ability[ConditionAbility[condition - 6]];
                return condition % 2 == 0 ? ability > 16 : ability < 10;
            }
            switch (condition)
            {
                case 18: return c.Race == 0;
                case 19: return c.Race == 5;
                case 20: return c.Race == 1;
                case 21: return c.Race == 4;
                case 22: return c.Race == 3;
                case 23: return c.Race == 2;
                case 24: return c.Race != 0 && c.Race != 1;
                case 31: return c.Sex == 0;
                case 32: return c.Sex == 1;
                case 27: return c.ClassIds[0] == 1;
                case 25: return HasClass(c, 0);
                case 26: return HasClass(c, 2);
                case 30: return HasClass(c, 5);
                case 29: return HasClass(c, 3);
                case 28: return HasClass(c, 4);
                default: return false;
            }
        }

        static bool HasClass(Formats.Character c, int cls) => c.ClassIds[0] == cls || c.ClassIds[1] == cls || c.ClassIds[2] == cls;

        /// <summary>The slot of the companion called <paramref name="name"/>, -1 when there is none.</summary>
        [PortedFrom("revenloft-re", "src/game/script/dialogue.c", "party_find_npc")]
        public static int FindNpc(GameState g, string name)
        {
            for (int i = 0; i < Size; i++)
                if (g.Party[i] != null && g.Party[i].Name == name && (g.Party[i].Status & Guest) != 0) return i;
            return -1;
        }

        /// <summary>Member <paramref name="member"/> says line <paramref name="line"/> of the game's strings and the game waits for a click (<see cref="PartySay.Say"/>).</summary>
        public static IEnumerable<Request> Say(GameState g, int member, int line) => PartySay.Say(g, member, line);

        /// <summary>The game ends when every member is gone, dead, paralysed or in state 0x40: a placard stands in for the defeat.</summary>
        [PortedFrom("revenloft-re", "src/game/combat/combat.c", "party_check_all_down")]
        [NotOriginal(NotOriginalKind.Placeholder, "game_over_sequence comes with combat: a placard stands in for it and the game goes on")]
        public static IEnumerable<Request> CheckAllDown(GameState g)
        {
            for (int i = 0; i < Size; i++)
                if ((Status(g, i) & Down) == 0) yield break;
            yield return Request.Call(Placard.Show(g, DefeatPlacard));
        }

        /// <summary>The placard of the defeat.</summary>
        public const string DefeatPlacard = "Defeat";

        /// <summary>Member <paramref name="member"/> takes <paramref name="damage"/> points.</summary>
        [PortedFrom("revenloft-re", "src/game/combat/combat.c", "combat_damage_member")]
        [NotOriginal(NotOriginalKind.Placeholder, "the damage comes with combat (combat_member_absorb_damage): the hit points stay")]
        public static void Damage(GameState g, int member, int damage) { }

        /// <summary>Does the party hold an item of type <paramref name="type"/> (in the hand, a slot or a container)?</summary>
        [PortedFrom("revenloft-re", "src/game/ui/inventory.c", "party_has_item")]
        public static bool HasItem(GameState g, int type) => PartyInventory.HasItem(g, type);

        /// <summary>The coin the dialogues count (item type 0x75) and how many of it make all pieces.</summary>
        public const int Piece = 0x75, AllPieces = 0xF;

        /// <summary>Does the party hold all fifteen pieces (item type 0x75), the held item counting once?</summary>
        [PortedFrom("revenloft-re", "src/game/script/dialogue.c", "party_has_all_item_pieces")]
        public static bool HasAllItemPieces(GameState g) => PartyInventory.CountItem(g, Piece) == AllPieces;

        /// <summary>The item a member keeps when it drops its pack.</summary>
        public const int KeptOnDrop = 0xA6;

        /// <summary>Member <paramref name="slot"/> drops what it carries at the party, all but item 0xA6.</summary>
        [PortedFrom("revenloft-re", "src/game/script/dialogue.c", "party_drop_pack")]
        public static void DropPack(GameState g, int slot) => PartyInventory.DropPack(g, slot, KeptOnDrop);

        /// <summary>
        /// The party gets an item of type <paramref name="type"/>: 0x90 becomes 0x94; 0x78 and 0x9B are given only once
        /// (quest flags 0x58, 0x59); then onto the cursor, into a free pack slot or onto the floor.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/script/dialogue.c", "party_give_item")]
        public static void GiveItem(GameState g, int type)
        {
            if (type == 0x90) type = 0x94;
            if (type == 0x78)
            {
                if (g.TestQuestFlag(0x58) == 1) return;
                g.SetQuestFlag(0x58);
            }
            if (type == 0x9B)
            {
                if (g.TestQuestFlag(0x59) == 1) return;
                g.SetQuestFlag(0x59);
            }
            PartyInventory.Give(g, type);
        }

        /// <summary>
        /// Companion <paramref name="slot"/> leaves the party for good: its items are cleared, its record kept as the
        /// companion's template, the slot marked gone.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/party/move.c", "story_vladislav_leaves, story_irmgarde_leaves")]
        [NotOriginal(NotOriginalKind.Placeholder, "npc_store_template and the 0xff fill of the record come with the conversations: the slot keeps its record, " +
                                                  "marked gone, with its items cleared")]
        public static void Leave(GameState g, int slot)
        {
            var c = g.Party[slot];
            for (int k = 0; k < c.Items.Length; k++) c.Items[k] = -1;
            c.Status = Gone;
        }
    }
}
