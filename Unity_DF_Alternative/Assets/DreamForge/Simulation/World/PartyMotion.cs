// SPDX-License-Identifier: GPL-3.0-only
// The party's movement and the collision tests of every mover (revenloft-re src/game/party/move.c): whether a mover
// can stand at a point (walls, doors, markers, figures, fixtures, the party), the party's step with sliding along
// walls and the cell objects it leaves and enters (trigger scripts, teleporters), the teleport, and the per-frame
// motion from the turn, forward and strafe values. Positions are 16.16 (the high half is the cell); PartyX is the
// column, PartyY the row. What can reach a picture or a wait is a sequence (docs/architecture.md, "Control flow").
using System;
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Formats;

namespace DreamForge.Simulation
{
    public static class PartyMotion
    {
        /// <summary>The mover argument of the collision tests: the party, a probe that must not trigger anything, a missile; 0 to 399 are figures.</summary>
        public const int MoverParty = -1, MoverProbe = -2, MoverMissile = 0x190;

        /// <summary>The middle of a cell's 16.16 range.</summary>
        public const int CellCentre = 0x8000;

        /// <summary>
        /// Whether the point (<paramref name="row"/>, <paramref name="col"/>) lies within reach of a figure present in the
        /// level (not figure <paramref name="skip"/>; -1 skips none): inside the square of half side radius + 1000 around it.
        /// </summary>
        // B102 (no behaviour error): the original names the parameters y, x, but its callers pass row, column as here
        [PortedFrom("revenloft-re", "src/game/party/move.c", "move_hits_monster")]
        public static bool HitsMonster(GameState g, int row, int col, int skip)
        {
            var monsters = g.Here.Monsters;
            for (int i = 0; i < monsters.Count; i++)
            {
                if (i == skip) continue;
                var m = monsters[i];
                if (m.Absent) continue;
                if (InSquare(row, col, m.Row, m.Col, g.TypeNumbered(m.Type).Radius + 1000)) return true;
            }
            return false;
        }

        /// <summary>
        /// Whether the point lies inside the square of half side radius around a hostile figure present in the level (not
        /// figure <paramref name="skip"/>; -1 skips none).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/party/move.c", "move_point_in_hostile")]
        public static bool PointInHostile(GameState g, int row, int col, int skip)
        {
            var monsters = g.Here.Monsters;
            for (int i = 0; i < monsters.Count; i++)
            {
                if (i == skip) continue;
                var m = monsters[i];
                var type = g.TypeNumbered(m.Type);
                if (!type.Hostile) continue;
                if (m.Absent) continue;
                if (InSquare(row, col, m.Row, m.Col, type.Radius)) return true;
            }
            return false;
        }

        /// <summary>Whether the point lies within 0x8FA0 (about 0.56 cell) of the party on both axes.</summary>
        [PortedFrom("revenloft-re", "src/game/party/move.c", "move_point_near_party")]
        public static bool PointNearParty(GameState g, int row, int col) => InSquare(row, col, g.PartyY, g.PartyX, 0x8FA0);

        // The original's box test: the bounds wrap as unsigned numbers, the point is compared unsigned.
        static bool InSquare(int row, int col, int centreRow, int centreCol, int half)
        {
            unchecked
            {
                uint colLo = (uint)centreCol - (uint)half, colHi = (uint)centreCol + (uint)half;
                uint rowLo = (uint)centreRow - (uint)half, rowHi = (uint)centreRow + (uint)half;
                return (uint)col >= colLo && (uint)col <= colHi && (uint)row >= rowLo && (uint)row <= rowHi;
            }
        }

        /// <summary>
        /// Whether nothing stands in the doorway of cell (<paramref name="x"/>, <paramref name="y"/>): no figure within
        /// reach of its middle, no hostile figure over it, the party not near it (the test of door_try_toggle).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/world/interact.c", "door_try_toggle")]
        public static bool DoorwayClear(GameState g, int x, int y)
        {
            int row = y << 16 | CellCentre, col = x << 16 | CellCentre;
            return !HitsMonster(g, row, col, -1) && !PointInHostile(g, row, col, -1) && !PointNearParty(g, row, col);
        }

