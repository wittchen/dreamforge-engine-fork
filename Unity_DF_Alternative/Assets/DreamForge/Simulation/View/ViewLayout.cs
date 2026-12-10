// SPDX-License-Identifier: GPL-3.0-only
// What a game's profile says about its 3D view (docs/architecture.md, "Games").
namespace DreamForge.Simulation
{
    /// <summary>
    /// How a game draws its 3D view. A game without one (null in its profile) keeps the engine's view of M: an observed
    /// angle of about 82 degrees across and down, the eye at 0.6 of a wall on the party.
    /// </summary>
    public sealed class ViewLayout
    {
        /// <summary>
        /// True: the projection, eye height and eye distance come from the game's SINTAB (<see cref="ViewProjection"/>);
        /// the file has S's layout (docs/formats/sintab.md).
        /// </summary>
        public bool ProjectionFromSintab;
    }
}
