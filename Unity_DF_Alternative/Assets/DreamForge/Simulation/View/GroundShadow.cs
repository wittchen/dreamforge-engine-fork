// SPDX-License-Identifier: GPL-3.0-only
// The soft shadow on the ground under what stands on it (docs/architecture.md, "Presentation"): which things have one, where
// it lies and how big it is; and how far a thing that ends just above the ground is set down on it (GroundShadow.SetDown).
// The shader GroundShadow draws the shadow, fed by World.GroundShadowView.
using System;
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Formats;

namespace DreamForge.Simulation
{
    /// <summary>What a picture of a thing (RES3) shows at its foot: the lowest sixteenth of its canvas from the lowest drawn row up.</summary>
    public readonly struct PictureFoot
    {
        /// <summary>The rows of the canvas from its top to the end of the lowest drawn one; 0: nothing is drawn.</summary>
        public readonly int Rows;
        /// <summary>The foot's width in columns, and how far its middle is to the right of the canvas' middle.</summary>
        public readonly double Width, Middle;
        /// <summary>The picture is one of something that stands: it has no shadow drawn into it and shows nothing that lies flat (<see cref="GroundShadow"/>).</summary>
        public readonly bool Stands;
        /// <summary>The picture is one of something that lies flat or is a heap, without a shadow drawn into it: its shadow is fainter and narrower.</summary>
        public readonly bool Lies;

        // A drawn shadow is one dark grey or black all over: its brightest part, how far its red, green and blue are apart, and the part of the foot it takes at least.
        const int ShadowBrightest = 72, ShadowGrey = 4;
        const double ShadowPart = 0.3;
        // What lies there: lower than that part of its width; or a heap of single pieces: not much taller than wide, less than
        // that part of its rectangle drawn, and as wide at its foot as anywhere.
        const double FlatBelow = 0.65, HeapBelow = 1.3, HeapDrawn = 0.54, HeapFoot = 0.8;

        /// <summary>The foot of <paramref name="shape"/>, whose colours are those of <paramref name="palette"/>.</summary>
        public PictureFoot(ColumnShape shape, Palette palette)
        {
            this = default;
            if (shape == null || shape.DrawnPixels == 0) return;
            int w = shape.Width, top = Array.IndexOf(shape.Opaque, true) / w, low = Array.LastIndexOf(shape.Opaque, true) / w;
            int foot = Math.Max(top, low + 1 - shape.Height / 16), left = w, right = -1, footLeft = w, footRight = -1, most = 0, inFoot = 0;
            var colours = new int[Palette.Colours];
            for (int y = top; y <= low; y++)
                for (int x = 0; x < w; x++)
                {
                    if (!shape.Opaque[y * w + x]) continue;
                    left = Math.Min(left, x);
                    right = Math.Max(right, x);
                    if (y < foot) continue;
                    footLeft = Math.Min(footLeft, x);
                    footRight = Math.Max(footRight, x);
                    inFoot++;
                    int c = shape.Indices[y * w + x];
                    if (++colours[c] > colours[most]) most = c;
                }
            Rows = low + 1;
            Width = footRight + 1 - footLeft;
            Middle = (footLeft + footRight + 1 - w) / 2.0;
            int r = palette.Rgb[most * 3], g = palette.Rgb[most * 3 + 1], b = palette.Rgb[most * 3 + 2], brightest = Math.Max(r, Math.Max(g, b));
            bool shadow = colours[most] >= ShadowPart * inFoot && brightest <= ShadowBrightest && brightest - Math.Min(r, Math.Min(g, b)) <= ShadowGrey;
            double wide = right + 1 - left, high = low + 1 - top;
            bool flat = high < FlatBelow * wide;
            bool heap = high < HeapBelow * wide && shape.DrawnPixels < HeapDrawn * wide * high && Width >= HeapFoot * wide;
            Stands = !shadow && !flat && !heap;
            Lies = !shadow && (flat || heap);
        }
    }

    /// <summary>One shadow on the ground, in cells from the eye: the middle of the edge that is darkest to the right and in front, half its length, the seam round it over which the shadow fades, and how much darker the ground is at the edge (1: black).</summary>
    public readonly struct ShadowSpot
    {
        public readonly double Side, Ahead, HalfWidth, Seam, Strength;
        public ShadowSpot(double side, double ahead, double halfWidth, double seam, double strength)
        {
            Side = side;
            Ahead = ahead;
            HalfWidth = halfWidth;
            Seam = seam;
            Strength = strength;
        }
    }

