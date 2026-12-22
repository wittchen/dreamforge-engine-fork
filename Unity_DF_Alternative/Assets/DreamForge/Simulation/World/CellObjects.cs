// SPDX-License-Identifier: GPL-3.0-only
// The cell records ("cell objects") of one level as the original looks them up: the wall-object list and the door
// list of each map column, the switch position a passable wall shows, where an exit sends the party, whether the
// party can stand in a cell, and what trigger operations 0-2 do to a cell's record.
// Ported from revenloft-re (commit 10017b3); file and function names refer to that repository.
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Formats;

namespace DreamForge.Simulation
{
    /// <summary>Where an exit record sends the party.</summary>
    public struct ExitDestination
    {
        public int Level, X, Y;
        /// <summary>Turn in steps of 45 degrees, added to the party's facing.</summary>
        public int Turn;

        /// <summary>
        /// The target of exit record <paramref name="r"/>: level in byte 6, column in byte 7, and the row and turn where
        /// the game's layout keeps them. S: bytes 8 and 9 (party_teleport takes +7, +8 as column and row and +9 as the
        /// turn). M: the low and high byte of the overlay word, as the walker has always read them.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/party/move.c", "party_teleport")]
        public static ExitDestination Of(CellRecord r, ExitTargetFields fields) =>
            fields == ExitTargetFields.ExtraArgs
                ? new ExitDestination { Level = r.Arg6, X = r.Arg7, Y = r.ExtraArg0, Turn = r.ExtraArg1 }
                : new ExitDestination { Level = r.Arg6, X = r.Arg7, Y = r.Overlay & 0xFF, Turn = (r.Overlay >> 8) & 0xFF };
    }

    /// <summary>What a trigger operation 0-2 did to the cell it names.</summary>
    public enum CellOpResult
    {
        /// <summary>No record at the cell. Operation 0 there opens a secret door fixture, which is not ported here.</summary>
        NoRecord,
        /// <summary>The cell's door started to move.</summary>
        DoorMoves,
        /// <summary>The cell's door did not move: already in the asked state, moving, blocked, locked or mode 0.</summary>
        DoorStays,
        /// <summary>A record other than a door was enabled.</summary>
        Enabled,
        /// <summary>A record other than a door was disabled.</summary>
        Disabled,
        /// <summary>A switch's position changed: the faces of its cell show another texture.</summary>
        PositionChanged,
    }

    /// <summary>
    /// The records of one level, kept as the original keeps them after loading: per map column a wall-object list (all
    /// kinds but doors, in stored order) and a door list (kind 1, by the record's column byte). The records are the
    /// level's own objects, so changes made through here (enabled flag, switch position, door phase) stay with the level.
    /// </summary>
    public sealed class CellObjects
    {
        readonly Level lv;
        readonly List<CellRecord>[] wallObjects;
        readonly List<CellRecord>[] doors;

        /// <summary>Splits the level's records into the per-column lists (level_read).</summary>
        [PortedFrom("revenloft-re", "src/game/level/load.c", "level_read")]
        public CellObjects(Level level)
        {
            lv = level;
            int w = level.Width;
            wallObjects = new List<CellRecord>[w];
            doors = new List<CellRecord>[w];
            for (int x = 0; x < w; x++) { wallObjects[x] = new List<CellRecord>(); doors[x] = new List<CellRecord>(); }
            var doorRecords = new List<CellRecord>();
            foreach (var r in level.Records)
            {
                if (r.Kind == KindDoor) doorRecords.Add(r);
                else if (r.Column >= 0 && r.Column < w) wallObjects[r.Column].Add(r);
            }
            // The doors go to the list of the column in their byte 5, in stored order.
            foreach (var r in doorRecords)
                if (r.X < w) doors[r.X].Add(r);
        }

        /// <summary>Record kinds the ported rules name (revenloft-re src/game/world/interact.c MAP_OBJECT_*, move.c).</summary>
        public const byte KindDecal = 0, KindDoor = 1, KindSwitch = 2, KindMarker = 3, KindLock = 4, KindSpinner = 6;
        /// <summary>The exits' and the wall pictures' kinds in S and M; <see cref="LevelLayout.ExitKind"/> and <see cref="LevelLayout.PictureKind"/> name each game's.</summary>
        public const byte KindTeleporter = 8, KindPicture = 10;

