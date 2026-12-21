// SPDX-License-Identifier: GPL-3.0-only
// The draw list (Simulation/View/DrawList.cs, DrawScene.cs, SpriteFrames.PickFrame) against revenloft-re's own tests:
// the projection (tests/engine/view/x86/t_vmath.c, vmath.txt), the collectors' use of the random generator
// (tests/engine/view/t_vcol.c, vcol.txt: per case the count, the projections and the generator's next value) and the
// picture for the view (tests/engine/view/t_view2.c, view2.txt: the printed cases). The records are rebuilt from the
// drivers' own generator (t_rand, tests/t.c). Pictures per state, the draw pass and the hand buttons' target from the code.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;
using NUnit.Framework;

namespace DreamForge.Tests.View
{
    public class DrawListTests
    {
        /// <summary>The drivers' generator (revenloft-re tests/t.c: t_seed, t_rand, t_rand_n), 32 bits.</summary>
        sealed class TRand
        {
            uint state;
            public TRand(uint seed) { state = seed; }
            uint Next()
            {
                state = state * 1103515245u + 12345u;
                uint hi = (state >> 16) & 0xffff;
                state = state * 1103515245u + 12345u;
                return hi << 16 | ((state >> 16) & 0xffff);
            }
            public int N(int n) => (int)(Next() % (uint)n);
        }

