// SPDX-License-Identifier: GPL-3.0-only
// Strahd's Possession: NPCs, objects and items as sprites (Simulation.SpriteFrames with the game's descriptors). The
// expected counts come from the game data over all 32 levels and the formulas of revenloft-re; see the doc comments.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;
using NUnit.Framework;

namespace DreamForge.Tests
{
    public class StrahdSpriteTests
    {
        static readonly GameProfile Strahd = StrahdsPossession.Profile;
        static readonly int TwoLayerFigure = StrahdDrawList.SetNumbers(new DrawTables()).TwoLayerFigure;

        // ---- 1. type tables ----

        /// <summary>
        /// NPCS.DAT in S has 0x45-byte records (revenloft-re src/res/gamedata.c): 83 types fill the file exactly. Type 34
        /// (MAN IN WOODS) has 7 frames, wait 5 and the frame sequence 0,1,2,3,2,3,0. M's 0x58 layout reads other fields.
        /// </summary>
        [Test]
        public void NpcTypesReadWithTheGamesLayout()
        {
            string path = GameData.Require(Strahd.Key, "NPCS.DAT");
            var npcs = NpcTypes.Open(path, Strahd.NpcTypes);
            Assert.That(npcs.Count, Is.EqualTo(83), "types");
            Assert.That(new FileInfo(path).Length, Is.EqualTo(4 + npcs.Count * Strahd.NpcTypes.RecordSize), "the records fill the file");
            var man = npcs[34];
            Assert.That(man.Frames, Is.EqualTo(7), "type 34 frames");
            Assert.That(man.Wait, Is.EqualTo(5), "type 34 wait");
            Assert.That(man.Sequence, Is.Not.Null, "type 34 has a frame sequence");
            Assert.That(man.Sequence.Take(7), Is.EqualTo(new byte[] { 0, 1, 2, 3, 2, 3, 0 }), "type 34 sequence");
        }

        /// <summary>
        /// INIT in S: sprite bases at entries 3-5 (NPC 0, object 2169, item 3316) and 175 object types of 7 bytes after
        /// the 18 entries, each with at least one frame. M's offsets would give 600, 49, 49.
        /// </summary>
        [Test]
        public void InitReadsWithTheGamesLayout()
        {
            var init = Init();
            Assert.That((init.NpcShapeBase, init.ObjectShapeBase, init.ItemShapeBase), Is.EqualTo((0, 2169, 3316)), "bases");
            Assert.That(init.ObjectTypes, Has.Length.EqualTo(175), "object types");
            Assert.That(init.ObjectTypes.Count(t => t.Frames >= 1), Is.EqualTo(175), "object types with a frame");
            Assert.That(init.Warnings, Is.Empty);
        }

        // ---- 2. every spawn has a picture ----

        /// <summary>
        /// All 1258 NPC, 4324 object and 622 item spawns of the 32 levels lead, through their type tables and the sprite
        /// bases, to a RES3 column shape with at least one drawn picture in frame 0. A wrong base, record layout or
        /// picture formula sends some of them to placeholders or other kinds of entry.
        /// </summary>
        [Test]
        public void EverySpawnHasAPicture()
        {
            var levels = Levels();
            var npcs = Npcs();
            var init = Init();
            var items = Items();
            var shapes = new Shapes();
            var missing = new List<string>();
            int npcSpawns = 0, objectSpawns = 0, itemSpawns = 0;
            for (int li = 0; li < levels.Length; li++)
            {
                foreach (var s in levels[li].NpcSpawns)
                {
                    npcSpawns++;
                    var t = npcs[s.Type];
                    if (t == null || !AnyDrawn(shapes, t.Views, v => SpriteFrames.NpcPicture(t, init.NpcShapeBase, 0, v)))
                        missing.Add($"level {li} NPC type {s.Type}");
                }
                foreach (var s in levels[li].ObjectSpawns)
                {
                    objectSpawns++;
                    var t = s.Type >= 0 && s.Type < init.ObjectTypes.Length ? init.ObjectTypes[s.Type] : null;
                    if (t == null || !AnyDrawn(shapes, t.Views, v => SpriteFrames.ObjectPicture(t, init.ObjectShapeBase, 0, v)))
                        missing.Add($"level {li} object type {s.Type}");
                }
                foreach (var s in levels[li].ItemSpawns)
                {
                    itemSpawns++;
                    var t = items[SpriteFrames.FloorItemType(s.Type, Strahd.Sprites)];
                    if (t == null || !AnyDrawn(shapes, t.Views, v => SpriteFrames.ItemPicture(t, init.ItemShapeBase, v)))
                        missing.Add($"level {li} item type {s.Type}");
                }
            }
            Assert.That((npcSpawns, objectSpawns, itemSpawns), Is.EqualTo((1258, 4324, 622)), "spawns");
            Assert.That(missing, Is.Empty, "spawns without a drawn picture");
        }

