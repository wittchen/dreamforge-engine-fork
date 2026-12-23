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

        // The boat's ends (from the play screen's pictures), each seen in its direction.
        static readonly (int Picture, int Direction)[] Ends = { (0x1e, 0), (0x1f, 180) };

        /// <summary>
        /// The end of the boat the party looks towards while it rides, over the view at its lower edge, moved with the
        /// party's facing: as many columns off the middle as the view takes for the angle.
        /// </summary>
        [PortedFrom("menzo-code2", "0x00031c4c, 0x00047624")]
        public void Draw(GameState g)
        {
            if (!Rides || g.Art == null || g.Art.HudBase < 0) return;
            foreach (var (picture, direction) in Ends)
            {
                var p = g.Art.Sprite(ViewPicture.HudGroup, g.Art.HudBase + picture, 0);
                if (p.IsEmpty || !ColumnOf(direction, g.Facing, p.Width, out int col)) continue;
                ViewPicture.ShowHud(g, picture, ViewPicture.Row + ViewPicture.Size - p.Height, col);
                return;
            }
        }

        /// <summary>The left column of a picture <paramref name="width"/> columns wide that stands in <paramref name="direction"/>; false when none of it is in the view.</summary>
        [PortedFrom("menzo-code2", "0x00047624")]
        public static bool ColumnOf(int direction, int facing, int width, out int col)
        {
            const int middle = 0xa0, degrees = 36;      // half the view's width stands for 36 degrees
            int off = direction - facing;
            off += off > 180 ? -360 : off < -180 ? 360 : 0;
            col = middle - (ViewPicture.Size / 2 * off + degrees / 2) / degrees - width / 2;
            return col < ViewPicture.Col + ViewPicture.Size && col + width >= ViewPicture.Col;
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
