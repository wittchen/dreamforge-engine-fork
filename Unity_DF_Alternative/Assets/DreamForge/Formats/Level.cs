// SPDX-License-Identifier: GPL-3.0-only
// One level from LEVELS.DAT. Written from docs/formats/levels.md; Strahd's header layout is ported (see ReadTextureTables).
using System;
using System.Collections.Generic;
using System.IO;
using DreamForge.Core;

namespace DreamForge.Formats
{
    /// <summary>Sizes of the parts of one level; each game's profile sets them (DreamForge.Games).</summary>
    public sealed class LevelLayout
    {
        public int HeaderSize;
        public int RecordSize;
        /// <summary>Header offset of the three s16 counts: NPCs, items, objects.</summary>
        public int CountsOffset;
        public LevelHeaderFormat HeaderFormat;
        /// <summary>How doors are found, drawn and moved. Default: the walker's sliding door of M.</summary>
        public DoorStyle Doors;
        /// <summary>How switches, locks and trigger operations act on cell records. Default: the walker's rules inferred from M.</summary>
        public CellObjectRules ObjectRules;
        /// <summary>Where an exit record keeps its target row and turn. Default: M's overlay word.</summary>
        public ExitTargetFields ExitTarget;
        /// <summary>Floor and ceiling pictures from cell records; null = none (M, P).</summary>
        public DecalRule Decals;
        /// <summary>What stands where a wall face draws nothing (S: texture number 0x93). Default: the face is left out (M, P).</summary>
        public EmptyFaceFill EmptyFaces;

        /// <summary>16-byte records carry a wall face (and overlay, clickable area, row); 10-byte records don't.</summary>
        public bool RecordsHaveFace => RecordSize >= 16;
    }

    /// <summary>How a game's doors look and move.</summary>
    public enum DoorStyle
    {
        /// <summary>
        /// The walker's door (M): a kind-1 record on a wall cell; the whole cell slides up when a trigger list opens it.
        /// </summary>
        SlideUp,
        /// <summary>
        /// S: a door is map bit 0x80 with a kind-1 record; its leaf stands in the middle of the cell, splits in the middle
        /// and both halves slide sideways into the wall in 8 steps, walkable only when fully open. Map bit 0x80 without a
        /// door record is a fixed leaf; wall cells with bit 0x100 next to a leaf show the leaf's frame.
        /// </summary>
        SplitSideways,
    }

    /// <summary>
    /// What stands where a wall face draws nothing (LevelTextures.Nothing: S's texture number 0x93), in place of the
    /// face. docs/formats/levels.md, "Drawing a wall type (S)".
    /// </summary>
    public enum EmptyFaceFill
    {
        /// <summary>The face is left out and nothing takes its place. M and P never have such faces.</summary>
        LeftOut,
        /// <summary>
        /// S: the wall cell still ends the view and blocks the party, but its face shows open ground: floor and ceiling
        /// (or the sky) run on to the horizon, and nothing behind the cell is seen.
        /// </summary>
        GroundToHorizon,
    }

    /// <summary>How switches, locks and trigger operations 0-2 act on cell records.</summary>
    public enum CellObjectRules
    {
        /// <summary>
        /// The walker's rules inferred from M's data: open, close and toggle set the enabled flag of a non-door record;
        /// a switch runs its list; a lock runs its list on every use with its key.
        /// </summary>
        Inferred,
        /// <summary>
        /// Ported from the original (S): toggle flips a switch's position (its picture is wall texture + position) or a
        /// spinner's enabled flag; a switch flips its position when used; a lock opens once and is then disabled.
        /// </summary>
        Ported,
    }

    /// <summary>Which record fields hold an exit's target row and turn (target level and column are bytes 6 and 7).</summary>
    public enum ExitTargetFields
    {
        /// <summary>M: the low byte of the overlay word (byte 8) is the row, its high byte the turn.</summary>
        Overlay,
        /// <summary>S: byte 8 (ExtraArg0) is the row, byte 9 (ExtraArg1) the turn.</summary>
        ExtraArgs,
    }

