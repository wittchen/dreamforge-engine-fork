// SPDX-License-Identifier: GPL-3.0-only
using DreamForge.Core;

namespace DreamForge.Simulation
{
    /// <summary>A rule of the members' packs.</summary>
    public static class PartyItems
    {
        /// <summary>Whether pack slot <paramref name="slot"/> of member <paramref name="member"/> exists: one race's pack lacks the first four (<see cref="ItemTables.ShortPackRace"/>).</summary>
        [PortedFrom("menzo-code2", "0x00035e50, 0x00024624")]
        public static bool HasPackSlot(GameState g, int member, int slot) =>
            slot > 3 || g.Items.ShortPackRace == -1 || g.Party[member].Race != g.Items.ShortPackRace;
    }
}
