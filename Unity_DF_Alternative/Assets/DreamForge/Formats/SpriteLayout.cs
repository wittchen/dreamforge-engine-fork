// SPDX-License-Identifier: GPL-3.0-only
// How a game draws its sprites (NPCs, objects, items): canvas, scale, placement, view choice. A descriptor from the
// game's profile (docs/architecture.md, "Formats"); the defaults are the engine's drawing of M before any game set one.
using System;

namespace DreamForge.Formats
{
    /// <summary>How the view (picture) of a multi-view sprite is chosen from the angle it is seen at.</summary>
    public enum SpriteViewRule
    {
        /// <summary>Views evenly spaced around the circle, the angle rounded to the nearest; 16 views use 8 pictures.</summary>
        EvenlyRounded,
        /// <summary>
        /// The original's choice per number of views (view_pick_sprite_frame): 8 rounded to 45 degrees, 4 not rounded,
        /// 2 the even or odd eighth, 16 in 22.5-degree steps on 8 pictures; pieces 2-31 of an object group share the
        /// view of their group's first piece. Items get their views too.
        /// </summary>
        Original,
    }

    public sealed class SpriteLayout
    {
        /// <summary>Sentinel for <see cref="FootTexels"/>: each kind stands as the engine placed it for M.</summary>
        public const int PerKindFoot = int.MinValue;

        /// <summary>Rows of a sprite's canvas (the shape's rows count from its top).</summary>
        public int CanvasHeight = ColumnShape.CanvasHeight;
        /// <summary>Wall texels per sprite pixel, across and down.</summary>
        public float PixelTexels = 1f;
        /// <summary>
        /// Wall texels from the floor to the bottom edge of every sprite's canvas. <see cref="PerKindFoot"/>: items
        /// stand on row 127, objects follow their type's height offset, NPCs stand on the canvas' last row.
        /// </summary>
        public int FootTexels = PerKindFoot;
        /// <summary>Cells the card is moved towards the camera, along the camera's view (depth for size and hiding).</summary>
        public float TowardsCamera = 0f;
        public SpriteViewRule Views = SpriteViewRule.EvenlyRounded;
        /// <summary>True: an empty view (a placeholder shape) shows nothing. False: the nearest drawn view is shown.</summary>
        public bool EmptyViewShowsNothing = false;
        /// <summary>NPCs animate in place and objects step through their frames, one world step per main-loop frame.</summary>
        public bool Animate = false;
        /// <summary>Object types drawn in two layers: the picture 8 on, lifted (two-layer types; first, last; none when first > last).</summary>
        public int TwoLayerFirst = 0, TwoLayerLast = -1;
        /// <summary>NPC types left undrawn (drawn by code not ported yet).</summary>
        public int[] NpcTypesNotDrawn = Array.Empty<int>();
        /// <summary>An object type that keeps its frame when objects animate (a trigger sets it; -1: none).</summary>
        public int StillObjectType = -1;
        /// <summary>An item type that lies on the floor as another type (-1: none).</summary>
        public int FloorItemReplaced = -1, FloorItemReplacement = -1;

        public bool IsTwoLayer(int objectType) => objectType >= TwoLayerFirst && objectType <= TwoLayerLast;
        public bool PerKindPlacement => FootTexels == PerKindFoot;
    }
}
