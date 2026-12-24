// SPDX-License-Identifier: GPL-3.0-only
// What a game's profile says about its 3D view (docs/architecture.md, "Games").
using System;

namespace DreamForge.Simulation
{
    /// <summary>
    /// How a game draws its 3D view. A game without one (null in its profile) keeps the engine's view of M: an observed
    /// angle of about 82 degrees across and down, the eye at 0.6 of a wall on the party, floor and ceiling as 3D faces.
    /// </summary>
    public sealed class ViewLayout
    {
        /// <summary>The level header's sky set for "no sky": the ceiling is drawn.</summary>
        public const int NoSky = 0xFF;

        /// <summary>
        /// True: the projection, eye height and eye distance come from the game's SINTAB (<see cref="ViewProjection"/>);
        /// the file has S's layout (docs/formats/sintab.md).
        /// </summary>
        public bool ProjectionFromSintab;
        /// <summary>SINTAB holds the angles only, the rest is worked out (<see cref="ViewTables.ParseAngles"/>, M).</summary>
        public bool AngleTablesOnly;
        /// <summary>
        /// True: floor and ceiling are drawn as the original draws them, per screen row into a picture behind the 3D
        /// view (<see cref="ViewBackdrop"/>); the 3D floor and ceiling faces only serve the map.
        /// </summary>
        public bool OriginalBackdrop;
        /// <summary>INIT entry holding the RES4 entry of texture 0: the level header's floor and ceiling textures count from it.</summary>
        public int TextureBaseInitEntry = -1;
        /// <summary>g_light_level_scale: divisor of the shade steps per light level 0..10.</summary>
        public int[] LightLevelScale = Array.Empty<int>();
        /// <summary>g_hour_darkness: the light level of each hour 0..23 on levels with a sky.</summary>
        public int[] HourDarkness = Array.Empty<int>();
        /// <summary>The light level and the scripted boost a level without a sky sets when it is entered, by level number.</summary>
        public int[] AmbientByLevel = Array.Empty<int>(), BoostByLevel = Array.Empty<int>();
        /// <summary>The ceiling byte (header 0x298) of a level with a sky that shows a flat sky colour instead of the sky set; -1 = none.</summary>
        public int SkyColourCeiling = -1;
        /// <summary>g_sky_fill_by_light: the sky colour per light level 0..10.</summary>
        public int[] SkyFillByLight = Array.Empty<int>();
        /// <summary>g_hour_sun_angle and g_hour_sun_row: compass angle and screen row (signed) of the sun or moon per hour 0..23.</summary>
        public int[] HourSunAngle = Array.Empty<int>(), HourSunRow = Array.Empty<int>();
        /// <summary>The sky object picture of the sun (SKY_PIC_SUN); the night pictures are 0 to 7.</summary>
        public int SunPicture = -1;
        /// <summary>
        /// True: a sky set has one row of cloud tiles for every light level, and its tile base counts for every object but
        /// the first, the sun or moon (M). False: darker rows of tiles at light levels 9 and 10, and the tile base counts
        /// for every object picture from 8 on (S).
        /// </summary>
        public bool OneRowOfSkyTiles;
        /// <summary>The resource file of the cloud tiles, sun, moon and mountains (S: "RES8"); null = no sky pictures.</summary>
        public string SkyPictures;
        /// <summary>The pictures of the lightning in the sky (<see cref="SkyFlash"/>; first, last); -1 none.</summary>
        public int SkyFlashFirst = -1, SkyFlashLast = -1;
        /// <summary>True: walls are darkened by their drawn size as the original does (<see cref="WallShade"/>).</summary>
        public bool ShadeWalls;
        /// <summary>The floor tiles that change with every scene drawn, one after the other (first, last; counted as the level header counts its floor); -1 none.</summary>
        public int AnimatedFloorFirst = -1, AnimatedFloorLast = -1;
        /// <summary>
        /// The night pictures stand in the sky from this hour on and until before the other; -1: whenever the hour's
        /// darkness is 10.
        /// </summary>
        public int NightFrom = -1, NightUntil = -1;
        /// <summary>The cells a column's ray crosses at most; what lies behind them is not drawn (P). 0: to the edge of the map.</summary>
        public int RayCells;
        /// <summary>A party that sees through illusions still sees their walls, half through (P); false: it doesn't see them at all.</summary>
        public bool IllusionsHalfSeen;
        /// <summary>By level number: everything a few cells away is as dark as it gets, whatever the hour (<see cref="RowShade.Fog"/>, P).</summary>
        public bool[] FogLevels = Array.Empty<bool>();
        /// <summary>The rows every sky object but the first stands lower than its record says.</summary>
        public int SkyObjectsLower;
        /// <summary>The file with the shade and mixing tables of every wall set (<see cref="ShadeTables"/>, P); null: a shade step takes one off the colour's number.</summary>
        public string ShadeTables;
        /// <summary>The colour tables (<see cref="GameState.ShadeZone"/>) with which ceiling and sky are one colour, the darkest step of colour 0; -1: none.</summary>
        public int PlainSkyZone = -1;
        /// <summary>Wall pictures below this number change in every region's wall set (<see cref="GameState.WallSwaps"/>), the others only in the party's.</summary>
        public int SwapsInEverySet;
        /// <summary>RES4 entries of wall textures the original draws with the nearest shade whatever their size; -1 = none.</summary>
        public int UnshadedWallFirst = -1, UnshadedWallLast = -1;
    }
}
