// SPDX-License-Identifier: GPL-3.0-only
// What the presentation draws, held where the original draws its scene (view_render_scene in world_step_and_render):
// level, position, facing, light, and a version per kind of change so the presentation rebuilds walls, doors or figures
// only when the original would have drawn the change (docs/architecture.md, "Simulation and Presentation"). The
// presentation reads the level's records from the game state at those times and never writes.
namespace DreamForge.Simulation
{
    public sealed class SceneFrame
    {
        /// <summary>Counts the captures; the presentation takes a frame when it changes.</summary>
        public int Version;
        public int Level, PartyX, PartyY, Facing;
        /// <summary>The hour (time of day's integer part), ambient light, light boost, the party's light and the palette set of the level.
        /// The shading is built from the ambient light and the boost plus the party's light (shade_build_table), and from the darkness the party brings.</summary>
        public int Hour, Ambient, LightBoost, PartyLight, PartyDarkness, PaletteSet;
        /// <summary>P: the colour tables the frame is drawn with (<see cref="GameState.ShadeZone"/>), and whether the fog's shades are (<see cref="RowShade.Fog"/>).</summary>
        public int ShadeZone;
        public bool Fog;
        /// <summary>P: the lightning in the sky (<see cref="GameState.Flash"/>).</summary>
        public SkyFlash Flash;
        /// <summary>Raised when walls (types, switch positions), doors or figures changed. The doors' phases are read at every
        /// capture, so DoorsVersion stays 0; the wall textures that change every frame are <see cref="WallTextures"/> and raise nothing.</summary>
        public int WallsVersion, DoorsVersion, FiguresVersion;
        /// <summary>The picture over the view (g_view_overlay_mode, the mirror flight) and the pointer's picture; -1 for none.</summary>
        public int ViewOverlay = -1, Pointer = -1;
        /// <summary>How many of its 256 rows the picture shown last has rolled out of the view at the top, black below it (P's fall through a pit); 0 when it stands. The next capture ends it.</summary>
        public int RolledUp;

        /// <summary>
        /// The shade class each wall cell the view's columns met is drawn with, where it is not 0: the map's class plus the
        /// light the frame's sources add (view_add_light_source, <see cref="DrawList.AddLight"/>), by map cell (row * width
        /// + column). In M only the sources' light, shade steps taken off as <see cref="FaceLight"/>'s are. Taken anew at each capture; empty when the world step changed the level after the frame's cast, whose
        /// cells are the old level's.
        /// </summary>
        public readonly System.Collections.Generic.Dictionary<int, int> WallClasses = new System.Collections.Generic.Dictionary<int, int>();

        /// <summary>The level's four wall texture tables as this frame draws them (level_animate_wall_textures); null on a level without them.</summary>
        public short[][] WallTextures;

        /// <summary>The shade steps taken off a wall by the way it faces (M, never below shade 0): the faces towards x - 1, y + 1, x + 1 and y - 1; all 0 in S.</summary>
        public readonly int[] FaceLight = new int[4];
        /// <summary>
        /// Wall textures drawn as another one in this frame (M's animated walls), both counted from the wall set's first as
        /// the level's wall types count them (RES4 entry = <see cref="DreamForge.Formats.LevelTextures.WallSetStart"/> + number); null for none.
        /// </summary>
        public System.Collections.Generic.Dictionary<int, int> WallSwaps;

        /// <summary>Holds the state's view as the original draws it now.</summary>
        public void Capture(GameState g)
        {
            Level = g.Level;
            PartyX = g.PartyX;
            PartyY = g.PartyY;
            Facing = g.Facing;
            Hour = g.Clock.TimeOfDay >> 16;
            Ambient = g.Ambient;
            LightBoost = g.LightBoost;
            ShadeZone = g.ShadeZone;
            Flash = g.Flash;
            var fog = g.ViewLayout?.FogLevels;
            Fog = ShadeZone != 0 || fog != null && Level >= 0 && Level < fog.Length && fog[Level];
            PartyLight = ShadeZone != 0 ? 0 : SkyClock.PartyLight(g);
            PartyDarkness = SkyClock.PartyDarkness(g);
            PaletteSet = g.PaletteSet;
            WallsVersion = g.WallsChanged;
            FiguresVersion = g.FiguresChanged;
            ViewOverlay = g.ViewOverlay;
            RolledUp = 0;
            WallClasses.Clear();
            if (g.Rays.Level == g.Level)
                foreach (var c in g.Rays.Columns)
                    if (c.Height != 0 && c.Shade != 0) WallClasses[c.Cell] = c.Shade;
            var tables = g.Here?.Data.Header.TextureTables;
            WallTextures = tables != null && tables.Length >= 4 ? WallTextureFrames.Copy(tables) : null;
            System.Array.Copy(g.FaceLight, FaceLight, FaceLight.Length);
            WallSwaps = g.WallSwaps == null ? null : new System.Collections.Generic.Dictionary<int, int>(g.WallSwaps);
            ViewPicture.Show(g, g.ViewOverlay);   // drawn over the scene as the original draws it after the render
            Version++;
        }
    }
}
