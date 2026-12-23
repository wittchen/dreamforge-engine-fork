// SPDX-License-Identifier: GPL-3.0-only
// Strahd's rules for the figures and the party as levels are entered and left (revenloft-re src/game/level/load.c,
// src/game/party/move.c): which figures are present by the hour and the story's quest flags, the possessed members'
// lines, what arriving in a level starts, the companions who leave, and the way into the finale.
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Simulation;
using static DreamForge.Games.StrahdParty;

namespace DreamForge.Games
{
    public static class StrahdWorld
    {
        /// <summary>
        /// Every member who is possessed and not gone loses state 0x40; outside the safe levels (which depend on quest
        /// flag 0x37) it says one of four lines (0x15f + a random 0-3) with its voice (0x32 + the same number) and gets
        /// state 0x40 again.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/level/load.c", "story_possessed_speaks")]
        public static IEnumerable<Request> PossessedSpeaks(GameState g)
        {
            for (int member = 0; member < 4; member++)
            {
                var m = g.Party[member];
                if (m == null || (m.Status & Gone) != 0 || (m.Status & Possessed) == 0) continue;
                m.Status &= ~State40;
                int l = g.Level;
                bool safe = g.TestQuestFlag(0x37) != 0
                    ? l == 0x15 || l == 0x14 || l == 10 || l == 0xb || l == 6 || l == 7 || l == 0x12 || l == 8 || l == 0xf
                    : l == 0x15 || l == 0x14 || l == 10 || l == 0xb || l == 0xc || l == 0x18 || l == 5 || l == 0x12 || l == 8 || l == 0xf;
                if (safe) continue;
                int voice = g.Random.Next() * 4 >> 15;
                yield return Request.Call(Say(g, member, voice + 0x15f, voice + 0x32));     // g_speech_voice = voice + 0x32
                m.Status |= State40;
            }
        }

