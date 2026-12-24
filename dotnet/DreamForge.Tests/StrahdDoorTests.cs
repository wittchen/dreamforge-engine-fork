// SPDX-License-Identifier: GPL-3.0-only
// Strahd's Possession: doors, fixed leaves, switches and locks over all 32 levels
// (DreamForge.Simulation World code with the Strahd profile). Expected counts come from the analysis of the shipped
// data and revenloft-re (commit 10017b3); the phase values are worked out by hand from raycast.c's integer formulas.
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;
using NUnit.Framework;

namespace DreamForge.Tests
{
    public class StrahdDoorTests
    {
        static readonly GameProfile Strahd = StrahdsPossession.Profile;

        static List<Level> Levels()
        {
            var file = LevelsFile.Open(GameData.Require(Strahd.Key, "LEVELS.DAT"));
            return Enumerable.Range(0, file.Count).Select(i => file.ReadLevel(i, Strahd.Levels)).ToList();
        }

        static bool InMap(Level lv, int x, int y) => x >= 0 && y >= 0 && x < lv.Width && y < lv.Height;

        /// <summary>A state in level <paramref name="lv"/> without figures and fixtures, for asking where the party can stand.</summary>
        static GameState StandingIn(Level lv, IList<Level> levels = null)
        {
            var g = new GameState { Level = lv.Index, FixtureRadius = new int[0xB0], LevelSource = n => levels[n] };
            g.Here = g.Levels[lv.Index] = new LevelState(lv.Index, lv);
            return g;
        }

        /// <summary>Whether the party can stand in the middle of cell (<paramref name="x"/>, <paramref name="y"/>) (move_can_stand_at; no game rule for solid walls).</summary>
        static bool PartyCanStand(GameState g, int x, int y)
        {
            if (!InMap(g.Here.Data, x, y)) return false;
            var result = new Out<int>();
            var r = new SequenceRunner(PartyMotion.CanStandAt(g, y << 16 | 0x8000, x << 16 | 0x8000, PartyMotion.MoverParty, result)).Advance(0, null);
            Assert.That(r, Is.SameAs(Request.Done));
            return result.Value == 1;
        }

        /// <summary>
        /// Map bit 0x80 with a door record is a door (313); without one a fixed leaf: 281 on solid walls, 2 on passable ones, 149 with a
        /// teleporter. The 11 door records on cells without the bit are not doors.
        /// </summary>
        [Test]
        public void LeafCellsByKind()
        {
            var counts = new Dictionary<LeafKind, int>();
            int recordsOffLeaf = 0, recordsOffLeafAsDoor = 0;
            foreach (var lv in Levels())
            {
                var objects = new CellObjects(lv);
                foreach (var kv in DoorLeaves.Leaves(objects))
                    counts[kv.Value] = counts.TryGetValue(kv.Value, out int n) ? n + 1 : 1;
                foreach (var r in lv.Records.Where(r => r.Kind == CellObjects.KindDoor && InMap(lv, r.X, r.Y) && !lv.At(r.X, r.Y).DoorLeaf))
                {
                    recordsOffLeaf++;
                    if (DoorLeaves.KindAt(objects, r.X, r.Y) != LeafKind.None) recordsOffLeafAsDoor++;
                }
            }
            Assert.That(counts.GetValueOrDefault(LeafKind.Door), Is.EqualTo(313), "doors");
            Assert.That(counts.GetValueOrDefault(LeafKind.Fixed), Is.EqualTo(281), "blocking fixed leaves");
            Assert.That(counts.GetValueOrDefault(LeafKind.FixedPassable), Is.EqualTo(2), "fixed leaves on passable walls");
            Assert.That(counts.GetValueOrDefault(LeafKind.Teleporter), Is.EqualTo(149), "teleporter leaves");
            Assert.That(recordsOffLeaf, Is.EqualTo(11), "door records without the leaf bit");
            Assert.That(recordsOffLeafAsDoor, Is.Zero, "door records without the leaf bit taken as leaves");
        }

