// SPDX-License-Identifier: GPL-3.0-only
// The rule part of the conversation interpreter (DialogueRules.RuleOp, the port of script_dialogue_op) against
// revenloft-re tests/game/script/t_dlgop.c and its expected output tests/expected/code2/dlgop.txt: every hand-made case
// line for line, and the 3000 seeded cases by the checksums the template prints (state, log of the fakes, the summing
// checksum). The template's fakes become the game state here: its quest flags the state's, party_has_item the item on
// the cursor, its figure records the level's figures, rebuilt as the original's records for the checksum.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using DreamForge.Formats;
using DreamForge.Simulation;
using DreamForge.Tests.World;
using NUnit.Framework;

namespace DreamForge.Tests.Scripts
{
    public class DialogueRuleTests
    {
        /// <summary>The drivers' generator (revenloft-re tests/t.c: t_seed, t_rand, t_rand_n), 32 bits.</summary>
        sealed class TRand
        {
            uint state;
            public TRand(uint seed) { state = seed; }
            public uint Next()
            {
                state = state * 1103515245u + 12345u;
                uint hi = (state >> 16) & 0xffff;
                state = state * 1103515245u + 12345u;
                return hi << 16 | ((state >> 16) & 0xffff);
            }
            public int N(int n) => (int)(Next() % (uint)n);
        }

        /// <summary>The drivers' CRC (revenloft-re tests/t.c: t_crc, t_crc_long), the common CRC-32.</summary>
        static uint Crc(uint c, byte[] b)
        {
            c = ~c;
            foreach (byte x in b)
            {
                c ^= x;
                for (int j = 0; j < 8; j++) c = (c & 1) != 0 ? c >> 1 ^ 0xedb88320u : c >> 1;
            }
            return ~c;
        }

        static uint CrcLong(uint c, int v) => Crc(c, BitConverter.GetBytes(v));

        /// <summary>The template's world on the game state: the globals of t_dlgop.c's reset and its fakes.</summary>
        sealed class Driver
        {
            public GameState G;
            public readonly PlacedObject[] Monsters = new PlacedObject[8];
            public int MonsterCount, HasItem = -2, Pieces;
            public readonly List<string> Log = new List<string>();
            public uint LogCrc;
            public int LogCalls;

            public Driver()
            {
                G = TestWorld.New();
                Reset();
            }

            public void Reset()
            {
                G.Here.Monsters.Clear();
                G.Here.FloorItems.Clear();
                var d = G.Dialogue;
                d.Script = new ushort[DialogueScript.MaxWords];
                Array.Clear(G.QuestFlags, 0, G.QuestFlags.Length);
                for (int j = 0; j < 4; j++)
                {
                    G.Party[j] = new Character { Name = "M" + j };
                    for (int k = 0; k < Character.ItemSlots; k++) G.Party[j].Items[k] = -1;
                    d.Answers[j].TextId = 0x100 + j;
                    d.Answers[j].Target = 0x200 + j;
                }
                for (int j = 0; j < 5; j++) d.Timers[j] = new DialogueTimer { Script = -1 };
                d.AnswerCount = 4; d.TextBase = 500; d.PictureBase = 3; d.VoiceBase = 40; d.LocalFlags = 0xa5; d.Done = false; d.Abort = false;
                G.HeldItem = -1;
                G.PartyX = 0x48000; G.PartyY = 0x38000;
                for (int k = 0; k < 8; k++) Monsters[k] = new PlacedObject();
                MonsterCount = 0; HasItem = -2; Pieces = 0;
                G.Clock.Ticks = 1000;
                d.Pc = 0;
                Log.Clear(); LogCrc = 0; LogCalls = 0;
            }

            public void Words(string s)
            {
                int i = 0;
                foreach (var w in s.Split(' ', StringSplitOptions.RemoveEmptyEntries))
                    G.Dialogue.Script[i++] = (ushort)(w.StartsWith("0x") ? Convert.ToInt32(w.Substring(2), 16) : int.Parse(w));
            }

            // The fakes' log line (f_dlg.c L): counted and summed with its terminating zero.
            void L(string line)
            {
                Log.Add("    " + line);
                LogCalls++;
                LogCrc = Crc(LogCrc, Encoding.ASCII.GetBytes(line + "\0"));
            }