    /// <summary>
    /// Which cell records put a picture over their whole cell's floor or ceiling, and where the pictures are in RES4.
    /// </summary>
    public sealed class DecalRule
    {
        /// <summary>Flag bit that marks a decal.</summary>
        public int DecalFlag = 0x10;
        /// <summary>Flag bit that puts it on the ceiling instead of the floor.</summary>
        public int CeilingFlag = 0x20;
        /// <summary>Records of this kind are drawn only with <see cref="KindFlag"/> set as well; -1 = none.</summary>
        public int KindNeedingFlag = -1;
        public int KindFlag;
        /// <summary>The picture number (byte 9) counts from the RES4 entry held in this INIT entry (s16 number n at byte 2n).</summary>
        public int TextureBaseInitEntry;
        /// <summary>
        /// Cells the pictures are moved towards the camera, along the camera's view: the original projects their corners
        /// as if they lay this much nearer, as it does sprites (SpriteLayout.TowardsCamera). 0 = where they lie.
        /// </summary>
        public float TowardsCamera;
    }

    /// <summary>How a game's level header describes walls, floor and ceiling.</summary>
    public enum LevelHeaderFormat
    {
        /// <summary>M, P: tiles, 64 wall types of four faces counted from the wall set, sky, wall set, colours, light, music.</summary>
        WallSetFaces,
        /// <summary>S: four tables of 64 absolute RES4 texture numbers, sky, plain ceiling and floor colours, music.</summary>
        TextureTables,
    }

    /// <summary>One wall face: four texture numbers, counted from the start of the wall set.</summary>
    public struct WallFace
    {
        public short LowerLeft, LowerRight, UpperLeft, UpperRight;
    }

    public sealed class WallType
    {
        public readonly WallFace[] Faces = new WallFace[4];
    }

    public sealed class LevelHeader
    {
        public int Width, Height;
        public int NpcCount, ItemCount, ObjectCount;
        /// <summary>Which of the two header layouts this was read from (the level layout's HeaderFormat).</summary>
        public LevelHeaderFormat Format;

        // M, P only (WallSetFaces)
        /// <summary>Ceiling tile, -1 = sky.</summary>
        public short CeilingTile;
        public short FloorTile;
        /// <summary>0 = walls are two rows high.</summary>
        public byte TwoRowsFlag;
        public WallType[] WallTypes = Array.Empty<WallType>();
        /// <summary>0xFF = indoors.</summary>
        public byte Sky;
        public byte WallSet;
        public byte CeilingColour, FloorColour;
        /// <summary>Light level (likely).</summary>
        public short Light;
        public byte Music;

        // S only (TextureTables); Sky, CeilingColour, FloorColour and Music are shared with M, P.
        /// <summary>
        /// Four tables of 64 RES4 texture numbers, indexed by wall type: 2 the wall and 3 its second layer on the
        /// faces towards x - 1 and x + 1, 0 and 1 the same on the faces towards y - 1 and y + 1.
        /// </summary>
        public short[][] TextureTables = Array.Empty<short[]>();
        /// <summary>Wall height class (header byte 0x009).</summary>
        public byte WallHeightClass;
        /// <summary>
        /// s16 at 0x005 and 0x007: the ceiling's and the floor's RES4 texture, counted from the texture base (INIT entry 7);
        /// revenloft-re calls them scenery_right and scenery_left. The ceiling's is read only on levels without a sky.
        /// </summary>
        public short CeilingTexture, FloorTexture;
        /// <summary>s16 at 0x29A: the view distance (fog_range; limits the ray cast only).</summary>
        public short FogRange;
        /// <summary>S: three s16 at 0x292, the monster types that come back after death (respawn_types).</summary>
        public short[] RespawnTypes = new short[3];
    }