        /// <summary>
        /// Every column shape in RES3 fits the game's canvas of 128 rows, the rows the original's sprite scaler draws
        /// (revenloft-re src/engine/view/sprscale.c, view_draw_scaled_sprite: 0x80 lines): no run goes below row 127.
        /// </summary>
        [Test]
        public void ShapesFitTheCanvas()
        {
            const int OriginalRows = 0x80;
            var shapes = new Shapes();
            int drawn = 0;
            var taller = new List<string>();
            for (int i = 0; i < shapes.Count; i++)
            {
                var s = shapes.Get(i);
                if (s == null) continue;
                drawn++;
                if (s.Height != OriginalRows) taller.Add($"entry {i}: {s.Height} rows");
            }
            Assert.That(drawn, Is.Positive, "drawn shapes");
            Assert.That(taller, Is.Empty);
        }

        static bool AnyDrawn(Shapes shapes, int views, Func<int, int> picture)
        {
            for (int v = 0; v < SpriteFrames.PicturesPerFrame(views); v++)
                if (shapes.Drawn(picture(v))) return true;
            return false;
        }

        // ---- 3. view and facing ----

        /// <summary>
        /// The picture at the edges of each view count, worked out by hand from revenloft-re
        /// src/engine/view/sprites.c (view_pick_sprite_frame): 8 views round to 45 degrees, 4 don't round, 2 take the
        /// even or odd eighth, 16 step by 22.5 degrees on 8 pictures (two-layer types mirror the second half).
        /// </summary>
        [TestCase(0, 8, false, 0)]
        [TestCase(22, 8, false, 0)]
        [TestCase(23, 8, false, 1)]
        [TestCase(337, 8, false, 7)]
        [TestCase(338, 8, false, 0)]
        [TestCase(89, 4, false, 0)]
        [TestCase(90, 4, false, 1)]
        [TestCase(359, 4, false, 3)]
        [TestCase(22, 2, false, 0)]
        [TestCase(23, 2, false, 1)]
        [TestCase(67, 2, false, 1)]
        [TestCase(68, 2, false, 0)]
        [TestCase(180, 1, false, 0)]
        [TestCase(11, 16, false, 0)]
        [TestCase(12, 16, false, 1)]
        [TestCase(191, 16, false, 0)]   // w = 8: picture 0 again
        [TestCase(191, 16, true, 7)]    // two-layer: 7 - 0
        [TestCase(-23, 8, false, 7)]
        public void PictureForAngle(int angle, int views, bool twoLayer, int expected) =>
            Assert.That(SpriteFrames.PictureOffset(angle, views, twoLayer), Is.EqualTo(expected));

        /// <summary>
        /// Figures stand with their invisible side to the wall. Of the spawns of 8-view NPC types with an empty view in
        /// frame 0 (32), the directions in which the viewer would see an empty view (125) point at a wall cell next to
        /// the spawn at least 105 times; the drawn directions only 26 of 131 times. Counting the facing or the view the
        /// other way round, or a wrong picture rule, scatters the empty views and the number falls.
        /// </summary>
        [Test]
        public void EmptyViewsFaceWalls()
        {
            var npcs = Npcs();
            var init = Init();
            var shapes = new Shapes();
            int spawns = 0, emptyDirs = 0, emptyAtWall = 0;
            foreach (var lv in Levels())
                foreach (var s in lv.NpcSpawns)
                {
                    var t = npcs[s.Type];
                    if (t.Views != 8) continue;
                    var empty = Enumerable.Range(0, 8).Select(v => !shapes.Drawn(SpriteFrames.NpcPicture(t, init.NpcShapeBase, 0, v))).ToArray();
                    if (!empty.Any(e => e)) continue;
                    spawns++;
                    for (int d = 0; d < 8; d++)   // the viewer in direction d x 45 degrees, clockwise from y+1
                    {
                        int view = SpriteFrames.PictureOffset(SpriteFrames.ViewAngle(s.Facing, d * 45.0), 8);
                        if (!empty[view]) continue;
                        emptyDirs++;
                        double rad = d * 45 * Math.PI / 180;
                        int nx = s.X + (int)Math.Round(Math.Sin(rad)), ny = s.Y + (int)Math.Round(Math.Cos(rad));
                        if (nx < 0 || ny < 0 || nx >= lv.Width || ny >= lv.Height || !lv.At(nx, ny).IsOpen) emptyAtWall++;
                    }
                }
            Assert.That((spawns, emptyDirs), Is.EqualTo((32, 125)), "spawns with empty views, empty directions");
            Assert.That(emptyAtWall, Is.GreaterThanOrEqualTo(105), "empty directions that point at a wall");
        }

