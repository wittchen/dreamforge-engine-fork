// SPDX-License-Identifier: GPL-3.0-only
// A level's work file LEVnnn.DAT, the form a visited level is kept in between visits and in a save's slot (docs/formats/
// levels.md, "Saved levels"; revenloft-re src/res/level_fmt.c, the work file's branch of level_read and level_save_work in
// src/game/level/load.c). Unlike a level of LEVELS.DAT it keeps the doors in lists of their own, the figures, fixtures and
// floor items as their 0x16-byte life records, the doors-moving byte and the fixture count before the fixtures.
using System;
using System.Collections.Generic;
using System.IO;
using DreamForge.Core;

namespace DreamForge.Formats
{
    public sealed class LevelWork
    {
        /// <summary>The section offsets at byte 1: header, column lists, figures, fixtures, floor items, trigger lists, automap.</summary>
        public const int Sections = 7;
        /// <summary>S's life record (struct placed_object): figure, fixture, floor item. Another game's sizes are its layout's (<see cref="LevelLayout.WorkFigureSize"/>).</summary>
        public const int LifeRecordSize = 0x16;
        /// <summary>S's tables (B151): figures, fixtures, floor items, and the map's widest row; another game's figures and width are its layout's (<see cref="LevelLayout.MaxFigures"/>).</summary>
        public const int MaxMonsters = 100, MaxFixtures = 450, MaxFloorItems = 300, MaxWidth = 0x80;
        /// <summary>Notes of this length or longer are not read (LEVEL_NOTES_LIMIT).</summary>
        public const int NotesLimit = 0x7FF;

        /// <summary>
        /// The level as kept: header (with <see cref="Level.HeaderBytes"/>), map, the cell records (<see cref="Level.Records"/>:
        /// the wall objects column by column, then the doors column by column), trigger lists, automap cells and notes.
        /// </summary>
        public Level Level;
        /// <summary>Each map column's wall-object list and door list, in stored order (records of <see cref="Level"/>).</summary>
        public List<CellRecord>[] WallObjects, Doors;
        /// <summary>The doors moving when the level was left (g_doors_moving, one byte).</summary>
        public int DoorsMoving;
        /// <summary>The figures', fixtures' and floor items' life records, each whole (<see cref="LevelLayout.WorkFigureSize"/> and the two after it), also where the file holds the places first.</summary>
        public byte[] Monsters = Array.Empty<byte>(), Fixtures = Array.Empty<byte>(), FloorItems = Array.Empty<byte>();
        /// <summary>The count word stored before the fixtures, as read (B153: the header's count is used).</summary>
        public int FixtureCount;
        /// <summary>The automap cells to write instead of <see cref="Level.Automap"/> (built when the level is written); null: the level's.</summary>
        public byte[] AutomapCells;
        /// <summary>The automap's notes to write instead of <see cref="Level.Notes"/> (the level's chain as it is when written); null: the level's.</summary>
        public byte[] Notes;
        /// <summary>The map words to write instead of <see cref="Level.Cells"/> (a cell the party's motion changed for the time it stands in it); null: the level's.</summary>
        public Cell[] Map;

