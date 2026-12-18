// SPDX-License-Identifier: GPL-3.0-only
// A small made-up world for the movement, level entry and trigger tests, after revenloft-re tests/game/party/t_move2.c:
// a 12 x 12 map, four figures far away of types 0 to 3 (radius 0x2000; 1 opens doors, 2 is a ghost, 3 both; all
// hostile), fixture types 2, 0x54 and 0x7a with block radius 0x6000 and type 1 with 1, the party in level 3.
using System;
using System.Collections.Generic;
using System.Linq;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;
using NUnit.Framework;

namespace DreamForge.Tests.World
{
    static class TestWorld
    {
        public const int W = 12, H = 12;

        public static int Fx(int cell, int fraction) => cell << 16 | fraction;

        public static Level NewLevel(int width = W, int height = H)
        {
            var lv = new Level
            {
                Header = new LevelHeader { Width = width, Height = height }, Layout = StrahdsPossession.Profile.Levels, Cells = new Cell[width * height],
                NpcSpawns = Array.Empty<Spawn>(), ObjectSpawns = Array.Empty<Spawn>(), ItemSpawns = Array.Empty<Spawn>(),
                TriggerLists = Enumerable.Range(0, Level.TriggerListCount).Select(_ => new TriggerList()).ToArray(),
            };
            for (int i = 0; i < 3; i++) lv.Header.RespawnTypes[i] = 0x7F;
            return lv;
        }

        /// <summary>The world with level 3's map made by <paramref name="setup"/> (cells and records).</summary>
        public static GameState New(Action<Level> setup = null, int width = W, int height = H)
        {
            var g = new GameState { Level = 3, Facing = 10, View = ViewTables.Parse(Sintab()) };
            g.MonsterTypes = Enumerable.Range(0, 4).Select(k => new MonsterType
                { Radius = 0x2000, OpensDoors = (k & 1) != 0, Ghost = (k & 2) != 0, Hostile = StrahdHooks.IsHostileType(k) }).ToArray();
            g.FixtureRadius = new int[0xB0];
            g.FixtureRadius[2] = g.FixtureRadius[0x54] = g.FixtureRadius[0x7A] = 0x6000;
            g.FixtureRadius[1] = 1;
            g.LevelSource = n => NewLevel();
            g.Story = new StrahdHooks(g);
            var lv = NewLevel(width, height);
            setup?.Invoke(lv);
            g.Here = g.Levels[3] = new LevelState(3, lv);
            for (int k = 0; k < 4; k++) g.Here.Monsters.Add(Figure(Fx(30, 0), Fx(30, 0), k));
            g.PartyX = Fx(1, 0x8000);
            g.PartyY = Fx(9, 0x8000);
            g.Motion.LastCol = 1;
            g.Motion.LastRow = 9;
            g.Motion.SavedCellWord = 0x2A;
            return g;
        }

        /// <summary>
        /// The last frame's draw list with every figure, fixture and floor item of the level in sight at size
        /// <paramref name="size"/> (scale level size / 8; the default is near enough for every click and the pointer).
        /// </summary>
        public static void AllInSight(GameState g, int size = 0x200)
        {
            g.DrawList.Build(new DrawScene
            {
                MonsterTypes = g.MonsterTypes, Monsters = g.Here.Monsters, Fixtures = g.Here.Fixtures, FloorItems = g.Here.FloorItems,
                InView = _ => true,
                Project = (int row, int col, ref int column, out int s) => { column = 0x80; s = size; },
            });
        }

        public static PlacedObject Figure(int row, int col, int type, bool absent = false) =>
            new PlacedObject { Row = row, Col = col, Type = (ushort)type, Flags = absent ? 0x02000000 : 0 };

        public static PlacedObject Fixture(int row, int col, int type, int frame) =>
            new PlacedObject { Row = row, Col = col, Type = (ushort)type, StateBits = frame << 6 };

