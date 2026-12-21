// SPDX-License-Identifier: GPL-3.0-only
// Strahd's Possession's own numbers around the conversations (revenloft-re src/game/script/dialogue.c): the ten named
// companions and their farewells, the figures op 22 sends away, the conversations with their own music rules, the
// member who cannot be dropped, the dissolving fixture and the consequences of five conversations. The interpreter,
// the screen and the companions' rules are the simulation's; it asks here through IStoryHooks.
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public static class StrahdConversations
    {
        /// <summary>A named companion: its name, its farewell (a line of the game's strings) and the farewell's voice.</summary>
        public readonly struct NamedCompanion
        {
            public readonly string Name;
            public readonly int Farewell, Voice;
            public NamedCompanion(string name, int farewell, int voice) { Name = name; Farewell = farewell; Voice = voice; }
        }

        /// <summary>
        /// The scripted reply to voice <paramref name="voice"/> of conversation <paramref name="conversation"/>: 10 after
        /// voice 2 in conversation 9, 2 after voice 0 in conversation 0x17, else none (<see cref="DialogueState.VoiceNone"/>).
        /// Stage "sound", area "effects and voices in the simulation".
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/script/dialogue.c", "dialogue_say_line")]
        public static int ReplyVoice(int conversation, int voice)
        {
            if (conversation == 9) return voice == 2 ? 10 : DialogueState.VoiceNone;
            if (conversation == 0x17 && voice == 0) return 2;
            return DialogueState.VoiceNone;
        }

        /// <summary>The ten companions in the order of their templates (g_named_npc_table).</summary>
        public static readonly NamedCompanion[] Named =
        {
            new NamedCompanion("GLORIANNA", 0x181, 0x43), new NamedCompanion("VELIKA", 0x231, 0x9e), new NamedCompanion("MISCHA", 0x171, 0x3d),
            new NamedCompanion("VUKO", 0x18b, 0x48), new NamedCompanion("TATIAN", 0x136, 0x22), new NamedCompanion("IRMGARDE", 0x198, 0x4f),
            new NamedCompanion("ANSHELM", 0x1a2, 0x54), new NamedCompanion("RYSZARD", 0x23c, 0xa3), new NamedCompanion("VLADISLAV", 0x20f, 0),
            new NamedCompanion("FHALKEN", 0x148, 0x2b),
        };

        /// <summary>
        /// Party slot <paramref name="slot"/> leaves in a conversation: one of the ten named companions, if living, says its
        /// farewell and the game waits for a click; its "in the party" quest flag (4 + n) is cleared, a dead one sets its
        /// "died" flag (0xf + n), and six of them set a story flag (0: 0x19, 1: 0x1c, 2: 0x11, 3: 0x21 and 0x1b, 6: 0x23, 9: 0xe).
        /// Nothing for any other name.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/script/dialogue.c", "npc_leave_farewell")]
        [OriginalBug("DF-E156", "companion 3's farewell set quest flag 0x21, which nothing reads, where its waiting figure (type 0x2f of level 0x14) looks for 0x1b: the figure never came and its " +
                                "conversation 0xd could not happen (PUBLISHABLE_FINDINGS.md F-51); the companion was back where it was first met",
                     "0x1b is set too, so it waits in level 0x14; a farewell saved without it stays as it was (Thomas, 21.12.2026: \"Beheben\")", "src/game/script/dialogue.c:312")]
        public static IEnumerable<Request> Farewell(GameState g, int slot)
        {
            var member = g.Party[slot];
            for (int n = 0; n < Named.Length; n++)
            {
                if (Named[n].Name != member.Name) continue;
                bool dead = (member.Status & StrahdParty.Dead) != 0;
                if (!dead) yield return Request.Call(PartySay.Say(g, slot, Named[n].Farewell, Named[n].Voice));    // g_speech_voice
                g.ClearQuestFlag(n + 4);
                if (dead) g.SetQuestFlag(n + 0xf);
                switch (n)
                {
                    case 0: g.SetQuestFlag(0x19); break;
                    case 1: g.SetQuestFlag(0x1c); break;
                    case 2: g.SetQuestFlag(0x11); break;
                    case 3: g.SetQuestFlag(0x21); g.SetQuestFlag(0x1b); break;     // DF-E156
                    case 6: g.SetQuestFlag(0x23); break;
                    case 9: g.SetQuestFlag(0xe); break;
                }
                yield break;
            }
        }

        /// <summary>The figure type op 22's 0xffff sends away (its hit points stay), and the types of the meant return after 0x29 (B510).</summary>
        public const int HiddenByAll = 0x18, KneelingPriest = 0x29, StandingPriest = 0x2a;

        /// <summary>
        /// Script op 22: every present figure of type <paramref name="word"/> leaves the level (absent, hit points 0);
        /// 0xffff sends away the present figures of type 0x18, whose hit points stay. After 0x29 a loop meant to bring the
        /// figures of type 0x2a back changes nothing (B510).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/script/dialogue.c", "dialogue_hide_monsters")]
        [OriginalBugKept("B510", "plan of the stage, 17.12.2026: built as the original - the loop after type 0x29 clears the absent bit only of the figures of type 0x2a that are present, so none comes back; " +
                                 "no script sends type 0x29 away", "src/game/script/dialogue.c:532-535")]
        public static void HideFigures(GameState g, int word)
        {
            var monsters = g.Here?.Monsters;
            if (monsters == null) return;
            foreach (var m in monsters)
            {
                if (m.Absent) continue;
                if (word == 0xffff)
                {
                    if (m.Type == HiddenByAll) m.Absent = true;
                }
                else if (m.Type == word)
                {
                    m.Hp = 0;
                    m.Absent = true;
                }
            }
            if (word == KneelingPriest)
                foreach (var m in monsters)
                    if (!m.Absent && m.Type == StandingPriest) m.Absent = false;     // B510
            g.FiguresChanged++;
        }

        /// <summary>Op 28 skips the script sounds 3 and 0x88.</summary>
        [PortedFrom("revenloft-re", "src/game/script/dialogue.c", "script_step")]
        public static bool ScriptSoundPlays(int sound) => sound != 3 && sound != 0x88;

        /// <summary>The conversation that leaves the music alone (Strahd's return), and the one whose op 29 does nothing.</summary>
        public const int KeepsMusic = 0x1c, SkipsMusic = 0x1a;

        /// <summary>In conversation 0x1c Irmgarde cannot be dropped.</summary>
        [PortedFrom("revenloft-re", "src/game/script/dialogue.c", "dialogue_choose_member_to_drop")]
        public static bool Stays(GameState g, int conversation, int member) => conversation == KeepsMusic && member == StrahdParty.FindNpc(g, "IRMGARDE");

        /// <summary>After conversation 0x13 with quest flag 0x2e the fixture of type 0x4e dissolves.</summary>
        [PortedFrom("revenloft-re", "src/game/script/dialogue.c", "dialogue_play")]
        public static IEnumerable<Request> Played(GameState g, int conversation)
        {
            if (conversation == 0x13 && g.TestQuestFlag(0x2e) == 1) yield return Request.Call(DissolveFixture(g));
        }

        /// <summary>The fixture that dissolves, and the five floor items it leaves.</summary>
        public const int DissolvingFixture = 0x4e;
        static readonly int[] DissolvedInto = { 0x52, 0x5c, 0x5f, 0x66, 0x69 };

        /// <summary>The first fixture of type 0x4e leaves the level's list; five floor items (0x52, 0x5c, 0x5f, 0x66, 0x69) lie where it stood.</summary>
        [PortedFrom("revenloft-re", "src/game/script/dialogue.c", "story_dissolve_fixture_4e")]
        [OriginalBug("B068", "the fixture count stayed and the move copied two records from behind the list, so the last place held what lay there in memory",
                     "Thomas, 17.12.2026: fixed - the fixture leaves the list, which is one shorter", "src/game/script/dialogue.c:838")]
        public static IEnumerable<Request> DissolveFixture(GameState g)
        {
            var fixtures = g.Here?.Fixtures;
            if (fixtures == null) yield break;
            for (int k = 0; k < fixtures.Count; k++)
            {
                var f = fixtures[k];
                if (f.Type != DissolvingFixture) continue;
                foreach (int item in DissolvedInto)
                    yield return Request.Call(FloorItems.DropChecked(g, FloorItems.PartyDropColumn, item, 0, f.Col, f.Row, false, false));
                fixtures.RemoveAt(k);
                g.FiguresChanged++;
                yield break;
            }
        }

        /// <summary>
        /// The consequences of a conversation: after 0x1f with quest flag 0x3f the wall of cell (0x49, 0x71) is gone; after
        /// 0x14, when it set quest flag 0x26, the party stands in cell (0x3c, 4) of level 6 facing 180 and the music does not
        /// come back; after 0x12 without quest flag 0x2f story event 0x16; after 0x20 with quest flag 0x4e that flag is
        /// cleared, and with 0x4f story event 0x4b; after 0x25 with Irmgarde in the party story event 0x69.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/script/dialogue.c", "dialogue_start_encounter")]
        public static IEnumerable<Request> Ended(GameState g, int conversation, uint[] flagsAtStart, Out<int> musicBack)
        {
            musicBack.Value = 1;
            if (conversation == 0x1f && g.TestQuestFlag(0x3f) != 0)
            {
                g.Here.Data.SetWallType(0x49, 0x71, 0);
                g.WallsChanged++;
            }
            bool wasSet = (flagsAtStart[0x26 / 32] & 1u << 0x26 % 32) != 0;
            if (conversation == 0x14 && !wasSet && g.TestQuestFlag(0x26) == 1)
            {
                g.PartyX = 0x3c << 16 | PartyMotion.CellCentre;
                g.PartyY = 4 << 16 | PartyMotion.CellCentre;
                g.Facing = 0xb4;
                musicBack.Value = 0;
                yield return Request.Call(LevelEntry.Enter(g, 6));
            }
            if (conversation == 0x12 && g.TestQuestFlag(0x2f) == 0) g.PendingStoryEvent = 0x16;
            if (conversation == 0x20 && g.TestQuestFlag(0x4e) == 1)
            {
                g.ClearQuestFlag(0x4e);
                if (g.TestQuestFlag(0x4f) == 1) g.PendingStoryEvent = 0x4b;
            }
            if (conversation == 0x25 && StrahdParty.FindNpc(g, "IRMGARDE") != -1) g.PendingStoryEvent = 0x69;
        }
    }
}
