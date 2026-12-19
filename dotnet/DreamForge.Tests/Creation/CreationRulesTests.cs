// SPDX-License-Identifier: GPL-3.0-only
// Character creation's rules (Simulation/Creation/CreationRules with Strahd's tables) against revenloft-re's templates,
// commit 10017b3: tests/game/chargen/p_chgn.c and p_equip.c (chgen1: order., perm., open., hit., index., triple.,
// equip.), t_chgen3.c (chgen3), t_roll1.c (roll1), t_sted2.c with stedcase.c (sted2) and t_chgen6.c (chars.). The cases
// are rebuilt and each family's lines are compared by their number and the CRC-32 of the whole text (expected files
// tests/expected/code1/*.txt); the lines are written to the test's work folder for a diff. Then the fixes DF-E80 and
// B006 to B008, and the smoke test: two members made, their records read back with Character.Parse.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;
using DreamForge.Tests.Spells;
using NUnit.Framework;

namespace DreamForge.Tests.Creation
{
    public class CreationRulesTests
    {
        static CreationTables T => StrahdCreation.Tables;
        static SaveLayout Layout => StrahdsPossession.Profile.Saves;

        static CreationState NewState() => new CreationState(T, Layout);

        // The family's lines against the expected file: the count and the CRC-32 of the lines, each ended by '\n'.
        static void AssertLines(string family, List<string> lines, int count, uint crc)
        {
            File.WriteAllLines(Path.Combine(TestContext.CurrentContext.WorkDirectory, $"creation-{family}.txt"), lines);
            uint got = Template.Crc(0, Encoding.Latin1.GetBytes(string.Concat(lines.Select(l => l + "\n"))));
            Assert.That(lines.Count, Is.EqualTo(count), $"{family}: lines");
            Assert.That(got, Is.EqualTo(crc), $"{family}: CRC of the lines (first: {lines.FirstOrDefault()})");
        }

        static string Flags(bool[] f, string sep) => string.Join(sep, f.Take(6).Select(b => b ? "1" : "0"));

        // ---- chgen1 order.: every defined class set, the order chargen_order_classes leaves -----------------------------

        [Test]
        public void TheClassOrderIsChgen1s()
        {
            var s = NewState();
            var lines = new List<string>();
            for (int c0 = -1; c0 <= 5; c0++)
                for (int c1 = -1; c1 <= 5; c1++)
                    for (int c2 = -1; c2 <= 5; c2++)
                    {
                        if (c0 < 0) continue;
                        bool defined;
                        if (c1 == -1) defined = true;
                        else if (c2 != -1) defined = true;
                        else defined = c0 == 2 || (c0 == 0 && (c1 == 5 || c1 == 3 || c1 == 4)) || (c0 == 5 && (c1 == 0 || c1 == 3 || c1 == 4))
                                     || (c0 == 3 && (c1 == 0 || c1 == 5 || c1 == 4 || c1 == 2)) || (c0 == 4 && (c1 == 0 || c1 == 3 || c1 == 5));
                        if (!defined) continue;
                        int i = (c0 + c1 + c2 + 3) & 3;
                        var p = s.Party[i];
                        p.SetClass(0, c0); p.SetClass(1, c1); p.SetClass(2, c2);
                        s.Slot = i;
                        CreationRules.OrderClasses(s);
                        lines.Add($"order.{c0},{c1},{c2} slot={i} -> {p.Class(0)},{p.Class(1)},{p.Class(2)}");
                    }
            AssertLines("order", lines, 277, 0x97df9fd7u);
        }

        // ---- chgen1 perm.: the classes of each slot, with DF-E80 -------------------------------------------------------

        // The lines of p_chgn.c's chargen_allowed_classes part.
        static List<string> AllowedClassLines()
        {
            var s = NewState();
            var lines = new List<string>();
            var f = new bool[6];
            for (int mode = 0; mode <= 2; mode++)
                for (int r = 0; r < 6; r++)
                    for (int c0 = mode == 2 ? -1 : 0; c0 <= 5; c0++)
                        for (int c1 = mode == 2 ? -1 : 0; c1 <= (mode == 2 ? 5 : 0); c1++)
                        {
                            if (mode == 0 && c0 != 0) continue;
                            int i = (r + c0 + 3) & 3;
                            var p = s.Party[i];
                            p.Fill(0);
                            p.Race = r; p.SetClass(0, c0); p.SetClass(1, c1); p.SetClass(2, -1);
                            s.Slot = i;
                            bool any = CreationRules.AllowedClasses(s, f, mode);
                            lines.Add($"perm.m{mode}.r{r}.c{c0},{c1} ret={(any ? 1 : 0)} f={Flags(f, ",")}, tail=5555,5555");
                        }
            return lines;
        }

        [Test]
        public void TheClassesOfEachSlotAreChgen1sButForDfE80()
        {
            // chgen1.txt's 336 lines with the one line DF-E80 changes, "perm.m2.r1.c5,0 ret=1 f=0,0,0,1,1,0, ..."
            // (the original also offered the cleric), taken as "... f=0,0,0,0,1,0, ..." (0x89277052 is the original's CRC)
            AssertLines("perm", AllowedClassLines(), 336, 0xc488576bu);
        }

