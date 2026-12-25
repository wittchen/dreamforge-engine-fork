// SPDX-License-Identifier: GPL-3.0-only
// The soft shadow on the ground (GroundShadow): which things have one and where it lies.
using System;
using System.Collections.Generic;
using System.Linq;
using DreamForge.Formats;
using DreamForge.Simulation;
using NUnit.Framework;

namespace DreamForge.Tests.View
{
    public class GroundShadowTests
    {
        const int Black = 1, Brown = 2, Grey = 3, Red = 4;

        static Palette Colours()
        {
            var rgb = new byte[Palette.Colours * 3];
            new byte[] { 0, 0, 0, 0, 0, 0, 60, 40, 10, 120, 120, 120, 200, 0, 0 }.CopyTo(rgb, 0);
            return new Palette(rgb);
        }

        /// <summary>A shape on a canvas of 32 columns and 64 rows with the boxes (left, top, width, height, colour) drawn on it, a later one over an earlier one.</summary>
        static ColumnShape Shape(params (int X, int Y, int W, int H, int Colour)[] boxes)
        {
            const int w = 32, h = 64;
            var px = new int[w * h];
            foreach (var b in boxes)
                for (int y = b.Y; y < b.Y + b.H; y++)
                    for (int x = b.X; x < b.X + b.W; x++) px[y * w + x] = b.Colour;
            var d = new List<byte>();
            void U16(int v) { d.Add((byte)v); d.Add((byte)(v >> 8)); }
            foreach (int v in new[] { w, 0, w - 1, 0, h - 1 }) U16(v);
            var runs = Enumerable.Range(0, w).Select(x => Enumerable.Range(0, h).Where(y => px[y * w + x] > 0).ToArray()).ToArray();
            int at = 10 + 2 * w, pixels = at + runs.Sum(r => r.Length * 6 + 2);
            foreach (var r in runs) { U16(at); at += r.Length * 6 + 2; }
            var data = new List<byte>();
            for (int x = 0; x < w; x++)
            {
                foreach (int y in runs[x]) { U16((y + 1) * 2); U16(pixels + data.Count - y); U16(y * 2); data.Add((byte)px[y * w + x]); }
                U16(0);
            }
            return ColumnShape.Decode(d.Concat(data).ToArray(), h);
        }

        static PictureFoot Foot(params (int X, int Y, int W, int H, int Colour)[] boxes) => new PictureFoot(Shape(boxes), Colours());

        /// <summary>The foot is the lowest four of the 64 rows: its width and middle are those of what is drawn there, not of the whole picture.</summary>
        [Test]
        public void TheFootIsWhatIsDrawnLowest()
        {
            var foot = Foot((4, 10, 24, 34, Red), (18, 44, 6, 6, Red));
            Assert.That((foot.Rows, foot.Width, foot.Middle, foot.Stands), Is.EqualTo((50, 6.0, 5.0, true)));
            Assert.That(new PictureFoot(null, Colours()).Rows, Is.Zero);
        }

        [Test]
        public void APictureWithAShadowDrawnIntoItGetsNoOther()
        {
            Assert.That(Foot((8, 10, 16, 50, Red), (8, 57, 16, 3, Black)).Stands, Is.False, "most of the foot is black");
            Assert.That(Foot((8, 10, 16, 50, Red), (8, 59, 16, 1, Black)).Stands, Is.True, "an outline is no shadow");
            Assert.That(Foot((8, 10, 16, 47, Red), (8, 57, 16, 1, Grey), (8, 58, 16, 1, Brown), (8, 59, 17, 1, Black)).Stands, Is.True, "an outline of a foot of many colours");
            Assert.That(Foot((8, 10, 16, 50, Brown)).Stands, Is.True, "dark, but a colour");
            Assert.That(Foot((8, 10, 16, 50, Grey)).Stands, Is.True, "grey, but bright");
        }