    public readonly struct Cell
    {
        public readonly byte Byte0, Byte1;
        public Cell(byte b0, byte b1) { Byte0 = b0; Byte1 = b1; }

        /// <summary>Index into the header's wall types; 0 = open.</summary>
        public int WallType => Byte0 & 0x3F;
        public bool IsOpen => WallType == 0;
        public bool HasBlockingRecord => (Byte0 & 0x80) != 0;
        /// <summary>M: wall that vanishes while you stand in it.</summary>
        public bool VanishingWall => (Byte1 & 0x08) != 0;
        /// <summary>P: hazard.</summary>
        public bool Hazard => (Byte1 & 0x20) != 0;
        /// <summary>
        /// S: the wall has an upper band on top (map word bit 0x200; revenloft-re src/engine/view/raycast.c:65, 559).
        /// </summary>
        public bool UpperBand => (Byte1 & 0x02) != 0;
        /// <summary>
        /// S: map word bit 0x80, a door leaf in the middle of the cell (a door with a kind-1 record, else a fixed leaf).
        /// The same bit as <see cref="HasBlockingRecord"/> (revenloft-re include/world.h:31).
        /// </summary>
        public bool DoorLeaf => HasBlockingRecord;
        /// <summary>S: map word bit 0x100, a wall beside a door leaf; its face towards the leaf shows the leaf's frame.</summary>
        public bool DoorFrame => (Byte1 & 0x01) != 0;
        /// <summary>S: map word bit 0x800, an illusion: rays pass while the party sees illusions, and the party walks through.</summary>
        public bool Illusion => (Byte1 & 0x08) != 0;
        /// <summary>S: map word bit 0x1000, a wall the party may enter (doors, teleporters) whose faces take the record's position.</summary>
        public bool Passable => (Byte1 & 0x10) != 0;
        /// <summary>S: map word bits 0xC000, the cell's shade class (0-3).</summary>
        public int ShadeClass => Byte1 >> 6;
        /// <summary>S: map word bit 0x40, in the current view (the ray caster sets it; revenloft-re include/world.h:31).</summary>
        public bool InView => (Byte0 & 0x40) != 0;
        /// <summary>S: map word bit 0x400, seen once (the automap; the ray caster sets it).</summary>
        public bool Seen => (Byte1 & 0x04) != 0;
        /// <summary>The map word as the original keeps it: byte 0 the low half, byte 1 the high half.</summary>
        public int Word => Byte0 | Byte1 << 8;
    }

    public sealed class CellRecord
    {
        public int Column;   // the column list it was stored under
        public byte Kind, Flags;
        public sbyte Trigger, Trigger2;
        public byte Y, X;
        public byte Arg6, Arg7;
        // M, P (16-byte records)
        public short Overlay;
        public byte ClickX, ClickY, ClickWidth, ClickHeight;
        public byte Face, Row;
        // S (10-byte records): the two extra arguments
        public byte ExtraArg0, ExtraArg1;

        public bool Enabled => (Flags & 0x04) != 0;
        public bool Drawn => (Flags & 0x10) != 0;
        public bool Locked => (Flags & 0x40) != 0;
        /// <summary>S: flag bits 0-1, a switch's position (its faces show wall texture + position) or a door's mode.</summary>
        public int Position => Flags & 0x03;
        /// <summary>S: flag bit 0x20, a decal on the ceiling rather than the floor.</summary>
        public bool Ceiling => (Flags & 0x20) != 0;
    }

    public struct Spawn
    {
        public short Type, X, Y;
        public ushort XFraction, YFraction;
        public byte Facing;
    }

    public struct TriggerAction
    {
        public byte Operation, Y, X, Argument, Argument2;
    }

    public sealed class TriggerList
    {
        /// <summary>The stored count byte (0-5 expected).</summary>
        public byte Count;
        public TriggerAction[] Actions = Array.Empty<TriggerAction>();
    }

    public sealed class Level
    {
        public const int PrefixSize = 0x1D, SpawnSize = 11, TriggerListCount = 50, TriggerListSize = 26;

