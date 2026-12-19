// SPDX-License-Identifier: GPL-3.0-only
// The rules of the damage spells (Simulation/Spells/SpellStrikes) after revenloft-re's template tests/game/spells/t_strike.c
// (tests/expected/code2/strike1.txt, commit 10017b3): Death Spell's and Flame Strike's printed cases rebuilt (their world
// fixture with the drivers' generator). The template's checksums run over the log of its stubs (the hostility test, the
// door state, the step vector by eighths of a turn, the party's area by a counter), which the port's rules do not call, so
// they are not rebuilt; the ray fan is checked on made-up rays in the small test world instead, by the original's code.
// The fixed bugs B051, B200, B201 and B204 each have a test that fails without the fix.
using System;
using System.Collections.Generic;
using System.Linq;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;
using DreamForge.Tests.World;
using NUnit.Framework;

namespace DreamForge.Tests.Spells
{
    public class SpellStrikeTests
    {
        // ---- helpers: the template's world fixture, a ray world, running a fan ----

        const int FixWidth = 30, FixHeight = 28, FixTypes = 0x60, TypeSize = 0x45, FixFigures = 6;

        /// <summary>
        /// t_strike.c's world_fixture: the figure types' random bytes, then the dwords at +0x31 and +0x32 (the second over
        /// the first's upper bytes; the port's <see cref="MonsterType.Immunity"/> is the dword at +0x31), and the 30 x 28
        /// map's door cells. Returns each type's dword at +0x31 and the cell words.
        /// </summary>
        static (int[] immunity, int[] words) Fixture(Template.Rand r)
        {
            var bytes = new byte[FixTypes * TypeSize];
            for (int k = 0; k < bytes.Length; k++) bytes[k] = (byte)r.Next();
            for (int k = 0; k < FixTypes; k++)
            {
                BitConverter.GetBytes(r.Next()).CopyTo(bytes, k * TypeSize + 0x31);
                BitConverter.GetBytes(r.Next()).CopyTo(bytes, k * TypeSize + 0x32);
            }
            var immunity = new int[FixTypes];
            for (int k = 0; k < FixTypes; k++) immunity[k] = BitConverter.ToInt32(bytes, k * TypeSize + 0x31);
            var words = new int[FixWidth * FixHeight];
            for (int k = 0; k < words.Length; k++) words[k] = r.Below(10) == 0 ? 0x80 + 1 : r.Below(12) == 0 ? 0x80 : 0;
            return (immunity, words);
        }

        /// <summary>The fixture's world: its map, its types (hostile after <paramref name="hostileMask"/>, bit per type number mod 32), six figures of zeros.</summary>
        static GameState FixtureWorld((int[] immunity, int[] words) f, int hostileMask = 0)
        {
            var g = TestWorld.New(lv => { for (int k = 0; k < f.words.Length; k++) lv.SetWordAt(k, f.words[k]); }, FixWidth, FixHeight);
            g.Spells = StrahdSpells.Tables;      // strike.c's numbers (explosion, single-target ray) are the game's
            g.MonsterTypes = Enumerable.Range(0, FixTypes)
                .Select(k => new MonsterType { Immunity = f.immunity[k], Hostile = ((hostileMask >> (k & 31)) & 1) != 0 }).ToArray();
            g.Here.Monsters.Clear();
            for (int e = 0; e < FixFigures; e++) g.Here.Monsters.Add(new PlacedObject());
            return g;
        }

        // ---- strike1, family death ----

        static readonly (int monster, int type, int damage)[][] DeathHits =
        {
            new (int, int, int)[0],                                    // death.s0 col=0 row=27 kills=0
            new[] { (0, 29, 13) },                                     // death.s1 col=9 row=0 kills=1
            new[] { (0, 16, 11), (1, 11, 11), (3, 5, 16) },            // death.s2 col=22 row=27 kills=6
            new[] { (5, 17, 20), (1, 3, 10) },                         // death.s3 col=22 row=1 kills=4
            new (int, int, int)[0],                                    // death.s4 col=2 row=6 kills=12
            new (int, int, int)[0],                                    // death.s5 col=0 row=0 kills=10
        };