        // ---- 4. idle animation ----

        /// <summary>
        /// What the 1258 NPC spawns do while standing (revenloft-re src/game/monster/monster.c, world_step, from the
        /// type's flag word at +0x35): 1066 walk (ai or erratic; here they stand on frame 0), 127 flutter (bats, rats and
        /// crows; here still on frame 0), 43 animate in place, 22 have a single frame.
        /// </summary>
        [Test]
        public void IdleKindsOfAllSpawns()
        {
            var npcs = Npcs();
            var kinds = Levels().SelectMany(lv => lv.NpcSpawns).GroupBy(s => SpriteFrames.Classify(npcs[s.Type]))
                                .ToDictionary(g => g.Key, g => g.Count());
            Assert.That(new[] { IdleKind.Walks, IdleKind.Ambient, IdleKind.Animated, IdleKind.Still }.Select(k => kinds.GetValueOrDefault(k)),
                        Is.EqualTo(new[] { 1066, 127, 43, 22 }), "walks, ambient, animated, still");
        }

        /// <summary>
        /// Type 34 (MAN IN WOODS, wait 5): the frame moves on in the first world step and then every 6th step, and the
        /// picture row follows its sequence 0,1,2,3,2,3,0. An NPC that walks or flutters keeps frame 0.
        /// </summary>
        [Test]
        public void IdleAnimationFollowsTheSequence()
        {
            var npcs = Npcs();
            var man = npcs[34];
            var state = new IdleState();
            var changedAt = new List<int>();
            var rows = new List<int>();
            for (int step = 1; step <= 43; step++)
            {
                if (SpriteFrames.StepIdle(ref state, man))
                {
                    changedAt.Add(step);
                    rows.Add(man.Sequence[state.Frame]);
                }
            }
            Assert.That(changedAt, Is.EqualTo(new[] { 1, 7, 13, 19, 25, 31, 37, 43 }), "steps where the frame changes");
            Assert.That(rows, Is.EqualTo(new[] { 1, 2, 3, 2, 3, 0, 0, 1 }), "picture rows after each change");

            var walker = Enumerable.Range(0, npcs.Count).Select(i => npcs[i]).First(t => SpriteFrames.Classify(t) == IdleKind.Walks && t.Frames > 1);
            var w = new IdleState();
            for (int step = 0; step < 50; step++) SpriteFrames.StepIdle(ref w, walker);
            Assert.That(w.Frame, Is.Zero, "a walking type stands on frame 0");
        }

        // ---- 5. placement ----

        /// <summary>
        /// The game's SpriteLayout against the original's integer formulas (revenloft-re src/engine/view/sprscale.c,
        /// view_draw_scaled_sprite; src/engine/view/raycast.c, draw_run and scale_direct): for every tile size t that is
        /// a multiple of 16, a sprite and a wall of the same apparent size have 7 sprite rows for 8 wall rows, the
        /// sprite's bottom edge is t / 16 rows (2 wall texels) above the wall's, and a two-layer object's upper layer is
        /// lifted 88 picture rows.
        /// </summary>
        [Test]
        public void PlacementMatchesTheOriginal()
        {
            var sprites = Strahd.Sprites;
            for (int t = 16; t <= 256; t += 16)
            {
                SpriteFrames.SpriteRowSpan(t << 3, out int sTop, out int sRows);
                SpriteFrames.WallRowSpan(t << 3, out int wTop, out int wRows);
                Assert.That((float)sRows / wRows, Is.EqualTo(sprites.PixelTexels), $"t = {t}: sprite pixel in wall texels");
                Assert.That(wTop + wRows - (sTop + sRows), Is.EqualTo(t / 16), $"t = {t}: rows between the bottom edges");
                Assert.That((float)(wTop + wRows - (sTop + sRows)) * Strahd.Textures.WallHeight / wRows, Is.EqualTo(sprites.FootTexels),
                            $"t = {t}: foot height in wall texels");
            }
            Assert.That(SpriteFrames.LayerLift(sprites.CanvasHeight, SpriteFrames.UpperLayerCut), Is.EqualTo(88), "upper layer lift in picture rows");
            Assert.That(sprites.TowardsCamera, Is.EqualTo(0x2000 / 65536f), "view_project_point subtracts 0x2000 from the depth");
        }

