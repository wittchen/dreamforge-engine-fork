// SPDX-License-Identifier: GPL-3.0-only
// How a game draws its sprites (NPCs, objects, items): canvas, scale, placement, view choice. A descriptor from the
// game's profile (docs/architecture.md, "Formats"); every game's profile sets its own.
using System;

namespace DreamForge.Formats
{
    public sealed class SpriteLayout
    {
        /// <summary>Rows of a sprite's canvas (the shape's rows count from its top).</summary>
        public int CanvasHeight = ColumnShape.CanvasHeight;
        /// <summary>Wall texels per sprite pixel, across and down.</summary>
        public float PixelTexels = 1f;
        /// <summary>
        /// Wall texels from the floor to the bottom edge of every sprite's canvas.
        /// </summary>
        public int FootTexels = 0;
        /// <summary>Cells the card is moved towards the camera, along the camera's view (depth for size and hiding).</summary>
        public float TowardsCamera = 0f;
        /// <summary>True: an empty view (a placeholder shape) shows nothing. False: the nearest drawn view is shown.</summary>
        public bool EmptyViewShowsNothing = false;
        /// <summary>Objects have a picture per frame of their type; the simulation's world step counts the frame.</summary>
        public bool Animate = false;
        /// <summary>Object types drawn in two layers: the picture 8 on, lifted (two-layer types; first, last; none when first > last).</summary>
        public int TwoLayerFirst = 0, TwoLayerLast = -1;
        /// <summary>An item type that lies on the floor as another type (-1: none).</summary>
        public int FloorItemReplaced = -1, FloorItemReplacement = -1;

        public bool IsTwoLayer(int objectType) => objectType >= TwoLayerFirst && objectType <= TwoLayerLast;
    }
}