        [Test]
        public void WhatLiesOnTheGroundHasAFainterOne()
        {
            Assert.That(Foot((2, 44, 28, 20, Red)).Stands, Is.True, "a box");
            Assert.That(Foot((2, 48, 28, 16, Red)).Stands, Is.False, "flat");
            var heap = new[] { (2, 36, 8, 8, Red), (22, 36, 8, 8, Red), (2, 56, 8, 8, Red), (22, 56, 8, 8, Red) };
            Assert.That(Foot(heap).Stands, Is.False, "single pieces");
            Assert.That(Foot(heap.Append((2, 0, 8, 8, Red)).ToArray()).Stands, Is.True, "as ragged, but tall");
            Assert.That(Foot((2, 36, 28, 8, Red), (14, 44, 4, 20, Red)).Stands, Is.True, "as ragged, but on one leg");
            var flat = Foot((2, 48, 28, 16, Red));
            Assert.That((flat.Lies, Foot(heap).Lies, Foot((2, 44, 28, 20, Red)).Lies), Is.EqualTo((true, true, false)));
            Assert.That(Foot((2, 48, 28, 16, Black)).Lies, Is.False, "flat, but with its own shadow");
            ShadowSpot Under(bool lies) => GroundShadow.Under(0, 3, flat, 1 / 32.0, 0, 0, 0.5, lies);
            Assert.That((Under(true).Strength, Under(true).Seam), Is.EqualTo((GroundShadow.LyingStrength, GroundShadow.LyingSeam)));
            Assert.That(Under(true).Strength, Is.LessThan(Under(false).Strength));
            Assert.That(Under(true).Seam, Is.LessThan(Under(false).Seam));
        }

        /// <summary>A canvas of 128 rows, each 7/8 of a wall's 112, that ends 2 above the floor (S), and one of 192 rows as high as the wall (M, P).</summary>
        [Test]
        public void OnlyWhatReachesTheFloorStandsOnIt()
        {
            var small = new SpriteLayout { CanvasHeight = 128, PixelTexels = 7f / 8f, FootTexels = 2 };
            Assert.That(new[] { 128, 121, 120 }.Select(rows => GroundShadow.OnGround(GroundShadow.Above(small, 112, 0, rows))), Is.EqualTo(new[] { true, true, false }));
            var high = new SpriteLayout { CanvasHeight = 192, PixelTexels = 1, FootTexels = 0 };
            bool On(int raise, int rows) => GroundShadow.OnGround(GroundShadow.Above(high, 192, raise, rows));
            Assert.That((On(0, 192), On(-64, 128), On(0, 178), On(0, 177)), Is.EqualTo((true, true, true, false)));
            Assert.That((On(5, 128), On(-43, 192)), Is.EqualTo((false, false)), "on a table, through the floor");
        }