        /// <summary>The record is an exit to another place.</summary>
        public bool IsExit(CellRecord r) => r != null && r.Kind == lv.Layout.ExitKind;
        /// <summary>The record is a picture on a wall.</summary>
        public bool IsPicture(CellRecord r) => r != null && r.Kind == lv.Layout.PictureKind;

        public Level Level => lv;

        /// <summary>Column <paramref name="x"/>'s wall-object list in stored order, as level_save_work writes it.</summary>
        public IReadOnlyList<CellRecord> WallObjectsOf(int x) => wallObjects[x];

        /// <summary>Column <paramref name="x"/>'s door list in stored order, as level_save_work writes it.</summary>
        public IReadOnlyList<CellRecord> DoorsOf(int x) => doors[x];

        /// <summary>Every door record (kind 1), whether or not its cell has a leaf, in the order the original steps them.</summary>
        public IEnumerable<CellRecord> AllDoors()
        {
            foreach (var list in doors)
                foreach (var r in list) yield return r;
        }

        /// <summary>
        /// The record of cell (x, y): the wall-object list of column x first, then its door list; null when there is
        /// none. A wall-object list ends at a record of kind 0 without the decal flag 0x10.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/level/rules.c", "level_find_cell_object")]
        public CellRecord Find(int x, int y)
        {
            if (x < 0 || y < 0 || x >= lv.Width || y >= lv.Height) return null;
            foreach (var r in wallObjects[x])
            {
                if (r.Kind == 0 && (r.Flags & 0x10) == 0) break;
                if (r.Y == y) return r;
            }
            foreach (var r in doors[x])
                if (r.Y == y) return r;
            return null;
        }

        /// <summary>The door record of cell (x, y), or null (level_door_open_state's search).</summary>
        public CellRecord DoorAt(int x, int y)
        {
            if (x < 0 || y < 0 || x >= lv.Width || y >= lv.Height) return null;
            foreach (var r in doors[x])
                if (r.Y == y) return r;
            return null;
        }

        /// <summary>
        /// The open state of cell (x, y) as the ray caster and the movement read it: the door phase shifted left by
        /// 12 (0 = open, 0x8000 = closed), 0x8000 when the cell has no door record.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/level/rules.c", "level_door_open_state")]
        public int DoorState(int x, int y)
        {
            if (x < 0 || y < 0 || x >= lv.Width || y >= lv.Height) return 0;
            var d = DoorAt(x, y);
            return d != null ? d.Arg6 << 12 : 0x8000;
        }

        /// <summary>
        /// Flag bits 0-1 of the wall-object record of cell (x, y), 0 without one: what a passable wall (map bit 0x1000)
        /// adds to its faces' texture numbers, so a switch shows texture + position.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/level/rules.c", "level_cell_object_facing")]
        public int Facing(int x, int y)
        {
            if (x < 0 || y < 0 || x >= lv.Width || y >= lv.Height) return 0;
            foreach (var r in wallObjects[x])
            {
                if (r.Kind == 0 && (r.Flags & 0x10) == 0) break;
                if (r.Y == y) return r.Flags & 3;
            }
            return 0;
        }

