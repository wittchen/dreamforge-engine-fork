// SPDX-License-Identifier: GPL-3.0-only
// The state of one visited level: its records as read (Formats.Level with the cell records, whose bytes hold door
// phases and switch positions), the per-column lists of the rules, the doors' motion, and the life records of
// fixtures and floor items. Kept in memory while the game runs (docs/architecture.md, "Simulation").
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Formats;

namespace DreamForge.Simulation
{
    /// <summary>
    /// One record of the original's fixture, floor item and missile tables (struct placed_object, revenloft-re
    /// include/records.h, 0x16 bytes): position 16.16, direction, cell, type, timer, count and the state word.
    /// </summary>
    public sealed class PlacedObject
    {
        public const int Size = 0x16;

        public int Row, Col, Direction, Cell, Type, Timer, Count, StateBits;

        [PortedFrom("revenloft-re", "include/records.h", "struct placed_object")]
        public static PlacedObject Parse(byte[] b, int o) => new PlacedObject
        {
            Row = System.BitConverter.ToInt32(b, o),
            Col = System.BitConverter.ToInt32(b, o + 4),
            Direction = System.BitConverter.ToInt32(b, o + 8),
            Cell = System.BitConverter.ToUInt16(b, o + 0xC),
            Type = System.BitConverter.ToUInt16(b, o + 0xE),
            Timer = System.BitConverter.ToInt16(b, o + 0x10),
            Count = System.BitConverter.ToInt16(b, o + 0x12),
            StateBits = System.BitConverter.ToUInt16(b, o + 0x14),
        };
    }

    public sealed class LevelState
    {
        public int Number { get; }
        /// <summary>The level as read, with its cell records (they hold the doors' phases and the switches' positions).</summary>
        public Level Data { get; }
        /// <summary>The rules' per-column lists of the records.</summary>
        public CellObjects Objects { get; }
        /// <summary>The doors and their motion.</summary>
        public LevelDoors Doors { get; }
        /// <summary>Fixtures and floor items as life records; level_enter (package 4.4) fills them.</summary>
        public readonly List<PlacedObject> Fixtures = new List<PlacedObject>();
        public readonly List<PlacedObject> FloorItems = new List<PlacedObject>();

        public LevelState(int number, Level data)
        {
            Number = number;
            Data = data;
            Objects = new CellObjects(data);
            Doors = new LevelDoors(Objects);
        }

        /// <summary>Whether cell (<paramref name="x"/>, <paramref name="y"/>) is in sight this frame (the ray caster's mark).</summary>
        [NotOriginal(NotOriginalKind.Placeholder, "the original's sight marks come with the port of its ray caster: no cell is in sight yet")]
        public bool InSight(int x, int y) => false;
    }
}
