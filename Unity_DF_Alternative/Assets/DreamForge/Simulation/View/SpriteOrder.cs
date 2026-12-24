// SPDX-License-Identifier: GPL-3.0-only
// The order of the sprites in the view for a presentation that draws them as cards by their depth: the original has no
// depth per pixel, it draws its list by size and, at the same size, in the list's order (DrawList.Rank).
using System;
using System.Collections.Generic;
using DreamForge.Core;

namespace DreamForge.Simulation
{
    /// <summary>
    /// How much nearer each thing's cards have to stand so that the nearer card is always the one the original draws later.
    /// <see cref="Clear"/>, <see cref="Add"/> every thing as the camera sees it, <see cref="Sort"/>, then <see cref="NearerOf"/>.
    /// </summary>
    public sealed class SpriteOrder
    {
        /// <summary>Cells between two things in each other's way: room for a figure's layers (Presentation's FigureCards.LayerStep).</summary>
        public const double Step = 0.003;
        /// <summary>Things further apart across the view than this many cells are not in each other's way.</summary>
        const double Widest = 2;
        /// <summary>Things this many cells apart in depth keep their order whatever the steps between them add up to.</summary>
        const double Apart = 0.25;

        struct Thing
        {
            public SpriteKind Kind;
            public int Index, Size;
            public double Depth, Across, Nearer;
        }

        readonly List<Thing> things = new List<Thing>();
        readonly Dictionary<(SpriteKind, int), int> places = new Dictionary<(SpriteKind, int), int>();

        public void Clear()
        {
            things.Clear();
            places.Clear();
        }

        /// <summary>
        /// The size the original gives a thing <paramref name="depth"/> cells from the eye along the view
        /// (<see cref="ViewCamera.Project"/>): several depths share one, the more of them the further away. 0: too near or behind.
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/view/vmath.c", "view_project_point")]
        public static int Size(double depth, int wallScale)
        {
            int d = (int)Math.Max(-1, Math.Min(depth * 65536 - 0x2000, int.MaxValue));
            return d < 0x5800 ? 0 : (ushort)(wallScale / (d >> 8));
        }

        /// <summary>
        /// Adds thing <paramref name="index"/> of <paramref name="kind"/>, <paramref name="depth"/> cells from the eye along
        /// the view and <paramref name="across"/> cells beside its middle; once for all its cards. Its size is the one in
        /// <paramref name="list"/>, the original's own arithmetic, unless the camera sees it from elsewhere.
        /// </summary>
        public void Add(SpriteKind kind, int index, double depth, double across, int wallScale, DrawList list)
        {
            if (places.ContainsKey((kind, index))) return;
            int size = Size(depth, wallScale);
            if (size == 0) return;
            int j = list != null ? list.Find(kind, index) : -1;
            if (j >= 0 && Math.Abs(list[j].Distance - size) <= 1) size = list[j].Distance;
            places[(kind, index)] = -1;
            things.Add(new Thing { Kind = kind, Index = index, Size = size, Depth = depth, Across = across });
        }

        /// <summary>
        /// Puts the things in the original's order, the smallest first and at the same size figures, fixtures, floor items and
        /// missiles, each by number, and sets each that is not nearer than one before it as much nearer as it takes.
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/view/sprites.c", "view_draw_sprites")]
        [PortedFrom("menzo-code2", "0x0004b000")]
        [PortedFrom("prophet-code2", "0x00057a00")]
        [NotOriginal(NotOriginalKind.Addition, "the original draws the sprites over each other; here they are cards whose depth decides")]
        public void Sort()
        {
            things.Sort(Drawn);
            for (int k = 0; k < things.Count; k++)
            {
                var t = things[k];
                double at = t.Depth;
                for (int j = k - 1; j >= 0; j--)
                {
                    var before = things[j];
                    if (before.Size < t.Size && before.Depth > t.Depth + Apart) break;
                    if (Math.Abs(before.Across - t.Across) < Widest) at = Math.Min(at, before.Depth - before.Nearer - Step);
                }
                t.Nearer = t.Depth - at;
                things[k] = t;
                places[(t.Kind, t.Index)] = k;
            }
        }

        static readonly Comparison<Thing> Drawn = (a, b) =>
            a.Size != b.Size ? a.Size.CompareTo(b.Size) : a.Kind != b.Kind ? ((int)a.Kind).CompareTo((int)b.Kind) : a.Index.CompareTo(b.Index);

        /// <summary>How many cells nearer the camera the cards of a thing stand than the thing; 0 for one not in the way of another.</summary>
        public double NearerOf(SpriteKind kind, int index) => places.TryGetValue((kind, index), out int k) && k >= 0 ? things[k].Nearer : 0;
    }
}