        public int Index;
        public LevelLayout Layout;
        public LevelHeader Header;
        public Cell[] Cells;
        public List<CellRecord> Records = new List<CellRecord>();
        public Spawn[] NpcSpawns, ObjectSpawns, ItemSpawns;
        public TriggerList[] TriggerLists;
        public byte[] Automap;
        public int NotesLength;
        /// <summary>The level header as stored (<see cref="LevelLayout.HeaderSize"/> bytes), the bytes no field of <see cref="Header"/> names included.</summary>
        public byte[] HeaderBytes;
        /// <summary>The 50 trigger lists as stored (<see cref="TriggerListCount"/> x <see cref="TriggerListSize"/> bytes), the bytes behind each list's count included.</summary>
        public byte[] TriggerBytes;
        /// <summary>The automap's notes as stored (<see cref="NotesLength"/> bytes).</summary>
        public byte[] Notes = Array.Empty<byte>();
        public int BytesLeftOver;
        public List<string> Warnings = new List<string>();

        public int Width => Header.Width;
        public int Height => Header.Height;

        public Cell At(int x, int y)
        {
            if ((uint)x >= (uint)Width || (uint)y >= (uint)Height)
                throw new ArgumentOutOfRangeException($"({x}, {y}) outside {Width}x{Height}");
            return Cells[y * Width + x];
        }

        /// <summary>The map word of cell index <paramref name="cell"/> (row * width + column), as the original indexes the map.</summary>
        public int WordAt(int cell) => Cells[cell].Word;

        /// <summary>Sets the map word of cell index <paramref name="cell"/> (its low 16 bits).</summary>
        public void SetWordAt(int cell, int word) => Cells[cell] = new Cell((byte)word, (byte)(word >> 8));

        /// <summary>Changes a cell's wall type (byte 0, bits 0x3F) at run time, keeping its other bits.</summary>
        public void SetWallType(int x, int y, int wallType)
        {
            var c = At(x, y);
            Cells[y * Width + x] = new Cell((byte)((c.Byte0 & 0xC0) | (wallType & 0x3F)), c.Byte1);
        }

        /// <summary>
        /// Parses one level. The prefix's section table is ignored and the parts are read in sequence.
        /// Throws InvalidDataException if a part runs past the end; consistency problems go to Warnings.
        /// </summary>
        public static Level Parse(byte[] data, int index, LevelLayout layout)
        {
            var r = new Reader(data);
            var lv = new Level { Index = index, Layout = layout };

            r.Seek(PrefixSize);
            lv.HeaderBytes = r.Take(layout.HeaderSize);
            lv.Header = ReadHeader(lv.HeaderBytes, layout);
            int w = lv.Width, h = lv.Height;
            if (w <= 0 || h <= 0)
                throw new InvalidDataException($"level {index}: size {w}x{h}");

            var cellBytes = r.Take(2 * w * h);
            lv.Cells = new Cell[w * h];
            for (int i = 0; i < w * h; i++)
                lv.Cells[i] = new Cell(cellBytes[2 * i], cellBytes[2 * i + 1]);

            for (int x = 0; x < w; x++)
            {
                int n = r.S16();
                if (n < 0) throw new InvalidDataException($"level {index}: column {x} has {n} records");
                for (int k = 0; k < n; k++)
                {
                    var rec = ReadRecord(r.Take(layout.RecordSize), layout, x);
                    lv.Records.Add(rec);
                    if (rec.X != x) lv.Warnings.Add($"record at ({rec.X}, {rec.Y}) is stored under column {x}");
                    if (rec.X >= w || rec.Y >= h) lv.Warnings.Add($"record at ({rec.X}, {rec.Y}) is outside the map");
                }
            }

            var hd = lv.Header;
            if (hd.NpcCount < 0 || hd.ItemCount < 0 || hd.ObjectCount < 0)
                throw new InvalidDataException($"level {index}: negative spawn count");
            // Counts are NPC, item, object; the lists are NPC, object, item.
            lv.NpcSpawns = ReadSpawns(r, hd.NpcCount);
            lv.ObjectSpawns = ReadSpawns(r, hd.ObjectCount);
            lv.ItemSpawns = ReadSpawns(r, hd.ItemCount);

            lv.ReadTriggerLists(r.Take(TriggerListCount * TriggerListSize));

            int w2 = r.S16(), h2 = r.S16();
            if (w2 != w || h2 != h) lv.Warnings.Add($"repeated size {w2}x{h2} differs from {w}x{h}");

            lv.Automap = r.Take(w * h);
            long notes = r.U32();
            if (notes > r.Remaining) throw new InvalidDataException($"level {index}: {notes} bytes of notes, {r.Remaining} left");
            lv.Notes = r.Take((int)notes);
            lv.NotesLength = (int)notes;

            lv.BytesLeftOver = r.Remaining;
            if (lv.BytesLeftOver != 0) lv.Warnings.Add($"{lv.BytesLeftOver} bytes left over after the notes");
            return lv;
        }