        [Test]
        public void AHalfElfThiefFighterIsOfferedOnlyTheMageAsThirdClass()
        {
            var s = NewState();
            CreationRules.Init(s);
            CreationRules.StartMember(s, 0);
            var m = s.Current;
            m.Race = CreationRules.RaceHalfElf;
            CreationRules.ClearClasses(s);
            m.SetClass(0, CreationRules.ClassThief);
            m.SetClass(1, CreationRules.ClassFighter);
            var f = new bool[6];
            Assert.That(CreationRules.AllowedClasses(s, f, 2), Is.True);
            Assert.That(f[CreationRules.ClassMage], Is.True, "mage");
            Assert.That(f[CreationRules.ClassCleric], Is.False, "DF-E80: no cleric (the original offered it and then made the member fighter / mage / thief)");
            // the fighter / thief the same race chooses the other way round gets the same single choice
            m.SetClass(0, CreationRules.ClassFighter);
            m.SetClass(1, CreationRules.ClassThief);
            CreationRules.AllowedClasses(s, f, 2);
            Assert.That(Flags(f, ""), Is.EqualTo("000010"));
        }

        // ---- chgen1 open.: the alignments of all 343 class triples -----------------------------------------------------

        [Test]
        public void TheAlignmentsAreChgen1s()
        {
            var s = NewState();
            var lines = new List<string>();
            var f = new bool[6];
            for (int c0 = -1; c0 <= 5; c0++)
                for (int c1 = -1; c1 <= 5; c1++)
                    for (int c2 = -1; c2 <= 5; c2++)
                    {
                        int i = (c0 + c1 + c2 + 3) & 3;
                        var p = s.Party[i];
                        p.SetClass(0, c0); p.SetClass(1, c1); p.SetClass(2, c2);
                        s.Slot = i;
                        CreationRules.AllowedAlignments(s, f);
                        lines.Add($"open.{c0},{c1},{c2} f={Flags(f, "")} tail=5555,5555");
                    }
            AssertLines("open", lines, 343, 0x789ba219u);
        }

        // ---- chgen1 hit. and chgen3: the hit test of the cards ---------------------------------------------------------

        static int Hit(int step, int x, int y) => CreationRules.HitTest(T, step, x, y);

        [Test]
        public void TheCardHitTestIsChgen1s()
        {
            var xs = new List<int>();
            var ys = new List<int>();
            void Add(List<int> a, int v) { if (!a.Contains(v)) a.Add(v); }
            for (int i = 0; i < 15; i++)
                for (int j = -1; j <= 1; j++)
                {
                    Add(xs, T.CardRow[i] + j); Add(xs, T.CardRow[i] + 0x7a + j);
                    Add(ys, T.CardColumn[i] + j); Add(ys, T.CardColumn[i] + 0x30 + j);
                }
            int[] ex = { 0x113, 0x114, 0x18d, 0x18e, 0, 0x7fff }, ey = { 0x10b, 0x10c, 0x13b, 0x13c, 0, 0x7fff };
            for (int i = 0; i < 6; i++) { Add(xs, ex[i]); Add(ys, ey[i]); Add(xs, -1); Add(ys, -1); }
            var lines = new List<string> { $"hit.points x={xs.Count} y={ys.Count}" };
            for (int i = 0; i < 15; i++) lines.Add($"hit.card{i} x={T.CardRow[i]} y={T.CardColumn[i]}");
            for (int st = 0; st < 8; st++)
            {
                var hist = new int[300];
                int ncase = 0;
                uint crc = 0;
                foreach (int x in xs)
                    foreach (int y in ys)
                    {
                        int r = Hit(st, x, y);
                        crc = Template.CrcLong(crc, r);
                        ncase++;
                        hist[r < 0 ? 299 : (r & 0xff)]++;
                    }
                var line = new StringBuilder($"hit.state{st} cases={ncase} crc={crc:x8} none={hist[299]}");
                for (int k = 0; k < 256; k++) if (hist[k] != 0) line.Append($" r{k}={hist[k]}");
                lines.Add(line.ToString());
                for (int k = 0; k < 15; k++)
                {
                    int cx = T.CardRow[k], cy = T.CardColumn[k];
                    lines.Add($"hit.s{st}.k{k} tl={Hit(st, cx, cy)} br={Hit(st, cx + 0x79, cy + 0x2f)} out={Hit(st, cx + 0x7a, cy + 0x30)} mid={Hit(st, cx + 0x3c, cy + 0x18)}");
                }
            }
            AssertLines("hit", lines, 144, 0xaed1bb1au);
        }