            /// <summary>One instruction at the program counter, the opcode read as script_step reads it (the phase 4 build of the template).</summary>
            public int Step()
            {
                var d = G.Dialogue;
                G.Here.Monsters.Clear();
                G.Here.Monsters.AddRange(Monsters.Take(MonsterCount));
                int op = d.Script[d.Pc], operand = d.Script[d.Pc + 1];
                if (op == DialogueScript.IfHasItem && operand != DialogueScript.NoTarget)
                {
                    // party_has_item(short b) is true for b == fk_has_item, the word taken as a short (0xfffe meets the
                    // default -2): then the item on the cursor and nothing else in the party.
                    foreach (var c in G.Party) for (int k = 0; k < Character.ItemSlots; k++) c.Items[k] = -1;
                    G.HeldItem = (short)operand == HasItem ? operand : -1;
                }
                int floorItems = G.Here.FloorItems.Count;
                d.Pc++;
                var step = new Out<int>();
                TestWorld.Run(DialogueRules.RuleOp(G, op, step));
                if (G.Here.FloorItems.Count > floorItems)
                    L($"floor_item_drop(128,{G.Here.FloorItems.Last().Type},0,{G.PartyX},{G.PartyY},1,0)");
                if (op == DialogueScript.SetFlag) L($"quest_flag_set({operand})");
                if (op == DialogueScript.ClearFlag) L($"quest_flag_clear({operand})");
                if (op == DialogueScript.ToggleFlag) L($"quest_flag_toggle({operand})");
                if (op == DialogueScript.IfHasItem && operand == DialogueScript.NoTarget) Pieces = PartyInventory.CountItem(G, 0x75);
                return step.Value;
            }

            static string X(int v) => ((uint)v).ToString("x");

            public IEnumerable<string> Show(int r)
            {
                var d = G.Dialogue;
                var a = d.Answers;
                yield return $"  ret={r} pc={d.Pc} ans={X(a[0].TextId)}/{X(a[0].Target)} {X(a[1].TextId)}/{X(a[1].Target)} {X(a[2].TextId)}/{X(a[2].Target)} {X(a[3].TextId)}/{X(a[3].Target)} " +
                             $"cnt={d.AnswerCount} bases t{d.TextBase} p{d.PictureBase} v{d.VoiceBase} lf={X(d.LocalFlags)} done={(d.Done ? 1 : 0)} pieces={Pieces}";
                var t = d.Timers;
                int absent = 0;
                for (int k = 0; k < 4; k++) if (Monsters[k].Absent) absent |= 1 << k;
                yield return "  timers " + string.Join(" / ", t.Select(x => $"{x.Script} {x.Period} {x.Due}")) +
                             $" monsters {X(absent)} {X(Monsters[0].Type)} {X(Monsters[3].Type)} {(short)Monsters[0].Hp}/{(short)Monsters[1].Hp}/{(short)Monsters[2].Hp}";
            }

            // The figure record (struct monster) as the template's checksum reads it: the flag word at +8, the type at
            // +0x0e and the hit points at +0x12 (the rest stays 0 in the template), <paramref name="size"/> bytes each.
            byte[] MonsterBytes(int size)
            {
                var b = new byte[8 * size];
                for (int k = 0; k < 8; k++)
                {
                    var m = Monsters[k];
                    BitConverter.GetBytes(m.Flags).CopyTo(b, k * size + 8);
                    BitConverter.GetBytes((ushort)m.Type).CopyTo(b, k * size + 0xe);
                    BitConverter.GetBytes((short)m.Hp).CopyTo(b, k * size + 0x12);
                }
                return b;
            }