    /// <summary>
    /// A soft dark seam on the ground along the foot of every figure, fixture and floor item on it, a fainter and narrower one
    /// along what lies flat or is a heap (<see cref="PictureFoot.Lies"/>). A thing has none
    /// that flies or hangs, stands on another one or reaches below the floor (<see cref="OnGround"/>); is a missile, or
    /// drawn see-through or not at all (<see cref="Has"/>); whose picture has a shadow drawn into it;
    /// and no figure in a game that draws a shadow under its figures itself (M).
    /// </summary>
    [NotOriginal(NotOriginalKind.Addition, "the owner, 24.12.2026: a soft dark spot under every thing and figure, so that they sit firmly on the ground, in all three games, with and without HD pictures; the original has none")]
    public static class GroundShadow
    {
        /// <summary>How much darker the ground is along the edge of a foot (1: black), and the cells over which that fades to the front and the sides.</summary>
        public const double Strength = 0.45, Seam = 0.1;
        /// <summary>The same for what lies there.</summary>
        public const double LyingStrength = 0.25, LyingSeam = 0.05;
        /// <summary>The cells in front of the eye beyond which there is no shadow, the cells over which they fade before that, and how many there are at most, the nearest.</summary>
        public const double Reach = 12, Fade = 4;
        public const int Most = 64;

        // How far the lowest drawn row is from the floor at most, in storeys.
        const double Off = 0.075;
        // A fixture or floor item whose first picture ends higher, up to High, is on the floor if one of its views ends no higher than Low (tents, planks, bedrolls); what hangs has none.
        const double High = 0.14, Low = 0.081;

        /// <summary>
        /// How far above the floor a picture ends, in storeys, whose canvas is <paramref name="raise"/> rows above its place
        /// (<see cref="SpritePicture.Raise"/>) and whose lowest drawn row ends after <paramref name="rows"/>, on walls of <paramref name="wallTexels"/> rows.
        /// </summary>
        public static double Above(SpriteLayout sprites, int wallTexels, int raise, int rows) =>
            (sprites.FootTexels + (sprites.CanvasHeight + raise - rows) * sprites.PixelTexels) / wallTexels;

        /// <summary>Whether a picture that ends so far <paramref name="above"/> the floor stands on it.</summary>
        public static bool OnGround(double above) => Math.Abs(above) <= Off;

        /// <summary>
        /// Whether a fixture or floor item is one that is on the floor (false: it hangs, stands on another thing or goes through the floor),
        /// and how far it is set down, <paramref name="by"/> storeys, so that the lowest drawn row of its picture is on the floor.
        /// The original ends its pictures up to a seventh of a storey above the floor, every one in S. Each view is set down on its own, whatever frame it shows, so that
        /// an animation does not shake; the pieces of a group (a counter, a fence) all as far as the lowest of them, so
        /// that they stay in line.
        /// </summary>
        /// <param name="view">The picture's number in its frame (<see cref="ViewOf"/>).</param>
        /// <param name="rows">The rows of a RES3 picture down to its lowest drawn one (<see cref="PictureFoot.Rows"/>).</param>
        [NotOriginal(NotOriginalKind.Addition, "the owner, 25.12.2026: what ends just above the ground is set down on it, chests and barrels too, in all three games; the original leaves the gap")]
        public static bool SetDown(DrawTables t, SpriteLayout sprites, int wallTexels, SpriteKind kind, int type, int view, int raise, Func<int, int> rows, out double by)
        {
            by = 0;
            if (kind != SpriteKind.Fixture && kind != SpriteKind.FloorItem) return false;
            int first = type, count = 1;
            if (kind == SpriteKind.Fixture && t.Groups != null && t.Groups.Of(type, out _, out int piece) && piece >= 0)
            {
                first = type - piece;
                count = t.Groups.Pieces;
            }
            int Lowest(int shown)
            {
                int most = 0;
                for (int i = first; i < first + count; i++)
                {
                    var it = DrawScene.TypeIn(kind == SpriteKind.Fixture ? t.FixtureTypes : t.ItemTypes, i);
                    if (i == type || shown < SpriteFrames.PicturesPerFrame(it.Views)) most = Math.Max(most, rows(it.ShapeBase + t.SpriteBase[(int)kind] + shown));
                }
                return most;
            }
            double Gap(int shown) => Lowest(shown) is int low && low > 0 ? Above(sprites, wallTexels, raise, low) : double.NaN;
            double still = Gap(0);
            bool on = OnGround(still);
            if (!on && still > 0 && still <= High)
                for (int i = 1; i < SpriteFrames.PicturesPerFrame(DrawScene.TypeIn(kind == SpriteKind.Fixture ? t.FixtureTypes : t.ItemTypes, type).Views); i++)
                    on |= Gap(i) is double gap && gap >= -Off && gap <= Low;
            if (on && Gap(view) is double above && above > 0) by = above;
            return on;
        }

        // How far from a fixture's place, in 1/65536 cells, a thing on it is at most: M and P raise what is on its very place, S's levels are a little less exact.
        const int SameSpot = 65536 / 10;