        /// <summary>
        /// strike1's death.s0 to s5 (seed 4103): the party's cell, the figures within a cell of it, the kills; the figures
        /// struck in their order with their type and hit points + 1. DF-E24 kept: the 2 × 2 cells end at the party's cell,
        /// so a figure in the cell after it on either axis is spared.
        /// </summary>
        [Test]
        public void DeathSpellAsTheTemplate()
        {
            var r = new Template.Rand(4103);
            for (int n = 0; n < DeathHits.Length; n++)
            {
                var f = Fixture(r);
                int col = r.Below(30), row = r.Below(28);
                if (n % 5 == 0) { col = r.Below(2) != 0 ? 0 : 29; row = r.Below(2) != 0 ? 0 : 27; }
                int partyX = col << 16 | r.Below(0x10000), partyY = row << 16 | r.Below(0x10000);
                int x0 = col - 1, y0 = row - 1;
                int mask = (int)r.Next() | (int)r.Next();
                var g = FixtureWorld(f, mask);
                g.PartyX = partyX;
                g.PartyY = partyY;
                for (int e = 0; e < FixFigures; e++)
                {
                    var m = g.Here.Monsters[e];
                    int cx = x0 + r.Below(3), cy = y0 + r.Below(3);
                    m.Cell = (ushort)(cy * FixWidth + cx);
                    m.Type = r.Below(5) != 0 ? r.Below(32) : 8;
                    m.Absent = r.Below(5) == 0;
                    m.Hp = 1 + r.Below(20);
                }
                int kills = n % 11 == 0 ? 0 : r.Below(13);
                var ds = new DeathSpellState();
                var hit = new SpellHit();
                var hits = new List<(int, int, int)>();
                SpellStrikes.DeathSpellBegin(g, ds, kills);
                while (SpellStrikes.DeathSpellNext(g, ds, hit)) hits.Add((hit.Monster, g.Here.Monsters[hit.Monster].Type, hit.Damage));
                Assert.That(hits, Is.EqualTo(DeathHits[n]), $"death.s{n}");
            }
        }

        // ---- strike1, family flame ----

        static readonly (int mi, int count)[] FlameCases = { (2, 1), (1, 3), (5, 2), (4, 1), (1, 3), (1, 1) };

        /// <summary>
        /// strike1's flame.s0 to s5 (seed 4102): the explosion record behind the count at the figure's place, and no damage,
        /// as every one of the six types is immune (bits 0x21 of the dword at +0x32). The template's stub gives the dice; the
        /// port rolls them from the game's generator all the same (six draws).
        /// </summary>
        [Test]
        public void FlameStrikeAsTheTemplate()
        {
            var r = new Template.Rand(4102);
            for (int n = 0; n < FlameCases.Length; n++)
            {
                int mi = r.Below(6);
                var g = FixtureWorld(Fixture(r));
                foreach (var m in g.Here.Monsters)
                {
                    m.Row = (int)r.Next();
                    m.Col = (int)r.Next();
                    m.Cell = r.Below(900);
                    m.Type = r.Below(0x60);
                    m.Hp = 5;
                }
                int count = r.Below(8);
                r.Below(43);                                       // the stub's dice
                for (int k = 0; k < count; k++) g.Missiles.Add(new PlacedObject { Type = 0x11, Cell = 0x1111 });
                g.MissileCount = count;
                g.Random.Seed(77);
                var probe = new OriginalRandom(77);
                for (int k = 0; k < 6; k++) probe.Next();
                bool struck = SpellStrikes.FlameStrikeHit(g, mi, new SpellHit());
                var target = g.Here.Monsters[mi];
                var blast = g.Missiles[g.Missiles.Count - 1];
                Assert.That((mi, g.MissileCount, struck), Is.EqualTo((FlameCases[n].mi, FlameCases[n].count, false)), $"flame.s{n}");
                Assert.That((blast.Type, blast.Row, blast.Col, blast.Cell), Is.EqualTo((10, target.Row, target.Col, target.Cell)), $"flame.s{n}: the explosion record");
                Assert.That(g.Random.Next(), Is.EqualTo(probe.Next()), $"flame.s{n}: 6d8 rolled");
            }
        }