        /// <summary>
        /// DF-E736: the two leaves without a record on passable walls stand at the map's edge; the party stops before them
        /// (it stood in the cell and walked on out of the map).
        /// </summary>
        [Test]
        public void ALeafWithoutARecordOnAPassableWallStopsTheParty()
        {
            var g = StandingIn(Levels().Single(lv => lv.Index == 15));
            foreach (int x in new[] { 30, 32 })
                Assert.That((PartyCanStand(g, x, 1), PartyCanStand(g, x, 0)), Is.EqualTo((true, false)), $"before and in the leaf's cell, column {x}");
        }

        /// <summary>The leaf stands across the passage: 151 doors with a passage along x, 161 along y, 1 open on one side only.</summary>
        [Test]
        public void DoorLeavesStandAcrossThePassage()
        {
            int x = 0, y = 0, both = 0, oneSided = 0;
            foreach (var lv in Levels())
            {
                var objects = new CellObjects(lv);
                foreach (var kv in DoorLeaves.Leaves(objects).Where(kv => kv.Value == LeafKind.Door))
                {
                    var (cx, cy) = kv.Key;
                    bool Open(int ax, int ay) => InMap(lv, ax, ay) && lv.At(ax, ay).IsOpen;
                    var axis = DoorLeaves.Axis(lv, cx, cy);
                    bool through = axis == LeafAxis.PassageX ? Open(cx - 1, cy) && Open(cx + 1, cy)
                                 : axis == LeafAxis.PassageY && Open(cx, cy - 1) && Open(cx, cy + 1);
                    if (axis == LeafAxis.Both) both++;
                    else if (!through) oneSided++;
                    else if (axis == LeafAxis.PassageX) x++;
                    else y++;
                }
            }
            Assert.That((x, y, oneSided, both), Is.EqualTo((151, 161, 1, 0)), "(along x, along y, one-sided, both axes)");
        }

        /// <summary>
        /// Leaves and frames show their picture the way round the ray caster draws it: seen from the middle of the cell
        /// before it, a leaf reads left to right from its front (DoorLeaves.FrontFace) and mirrored from the back; a frame,
        /// seen from the leaf's cell, reads left to right unless DoorLeaves.Face mirrors it.
        /// </summary>
        [Test]
        public void LeavesAndFramesReadAsTheRayCasterDrawsThem()
        {
            var view = ViewTables.Open(GameData.Require(Strahd.Key, "SINTAB"));
            int leafSides = 0, frames = 0;
            var wrong = new List<string>();
            foreach (var lv in Levels())
            {
                var g = StandingIn(lv);
                g.View = view;
                // whether the texture columns of cell (x, y) grow from left to right, seen from (fromX, fromY); null: not met
                bool? Reads(int x, int y, int fromX, int fromY)
                {
                    g.PartyX = fromX << 16 | 0x8000;
                    g.PartyY = fromY << 16 | 0x8000;
                    g.Facing = y > fromY ? 0 : x < fromX ? 90 : y < fromY ? 180 : 270;
                    RayCast.Cast(g);
                    var met = g.Rays.Columns.Where(c => c.Height > 0 && c.Cell == y * lv.Width + x).ToList();
                    return met.Count < 2 ? (bool?)null : met[met.Count - 1].Position > met[0].Position;
                }
                foreach (var (x, y) in DoorLeaves.Leaves(g.Here.Objects).Keys)
                    for (int side = 0; side < 4; side++)
                    {
                        var (dx, dy) = DoorLeaves.Towards(side);
                        int nx = x + dx, ny = y + dy;
                        if (!InMap(lv, nx, ny)) continue;
                        var nb = lv.At(nx, ny);
                        if (nb.IsOpen && Reads(x, y, nx, ny) is bool leaf)
                        {
                            leafSides++;
                            int front = DoorLeaves.FrontFace(dx != 0 ? LeafAxis.PassageX : LeafAxis.PassageY);
                            if (leaf != (side == front)) wrong.Add($"level {lv.Index} leaf ({x}, {y}) from side {side}");
                        }
                        else if (!nb.IsOpen && !nb.DoorLeaf && nb.DoorFrame && Reads(nx, ny, x, y) is bool frame)
                        {
                            frames++;
                            int face = LevelTextures.FaceTowards(-dx, -dy);
                            if (frame == DoorLeaves.Face(g.Here.Objects, nx, ny, face).Mirrored) wrong.Add($"level {lv.Index} frame ({nx}, {ny}) face {face}");
                        }
                    }
            }
            Assert.That(wrong, Is.Empty, "leaves and frames the other way round");
            Assert.That((leafSides, frames), Is.EqualTo((1116, 1841)), "(leaf sides, frame faces) compared");
        }