        // ---- smoke ----

        /// <summary>
        /// Every level's sprites as the walker sets them up (groups, drawn NPC types, item types on the floor), stepped
        /// for 200 world steps: every picture they show stays a RES3 entry and nothing throws.
        /// </summary>
        [Test]
        public void AllLevelsAnimate()
        {
            var npcs = Npcs();
            var init = Init();
            int entries = new Shapes().Count, pictures = 0;
            foreach (var lv in Levels())
            {
                var objects = lv.ObjectSpawns.Select(s => (int)s.Type).ToArray();
                SpriteFrames.ObjectGroups(objects, out int[] positionFrom, out int[] facingFrom);
                Assert.That(positionFrom.Concat(facingFrom).All(i => i >= 0 && i < objects.Length), "group indices");
                // the two-layer figure's pictures come from its mode and state (DrawList.FigureImage), not from an idle animation
                var idle = lv.NpcSpawns.Where(s => s.Type != TwoLayerFigure)
                                       .Select(s => (type: npcs[s.Type], state: new IdleState())).ToArray();
                var frames = new int[objects.Length];
                for (int step = 0; step < 200; step++)
                {
                    for (int i = 0; i < idle.Length; i++)
                    {
                        SpriteFrames.StepIdle(ref idle[i].state, idle[i].type);
                        int e = SpriteFrames.NpcPicture(idle[i].type, init.NpcShapeBase, idle[i].state.Frame, 0);
                        Assert.That(e, Is.InRange(0, entries - 1));
                        pictures++;
                    }
                    for (int i = 0; i < objects.Length; i++)
                    {
                        var t = init.ObjectTypes[objects[i]];
                        frames[i] = SpriteFrames.StepObject(frames[i], objects[i], t, Strahd.Sprites);
                        int e = SpriteFrames.ObjectPicture(t, init.ObjectShapeBase, frames[i], 0, Strahd.Sprites.IsTwoLayer(objects[i]));
                        Assert.That(e, Is.InRange(0, entries - 1));
                        pictures++;
                    }
                }
            }
            Assert.That(pictures, Is.Positive);
        }

        // ---- helpers ----

        static Level[] Levels()
        {
            var file = LevelsFile.Open(GameData.Require(Strahd.Key, "LEVELS.DAT"));
            return Enumerable.Range(0, file.Count).Select(i => file.ReadLevel(i, Strahd.Levels)).ToArray();
        }

        static NpcTypes Npcs() => NpcTypes.Open(GameData.Require(Strahd.Key, "NPCS.DAT"), Strahd.NpcTypes);
        static GameInit Init() => GameInit.Open(GameData.Require(Strahd.Key, "INIT"), Strahd.Init);
        static ItemTypes Items() => ItemTypes.Open(GameData.Require(Strahd.Key, "OBJECTS.DAT"));

        /// <summary>RES3 with a cache of which entries are column shapes with drawn pixels.</summary>
        sealed class Shapes
        {
            readonly ResFile res = ResFile.Open(GameData.Require(Strahd.Key, "RES3"));
            readonly Dictionary<int, ColumnShape> decoded = new Dictionary<int, ColumnShape>();

            public int Count => res.Entries.Count;

            /// <summary>The shape at <paramref name="entry"/> on the game's canvas, or null for a placeholder, another type or out of range.</summary>
            public ColumnShape Get(int entry)
            {
                if (decoded.TryGetValue(entry, out var s)) return s;
                s = null;
                if (entry >= 0 && entry < res.Entries.Count && Strahd.Textures.IsShape(res.Entries[entry]))
                {
                    var e = res.Entries[entry];
                    var r = ResCompression.Decode(res.ReadPayload(e), e.Compression, (int)e.DecodedSize, out byte[] data);
                    if (!r.Ok) throw new InvalidDataException($"entry {entry}: {r.Message}");
                    if (!ColumnShape.IsStub(data)) s = ColumnShape.Decode(data, Strahd.Sprites.CanvasHeight);
                }
                return decoded[entry] = s;
            }

            public bool Drawn(int entry) => Get(entry) != null;
        }
    }
}
