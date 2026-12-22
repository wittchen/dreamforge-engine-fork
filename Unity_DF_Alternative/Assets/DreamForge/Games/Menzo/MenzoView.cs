// SPDX-License-Identifier: GPL-3.0-only
// Menzoberranzan: the view, the light and the sky.
using System.Collections.Generic;
using System.Linq;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public static class MenzoView
    {
        /// <summary>The view's numbers: the light and the sky by the hour (needs the sky sets of INIT read too), and the light of the levels without a sky.</summary>
        [PortedFrom("menzo-code2", "0x000787dc, 0x0007880c, 0x00078822, 0x00078852, 0x00047ea4, 0x00047754, 0x0002d6ec")]
        public static readonly ViewLayout Layout = new ViewLayout
        {
            ProjectionFromSintab = true, AngleTablesOnly = true, OriginalBackdrop = true, ShadeWalls = true,
            TextureBaseInitEntry = 11,
            LightLevelScale = new[] { 9, 9, 8, 7, 7, 6, 6, 6, 5, 5, 5 },
            HourDarkness = new[] { 10, 10, 9, 7, 5, 3, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1, 3, 5, 7, 9, 10 },
            HourSunRow = new[] { -70, -22, 25, 73, 120, 73, 25, -22, -70, -70, -70, -70, -70, -70, -70, -70, -22, 25, 73, 120, 73, 25, -22, -70 },
            HourSunAngle = new[] { 45, 225, 225, 225, 225, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 180, 180, 180, 180, 180, 45, 45, 45, 45 },
            SunPicture = 8, NightFrom = 20, NightUntil = 4, OneRowOfSkyTiles = true,
            SkyPictures = "RES8",
            AmbientByLevel = Enumerable.Range(0, 64).Select(level => level == 1 || level == 2 || level == 5 ? 2 : 10).ToArray(),
            AnimatedFloorFirst = 0x1a, AnimatedFloorLast = 0x1d,
        };

        /// <summary>
        /// The view's part of a frame, before the walls are cast: the light by the way a wall faces, and the walls that
        /// change their picture.
        /// </summary>
        public static void Update(GameState g)
        {
            LightFaces(g);
            AnimateWalls(g);
        }

        /// <summary>
        /// The light on the four faces of a wall by the hour (<see cref="SceneFrame.FaceLight"/>): none without a sky and in
        /// the dark of night; before the afternoon's first hour the sun lights the faces towards y + 1 with the hour's
        /// darkness and those towards y - 1 with a fifth of it, after it the other way round, the others with half; in that
        /// hour all fully.
        /// </summary>
        [PortedFrom("menzo-code2", "0x00047ea4")]
        public static void LightFaces(GameState g)
        {
            const int full = 8, turn = 14;
            int hour = RowShade.HourOf(g.Clock.TimeOfDay), dark = Layout.HourDarkness[hour];
            var f = g.FaceLight;                    // towards x - 1, y + 1, x + 1, y - 1
            if (g.Here.Data.Header.Sky == ViewLayout.NoSky || dark == 10) dark = 0;
            else if (hour == turn)
            {
                f[0] = f[1] = f[2] = f[3] = full;
                return;
            }
            f[0] = f[2] = dark / 2;
            f[hour < turn ? 1 : 3] = System.Math.Min(dark, full);
            f[hour < turn ? 3 : 1] = dark / 5;
        }

        /// <summary>The wall set whose flames run through four pictures of each five; the one with two pictures in turn; the one with the gate.</summary>
        const int FlameSet = 0, PairSet = 6, GateSet = 10;

        /// <summary>
        /// The walls that change their picture, one step a drawn frame (<see cref="SceneFrame.WallSwaps"/>); they start anew
        /// when the level changes, as the original's do with the level read again.
        /// </summary>
        [PortedFrom("menzo-code2", "0x00031828")]
        public static void AnimateWalls(GameState g)
        {
            if (g.Rays.Level != g.Level) g.WallSwaps = null;
            switch (g.Here.Data.Header.WallSet)
            {
                case FlameSet:
                    for (int n = 90; n < 119; n++)
                        if (n % 5 != 4) Step(g, n, shown => shown % 5 == 3 ? shown - 3 : shown + 1);
                    break;
                case PairSet:
                    foreach (int n in new[] { 0x32, 0x33 }) Step(g, n, shown => shown ^ 1);
                    foreach (int n in new[] { 0x37, 0x38 }) Step(g, n, shown => 0x6F - shown);
                    break;
                case GateSet:
                    if (g.TestQuestFlag(GateOpens) != 0 && g.Rays.Frames % 4 == 0) OpenGate(g);
                    break;
            }
        }

        static void Step(GameState g, int built, System.Func<int, int> next)
        {
            var swaps = g.WallSwaps ??= new Dictionary<int, int>();
            swaps[built] = next(swaps.TryGetValue(built, out int shown) ? shown : built);
        }

        /// <summary>The quest flag set while the gate opens; the wall types of its leaves and of the walls that take them in; the last picture of an open leaf.</summary>
        const int GateOpens = 63, GateLeaf = 0x18, GateWall = 0x19, LeafOpen = 0x2C;

        /// <summary>
        /// Shuts the gate's leaves and folds the walls beside it, and lets it open from the next frames on: what the story
        /// does in its level before the quest flag is on, since the level's own pictures of those walls are others
        /// (scene 0x1d, MenzoScenes).
        /// </summary>
        [PortedFrom("menzo-code2", "0x000264a8")]
        public static void StartGate(GameState g)
        {
            var lv = g.Here.Data;
            int cell = 0x2C * lv.Width + 0x18;
            lv.SetWordAt(cell, lv.WordAt(cell) & ~0x23F | 0x200 | GateWall);
            System.Array.Fill(lv.Header.WallTypes[GateLeaf].Faces, new WallFace { LowerLeft = 0x28, LowerRight = 0x2D, UpperLeft = 0x28, UpperRight = 0x2D });
            System.Array.Fill(lv.Header.WallTypes[GateWall].Faces, new WallFace { LowerLeft = LeafOpen, LowerRight = 0x31, UpperLeft = LeafOpen, UpperRight = 0x31 });
            g.SetQuestFlag(GateOpens);
            g.WallsChanged++;
        }

        /// <summary>
        /// One step of the opening gate: the leaves' upper pictures run to the open one, then the lower ones, those of the
        /// walls beside it the other way, lower ones first. Then the leaves' cells are open and the flag is off. The level's
        /// wall types change, as in the original, since two rows with the same picture go different ways.
        /// </summary>
        [PortedFrom("menzo-code2", "0x00031828")]
        static void OpenGate(GameState g)
        {
            var lv = g.Here.Data;
            WallFace[] leaf = lv.Header.WallTypes[GateLeaf].Faces, wall = lv.Header.WallTypes[GateWall].Faces;
            bool upper = leaf[0].UpperLeft != LeafOpen;
            for (int f = 0; f < leaf.Length; f++)
                if (upper)
                {
                    leaf[f].UpperLeft++;
                    leaf[f].UpperRight++;
                    wall[f].LowerLeft--;
                    wall[f].LowerRight--;
                }
                else
                {
                    leaf[f].LowerLeft++;
                    leaf[f].LowerRight++;
                    wall[f].UpperLeft--;
                    wall[f].UpperRight--;
                }
            if (leaf[0].LowerLeft == LeafOpen)
            {
                for (int y = 0; y < lv.Height; y++)
                    for (int x = 0; x < lv.Width; x++)
                        if (lv.At(x, y).WallType == GateLeaf) lv.SetWallType(x, y, 0);
                for (int f = 0; f < wall.Length; f++)
                    wall[f] = new WallFace { LowerLeft = 0x28, LowerRight = 0x2D, UpperLeft = 0x28, UpperRight = 0x2D };
                g.ClearQuestFlag(GateOpens);
            }
            g.WallsChanged++;
        }
    }
}