        /// <summary>
        /// A thing that ends just above the floor is set down until its lowest drawn row is on it, each view on its own and whatever
        /// frame it shows; the pieces of a group together; one that hangs, stands on another or reaches the floor stays.
        /// </summary>
        [Test]
        public void WhatEndsJustAboveTheFloorIsSetDownOnIt()
        {
            var small = new SpriteLayout { CanvasHeight = 128, PixelTexels = 7f / 8f, FootTexels = 2 };
            var t = new DrawTables { FixtureTypes = new ObjectType[9], ItemTypes = new[] { new ObjectType { ShapeBase = 40, Views = 1 } } };
            t.FixtureTypes[1] = new ObjectType { ShapeBase = 0, Views = 4 };                                        // a chest
            for (int i = 0; i < 3; i++) t.FixtureTypes[2 + i] = new ObjectType { ShapeBase = 10 + i, Views = 1 };    // a counter's three pieces
            t.FixtureTypes[8] = new ObjectType { ShapeBase = 20, Views = 1 };                                       // a lamp
            t.FixtureTypes[5] = new ObjectType { ShapeBase = 30, Views = 2 };                                       // a tent
            t.FixtureTypes[6] = new ObjectType { ShapeBase = 40, Views = 2 };                                       // a rope
            t.SpriteBase[(int)SpriteKind.Fixture] = 100;
            t.SpriteBase[(int)SpriteKind.FloorItem] = 200;
            var rows = new Dictionary<int, int> { [100] = 124, [101] = 128, [102] = 116, [103] = 0, [110] = 121, [111] = 126, [112] = 123, [120] = 90, [240] = 122,
                                                   [130] = 114, [131] = 120, [140] = 114, [141] = 119 };
            double Lower(SpriteKind kind, int type, int view = 0) => GroundShadow.SetDown(t, small, 112, kind, type, view, 0, k => rows[k], out double by) ? by : -1;
            double Gap(int r) => GroundShadow.Above(small, 112, 0, r);
            t.Groups = new FixtureGroups(2, 3, 1);
            Assert.That(new[] { Lower(SpriteKind.Fixture, 1), Lower(SpriteKind.Fixture, 1, 1), Lower(SpriteKind.Fixture, 1, 2), Lower(SpriteKind.Fixture, 1, 3) },
                        Is.EqualTo(new[] { Gap(124), Gap(128), Gap(116), 0 }), "a chest, view by view, one of them empty");
            Assert.That(new[] { 2, 3, 4 }.Select(type => Lower(SpriteKind.Fixture, type)), Is.All.EqualTo(Gap(126)), "a counter's pieces stay in line");
            Assert.That(Lower(SpriteKind.FloorItem, 0), Is.EqualTo(Gap(122)));
            Assert.That((Lower(SpriteKind.Fixture, 5), Lower(SpriteKind.Fixture, 5, 1)), Is.EqualTo((Gap(114), Gap(120))), "a tent, whose lowest view tells");
            Assert.That((Lower(SpriteKind.Fixture, 6), Lower(SpriteKind.Fixture, 8), Lower(SpriteKind.Monster, 1)), Is.EqualTo((-1.0, -1.0, -1.0)), "two that hang, a figure");
            var high = new SpriteLayout { CanvasHeight = 192, PixelTexels = 1, FootTexels = 0 };
            double Raised(int raise, int r) => GroundShadow.SetDown(t, high, 192, SpriteKind.FloorItem, 0, 0, raise, k => r, out double by) ? by : -1;
            Assert.That(new[] { Raised(0, 192), Raised(-64, 128), Raised(-60, 128), Raised(-70, 128), Raised(0, 128) }, Is.EqualTo(new[] { 0, 0, 4 / 192.0, 0, -1 }).Within(1e-6),
                        "on the floor, just above it, a little below it, on a table");
            var chest = new PlacedObject { Type = 1, Frame = 2 };
            Assert.That((GroundShadow.ViewOf(t, SpriteKind.Fixture, chest, 100 + 2 * 4 + 1), GroundShadow.ViewOf(t, SpriteKind.Fixture, chest, 7)), Is.EqualTo((1, 0)));
        }

        /// <summary>A candle goes down with the table on its spot, not with a hanging lamp there or a table farther away.</summary>
        [Test]
        public void WhatStandsOnAFixtureGoesDownWithIt()
        {
            PlacedObject At(double x, double y) => new PlacedObject { Col = (int)(x * 65536), Row = (int)(y * 65536) };
            var things = new[] { At(5.5, 5.5), At(3.5, 5.5), At(3.5, 5.5), At(3.55, 5.5), At(3.2, 5.5) };    // candle 1, lamp 2, table 3
            Assert.That(GroundShadow.StandsOn(things, things[1], i => i != 2), Is.EqualTo(3));
            Assert.That(GroundShadow.StandsOn(things, things[0], i => i != 2), Is.EqualTo(-1));
        }