        /// <summary>
        /// Whether a fixture of the current level blocks the point for <paramref name="who"/>: a fixture whose type has a
        /// block radius above 1 and whose square holds the point. <paramref name="result"/> gets 0 free, 1 blocked, 2 when
        /// the game moved the party (the game's own fixtures, <see cref="IStoryHooks.FixtureTouched"/>). For a figure a
        /// ghost type passes the first fixture it touches.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/party/move.c", "move_fixture_blocks")]
        [NotOriginal(NotOriginalKind.Addition, "the special fixture types of the party (0x54 moving it to another level, 0x7a the finale) are the game's, asked through IStoryHooks.FixtureTouched; without story rules every solid fixture blocks the party")]
        public static IEnumerable<Request> FixtureBlocks(GameState g, int row, int col, int who, Out<int> result)
        {
            var fixtures = g.Here.Fixtures;
            for (int i = 0; i < fixtures.Count; i++)
            {
                var f = fixtures[i];
                int radius = f.Type < g.FixtureRadius.Length ? g.FixtureRadius[f.Type] & 0xFFFF : 0;
                if (radius <= 1) continue;
                if (!InSquare(row, col, f.Row, f.Col, radius)) continue;
                if (who == MoverParty)
                {
                    var touched = new Out<int> { Value = -1 };
                    if (g.Story != null) yield return Request.Call(g.Story.FixtureTouched(i, touched));
                    if (touched.Value == 0) continue;
                    result.Value = touched.Value < 0 ? 1 : touched.Value;
                    yield break;
                }
                if (who >= 0 && who < 400 && g.TypeOf(who).Ghost)
                {
                    result.Value = 0;
                    yield break;
                }
                result.Value = 1;
                yield break;
            }
            result.Value = 0;
        }

        /// <summary>
        /// Whether <paramref name="who"/> can stand at (<paramref name="row"/>, <paramref name="col"/>): the cells under a
        /// box of half side 0x5800 around the point are scanned for doors (a figure of a type that opens doors opens a
        /// closed one), walls (a solid wall the party touches goes to the game's wall rule), markers (a teleporter sends
        /// the party away) and marked cells; then figures, fixtures and the party. <paramref name="result"/> gets 1 free,
        /// 0 blocked, -1 when a fixture moved the party. The probe triggers nothing.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/party/move.c", "move_can_stand_at")]
        [OriginalBug("B109", "a mirror touched without the quest flag pushed the party back and still counted as free",
                     "the game's wall rule answers 2 for a wall that only pushes the party back: the wall blocks and the move ends where the party was put (IStoryHooks.TouchWall)", "src/game/party/move.c:441")]
        [OriginalBugKept("B110", "Thomas, 10.12.2026: as the original until the count over the 32 levels is decided; a door cell without a record, or with a teleporter record, never blocks whatever the door's state, and a figure that opens a door passes it in the same call",
                         "src/game/party/move.c:418")]
        public static IEnumerable<Request> CanStandAt(GameState g, int row, int col, int who, Out<int> result)
        {
            var here = g.Here;
            var lv = here.Data;
            int w = lv.Width, h = lv.Height;
            int rowLo = (row - 0x5800) >> 16, colLo = (col - 0x5800) >> 16;
            int rowHi = (row + 0x5800) >> 16, colHi = (col + 0x5800) >> 16;
            int last = -1;
            bool blocked = false;
            CellRecord marker = null;
            for (int i = colLo; i <= colHi; i++)
            {
                for (int j = rowLo; j <= rowHi; j++)
                {
                    if (g.PartyTeleported) continue;
                    int cell = w * j + i;
                    if (j < 0 || j >= h) continue;
                    if (i < 0 || i >= w) continue;
                    if (last != cell)
                    {
                        last = cell;
                        marker = here.Objects.Find(i, j);
                    }
                    int word = lv.WordAt(cell);
                    if ((word & 0x80) != 0)
                    {
                        int door = here.Objects.DoorState(i, j);
                        if (door != 0 && marker != null && marker.Kind != CellObjects.KindTeleporter)
                        {
                            if (door == 0x8000)
                            {
                                if (marker.Enabled && !marker.Locked && who >= 0 && who < MoverMissile && g.TypeOf(who).OpensDoors)
                                {
                                    if (marker.Arg7 == 0)
                                    {
                                        byte saved = marker.Flags;
                                        marker.Flags |= 0x04;
                                        if (here.Doors.TryToggle(marker, DoorwayClear(g, i, j))) WorldClicks.DoorSound(g, marker);
                                        marker.Flags = (byte)((marker.Flags & ~0x04) | (saved & 0x04));
                                    }
                                    else blocked = true;
                                }
                                else if (who != MoverProbe) blocked = true;
                            }
                            else if (who >= 0 && who < MoverMissile)
                            {
                                if (!g.TypeOf(who).Ghost) blocked = true;
                            }
                            else blocked = true;
                        }
                    }
                    if ((word & 0x3F) == 0) continue;
                    if ((word & 0x800) == 0)
                    {
                        if ((word & 0x1000) == 0)
                        {
                            if (who == MoverParty && g.Story != null)
                            {
                                var moved = new Out<int>();
                                yield return Request.Call(g.Story.TouchWall(word & 0x3F, moved));
                                if (moved.Value == 1)
                                {
                                    result.Value = 1;
                                    yield break;
                                }
                                if (moved.Value == 2)
                                {
                                    g.PartyTeleported = true;   // B109: blocked, and no further try from where the party was put
                                    result.Value = 0;
                                    yield break;
                                }
                            }
                            blocked = true;
                        }
                        else if (marker != null)
                        {
                            if (who == MoverProbe) blocked = true;
                            else switch (marker.Kind)
                            {
                                case CellObjects.KindTeleporter:
                                    if (who == MoverMissile) blocked = true;
                                    else if (who == MoverParty)
                                    {
                                        yield return Request.Call(Teleport(g, i, j, marker.Arg7, marker.ExtraArg0, marker.ExtraArg1, marker.Arg6));
                                        g.PartyTeleported = true;
                                        result.Value = 1;
                                        yield break;
                                    }
                                    break;
                                case CellObjects.KindDoor:
                                    break;
                                default:
                                    blocked = true;
                                    break;
                            }
                        }
                    }
                    else if (who != MoverParty) blocked = true;
                }
            }
            if (who != MoverProbe)
            {
                if (HitsMonster(g, row, col, who))
                {
                    result.Value = 0;
                    yield break;
                }
                if (who != MoverMissile)
                {
                    var fixture = new Out<int>();
                    yield return Request.Call(FixtureBlocks(g, row, col, who, fixture));
                    if (fixture.Value == 2)
                    {
                        result.Value = -1;
                        yield break;
                    }
                    if (fixture.Value == 1)
                    {
                        result.Value = 0;
                        yield break;
                    }
                }
                if (who >= 0 && PointNearParty(g, row, col))
                {
                    result.Value = 0;
                    yield break;
                }
            }
            result.Value = blocked ? 0 : 1;
        }