        [Test]
        public void TheCardHitTestIsChgen3s()
        {
            var lines = new List<string>();
            for (int s = 0; s < 8; s++)
            {
                uint crc = 0;
                var cnt = new int[258];
                for (int x = 0; x < 0x1a0; x += 3)
                    for (int y = 0; y < 0x150; y += 3)
                    {
                        int r = Hit(s, x, y);
                        crc = Template.CrcLong(crc, r);
                        cnt[r < 0 ? 257 : r]++;
                    }
                int kinds = cnt.Count(c => c != 0);
                lines.Add($"grid.step{s} crc={crc:x8} kinds={kinds} none={cnt[257]} back={cnt[0]} accept={cnt[255]}");
                for (int i = 0; i < 10; i++) if (cnt[i] != 0) lines.Add($"  grid.step{s}.card{i}={cnt[i]}");
                crc = 0;
                for (int k = 0; k < 10; k++)
                {
                    int px, py;
                    if (k < 9) { px = T.CardRow[k]; py = T.CardColumn[k]; }
                    else { px = T.CardRow[13]; py = T.CardColumn[4]; }
                    for (int d = -1; d <= 1; d++)
                    {
                        int[] hx = { px - 1, px, px + 0x79, px + 0x7a }, hy = { py - 1, py, py + 0x2f, py + 0x30 };
                        for (int j = 0; j < 4; j++) for (int m = 0; m < 4; m++) crc = Template.CrcLong(crc, Hit(s, hx[j], hy[m]));
                        if (d == 0) lines.Add($"edge.step{s}.k{k} at {px},{py}: in={Hit(s, px + 1, py + 1)} low={Hit(s, px - 1, py)} hi={Hit(s, px + 0x7a, py + 0x30)}");
                    }
                }
                lines.Add($"edge.step{s} crc={crc:x8}");
                lines.Add($"back.step{s} {Hit(s, 0x114, 0x10c)} {Hit(s, 0x113, 0x10c)} {Hit(s, 0x114, 0x10b)} {Hit(s, 0x18d, 0x13b)} {Hit(s, 0x18e, 0x13b)} {Hit(s, 0x18d, 0x13c)}");
            }
            AssertLines("chgen3", lines, 157, 0x453035ccu);
        }

        // ---- chgen1 index., triple., equip.: class combinations and starting equipment ---------------------------------

        static readonly int[][] Sets =
        {
            new[] { 0, -1, -1 }, new[] { 1, -1, -1 }, new[] { 2, -1, -1 }, new[] { 3, -1, -1 }, new[] { 4, -1, -1 }, new[] { 5, -1, -1 },
            new[] { 0, 5, -1 }, new[] { 0, 3, -1 }, new[] { 0, 4, -1 }, new[] { 5, 0, -1 }, new[] { 5, 3, -1 }, new[] { 5, 4, -1 }, new[] { 2, 0, -1 }, new[] { 2, 3, -1 }, new[] { 2, 5, -1 },
            new[] { 3, 0, -1 }, new[] { 3, 5, -1 }, new[] { 3, 4, -1 }, new[] { 3, 2, -1 }, new[] { 4, 0, -1 }, new[] { 4, 3, -1 }, new[] { 4, 5, -1 },
            new[] { 0, 3, 4 }, new[] { 0, 4, 5 }, new[] { 1, 2, 3 }, new[] { 2, 1, 0 },
        };

        static void SetClasses(CreationMember m, int[] c) { for (int k = 0; k < 3; k++) m.SetClass(k, c[k]); }

        static string Classes(int[] c) => $"{c[0]},{c[1]},{c[2]}";

        [Test]
        public void TheClassCombinationsAndTheStartingEquipmentAreChgen1s()
        {
            var s = NewState();
            int nset = Sets.Length;
            var index = new List<string>();
            for (int a = 0; a < nset; a++)
            {
                for (int k = 0; k < 4; k++) SetClasses(s.Party[k], Sets[(a + k) % nset]);
                index.Add($"index.{Classes(Sets[a])} p0={CreationRules.ClassCombo(s.Party[0])} p1={CreationRules.ClassCombo(s.Party[1])} p2={CreationRules.ClassCombo(s.Party[2])} p3={CreationRules.ClassCombo(s.Party[3])}");
            }
            AssertLines("index", index, 26, 0x8f710ce2u);
            int[][] tri = { new[] { 5, 0, 3 }, new[] { 0, 5, 3 }, new[] { 0, 3, 5 }, new[] { 3, 4, 0 } };
            var triple = new List<string>();
            foreach (var c in tri)
            {
                for (int k = 0; k < 4; k++) SetClasses(s.Party[k], c);
                triple.Add($"triple.{Classes(c)} p0={CreationRules.ClassCombo(s.Party[0])} p3={CreationRules.ClassCombo(s.Party[3])}");
            }
            AssertLines("triple", triple, 4, 0x5674f376u);

            // the fake item block: the kind byte (+0x2f) of an item is 1 (a container) for about a third of the items
            var rand = new Template.Rand(99);
            var block = new byte[0x41 * 0x150 + 0x41];
            for (int k = 0; k < block.Length; k++) block[k] = (byte)rand.Below(3);
            Func<int, int> kind = item => block[0x41 + item * 0x41 + 0x2f];
            void Assign() => CreationRules.AssignStartEquipment(s, kind);
            void Mark() { for (int m = 0; m < 21; m++) { s.Party[0].SetItem(m, 0x7e7e); s.Party[1].SetItem(m, 0x7e7e); } }
            byte[] Inventory(CreationMember m) { var b = new byte[42]; Array.Copy(m.Record, 0x40, b, 0, 42); return b; }
            var equip = new List<string>();
            long cases = 0;
            for (int a = 0; a < nset; a++)
            {
                uint crc = 0;
                for (int b = 0; b < nset; b++)
                    for (int race0 = 0; race0 < 6; race0 += b == a ? 1 : 5)
                        for (int race1 = 0; race1 < 6; race1 += race0 == 0 || b != a ? 5 : 100)
                        {
                            SetClasses(s.Party[0], Sets[a]); SetClasses(s.Party[1], Sets[b]);
                            s.Party[0].Race = race0; s.Party[1].Race = race1;
                            Mark();
                            Assign();
                            crc = Template.Crc(crc, Inventory(s.Party[0]));
                            crc = Template.Crc(crc, Inventory(s.Party[1]));
                            cases++;
                        }
                equip.Add($"equip.set{a} crc={crc:x8}");
            }
            equip.Add($"equip.cases={cases}");
            for (int a = 0; a < nset; a++)
                for (int race0 = 0; race0 < 6; race0 += 5)
                {
                    SetClasses(s.Party[0], Sets[a]); SetClasses(s.Party[1], Sets[(a + 7) % nset]);
                    s.Party[0].Race = race0; s.Party[1].Race = (race0 + 1) % 6;
                    Mark();
                    Assign();
                    equip.Add($"equip.set{a}.race{race0} inv=" + string.Concat(Enumerable.Range(0, 21).Select(m => s.Party[0].Item(m) + ",")));
                }
            for (int a = 0; a < nset; a += 5)
            {
                SetClasses(s.Party[0], Sets[a]); SetClasses(s.Party[1], Sets[a]);
                s.Party[0].Race = 2; s.Party[1].Race = 2;
                Assign();
                equip.Add($"equip.dup{a} inv0=" + string.Concat(Enumerable.Range(0, 12).Select(m => s.Party[0].Item(m) + ","))
                          + " inv1=" + string.Concat(Enumerable.Range(0, 12).Select(m => s.Party[1].Item(m) + ",")));
            }
            AssertLines("equip", equip, 85, 0xa1e807abu);
        }