            /// <summary>state_crc: answers, timers, quest flags, eight figure records, then the counters as longs.</summary>
            public uint StateCrc(int monsterSize)
            {
                var d = G.Dialogue;
                var answers = new byte[16];
                for (int k = 0; k < 4; k++)
                {
                    BitConverter.GetBytes((ushort)d.Answers[k].TextId).CopyTo(answers, 4 * k);
                    BitConverter.GetBytes((ushort)d.Answers[k].Target).CopyTo(answers, 4 * k + 2);
                }
                var timers = new byte[60];
                for (int k = 0; k < 5; k++)
                {
                    BitConverter.GetBytes(d.Timers[k].Script).CopyTo(timers, 12 * k);
                    BitConverter.GetBytes(d.Timers[k].Period).CopyTo(timers, 12 * k + 4);
                    BitConverter.GetBytes(d.Timers[k].Due).CopyTo(timers, 12 * k + 8);
                }
                var flags = new byte[256];
                for (int i = 0; i < 256; i++) flags[i] = (byte)(G.TestQuestFlag(i) != 0 ? 1 : 0);
                uint c = Crc(0, answers);
                c = Crc(c, timers);
                c = Crc(c, flags);
                c = Crc(c, MonsterBytes(monsterSize));
                foreach (int v in new[] { d.AnswerCount, d.TextBase, d.PictureBase, d.VoiceBase, d.LocalFlags, d.Done ? 1 : 0, Pieces }) c = CrcLong(c, v);
                return c;
            }
        }

