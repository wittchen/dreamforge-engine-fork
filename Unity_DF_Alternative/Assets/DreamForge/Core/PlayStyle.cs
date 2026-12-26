// SPDX-License-Identifier: GPL-3.0-only
namespace DreamForge.Core
{
    /// <summary>
    /// How the games play and look (docs/architecture.md, "Switches"): settings.json, presentation.style, for the start and
    /// O for the running game. It changes handling and looks only; the bugs of the original that are fixed stay fixed, but for seven (DF-E739 to DF-E745), of which players report five in GOG's forums.
    /// </summary>
    public enum PlayStyle
    {
        /// <summary>
        /// The fork's: an even walking pace and walking at a slant, slower fights, the hand for things to use, floor and
        /// ceiling by the walls' camera, things set down on the floor with soft shadows, HD pictures, one menu for all games that Escape opens (Escape also leaves the original's screens),
        /// and mouse look and in-between frames as the player set them.
        /// </summary>
        [NotOriginal(NotOriginalKind.Addition, "the owner, 25.12.2026: the modern handling and look are what a player starts with")]
        Modern,
        /// <summary>As the original in all of that, with its own pictures and its own menu, Escape doing nothing in it, and without mouse look and in-between frames.</summary>
        Original,
    }
}