        /// <summary>
        /// Coverage and texture column of the leaf per phase, from door_meets and hit_door (raycast.c:117-141): closed
        /// covers all, open nothing, phase p covers p/16 from each edge and each half shows its piece of the picture.
        /// </summary>
        [Test]
        public void LeafCoverageAndTexturePerPhase()
        {
            for (int f = 0; f <= 0xFFFF; f += 0x80)
            {
                Assert.That(DoorLeaves.Covers(DoorLeaves.Closed << 12, f), Is.True, $"closed at {f:X4}");
                Assert.That(DoorLeaves.Covers(DoorLeaves.Open << 12, f), Is.False, $"open at {f:X4}");
                Assert.That(DoorLeaves.TextureFraction(DoorLeaves.Closed << 12, f), Is.EqualTo(f), $"closed texture at {f:X4}");
            }
            Assert.That(DoorLeaves.Covers(0x4000, 0x4000), Is.True);
            Assert.That(DoorLeaves.Covers(0x4000, 0x4001), Is.False);
            Assert.That(DoorLeaves.Covers(0x4000, 0xC000), Is.True);
            Assert.That(DoorLeaves.Covers(0x4000, 0xBFFF), Is.False);
            for (int p = 1; p < 8; p++)
                for (int f = 0; f <= 0xFFFF; f += 0x40)
                    Assert.That(DoorLeaves.Covers(p << 12, f), Is.EqualTo(f <= p * 0x1000 || f >= 0x10000 - p * 0x1000), $"phase {p} at {f:X4}");
            // Phase 4: the left half (0 .. 0x4000) shows texture 0x4000 .. 0x8000, the right half (0xC000 .. 0xFFFF) 0x8000 .. 0xBFFF.
            Assert.That(DoorLeaves.TextureFraction(0x4000, 0x0000), Is.EqualTo(0x4000));
            Assert.That(DoorLeaves.TextureFraction(0x4000, 0x4000), Is.EqualTo(0x8000));
            Assert.That(DoorLeaves.TextureFraction(0x4000, 0xC000), Is.EqualTo(0x8000));
            Assert.That(DoorLeaves.TextureFraction(0x4000, 0xFFFF), Is.EqualTo(0xBFFF));
            Assert.That(DoorLeaves.TextureColumn(0x1000, 0x0000), Is.EqualTo(28), "phase 1, left edge: column 0x7000 >> 10");
            Assert.That(DoorLeaves.TextureColumn(0x1000, 0xFFFF), Is.EqualTo(35), "phase 1, right edge: column 0x8FFF >> 10");
        }

        static CellRecord DoorRecord(byte flags, byte phase) => new CellRecord { Kind = CellObjects.KindDoor, Flags = flags, Arg6 = phase };