        static readonly string HandExpected = @"op 27 end: 27
  ret=3 pc=1 ans=100/200 101/201 102/202 103/203 cnt=4 bases t500 p3 v40 lf=a5 done=0 pieces=0
  timers -1 0 0 / -1 0 0 / -1 0 0 / -1 0 0 / -1 0 0 monsters 0 0 0 0/0/0
op 25 text base: 25 77
  ret=0 pc=2 ans=100/200 101/201 102/202 103/203 cnt=4 bases t77 p3 v40 lf=a5 done=0 pieces=0
  timers -1 0 0 / -1 0 0 / -1 0 0 / -1 0 0 / -1 0 0 monsters 0 0 0 0/0/0
op 23 picture base: 23 5
  ret=0 pc=2 ans=100/200 101/201 102/202 103/203 cnt=4 bases t500 p5 v40 lf=a5 done=0 pieces=0
  timers -1 0 0 / -1 0 0 / -1 0 0 / -1 0 0 / -1 0 0 monsters 0 0 0 0/0/0
op 39 voice base: 39 9
  ret=0 pc=2 ans=100/200 101/201 102/202 103/203 cnt=4 bases t500 p3 v9 lf=a5 done=0 pieces=0
  timers -1 0 0 / -1 0 0 / -1 0 0 / -1 0 0 / -1 0 0 monsters 0 0 0 0/0/0
op 0 answers: 0 3 11 12 13
  ret=0 pc=5 ans=b/200 c/201 d/202 103/203 cnt=3 bases t500 p3 v40 lf=a5 done=0 pieces=0
  timers -1 0 0 / -1 0 0 / -1 0 0 / -1 0 0 / -1 0 0 monsters 0 0 0 0/0/0
op 0 none: 0 0
  ret=0 pc=2 ans=100/200 101/201 102/202 103/203 cnt=0 bases t500 p3 v40 lf=a5 done=0 pieces=0
  timers -1 0 0 / -1 0 0 / -1 0 0 / -1 0 0 / -1 0 0 monsters 0 0 0 0/0/0
op 0 four: 0 4 1 2 3 4
  ret=0 pc=6 ans=1/200 2/201 3/202 4/203 cnt=4 bases t500 p3 v40 lf=a5 done=0 pieces=0
  timers -1 0 0 / -1 0 0 / -1 0 0 / -1 0 0 / -1 0 0 monsters 0 0 0 0/0/0
op 1 targets: 1 2 21 22
  ret=0 pc=4 ans=100/15 101/16 102/202 103/203 cnt=4 bases t500 p3 v40 lf=a5 done=0 pieces=0
  timers -1 0 0 / -1 0 0 / -1 0 0 / -1 0 0 / -1 0 0 monsters 0 0 0 0/0/0
op 1 none: 1 0
  ret=0 pc=2 ans=100/200 101/201 102/202 103/203 cnt=4 bases t500 p3 v40 lf=a5 done=0 pieces=0
  timers -1 0 0 / -1 0 0 / -1 0 0 / -1 0 0 / -1 0 0 monsters 0 0 0 0/0/0
op 7 return: 7
  ret=1 pc=1 ans=100/200 101/201 102/202 103/203 cnt=4 bases t500 p3 v40 lf=a5 done=0 pieces=0
  timers -1 0 0 / -1 0 0 / -1 0 0 / -1 0 0 / -1 0 0 monsters 0 0 0 0/0/0
op 3 target: 3 99 2
  ret=0 pc=3 ans=100/200 101/201 102/63 103/203 cnt=4 bases t500 p3 v40 lf=a5 done=0 pieces=0
  timers -1 0 0 / -1 0 0 / -1 0 0 / -1 0 0 / -1 0 0 monsters 0 0 0 0/0/0
op 3 target 0: 3 0x1234 0
  ret=0 pc=3 ans=100/1234 101/201 102/202 103/203 cnt=4 bases t500 p3 v40 lf=a5 done=0 pieces=0
  timers -1 0 0 / -1 0 0 / -1 0 0 / -1 0 0 / -1 0 0 monsters 0 0 0 0/0/0
op 41 drop: 41 0x33
    floor_item_drop(128,51,0,294912,229376,1,0)
  ret=0 pc=2 ans=100/200 101/201 102/202 103/203 cnt=4 bases t500 p3 v40 lf=a5 done=0 pieces=0
  timers -1 0 0 / -1 0 0 / -1 0 0 / -1 0 0 / -1 0 0 monsters 0 0 0 0/0/0
op 22 hide type 0x18 (0xffff): 22 0xffff
  ret=0 pc=2 ans=100/200 101/201 102/202 103/203 cnt=4 bases t500 p3 v40 lf=a5 done=0 pieces=0
  timers -1 0 0 / -1 0 0 / -1 0 0 / -1 0 0 / -1 0 0 monsters 5 18 7 10/11/12
op 22 hide type 7: 22 7
  ret=0 pc=2 ans=100/200 101/201 102/202 103/203 cnt=4 bases t500 p3 v40 lf=a5 done=0 pieces=0
  timers -1 0 0 / -1 0 0 / -1 0 0 / -1 0 0 / -1 0 0 monsters 6 18 5 10/0/12
op 22 hide type 0x29 (B510): 22 0x29
  ret=0 pc=2 ans=100/200 101/201 102/202 103/203 cnt=4 bases t500 p3 v40 lf=a5 done=0 pieces=0
  timers -1 0 0 / -1 0 0 / -1 0 0 / -1 0 0 / -1 0 0 monsters 5 29 0 0/11/12
op 14 menu: 14
  ret=2 pc=1 ans=100/200 101/201 102/202 103/203 cnt=4 bases t500 p3 v40 lf=a5 done=0 pieces=0
  timers -1 0 0 / -1 0 0 / -1 0 0 / -1 0 0 / -1 0 0 monsters 0 0 0 0/0/0
op 8 has item: 8 0x77 10 20
  ret=0 pc=10 ans=100/200 101/201 102/202 103/203 cnt=4 bases t500 p3 v40 lf=a5 done=0 pieces=0
  timers -1 0 0 / -1 0 0 / -1 0 0 / -1 0 0 / -1 0 0 monsters 0 0 0 0/0/0
op 8 no item: 8 0x77 10 20
  ret=0 pc=3 ans=100/200 101/201 102/202 103/203 cnt=4 bases t500 p3 v40 lf=a5 done=0 pieces=0
  timers -1 0 0 / -1 0 0 / -1 0 0 / -1 0 0 / -1 0 0 monsters 0 0 0 0/0/0
op 8 pieces none: 8 0xffff 10 20
  ret=0 pc=3 ans=100/200 101/201 102/202 103/203 cnt=4 bases t500 p3 v40 lf=a5 done=0 pieces=0
  timers -1 0 0 / -1 0 0 / -1 0 0 / -1 0 0 / -1 0 0 monsters 0 0 0 0/0/0
op 8 pieces fifteen: 8 0xffff 10 20
  ret=0 pc=10 ans=100/200 101/201 102/202 103/203 cnt=4 bases t500 p3 v40 lf=a5 done=0 pieces=15
  timers -1 0 0 / -1 0 0 / -1 0 0 / -1 0 0 / -1 0 0 monsters 0 0 0 0/0/0
op 8 pieces fourteen and the held one: 8 0xffff 10 20
  ret=0 pc=10 ans=100/200 101/201 102/202 103/203 cnt=4 bases t500 p3 v40 lf=a5 done=0 pieces=15
  timers -1 0 0 / -1 0 0 / -1 0 0 / -1 0 0 / -1 0 0 monsters 0 0 0 0/0/0
op 24 jump: 24 17
  ret=0 pc=17 ans=100/200 101/201 102/202 103/203 cnt=4 bases t500 p3 v40 lf=a5 done=0 pieces=0
  timers -1 0 0 / -1 0 0 / -1 0 0 / -1 0 0 / -1 0 0 monsters 0 0 0 0/0/0
op 9 flag set: 9 5 30 40
  ret=0 pc=30 ans=100/200 101/201 102/202 103/203 cnt=4 bases t500 p3 v40 lf=a5 done=0 pieces=0
  timers -1 0 0 / -1 0 0 / -1 0 0 / -1 0 0 / -1 0 0 monsters 0 0 0 0/0/0
op 9 flag clear: 9 5 30 40
  ret=0 pc=3 ans=100/200 101/201 102/202 103/203 cnt=4 bases t500 p3 v40 lf=a5 done=0 pieces=0
  timers -1 0 0 / -1 0 0 / -1 0 0 / -1 0 0 / -1 0 0 monsters 0 0 0 0/0/0
op 13 flag set: 13 5 30 40
  ret=0 pc=3 ans=100/200 101/201 102/202 103/203 cnt=4 bases t500 p3 v40 lf=a5 done=0 pieces=0
  timers -1 0 0 / -1 0 0 / -1 0 0 / -1 0 0 / -1 0 0 monsters 0 0 0 0/0/0
op 13 flag clear: 13 5 30 40
  ret=0 pc=30 ans=100/200 101/201 102/202 103/203 cnt=4 bases t500 p3 v40 lf=a5 done=0 pieces=0
  timers -1 0 0 / -1 0 0 / -1 0 0 / -1 0 0 / -1 0 0 monsters 0 0 0 0/0/0
op 33 local 0 set: 33 0 30 40
  ret=0 pc=30 ans=100/200 101/201 102/202 103/203 cnt=4 bases t500 p3 v40 lf=a5 done=0 pieces=0
  timers -1 0 0 / -1 0 0 / -1 0 0 / -1 0 0 / -1 0 0 monsters 0 0 0 0/0/0
op 33 local 1 clear: 33 1 30 40
  ret=0 pc=3 ans=100/200 101/201 102/202 103/203 cnt=4 bases t500 p3 v40 lf=a5 done=0 pieces=0
  timers -1 0 0 / -1 0 0 / -1 0 0 / -1 0 0 / -1 0 0 monsters 0 0 0 0/0/0
op 34 local 0 set: 34 0 30 40
  ret=0 pc=3 ans=100/200 101/201 102/202 103/203 cnt=4 bases t500 p3 v40 lf=a5 done=0 pieces=0
  timers -1 0 0 / -1 0 0 / -1 0 0 / -1 0 0 / -1 0 0 monsters 0 0 0 0/0/0
op 34 local 1 clear: 34 1 30 40
  ret=0 pc=30 ans=100/200 101/201 102/202 103/203 cnt=4 bases t500 p3 v40 lf=a5 done=0 pieces=0
  timers -1 0 0 / -1 0 0 / -1 0 0 / -1 0 0 / -1 0 0 monsters 0 0 0 0/0/0
op 10 flag set: 10 7
    quest_flag_set(7)
  ret=0 pc=2 ans=100/200 101/201 102/202 103/203 cnt=4 bases t500 p3 v40 lf=a5 done=0 pieces=0
  timers -1 0 0 / -1 0 0 / -1 0 0 / -1 0 0 / -1 0 0 monsters 0 0 0 0/0/0
op 11 flag clear: 11 7
    quest_flag_clear(7)
  ret=0 pc=2 ans=100/200 101/201 102/202 103/203 cnt=4 bases t500 p3 v40 lf=a5 done=0 pieces=0
  timers -1 0 0 / -1 0 0 / -1 0 0 / -1 0 0 / -1 0 0 monsters 0 0 0 0/0/0
op 12 flag toggle: 12 7
    quest_flag_toggle(7)
  ret=0 pc=2 ans=100/200 101/201 102/202 103/203 cnt=4 bases t500 p3 v40 lf=a5 done=0 pieces=0
  timers -1 0 0 / -1 0 0 / -1 0 0 / -1 0 0 / -1 0 0 monsters 0 0 0 0/0/0
op 30 local set: 30 1
  ret=0 pc=2 ans=100/200 101/201 102/202 103/203 cnt=4 bases t500 p3 v40 lf=a7 done=0 pieces=0
  timers -1 0 0 / -1 0 0 / -1 0 0 / -1 0 0 / -1 0 0 monsters 0 0 0 0/0/0
op 31 local clear: 31 0
  ret=0 pc=2 ans=100/200 101/201 102/202 103/203 cnt=4 bases t500 p3 v40 lf=a4 done=0 pieces=0
  timers -1 0 0 / -1 0 0 / -1 0 0 / -1 0 0 / -1 0 0 monsters 0 0 0 0/0/0
op 32 local toggle: 32 4
  ret=0 pc=2 ans=100/200 101/201 102/202 103/203 cnt=4 bases t500 p3 v40 lf=b5 done=0 pieces=0
  timers -1 0 0 / -1 0 0 / -1 0 0 / -1 0 0 / -1 0 0 monsters 0 0 0 0/0/0
op 15 timer 2: 15 2 0x77 30
  ret=0 pc=4 ans=100/200 101/201 102/202 103/203 cnt=4 bases t500 p3 v40 lf=a5 done=0 pieces=0
  timers -1 0 0 / -1 0 0 / 119 30 1030 / -1 0 0 / -1 0 0 monsters 0 0 0 0/0/0
op 15 timer 0 never-run: 15 0 0xffff 100
  ret=0 pc=4 ans=100/200 101/201 102/202 103/203 cnt=4 bases t500 p3 v40 lf=a5 done=0 pieces=0
  timers -1 100 1100 / -1 0 0 / -1 0 0 / -1 0 0 / -1 0 0 monsters 0 0 0 0/0/0
op 15 timer 4: 15 4 0 0
  ret=0 pc=4 ans=100/200 101/201 102/202 103/203 cnt=4 bases t500 p3 v40 lf=a5 done=0 pieces=0
  timers -1 0 0 / -1 0 0 / -1 0 0 / -1 0 0 / 0 0 1000 monsters 0 0 0 0/0/0
op 21 finish: 21
  ret=0 pc=1 ans=100/200 101/201 102/202 103/203 cnt=4 bases t500 p3 v40 lf=a5 done=1 pieces=0
  timers -1 0 0 / -1 0 0 / -1 0 0 / -1 0 0 / -1 0 0 monsters 0 0 0 0/0/0";

