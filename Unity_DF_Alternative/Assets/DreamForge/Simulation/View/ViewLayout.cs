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
    }
}