        /// <summary>
        /// After the possessed members' lines, each figure of the level is present unless it is a dead hostile, a type
        /// that keeps away by day (5:00 to 20:59) in its level, or one the story's quest flags have moved on, killed or not
        /// yet brought; type 0x4e becomes type 1 with new hit points once quest flag 0x25 is set.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/level/load.c", "level_set_monster_presence")]
        public static IEnumerable<Request> SetPresence(GameState g)
        {
            yield return Request.Call(PossessedSpeaks(g));
            int level = g.Level, hour = g.Clock.TimeOfDay >> 16;
            bool day = hour > 4 && hour < 0x15;
            foreach (var m in g.Here.Monsters)
            {
                m.Absent = false;
                bool absent = StrahdHooks.IsHostileType(m.Type) && (short)m.Hp <= 0;
                switch (m.Type)
                {
                    case 0: if ((level == 0x12 || level == 0x1f) && day) absent = true; break;
                    case 6: if ((level == 0x19 || level == 0x1a) && day) absent = true; break;
                    case 0x11: if (level == 0x12 && day) absent = true; break;
                    case 0x15: case 0x50: if (level == 0x18 && day) absent = true; break;
                    case 0x18: case 0x1a: if (level == 0xb && day) absent = true; break;
                    case 8: if (!Q(g, 0x3a)) absent = true; break;
                    case 0xf: if (Q(g, 0x28) && Q(g, 0x29)) absent = true; break;
                    case 0x22: if (Q(g, 0x1d)) absent = true; break;
                    case 0x24: if (Q(g, 0x1e)) absent = true; break;
                    case 0x26: if (Q(g, 0x8) || Q(g, 0x13)) absent = true; break;
                    case 0x27: if (Q(g, 0xe) || Q(g, 0xd) || Q(g, 0x18)) absent = true; break;
                    case 0x28: if (!Q(g, 0xe) || Q(g, 0xd) || Q(g, 0x18)) absent = true; break;
                    case 0x29: if (Q(g, 0x2c)) absent = true; break;
                    case 0x2c: if (Q(g, 0x6) || Q(g, 0x11) || !Q(g, 0x30)) absent = true; break;
                    case 0x2d: if (Q(g, 0x4) || Q(g, 0xf) || Q(g, 0x19)) absent = true; break;
                    case 0x2e: if (Q(g, 0x7) || Q(g, 0x12) || Q(g, 0x1b)) absent = true; break;
                    case 0x2f: if (Q(g, 0x7) || Q(g, 0x12) || !Q(g, 0x1b)) absent = true; break;
                    case 0x30: if (Q(g, 0x9) || Q(g, 0x45) || Q(g, 0x14)) absent = true; break;
                    case 0x31: if (Q(g, 0xa) || Q(g, 0x15) || Q(g, 0x23)) absent = true; break;
                    case 0x33: if (Q(g, 0x2d)) absent = true; break;
                    case 0x34: if (Q(g, 0x2f)) absent = true; break;
                    case 0x35: if (Q(g, 0x2e)) absent = true; break;
                    case 0x36: if (Q(g, 0x2f) || !Q(g, 0x39)) absent = true; break;
                    case 0x37: if (Q(g, 0x27)) absent = true; break;
                    case 0x39: if (Q(g, 0x2c)) absent = true; break;
                    case 0x2a: case 0x3a: if (!Q(g, 0x2c)) absent = true; break;
                    case 0x3d: if (Q(g, 0xc) || Q(g, 0x17)) absent = true; break;
                    case 0x3f: if (Q(g, 0x5) || Q(g, 0x10) || Q(g, 0x1c)) absent = true; break;
                    case 0x40: if (Q(g, 0xb) || Q(g, 0x16)) absent = true; break;
                    case 0x42: if (!Q(g, 0x1e)) absent = true; break;
                    case 0x43: if (Q(g, 0x4) || Q(g, 0xf) || !Q(g, 0x19)) absent = true; break;
                    case 0x44: if (Q(g, 0xa) || Q(g, 0x15) || !Q(g, 0x23)) absent = true; break;
                    case 0x45: if (Q(g, 0x5) || Q(g, 0x10) || !Q(g, 0x1c)) absent = true; break;
                    case 0x46: if (!Q(g, 0x1d)) absent = true; break;
                    case 0x47: if (Q(g, 0x2f) || !Q(g, 0x39)) absent = true; break;
                    case 0x4e:
                        if (Q(g, 0x25))
                        {
                            m.Type = 1;
                            m.Flags = 0x10000000;
                            m.Hp = (short)Dice.Roll(g.Random, g.TypeNumbered(1).HitDice, 8, 0, 0);
                        }
                        break;
                    case 0x52: if (Q(g, 0x14) || Q(g, 0x9)) absent = true; break;
                }
                if (absent) m.Absent = true;
            }
            g.FiguresChanged++;
        }

        static bool Q(GameState g, int flag) => g.TestQuestFlag(flag) != 0;

        /// <summary>
        /// Arriving in a level: the story event of levels 0x17, 0x15 and 0xb; on level 8 with quest flag 0x20 the
        /// possession (and the flag cleared); coming from level 6 into 0xa quest flag 0xc2 and the secret door at
        /// (0x31, 0x5e) open, from level 6 anywhere quest flag 0xd1 with all fifteen pieces, else story event 0x51;
        /// arriving in level 0xc story event 0xe.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/level/load.c", "level_arrival_events")]
        [PortedFrom("revenloft-re", "src/game/level/load.c", "level_enter")]
        [PortedFrom("revenloft-re", "src/game/level/load.c", "level_arrival_quests")]
        public static IEnumerable<Request> Arrive(GameState g, int level, int oldLevel)
        {
            if (level == 0x17) g.PendingStoryEvent = 4;
            if (level == 0x15) g.PendingStoryEvent = 0xc;
            if (level == 0xb) g.PendingStoryEvent = 0x3d;
            if (level == 8 && Q(g, 0x20))
            {
                yield return Request.Call(StrahdStory.PossessMember(g));
                g.ClearQuestFlag(0x20);
            }
            if (oldLevel == 6)
            {
                if (level == 0xa)
                {
                    g.SetQuestFlag(0xc2);
                    TriggerScripts.OpenDoorFixture(g, 0x31, 0x5e);
                }
                if (HasAllItemPieces(g)) g.SetQuestFlag(0xd1);
                else g.PendingStoryEvent = 0x51;
            }
            if (level == 0xc) g.PendingStoryEvent = 0xe;
        }