        // ---- roll1: the roll of a new member and the limits ------------------------------------------------------------

        static readonly int[][] RollClasses =
        {
            new[] { 0, -1, -1 }, new[] { 1, -1, -1 }, new[] { 2, -1, -1 }, new[] { 3, -1, -1 }, new[] { 4, -1, -1 }, new[] { 5, -1, -1 },
            new[] { 0, 3, -1 }, new[] { 1, 4, -1 }, new[] { 0, 3, 4 },
        };

        static uint RecordCrc(CreationMember m) => Template.Crc(0, m.Record);

        // roll1's case: a cleared record with race, sex, classes and the name TEST, the generator seeded per case.
        static CreationMember Roll(CreationState s, int race, int c, int seed)
        {
            int slot = (race + c + seed) & 3;
            var p = s.Party[slot];
            p.Fill(0);
            p.Race = race; p.Sex = seed & 1; SetClasses(p, RollClasses[c]); p.Name = "TEST";
            s.Slot = slot;
            s.Random.Seed((uint)(seed * 1000 + race * 16 + c));
            CreationRules.RollCharacter(s);
            return p;
        }

        // The hit points with B006 to B008 fixed, where roll1's line gives them (the constitution not at a bound, so the
        // score before the limits is the one printed, and the original's hit points not at a bound, so its dice are the
        // printed hit points less its one-time bonus): the expected hit points and, where they are the original's, the
        // CRC of the record roll1 prints (0: the record differs by the hit points).
        static readonly (string Case, int Hp, uint Crc)[] FixedHitPoints =
        {
            ("r0.c0.s1", 20, 0x941a9ef5u), ("r0.c0.s2", 38, 0xff6c67cfu), ("r0.c3.s1", 44, 0u) /* original 34 */, ("r0.c3.s2", 37, 0u) /* 32 */,
            ("r0.c4.s1", 18, 0x31c6a572u), ("r0.c4.s2", 16, 0x89fb6ba1u), ("r0.c5.s1", 33, 0u) /* 23 */, ("r0.c5.s2", 33, 0u) /* 23 */,
            ("r0.c6.s1", 30, 0u) /* 26 */, ("r0.c6.s2", 24, 0x8913c65eu), ("r0.c7.s1", 17, 0xba2c0159u), ("r0.c8.s1", 17, 0x6751cbaeu),
            ("r0.c8.s2", 16, 0x8819723du), ("r1.c0.s1", 28, 0xfc809e9cu), ("r1.c0.s2", 38, 0x38a7594au), ("r1.c2.s1", 47, 0u) /* 35 */,
            ("r1.c2.s2", 27, 0u) /* 19 */, ("r1.c3.s1", 33, 0u) /* 28 */, ("r1.c3.s2", 35, 0u) /* 30 */, ("r1.c4.s1", 9, 0x5864f83au),
            ("r1.c5.s1", 31, 0u) /* 21 */, ("r1.c5.s2", 19, 0u) /* 14 */, ("r1.c6.s1", 20, 0xe18450feu), ("r1.c6.s2", 30, 0x1df97df1u),
            ("r1.c7.s1", 18, 0x10eecfdau), ("r1.c8.s1", 18, 0x863c6f66u), ("r1.c8.s2", 22, 0x820fa9a3u), ("r2.c0.s1", 26, 0u) /* 21 */,
            ("r2.c0.s2", 38, 0x50077215u), ("r2.c1.s1", 57, 0u) /* 45 */, ("r2.c2.s2", 40, 0u) /* 32 */, ("r2.c3.s2", 38, 0u) /* 28 */,
            ("r2.c4.s1", 14, 0x9e55b2cdu), ("r2.c4.s2", 13, 0xaf98ed67u), ("r2.c5.s1", 20, 0x407e5b59u), ("r2.c5.s2", 25, 0x946abe52u),
            ("r2.c6.s2", 26, 0xccd8db0au), ("r2.c7.s1", 18, 0u) /* 15 */, ("r2.c7.s2", 16, 0xcc710ebbu), ("r3.c0.s1", 54, 0u) /* 44 */,
            ("r3.c0.s2", 31, 0xa33ed8a7u), ("r3.c1.s2", 43, 0u) /* 31 */, ("r3.c3.s1", 22, 0xffee9ef7u), ("r3.c3.s2", 28, 0x9acdf986u),
            ("r3.c4.s1", 6, 0xa886212eu), ("r3.c4.s2", 14, 0x31e99332u), ("r3.c5.s1", 34, 0u) /* 29 */, ("r3.c5.s2", 33, 0u) /* 28 */,
            ("r3.c6.s1", 25, 0x5ac95ea8u), ("r3.c6.s2", 25, 0xb6e47cbdu), ("r3.c7.s1", 19, 0x8d7d1bebu), ("r3.c7.s2", 25, 0u) /* 19 */,
            ("r4.c0.s1", 31, 0x0789e912u), ("r4.c1.s2", 44, 0u) /* 36 */, ("r4.c3.s1", 44, 0u) /* 39 */, ("r4.c3.s2", 21, 0x1e09f077u),
            ("r4.c4.s1", 16, 0x0ee60723u), ("r4.c5.s1", 32, 0u) /* 22 */, ("r4.c6.s1", 30, 0u) /* 26 */, ("r4.c6.s2", 25, 0x1906530fu),
            ("r4.c7.s1", 13, 0x06326cf5u), ("r4.c8.s1", 17, 0xc52ea6acu), ("r5.c0.s1", 50, 0xb9a5ad44u), ("r5.c0.s2", 40, 0x06d225aau),
            ("r5.c1.s1", 24, 0x0703065eu), ("r5.c1.s2", 30, 0u) /* 26 */, ("r5.c3.s1", 38, 0x7619e755u), ("r5.c4.s1", 14, 0xbebd2582u),
            ("r5.c5.s1", 32, 0u) /* 22 */, ("r5.c5.s2", 25, 0u) /* 20 */, ("r5.c6.s1", 20, 0xdfc16bfdu), ("r5.c6.s2", 25, 0x2ffa73a8u),
            ("r5.c7.s2", 20, 0x1334c1deu), ("r5.c8.s2", 20, 0u) /* 14 */,
        };

