// SPDX-License-Identifier: GPL-3.0-only
// The Steam apps whose folders hold the games, for the first-time setup (docs/first-time-setup.md, "Steam").
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    /// <summary>
    /// Steam sells each game as a DLC (<see cref="GameProfile.SteamAppId"/>) of a collection, and the collection's app
    /// folder holds the games' files: "Dungeons &amp; Dragons: Ravenloft Series" (1904560: Strahd's Possession and Stone
    /// Prophet) and "Forgotten Realms: The Archives - Collection Three" (1904530: Menzoberranzan); ids from the apps'
    /// manifests (tools/steam-holen.sh).
    /// </summary>
    public static class SteamCollections
    {
        [NotOriginal(NotOriginalKind.Addition, "the Steam collections that hold the games; the original knows no Steam")]
        public static readonly IReadOnlyList<uint> AppIds = new uint[] { 1904560, 1904530 };

        /// <summary>The collections' names in Steam's store, in the order of <see cref="AppIds"/>: what a player installs to get the games.</summary>
        public static readonly IReadOnlyList<string> Names = new[] { "Dungeons & Dragons: Ravenloft Series", "Forgotten Realms: The Archives - Collection Three" };

        /// <summary>
        /// Where <paramref name="profile"/>'s game is on this computer's Steam (<see cref="GameSetup.FindOnSteam"/>); null for a
        /// game Steam doesn't sell. Pass <paramref name="libraries"/> (<see cref="SteamLibraries.Libraries"/> of
        /// <see cref="SteamLibraries.Candidates()"/>) when looking for several games, so the disks are searched once. Off the main thread.
        /// </summary>
        public static GameSource Find(GameProfile profile, IReadOnlyList<string> libraries = null) =>
            profile?.SteamAppId == null ? null : GameSetup.FindOnSteam(profile.Key, profile.SteamAppId.Value, AppIds, libraries, profile.Edition);
    }
}