        /// <summary>After a teleport: leaving level 5 Vladislav leaves, arriving in level 0xb Irmgarde.</summary>
        [PortedFrom("revenloft-re", "src/game/party/move.c", "party_teleport")]
        public static IEnumerable<Request> Teleported(GameState g, int oldLevel)
        {
            if (oldLevel == 5 && g.Level != 5) yield return Request.Call(VladislavLeaves(g));
            if (g.Level == 0xb && oldLevel != 0xb) yield return Request.Call(IrmgardeLeaves(g));
        }

        /// <summary>Vladislav, when he is in the party, says farewell (line 0x2fb), drops his pack and leaves; quest flag 0xc is cleared.</summary>
        [PortedFrom("revenloft-re", "src/game/party/move.c", "story_vladislav_leaves")]
        public static IEnumerable<Request> VladislavLeaves(GameState g)
        {
            int slot = FindNpc(g, "VLADISLAV");
            if (slot != -1)
            {
                yield return Request.Call(Say(g, slot, 0x2fb));
                Part(g, slot);
                g.ClearQuestFlag(0xc);
                Leave(g, slot);
            }
            yield return Request.Call(CombatFlow.CheckAllDown(g));
        }

        /// <summary>Irmgarde, when she is in the party and alive, drops her pack and leaves (story event 0x49); quest flag 9 is cleared.</summary>
        [PortedFrom("revenloft-re", "src/game/party/move.c", "story_irmgarde_leaves")]
        public static IEnumerable<Request> IrmgardeLeaves(GameState g)
        {
            int slot = FindNpc(g, "IRMGARDE");
            if (slot != -1 && (g.Party[slot].Status & 0xFFFF) < Dead)
            {
                g.PendingStoryEvent = 0x49;
                Part(g, slot);
                g.ClearQuestFlag(9);
                Leave(g, slot);
            }
            yield return Request.Call(CombatFlow.CheckAllDown(g));
        }

        /// <summary>
        /// The ending: the party at the gate (cell 0x26, 0x37, facing 90) of level 0x18, story event 0x12; Vladislav,
        /// Irmgarde (alive) and Tatian leave the party with their quest flags (Tatian sets story event 0x11).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/party/move.c", "story_finale_enter")]
        [OriginalBug("DF-E730", "when the hand whose turn it was belonged to a companion who left here, the next click on a figure still struck with it (the fork's find)",
                     "Thomas, 23.12.2026: fixed - the turn goes to the next hand that can strike", "src/game/party/move.c:112-160")]
        public static IEnumerable<Request> EnterFinale(GameState g)
        {
            g.PartyX = 0x26 << 16 | PartyMotion.CellCentre;
            g.PartyY = 0x37 << 16 | PartyMotion.CellCentre;
            g.Facing = 90;
            yield return Request.Call(LevelEntry.Enter(g, 0x18));
            g.PendingStoryEvent = 0x12;
            int vladislav = FindNpc(g, "VLADISLAV"), irmgarde = FindNpc(g, "IRMGARDE"), tatian = FindNpc(g, "TATIAN");
            for (int i = 0; i < 4; i++)
            {
                if (i == vladislav)
                {
                    Part(g, i);
                    g.ClearQuestFlag(0xc);
                    g.SetQuestFlag(0x17);
                    g.Party[i].Status = Gone;
                    if (Q(g, 0x47))
                    {
                        g.ClearQuestFlag(8);
                        g.SetQuestFlag(0x13);
                    }
                }
                if (i == irmgarde && (g.Party[i].Status & 0xFFFF) < Dead)
                {
                    Part(g, i);
                    g.ClearQuestFlag(9);
                    g.SetQuestFlag(0x14);
                    g.Party[i].Status = Gone;
                }
                if (i == tatian)
                {
                    g.PendingStoryEvent = 0x11;
                    Part(g, i);
                    g.ClearQuestFlag(8);
                    g.SetQuestFlag(0x13);
                    g.Party[i].Status = Gone;
                }
            }
            HandUse.SettleHand(g);      // DF-E730
            yield return Request.Call(CombatFlow.CheckAllDown(g));
        }
    }
}