        [Test]
        public void TheRollIsRoll1sButForTheHitPoints()
        {
            var s = NewState();
            var stripped = new List<string>();
            var hp = new Dictionary<string, (int Hp, uint Crc)>();
            for (int race = 0; race < 6; race++)
                for (int c = 0; c < 9; c++)
                    for (int seed = 1; seed <= 2; seed++)
                    {
                        var p = Roll(s, race, c, seed);
                        int slot = (race + c + seed) & 3;
                        string ab = string.Concat(Enumerable.Range(1, 12).Select(k => p.Record[0x32 + k].ToString("x2")));
                        string line = $"roll.r{race}.c{c}.s{seed} slot={slot} ab={ab} str={p.Ability(0, 0)} hp={p.HitPoints}/{p.MaxHitPoints} " +
                                      $"lvl={p.Level(0)},{p.Level(1)},{p.Level(2)} xp={p.Experience(0)},{p.Experience(1)},{p.Experience(2)} age={p.Age} " +
                                      $"work={s.HpMax},{s.HpMin} crc={RecordCrc(p):x8} rest=same";
                        stripped.Add(Regex.Replace(Regex.Replace(line, @" crc=\w+", ""), @" hp=0/\d+", " "));
                        hp[$"r{race}.c{c}.s{seed}"] = (p.MaxHitPoints, RecordCrc(p));
                    }
            // roll1's 108 lines without the hit points and the record's CRC: abilities, levels, experience, age and the
            // limits' bounds as the original's, so the dice are drawn as there
            AssertLines("roll", stripped, 108, 0x1b5805d5u);
            foreach (var (id, expectHp, expectCrc) in FixedHitPoints)
            {
                Assert.That(hp[id].Hp, Is.EqualTo(expectHp), $"roll.{id}: hit points");
                if (expectCrc != 0) Assert.That(hp[id].Crc, Is.EqualTo(expectCrc), $"roll.{id}: the record as roll1's");
            }
        }