        /// <summary>A record of kind <paramref name="kind"/> at (row, col): door records go by their column, others to the column's list.</summary>
        public static CellRecord Record(Level lv, int row, int col, byte kind, byte flags = 0, sbyte trigger = 0, sbyte trigger2 = 0,
                                        byte arg6 = 0, byte arg7 = 0, byte extra0 = 0, byte extra1 = 0)
        {
            var r = new CellRecord
            {
                Column = col, Kind = kind, Flags = flags, Trigger = trigger, Trigger2 = trigger2, Y = (byte)row, X = (byte)col,
                Arg6 = arg6, Arg7 = arg7, ExtraArg0 = extra0, ExtraArg1 = extra1,
            };
            lv.Records.Add(r);
            return r;
        }

        public static void SetWord(Level lv, int row, int col, int word) => lv.SetWordAt(row * W + col, word);

        public static int Word(GameState g, int row, int col) => g.Here.Data.WordAt(row * W + col);

        /// <summary>Strahd's real quick start: the game data's world entered from the quick start save.</summary>
        internal static GameState QuickStart()
        {
            var strahd = StrahdsPossession.Profile;
            var levels = LevelsFile.Open(GameData.Require(strahd.Key, "LEVELS.DAT"));
            System.Func<string, byte[]> read = name => System.IO.File.ReadAllBytes(GameData.Require(strahd.Key, name));
            var g = GameWorld.Create(strahd, levels, read);
            RunClicking(g, GameWorld.Start(g, SaveGame.Open(GameData.RequireSave(strahd.Key), strahd.Saves)));
            return g;
        }

        /// <summary>
        /// Runs a sequence to its end; it may show frames that wait no ticks (the play screen redrawn, Frame(0) without a
        /// game), but must not wait for ticks or for input.
        /// </summary>
        public static void Run(IEnumerable<Request> sequence)
        {
            var runner = new SequenceRunner(sequence);
            var r = runner.Advance(0, null);
            for (int frames = 0; r.Kind == RequestKind.Frame && r.WaitTicks == 0; r = runner.Advance(0, null))
                if (++frames > 10000) Assert.Fail("the sequence shows frames without end");
            Assert.That(r, Is.SameAs(Request.Done), "the sequence ends without waiting");
        }

        /// <summary>
        /// Runs a sequence that may wait for the player: each wait is answered with ten ticks and the mouse buttons pressed
        /// and released in turn, until it ends. Returns how many waits it had.
        /// </summary>
        public static int RunClicking(GameState g, IEnumerable<Request> sequence)
        {
            var runner = new SequenceRunner(sequence);
            int waits = 0;
            for (var r = runner.Advance(0, null); r.Kind != RequestKind.Done; r = runner.Advance(10, null))
            {
                if (++waits > 2000) Assert.Fail("the sequence never ends");
                g.Input.Buttons = waits % 2;
            }
            g.Input.Buttons = 0;
            return waits;
        }

        public static int CanStandAt(GameState g, int row, int col, int who)
        {
            var result = new Out<int>();
            Run(PartyMotion.CanStandAt(g, row, col, who, result));
            return result.Value;
        }

        // The sine of the test (t_view2.c): sign and magnitude, 0xFFFF at 90 degrees.
        public static int Sine(int a)
        {
            bool neg = false;
            a %= 360;
            if (a < 0) a += 360;
            if (a >= 180) { a -= 180; neg = true; }
            ulong v = 262144UL * (ulong)(a * (180 - a)) / (ulong)(40500 - a * (180 - a));
            if (v > 0xFFFF) v = 0xFFFF;
            return neg ? unchecked((int)(0x80000000u | (uint)v)) : (int)v;
        }

        /// <summary>A SINTAB with the test's sine, a 256-column view and one shade entry.</summary>
        public static byte[] Sintab()
        {
            var d = new byte[ViewTables.ShadeTableAt + 2];
            void S32(int at, int v) { d[at] = (byte)v; d[at + 1] = (byte)(v >> 8); d[at + 2] = (byte)(v >> 16); d[at + 3] = (byte)(v >> 24); }
            for (int k = 0; k < ViewTables.SineBytes / 4; k++) S32(ViewTables.SineAt + 4 * k, Sine(k));
            S32(ViewTables.MetricsAt, 256);
            S32(ViewTables.MetricsAt + 24, 128);
            S32(ViewTables.MetricsAt + 28, 0x10000);
            return d;
        }
    }
}