        static void Hand(Driver dr, List<string> output, string label, string words)
        {
            dr.Words(words);
            output.Add($"op {label}: {words}");
            int r = dr.Step();
            output.AddRange(dr.Log);
            output.AddRange(dr.Show(r));
        }

        static void Op(Driver dr, List<string> output, string label, string words)
        {
            dr.Reset();
            Hand(dr, output, label, words);
        }

        [Test]
        public void EveryHandMadeCaseOfTheRuleMatchesTheTemplate()
        {
            var dr = new Driver();
            var o = new List<string>();
            Op(dr, o, "27 end", "27");
            Op(dr, o, "25 text base", "25 77"); Op(dr, o, "23 picture base", "23 5"); Op(dr, o, "39 voice base", "39 9");
            Op(dr, o, "0 answers", "0 3 11 12 13"); Op(dr, o, "0 none", "0 0"); Op(dr, o, "0 four", "0 4 1 2 3 4");
            Op(dr, o, "1 targets", "1 2 21 22"); Op(dr, o, "1 none", "1 0");
            Op(dr, o, "7 return", "7");
            Op(dr, o, "3 target", "3 99 2"); Op(dr, o, "3 target 0", "3 0x1234 0");
            Op(dr, o, "41 drop", "41 0x33");
            dr.Reset(); dr.MonsterCount = 4; Figures(dr, (0x18, false), (7, false), (0x18, true), (7, false));
            Hand(dr, o, "22 hide type 0x18 (0xffff)", "22 0xffff");
            dr.Reset(); dr.MonsterCount = 4; Figures(dr, (0x18, false), (7, false), (7, true), (5, false));
            Hand(dr, o, "22 hide type 7", "22 7");
            dr.Reset(); dr.MonsterCount = 3; Figures(dr, (0x29, false), (0x2a, false), (0x2a, true));
            Hand(dr, o, "22 hide type 0x29 (B510)", "22 0x29");
            Op(dr, o, "14 menu", "14");
            dr.Reset(); dr.HasItem = 0x77; Hand(dr, o, "8 has item", "8 0x77 10 20");
            Op(dr, o, "8 no item", "8 0x77 10 20");
            Op(dr, o, "8 pieces none", "8 0xffff 10 20");
            dr.Reset(); for (int k = 0; k < 15; k++) dr.G.Party[k / 8].Items[k % 8] = 0x75; Hand(dr, o, "8 pieces fifteen", "8 0xffff 10 20");
            dr.Reset(); for (int k = 0; k < 14; k++) dr.G.Party[k / 8].Items[k % 8] = 0x75; dr.G.HeldItem = 0x75;
            Hand(dr, o, "8 pieces fourteen and the held one", "8 0xffff 10 20");
            Op(dr, o, "24 jump", "24 17");
            dr.Reset(); dr.G.SetQuestFlag(5); Hand(dr, o, "9 flag set", "9 5 30 40"); Op(dr, o, "9 flag clear", "9 5 30 40");
            dr.Reset(); dr.G.SetQuestFlag(5); Hand(dr, o, "13 flag set", "13 5 30 40"); Op(dr, o, "13 flag clear", "13 5 30 40");
            Op(dr, o, "33 local 0 set", "33 0 30 40"); Op(dr, o, "33 local 1 clear", "33 1 30 40");
            Op(dr, o, "34 local 0 set", "34 0 30 40"); Op(dr, o, "34 local 1 clear", "34 1 30 40");
            Op(dr, o, "10 flag set", "10 7"); Op(dr, o, "11 flag clear", "11 7"); Op(dr, o, "12 flag toggle", "12 7");
            Op(dr, o, "30 local set", "30 1"); Op(dr, o, "31 local clear", "31 0"); Op(dr, o, "32 local toggle", "32 4");
            Op(dr, o, "15 timer 2", "15 2 0x77 30"); Op(dr, o, "15 timer 0 never-run", "15 0 0xffff 100"); Op(dr, o, "15 timer 4", "15 4 0 0");
            Op(dr, o, "21 finish", "21");
            Assert.That(o, Is.EqualTo(HandExpected.Replace("\r", "").Split('\n')));
        }