        [Test]
        public void TheLimitsAreRoll1s()
        {
            var cases = new (string Name, int Race, int C0, int C1, int C2, int Str, int Pct, int Con, int Lv0, int Lv1, int HpMax)[]
            {
                ("str18", 0, 0, -1, -1, 18, 0, 12, 5, 0, 30), ("str18.mage", 0, 4, -1, -1, 18, 0, 12, 5, 0, 12),
                ("pct150", 0, 0, -1, -1, 18, 150, 12, 5, 0, 30), ("ranger2", 0, 3, 2, -1, 18, 40, 12, 5, 5, 20),
                ("con3", 0, 0, -1, -1, 12, 0, 3, 5, 0, 20), ("con3.cleric", 0, 3, -1, -1, 12, 0, 3, 5, 0, 20),
                ("hp1000", 0, 0, -1, -1, 12, 0, 12, 5, 0, 1000), ("hp0", 0, 0, -1, -1, 12, 0, 12, 0, 0, 0),
            };
            var s = NewState();
            var lines = new List<string>();
            for (int i = 0; i < cases.Length; i++)
            {
                var L = cases[i];
                int slot = i & 3;
                var p = s.Party[slot];
                p.Fill(0);
                p.Race = L.Race; p.SetClass(0, L.C0); p.SetClass(1, L.C1); p.SetClass(2, L.C2); p.Name = "TEST";
                for (int k = 0; k < 6; k++) p.SetAbility(k, 0, 12);
                p.SetAbility(0, 0, L.Str); p.SetAbility(6, 0, L.Pct); p.SetAbility(2, 0, L.Con);
                p.SetLevel(0, L.Lv0); p.SetLevel(1, L.Lv1); p.MaxHitPoints = L.HpMax;
                s.Slot = slot;
                CreationRules.ApplyLimits(s);
                string ab = string.Concat(Enumerable.Range(0, 14).Select(k => p.Record[0x32 + k].ToString("x2")));
                lines.Add($"limits.{L.Name} slot={slot} ab={ab} hp={p.MaxHitPoints} ac={p.ArmourClassBase} work={s.HpMax},{s.HpMin} crc={RecordCrc(p):x8} rest=same");
            }
            AssertLines("limits", lines, 8, 0x88957d25u);
        }

        [Test]
        public void TheRollCountsTheConstitutionPerLevel()
        {
            // roll1's case r0.c5.s1: a human thief of level 6 with constitution 17, which gives 2 hit points per level in
            // the upper bound's row. The original added the bonus once and printed 23 (21 from the dice); per level the
            // same dice give 21 + 12 = 33.
            var s = NewState();
            var p = Roll(s, 0, 5, 1);
            Assert.That(p.Level(0), Is.EqualTo(6));
            Assert.That(p.Ability(CreationRules.AbilityConstitution, 0), Is.EqualTo(17));
            Assert.That(p.MaxHitPoints, Is.EqualTo(33), "B008: the bonus per level (the original's one-time bonus gave 23)");
            p = Roll(s, 1, 6, 1);
            Assert.That(p.MaxHitPoints, Is.EqualTo(20), "a fighter / cleric whose bonus is 0 keeps the original's hit points");
        }

        // ---- sted2: the attribute editor ------------------------------------------------------------------------------

        [Test]
        public void TheAttributeEditorIsSted2s()
        {
            int[] cl = { 0, 0, 1, 2, 3, 4, 5, 0, 1, 2 };
            var r = new Template.Rand(3112);
            var s = NewState();
            var lines = new List<string>();
            uint cc = 0;
            for (int n = 0; n < 600; n++)
            {
                int slot = r.Below(2);
                s.Slot = slot;
                foreach (var m in s.Party) m.Fill(0);
                var p = s.Party[slot];
                p.Race = r.Below(6);
                p.SetClass(0, cl[r.Below(10)]); p.SetClass(1, -1); p.SetClass(2, -1);
                if (r.Below(4) == 0) { p.SetClass(1, cl[r.Below(10)]); if (r.Below(2) != 0) p.SetClass(2, cl[r.Below(10)]); }
                for (int k = 0; k < 7; k++) { int v = 3 + r.Below(16); p.SetAbility(k, 0, v); p.SetAbility(k, 1, v); }
                if (r.Below(2) != 0)
                {
                    p.SetAbility(0, 0, 18);
                    p.SetAbility(6, 0, r.Below(3) != 0 ? r.Below(101) : (r.Below(2) != 0 ? 1 : 100));
                }
                p.MaxHitPoints = r.Below(6) != 0 ? 1 + r.Below(60) : r.Below(1100);
                p.HitPoints = p.MaxHitPoints;
                for (int k = 0; k < 3; k++) p.SetLevel(k, 1 + r.Below(3));
                int x = 0x5b + r.Below(0x7a);
                if (r.Below(3) == 0) { int a = 10 * r.Below(6); x = 0x60 + a + r.Below(10); }
                else if (r.Below(4) == 0) x = 0xc4 + r.Below(10);
                int nact = 1 + r.Below(5);
                var acts = new (bool Raise, int Button)[nact];
                for (int k = 0; k < nact; k++) { bool raise = r.Below(2) != 0; acts[k] = (raise, r.Below(4) != 0 ? 1 : 2); }

                s.StatSelected = CreationRules.StatLineAt(x);
                foreach (var (raise, button) in acts) { s.Buttons = button; CreationRules.AdjustStat(s, raise); }
                s.StatSelected = -1;
                uint state = RecordCrc(p);
                cc = Template.CrcLong(cc, (int)state);
                if (n < 60)
                    lines.Add($"sted.{n} slot={slot} race={p.Race} cls={p.Class(0)},{p.Class(1)},{p.Class(2)} x={x} acts={nact} -> str={p.Ability(0, 0)}/{p.Ability(6, 0)} " +
                              $"abil={p.Ability(1, 0)},{p.Ability(2, 0)},{p.Ability(3, 0)},{p.Ability(4, 0)},{p.Ability(5, 0)} hpmax={p.MaxHitPoints} sel={s.StatSelected} state={state:x8}");
            }
            lines.Add($"sted.crc={cc:x8}");
            AssertLines("sted", lines, 61, 0xd7d72845u);
        }