        /// <summary>Flame Strike on a figure whose type is not immune: 6d8 from the game's generator, for the sequence to deal.</summary>
        [Test]
        public void FlameStrikeHitsAFigureNotImmune()
        {
            var g = RayWorld();
            g.Here.Monsters.Add(Hunter(5, 6, 1));
            g.MonsterTypes[1].Immunity = 0x80 | 0x40 << 8;               // bits beside 0x21 of the dword at +0x32
            g.Random.Seed(5);
            var hit = new SpellHit();
            Assert.That(SpellStrikes.FlameStrikeHit(g, 0, hit), Is.True);
            Assert.That((hit.Monster, hit.Damage), Is.EqualTo((0, Dice.Roll(new OriginalRandom(5), 6, 8, 0, 0))));
            g.MonsterTypes[1].Immunity = 0x01 << 8;
            Assert.That(SpellStrikes.FlameStrikeHit(g, 0, hit), Is.False, "bit 0x01 of +0x32: immune");
            Assert.That(g.Missiles.Select(m => m.Type), Is.EqualTo(new[] { 10, 10 }), "a record each time; the sequence takes it out");
        }

        // ---- the ray fan: hits, marks, blocking, the single-target kind ----

        // The ray kinds of the tests: one that hurts by the mask, the timed missile's (whose records flicker) and the
        // single-target kind (revenloft-re strike.c: 9, 8, 0xb).
        const int Kind = 9, Flicker = 8, SingleTarget = 0xb;
        // A row and the cells of the test world (12 x 12) east of the party at row 5, column 2.
        const int Row = 5;
        static int CellAt(int col) => Row * TestWorld.W + col;

        /// <summary>
        /// The small world without figures; the party, and the rays' origin, at row 5.5, column <paramref name="col"/>.5,
        /// facing 0, so a ray at angle 270 runs east (0x9FFF columns a step with the test's sine: cells 3, 4, 4, 5 ... for
        /// steps 0 to 3 from column 2); the timed missile is type 8.
        /// </summary>
        static GameState RayWorld(Action<Level> setup = null, int col = 2)
        {
            var g = TestWorld.New(setup);
            g.Spells = StrahdSpells.Tables;      // strike.c's numbers (explosion, single-target ray) are the game's
            g.Here.Monsters.Clear();
            g.Facing = 0;
            g.PartyY = TestWorld.Fx(Row, 0x8000);
            g.PartyX = TestWorld.Fx(col, 0x8000);
            g.Combat.TimedMissile = Flicker;
            return g;
        }

        /// <summary>A present figure of <paramref name="type"/> in the cell (<paramref name="row"/>, <paramref name="col"/>) that hunts the party.</summary>
        static PlacedObject Hunter(int row, int col, int type, int hp = 5, bool hunts = true) =>
            new PlacedObject { Type = type, Cell = row * TestWorld.W + col, Hp = hp, Flags = hunts ? 0x10000000 : 0 };

        /// <summary>Fires a fan from the party's place, dealing nothing; the figures struck with their damage in their order.</summary>
        static List<(int monster, int damage)> Fire(GameState g, int first, int last, int range, int mark, int kind, out int end)
        {
            var rf = new RayFan();
            var hit = new SpellHit();
            var hits = new List<(int, int)>();
            SpellStrikes.RayFanBegin(g, rf, first, last, range, 7, 0x2100, mark, kind, g.PartyX, g.PartyY);
            while ((end = SpellStrikes.RayFanNext(g, rf, hit)) == SpellStrikes.RaysHit) hits.Add((hit.Monster, hit.Damage));
            return hits;
        }

        /// <summary>The figures of the fan tests: hunting, idle, gone, without hit points, immune (bit 0x100 in the mask 0x2100) and not.</summary>
        static void Figures(GameState g)
        {
            g.MonsterTypes[2].Immunity = 0x100;
            g.MonsterTypes[3].Immunity = 0x400;
            var list = g.Here.Monsters;
            list.Add(Hunter(Row, 3, 1));                      // 0: struck
            list.Add(Hunter(Row, 3, 1, hunts: false));        // 1: does not hunt
            list.Add(Hunter(Row, 3, 1));                      // 2: gone
            list[2].Absent = true;
            list.Add(Hunter(Row, 4, 1, hp: 0));               // 3: no hit points
            list.Add(Hunter(Row, 4, 2));                      // 4: immune
            list.Add(Hunter(Row, 4, 3));                      // 5: struck, its bits miss the mask
            list.Add(Hunter(Row, 5, 1));                      // 6: struck
        }