        /// <summary>The 50 trigger lists from their stored bytes (kept in <see cref="TriggerBytes"/>): per list a count byte and up to five actions.</summary>
        internal void ReadTriggerLists(byte[] raw)
        {
            TriggerBytes = raw;
            TriggerLists = new TriggerList[TriggerListCount];
            for (int i = 0; i < TriggerListCount; i++)
            {
                int at = i * TriggerListSize;
                var tl = new TriggerList { Count = raw[at] };
                if (raw[at] > 5) Warnings.Add($"trigger list {i} has count {raw[at]} (expected 0-5)");
                tl.Actions = new TriggerAction[Math.Min((int)raw[at], 5)];
                for (int a = 0; a < tl.Actions.Length; a++)
                {
                    int o = at + 1 + 5 * a;
                    tl.Actions[a] = new TriggerAction
                        { Operation = raw[o], Y = raw[o + 1], X = raw[o + 2], Argument = raw[o + 3], Argument2 = raw[o + 4] };
                }
                TriggerLists[i] = tl;
            }
        }

        /// <summary>The trigger lists as stored: <see cref="TriggerBytes"/> with each list's count and actions put over it.</summary>
        internal byte[] WriteTriggerLists()
        {
            var raw = (byte[])(TriggerBytes ?? new byte[TriggerListCount * TriggerListSize]).Clone();
            for (int i = 0; i < TriggerListCount && i < TriggerLists.Length; i++)
            {
                int at = i * TriggerListSize;
                raw[at] = TriggerLists[i].Count;
                for (int a = 0; a < TriggerLists[i].Actions.Length && a < 5; a++)
                {
                    var t = TriggerLists[i].Actions[a];
                    int o = at + 1 + 5 * a;
                    raw[o] = t.Operation; raw[o + 1] = t.Y; raw[o + 2] = t.X; raw[o + 3] = t.Argument; raw[o + 4] = t.Argument2;
                }
            }
            return raw;
        }

        internal static LevelHeader ReadHeader(byte[] b, LevelLayout layout)
        {
            var h = new LevelHeader
            {
                Width = S16(b, 0x001),
                Height = S16(b, 0x003),
                NpcCount = S16(b, layout.CountsOffset),
                ItemCount = S16(b, layout.CountsOffset + 2),
                ObjectCount = S16(b, layout.CountsOffset + 4),
                Format = layout.HeaderFormat,
            };
            if (layout.HeaderFormat == LevelHeaderFormat.TextureTables)
            {
                ReadTextureTables(b, h);
                return h;
            }

            h.CeilingTile = S16(b, 0x005);
            h.FloorTile = S16(b, 0x007);
            h.TwoRowsFlag = b[0x009];
            h.WallTypes = new WallType[64];
            for (int t = 0; t < 64; t++)
            {
                var wt = new WallType();
                for (int f = 0; f < 4; f++)
                {
                    int o = 0x00A + 0x20 * t + 8 * f;
                    wt.Faces[f] = new WallFace
                    {
                        LowerLeft = S16(b, o), LowerRight = S16(b, o + 2),
                        UpperLeft = S16(b, o + 4), UpperRight = S16(b, o + 6),
                    };
                }
                h.WallTypes[t] = wt;
            }
            h.Sky = b[0x810];
            h.WallSet = b[0x811];
            h.CeilingColour = b[0x818];
            h.FloorColour = b[0x819];
            h.Light = S16(b, 0x81A);
            h.Music = b[0x81C];
            return h;
        }

