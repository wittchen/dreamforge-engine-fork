// SPDX-License-Identifier: GPL-3.0-only
// The soft shadow on the ground under what stands on it (docs/architecture.md, "Presentation"): which things have one, where
// it lies and how big it is. The shader GroundShadow draws it, fed by World.GroundShadowView.
using System;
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
        }
    }

    /// <summary>One shadow on the ground, in cells from the eye: the middle of the edge that is darkest to the right and in front, half its length, and the seam round it over which the shadow fades.</summary>
    public readonly struct ShadowSpot
    {
        public readonly double Side, Ahead, HalfWidth, Seam;
        public ShadowSpot(double side, double ahead, double halfWidth, double seam)
        {
            Side = side;
            Ahead = ahead;
            HalfWidth = halfWidth;
            Seam = seam;
        }
    }

    /// <summary>
    /// A soft dark seam on the ground along the foot of every figure, fixture and floor item that stands on it. A thing has none
    /// that flies or hangs, stands on another one or reaches below the floor (<see cref="OnGround"/>); is a missile, or
    /// drawn see-through or not at all (<see cref="Has"/>); whose picture has a shadow drawn into it, lies flat or is
    /// a heap (<see cref="PictureFoot.Stands"/>); and no figure in a game that draws a shadow under its figures itself (M).
    /// </summary>
    [NotOriginal(NotOriginalKind.Addition, "the owner, 24.12.2026: a soft dark spot under every thing and figure, so that they sit firmly on the ground, in all three games, with and without HD pictures; the original has none")]
    public static class GroundShadow
    {
        /// <summary>How much darker the ground is along the edge of a foot (1: black), and the cells over which that fades to the front and the sides.</summary>
        public const double Strength = 0.45, Seam = 0.1;
        /// <summary>The cells in front of the eye beyond which there is no shadow, the cells over which they fade before that, and how many there are at most, the nearest.</summary>
        public const double Reach = 12, Fade = 4;
        public const int Most = 64;

        // How far the lowest drawn row is from the floor at most, in storeys.
        const double Off = 0.075;

        /// <summary>
        /// How far above the floor a picture ends, in storeys, whose canvas is <paramref name="raise"/> rows above its place
        /// (<see cref="SpritePicture.Raise"/>) and whose lowest drawn row ends after <paramref name="rows"/>, on walls of <paramref name="wallTexels"/> rows.
        /// </summary>
        public static double Above(SpriteLayout sprites, int wallTexels, int raise, int rows) =>
            (sprites.FootTexels + (sprites.CanvasHeight + raise - rows) * sprites.PixelTexels) / wallTexels;

        /// <summary>Whether a picture that ends so far <paramref name="above"/> the floor stands on it.</summary>
        public static bool OnGround(double above) => Math.Abs(above) <= Off;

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
        /// </summary>
        public static ShadowSpot Under(double side, double ahead, in PictureFoot foot, double column, double towards, double above, double eye)
        {
            double farther = eye > 2 * Off ? eye / (eye - Math.Clamp(above, -Off, Off)) : 1, half = foot.Width / 2 * column * farther, seam = Math.Min(half, Seam);
            return new ShadowSpot((side + foot.Middle * column) * farther, (ahead - towards) * farther, half - seam / 2, seam);
        }
    }
}