        // ---- chgen6 chars.: the finished records -----------------------------------------------------------------------

        [Test]
        public void TheFinishedRecordsAreChgen6s()
        {
            uint[] all = { 0x24fa661fu, 0x381f2256u, 0xc6114981u, 0xce00305fu, 0x71338221u, 0x0cc25bd5u, 0x3a8d064cu, 0x216c0ba2u };
            // the line "p0(cls=... str=rolled,current,percentile hp=hp/max)" of each case
            var p0 = new[] { "0,-1,-1 16,16,14 23/23", "3,-1,-1 14,14,12 31/31", "4,-1,-1 12,12,10 9/9", "2,3,-1 10,10,8 2/2",
                             "0,4,3 8,8,6 13/13", "5,4,-1 6,6,4 8/8", "3,-1,4 4,4,18 15/15", "1,-1,-1 17,17,17 8/8" };
            int[] c0 = { 0, 3, 4, 2, 0, 5, 3, 1 }, c1 = { -1, -1, -1, 3, 4, 4, -1, -1 }, c2 = { -1, -1, -1, -1, 3, -1, 4, -1 };
            for (int seed = 0; seed < 8; seed++)
            {
                var s = NewState();
                var r = new Template.Rand((uint)seed);
                s.Slot = 0;
                foreach (var m in s.Party) m.Fill(0);
                for (int i = 0; i < 4; i++)
                {
                    var p = s.Party[i];
                    p.Name = $"HERO{i}";
                    p.Face = r.Below(23); p.Sex = r.Below(2); p.SetClass(0, r.Below(6)); p.SetClass(1, -1); p.SetClass(2, -1);
                    for (int k = 0; k < 14; k++) p.Record[0x32 + k] = (byte)(3 + r.Below(16));
                    p.HitPoints = 2 + r.Below(30); p.MaxHitPoints = p.HitPoints + r.Below(5); p.Race = r.Below(6);
                }
                s.Party[0].Alignment = r.Below(9);
                for (int i = 0; i < 2; i++)
                {
                    var p = s.Party[i];
                    p.SetClass(0, c0[(seed + i * 3) & 7]); p.SetClass(1, c1[(seed + i * 3) & 7]); p.SetClass(2, c2[(seed + i * 3) & 7]);
                    for (int k = 0; k < 0x20; k++) p.Record[0x10b + k] = 0x33;
                    p.ArmourClassBase = 0x44; p.Caster = 0x7f;
                }
                CreationRules.FinishRecords(s);
                var file = s.Party.SelectMany(m => m.Record).ToArray();
                Assert.That(file.Length, Is.EqualTo(2336), "CHARS: four records of 0x248 bytes");
                Assert.That(Template.Crc(0, file), Is.EqualTo(all[seed]), $"chars.s{seed}: the four records");
                Character c = s.Party[0].ToCharacter();
                Assert.That($"{c.ClassIds[0]},{c.ClassIds[1]},{c.ClassIds[2]} {c.BaseAbility[0]},{c.Ability[0]},{c.BaseExceptionalStrength} {c.HitPoints}/{c.MaxHitPoints}",
                            Is.EqualTo(p0[seed]), $"chars.s{seed}: member 0 read back");
                Assert.That(c.Record, Is.EqualTo(s.Party[0].Record), "the parsed character carries the whole record");
            }
        }

        // ---- chgen6 init., and the small steps the screens call --------------------------------------------------------

        [Test]
        public void TheRecordsStartAsChgen6sAndTheSmallStepsSetTheirFields()
        {
            var s = NewState();
            CreationRules.Init(s);
            // chgen6 "init.s0.party0=5c7f1e48 ffff": every byte 0xFF but the hand cooldowns, temporary hit points and armour absorption (0x10B to 0x11A)
            Assert.That(RecordCrc(s.Party[1]), Is.EqualTo(0x5c7f1e48u), "a record after chargen_init");
            Assert.That(s.Party[2].Status, Is.EqualTo(0xFFFF));
            CreationRules.StartMember(s, 1);
            var m = s.Current;
            m.SetClass(0, CreationRules.ClassFighter); m.SetClass(1, CreationRules.ClassMage);
            CreationRules.ClearClasses(s);
            Assert.That(new[] { m.Class(0), m.Class(1), m.Class(2) }, Is.EqualTo(new[] { -1, -1, -1 }), "the class screen starts over");
            m.ArmourClassBase = 10;
            m.SetAbility(CreationRules.AbilityDexterity, CreationRules.Rolled, 17);
            Assert.That(CreationRules.ArmourClassShown(s), Is.EqualTo(7), "armour class 10 with dexterity 17 (-3)");
            m.SetAbility(CreationRules.AbilityDexterity, CreationRules.Rolled, 3);
            Assert.That(CreationRules.ArmourClassShown(s), Is.EqualTo(14), "armour class 10 with dexterity 3 (+4)");
            CreationRules.Keep(s);
            Assert.That(s.Made[1], Is.True);
            Assert.That(m.Status, Is.EqualTo(0));
            CreationRules.Discard(s);
            Assert.That(s.Made[1], Is.False);
            Assert.That(m.Status, Is.EqualTo(CreationRules.StatusGone));
        }