        // Figures 0.. with their type and absent flag, hit points 10 + k (the template's hand-made figures).
        static void Figures(Driver dr, params (int type, bool absent)[] f)
        {
            for (int k = 0; k < f.Length; k++)
            {
                dr.Monsters[k].Type = f[k].type;
                dr.Monsters[k].Absent = f[k].absent;
                dr.Monsters[k].Hp = 10 + k;
            }
        }

        static readonly string[] SeedExpected =
        {
            "seed.0 op=32 ret=0 pc=6 state=e693f3ab log=00000000/0",
            "seed.1 op=30 ret=0 pc=8 state=384a7ce3 log=00000000/0",
            "seed.2 op=13 ret=0 pc=1 state=f1042e60 log=00000000/0",
            "seed.3 op=24 ret=0 pc=1 state=774a4ee0 log=00000000/0",
            "seed.4 op=41 ret=0 pc=8 state=fb33710c log=dd7a358c/1",
            "seed.5 op=3 ret=0 pc=5 state=eb78ee5d log=00000000/0",
            "seed.6 op=13 ret=0 pc=7 state=10ef096e log=00000000/0",
            "seed.7 op=0 ret=0 pc=12 state=9727ffe5 log=00000000/0",
            "seed.8 op=11 ret=0 pc=4 state=82229c5c log=184fad59/1",
            "seed.9 op=31 ret=0 pc=9 state=5fd6c631 log=00000000/0",
            "seed.10 op=7 ret=1 pc=7 state=d13f874a log=00000000/0",
            "seed.11 op=13 ret=0 pc=51087 state=d1cebbaa log=00000000/0",
            "seed.12 op=12 ret=0 pc=4 state=0297ea2d log=6ecb2789/1",
            "seed.13 op=34 ret=0 pc=2 state=7cd94d1f log=00000000/0",
            "seed.14 op=23 ret=0 pc=9 state=425d6d2d log=00000000/0",
            "seed.15 op=32 ret=0 pc=8 state=be8e4716 log=00000000/0",
            "seed.16 op=34 ret=0 pc=65535 state=5a891672 log=00000000/0",
            "seed.17 op=15 ret=0 pc=11 state=f3793ae3 log=00000000/0",
            "seed.18 op=13 ret=0 pc=65535 state=dd9c0936 log=00000000/0",
            "seed.19 op=23 ret=0 pc=8 state=5f1c9d1c log=00000000/0",
            "seed.crc=4752a548 cases=3000",
        };

