// SPDX-License-Identifier: GPL-3.0-only
// Menzoberranzan: the ride that takes the party through one level when it touches the boat there.
using DreamForge.Core;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public sealed class MenzoBoat
    {
        /// <summary>The fixture the party rides on.</summary>
        public const int Fixture = 0xd4;
        /// <summary>The first place of the ride (16.16) and the cell the party stands in after it.</summary>
        const int StartCol = 0xae000, StartRow = 0x52000, EndCol = 4, EndRow = 112;
        /// <summary>The ride goes on by a quarter of a cell a frame.</summary>
        const int Quarter = 0x4000;

        // The ride always goes down the rows; each stretch is so many frames with the column's sense (-1, 0, 1).
        static readonly (int Frames, int Side)[] Stretches =
        {
            (72, 0), (13, -1), (76, 0), (8, -1), (48, 0), (4, -1), (73, 0), (8, 1), (27, 0), (4, -1), (21, 0), (8, 1), (47, 0), (12, -1), (6, 0),
        };

        /// <summary>The frame of the ride, -1 without one.</summary>
        int frame = -1;

        public bool Rides => frame >= 0;

        /// <summary>The frame the ride is at (a save keeps it).</summary>
        public int At => frame;

        public void Start() => frame = 0;

        /// <summary>The ride of a loaded save goes on at frame <paramref name="at"/>; -1: none.</summary>
        public void Restore(int at) => frame = at;

        /// <summary>
        /// One frame of the ride: the party is put on the next place; the frame after the last one ends the ride, the party
        /// in the cell the way ends in. No wall, figure or trigger counts on the way.
        /// </summary>
        [PortedFrom("menzo-code2", "0x00042f80")]
        public void Step(GameState g)
        {
            if (!Rides) return;
            if (PlaceAt(frame, out int col, out int row))
            {
                g.PartyX = col;
                g.PartyY = row;
                frame++;
                return;
            }
            g.PartyX = EndCol << 16 | g.PartyX & 0xFFFF;
            g.PartyY = EndRow << 16 | g.PartyY & 0xFFFF;
            frame = -1;
        }

        /// <summary>The place of frame <paramref name="at"/> of the ride; false after its end.</summary>
        [PortedFrom("menzo-code2", "0x00042f80")]
        [OriginalBug("DF-E212", "three entries of the path's table lie off the way (one three quarters of a cell ahead, two a quarter behind), so the ride jerked there",
                     "the ride is even; the frames before and after stand where the table has them", "0x00077048")]
        public static bool PlaceAt(int at, out int col, out int row)
        {
            col = StartCol;
            row = StartRow + at * Quarter;
            foreach (var (frames, side) in Stretches)
            {
                int n = at < frames ? at : frames;
                col += side * n * Quarter;
                at -= n;
                if (at == 0) return true;
            }
            return false;
        }
    }
}