        /// <summary>
        /// Teleports the party from cell (<paramref name="fromCol"/>, <paramref name="fromRow"/>) to the middle of cell
        /// (<paramref name="toCol"/>, <paramref name="toRow"/>) of level <paramref name="level"/>, turning it by
        /// <paramref name="turns"/> × 45 degrees; figures of the arrival area of a type the level brings back are moved
        /// away; then the game's companions who leave there leave, and the teleport sound (effect 7) plays when the
        /// teleporter was an exit gate or the level stayed.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/party/move.c", "party_teleport")]
        [NotOriginal(NotOriginalKind.Placeholder, "the figures' respawn on a random cell (mon_respawn_random_cell) comes with the figures' movement: the figures stay")]
        public static IEnumerable<Request> Teleport(GameState g, int fromCol, int fromRow, int toCol, int toRow, int turns, int level)
        {
            bool sound = CellHasExitGate(g, fromCol, fromRow);
            int oldLevel = g.Level;
            g.PartyX = toCol << 16 | CellCentre;
            g.PartyY = toRow << 16 | CellCentre;
            g.Facing += turns * 45;
            while (g.Facing >= 360) g.Facing -= 360;
            g.SetFacing(g.Facing);
            LevelEntry.Enter(g, level);
            var here = g.Here;
            if (here == null) yield break;
            var respawn = here.Data.Header.RespawnTypes;
            for (int i = 0; i < here.Monsters.Count; i++)
            {
                var m = here.Monsters[i];
                if (m.Absent) continue;
                if (!InSquare(g.PartyY, g.PartyX, m.Row, m.Col, g.TypeNumbered(m.Type).Radius * 2)) continue;
                for (int slot = 0; slot < 3; slot++)
                    if (m.Type == respawn[slot] && RespawnRandomCell(g, i)) break;
            }
            if (oldLevel == g.Level) sound = true;
            g.Story?.Teleported(oldLevel);
            if (sound) g.Events.Post(GameEventKind.Sound, TeleportSound, 0xff);     // snd_sfx_queue(7, 0xff, 1, 1)
        }