        // ---- smoke test: two members made the way the screens call the rules, read back with Character.Parse ------------

        // The steps of one member: sex, race, classes (taken as the screens take them), alignment, portrait, the review,
        // the name, kept.
        static void Make(CreationState s, int slot, int sex, int race, int[] classes, int alignment, int face, uint ticks, string name)
        {
            CreationRules.StartMember(s, slot);
            var m = s.Current;
            m.Sex = sex;
            m.Race = race;
            CreationRules.ClearClasses(s);
            var allowed = new bool[6];
            for (int k = 0; k < classes.Length; k++)
            {
                Assert.That(CreationRules.AllowedClasses(s, allowed, k) && allowed[classes[k]], Is.True, $"{name}: class {classes[k]} in slot {k}");
                m.SetClass(k, classes[k]);
            }
            CreationRules.OrderClasses(s);
            CreationRules.AllowedAlignments(s, allowed);
            Assert.That(allowed[alignment], Is.True, $"{name}: alignment");
            m.Alignment = alignment;
            m.Face = face;
            CreationRules.BeginReview(s, ticks);
            CreationRules.RollCharacter(s); // the reroll card
            m.Name = name;
            CreationRules.Keep(s);
        }

        [Test]
        public void TwoMembersAreMadeAndReadBack()
        {
            var s = NewState();
            CreationRules.Init(s);
            Make(s, 0, 1, CreationRules.RaceElf, new[] { CreationRules.ClassMage, CreationRules.ClassFighter }, CreationRules.AlignChaoticGood, 13, 1234, "EHLIANNA");
            Make(s, 1, 0, CreationRules.RaceDwarf, new[] { CreationRules.ClassCleric, CreationRules.ClassFighter }, CreationRules.AlignChaoticGood, 1, 98765, "ANVIL");
            Assert.That(s.Made, Is.EqualTo(new[] { true, true }));
            Character[] party = CreationRules.Finish(s, item => 0);
            Assert.That(party, Has.Length.EqualTo(4));
            for (int i = 0; i < 2; i++)
            {
                Character c = party[i], back = Character.Parse(c.Record, 0, Layout);
                var m = s.Party[i];
                Assert.That(c.Status, Is.EqualTo(0), $"member {i}: status");
                Assert.That(back.Name, Is.EqualTo(i == 0 ? "EHLIANNA" : "ANVIL"));
                Assert.That(new[] { back.ClassIds[0], back.ClassIds[1], back.ClassIds[2] }, Is.EqualTo(new[] { CreationRules.ClassFighter, i == 0 ? CreationRules.ClassMage : CreationRules.ClassCleric, -1 }),
                            $"member {i}: classes in their order");
                Assert.That(back.Levels[0], Is.EqualTo(5), $"member {i}: fighter of level 5 with half the starting experience");
                Assert.That(back.Experience[0], Is.EqualTo(17502u));
                Assert.That(back.HitPoints, Is.EqualTo(back.MaxHitPoints).And.GreaterThan(0), $"member {i}: hit points at the maximum");
                Assert.That(back.BaseArmourClass, Is.EqualTo(10));
                Assert.That(back.Caster, Is.EqualTo(i == 0 ? CreationRules.CasterMage : CreationRules.CasterPriest));
                for (int k = 0; k < 6; k++) Assert.That(back.Ability[k], Is.EqualTo(back.BaseAbility[k]), $"member {i}: current score {k} = rolled");
                Assert.That(back.Items[16], Is.Not.EqualTo(-1), $"member {i}: body armour from the starting equipment");
                Assert.That(BitConverter.ToUInt16(c.Record, 0x18), Is.EqualTo(m.Age).And.GreaterThan(i == 0 ? 100 : 40), $"member {i}: age in the record");
                Assert.That(c.Record.Skip(0x10B).Where((b, at) => 0x10B + at != Layout.CasterAt).All(b => b == 0), Is.True, $"member {i}: run-time part cleared but the caster byte");
            }
            for (int i = 2; i < 4; i++)
            {
                Assert.That(party[i].IsEmpty, Is.True, $"member {i}: empty");
                Assert.That(party[i].Record.Where((b, at) => (at < 0x10B || at >= 0x10B + 8) && (at < Layout.TempHpAt || at >= Layout.TempHpAt + 4)
                                                          && (at < Layout.ArmourAbsorbAt || at >= Layout.ArmourAbsorbAt + 4)).All(b => b == 0xFF), Is.True,
                            $"member {i}: 0xFF but the cleared hand cooldowns, temporary hit points and armour absorption");
            }
        }
    }
}
