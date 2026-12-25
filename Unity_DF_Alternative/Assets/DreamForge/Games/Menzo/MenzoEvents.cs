// SPDX-License-Identifier: GPL-3.0-only
// Menzoberranzan's story events: the party's remarks on what it meets, most of them once, and the figures it can talk to or
// fight. The lines are the game's own strings; here stand only their numbers.
using System;
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public static class MenzoEvents
    {
        /// <summary>The first line of the remarks and of the talks before a fight in the game's strings (INIT entries 37 and 41), and the first quest flag of the remarks said once.</summary>
        const int RemarkLines = MenzoInventoryLayout.PlayText + 0x80, TalkLines = 1056, SaidFlags = 0x80;
        /// <summary>The condition anyone meets, and the number of a remark that may come again.</summary>
        const int Anyone = 0x21, Again = -1;

        /// <summary>The event of the engine's own for a remark that waits until the inventory is closed.</summary>
        [NotOriginal(NotOriginalKind.Addition, "the original says it over the inventory")]
        internal const int HelmJoined = 0x100;

        /// <summary>
        /// Unless it has been said (flag 0x80 + <paramref name="once"/>; -1: it may come again) the first of
        /// <paramref name="lines"/> whose condition a member able to act meets is said by that member; then it counts as said.
        /// </summary>
        [PortedFrom("menzo-code2", "0x000349f4, 0x000347cc")]
        public static IEnumerable<Request> Remark(GameState g, int once, params (int Condition, int Line)[] lines)
        {
            if (once == Again || g.TestQuestFlag(SaidFlags + once) == 0)
            {
                var (member, line) = DialogueRules.Choose(g, lines);
                if (member != -1) yield return Request.Call(PartySay.Say(g, member, line < TalkLines ? line + RemarkLines : line));
            }
            if (once != Again) g.SetQuestFlag(SaidFlags + once);
        }

        static IEnumerable<Request> Remark(GameState g, int once, int line) => Remark(g, once, (Anyone, line));

        /// <summary>Runs the event that waits, if any.</summary>
        [PortedFrom("menzo-code2", "0x00034bf0")]
        public static IEnumerable<Request> Dispatch(GameState g)
        {
            int e = g.PendingStoryEvent;
            g.PendingStoryEvent = 0;
            bool Flag(int n) => g.TestQuestFlag(n) != 0;
            switch (e)
            {
                case 1: return Remark(g, 1, (0x13, 0), (0x1c, 1), (0x17, 2), (Anyone, 3));
                case 2: return Remark(g, 2, 4);
                case 3: return Remark(g, 3, (0x13, 5), (0x15, 6), (0x17, 7), (Anyone, 8));
                case 4: return Remark(g, 4, 9);
                case 5: return Remark(g, 5, 0xa);
                case 6: return Remark(g, 6, (0x1a, 0xb), (0x1e, 0xc), (Anyone, 0xd));
                case 7: return Flag(SaidFlags + 7) ? null : Twice(g);
                case 8: return Remark(g, 8, 0x10);
                case 9: return Flag(0x22) ? Remark(g, 9, 0x11) : null;
                case 0xa: return Remark(g, Again, 0x12);
                case 0xb: return Remark(g, 0xb, 0x13);
                case 0xc: return Remark(g, Again, 0x14);
                case 0xd: return Remark(g, Again, 0x15);
                case 0xe: return Remark(g, 0xe, 0x16);
                case 0xf: return Remark(g, 0xf, 0x17);
                case 0x10: return Flag(0x16) ? null : Remark(g, Again, 0x18);
                case 0x11: return Remark(g, Again, 0x19);
                case 0x12: return Remark(g, 0x12, PartyInventory.HasItem(g, 0x147) ? 0x1b : Flag(0x3d) ? 0x1c : 0x1a);
                case 0x13: return Remark(g, Again, 0x1d);
                case 0x14: return Remark(g, Again, 0x1e);
                case 0x15: return PartyInventory.HasItem(g, 0x8b) || PartyInventory.HasItem(g, 0x76) ? null : Remark(g, 0x15, 0x22);
                case 0x16: return Remark(g, 0x16, 0x23);
                case 0x17: return Remark(g, Again, Flag(0x4f) ? 0x25 : 0x24);
                case 0x18: return Remark(g, 0x18, 0x26);
                case 0x1a: return Remark(g, 0x1a, 0x28);
                case 0x1b: return Remark(g, 0x1b, 0x29);
                case 0x1c: return Remark(g, 0x1c, (0x13, 0x2a));
                case 0x1d: return Remark(g, 0x1d, 0x2b);
                case 0x1e: return Remark(g, 0x1e, 0x2c);
                case 0x1f: return Remark(g, 0x1f, 0x2d);
                case 0x20: return Remark(g, 0x20, Flag(0x51) ? 0x2f : 0x2e);
                case 0x21: return Remark(g, 0x21, 0x30);
                case 0x22: return Remark(g, 0x22, 0x31);
                case 0x23: return Remark(g, 0x23, 0x32);
                case 0x24: return Remark(g, 0x24, 0x33);
                case 0x25: return Remark(g, 0x25, 0x34);
                case 0x26: return Remark(g, 0x26, 0x36);
                case 0x28: return Remark(g, 0x28, 0x39);
                case 0x29: return Remark(g, 0x29, 0x3a);
                case 0x2a: return Remark(g, Again, 0x3c);
                case 0x3e: return Remark(g, Again, 0x3d);
                case 0x3f:
                case 0x40:
                case 0x41: return Remark(g, Again, (0x1e, e - 1), (Anyone, e - 1));
                case HelmJoined: return Remark(g, 0x27, 0x37);
                default: return null;
            }
        }

        static IEnumerable<Request> Twice(GameState g)
        {
            yield return Request.Call(Remark(g, 7, 0xe));
            yield return Request.Call(Remark(g, Again, 0xf));
        }

        /// <summary>Nobody wants to rest before the first task is done: <paramref name="refused"/> gets 1 and someone says so.</summary>
        [PortedFrom("menzo-code2", "0x00014df8")]
        public static IEnumerable<Request> Rest(GameState g, Out<int> refused)
        {
            if (g.TestQuestFlag(0x16) != 0 || g.TestQuestFlag(0x34) != 0) yield break;
            refused.Value = 1;
            yield return Request.Call(Remark(g, Again, 0x35));
        }

        internal static IEnumerable<Request> RemarkOfScene1E(GameState g) => Remark(g, 0x19, 0x27);

        /// <summary>The number of the remark on an item left behind, the next after those the game counts (flag 0xaa): neither the program nor a script or trigger of the game names it.</summary>
        const int SaidItemLeft = 0x2a;

        [PortedFrom("menzo-code2", "0x00026e68")]
        [OriginalBug("DF-E686", "this remark and the one on item 0x156 shared a flag, so whoever had heard one never heard the other",
                     "Thomas, 23.12.2026: it has a flag of its own; the original, given such a save, may say this one again", "0x00026e68, 0x00034bf0")]
        public static IEnumerable<Request> ItemLeft(GameState g) => Remark(g, SaidItemLeft, 0x38);

        /// <summary>The halfling feels the stone when the party comes near it, once.</summary>
        [PortedFrom("menzo-code2", "0x00043af8")]
        [OriginalBug("DF-E404", "the companion's remark on the stone near by never came: the level it belongs to was compared with the number of the cell the party stands in, and near meant near in one direction only",
                     "it comes, once, in that level, with the stone at most ten cells away in both directions (Thomas, 22 December 2026)", "0x00043af8")]
        public static IEnumerable<Request> StoneNear(GameState g)
        {
            const int level = 0x21, saidFlag = 0x56, stone = 0x17b, cells = 10, line = 0x22b, voice = 0x53;
            if (g.Level != level || g.Here == null || g.TestQuestFlag(saidFlag) != 0) yield break;
            int slot = MenzoConversations.Find(g, MenzoConversations.Halfling);
            if (slot < 0 || (g.Party[slot].Status & ItemRules.StatusDead) != 0) yield break;
            if (!g.Here.FloorItems.Exists(i => i.Type == stone && Math.Abs((i.Col >> 16) - (g.PartyX >> 16)) <= cells && Math.Abs((i.Row >> 16) - (g.PartyY >> 16)) <= cells)) yield break;
            g.SetQuestFlag(saidFlag);
            yield return Request.Call(PartySay.Say(g, slot, line, voice));
        }

        /// <summary>A companion's line after a figure of type 0x0b has died, one of two by how many members are held.</summary>
        [PortedFrom("menzo-code2", "0x00030120")]
        internal static IEnumerable<Request> LineAfterType0B(GameState g)
        {
            int slot = MenzoConversations.Find(g, MenzoConversations.Dwarf);
            if (slot < 0 || g.Party[slot].Status >= CombatRules.StatusParalysed) yield break;
            int held = Array.FindAll(g.Party, c => c != null && c.Status < ItemRules.StatusDead && (c.Status & MenzoConversations.StatusHeld) != 0).Length;
            yield return Request.Call(held == 1 ? PartySay.Say(g, slot, 0x20b, 0x42) : PartySay.Say(g, slot, 0x20c, 0x43));
        }

        // ------------------------------------------------------------------ talk or fight

        /// <summary>
        /// What one of the figures to talk to or fight says: its picture (<see cref="PartySay.FirstStranger"/>), the line and
        /// voice for the fight, the party's line and its answer for the talk, and what type it is after either (-1: gone).
        /// </summary>
        public readonly struct Encounter
        {
            public readonly int Speaker, FightLine, FightVoice, PartyLine, Answer, AnswerVoice, AfterFight, AfterTalk;
            public Encounter(int speaker, int fightLine, int fightVoice, int partyLine, int answer, int answerVoice, int afterFight, int afterTalk)
            {
                (Speaker, FightLine, FightVoice, PartyLine) = (speaker, fightLine, fightVoice, partyLine);
                (Answer, AnswerVoice, AfterFight, AfterTalk) = (answer, answerVoice, afterFight, afterTalk);
            }
        }

        public const int FirstEncounter = 0x5a, Guard = 0x41;
        const int GuardFights = 0x19;

        [PortedFrom("menzo-code2", "0x00075470")]
        public static readonly Encounter[] Encounters =
        {
            new Encounter(30, 0, 258, 1, 2, 259, 24, 24), new Encounter(32, 3, 260, 4, 5, 261, 6, -1), new Encounter(16, 6, 262, 7, 8, 263, 5, -1),
            new Encounter(20, 9, 264, 10, 11, 264, 12, 12), new Encounter(33, 12, 265, 13, 14, 266, 4, 4), new Encounter(12, 15, 267, 16, 17, 267, 16, 16),
            new Encounter(11, 18, 268, 19, 20, 268, 22, 22), new Encounter(17, 21, 270, 22, 23, 269, 0, -1), new Encounter(10, 24, 271, 25, 26, 272, 77, -1),
        };

        /// <summary>The figures that ask for it.</summary>
        [PortedFrom("menzo-code2", "0x00038d54")]
        public static bool TalksOrFights(int type) => type == Guard || type >= FirstEncounter && type < FirstEncounter + 9;

        /// <summary>The player chooses to talk to or fight a figure of type <paramref name="type"/>; the first of its type becomes what follows.</summary>
        [PortedFrom("menzo-code2", "0x00035358")]
        [NotOriginal(NotOriginalKind.Addition, "the wording of the question is the engine's own")]
        public static IEnumerable<Request> TalkOrFight(GameState g, int type)
        {
            const int buttons = 0x4c, font = 0;
            var answer = new Out<int>();
            int active = g.WorldActive;
            g.WorldActive = 0;
            yield return Request.Call(ConfirmDialog.Ask(g, g.Phrase("Talk to them or fight them?"), answer, buttons, font));
            bool fight = answer.Value != 0;
            int after;
            if (type == Guard)
            {
                const int speaker = 0x12;
                if (fight) yield return Request.Call(PartySay.Say(g, speaker, TalkLines + 0x1b, 0x83));
                else
                {
                    yield return Request.Call(PartySay.Say(g, speaker, TalkLines + 0x1c, 0x84));
                    yield return Request.Call(Remark(g, Again, (0x13, TalkLines + 0x1d), (0x1b, TalkLines + 0x1e), (Anyone, TalkLines + 0x1f)));
                    yield return Request.Call(PartySay.Say(g, speaker, TalkLines + 0x20, 0x85));
                    yield return Request.Call(Remark(g, Again, TalkLines + 0x22));
                }
                after = fight ? GuardFights : -1;
            }
            else
            {
                var e = Encounters[type - FirstEncounter];
                if (fight) yield return Request.Call(PartySay.Say(g, e.Speaker, TalkLines + e.FightLine, e.FightVoice));
                else
                {
                    yield return Request.Call(Remark(g, Again, TalkLines + e.PartyLine));
                    yield return Request.Call(PartySay.Say(g, e.Speaker, TalkLines + e.Answer, e.AnswerVoice));
                }
                after = fight ? e.AfterFight : e.AfterTalk;
            }
            Becomes(g, type, after);
            yield return Request.Call(ViewRedraw.Redraw(g));
            g.WorldActive = active;
        }

        /// <summary>The types <see cref="TalkOrFight"/> can turn a figure of type <paramref name="type"/> into.</summary>
        internal static IEnumerable<int> AfterTalkOrFight(int type) =>
            type == Guard ? new[] { GuardFights } : TalksOrFights(type) ? new[] { Encounters[type - FirstEncounter].AfterFight, Encounters[type - FirstEncounter].AfterTalk } : Array.Empty<int>();

        /// <summary>The first figure of type <paramref name="type"/> becomes one of type <paramref name="after"/>, or is gone (-1).</summary>
        [PortedFrom("menzo-code2", "0x000352a0")]
        static void Becomes(GameState g, int type, int after)
        {
            const int nobody = 0x28;
            var m = g.Here.Monsters.Find(f => f.Type == type);
            if (m == null) return;
            g.FiguresChanged++;
            if (after == -1)
            {
                m.Hp = 0;
                m.Type = nobody;
                m.Absent = true;
                return;
            }
            var kind = g.TypeNumbered(after);
            m.Type = after;
            m.Flags = kind.Flags;
            m.Raise = 0;
            if (m.Walk != null)
            {
                m.Walk.State = m.Walk.Frame = 0;
                m.Walk.ActsAt = 0;
            }
            m.Hp = (short)((kind.Flags & FigureCombat.AiBits) != 0 ? Dice.Roll(g.Random, kind.HitDice, 8, 0, 0) : 0);
        }
    }
}
