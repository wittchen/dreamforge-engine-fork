// SPDX-License-Identifier: GPL-3.0-only
// Stone Prophet: the view, the light and the sky. The addresses are the original program's (prophet-code2).
using System.Collections.Generic;
using System.Linq;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public static class ProphetView
    {
        /// <summary>The colour tables of a frame (<see cref="GameState.ShadeZone"/>): the desert's edge and a cell of foul air have their own.</summary>
        internal const int PlainZone = 0, EdgeZone = 1, HazardZone = 2;

        /// <summary>The view's numbers; the light and the sky by the hour are Menzoberranzan's.</summary>
        [PortedFrom("prophet-code2", "0x000558a0, 0x00055c44, 0x0005534c, 0x00034304, 0x000547e4, 0x00030e40")]
        public static readonly ViewLayout Layout = new ViewLayout
        {
            ProjectionFromSintab = true, AngleTablesOnly = true, OriginalBackdrop = true, ShadeWalls = true,
            TextureBaseInitEntry = 11,
            LightLevelScale = MenzoView.Layout.LightLevelScale, HourDarkness = MenzoView.Layout.HourDarkness,
            HourSunRow = MenzoView.Layout.HourSunRow, HourSunAngle = MenzoView.Layout.HourSunAngle,
            SunPicture = 8, NightFrom = 20, NightUntil = 4, OneRowOfSkyTiles = true, SkyObjectsLower = 1,
            SkyPictures = "RES8", SkyFlashFirst = FlashFirst, SkyFlashLast = FlashFirst + FlashPictures - 1,
            AmbientByLevel = Enumerable.Range(0, 64).Select(level => level == 0x28 ? 2 : 10).ToArray(),
            FogLevels = Enumerable.Range(0, 64).Select(level => level <= 0x24 && level != 0xc).ToArray(),
            RayCells = 16, IllusionsHalfSeen = true,
            ShadeTables = "TABLES", PlainSkyZone = EdgeZone, SwapsInEverySet = 38,
        };

        /// <summary>The view's part of a frame, before the walls are cast: the colours, the light by the way a wall faces, and the walls that change their picture.</summary>
        public static void Update(GameState g)
        {
            var hooks = g.Story as ProphetHooks;
            g.ShadeZone = hooks == null ? PlainZone : hooks.OnEdge ? EdgeZone : hooks.OnHazard ? HazardZone : PlainZone;
            g.DrawTables.LightByDistance = true;
            g.DrawTables.NoLights = g.ShadeZone != PlainZone;
            if (g.Numbers.WallSetPalette >= 0) g.PaletteSet = Colours(g) + g.Numbers.WallSetPalette;
            if (hooks != null) Lightning(g, hooks);
            MenzoView.LightFaces(g);
            AnimateWalls(g);
        }

        const int FlashFirst = 0x1b, FlashPictures = 4;

        /// <summary>
        /// Lightning on a dark night: every 15 to 20 seconds one stands somewhere before the party for four drawn frames,
        /// each its own picture, with the thunder at the third.
        /// </summary>
        [PortedFrom("prophet-code2", "0x0005534c")]
        static void Lightning(GameState g, ProphetHooks hooks)
        {
            const int first = FlashFirst, pictures = FlashPictures, thunder = 0x5c, wide = 0x1d;
            g.Flash = default;
            if (g.Ambient != 10 || g.Here == null || g.Here.Data.Header.Sky == ViewLayout.NoSky || g.ShadeZone == EdgeZone) return;
            if (hooks.FlashFrames == 0)
            {
                if (g.Clock.GameClock <= hooks.NextFlash) return;
                var random = new OriginalRandom((uint)g.Clock.GameClock);
                hooks.FlashPicture = random.Next() >> 13;
                hooks.FlashAngle = g.Facing + 35 - (random.Next() * 70 >> 15);
                hooks.FlashFrames = pictures;
                hooks.NextFlash = g.Clock.GameClock + 270 + 18 * (random.Next() * 6 >> 15);
            }
            else hooks.FlashPicture = (hooks.FlashPicture + 1) % pictures;
            hooks.FlashFrames--;
            if (hooks.FlashFrames == 1) SoundQueue.Queue(g, g.WorldSoundBase + thunder, SoundQueue.FullVolume, 0, 0);
            int picture = first + hooks.FlashPicture;
            g.Flash = new SkyFlash { Entry = picture, Angle = hooks.FlashAngle, Width = picture == wide ? 0x60 : 0x40 };
        }

        /// <summary>The wall set whose colours a frame has: that of the region the party stands in.</summary>
        [PortedFrom("prophet-code2", "0x00053cb4, 0x0005394c")]
        [OriginalBug("DF-E349", "in the desert the whole picture took walls and colours from the region of its leftmost wall, so walls and colours changed while turning",
                     "every wall is its own region's, the colours are those of the party's (owner, 22 December 2026)", "0x00053cb4")]
        static int Colours(GameState g) => g.Here.Data.HeaderAt(g.PartyX >> 16, g.PartyY >> 16).WallSet;

        /// <summary>The walls that change their picture, one step a drawn frame, in fours: two in every wall set, four more in two sets.</summary>
        [PortedFrom("prophet-code2", "0x0003b0fc")]
        internal static void AnimateWalls(GameState g)
        {
            const int firstOfAll = 30, lastOfAll = 37, firstOfTwo = 100, lastOfTwo = 115;
            if (g.Rays.Level != g.Level) g.WallSwaps = null;
            for (int n = firstOfAll; n <= lastOfAll; n++) Step(g, n, firstOfAll);
            int set = Colours(g);
            for (int n = firstOfTwo; n <= lastOfTwo; n++)
                if (set == 6 || set == 10) Step(g, n, firstOfTwo);
                else g.WallSwaps.Remove(n);     // the other sets have their own pictures there
        }

        static void Step(GameState g, int built, int first)
        {
            var swaps = g.WallSwaps ??= new Dictionary<int, int>();
            int shown = swaps.TryGetValue(built, out int at) ? at : built;
            swaps[built] = (shown - first) % 4 == 3 ? shown - 3 : shown + 1;
        }
    }
}