        /// <summary>The teleport's sound effect.</summary>
        public const int TeleportSound = 7;

        /// <summary>A fixture of the exit gate type (0xad) stands on cell (<paramref name="col"/>, <paramref name="row"/>).</summary>
        [PortedFrom("revenloft-re", "src/game/party/move.c", "move_cell_has_exit_gate")]
        static bool CellHasExitGate(GameState g, int col, int row)
        {
            if (g.Here == null) return false;
            foreach (var f in g.Here.Fixtures)
                if (f.Type == ExitGateFixture && f.Col >> 16 == col && f.Row >> 16 == row) return true;
            return false;
        }

        const int ExitGateFixture = 0xad;

        [NotOriginal(NotOriginalKind.Placeholder, "mon_respawn_random_cell: not ported; the figure stays")]
        static bool RespawnRandomCell(GameState g, int monster) => false;

        /// <summary>
        /// Moves the party by (<paramref name="dRow"/>, <paramref name="dCol"/>): the full move, else the row alone, else the
        /// column alone (sliding along walls), else none; a teleport during a try ends the tries. When the party's cell
        /// changes, the members look for a secret door around the cell it enters; a marked cell it leaves gets its wall
        /// back and one it enters is cleared (its wall saved), each with the world's sound 10; the trigger script of an
        /// enabled trigger marker it leaves (kind 3, byte 3) runs, an enabled spinner it leaves (kind 6) that spins stops
        /// the spin; then the trigger script of the marker it enters (byte 2) runs, a teleporter (kind 8) sends it on, an
        /// enabled spinner turns it round (byte 6 clear) or starts the spin.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/party/move.c", "party_move")]
        [OriginalBug("B106", "with no previous cell (row -1) it read and wrote the map word before the map", "with no previous cell nothing is restored", "src/game/party/move.c:563")]
        [OriginalBug("B105", "the secret door search started from the cell the party left", "it starts from the cell the party enters", "src/game/party/move.c:564")]
        [NotOriginal(NotOriginalKind.Addition, "when the step changed the level, the left cell is reckoned with the new level's width as in the original, but a cell past the new map " +
                                               "is not touched (the original read and wrote its 128 x 128 map buffer there, which no level shows); with no level after the step it ends")]
        public static IEnumerable<Request> Move(GameState g, int dRow, int dCol)
        {
            var m = g.Motion;
            m.PreviousY = g.PartyY;
            m.PreviousX = g.PartyX;
            int oldRow = g.PartyY, oldCol = g.PartyX;
            g.PartyY = oldRow + dRow;
            g.PartyX = oldCol + dCol;
            g.PartyTeleported = false;
            var ok = new Out<int>();
            yield return Request.Call(CanStandAt(g, g.PartyY, g.PartyX, MoverParty, ok));
            if (ok.Value == 0 && !g.PartyTeleported)
            {
                g.PartyY = oldRow + dRow;
                g.PartyX = oldCol;
                yield return Request.Call(CanStandAt(g, g.PartyY, g.PartyX, MoverParty, ok));
                if (ok.Value == 0 && !g.PartyTeleported)
                {
                    g.PartyY = oldRow;
                    g.PartyX = oldCol + dCol;
                    yield return Request.Call(CanStandAt(g, g.PartyY, g.PartyX, MoverParty, ok));
                    if (ok.Value == 0 && !g.PartyTeleported)
                    {
                        g.PartyY = oldRow;
                        g.PartyX = oldCol;
                    }
                }
            }
            int row = (short)(g.PartyY >> 16), col = (short)(g.PartyX >> 16);
            if (g.Here == null) { g.PartyTeleported = false; yield break; }
            if (row != m.LastRow || col != m.LastCol)
            {
                var lv = g.Here.Data;
                SpotSecretDoor(g, lv.Width * row + col);
                if (m.LastRow != -1)
                {
                    int cell = lv.Width * m.LastRow + m.LastCol;
                    if ((uint)cell < (uint)lv.Cells.Length && (lv.WordAt(cell) & 0x800) != 0)
                    {
                        lv.SetWordAt(cell, (lv.WordAt(cell) & ~0x3F) | (m.SavedCellWord & 0x3F));
                        MarkedCellSound(g);
                    }
                    if (!g.PartyTeleported)
                    {
                        var left = g.Here.Objects.Find(m.LastCol, m.LastRow);
                        if (left != null && left.Enabled)
                        {
                            if (left.Kind == CellObjects.KindMarker) yield return Request.Call(TriggerScripts.Run(g, left.Trigger2));
                            else if (left.Kind == CellObjects.KindSpinner && left.Arg6 != 0) g.ViewSpin = 0;
                        }
                    }
                }
                m.LastCol = col;
                m.LastRow = row;
                lv = g.Here.Data;
                int entered = lv.Width * row + col;
                if ((lv.WordAt(entered) & 0x800) != 0)
                {
                    MarkedCellSound(g);
                    m.SavedCellWord = lv.WordAt(entered) & 0x3F;
                    lv.SetWordAt(entered, lv.WordAt(entered) & ~0x3F);
                }
                var marker = g.Here.Objects.Find(col, row);
                if (marker != null)
                {
                    if (marker.Kind == CellObjects.KindMarker)
                    {
                        if (marker.Enabled) yield return Request.Call(TriggerScripts.Run(g, marker.Trigger));
                    }
                    else if (marker.Kind == CellObjects.KindTeleporter)
                        yield return Request.Call(Teleport(g, col, row, marker.Arg7, marker.ExtraArg0, marker.ExtraArg1, marker.Arg6));
                    else if (marker.Kind == CellObjects.KindSpinner && marker.Enabled)
                    {
                        if (marker.Arg6 == 0) g.Facing = (g.Facing + 180) % 360;
                        else g.ViewSpin = 1;
                    }
                }
            }
            g.PartyTeleported = false;
        }