        /// <summary>
        /// door_try_toggle and door_anim_step: mode 1 opens from 8 to 0 in 8 steps and closes back; mode 0, a disabled
        /// door and a blocked doorway never move; when the last motion ends, every door not fully closed is set open.
        /// </summary>
        [Test]
        public void DoorPhasesMoveInEightSteps()
        {
            var door = DoorRecord(0x05, DoorLeaves.Closed);
            var still = DoorRecord(0x04, DoorLeaves.Closed);       // mode 0
            var off = DoorRecord(0x01, DoorLeaves.Closed);         // mode 1, not enabled
            var halfway = DoorRecord(0x05, 3);                     // left half open, not moving
            var level = new Level { Header = new LevelHeader { Width = 1, Height = 4 }, Layout = Strahd.Levels };
            for (int i = 0; i < 4; i++) { var r = new[] { door, still, off, halfway }[i]; r.Y = (byte)i; level.Records.Add(r); }
            var doors = new LevelDoors(new CellObjects(level));

            Assert.That(doors.TryToggle(door, doorwayClear: false), Is.False, "blocked doorway");
            Assert.That(doors.TryToggle(still, true), Is.False, "mode 0");
            Assert.That(doors.TryToggle(off, true), Is.False, "not enabled");
            Assert.That(doors.TryToggle(door, true), Is.True, "opens");
            Assert.That(doors.TryToggle(door, true), Is.False, "already moving");
            var phases = new List<int>();
            for (int i = 0; i < 8; i++) { doors.Step(); phases.Add(door.Arg6); }
            Assert.That(phases, Is.EqualTo(new[] { 7, 6, 5, 4, 3, 2, 1, 0 }));
            Assert.That(doors.Moving, Is.Zero);
            Assert.That(halfway.Arg6, Is.EqualTo(DoorLeaves.Open), "reset rule: not fully closed becomes open");
            Assert.That(still.Arg6, Is.EqualTo(DoorLeaves.Closed), "reset rule keeps closed doors");

            Assert.That(doors.TryToggle(door, true), Is.True, "closes");
            for (int i = 0; i < 3; i++) doors.Step();
            Assert.That(door.Arg6, Is.EqualTo(3));
            for (int i = 0; i < 6; i++) doors.Step();
            Assert.That(door.Arg6, Is.EqualTo(DoorLeaves.Closed), "stops at 8");
            Assert.That(doors.Moving, Is.Zero);
        }

        /// <summary>
        /// The faces towards x -/+ 1 take table 0 and those towards y -/+ 1 table 2, as the original's ray caster meets them
        /// (LevelTextures.BaseTable): then 172 of the 175 switches show, on a face towards an open cell, a texture of the
        /// click tables' switch list, and all 43 locks a lock texture. With the tables the other way round it was 18 and
        /// 23, and level 0x17's switch at (12, 42) showed its wall without the lever. The three others show no listed
        /// texture on any open face in the original either: level 0x0c (20, 28), level 0x0d (39, 10) and (40, 10).
        /// </summary>
        [Test]
        public void SwitchAndLockFacesShowTheirClickTextures()
        {
            var res = ResFile.Open(GameData.Require(Strahd.Key, "RES4"));
            var clicks = Strahd.Clicks;
            bool IsSwitch(int t) => clicks.SwitchHits.Any(h => t == h.Texture || t == h.Texture + 1);
            bool IsLock(int t) => clicks.Keyholes.Any(h => h.Texture == t) || clicks.SharedKeyholeTextures.Contains(t);
            int switches = 0, shown = 0, locks = 0, locksShown = 0;
            var unshown = new List<string>();
            foreach (var lv in Levels())
            {
                var tex = new LevelTextures(res, lv.Header, null, Strahd.Textures);
                var objects = new CellObjects(lv);
                foreach (var r in lv.Records)
                {
                    if (r.Kind != CellObjects.KindSwitch && r.Kind != CellObjects.KindLock || lv.At(r.X, r.Y).IsOpen) continue;
                    bool visible = false;
                    for (int face = 0; face < 4; face++)
                    {
                        var (dx, dy) = DoorLeaves.Towards(face);
                        if (!InMap(lv, r.X + dx, r.Y + dy) || !lv.At(r.X + dx, r.Y + dy).IsOpen) continue;
                        var src = DoorLeaves.Face(objects, r.X, r.Y, face);
                        int n = tex.Resolve(src.WallType, face, 0, 0, src.Offset).Number;
                        visible |= r.Kind == CellObjects.KindSwitch ? IsSwitch(n) : IsLock(n);
                    }
                    if (r.Kind == CellObjects.KindSwitch)
                    {
                        switches++;
                        if (visible) shown++;
                        else unshown.Add($"{lv.Index:x2} ({r.X}, {r.Y})");
                    }
                    else
                    {
                        locks++;
                        if (visible) locksShown++;
                    }
                }
            }
            Assert.That((switches, shown, locks, locksShown), Is.EqualTo((175, 172, 43, 43)), "switches (all, a listed texture shows), locks (all, shows)");
            Assert.That(unshown, Is.EqualTo(new[] { "0c (20, 28)", "0d (39, 10)", "0d (40, 10)" }));
        }