        /// <summary>
        /// One ray east with marked cells (range 3: cells 3, 4, 4, 5): a record in the middle of each cell once, the second
        /// step in cell 4 passed over; the hunting figures with hit points whose type's bits miss the mask are struck, cell
        /// by cell in the list's order. The ray draws its picture frame from the game's generator, once. B201 fixed: the
        /// figure loop ends at the last figure (the original read the record behind it; C# throws there).
        /// </summary>
        [Test]
        public void ARayStrikesTheHuntingFiguresOfEachCellOnce()
        {
            var g = RayWorld();
            Figures(g);
            g.Random.Seed(3);
            var probe = new OriginalRandom(3);
            int frame = (int)((uint)probe.Next() * 3u >> 15);
            var hits = Fire(g, 270, 270, 3, 1, Kind, out int end);
            Assert.That((end, hits), Is.EqualTo((SpellStrikes.RaysDone, new List<(int, int)> { (0, 7), (5, 7), (6, 7) })));
            Assert.That(g.Missiles.Select(m => (m.Cell, m.Row, m.Col, m.Type, m.Frame)), Is.EqualTo(new[]
            {
                (CellAt(3), 0x58000, 0x38000, Kind, frame), (CellAt(4), 0x58000, 0x48000, Kind, frame), (CellAt(5), 0x58000, 0x58000, Kind, frame),
            }), "one record per cell, in its middle");
            Assert.That((g.MissileCount, g.Random.Next()), Is.EqualTo((3, probe.Next())), "one draw for the ray");
        }

        /// <summary>
        /// Without marked cells every step leaves a record where the ray is, and a figure in a cell the ray steps in twice is
        /// struck twice; the timed missile's kind draws one more frame per record.
        /// </summary>
        [Test]
        public void UnmarkedRaysStrikeEachStepAndFlicker()
        {
            var g = RayWorld();
            Figures(g);
            g.Random.Seed(4);
            var probe = new OriginalRandom(4);
            int Draw() => (int)((uint)probe.Next() * 3u >> 15);
            Draw();
            var hits = Fire(g, 270, 270, 3, 0, Flicker, out int end);
            Assert.That((end, hits), Is.EqualTo((SpellStrikes.RaysDone, new List<(int, int)> { (0, 7), (5, 7), (5, 7), (6, 7) })));
            Assert.That(g.Missiles.Select(m => (m.Cell, m.Col, m.Frame)), Is.EqualTo(new[]
            {
                (CellAt(3), 0x3BFFE, Draw()), (CellAt(4), 0x45FFD, Draw()), (CellAt(4), 0x4FFFC, Draw()), (CellAt(5), 0x59FFB, Draw()),
            }), "a record per step where the ray is, each with a frame of its own");
            Assert.That(g.Random.Next(), Is.EqualTo(probe.Next()), "five draws");
        }

        /// <summary>
        /// A wall or a door that is not open ends the ray before its cell; an open door lets it through; a cell a record lies
        /// in already (any record) counts as marked, so its figures are spared.
        /// </summary>
        [Test]
        public void WallsDoorsAndRecordsStopOrSpare()
        {
            int Records(GameState w) { Fire(w, 270, 270, 3, 1, Kind, out _); return w.Missiles.Count(m => m.Type == Kind); }
            Assert.That(Records(RayWorld(lv => TestWorld.SetWord(lv, Row, 4, 0x01))), Is.EqualTo(1), "a wall in cell 4");
            Assert.That(Records(RayWorld(lv => TestWorld.SetWord(lv, Row, 4, 0x80))), Is.EqualTo(1), "a door cell without a record counts as closed");
            Assert.That(Records(RayWorld(lv => { TestWorld.SetWord(lv, Row, 4, 0x80); TestWorld.Record(lv, Row, 4, 1, arg6: 8); })), Is.EqualTo(1), "a closed door");
            Assert.That(Records(RayWorld(lv => { TestWorld.SetWord(lv, Row, 4, 0x80); TestWorld.Record(lv, Row, 4, 1, arg6: 0); })), Is.EqualTo(3), "an open door");
            var g = RayWorld();
            Figures(g);
            g.Missiles.Add(new PlacedObject { Type = 0, Cell = CellAt(4) });
            var hits = Fire(g, 270, 270, 3, 1, Kind, out _);
            Assert.That((hits, g.Missiles.Count), Is.EqualTo((new List<(int, int)> { (0, 7), (6, 7) }, 3)), "a missile in cell 4 marks it");
        }