        /// <summary>The world's sound 10 at full volume, as a marked cell is entered or left.</summary>
        static void MarkedCellSound(GameState g) => g.Events.Post(GameEventKind.Sound, g.WorldSoundBase + 10, 0xff);     // snd_sfx_queue(base + 10, 0xff, 1, 4)

        /// <summary>The status bits of a member who cannot act (MEMBER_CANNOT_ACT).</summary>
        public const int CannotAct = 0xF240;
        /// <summary>The races that spot secret doors (RACE_DWARF, RACE_ELF) and the line the spotter says.</summary>
        public const int RaceDwarf = 4, RaceElf = 5, SpottedLine = 0x2CC;

        /// <summary>
        /// The party enters cell <paramref name="cell"/>: at the first of the eight cells around it that is marked (a
        /// hidden door) whose mark is not seen, the members able to act who are elves (1 in 6) or dwarves (4 in 6) roll in
        /// turn, and the first who succeeds says that there is a secret door. As in the
        /// original, the "seen" bit is read at the cell one step further out in the same direction (the cell plus the
        /// offset twice).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/party/move.c", "party_spot_secret_door")]
        [PortedFrom("revenloft-re", "src/game/level/load.c", "level_init_neighbour_offsets")]
        [NotOriginal(NotOriginalKind.Placeholder, "hud_party_say: the line goes to the presentation as an event; the member's speech is drawn with the screens")]
        [NotOriginal(NotOriginalKind.Addition, "a cell outside the map counts as not marked and not seen (the original read its map buffer there); an empty party slot is skipped")]
        public static void SpotSecretDoor(GameState g, int cell)
        {
            var lv = g.Here.Data;
            int w = lv.Width;
            int[] ring = { -1, 1, -w, w, w - 1, w + 1, -1 - w, 1 - w };     // g_cell_ring1
            int Word(int c) => (uint)c < (uint)lv.Cells.Length ? lv.WordAt(c) : 0;
            foreach (int d in ring)
            {
                if ((Word(cell + d) & 0x800) == 0) continue;
                if ((Word(cell + d + d) & 0x400) != 0) continue;
                for (int j = 0; j < GameState.PartySize; j++)
                {
                    var p = g.Party[j];
                    if (p == null || (p.Status & CannotAct) != 0) continue;
                    bool spots = p.Race == RaceElf ? Dice.Roll(g.Random, 1, 6, 0, 0) == 1
                               : p.Race == RaceDwarf && Dice.Roll(g.Random, 1, 6, 0, 0) <= 4;
                    if (spots)
                    {
                        g.Events.Post(GameEventKind.PartySays, SpottedLine, j);
                        break;
                    }
                }
                break;
            }
        }