        /// <summary>
        /// Reads a work file as level_read's work branch does: the header from byte 0x1d (the section offsets at byte 1 are
        /// not used), the map rows, per column the wall objects, the doors-moving byte, per column the doors, the figures,
        /// the fixture count and fixtures, the floor items (as many as the header counts), the trigger lists, the size again,
        /// the automap cells and the notes. Throws InvalidDataException when a part runs past the end or a count is
        /// outside the game's tables.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/level/load.c", "level_read (the work file's branch), level_open")]
        [PortedFrom("revenloft-re", "src/res/level_fmt.c", "level_fmt_seek_work, level_fmt_get_header, level_fmt_get_map_row, level_fmt_get_count, level_fmt_get_cell_objects, level_fmt_get_byte, level_fmt_get_objects, level_fmt_get_scripts, level_fmt_skip_automap_size, level_fmt_get_automap_cells, level_fmt_get_notes_length, level_fmt_get_notes")]
        [OriginalBug("B151", "the header's counts and width were not checked: counts above the figure, fixture and floor item tables or a width above 128 read past them and the map",
                     "a count above 100, 450 or 300 figures, fixtures or floor items, a width or height above 128 (P: 250 figures, 256) or a list count below 0 rejects the file with a message", "src/game/level/load.c:421")]
        [OriginalBugKept("B153", "the count word before the fixtures is read and not used: the header's count says how many fixtures follow (a word that differs is noted in the level's warnings)", "src/game/level/load.c:440")]
        [OriginalBug("B153", "the notes' length was read over the loop counter that held the fixture count word, so a file cut inside the length kept the counter's bytes as the length",
                     "a file cut short anywhere, inside the notes' length too, is rejected with a message", "src/game/level/load.c:450")]
        public static LevelWork Parse(byte[] data, int index, LevelLayout layout)
        {
            var r = new Level.Reader(data);
            var lv = new Level { Index = index, Layout = layout };
            var w = new LevelWork { Level = lv };
            r.Seek(Level.PrefixSize);
            lv.HeaderBytes = r.Take(layout.HeaderSize);
            lv.Header = Level.ReadHeader(lv.HeaderBytes, layout);
            var h = lv.Header;
            int width = h.Width, height = h.Height;
            if (width <= 0 || height <= 0 || width > layout.MaxWidth || height > layout.MaxWidth)
                throw new InvalidDataException($"work file of level {index}: size {width}x{height}");
            if (h.NpcCount < 0 || h.NpcCount > layout.MaxFigures || h.ObjectCount < 0 || h.ObjectCount > MaxFixtures || h.ItemCount < 0 || h.ItemCount > MaxFloorItems)
                throw new InvalidDataException($"work file of level {index}: {h.NpcCount} figures, {h.ObjectCount} fixtures, {h.ItemCount} floor items: the file is damaged");
            var cells = r.Take(2 * width * height);
            lv.Cells = new Cell[width * height];
            for (int i = 0; i < lv.Cells.Length; i++) lv.Cells[i] = new Cell(cells[2 * i], cells[2 * i + 1]);
            w.WallObjects = ReadLists(r, lv, index, "wall objects");
            w.DoorsMoving = r.Take(1)[0];
            w.Doors = ReadLists(r, lv, index, "doors");
            foreach (var list in w.WallObjects) lv.Records.AddRange(list);
            foreach (var list in w.Doors) lv.Records.AddRange(list);
            lv.NpcSpawns = lv.ObjectSpawns = lv.ItemSpawns = Array.Empty<Spawn>();
            w.Monsters = Take(r, h.NpcCount, layout.WorkFigureSize, layout.WorkPlaceSize);
            w.FixtureCount = r.S16();
            if (w.FixtureCount != h.ObjectCount) lv.Warnings.Add($"fixture count {w.FixtureCount} differs from the header's {h.ObjectCount} (B153: the header's is used)");
            w.Fixtures = Take(r, h.ObjectCount, layout.WorkFixtureSize, layout.WorkPlaceSize);
            w.FloorItems = Take(r, h.ItemCount, layout.WorkItemSize, layout.WorkPlaceSize);
            lv.ReadTriggerLists(r.Take(Level.TriggerListCount * Level.TriggerListSize));
            int w2 = r.S16(), h2 = r.S16();
            if (w2 != width || h2 != height) lv.Warnings.Add($"repeated size {w2}x{h2} differs from {width}x{height}");
            lv.Automap = r.Take(width * height);
            long notes = r.U32();
            if (notes < NotesLimit)
            {
                if (notes > r.Remaining) throw new InvalidDataException($"work file of level {index}: {notes} bytes of notes, {r.Remaining} left");
                lv.Notes = r.Take((int)notes);
                lv.NotesLength = (int)notes;
                int end = 0;        // the chain of notes (AutomapNotes): a head of six bytes with the text's length in its last two, then the text
                while (end + 6 <= notes && BitConverter.ToInt16(lv.Notes, end + 4) > 0) end += 6 + BitConverter.ToInt16(lv.Notes, end + 4);
                if (end > notes) throw new InvalidDataException($"work file of level {index}: a note runs past the {notes} bytes of notes: the file is damaged");
            }
            lv.BytesLeftOver = r.Remaining;
            return w;
        }

        // The records of a kind, each whole: as stored, or put together from the places and what follows them.
        [PortedFrom("menzo-code2", "0x0002d068, 0x0002ce24, 0x0002cc14")]
        static byte[] Take(Level.Reader r, int n, int size, int place)
        {
            var stored = r.Take(n * size);
            if (place == 0) return stored;
            var b = new byte[stored.Length];
            for (int i = 0; i < n; i++)
            {
                Array.Copy(stored, i * place, b, i * size, place);
                Array.Copy(stored, n * place + i * (size - place), b, i * size + place, size - place);
            }
            return b;
        }

        // The records of a kind as a work file holds them (the reverse of Take).
        static byte[] Stored(byte[] records, int size, int place)
        {
            if (place == 0) return records;
            int n = records.Length / size;
            var b = new byte[records.Length];
            for (int i = 0; i < n; i++)
            {
                Array.Copy(records, i * size, b, i * place, place);
                Array.Copy(records, i * size + place, b, n * place + i * (size - place), size - place);
            }
            return b;
        }

        // The per-column lists of a work file: per map column a count word and that many records, stored under the column.
        static List<CellRecord>[] ReadLists(Level.Reader r, Level lv, int index, string what)
        {
            var lists = new List<CellRecord>[lv.Width];
            for (int x = 0; x < lv.Width; x++)
            {
                lists[x] = new List<CellRecord>();
                int n = r.S16();
                if (n < 0) throw new InvalidDataException($"work file of level {index}: column {x} has {n} {what}");
                for (int k = 0; k < n; k++) lists[x].Add(Level.ReadRecord(r.Take(lv.Layout.RecordSize), lv.Layout, x));
            }
            return lists;
        }