        [Test]
        public void WhatFliesOrIsNotSeenHasNone()
        {
            var t = new DrawTables();
            var shown = new SpritePicture { Image = 7, Scale = 1 };
            bool Has(SpriteKind kind, PlacedObject o, SpritePicture p) => GroundShadow.Has(t, kind, o, p);
            var thing = new PlacedObject { Type = 5 };
            foreach (var kind in new[] { SpriteKind.Monster, SpriteKind.Fixture, SpriteKind.FloorItem }) Assert.That(Has(kind, thing, shown), Is.True, kind.ToString());
            Assert.That(Has(SpriteKind.Missile, thing, shown), Is.False, "a missile");
            Assert.That(Has(SpriteKind.FloorItem, new PlacedObject { Type = 5, Flying = true }, shown), Is.False, "a thrown item");
            Assert.That(Has(SpriteKind.Monster, thing, new SpritePicture { Image = -1, Scale = 1 }), Is.False, "not seen");
            Assert.That(Has(SpriteKind.Monster, thing, new SpritePicture { Image = 7, Scale = 0.5 }), Is.False, "drawn smaller, towards the horizon");
            t.SeeThrough = (kind, o) => o.Type == 5;
            Assert.That(Has(SpriteKind.Monster, thing, shown), Is.False, "see-through");
            Assert.That(Has(SpriteKind.Monster, new PlacedObject { Type = 6 }, shown), Is.True);
            t.SeeThrough = null;
            t.Shadow = o => (0, 0);
            Assert.That(Has(SpriteKind.Monster, thing, shown), Is.False, "the game draws its figures' shadows");
            Assert.That(Has(SpriteKind.Fixture, thing, shown), Is.True, "but not those of the others");
        }

        /// <summary>One picture tells for a thing, whatever frame, attack or side it shows; a dead one's own.</summary>
        [Test]
        public void TheFirstPictureTellsForAll()
        {
            var t = new DrawTables { FixtureTypes = new[] { new ObjectType { ShapeBase = 30, Views = 4 } }, ItemTypes = new[] { new ObjectType { ShapeBase = 40 } } };
            t.SpriteBase[(int)SpriteKind.Monster] = 1000;
            t.SpriteBase[(int)SpriteKind.Fixture] = 2000;
            t.SpriteBase[(int)SpriteKind.FloorItem] = 3000;
            var type = new MonsterType { ImageBase = 20, Views = 5, Frames = 4 };
            var shown = new SpritePicture { Image = 77 };
            int First(SpriteKind kind, PlacedObject o) => GroundShadow.FirstPicture(t, kind, o, type, shown);
            Assert.That(First(SpriteKind.Monster, new PlacedObject { Frame = 3 }), Is.EqualTo(1020));
            Assert.That(First(SpriteKind.Fixture, new PlacedObject { Frame = 2 }), Is.EqualTo(2030));
            Assert.That(First(SpriteKind.FloorItem, new PlacedObject()), Is.EqualTo(3040));
            Assert.That(First(SpriteKind.Monster, new PlacedObject { Dead = true }), Is.EqualTo(77));
            t.FigurePicture = (tables, m, o) => (500 + o.Frame, false);
            Assert.That(First(SpriteKind.Monster, new PlacedObject { Frame = 3 }), Is.EqualTo(500));
        }

        /// <summary>The shadow lies where the picture's foot meets the ground, not where the thing or its canvas has its middle, as wide as the foot, with a seam that a small thing has narrower.</summary>
        [Test]
        public void TheShadowLiesUnderThePicture()
        {
            var foot = Foot((18, 30, 6, 34, Red));
            const double side = 1.5, ahead = 3, towards = 0.125, column = 1 / 32.0;
            var s = GroundShadow.Under(side, ahead, foot, column, towards, 0, 0.5);
            Assert.That((s.Side, s.Ahead, s.HalfWidth, s.Seam), Is.EqualTo((side + 5 * column, ahead - towards, 1.5 * column, 3 * column)));
            // a picture that ends above the floor covers on the screen what lies farther away: from half a storey, a twentieth higher, a ninth
            var higher = GroundShadow.Under(side, ahead, foot, column, towards, 0.05, 0.5);
            Assert.That(new[] { higher.Side / s.Side, higher.Ahead / s.Ahead, (higher.HalfWidth + higher.Seam / 2) / (s.HalfWidth + s.Seam / 2) }, Is.All.EqualTo(10 / 9.0).Within(1e-9));
            Assert.That(GroundShadow.Under(0, ahead, Foot((0, 30, 32, 34, Red)), column, towards, 0, 0.5).Seam, Is.EqualTo(GroundShadow.Seam), "a wide thing's is no wider for that");
        }
    }
}
