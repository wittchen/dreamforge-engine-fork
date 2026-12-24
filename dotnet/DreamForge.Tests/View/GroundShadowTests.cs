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
        public void WhatLiesOnTheGroundHasNone()
        {
            Assert.That(Foot((2, 44, 28, 20, Red)).Stands, Is.True, "a box");
            Assert.That(Foot((2, 48, 28, 16, Red)).Stands, Is.False, "flat");
            var heap = new[] { (2, 36, 8, 8, Red), (22, 36, 8, 8, Red), (2, 56, 8, 8, Red), (22, 56, 8, 8, Red) };
            Assert.That(Foot(heap).Stands, Is.False, "single pieces");
            Assert.That(Foot(heap.Append((2, 0, 8, 8, Red)).ToArray()).Stands, Is.True, "as ragged, but tall");
            Assert.That(Foot((2, 36, 28, 8, Red), (14, 44, 4, 20, Red)).Stands, Is.True, "as ragged, but on one leg");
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