        /// <summary>
        /// The fixture that <paramref name="o"/> stands on, which is not on the floor itself (a candle on a table): the first of
        /// <paramref name="fixtures"/> on the same spot that is on the floor (<paramref name="onFloor"/>, by its number); -1 for none.
        /// What stands on a fixture is set down as far as it (<see cref="SetDown"/>), or it would hover over it.
        /// </summary>
        public static int StandsOn(IReadOnlyList<PlacedObject> fixtures, PlacedObject o, Func<int, bool> onFloor)
        {
            foreach (int i in FixturesAt(fixtures, o))
                if (onFloor(i)) return i;
            return -1;
        }

        /// <summary>The fixtures on the place of <paramref name="o"/>, itself not among them: those it can stand on.</summary>
        public static int[] FixturesAt(IReadOnlyList<PlacedObject> fixtures, PlacedObject o)
        {
            var at = new List<int>();
            for (int i = 0; i < fixtures.Count; i++)
                if (fixtures[i] != o && Math.Abs((long)fixtures[i].Col - o.Col) <= SameSpot && Math.Abs((long)fixtures[i].Row - o.Row) <= SameSpot) at.Add(i);
            return at.ToArray();
        }

        /// <summary>Which picture of its frame <paramref name="image"/> is, a RES3 picture of the fixture or floor item <paramref name="o"/>.</summary>
        public static int ViewOf(DrawTables t, SpriteKind kind, PlacedObject o, int image)
        {
            var type = DrawScene.TypeIn(kind == SpriteKind.Fixture ? t.FixtureTypes : t.ItemTypes, o.Type);
            int view = image - t.SpriteBase[(int)kind] - type.ShapeBase - (kind == SpriteKind.Fixture ? type.Views * o.Frame : 0);
            return view >= 0 && view < SpriteFrames.PicturesPerFrame(type.Views) ? view : 0;
        }

        /// <summary>Whether <paramref name="o"/> of <paramref name="kind"/>, shown as <paramref name="p"/>, is a thing that has a shadow, whatever its picture shows.</summary>
        public static bool Has(DrawTables t, SpriteKind kind, PlacedObject o, in SpritePicture p) =>
            kind != SpriteKind.Missile && p.Image >= 0 && p.Scale == 1 && !(kind == SpriteKind.FloorItem && o.Flying)
            && !(kind == SpriteKind.Monster && t.Shadow != null) && !(t.SeeThrough != null && t.SeeThrough(kind, o));

        /// <summary>
        /// The picture that tells for <paramref name="o"/> whether it stands on the ground: its type's first one, so that the
        /// shadow neither comes nor goes while the thing moves and the party walks round it; a dead figure's is its own.
        /// </summary>
        public static int FirstPicture(DrawTables t, SpriteKind kind, PlacedObject o, MonsterType type, in SpritePicture p)
        {
            if (kind != SpriteKind.Monster) return DrawScene.TypeIn(kind == SpriteKind.Fixture ? t.FixtureTypes : t.ItemTypes, o.Type).ShapeBase + t.SpriteBase[(int)kind];
            if (o.Dead) return p.Image;
            var still = new PlacedObject { Type = o.Type };
            var (image, turns) = t.FigurePicture != null ? t.FigurePicture(t, type, still) : (DrawList.FigureImage(t, type, still, 0), true);
            return turns ? image + t.SpriteBase[(int)kind] : image;
        }

        /// <summary>
        /// The shadow of a thing <paramref name="side"/> cells to the right and <paramref name="ahead"/> cells in front of the
        /// eye, whose picture shows <paramref name="foot"/> with columns <paramref name="column"/> cells wide. It lies where
        /// the picture meets the ground on the screen: <paramref name="towards"/> cells nearer than the thing stands
        /// (view_project_point), and a little farther for a picture that ends <paramref name="above"/> the floor, seen from
        /// <paramref name="eye"/> above it (both in storeys), or the thing would seem to hover over its shadow.
        /// To the sides the seam lies half under the foot, so that it does not stick out; a small thing's is no wider than half its foot.
        /// What <paramref name="lies"/> there has a fainter and narrower one.
        /// </summary>
        public static ShadowSpot Under(double side, double ahead, in PictureFoot foot, double column, double towards, double above, double eye, bool lies = false)
        {
            double farther = eye > 2 * Off ? eye / (eye - Math.Clamp(above, -Off, Off)) : 1, half = foot.Width / 2 * column * farther, seam = Math.Min(half, lies ? LyingSeam : Seam);
            return new ShadowSpot((side + foot.Middle * column) * farther, (ahead - towards) * farther, half - seam / 2, seam, lies ? LyingStrength : Strength);
        }
    }
}