        // The rule's opcodes (t_dlgop.c ops[]).
        static readonly int[] Ops = { 27, 25, 23, 39, 0, 1, 7, 3, 41, 22, 14, 8, 24, 9, 13, 33, 34, 10, 11, 12, 30, 31, 32, 15, 21 };

        /// <summary>The 3000 seeded cases of the template; the figure record taken as <paramref name="monsterSize"/> bytes.</summary>
        static List<string> Seeded(int monsterSize)
        {
            var r = new TRand(4103);
            var dr = new Driver();
            var lines = new List<string>();
            uint cc = 0;
            ushort[] types = { 0x18, 0x29, 0x2a, 3 };
            for (int n = 0; n < 3000; n++)
            {
                dr.Reset();
                var s = dr.G.Dialogue.Script;
                int start = r.N(8);
                s[start] = (ushort)Ops[r.N(Ops.Length)];
                for (int k = 1; k < 8; k++)
                {
                    int v = r.N(4);
                    s[start + k] = (ushort)(v == 0 ? 0xffff : v == 1 ? r.N(4) : v == 2 ? r.N(32) : r.N(0x10000));
                }
                int op = s[start];
                if (op == 0 || op == 1) s[start + 1] = (ushort)r.N(5);
                if (op == 3) s[start + 2] = (ushort)r.N(4);
                if (op == 15) s[start + 1] = (ushort)r.N(5);
                if (op == 9 || op == 13 || op == 10 || op == 11 || op == 12) s[start + 1] &= 0xff;
                if (op >= 30 && op <= 34) s[start + 1] &= 31;
                if (op == 8 && r.N(2) != 0) s[start + 1] = 0xffff;
                for (int k = 0; k < 256; k++) if (r.N(2) != 0) dr.G.SetQuestFlag(k);
                dr.G.Dialogue.LocalFlags = (int)r.Next();
                dr.HasItem = r.N(4) == 0 ? s[start + 1] : -2;
                dr.G.Clock.Ticks = (uint)r.N(5000);
                for (int k = 0; k < 24; k++) dr.G.Party[k / 8].Items[k % 8] = r.N(3) != 0 ? 0x75 : -1;
                if (r.N(2) != 0) dr.G.Party[r.N(4)].Status = 0x8000;
                dr.MonsterCount = r.N(8);
                for (int k = 0; k < 8; k++)
                {
                    dr.Monsters[k].Type = types[r.N(4)];
                    dr.Monsters[k].Absent = r.N(2) != 0;
                    dr.Monsters[k].Hp = r.N(50);
                }
                if (op == 22 && r.N(2) != 0) s[start + 1] = (ushort)dr.Monsters[0].Type;
                dr.G.Dialogue.Pc = start;
                int ret = dr.Step();
                uint st = dr.StateCrc(monsterSize);
                cc = CrcLong(CrcLong(CrcLong(CrcLong(cc, ret), dr.G.Dialogue.Pc), (int)st), (int)dr.LogCrc);
                if (n < 20) lines.Add($"seed.{n} op={op} ret={ret} pc={dr.G.Dialogue.Pc} state={st:x8} log={dr.LogCrc:x8}/{dr.LogCalls}");
            }
            lines.Add($"seed.crc={cc:x8} cases=3000");
            return lines;
        }

        [Test]
        public void TheSeededCasesGiveTheTemplatesChecksums()
        {
            // The figure record is 0x16 bytes in the original (struct monster shares the 0x16-byte frame of struct placed_object).
            Assert.That(Seeded(PlacedObject.Size), Is.EqualTo(SeedExpected));
        }
    }
}