        [PortedFrom("revenloft-re", "include/world.h", "struct level_header")]
        static void ReadTextureTables(byte[] b, LevelHeader h)
        {
            h.WallHeightClass = b[0x009];
            h.CeilingTexture = S16(b, 0x005);
            h.FloorTexture = S16(b, 0x007);
            h.FogRange = S16(b, 0x29A);
            for (int i = 0; i < 3; i++) h.RespawnTypes[i] = S16(b, 0x292 + 2 * i);
            h.TextureTables = new short[4][];
            for (int t = 0; t < 4; t++)
            {
                h.TextureTables[t] = new short[64];
                for (int i = 0; i < 64; i++) h.TextureTables[t][i] = S16(b, 0x00A + 0x80 * t + 2 * i);
            }
            h.Sky = b[0x290];
            h.CeilingColour = b[0x298];
            h.FloorColour = b[0x299];
            h.Music = b[0x29C];
        }

        /// <summary>
        /// <see cref="HeaderBytes"/> with the fields of S's header put over them (level_fmt_header_encode): size, ceiling
        /// and floor texture, wall height, the four texture tables, the three counts (<paramref name="npcs"/>,
        /// <paramref name="items"/>, <paramref name="objects"/>), sky, the returning types, ceiling and floor colour, fog range
        /// and music; the bytes no field names (0x000, 0x20a to 0x289, 0x291, 0x29d on) as stored.
        /// </summary>
        [PortedFrom("revenloft-re", "src/res/level_fmt.c", "level_fmt_header_encode")]
        internal byte[] WriteTextureTablesHeader(int npcs, int items, int objects)
        {
            var b = (byte[])(HeaderBytes ?? new byte[Layout.HeaderSize]).Clone();
            var h = Header;
            Put16(b, 0x001, h.Width);
            Put16(b, 0x003, h.Height);
            Put16(b, 0x005, h.CeilingTexture);
            Put16(b, 0x007, h.FloorTexture);
            b[0x009] = h.WallHeightClass;
            for (int t = 0; t < 4 && t < h.TextureTables.Length; t++)
                for (int i = 0; i < 64; i++) Put16(b, 0x00A + 0x80 * t + 2 * i, h.TextureTables[t][i]);
            Put16(b, Layout.CountsOffset, npcs);
            Put16(b, Layout.CountsOffset + 2, items);
            Put16(b, Layout.CountsOffset + 4, objects);
            b[0x290] = h.Sky;
            for (int i = 0; i < 3; i++) Put16(b, 0x292 + 2 * i, h.RespawnTypes[i]);
            b[0x298] = h.CeilingColour;
            b[0x299] = h.FloorColour;
            Put16(b, 0x29A, h.FogRange);
            b[0x29C] = h.Music;
            return b;
        }

        /// <summary>A cell record as stored: eight bytes, then S's two extra arguments (10 bytes) or M's overlay, click box, face and row (16).</summary>
        internal static void WriteRecord(CellRecord c, LevelLayout layout, byte[] q, int o)
        {
            q[o] = c.Kind; q[o + 1] = c.Flags; q[o + 2] = (byte)c.Trigger; q[o + 3] = (byte)c.Trigger2;
            q[o + 4] = c.Y; q[o + 5] = c.X; q[o + 6] = c.Arg6; q[o + 7] = c.Arg7;
            if (layout.RecordSize >= 16)
            {
                Put16(q, o + 8, c.Overlay);
                q[o + 10] = c.ClickX; q[o + 11] = c.ClickY; q[o + 12] = c.ClickWidth; q[o + 13] = c.ClickHeight;
                q[o + 14] = c.Face; q[o + 15] = c.Row;
            }
            else if (layout.RecordSize >= 10)
            {
                q[o + 8] = c.ExtraArg0; q[o + 9] = c.ExtraArg1;
            }
        }

        static void Put16(byte[] b, int o, int v) { b[o] = (byte)v; b[o + 1] = (byte)(v >> 8); }