        /// <summary>The game's numbers (Strahd's figure types, flickering missiles, glow, two-layer fixtures), as the original's code names them.</summary>
        static DrawTables OriginalTables()
        {
            var t = StrahdDrawList.SetNumbers(new DrawTables());
            t.TwoLayerFirst = StrahdsPossession.Profile.Sprites.TwoLayerFirst;
            t.TwoLayerLast = StrahdsPossession.Profile.Sprites.TwoLayerLast;
            return t;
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

        // ---- projection (vmath.txt, project.fixed*) ----

        [TestCase(0x10000, 0, 0x00a0, 0x1dd8)]
        [TestCase(0x7800, 0, 0x1111, 0)]
        [TestCase(0x7801, 0, 0x00a0, 0x4ba2)]
        [TestCase(0x77ff, 0, 0x1111, 0)]
        [TestCase(0x2000, 0, 0x1111, 0)]
        [TestCase(0, 0, 0x1111, 0)]
        [TestCase(-0x10000, 0, 0x1111, 0)]
        [TestCase(0x30000, 0x8000, 0x00bb, 0x090e)]
        [TestCase(0x30000, -0x8000, 0x0085, 0x090e)]
        [TestCase(0x120000, 0x40000, 0x00c3, 0x0174)]
        [TestCase(0x8000, 0x30000, 0x05a0, 0x4610)]
        public void ThePointIsProjectedAsTheOriginalDoes(int da, int db, int column, int size)
        {
            var camera = new ViewCamera(originX: 0x100000, originY: 0x200000, sin: 0, cos: 0xffff, middleColumn: 160, focalColumns: 160, wallScale: 0x1a0000);
            int col = 0x1111;
            camera.Project(0x200000 + da, 0x100000 + db, ref col, out int got);
            Assert.That(((ushort)col, got), Is.EqualTo((column, size)));
        }

        [Test]
        public void ARandomCameraProjectsAsTheOriginal()
        {
            // project.random3000: origins, a turned camera (sine and cosine as sign and magnitude), focal length, middle and scale at random
            var r = new TRand(99);
            uint Trig() { uint m = (uint)r.N(0x10000); return m | (r.N(2) != 0 ? 0x80000000u : 0); }
            uint crc = 0;
            int seen = 0;
            for (int k = 0; k < 3000; k++)
            {
                int ox = r.N(0x400000), oy = r.N(0x400000);
                int cos = (int)Trig(), sin = (int)Trig();
                int focal = r.N(400), middle = r.N(320), scale = r.N(0x400000);
                int a = oy + r.N(0x100000) - 0x80000, b = ox + r.N(0x100000) - 0x80000;
                int col = 0x1111;
                new ViewCamera(ox, oy, sin, cos, middle, focal, scale).Project(a, b, ref col, out int size);
                crc = CrcLong(CrcLong(crc, (short)col), (ushort)size);
                if (size != 0) seen++;
            }
            Assert.That((crc.ToString("x8"), seen), Is.EqualTo(("2ac0c902", 227 + 1136)), "vmath.txt: project.random3000 crc, visible-lo + visible-hi");
        }

        // ---- the collectors' random numbers (vcol.txt) ----

        // per case: count before, count after, projections, the generator's next value
        static readonly string Monsters = "398 400 2 28322;5 8 5 19661;3 8 5 19564;5 9 4 2340;4 8 5 22290;398 398 0 7269;3 5 3 9125;4 8 5 9994;5 11 6 24572;3 4 1 12720;" +
            "398 400 2 7250;4 4 0 15446;1 7 8 14490;3 3 1 18172;1 4 4 3151;398 400 3 20898;1 5 5 20821;5 9 4 23624;2 6 4 3500;4 6 2 26349;" +
            "398 400 4 18946;1 3 2 29075;2 5 3 14054;0 3 3 31801;2 5 3 17071;398 400 2 8410;3 7 4 19506;0 1 1 4485;1 4 3 15196;1 6 5 15297;" +
            "398 400 6 30642;0 1 1 9936;5 10 5 13321;4 6 2 4660;5 8 3 30409;398 400 3 15388;3 9 6 27584;5 6 1 18114;2 4 2 3093;2 7 5 20840;" +
            "398 400 4 5819;5 8 3 910;5 6 2 25017;3 7 5 26292;0 7 8 7695;398 400 5 31802;3 6 3 23142;1 5 4 14481;3 4 4 5820;1 4 3 29927;" +
            "398 400 4 21266;1 5 4 12606;0 4 4 3945;1 2 1 28052;4 5 2 24900;398 400 6 10730;1 1 1 27625;2 4 2 12604;5 6 2 30351;4 6 2 15330;" +
            "398 399 2 309;0 3 5 24302;4 10 6 15641;3 8 6 6980;2 10 8 21015;398 400 3 22427;1 2 1 13766;5 8 3 5105;2 8 6 29212;2 4 2 28959;" +
            "398 400 3 11891;0 1 1 31685;0 4 4 16664;5 8 4 1643;5 8 4 10015;398 400 4 1355;4 8 4 25462;5 8 3 16801;5 6 1 24842;0 3 3 9821;" +
            "398 400 5 23587;4 7 3 22231;3 5 2 30836;0 1 1 15272;2 3 1 11918;398 399 2 17998;4 7 3 2977;0 6 6 28497;3 3 0 5703;0 2 2 23450;" +
            "398 400 3 2515;5 7 2 26622;5 6 1 11155;0 3 3 28901;5 9 5 640;398 400 5 31627;2 8 7 16086;5 9 5 7425;3 5 2 31532;4 7 3 25891;" +
            "398 400 4 22058;3 7 4 5550;2 4 4 30825;1 5 5 20996;0 2 2 27510;398 400 5 12488;0 3 4 27782;5 8 3 15214;5 8 3 193;2 4 3 1800;" +
            "398 400 5 25907;1 7 6 17246;0 2 5 8585;3 6 4 32693;3 6 4 8371;398 399 1 26118;5 7 2 6710;3 4 1 28844;4 6 3 22157;2 2 0 31569";
        static readonly string Missiles = "1 1 2 908;399 400 3 19564;2 6 5 29563;2 3 1 24107;1 2 1 9994;0 1 1 13383;399 400 6 14011;2 3 1 425;1 2 2 19081;2 5 4 4968;" +
            "1 1 1 23624;399 400 3 10768;3 8 5 17783;1 3 4 17514;1 5 5 19041;3 8 5 24260;399 400 2 11249;1 2 1 20927;2 6 4 9028;0 0 0 27683;" +
            "0 0 1 13571;399 400 5 23442;0 0 1 18114;0 4 4 4002;3 7 4 22657;2 4 2 25222;399 400 4 27200;2 3 1 13088;2 4 2 16672;1 3 2 17631;" +
            "2 3 1 3518;399 400 1 22174;3 5 4 8061;2 3 1 26717;2 3 2 12604;1 2 3 31260;399 400 1 17147;2 6 5 3035;0 1 1 21691;0 4 4 7578;" +
            "3 4 1 26234;399 400 5 12121;1 3 3 30777;1 6 5 20400;1 5 4 2552;1 2 3 21207;399 400 2 7095;3 5 3 25750;2 4 3 11638;1 5 4 30293;" +
            "0 2 2 9418;399 400 2 14617;3 4 2 20724;1 2 1 6611;0 1 2 25267;2 4 2 11155;399 400 4 12678;0 2 3 15698;2 5 3 1585;2 6 6 14564;" +
            "2 2 0 6128;399 400 2 24784;1 2 3 10671;1 1 1 29327;1 3 2 15214;3 5 3 29071;399 400 2 18964;0 0 0 5645;1 3 2 24300;0 4 4 9795;" +
            "0 3 3 28844;399 400 2 14731;1 3 3 3530;3 5 2 23287;0 3 4 10276;2 6 4 24623;399 400 2 17022;1 1 0 28360;1 3 2 23768;3 8 6 135;" +
            "0 5 5 30514;399 400 4 17503;0 0 1 23334;0 1 1 9221;0 1 1 30281;1 2 1 30995;399 400 6 32420;3 6 3 18308;0 1 1 4195;2 4 2 22851;" +
            "2 4 2 8738;399 400 1 27394;0 1 2 5454;0 1 1 31937;0 2 2 17824;2 2 1 3712;399 400 4 22367;1 3 4 8255;2 5 4 6314;0 3 3 12798;" +
            "2 4 3 7572;399 399 1 17341;3 5 4 6416;0 4 5 21884;0 4 4 12196;3 6 4 26427;399 400 4 19908;3 7 4 11972;2 7 6 27937;3 5 4 2745;" +
            "1 5 5 21401;399 400 4 20390;3 5 2 25944;1 2 2 11831;0 6 6 2567;3 5 2 16374;399 400 2 2262;0 3 3 18259;2 4 2 6805;1 2 2 25461";

        static void Position(TRand r, PlacedObject o)
        {
            int hi = r.N(0x40); o.Row = hi << 16 | r.N(0x10000);
            hi = r.N(0x20); o.Col = hi << 16 | r.N(0x10000);
        }

        [Test]
        public void TheCollectorsDrawTheirRandomNumbersInTheOriginalsOrder()
        {
            var monsters = Monsters.Split(';');
            var missiles = Missiles.Split(';');
            int[] dirs = { 1, 2, 4, 8, 16 }, flame = { 0, 3, 4, 7 }, mt = { 0, 1, 2, 5, 8, 0x10, 0x21, 0x51 };
            var got = new List<string>();
            var gotMissiles = new List<string>();
            for (int s = 0; s < 120; s++)
            {
                var r = new TRand((uint)(7000 + s));
                var types = new MonsterType[0x60];
                for (int i = 0; i < 0x60; i++)
                {
                    var ty = types[i] = new MonsterType { ImageBase = r.N(900), Views = dirs[r.N(5)], Frames = r.N(4), AttackPictures = r.N(3), Flee = r.N(3) };
                    ty.Light = r.N(3) != 0 ? 0 : 1 + r.N(5);
                    ty.Shade = r.N(200);
                    ty.Sequence = new byte[0x1c];
                    for (int k = 0; k < 0x1c; k++) ty.Sequence[k] = (byte)r.N(5);
                }
                var t = OriginalTables();
                int proj = 0;
                var scene = new DrawScene
                {
                    Tables = t, MonsterTypes = types, FogLimit = s % 7 == 0 ? 20 : 2,
                    Project = (int row, int col, ref int column, out int size) =>
                    {
                        proj++;
                        column = (short)((col >> 14) + 40);
                        size = (((row >> 16) & 0x3f) * 5 + ((col >> 16) & 0x1f)) & 0xff;
                        if (((row >> 16) & 7) == 7) size = 0;
                    },
                };
                scene.Facing = r.N(360);
                scene.MiddleColumn = r.N(4000);
                for (int k = 0; k < 4; k++) t.SpriteBase[k] = r.N(50) * (k + 1);
                var map = new int[64];
                for (int i = 0; i < 64; i++)
                {
                    int seen = r.N(5) != 0 ? 0x40 : 0;
                    map[i] = seen | (r.N(0x40) & 0x3f);
                }
                scene.InView = cell => (map[cell] & 0x40) != 0;
                int n = 1 + r.N(8);
                var figures = new List<PlacedObject>();
                for (int i = 0; i < n; i++)
                {
                    var m = new PlacedObject();
                    Position(r, m);
                    if (r.N(8) == 0) m.Flags |= PlacedObject.AbsentBit;
                    if (r.N(3) == 0) m.Flags |= PlacedObject.AmbientBit;
                    if (r.N(3) == 0) m.Flags |= 0x08000000;
                    m.Cell = r.N(64);
                    m.Type = mt[r.N(8)];
                    m.State = r.N(4);
                    m.Face = r.N(8);
                    m.Frame = r.N(8);
                    m.Top = r.N(4);
                    figures.Add(m);
                }
                scene.Monsters = figures;
                int count = s % 5 == 0 ? 398 : r.N(6), c0 = count;
                uint tk = (uint)(1000 + s * 17);
                scene.Ticks = () => tk;
                scene.Random.Seed((uint)(s * 3 + 1));
                proj = 0;
                count = new DrawList().CollectMonsters(scene, count);
                got.Add($"{c0} {count} {proj} {scene.Random.Next()}");

                n = 1 + r.N(6);
                var missileTypes = new ObjectType[16];
                for (int i = 0; i < 16; i++)
                {
                    missileTypes[i] = new ObjectType { ShapeBase = r.N(300) };
                    missileTypes[i].Views = r.N(2) != 0 ? 1 : dirs[r.N(5)];
                    missileTypes[i].Light = r.N(4) != 0 ? 0 : 1 + r.N(4);
                }
                t.MissileTypes = missileTypes;
                var shots = new List<PlacedObject>();
                for (int i = 0; i < n; i++)
                {
                    var q = new PlacedObject();
                    Position(r, q);
                    q.Cell = r.N(64);
                    q.Type = r.N(2) != 0 ? flame[r.N(4)] : r.N(16);
                    q.Frame = r.N(2) != 0 ? 4 : r.N(8);
                    shots.Add(q);
                }
                scene.Missiles = shots;
                scene.MissileCount = n;
                count = s % 5 == 1 ? 399 : r.N(4);
                c0 = count;
                scene.Random.Seed((uint)(s * 5 + 2));
                proj = 0;
                count = new DrawList().CollectMissiles(scene, count);
                gotMissiles.Add($"{c0} {count} {proj} {scene.Random.Next()}");
            }
            Assert.That(got, Is.EqualTo(monsters), "figures: count before and after, projections, the generator's next value");
            Assert.That(gotMissiles, Is.EqualTo(missiles), "missiles: the same");
        }

        // ---- the picture for the view (view2.txt, pick.s*) ----

        static readonly string[] Picks = {
            "pick.s0 k=0 t=2 nf=16 st=1 face=1 type=9 facing=187 param3=2713 f0=202 -> h=71",
            "pick.s1 k=1 t=12 nf=1 st=0 face=2 type=2c facing=302 param3=1042 f0=354 -> h=28",
            "pick.s2 k=0 t=25 nf=1 st=3 face=3 type=4e facing=72 param3=2840 f0=145 -> h=44",
            "pick.s3 k=1 t=38 nf=2 st=1 face=3 type=11 facing=186 param3=2333 f0=209 -> h=2",
            "pick.s4 k=0 t=5 nf=8 st=0 face=4 type=21 facing=347 param3=617 f0=94 -> h=42",
            "pick.s5 k=1 t=0 nf=8 st=3 face=5 type=16 facing=327 param3=156 f0=152 -> h=74",
            "pick.s6 k=0 t=2 nf=8 st=2 face=5 type=19 facing=82 param3=2550 f0=304 -> h=27",
            "pick.s7 k=1 t=15 nf=1 st=0 face=6 type=1b facing=212 param3=2043 f0=112 -> h=47",
            "pick.s8 k=0 t=28 nf=2 st=3 face=7 type=1e facing=326 param3=2677 f0=263 -> h=100",
            "pick.s9 k=1 t=41 nf=4 st=2 face=7 type=21 facing=50 param3=1320 f0=152 -> h=67",
            "pick.s10 k=0 t=0 nf=8 st=0 face=0 type=21 facing=323 param3=1936 f0=64 -> h=19",
            "pick.s11 k=1 t=22 nf=4 st=3 face=1 type=26 facing=206 param3=2893 f0=270 -> h=57",
            "pick.s12 k=1 t=35 nf=1 st=2 face=1 type=48 facing=336 param3=2386 f0=62 -> h=9",
            "pick.s13 k=0 t=2 nf=1 st=0 face=2 type=21 facing=184 param3=265 f0=162 -> h=74",
            "pick.s14 k=1 t=15 nf=2 st=3 face=3 type=21 facing=97 param3=882 f0=74 -> h=25",
            "pick.s15 k=0 t=1 nf=4 st=2 face=3 type=50 facing=231 param3=2007 f0=53 -> h=38",
            "pick.s16 k=1 t=41 nf=8 st=0 face=4 type=52 facing=346 param3=1500 f0=221 -> h=58",
            "pick.s17 k=0 t=25 nf=8 st=3 face=5 type=21 facing=214 param3=2111 f0=171 -> h=12",
            "pick.s18 k=1 t=38 nf=16 st=2 face=5 type=58 facing=230 param3=1627 f0=164 -> h=32",
            "pick.s19 k=0 t=6 nf=2 st=0 face=6 type=21 facing=161 param3=1584 f0=132 -> h=16",
            "pick.s20 k=1 t=1 nf=2 st=3 face=7 type=1d facing=11 param3=614 f0=107 -> h=2",
            "pick.s21 k=0 t=31 nf=8 st=2 face=7 type=21 facing=4 param3=1057 f0=93 -> h=15",
            "pick.s22 k=1 t=29 nf=8 st=0 face=0 type=22 facing=240 param3=1337 f0=307 -> h=14",
            "pick.s23 k=0 t=42 nf=8 st=3 face=1 type=25 facing=266 param3=831 f0=114 -> h=30",
            "pick.s700 k=1 t=0 nf=4 st=1 face=6 type=3d facing=344 param3=1244 f0=115 -> h=66",
            "pick.s1400 k=1 t=1 nf=4 st=0 face=2 type=32 facing=141 param3=346 f0=11 -> h=17",
            "pick.s2100 k=0 t=2 nf=16 st=0 face=7 type=46 facing=193 param3=613 f0=284 -> h=4",
            "pick.s2800 k=0 t=0 nf=16 st=3 face=3 type=1b facing=350 param3=2044 f0=181 -> h=61",
            "pick.s3500 k=1 t=1 nf=2 st=3 face=7 type=f facing=43 param3=2311 f0=77 -> h=49",
            "pick.s4200 k=1 t=2 nf=1 st=2 face=4 type=24 facing=199 param3=841 f0=350 -> h=5",
            "pick.s4900 k=0 t=0 nf=16 st=2 face=0 type=18 facing=12 param3=2844 f0=247 -> h=101",
            "pick.s5600 k=1 t=1 nf=8 st=1 face=4 type=4d facing=49 param3=1375 f0=144 -> h=87",
        };

        /// <summary>One case of the driver's loop: the group state, the fixtures and the record from seed 7000 + s.</summary>
        static string PickCase(int s, DrawScene scene, short[] groupColumn, out int h)
        {
            int[] nfs = { 1, 2, 4, 8, 16 };
            var r = new TRand((uint)(7000 + s));
            for (int i = 0; i < 10; i++)
            {
                groupColumn[i] = (short)r.N(360);
                scene.GroupFixture[i] = r.N(4);
            }
            var fixtures = new List<PlacedObject>();
            for (int i = 0; i < 4; i++) fixtures.Add(new PlacedObject { Face = r.N(8) });
            scene.Fixtures = fixtures;
            int k = r.N(2), t = s % 5 == 0 ? r.N(3) : r.N(45), nf = nfs[r.N(5)];
            int st = r.N(4), face = r.N(8), ty = r.N(3) == 0 ? 0x21 : r.N(0x60);
            var o = new PlacedObject { Type = ty };
            o.StateBits = st << 1 | face << 3 | r.N(2);
            int column = r.N(360), image = r.N(100);
            scene.MiddleColumn = r.N(2900);
            scene.Facing = r.N(360);
            h = image + SpriteFrames.PickFrame(scene, groupColumn, (SpriteKind)k, t, o, column, nf);
            return $"pick.s{s} k={k} t={t} nf={nf} st={st} face={face} type={ty:x} facing={scene.Facing} param3={scene.MiddleColumn} f0={column} -> h={h}";
        }

        [Test]
        public void ThePictureForTheViewIsTheOriginals()
        {
            var scene = new DrawScene { Tables = OriginalTables() };
            var groupColumn = new short[10];
            var got = new List<string>();
            uint crc = 0;
            for (int s = 0; s < 6000; s++)
            {
                string line = PickCase(s, scene, groupColumn, out int h);
                if (s < 24 || s % 700 == 0) got.Add(line);
                crc = Crc(CrcLong(crc, h), groupColumn.SelectMany(BitConverter.GetBytes).ToArray());
            }
            Assert.That(got, Is.EqualTo(Picks));
            Assert.That(crc.ToString("x8"), Is.EqualTo("37fc17ff"), "pick.crc: every case's picture and the group columns after it");
            // the sprite base is added last (pick.base): type 5, column 100, picture 3, the group state of the last case
            var bases = new List<int>();
            for (int k = 0; k < 2; k++)
            {
                scene.Tables.SpriteBase[k] = 1000;
                scene.MiddleColumn = 1000;
                scene.Facing = 7;
                bases.Add(3 + SpriteFrames.PickFrame(scene, groupColumn, (SpriteKind)k, 9, new PlacedObject { Type = 5 }, 100, 8));
                scene.Tables.SpriteBase[k] = 0;
            }
            Assert.That(bases, Is.EqualTo(new[] { 1010, 1009 }));
        }

        [Test]
        public void TwoLayerFixturesCountTheSecondHalfOfTheirViewsDown()
        {
            // pick.layer: fixture types 0x3c to 0x43 with 16 views
            var scene = new DrawScene { Tables = OriginalTables() };
            var groupColumn = new short[10];
            uint crc = 0;
            int nonzero = 0;
            for (int s = 0; s < 400; s++)
            {
                var r = new TRand((uint)(8800 + s));
                int type = 0x3c + s % 8;
                var o = new PlacedObject { Type = type, Face = r.N(8) };
                int column = r.N(360);
                scene.MiddleColumn = r.N(2900);
                scene.Facing = r.N(360);
                int h = SpriteFrames.PickFrame(scene, groupColumn, SpriteKind.Fixture, type, o, column, 16);
                if (h != 0) nonzero++;
                crc = CrcLong(crc, h);
            }
            Assert.That((crc.ToString("x8"), nonzero), Is.EqualTo(("1ece17d1", 352)));
        }

        // ---- pictures per state (sprites.c:170-201) ----

        /// <summary>A scene of one figure in view at size 0x200, column 0x80, facing the party (view step 0).</summary>
        static DrawScene OneFigure(MonsterType type, int number, PlacedObject figure)
        {
            var types = new MonsterType[0x60];
            types[number] = type;
            figure.Type = number;
            return new DrawScene
            {
                Tables = OriginalTables(), MonsterTypes = types, Monsters = new[] { figure }, InView = _ => true,
                Facing = 0, MiddleColumn = 0x80, Ticks = () => 1234,
                Project = (int row, int col, ref int column, out int size) => { column = 0x80; size = 0x200; },
            };
        }

        static int Picture(DrawScene s)
        {
            var list = new DrawList();
            list.Build(s);
            Assert.That(list.Count, Is.EqualTo(1));
            return list[0].Image;
        }

        // base 0, 8 views, 4 frames, 3 attack pictures, flee 1: walking 0-31, state 1 32-34, state 2 36-38, state 3 35 or 39
        static MonsterType Zombie() => new MonsterType { ImageBase = 0, Views = 8, Frames = 4, AttackPictures = 3, Flee = 1 };

        [Test]
        public void AFiguresPictureFollowsItsState()
        {
            // face 4 against the party's facing 0: the view of the front (step 0)
            Assert.That(Picture(OneFigure(Zombie(), 0, new PlacedObject { Face = 4, Frame = 2 })), Is.EqualTo(16), "walking, frame 2: row 2 of 8 views");
            Assert.That(Picture(OneFigure(Zombie(), 0, new PlacedObject { Face = 4, State = 1 })), Is.EqualTo(32), "attack begins");
            Assert.That(Picture(OneFigure(Zombie(), 0, new PlacedObject { Face = 4, State = 2 })), Is.EqualTo(36), "attack done");
            Assert.That(Picture(OneFigure(Zombie(), 0, new PlacedObject { Face = 6, State = 2 })), Is.EqualTo(38), "attack done, seen from the side: view step 2");
            Assert.That(Picture(OneFigure(Zombie(), 0, new PlacedObject { Face = 4, State = 1, Flags = PlacedObject.AmbientBit, Top = 2 })), Is.EqualTo(32), "a fluttering figure attacks like the others");
            var seq = Zombie();
            seq.Sequence = new byte[] { 3, 2, 1, 0, 0, 0, 0, 0 };
            Assert.That(Picture(OneFigure(seq, 0, new PlacedObject { Face = 4, Frame = 1, Flags = 0x08000000 })), Is.EqualTo(16), "frame 1 of the sequence shows row 2");
            Assert.That(Picture(OneFigure(Zombie(), 0x51, new PlacedObject { Face = 6, Frame = 1, Top = 2, Flags = PlacedObject.AmbientBit })), Is.EqualTo(4 * 2 + 1 + 2),
                "the mode-row figure: frames * mode + frame, plus the view (face 6: step 2)");
        }

        [Test]
        public void AHitFigureShowsOneOfTwoPicturesSeededByItsNumberAndReseedsFromTheTicks()
        {
            var s = OneFigure(Zombie(), 0, new PlacedObject { Face = 4, State = 3 });
            int coin = (int)((uint)new OriginalRandom(0).Next() * 2 >> 15);
            Assert.That(Picture(s), Is.EqualTo(32 + coin * 4 + 3), "state 3: after the walking block, the attack pictures + 1 per coin, + the attack pictures");
            Assert.That(s.Random.Next(), Is.EqualTo(new OriginalRandom(1234).Next()), "the generator is seeded from the ticks after the draw");
        }

        [Test]
        public void TheTwoLayerFigureHasItsOwnFramesAndIsDrawnSmallerInTwoLayers()
        {
            var strahd = new MonsterType { ImageBase = 279, Views = 1, Frames = 4, AttackPictures = 6, Flee = 1 };
            Assert.That(Picture(OneFigure(strahd, 8, new PlacedObject { Frame = 2 })), Is.EqualTo(281), "standing: frame");
            Assert.That(Picture(OneFigure(strahd, 8, new PlacedObject { State = 2, Top = 2 })), Is.EqualTo(279 + 9), "mode 2 (shoots), attack done: mode * 2 + 4 + 1");
            Assert.That(Picture(OneFigure(strahd, 8, new PlacedObject { Top = 3, Frame = 1 })), Is.EqualTo(279 + 13), "mode 3: frame + 12");
            var s = OneFigure(strahd, 8, new PlacedObject { State = 3 });
            s.Random.Seed(99);
            int coin = (int)((uint)new OriginalRandom(99).Next() * 2 >> 15);
            var list = new DrawList();
            list.Build(s);
            Assert.That(list[0].Image, Is.EqualTo(279 + 10 + coin), "hit: 10 + a coin from the running generator, not reseeded");
            Assert.That(s.Random.Next(), Is.EqualTo(Second(99)), "one number drawn");
            Assert.That((list[0].Size, list[0].UpperImage), Is.EqualTo(((0x200 * 0x78 + 0x6c) / 0xd8, 279 + 10 + coin + 0x12)));
        }

        [Test]
        public void EachHitFigureDrawsFromItsOwnNumber()
        {
            var types = new MonsterType[1];
            types[0] = Zombie();
            var figures = Enumerable.Range(0, 3).Select(_ => new PlacedObject { Face = 4, State = 3 }).ToList();
            var s = new DrawScene
            {
                Tables = OriginalTables(), MonsterTypes = types, Monsters = figures, InView = _ => true, Ticks = () => 1234,
                Project = (int row, int col, ref int column, out int size) => { column = 0x80; size = 0x200; },
            };
            var list = new DrawList();
            list.Build(s);
            var want = Enumerable.Range(0, 3).Select(i => 32 + (int)((uint)new OriginalRandom((uint)i).Next() * 2 >> 15) * 4 + 3);
            Assert.That(Enumerable.Range(0, 3).Select(i => list[i].Image), Is.EqualTo(want), "figure i: the coin of the generator seeded with i");
            Assert.That(want.Distinct().Count(), Is.GreaterThan(1), "the seeds give both pictures");
        }

        [Test]
        public void AFlameMissileFlickers()
        {
            // missile type 0 (a flame) on frame 4 of one view: a number 0 to 9; above 5 picture 8 or 9 by a coin
            var t = OriginalTables();
            t.SpriteBase[(int)SpriteKind.Missile] = 4158;
            t.MissileTypes = new[] { new ObjectType { Views = 1, ShapeBase = 20 } };
            int Shown(uint seed)
            {
                var s = new DrawScene
                {
                    Tables = t, InView = _ => true, Missiles = new[] { new PlacedObject { Type = 0, Frame = 4 } }, MissileCount = 1,
                    Project = (int row, int col, ref int column, out int size) => { column = 0x80; size = 0x200; },
                };
                s.Random.Seed(seed);
                var list = new DrawList();
                list.Build(s);
                return list[0].Image - 4158 - 20;
            }
            var shown = Enumerable.Range(0, 40).Select(seed =>
            {
                var r = new OriginalRandom((uint)seed);
                int n = (int)((uint)r.Next() * 10 >> 15);
                return (Shown((uint)seed), n > 5 ? 8 + (int)((uint)r.Next() * 2 >> 15) : 4);
            }).ToList();
            Assert.That(shown.Select(x => x.Item1), Is.EqualTo(shown.Select(x => x.Item2)));
            Assert.That(shown.Select(x => x.Item1).Distinct().OrderBy(x => x), Is.EqualTo(new[] { 4, 8, 9 }), "all three pictures occur");
        }

        static int Second(uint seed)
        {
            var r = new OriginalRandom(seed);
            r.Next();
            return r.Next();
        }

        // ---- the draw pass ----

        [Test]
        public void TheDrawPassRanksFarthestFirstAndListsLayersGlowAndCut()
        {
            var types = new MonsterType[0x60];
            types[1] = new MonsterType { Views = 1, Frames = 1, Shade = 7 };
            var t = OriginalTables();
            t.SpriteBase[(int)SpriteKind.Missile] = 4158;
            t.FixtureTypes = Enumerable.Range(0, 0x50).Select(i => new ObjectType { Views = 1, ShapeBase = 100 + i }).ToArray();
            t.ItemTypes = new[] { new ObjectType { Views = 1, ShapeBase = 500 } };
            var s = new DrawScene
            {
                Tables = t, MonsterTypes = types, InView = _ => true,
                Monsters = new[] { new PlacedObject { Type = 1, Row = 0x300 << 16, Flags = PlacedObject.GlowBit } },
                Fixtures = new[] { new PlacedObject { Type = 0x3c, Row = 0x100 << 16 }, new PlacedObject { Type = 0x20, Row = 0x100 << 16 } },
                FloorItems = new[] { new PlacedObject { Type = 0, Row = 0x200 << 16, Flying = true } },
                Project = (int row, int col, ref int column, out int size) => { column = 0x80; size = row >> 16; },
            };
            var list = new DrawList();
            list.Build(s);
            var byOrder = Enumerable.Range(0, list.Count).Select(i => list[i]).OrderBy(e => e.Order).ToList();
            Assert.That(byOrder.Select(e => (e.Kind, e.Index)), Is.EqualTo(new[]
                { (SpriteKind.Fixture, 0), (SpriteKind.Fixture, 1), (SpriteKind.FloorItem, 0), (SpriteKind.Monster, 0) }), "farthest first, equals in list order");
            Assert.That((byOrder[0].UpperImage, byOrder[1].UpperImage), Is.EqualTo((byOrder[0].Image + 8, -1)), "a two-layer fixture's upper picture");
            Assert.That(byOrder[2].Cut, Is.EqualTo(SpriteFrames.FlyingItemCut), "a floor item in flight is lifted");
            Assert.That((byOrder[3].HaloImage, byOrder[3].Shade, byOrder[3].Size), Is.EqualTo((4158 + 0x41, 7, 0x300)), "a glowing figure's halo, its shade and size");
        }

        // ---- the hand buttons' target (combat.c:344-375) ----

        /// <summary>Figures at (column, size, hunting); the list built from them.</summary>
        static (DrawList list, List<PlacedObject> figures) Targets(params (int column, int size, bool hunts)[] at)
        {
            var figures = at.Select(a => new PlacedObject { Row = a.size << 16, Col = a.column << 16, Ai = a.hunts ? 1 : 2 }).ToList();
            var types = new MonsterType[1];
            types[0] = new MonsterType { Views = 1 };
            var s = new DrawScene
            {
                MonsterTypes = types, Monsters = figures, InView = _ => true,
                Project = (int row, int col, ref int column, out int size) => { column = (short)(col >> 16); size = row >> 16; },
            };
            var list = new DrawList();
            list.Build(s);
            return (list, figures);
        }

        [Test]
        public void AHandButtonTakesTheNearestHuntingFigureOnItsMembersSideFirst()
        {
            var (list, figures) = Targets((0x40, 0x200, true), (0xc0, 0x300, true), (0x30, 0x400, false), (0x50, 0x1d0, true));
            Assert.That(list.PickTarget(figures, 0), Is.EqualTo(0), "left column: the left half first; the nearer figure that does not hunt is skipped");
            Assert.That(list.PickTarget(figures, 1), Is.EqualTo(1), "right column: the right half first");
            figures[1].Absent = true;
            Assert.That(list.PickTarget(figures, 3), Is.EqualTo(0), "nobody on the right: the left half");
            figures[0].Absent = true;
            Assert.That(list.PickTarget(figures, 2), Is.EqualTo(-1), "the figure of size 0x1d0 (scale 0x3a) is too far");
            Assert.That((list.ScaleOf(SpriteKind.Monster, 3), list.InAttackReach(3)), Is.EqualTo((0x3a, true)), "but near enough for a click");
        }

        [Test]
        public void AFigureLeftOfTheWindowCountsAsTheLeftHalf()
        {
            var (list, figures) = Targets((0x40, 0x200, true), (-10, 0x500, true), (0xc0, 0x300, true));
            Assert.That(list.PickTarget(figures, 0), Is.EqualTo(1), "DF-E11 fixed: the column -10 is the left half, and that figure is the nearest there");
            Assert.That(list.PickTarget(figures, 1), Is.EqualTo(2), "the right column's member takes the right half's figure");
        }

        // ---- the camera of the cast ----

        [Test]
        public void TheListProjectsWithTheCameraOfTheCast()
        {
            var (g, t) = QuickStart();
            RayCast.Cast(g);
            RayCast.ApplyViewCells(g);
            int assassin = g.Here.Monsters.FindIndex(m => m.Type == 9);
            (int, int) Where()
            {
                var list = new DrawList();
                list.Build(DrawScene.Of(g, t));
                var e = Enumerable.Range(0, list.Count).Select(i => list[i]).Single(x => x.Kind == SpriteKind.Monster && x.Index == assassin);
                return (e.Column, e.Distance);
            }
            var atCast = Where();
            g.PartyY -= 0x20000;     // the world step moves the party after the cast
            g.PartyX += 0x8000;
            Assert.That(Where(), Is.EqualTo(atCast), "the sprites stand where the cast's eye sees them");
            RayCast.Cast(g);
            Assert.That(Where(), Is.Not.EqualTo(atCast), "the next cast moves the eye");
        }

        static (GameState g, DrawTables t) QuickStart()
        {
            var strahd = StrahdsPossession.Profile;
            Func<string, byte[]> read = name => File.ReadAllBytes(GameData.Require(strahd.Key, name));
            var g = World.TestWorld.QuickStart();
            return (g, StrahdDrawList.Tables(GameInit.Parse(read("INIT"), strahd.Init), strahd.Sprites, g.ItemTypes, g.MissileTypes, g.MissileShapeBase));
        }

        // ---- smoke test: the quick start ----

        [Test]
        public void TheQuickStartsDrawListHoldsTheAssassin()
        {
            var (g, t) = QuickStart();
            RayCast.Cast(g);
            RayCast.ApplyViewCells(g);
            var list = new DrawList();
            list.Build(DrawScene.Of(g, t));
            int assassin = g.Here.Monsters.FindIndex(m => m.Type == 9);
            var entries = Enumerable.Range(0, list.Count).Select(i => list[i]).ToList();
            var e = entries.Single(x => x.Kind == SpriteKind.Monster && x.Index == assassin);
            var type = g.MonsterTypes[9];
            Assert.That(e.Image, Is.InRange(type.ImageBase, type.ImageBase + type.Frames * type.Views - 1), "a walking picture of its type");
            Assert.That(entries.Select(x => x.Order).OrderBy(o => o), Is.EqualTo(Enumerable.Range(0, list.Count)), "every entry ranked once");
            Assert.That(list.PickTarget(g.Here.Monsters, 0), Is.EqualTo(-1), "9 cells away the assassin is too far for a hand button");
        }
    
        // ---- lights (view2.txt, light.*) ----

        /// <summary>
        /// view_add_light_source against revenloft-re's view2 cases: 256 columns in runs of equal cells with random shades,
        /// random rings, strengths 0 to 4 on sources 0 to 23; the checksum over every column's shade after each call
        /// (tests/engine/view/t_view2.c, expected light.s*).
        /// </summary>
        [Test]
        public void LightsBrightenTheColumnsAsTheOriginal()
        {
            var expected = new Dictionary<int, (int Calls, string Crc)>
            {
                [0] = (40, "ab0a1379"), [1] = (25, "4db0df7b"), [2] = (40, "912c690c"), [3] = (25, "92a18309"),
                [4] = (40, "dae67127"), [5] = (25, "49ef217e"), [6] = (40, "9e2a513a"), [7] = (25, "86ea37d5"),
                [8] = (40, "3eb16c07"), [9] = (25, "e4231942"), [10] = (40, "b2499c02"), [11] = (25, "d2f7ef79"),
                [16] = (40, "8c491afb"), [24] = (40, "2ad370ea"), [32] = (40, "78bab957"),
            };
            foreach (var (seed, want) in expected)
            {
                var r = new TRand((uint)(100 + seed));
                int[] ring1 = new int[16], ring2 = new int[16];
                for (int i = 0; i < 16; i++) { ring1[i] = r.N(9) - 4; ring2[i] = r.N(15) - 7; }
                int[] cells = new int[256], shades = new int[256];
                for (int i = 0; i < 256;)
                {
                    int run = 1 + r.N(5), cell = r.N(24) + (seed % 3 == 0 ? 0 : 1);
                    for (int j = 0; j < run && i < 256; j++, i++) { cells[i] = cell; shades[i] = r.N(4); }
                }
                uint crc = 0;
                int calls = 0;
                var columns = new ViewColumn[256];
                for (int n = 0; n < 5; n++)
                    for (int c = 0; c < 24; c += seed % 2 != 0 ? 5 : 3)
                    {
                        for (int i = 0; i < 256; i++) columns[i] = new ViewColumn { Cell = cells[i], Shade = shades[i], Height = 0x1234 + i };
                        DrawList.AddLight(columns, ring1, ring2, new LightSource(n, c));
                        for (int i = 0; i < 256; i++) crc = CrcLong(crc, columns[i].Shade);
                        calls++;
                    }
                Assert.That((calls, crc.ToString("x8")), Is.EqualTo(want), $"light.s{seed}");
            }
        }

        /// <summary>
        /// A frame's lights brighten the walls the view's columns meet (view_draw_sprites: the collectors, then the walls):
        /// a figure of a type that gives light 3, in view on its cell, adds 3 to its cell's columns, 2 to the ring around it
        /// and 1 to the second ring.
        /// </summary>
        [Test]
        public void AFiguresLightBrightensTheWallsAroundIt()
        {
            const int w = 10, source = 5 * w + 5;
            var columns = new[] { source, source + 1, source + 2, source + 3, source - w - 1 }
                .Select(cell => new ViewColumn { Cell = cell, Height = 0x100 }).ToArray();
            var scene = new DrawScene
            {
                MonsterTypes = new[] { new MonsterType { Light = 3, Views = 1 } },
                Monsters = new[] { new PlacedObject { Cell = source } },
                InView = _ => true,
                Project = (int row, int col, ref int column, out int s) => { column = 0x80; s = 0x200; },
                Columns = columns, MapWidth = w,
            };
            new DrawList().Build(scene);
            Assert.That(columns.Select(c => c.Shade), Is.EqualTo(new[] { 3, 2, 1, 0, 2 }));
        }
}
}