        /// <summary>
        /// The step for distance <paramref name="dist"/> (16.16) in direction <paramref name="ang"/> degrees: the sine and
        /// cosine of the angle times the distance, a distance in 0xB000 to 0xFFFF capped to 0xAFFF (just below a cell);
        /// in step movement one of eight whole-cell steps by 45-degree sector. The angle wraps once.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/party/move.c", "move_step_vector")]
        public static void StepVector(GameState g, int dist, int ang, out int colStep, out int rowStep)
        {
            if (ang >= 360) ang -= 360;
            if (ang < 0) ang += 360;
            if (!g.StepMovement)
            {
                if (dist >= 0xB000 && dist <= 0xFFFF) dist = 0xAFFF;
                rowStep = FixedMath.MulTrig(dist, g.View.Sine[ang + 90]);
                colStep = -FixedMath.MulTrig(dist, g.View.Sine[ang]);
                return;
            }
            switch (ang / 45)
            {
                case 0: rowStep = 0x10000; colStep = 0; break;
                case 1: rowStep = 0x10000; colStep = -0x10000; break;
                case 2: rowStep = 0; colStep = -0x10000; break;
                case 3: rowStep = -0x10000; colStep = -0x10000; break;
                case 4: rowStep = -0x10000; colStep = 0; break;
                case 5: rowStep = -0x10000; colStep = 0x10000; break;
                case 6: rowStep = 0; colStep = 0x10000; break;
                default: rowStep = 0x10000; colStep = 0x10000; break;
            }
        }

        /// <summary>Moves the party by <paramref name="dist"/> in direction <paramref name="ang"/> degrees.</summary>
        [PortedFrom("revenloft-re", "src/game/party/move.c", "party_move_dir")]
        public static IEnumerable<Request> MoveDir(GameState g, int ang, int dist)
        {
            StepVector(g, dist, ang, out int colStep, out int rowStep);
            yield return Request.Call(Move(g, rowStep, colStep));
        }

        /// <summary>
        /// The frame's motion: the turn value goes into an accumulator and the party turns by its whole twentieths (in
        /// step movement by 90 degrees either way); then it walks forward (forward &lt; 0, 0x96 per unit) or back
        /// (forward &gt; 0, 0x64 per unit, at the facing + 180), or sidesteps (strafe: forward becomes the strafe's size and the
        /// angle the facing ∓ 90).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/party/move.c", "party_motion_update")]
        [OriginalBug("B108", "going forward took only the low 16 bits of the speed, and the facing wrapped only once", "the full speed; the facing modulo 360", "src/game/party/move.c:687")]
        [OriginalBugKept("B107", "Thomas, 10.12.2026: first as the original, check later; a sidestep overwrites the forward value with the strafe's size and walks the back branch at angle + 180 with 0x64, so a positive strafe walks at facing - 90 and forward walks 1.5 times as far",
                         "src/game/party/move.c:680")]
        public static IEnumerable<Request> MotionUpdate(GameState g)
        {
            var m = g.Motion;
            m.TurnAccum += m.Turn;
            int turn = m.TurnAccum / 20;
            m.TurnAccum -= turn * 20;
            if (g.StepMovement) turn = Math.Sign(turn) * 90;
            g.Facing = ((g.Facing - turn) % 360 + 360) % 360;      // B108: the original wrapped once
            int ang = g.Facing;
            if (m.Strafe != 0)
            {
                m.Forward = FixedMath.Abs(m.Strafe);
                ang += m.Strafe < 0 ? -90 : 90;
                if (ang >= 360) ang -= 360;
                if (ang < 0) ang += 360;
            }
            if (m.Forward < 0)
                yield return Request.Call(MoveDir(g, ang, 0x96 * -m.Forward));      // B108: the original took (short)-forward
            else if (m.Forward > 0)
            {
                int back = ang + 180;
                if (back >= 360) back -= 360;
                yield return Request.Call(MoveDir(g, back, 0x64 * m.Forward));
            }
        }
    }
}