        /// <summary>
        /// Trigger operation 0 (open), 1 (close) or 2 (toggle) on cell (x, y). A door is opened only when closed
        /// (phase not 0), closed only when open, and moved through <paramref name="doors"/> with its enabled flag
        /// forced on for the call. Any other record: open and close set and clear its enabled flag; toggle flips the
        /// enabled flag of a spinner (kind 6) and the position bit of anything else. A pit (P) opens and closes by its position bits.
        /// </summary>
        /// <param name="doorwayClear">Whether nothing stands in the door's way (the party, a monster).</param>
        [PortedFrom("revenloft-re", "src/game/script/trigops.c", "script_trigger_op")]
        public CellOpResult Apply(int op, int x, int y, LevelDoors doors, bool doorwayClear)
        {
            var obj = Find(x, y);
            if (obj == null) return CellOpResult.NoRecord;
            bool door = false;
            switch (op)
            {
                case 0:
                    if (obj.Kind == lv.Layout.PitKind) { obj.Flags = (byte)(obj.Flags & ~3 | 1); return CellOpResult.PositionChanged; }
                    if (obj.Kind != KindDoor) { obj.Flags |= 0x04; return CellOpResult.Enabled; }
                    door = obj.Arg6 != 0;
                    break;
                case 1:
                    if (obj.Kind == lv.Layout.PitKind) { obj.Flags = (byte)(obj.Flags & ~3); return CellOpResult.PositionChanged; }
                    if (obj.Kind != KindDoor) { obj.Flags = (byte)(obj.Flags & ~0x04); return CellOpResult.Disabled; }
                    door = obj.Arg6 == 0;
                    break;
                case 2:
                    if (obj.Kind == KindDoor) { door = true; break; }
                    if (obj.Kind == KindSpinner)
                    {
                        obj.Flags ^= 0x04;
                        return obj.Enabled ? CellOpResult.Enabled : CellOpResult.Disabled;
                    }
                    obj.Flags ^= 0x01;   // position bits 0-1: f0 ^= 1
                    return CellOpResult.PositionChanged;
                default:
                    throw new System.ArgumentOutOfRangeException(nameof(op), op, "only operations 0-2 act on cell records");
            }
            if (!door) return CellOpResult.DoorStays;
            byte saved = obj.Flags;
            obj.Flags |= 0x04;
            bool moved = doors.TryToggle(obj, doorwayClear);
            obj.Flags = (byte)((obj.Flags & ~0x04) | (saved & 0x04));
            return moved ? CellOpResult.DoorMoves : CellOpResult.DoorStays;
        }

        /// <summary>The result of <see cref="Apply(GameState, TriggerAction)"/> when the operation is done (TRIG_DONE).</summary>
        public const int OperationDone = -1;

        /// <summary>
        /// The state part of trigger operation <paramref name="op"/> on the cell it names (column X, row Y) of the current
        /// level, whose records these are: 0 to 2 open, close or toggle the cell's record as
        /// <see cref="Apply(int, int, int, LevelDoors, bool)"/>, the doorway tested at the cell's middle (0 on a cell
        /// without a record opens its secret door fixture, <see cref="TriggerScripts.OpenDoorFixture"/>); 4 sets the
        /// cell's wall type to the argument; 8, 9 and 10 set, clear and toggle the quest flag of the argument; 11 is the
        /// game's story operation, whose state part (<see cref="IStoryHooks.StoryState"/>) may close the cell's object;
        /// 12 makes the argument the pending story event. Returns <see cref="OperationDone"/>, or the opcode when the rest
        /// is the caller's (3, 5, 6, 7, 13, 11 without a state part, undefined ones).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/script/trigops.c", "script_trigger_op")]
        public int Apply(GameState g, TriggerAction op)
        {
            switch (op.Operation)
            {
                case 0:
                case 1:
                case 2:
                    if (op.Operation == 0 && Find(op.X, op.Y) == null)
                    {
                        TriggerScripts.OpenDoorFixture(g, op.X, op.Y);
                        return OperationDone;
                    }
                    var result = Apply(op.Operation, op.X, op.Y, g.Here.Doors, PartyMotion.DoorwayClear(g, op.X, op.Y));
                    if (result == CellOpResult.DoorMoves) WorldClicks.DoorSound(g, Find(op.X, op.Y));
                    else if (result == CellOpResult.PositionChanged) g.WallsChanged++;
                    return OperationDone;
                case 4:
                    lv.SetWallType(op.X, op.Y, op.Argument);
                    g.WallsChanged++;
                    return OperationDone;
                case 8:
                    g.SetQuestFlag(op.Argument);
                    return OperationDone;
                case 9:
                    g.ClearQuestFlag(op.Argument);
                    return OperationDone;
                case 10:
                    g.ToggleQuestFlag(op.Argument);
                    return OperationDone;
                case 11:
                    if (g.Story == null || !g.Story.StoryState(op.Argument, out bool close)) return op.Operation;
                    var obj = Find(op.X, op.Y);
                    if (close && obj != null) obj.Flags = (byte)(obj.Flags & ~0x04);     // obj->open = 0
                    return OperationDone;
                case 12:
                    g.PendingStoryEvent = op.Argument;
                    return OperationDone;
                default:
                    return op.Operation;
            }
        }
    }
}