        internal static CellRecord ReadRecord(byte[] q, LevelLayout layout, int column)
        {
            var c = new CellRecord
            {
                Column = column,
                Kind = q[0], Flags = q[1], Trigger = (sbyte)q[2], Trigger2 = (sbyte)q[3],
                Y = q[4], X = q[5], Arg6 = q[6], Arg7 = q[7],
            };
            if (layout.RecordSize >= 16)
            {
                c.Overlay = S16(q, 8);
                c.ClickX = q[10]; c.ClickY = q[11]; c.ClickWidth = q[12]; c.ClickHeight = q[13];
                c.Face = q[14]; c.Row = q[15];
            }
            else if (layout.RecordSize >= 10)
            {
                c.ExtraArg0 = q[8]; c.ExtraArg1 = q[9];
            }
            return c;
        }

        static Spawn[] ReadSpawns(Reader r, int n)
        {
            var s = new Spawn[n];
            for (int i = 0; i < n; i++)
            {
                var q = r.Take(SpawnSize);
                s[i] = new Spawn
                {
                    Type = S16(q, 0), X = S16(q, 2), XFraction = U16(q, 4),
                    Y = S16(q, 6), YFraction = U16(q, 8), Facing = q[10],
                };
            }
            return s;
        }

        static short S16(byte[] b, int o) => (short)(b[o] | b[o + 1] << 8);
        static ushort U16(byte[] b, int o) => (ushort)(b[o] | b[o + 1] << 8);

        /// <summary>Bounds-checked sequential reader over one level's bytes.</summary>
        internal sealed class Reader
        {
            readonly byte[] b;
            int p;
            public Reader(byte[] data) { b = data; }
            public int Remaining => b.Length - p;

            public void Seek(int pos)
            {
                if (pos > b.Length) throw new InvalidDataException($"level is {b.Length} bytes, shorter than {pos}");
                p = pos;
            }

            public byte[] Take(int n)
            {
                if (n < 0 || n > b.Length - p)
                    throw new InvalidDataException($"needs {n} bytes at 0x{p:X}, level has {b.Length}");
                var r = new byte[n];
                Buffer.BlockCopy(b, p, r, 0, n);
                p += n;
                return r;
            }

            public short S16() { var q = Take(2); return (short)(q[0] | q[1] << 8); }
            public uint U32() { var q = Take(4); return (uint)(q[0] | q[1] << 8 | q[2] << 16 | q[3] << 24); }
        }
    }

    /// <summary>LEVELS.DAT: u32 count, u32 offset[count]; a level ends where the next begins.</summary>
    public sealed class LevelsFile
    {
        readonly ResFile dir;
        public string Path => dir.Path;
        public int Count => dir.Entries.Count;

        LevelsFile(ResFile d) { dir = d; }

        /// <summary>Same directory layout as a RES file, so the same checked reader is used.</summary>
        public static LevelsFile Open(string path) => new LevelsFile(ResFile.Open(path));

        public Level ReadLevel(int index, LevelLayout layout)
        {
            if (index < 0 || index >= Count)
                throw new ArgumentOutOfRangeException(nameof(index), $"level {index}; the file has {Count}");
            return Level.Parse(ReadRaw(index), index, layout);
        }

        /// <summary>The level's bytes as stored (prefix included).</summary>
        public byte[] ReadRaw(int index)
        {
            if (index < 0 || index >= Count)
                throw new ArgumentOutOfRangeException(nameof(index), $"level {index}; the file has {Count}");
            return dir.ReadEntry(dir.Entries[index]);
        }

        /// <summary>
        /// Levels whose bytes are identical to another level's: the placeholders (21 copies of one
        /// 12 x 12 level in M). Not every 12 x 12 level is a placeholder.
        /// </summary>
        public bool[] Placeholders()
        {
            var raw = new byte[Count][];
            for (int i = 0; i < Count; i++) raw[i] = ReadRaw(i);
            var result = new bool[Count];
            for (int i = 0; i < Count; i++)
            for (int j = 0; j < Count; j++)
                if (i != j && raw[i].Length == raw[j].Length && System.Linq.Enumerable.SequenceEqual(raw[i], raw[j]))
                { result[i] = true; break; }
            return result;
        }
    }
}