        /// <summary>
        /// Level 0x17: the switch at (12, 42) (flag 4, trigger list 0) opens the secret door, fixture 0x54 at (11, 43)
        /// (frame 1). Seen from (11, 42) facing towards x + 1 (angle 270) its lever is at texture rows 26-37, columns
        /// 28-39 of 0x142, above the middle of the view: a click on it opens the door.
        /// </summary>
        [Test]
        public void Level23SwitchOpensTheSecretDoor()
        {
            var levels = LevelsFile.Open(GameData.Require(Strahd.Key, "LEVELS.DAT"));
            var g = GameWorld.Create(Strahd, levels, name => File.ReadAllBytes(GameData.Require(Strahd.Key, name)));
            DreamForge.Tests.World.TestWorld.RunClicking(g, GameWorld.Start(g, null, 0x17, 11, 42));
            g.Facing = 270;
            RayCast.Cast(g);
            var sw = g.Here.Objects.Find(12, 42);
            var door = g.Here.Fixtures.Single(f => f.Col >> 16 == 11 && f.Row >> 16 == 43);
            Assert.That((sw.Kind, sw.Flags & 1, door.StateBits >> 6 & 7), Is.EqualTo((CellObjects.KindSwitch, 0, 0)), "switch in position 0, door shut");

            Mouse.OnPointer(g, Mouse.ButtonLeft, 166, 80);   // screen column, row: on the lever
            Mouse.OnPointer(g, 0, 166, 80);
            DreamForge.Tests.World.TestWorld.RunClicking(g, WorldClicks.Dispatch(g));

            Assert.That(sw.Flags & 1, Is.EqualTo(1), "the switch flipped");
            Assert.That(door.StateBits >> 6 & 7, Is.EqualTo(1), "the secret door shows its open frame");
        }

        /// <summary>
        /// Smoke test across the stack: every enabled floor marker whose entry list toggles or opens a closed door makes
        /// that door fully open (phase 0) after 8 steps, the party can stand in it then and could not before.
        /// </summary>
        [Test]
        public void FloorMarkersOpenTheirDoors()
        {
            int opened = 0, tried = 0;
            foreach (var lv in Levels())
            {
                var g = StandingIn(lv);
                var objects = g.Here.Objects;
                var doors = g.Here.Doors;
                foreach (var marker in lv.Records.Where(r => r.Kind == CellObjects.KindMarker && r.Enabled && r.Trigger >= 0).ToList())
                {
                    foreach (var a in lv.TriggerLists[marker.Trigger].Actions.Where(a => a.Operation == 0 || a.Operation == 2))
                    {
                        var door = objects.DoorAt(a.X, a.Y);
                        if (door == null || !lv.At(a.X, a.Y).DoorLeaf || door.Arg6 != DoorLeaves.Closed || doors.Moving > 0) continue;
                        tried++;
                        bool blockedBefore = !PartyCanStand(g, a.X, a.Y);
                        var result = objects.Apply(a.Operation, a.X, a.Y, doors, doorwayClear: true);
                        for (int i = 0; i < 8; i++) doors.Step();
                        if (blockedBefore && result == CellOpResult.DoorMoves && door.Arg6 == DoorLeaves.Open && PartyCanStand(g, a.X, a.Y))
                            opened++;
                    }
                }
            }
            Assert.That(tried, Is.Positive, "floor markers that open a door");
            Assert.That(opened, Is.EqualTo(tried), "doors opened by their floor marker");
        }
    }
}
