// SPDX-License-Identifier: GPL-3.0-only
// Stone Prophet's TABLES: by wall set the colours its shade steps draw, and what a see-through picture mixes to.
using System;
using System.IO;

namespace DreamForge.Formats
{
    /// <summary>
    /// A record for every wall set: four tables of nine shade steps by 256 colours (the plain one, the one of the desert's
    /// edge, the one of foul air and one nothing asks for), then the colour a see-through pixel gives over each colour (256 by 256).
    /// </summary>
    public sealed class ShadeTables
    {
        public const int Steps = 9, Zones = 4, ZoneSize = Steps * 256, RecordSize = Zones * ZoneSize + 0x10000;

        readonly byte[] data;

        public ShadeTables(byte[] file)
        {
            if (file == null) throw new ArgumentNullException(nameof(file));
            if (file.Length < RecordSize) throw new InvalidDataException($"shade tables: {file.Length} bytes, a record has {RecordSize}");
            data = file;
        }

        public static ShadeTables Open(string path) => new ShadeTables(File.ReadAllBytes(path));

        /// <summary>The wall sets the file has a record for.</summary>
        public int Count => data.Length / RecordSize;

        /// <summary>The colour of (step * 256 + colour) in table <paramref name="zone"/> of wall set <paramref name="set"/>.</summary>
        public byte[] Zone(int set, int zone)
        {
            if (set < 0 || set >= Count) throw new ArgumentOutOfRangeException(nameof(set));
            if (zone < 0 || zone >= Zones) throw new ArgumentOutOfRangeException(nameof(zone));
            var t = new byte[ZoneSize];
            Buffer.BlockCopy(data, set * RecordSize + zone * ZoneSize, t, 0, ZoneSize);
            return t;
        }
    }
}