        /// <summary>
        /// The single-target kind strikes only its figure type when it has 10 hit points or fewer: the figure loses 2 here and
        /// the damage returned is 0; others, and that type with more, are untouched.
        /// </summary>
        [Test]
        public void TheSingleTargetKindStrikesItsTypeAtFewHitPoints()
        {
            var g = RayWorld();
            var list = g.Here.Monsters;
            list.Add(Hunter(Row, 3, 8, hp: 10));
            list.Add(Hunter(Row, 3, 8, hp: 11));
            list.Add(Hunter(Row, 3, 1, hp: 5));
            list.Add(Hunter(Row, 3, 8, hp: 10, hunts: false));
            var hits = Fire(g, 270, 270, 0, 1, SingleTarget, out int end);
            Assert.That((end, hits), Is.EqualTo((SpellStrikes.RaysDone, new List<(int, int)> { (0, 0) })));
            Assert.That(list.Select(m => m.Hp), Is.EqualTo(new[] { 8, 11, 5, 10 }));
        }

        // ---- B051, B200, B201, B204 ----

        /// <summary>
        /// B051 (fixed): a fan from beyond the map's east edge (column 12.5 of 12) whose west rays leave records and whose
        /// later ray starts off the map ends the spell, and the records of its kind are gone; a record of another kind stays.
        /// The original left them in the table.
        /// </summary>
        [Test]
        public void B051AFanEndingOffTheMapTakesItsRecordsOut()
        {
            var west = RayWorld(col: 12);
            Fire(west, 90, 135, 1, 1, Kind, out int westEnd);
            Assert.That((westEnd, west.Missiles.Count > 0), Is.EqualTo((SpellStrikes.RaysDone, true)), "the west rays alone leave records");
            var g = RayWorld(col: 12);
            g.Missiles.Add(new PlacedObject { Type = 3, Cell = 0 });
            g.MissileCount = 1;
            Fire(g, 90, 270, 1, 1, Kind, out int end);
            Assert.That(end, Is.EqualTo(SpellStrikes.RaysOffMap));
            Assert.That((g.Missiles.Select(m => m.Type), g.MissileCount), Is.EqualTo((new[] { 3 }, 1)), "only the other kind's record is left");
        }

        /// <summary>
        /// B200 (fixed): with 149 records in the table two rays east mark cells 3, 4 and 5; only cell 3 gets a record (150),
        /// cells 4 and 5 are remembered for the fan, so the figure in cell 5 is struck once, not by both rays. The original
        /// wrote the records behind the table.
        /// </summary>
        [Test]
        public void B200TheTableHoldsAtMost150Records()
        {
            var g = RayWorld();
            for (int k = 0; k < Missiles.Max - 1; k++) g.Missiles.Add(new PlacedObject { Type = 1, Cell = 1000 });
            g.MissileCount = g.Missiles.Count;
            g.Here.Monsters.Add(Hunter(Row, 5, 1));
            var hits = Fire(g, 270, 271, 3, 1, Kind, out int end);
            Assert.That((end, hits), Is.EqualTo((SpellStrikes.RaysDone, new List<(int, int)> { (0, 7) })), "struck once");
            Assert.That((g.Missiles.Count, g.MissileCount, g.Missiles[Missiles.Max - 1].Cell), Is.EqualTo((Missiles.Max, Missiles.Max, CellAt(3))));
        }

        /// <summary>
        /// B204 (fixed): a ray west from column 0.5 steps to column -1; that step is off the map and skipped. The original
        /// took cell row × 12 − 1, the last cell of the row above, and struck the figure there.
        /// </summary>
        [Test]
        public void B204AStepLeftOfTheMapIsOffTheMap()
        {
            var g = RayWorld(col: 0);
            g.Here.Monsters.Add(Hunter(Row - 1, TestWorld.W - 1, 1));
            var hits = Fire(g, 90, 90, 0, 1, Kind, out int end);
            Assert.That((end, hits, g.Missiles.Count), Is.EqualTo((SpellStrikes.RaysDone, new List<(int, int)>(), 0)));
        }
    }
}
