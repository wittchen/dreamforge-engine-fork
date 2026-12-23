// SPDX-License-Identifier: GPL-3.0-only
// The state of one visited level: its records as read (Formats.Level with the cell records, whose bytes hold door
// phases and switch positions), the per-column lists of the rules, the doors' motion, and the life records of
// fixtures and floor items. Kept in memory while the game runs (docs/architecture.md, "Simulation").
using System;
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
        /// <summary>How far above the floor it is, in the units of <see cref="GameState.PartyHeight"/>; only in a game with heights (M), and not in S's record.</summary>
        public int Raise;
        /// <summary>P: what figure sent a missile and with which attack (its type, the flags 8 bits higher), 0 none; in the record of a bite alone (ProphetRecords).</summary>
        public int Sender;
        /// <summary>The record as the save held it, in a game whose records hold more than the fields here (M); null: none.</summary>
        public byte[] Record;
        /// <summary>The items a holding fixture has inside (<see cref="WorldNumbers.HoldingFixtures"/>), -1 an empty place; else null.</summary>
        public int[] Holds;
        /// <summary>A figure's state in a game whose figures walk by M's rules (<see cref="FigureWalk"/>); else null.</summary>
        public FigureWalkState Walk;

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

        /// <summary>The record as stored at <paramref name="o"/> of <paramref name="b"/>, <see cref="Size"/> bytes (the state word whole, its bit fields from bit 0 up).</summary>
        [PortedFrom("revenloft-re", "src/res/record_fmt.c", "fmt_object_encode")]
        public void Write(byte[] b, int o)
        {
            Put(b, o, Row, 4);
            Put(b, o + 4, Col, 4);
            Put(b, o + 8, Direction, 4);
            Put(b, o + 0xC, Cell, 2);
            Put(b, o + 0xE, Type, 2);
            Put(b, o + 0x10, Timer, 2);
            Put(b, o + 0x12, Count, 2);
            Put(b, o + 0x14, StateBits, 2);
        }

        /// <summary>The records of <paramref name="list"/> one after the other, as a table is written.</summary>
        public static byte[] ToBytes(IReadOnlyList<PlacedObject> list)
        {
            var b = new byte[list.Count * Size];
            for (int i = 0; i < list.Count; i++) list[i].Write(b, i * Size);
            return b;
        }

        /// <summary>The records of a stored table, <see cref="Size"/> bytes each.</summary>
        public static List<PlacedObject> ListOf(byte[] b)
        {
            var list = new List<PlacedObject>(b.Length / Size);
            for (int o = 0; o + Size <= b.Length; o += Size) list.Add(Parse(b, o));
            return list;
        }

        static void Put(byte[] b, int at, int v, int bytes)
        {
            for (int i = 0; i < bytes; i++) b[at + i] = (byte)(v >> 8 * i);
        }

        /// <summary>A figure's flag word: the int at +8 (struct monster, MONSTER_FLAG_WORD).</summary>
        public int Flags { get => Direction; set => Direction = value; }

        /// <summary>A figure is not in the level now (bit 1 of byte +0x0b, MONSTER_ABSENT).</summary>
        public bool Absent
        {
            get => (Direction & AbsentBit) != 0;
            set => Direction = value ? Direction | AbsentBit : Direction & ~AbsentBit;
        }

        /// <summary>Bit 1 of byte +0x0b of the flag word (MONSTER_ABSENT_0B).</summary>
        public const int AbsentBit = 0x02000000;

        /// <summary>A figure is dead and lies there (M, bit 11 of the flag word; S takes a dead figure out as absent).</summary>
        public const int DeadBit = 0x800;
        public bool Dead
        {
            get => (Direction & DeadBit) != 0;
            set => Direction = value ? Direction | DeadBit : Direction & ~DeadBit;
        }

        // The other bits of a figure's flag word (revenloft-re include/records.h, struct monster; src/game/combat/combat.c,
        // combrule.c). Byte +8: glow, the party's attack roll always hits (0x08); the figure flees (0x10); slow, the party hits it
        // 4 more easily and it hits 4 less easily (0x80). Byte +0x0b: it wanders (ambient, bit 2), its behaviour (bits 4-5), it moves erratically (bit 6).
        public const int GlowBit = 0x08, FleesBit = 0x10, SlowBit = 0x80;
        public const int AmbientBit = 0x04000000, ErraticBit = 0x40000000;
        const int AiShift = 28;

        /// <summary>A figure's behaviour, bits 4-5 of byte +0x0b: 1 aggressive (a hostile figure that was hit); odd values are targets for the party.</summary>
        public int Ai
        {
            get => (Direction >> AiShift) & 3;
            set => Direction = (Direction & ~(3 << AiShift)) | (value & 3) << AiShift;
        }

        /// <summary>A figure's move is pending, bit 0 of the state word.</summary>
        public bool MovePending
        {
            get => (StateBits & 1) != 0;
            set => StateBits = value ? StateBits | 1 : StateBits & ~1;
        }

        /// <summary>A figure's hit points: the short at +0x12.</summary>
        public int Hp { get => Count; set => Count = value; }

        /// <summary>A picture the three bits of <see cref="Frame"/> cannot hold: P's egg has ten; 0: those bits.</summary>
        public int WideFrame;

        /// <summary>The picture frame, bits 6-8 of the state word at +0x14.</summary>
        public int Frame
        {
            get => WideFrame != 0 ? WideFrame : (StateBits >> 6) & 7;
            set
            {
                WideFrame = 0;
                StateBits = (StateBits & ~(7 << 6)) | (value & 7) << 6;
            }
        }

        /// <summary>A figure's action state, bits 1-2 of the state word: 0 stands, 1 attacks next, 2 recovers, 3 flees.</summary>
        public int State
        {
            get => (StateBits >> 1) & 3;
            set => StateBits = (StateBits & ~(3 << 1)) | (value & 3) << 1;
        }

        /// <summary>A floor item's picture direction (0 to 7), bits 3-5 of the state word.</summary>
        public int Face
        {
            get => (StateBits >> 3) & 7;
            set => StateBits = (StateBits & ~(7 << 3)) | (value & 7) << 3;
        }

        /// <summary>A floor item is in flight, bit 9 of the state word.</summary>
        public bool Flying
        {
            get => (StateBits & 1 << 9) != 0;
            set => StateBits = value ? StateBits | 1 << 9 : StateBits & ~(1 << 9);
        }

        /// <summary>A floor item's magic is known, bit 10 of the state word.</summary>
        public bool Identified
        {
            get => (StateBits & 1 << 10) != 0;
            set => StateBits = value ? StateBits | 1 << 10 : StateBits & ~(1 << 10);
        }

        /// <summary>A thrown item's thrower, bits 11-13 of the state word: a member 0 to 3; nobody (-1) is stored as 7.</summary>
        public int Owner
        {
            get => (StateBits >> 11) & 7;
            set => StateBits = (StateBits & ~(7 << 11)) | (value & 7) << 11;
        }

        /// <summary>A returning weapon still flies out (1) rather than back (0), bits 14-15 of the state word.</summary>
        public int Top
        {
            get => (StateBits >> 14) & 3;
            set => StateBits = (StateBits & ~(3 << 14)) | (value & 3) << 14;
        }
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
        /// <summary>Figures (monsters), fixtures and floor items as life records; level_enter fills them.</summary>
        public readonly List<PlacedObject> Monsters = new List<PlacedObject>();
        public readonly List<PlacedObject> Fixtures = new List<PlacedObject>();
        public readonly List<PlacedObject> FloorItems = new List<PlacedObject>();
        /// <summary>The fixture of each fixture group (S: ten, (type - 2) / 3), -1 none (g_view_group_fixture).</summary>
        [NotOriginal(NotOriginalKind.Addition, "the original keeps one table for all levels (g_view_group_fixture, zero at start) and sets it only when a level is read " +
                                               "from LEVELS.DAT, so on going back to a level the last read level's entries stand; here each level keeps its own, -1 for none")]
        public readonly int[] GroupFixture;

        // ==== Stage "automap", area 1: the level's notes (begin) ====
        /// <summary>
        /// The automap's notes of this level, <see cref="AutomapNotes.BufferSize"/> bytes (g_automap_notes while the level
        /// is the live one): a chain of records (x, y, length, text), ended by a record of length 0 (<see cref="AutomapNotes"/>).
        /// The original saves it with the level (the work file's automap section holds <see cref="AutomapNotes.Size"/> and that many
        /// bytes) and reads a chain back only when its length is below 0x7FF (revenloft-re src/game/level/load.c:125-129, 448-452);
        /// <see cref="ToWork"/> and <see cref="FromWork"/> do the same.
        /// </summary>
        public readonly byte[] Notes = new byte[AutomapNotes.BufferSize];
        // ==== Stage "automap", area 1: the level's notes (end) ====

        public LevelState(int number, Level data, FixtureGroups groups = null)
        {
            GroupFixture = (groups ?? FixtureGroups.Default).NoFixtures();
            Number = number;
            Data = data;
            Objects = new CellObjects(data);
            Doors = new LevelDoors(Objects);
        }

        // ==== Stage "saves", area 1: the level's work file (begin) ====
        LevelState(int number, LevelWork work, FixtureGroups groups)
        {
            GroupFixture = groups.NoFixtures();
            Number = number;
            Data = work.Level;
            Objects = new CellObjects(work.Level);
            Doors = new LevelDoors(Objects, work.DoorsMoving);
        }

        /// <summary>
        /// A level as kept in its work file (a save's LEVnnn.DAT): its records, the doors moving, and its figures, fixtures and
        /// floor items taken as stored; each fixture group's fixture found again from the fixtures; the automap's notes as
        /// read (none when the stored length is 0x7FF or more, as level_read leaves the cleared buffer). The game's
        /// <paramref name="numbers"/> (null: S's) say which types form groups and how the records are stored.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/level/load.c", "level_read (the work file's branch)")]
        [OriginalBug("DF-E62", "found in the fork's reading of the original, not in revenloft-re's list: g_view_group_fixture was set only for a level read from LEVELS.DAT, " +
                               "so a level read from its work file (after loading or going back) showed the composed fixtures of the last level read afresh",
                     "the group's fixture is found from the level's own fixtures, as a level read afresh finds it", "src/game/level/load.c:490")]
        public static LevelState FromWork(int number, LevelWork work, WorldNumbers numbers = null)
        {
            var groups = numbers?.Groups ?? FixtureGroups.Default;
            var here = new LevelState(number, work, groups);
            var records = numbers?.Records ?? new LifeRecords();
            here.Monsters.AddRange(records.ListOf(LifeKind.Figure, work.Monsters));
            here.Fixtures.AddRange(records.ListOf(LifeKind.Fixture, work.Fixtures));
            here.FloorItems.AddRange(records.ListOf(LifeKind.FloorItem, work.FloorItems));
            var notes = work.Level.Notes ?? Array.Empty<byte>();
            Array.Copy(notes, here.Notes, Math.Min(notes.Length, here.Notes.Length));
            for (int k = 0; k < here.Fixtures.Count; k++)
            {
                if (groups.Of(here.Fixtures[k].Type, out int group, out _)) here.GroupFixture[group] = k;
            }
            return here;
        }

        /// <summary>
        /// The level as its work file keeps it (level_save_work): its records in the per-column lists, the doors moving,
        /// its figures, fixtures and floor items, the automap cells <paramref name="automapCells"/> (null: the ones the
        /// level was read with) and the automap's notes, the chain without its ending record (automap_notes_size);
        /// <paramref name="records"/> say how the game stores the figures, fixtures and items (null: S's).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/level/load.c", "level_save_work")]
        public LevelWork ToWork(byte[] automapCells = null, LifeRecords records = null)
        {
            records ??= new LifeRecords();
            var w = new LevelWork
            {
                Level = Data,
                WallObjects = new List<CellRecord>[Data.Width],
                Doors = new List<CellRecord>[Data.Width],
                DoorsMoving = Doors.Moving,
                Monsters = records.ToBytes(LifeKind.Figure, Monsters),
                Fixtures = records.ToBytes(LifeKind.Fixture, Fixtures),
                FloorItems = records.ToBytes(LifeKind.FloorItem, FloorItems),
            };
            for (int x = 0; x < Data.Width; x++)
            {
                w.WallObjects[x] = new List<CellRecord>(Objects.WallObjectsOf(x));
                w.Doors[x] = new List<CellRecord>(Objects.DoorsOf(x));
            }
            w.AutomapCells = automapCells;
            w.Notes = new byte[AutomapNotes.Size(Notes)];
            Array.Copy(Notes, w.Notes, w.Notes.Length);
            return w;
        }
        // ==== Stage "saves", area 1: the level's work file (end) ====

        /// <summary>Whether cell (<paramref name="x"/>, <paramref name="y"/>) is in sight this frame: map bit 0x40, the ray caster's mark.</summary>
        public bool InSight(int x, int y) => x >= 0 && y >= 0 && x < Data.Width && y < Data.Height && Data.At(x, y).InView;
    }
}
