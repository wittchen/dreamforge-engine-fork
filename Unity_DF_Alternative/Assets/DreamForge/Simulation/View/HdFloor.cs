// SPDX-License-Identifier: GPL-3.0-only
// HD pictures of the floor's and the ceiling's tile in the 3D window: where they may lie (docs/hd-textures.md). Their
// place on the window is the tile's own (FloorPlane).
using DreamForge.Core;
using DreamForge.Formats;

namespace DreamForge.Simulation
{
    /// <summary>Which of the two planes an HD picture may cover.</summary>
    [NotOriginal(NotOriginalKind.Addition, "HD pictures of floor and ceiling; the original draws its 64 x 64 tiles")]
    public static class HdFloor
    {
        /// <summary>Whether <see cref="ViewBackdrop.Draw(ViewBackdrop.Scene)"/> draws the floor's tile, not a colour.</summary>
        public static bool DrawsFloor(ViewBackdrop.Scene s) => s.FloorsOn && s.Floor != null;

        /// <summary>Whether <see cref="ViewBackdrop.Draw(ViewBackdrop.Scene)"/> draws the ceiling's tile: no sky, no colour in its place.</summary>
        public static bool DrawsCeiling(ViewBackdrop.Scene s) =>
            s.CeilingFill < 0 && s.Header.Sky == ViewLayout.NoSky && s.CeilingOn && s.Ceiling != null;
    }
}