        /// <summary>
        /// The work file as level_save_work writes it: byte 0 zero, the seven section offsets at byte 1, the header (its counts
        /// from the life records), the map rows, per column the wall objects up to the first of kind 0 without flag 0x10,
        /// the doors-moving byte, per column the doors up to the first of kind 0, the figures, the fixture count and
        /// fixtures, the floor items, the trigger lists, the size, the automap cells and the notes with their length.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/level/load.c", "level_save_work")]
        [PortedFrom("menzo-code2", "0x0002bd80")]
        [PortedFrom("revenloft-re", "src/res/level_fmt.c", "level_fmt_begin, level_fmt_put_header, level_fmt_put_map, level_fmt_put_cell_list, level_fmt_put_byte, level_fmt_put_objects, level_fmt_put_scripts, level_fmt_put_automap_size, level_fmt_put_automap_cells, level_fmt_put_notes, level_fmt_end")]
        [OriginalBug("B152", "byte 0 of a work file was never written (the writer seeks past it), so it held whatever the file system put there",
                     "0 (a clear fix, the stage's list of 19.12.2026, group 2); the round trip compares from byte 1", "src/res/level_fmt.c:71")]
        public byte[] ToBytes()
        {
            var lv = Level;
            var l = lv.Layout;
            int monsters = Monsters.Length / l.WorkFigureSize, items = FloorItems.Length / l.WorkItemSize, fixtures = Fixtures.Length / l.WorkFixtureSize;
            if (Monsters.Length % l.WorkFigureSize != 0 || Fixtures.Length % l.WorkFixtureSize != 0 || FloorItems.Length % l.WorkItemSize != 0
                || monsters > l.MaxFigures || fixtures > MaxFixtures || items > MaxFloorItems)
                throw new InvalidOperationException($"work file of level {lv.Index}: {monsters} figures, {fixtures} fixtures, {items} floor items do not fit the game's tables");
            var o = new MemoryStream();
            var offsets = new long[Sections];
            o.Write(new byte[Level.PrefixSize], 0, Level.PrefixSize);
            offsets[0] = o.Position;
            Write(o, lv.WriteWorkHeader(monsters, items, fixtures));
            foreach (var c in Map ?? lv.Cells) { o.WriteByte(c.Byte0); o.WriteByte(c.Byte1); }
            offsets[1] = o.Position;
            for (int x = 0; x < lv.Width; x++)
            {
                int n = 0;
                while (n < WallObjects[x].Count && (WallObjects[x][n].Kind != 0 || (WallObjects[x][n].Flags & 0x10) != 0)) n++;
                WriteList(o, WallObjects[x], n);
            }
            o.WriteByte((byte)DoorsMoving);
            for (int x = 0; x < lv.Width; x++)
            {
                int n = 0;
                while (n < Doors[x].Count && Doors[x][n].Kind != 0) n++;
                WriteList(o, Doors[x], n);
            }
            offsets[2] = o.Position;
            Write(o, Stored(Monsters, l.WorkFigureSize, l.WorkPlaceSize));
            offsets[3] = o.Position;
            WriteShort(o, fixtures);
            Write(o, Stored(Fixtures, l.WorkFixtureSize, l.WorkPlaceSize));
            offsets[4] = o.Position;
            Write(o, Stored(FloorItems, l.WorkItemSize, l.WorkPlaceSize));
            offsets[5] = o.Position;
            Write(o, lv.WriteTriggerLists());
            offsets[6] = o.Position;
            WriteShort(o, lv.Width);
            WriteShort(o, lv.Height);
            var automap = new byte[lv.Width * lv.Height];
            var cells = AutomapCells ?? lv.Automap;
            if (cells != null) Array.Copy(cells, automap, Math.Min(automap.Length, cells.Length));
            Write(o, automap);
            var notes = Notes ?? lv.Notes ?? Array.Empty<byte>();
            Write(o, BitConverter.GetBytes((uint)notes.Length));
            Write(o, notes);
            var b = o.ToArray();
            for (int k = 0; k < Sections; k++) BitConverter.GetBytes((uint)offsets[k]).CopyTo(b, 1 + 4 * k);
            return b;
        }

        void WriteList(Stream o, List<CellRecord> list, int n)
        {
            WriteShort(o, n);
            var q = new byte[Level.Layout.RecordSize];
            for (int k = 0; k < n; k++)
            {
                Level.WriteRecord(list[k], Level.Layout, q, 0);
                Write(o, q);
            }
        }

        static void Write(Stream o, byte[] b) => o.Write(b, 0, b.Length);
        static void WriteShort(Stream o, int v) { o.WriteByte((byte)v); o.WriteByte((byte)(v >> 8)); }
    }
}
