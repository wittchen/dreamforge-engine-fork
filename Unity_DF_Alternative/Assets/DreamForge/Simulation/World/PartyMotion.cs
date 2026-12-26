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

        /// <summary>The game's answer for a solid wall the party goes through (<see cref="IStoryHooks.TouchWall"/>): its cell does not block, the others are tested on.</summary>
        public const int WallLetsThrough = 3;

        /// <summary>The middle of a cell's 16.16 range.</summary>
        public const int CellCentre = 0x8000;

        /// <summary>
        /// Whether the point (<paramref name="row"/>, <paramref name="col"/>) lies within reach of a figure present in the
        /// level (not figure <paramref name="skip"/>; -1 skips none): inside the square of half side radius +
        /// <see cref="WorldNumbers.FigureMargin"/> around it.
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
                if (m.Absent || m.Dead) continue;
                var type = g.TypeNumbered(m.Type);
                if (!InSquare(row, col, m.Row, m.Col, Reach(g, type, skip) + g.Numbers.FigureMargin)) continue;
                if (skip == MoverParty && !SharesHeight(g, m.Raise, type.Height)) continue;
                return true;
            }
            return false;
        }

        // A figure's half side as mover <paramref name="who"/> meets it: other figures come closer in some games.
        static int Reach(GameState g, MonsterType type, int who) => who >= 0 && who < MoverMissile ? type.Radius / g.Numbers.FigureCrowding : type.Radius;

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
                if (m.Absent || m.Dead) continue;
                if (InSquare(row, col, m.Row, m.Col, Reach(g, type, skip)) && (skip != MoverParty || SharesHeight(g, m.Raise, type.Height))) return true;
            }
            return false;
        }

        /// <summary>Whether the point lies within 0x8FA0 (about 0.56 cell) of the party on both axes.</summary>
        [PortedFrom("revenloft-re", "src/game/party/move.c", "move_point_near_party")]
        public static bool PointNearParty(GameState g, int row, int col) => InSquare(row, col, g.PartyY, g.PartyX, 0x8FA0);

        /// <summary>
        /// Whether something <paramref name="raise"/> above the floor with a body of <paramref name="body"/> is at the
        /// party's height: one of the two spans has an end inside the other. Always so in a game without heights.
        /// </summary>
        [PortedFrom("menzo-code2", "0x00039624")]
        [OriginalBug("DF-E200", "two equal spans (a body as high as the party's, both on the floor) did not count as meeting", "they meet; no figure type of the game has that body", "0x00039624")]
        public static bool SharesHeight(GameState g, int raise, int body)
        {
            if (g.PartyHeight == 0 || g.Numbers.FullHeightBody > 0 && body >= g.Numbers.FullHeightBody) return true;
            int top = g.PartyHeight - g.Numbers.HeightOnFloor, bottom = top - g.Numbers.PartyBody, itsTop = raise, itsBottom = raise - body;
            bool Within(int v, int lo, int hi) => v > lo && v < hi;
            return top == itsTop && bottom == itsBottom
                || Within(itsTop, bottom, top) || Within(itsBottom, bottom, top) || Within(top, itsBottom, itsTop) || Within(bottom, itsBottom, itsTop);
        }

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
        /// ghost type passes the first fixture it touches. <paramref name="onto"/> does not block (<see cref="OntoABar"/>).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/party/move.c", "move_fixture_blocks")]
        [NotOriginal(NotOriginalKind.Addition, "the special fixture types of the party (0x54 moving it to another level, 0x7a the finale) are the game's, asked through IStoryHooks.FixtureTouched; without story rules every solid fixture blocks the party")]
        public static IEnumerable<Request> FixtureBlocks(GameState g, int row, int col, int who, Out<int> result, PlacedObject onto = null)
        {
            var fixtures = g.Here.Fixtures;
            for (int i = 0; i < fixtures.Count; i++)
            {
                var f = fixtures[i];
                int radius = f.Type < g.FixtureRadius.Length ? g.FixtureRadius[f.Type] & 0xFFFF : 0;
                if (radius <= 1 || f == onto) continue;
                if (!InSquare(row, col, f.Row, f.Col, radius)) continue;
                if (who == MoverParty)
                {
                    if (!SharesHeight(g, f.Raise, f.Type < g.FixtureHeight.Length ? g.FixtureHeight[f.Type] : 0)) continue;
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
        [OriginalBugKept("B110", "Thomas, 10.12.2026: kept as the original (count over the 32 levels in docs/formats/levels.md); a door cell with a teleporter record never blocks whatever the door's state, and a figure that opens a door passes it in the same call; a cell without a record: DF-E736",
                         "src/game/party/move.c:418")]
        [OriginalBug("DF-E736", "a leaf without a record on a passable wall was drawn closed and let the party through; both of them (Strahd, level 15) stand in the outer wall at the map's edge, so the party walked out of the map",
                     "the owner, 24.12.2026: such a leaf stays closed and blocks, like every other fixed leaf", "src/game/party/move.c:418")]
        [OriginalBug("DF-E260", "Menzoberranzan tested only the cell's index, so past the map's sides the neighbouring row counted and past its first and last row nothing did: " +
                                "over a passable cell at the edge (level 4) the party walked out of the map",
                     "the end of the map stops everyone", "0x00043664")]
        public static IEnumerable<Request> CanStandAt(GameState g, int row, int col, int who, Out<int> result, PlacedObject onto = null)
        {
            var here = g.Here;
            var lv = here.Data;
            int w = lv.Width, h = lv.Height;
            int rowLo = (row - 0x5800) >> 16, colLo = (col - 0x5800) >> 16;
            int rowHi = (row + 0x5800) >> 16, colHi = (col + 0x5800) >> 16;
            int last = -1;
            bool blocked = false, passableOnly = Array.IndexOf(g.Numbers.PassableOnlyLevels, g.Level) >= 0;
            CellRecord marker = null;
            for (int i = colLo; i <= colHi; i++)
            {
                for (int j = rowLo; j <= rowHi; j++)
                {
                    if (g.PartyTeleported) continue;
                    int cell = w * j + i;
                    if (j < 0 || j >= h || i < 0 || i >= w)
                    {
                        if (g.Numbers.MapEndBlocks) blocked = true;
                        continue;
                    }
                    if (last != cell)
                    {
                        last = cell;
                        marker = here.Objects.Find(i, j);
                    }
                    int word = lv.WordAt(cell);
                    if (passableOnly && (word & 0x1000) == 0) blocked = true;
                    if ((word & 0x80) != 0)
                    {
                        int door = here.Objects.DoorState(i, j);
                        if (door != 0 && marker != null && !here.Objects.IsExit(marker))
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
                    if (who != MoverParty && !g.Numbers.FiguresOnPassableCells)
                    {
                        if ((word & 0x800) == 0 || (word & 0x200) == 0 || !g.Numbers.FiguresOnSeeThroughMarks) blocked = true;
                        continue;
                    }
                    if ((word & 0x800) == 0)
                    {
                        if ((word & 0x1000) == 0)
                        {
                            if (who == MoverParty && g.Story != null)
                            {
                                var moved = new Out<int>();
                                yield return Request.Call(g.Story.TouchWall(word & 0x3F, moved));
                                if (moved.Value == WallLetsThrough) continue;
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
                            else if (g.Numbers.PassageTouched != null && (here.Objects.IsExit(marker) || marker.Kind == lv.Layout.PitKind))
                            {
                                if (who != MoverParty)
                                {
                                    blocked = true;
                                    continue;
                                }
                                var passes = new Out<int>();
                                yield return Request.Call(g.Numbers.PassageTouched(g, i, j, marker, passes));
                                if (passes.Value == 2)
                                {
                                    g.PartyTeleported = true;
                                    result.Value = 1;
                                    yield break;
                                }
                                if (passes.Value == 0) blocked = true;
                            }
                            else switch (marker.Kind)
                            {
                                case var _ when here.Objects.IsExit(marker):
                                    if (who == MoverMissile || g.Numbers.ExitsNeedEnabled && !marker.Enabled) blocked = true;
                                    else if (who == MoverParty)
                                    {
                                        yield return Request.Call(TakeExit(g, i, j, marker));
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
                        else if (DoorLeaves.KindAt(here.Objects, i, j) == LeafKind.FixedPassable) blocked = true;   // DF-E736
                    }
                    else if (who != MoverParty) blocked = true;
                }
            }
            if (who != MoverProbe)
            {
                if ((who != MoverParty || g.Numbers.FiguresFight) && HitsMonster(g, row, col, who))
                {
                    result.Value = 0;
                    yield break;
                }
                if (who != MoverMissile)
                {
                    var fixture = new Out<int>();
                    yield return Request.Call(FixtureBlocks(g, row, col, who, fixture, onto));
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

        /// <summary>The marked cell the party stands on gets its wall back before the level is left.</summary>
        [PortedFrom("menzo-code2", "0x00043bdc")]
        [OriginalBug("DF-E201", "leaving a level from a marked cell left the cell without its wall there for good", "the wall is put back before the level is left", "0x00043bdc")]
        static void RestoreMark(GameState g)
        {
            var m = g.Motion;
            var lv = g.Here?.Data;
            if (lv == null || m.LastRow < 0 || m.LastCol < 0 || m.LastCol >= lv.Width || m.LastRow >= lv.Height) return;
            int cell = lv.Width * m.LastRow + m.LastCol;
            if ((lv.WordAt(cell) & 0x800) != 0) lv.SetWordAt(cell, (lv.WordAt(cell) & ~0x3F) | (m.SavedCellWord & 0x3F));
        }

        /// <summary>The party leaves for the world map, which the main loop shows next (an exit there, a scene of the story that ends with it).</summary>
        [PortedFrom("menzo-code2", "0x00043458, 0x0002d6ec")]
        public static void ToWorldMap(GameState g)
        {
            ThrownItems.ReturnToThrowers(g);
            RestoreMark(g);
            g.WorldMapPending = true;
        }

        /// <summary>
        /// The exit <paramref name="exit"/> of cell (<paramref name="col"/>, <paramref name="row"/>) sends the party where its
        /// record says. An exit to the game's world map level only asks for the map (<see cref="GameState.WorldMapPending"/>),
        /// which the main loop shows; the party stays where it is until it travels.
        /// </summary>
        [PortedFrom("menzo-code2", "0x00043458, 0x0002d6ec")]
        static IEnumerable<Request> TakeExit(GameState g, int col, int row, CellRecord exit)
        {
            var to = ExitDestination.Of(exit, g.Here.Data.Layout.ExitTarget);
            if (g.Numbers.WorldMapLevel >= 0 && to.Level == g.Numbers.WorldMapLevel)
            {
                ToWorldMap(g);
                return Array.Empty<Request>();
            }
            return Teleport(g, col, row, to.X, to.Y, to.Turn, to.Level, exit.ClickRow != 0 && !g.Numbers.ExitHeights);
        }

        /// <summary>
        /// Teleports the party from cell (<paramref name="fromCol"/>, <paramref name="fromRow"/>) to the middle of cell
        /// (<paramref name="toCol"/>, <paramref name="toRow"/>) of level <paramref name="level"/>, turning it by
        /// <paramref name="turns"/> × 45 degrees; figures of the arrival area of a type the level brings back are moved
        /// away (<see cref="CombatRules.RespawnRandomCell"/>); in a game with heights the party arrives in another level one
        /// body above the floor when <paramref name="high"/>; then the game's companions who leave there leave, and the teleport sound (effect 7) plays when the
        /// teleporter was an exit gate or the level stayed. With <paramref name="keepMusic"/> the music plays on in the other level.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/party/move.c", "party_teleport")]
        [OriginalBug("DF-E211", "after an exit the cell left was still the old level's, so the first step in the new level left the cell with the same numbers there: " +
                                "its leaving script could run and a marked cell there got a foreign wall",
                     "after a change of level there is no previous cell (M)", "0x00043bdc")]
        public static IEnumerable<Request> Teleport(GameState g, int fromCol, int fromRow, int toCol, int toRow, int turns, int level, bool high = false, bool keepMusic = false)
        {
            bool sound = CellHasExitGate(g, fromCol, fromRow);
            int oldLevel = g.Level;
            g.PartyX = toCol << 16 | CellCentre;
            g.PartyY = toRow << 16 | CellCentre;
            g.Facing += turns * 45;
            while (g.Facing >= 360) g.Facing -= 360;
            g.SetFacing(g.Facing);
            if (level != oldLevel)
            {
                if (g.Numbers.LevelChangeEndsStep) RestoreMark(g);
                g.Story?.Leaving(oldLevel, level);
            }
            yield return Request.Call(LevelEntry.Enter(g, level, keepMusic));
            if (level != oldLevel && g.Numbers.LevelChangeEndsStep) ForgetCell(g);
            if (level != oldLevel && high && g.PartyHeight != 0) g.PartyHeight = g.Numbers.HeightOnFloor + g.Numbers.PartyBody;
            var here = g.Here;
            if (here == null) yield break;
            var respawn = here.Data.Header.RespawnTypes;
            for (int i = 0; i < here.Monsters.Count; i++)
            {
                var m = here.Monsters[i];
                if (m.Absent || m.Dead) continue;
                if (g.Numbers.ArrivalKills)
                {
                    if (Array.IndexOf(g.Numbers.ArrivalSpares, m.Type) >= 0) continue;
                    if (!InSquare(g.PartyY, g.PartyX, m.Row, m.Col, g.TypeNumbered(m.Type).Radius)) continue;
                    if (Array.IndexOf(g.Numbers.ArrivalRemoves, m.Type) >= 0) FigureWalk.Leave(g, i);
                    else
                    {
                        FigureWalk.Die(g, i);
                        if (g.Numbers.ArrivalClears != 0)
                        {
                            m.Hp = 0;
                            m.Flags &= ~g.Numbers.ArrivalClears;
                        }
                    }
                    continue;
                }
                if (!InSquare(g.PartyY, g.PartyX, m.Row, m.Col, g.TypeNumbered(m.Type).Radius * 2)) continue;
                for (int slot = 0; slot < 3; slot++)
                    if (m.Type == respawn[slot] && CombatRules.RespawnRandomCell(g, i)) break;
            }
            if (oldLevel == g.Level) sound = true;
            if (g.Story != null) yield return Request.Call(g.Story.Teleported(oldLevel));
            if (sound && g.Numbers.TeleportSound >= 0) SoundQueue.Queue(g, g.Numbers.TeleportSound, SoundQueue.FullVolume, 1, 1);     // snd_sfx_queue(7, 0xff, 1, 1)
        }

        /// <summary>The party has no previous cell: its next step leaves none and enters the one it comes to stand on.</summary>
        public static void ForgetCell(GameState g) => g.Motion.LastRow = g.Motion.LastCol = -1;

        /// <summary>The teleport's sound effect.</summary>
        public const int TeleportSound = 7;

        /// <summary>A fixture of the exit gate type (0xad) stands on cell (<paramref name="col"/>, <paramref name="row"/>).</summary>
        [PortedFrom("revenloft-re", "src/game/party/move.c", "move_cell_has_exit_gate")]
        static bool CellHasExitGate(GameState g, int col, int row)
        {
            if (g.Here == null) return false;
            foreach (var f in g.Here.Fixtures)
                if (f.Type == g.Numbers.ExitGateFixture && f.Col >> 16 == col && f.Row >> 16 == row) return true;
            return false;
        }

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
        public static IEnumerable<Request> Move(GameState g, int dRow, int dCol, PlacedObject onto = null)
        {
            var m = g.Motion;
            m.PreviousY = g.PartyY;
            m.PreviousX = g.PartyX;
            int oldRow = g.PartyY, oldCol = g.PartyX;
            g.PartyY = oldRow + dRow;
            g.PartyX = oldCol + dCol;
            g.PartyTeleported = false;
            int oldLevel = g.Level;
            var ok = new Out<int>();
            yield return Request.Call(CanStandAt(g, g.PartyY, g.PartyX, MoverParty, ok, onto));
            if (ok.Value == 0 && !g.PartyTeleported)
            {
                g.PartyY = oldRow + dRow;
                g.PartyX = oldCol;
                yield return Request.Call(CanStandAt(g, g.PartyY, g.PartyX, MoverParty, ok, onto));
                if (ok.Value == 0 && !g.PartyTeleported)
                {
                    g.PartyY = oldRow;
                    g.PartyX = oldCol + dCol;
                    yield return Request.Call(CanStandAt(g, g.PartyY, g.PartyX, MoverParty, ok, onto));
                    if (ok.Value == 0 && !g.PartyTeleported)
                    {
                        g.PartyY = oldRow;
                        g.PartyX = oldCol;
                    }
                }
            }
            int row = (short)(g.PartyY >> 16), col = (short)(g.PartyX >> 16);
            if (g.Here == null || g.WorldMapPending) { g.PartyTeleported = false; yield break; }
            if (row != m.LastRow || col != m.LastCol)
            {
                var lv = g.Here.Data;
                yield return Request.Call(SpotSecretDoor(g, lv.Width * row + col));
                if (g.Story != null) yield return Request.Call(g.Story.CellEntered());
                if (m.LastRow != -1 && !(g.Level != oldLevel && g.Numbers.LevelChangeEndsStep))
                {
                    int cell = lv.Width * m.LastRow + m.LastCol;
                    if ((uint)cell < (uint)lv.Cells.Length && (lv.WordAt(cell) & 0x800) != 0)
                    {
                        lv.SetWordAt(cell, (lv.WordAt(cell) & ~0x3F) | (m.SavedCellWord & 0x3F));
                        MarkedCellSound(g, lv.WordAt(cell));
                    }
                    if (!g.PartyTeleported)
                    {
                        var left = g.Here.Objects.Find(m.LastCol, m.LastRow);
                        if (left != null && left.Enabled)
                        {
                            if (left.Kind == CellObjects.KindMarker)
                            {
                                yield return Request.Call(TriggerScripts.Run(g, left.Trigger2));
                                // the script took the party away: the cell it was about to enter is no longer its own
                                if (g.WorldMapPending || g.Level != oldLevel && g.Numbers.LevelChangeEndsStep) { g.PartyTeleported = false; yield break; }
                            }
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
                    MarkedCellSound(g, lv.WordAt(entered));
                    m.SavedCellWord = lv.WordAt(entered) & 0x3F;
                    lv.SetWordAt(entered, lv.WordAt(entered) & ~0x3F);
                }
                var marker = g.Here.Objects.Find(col, row);
                if (g.Numbers.CellEntered != null) yield return Request.Call(g.Numbers.CellEntered(g, col, row, marker));
                else if (marker != null)
                {
                    if (marker.Kind == CellObjects.KindMarker)
                    {
                        if (marker.Enabled) yield return Request.Call(TriggerScripts.Run(g, marker.Trigger));
                    }
                    else if (g.Here.Objects.IsExit(marker))
                    {
                        if (marker.Enabled || !g.Numbers.ExitsNeedEnabled) yield return Request.Call(TakeExit(g, col, row, marker));
                    }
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
        static void MarkedCellSound(GameState g, int word)
        {
            if (IsPlainMark(g, word) || g.Numbers.MarkedCellSound < 0) return;
            SoundQueue.Queue(g, g.WorldSoundBase + g.Numbers.MarkedCellSound, SoundQueue.FullVolume, 1, 4);     // snd_sfx_queue(base + 10, 0xff, 1, 4)
        }

        // A marked cell that is see-through as well, in a game where that is no secret door.
        static bool IsPlainMark(GameState g, int word) => g.Numbers.SeeThroughMarksArePlain && (word & 0x200) != 0;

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
        [NotOriginal(NotOriginalKind.Addition, "a cell outside the map counts as not marked and not seen (the original read its map buffer there); an empty party slot is skipped")]
        public static IEnumerable<Request> SpotSecretDoor(GameState g, int cell)
        {
            var lv = g.Here.Data;
            int w = lv.Width;
            int[] ring = { -1, 1, -w, w, w - 1, w + 1, -1 - w, 1 - w };     // g_cell_ring1
            int Word(int c) => (uint)c < (uint)lv.Cells.Length ? lv.WordAt(c) : 0;
            foreach (int d in ring)
            {
                if ((Word(cell + d) & 0x800) == 0 || IsPlainMark(g, Word(cell + d))) continue;
                if ((Word(cell + d + d) & 0x400) != 0) continue;
                for (int j = 0; j < GameState.PartySize; j++)
                {
                    var p = g.Party[j];
                    if (p == null || (p.Status & CannotAct) != 0) continue;
                    bool spots = p.Race == RaceElf ? Dice.Roll(g.Random, 1, 6, 0, 0) == 1
                               : p.Race == RaceDwarf && Dice.Roll(g.Random, 1, 6, 0, 0) <= 4;
                    if (spots)
                    {
                        yield return Request.Call(PartySay.Say(g, j, g.Numbers.SpottedLine));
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
        /// angle the facing ∓ 90). While two keys walk (<see cref="MotionState.BothAxes"/>) it does both in every game, the
        /// sidestep first (<see cref="SlantSteps"/>).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/party/move.c", "party_motion_update")]
        [OriginalBug("B108", "going forward took only the low 16 bits of the speed, and the facing wrapped only once", "the full speed; the facing modulo 360", "src/game/party/move.c:687")]
        [OriginalBugKept("B107", "Thomas, 10.12.2026: first as the original, check later; a sidestep overwrites the forward value with the strafe's size and walks the back branch at angle + 180 with 0x64, so a positive strafe walks at facing - 90 and forward walks 1.5 times as far. " +
                         "Two keys held together take both steps instead (the owner, 24.12.2026)",
                         "src/game/party/move.c:680")]
        [NotOriginal(NotOriginalKind.Addition, "the owner, 24.12.2026: two keys held together walk at a slant, no faster than straight on; the original walks by one key")]
        public static IEnumerable<Request> MotionUpdate(GameState g)
        {
            var m = g.Motion;
            m.TurnAccum += m.Turn;
            int turn = m.TurnAccum / 20;
            m.TurnAccum -= turn * 20;
            if (g.StepMovement) turn = Math.Sign(turn) * 90;
            g.Facing = ((g.Facing - turn) % 360 + 360) % 360;      // B108: the original wrapped once
            int ang = g.Facing;
            if (m.BothAxes)
            {
                SlantSteps(m, out int along, out int across);
                if (across != 0)
                {
                    var (level, y, x) = (g.Level, g.PartyY, g.PartyX);
                    StepVector(g, Math.Abs(across), (ang + (across < 0 ? 90 : 270)) % 360, out int colStep, out int rowStep);
                    yield return Request.Call(Move(g, rowStep, colStep));
                    // an exit took it: no step forward from the place it was put to
                    if (g.Level != level || g.PartyY != y && g.PartyY != y + rowStep || g.PartyX != x && g.PartyX != x + colStep) yield break;
                }
                if (g.WorldMapPending || g.Here == null) yield break;     // it left for the world map: no step forward from the old place
                if (along != 0) yield return Request.Call(MoveDir(g, (ang + (along < 0 ? 0 : 180)) % 360, Math.Abs(along)));
                yield break;
            }
            if (m.Strafe != 0 && g.Numbers.StrafeAndForward)
            {
                yield return Request.Call(MoveDir(g, (ang + (m.Strafe < 0 ? 90 : 270)) % 360, 0x64 * FixedMath.Abs(m.Strafe)));
                if (g.WorldMapPending) yield break;     // it left for the world map: no step forward from the old place
            }
            else if (m.Strafe != 0)
            {
                m.Forward = FixedMath.Abs(m.Strafe);
                ang += m.Strafe < 0 ? -90 : 90;
                if (ang >= 360) ang -= 360;
                if (ang < 0) ang += 360;
            }
            if (m.Forward < 0)
            {
                bool over = g.Style != PlayStyle.Original && (g.StepMovement || m.Forward == -PartyDrive.AtPace(g, PartyDrive.FullForward));
                var from = (g.Level, g.PartyY, g.PartyX);
                yield return Request.Call(MoveDir(g, ang, 0x96 * -m.Forward));      // B108: the original took (short)-forward
                if (over && g.Here != null && !g.WorldMapPending && from == (g.Level, g.PartyY, g.PartyX))
                    yield return Request.Call(g.StepMovement ? OntoABar(g, ang) : OverABar(g, ang));
            }
            else if (m.Forward > 0)
            {
                int back = ang + 180;
                if (back >= 360) back -= 360;
                yield return Request.Call(MoveDir(g, back, 0x64 * m.Forward));
            }
        }

        /// <summary>
        /// The party, stopped by a fixture that leaves no way round it (it fills a passage, or stands in or right behind a doorway), steps over it when it is no wider than the
        /// original's step at full speed (<see cref="LongestStep"/>), and up to it first where that step would not reach behind
        /// it: only the end of a step is tested, and M and P have passages, on the way of their stories too, that are open to
        /// a running party alone. The slower walk's own step is too short for them.
        /// </summary>
        [NotOriginal(NotOriginalKind.Addition, "the owner's slower walk (25.12.2026) must reach what the original's reaches; where there is a way round the fixture the party walks it")]
        [OriginalBug("DF-E744", "the fork's find: in Menzoberranzan's level 0xd the party did not get back south over the one thing at (45, 7). The original stops a party there whose steps end badly; the slower walk stopped each one, " +
                                "for the slit of 0.013 cells between the two things behind it counted as a way round them, and the two before it, which overlap, were taken for one",
                     "Thomas, 26.12.2026: fixed, but not in PlayStyle.Original: a slit narrower than LeastWay is no way, and a fixture that overlaps the first is stepped over with it", "0x00043664; src/game/party/move.c, move_fixture_blocks")]
        static IEnumerable<Request> OverABar(GameState g, int ang)
        {
            StepVector(g, 0x96 * PartyDrive.AtPace(g, PartyDrive.FullForward), ang, out int col, out int row);
            bool rows = Math.Abs(row) >= Math.Abs(col);
            int sense = Math.Sign(rows ? row : col);
            var bar = Ahead(Math.Abs(rows ? row : col));
            if (bar == null) yield break;
            int before = MiddleOf(bar) - Beside(bar), behind = MiddleOf(bar) + Beside(bar);
            var other = Ahead(behind);      // it overlaps the first and ends a little farther
            if (other != null) behind = MiddleOf(other) + Beside(other);
            if (behind - before > LongestStep || Ahead(behind) != null) yield break;
            if (WayPast(bar, 1) || WayPast(bar, -1) || other != null && (WayPast(other, 1) || WayPast(other, -1))) yield break;
            int step = behind <= LongestStep ? behind : before;
            if (HitsMonster(g, g.PartyY + (rows ? sense * step / 2 : 0), g.PartyX + (rows ? 0 : sense * step / 2), MoverParty)) yield break;     // the step tests its end alone
            yield return Request.Call(Move(g, rows ? sense * step : 0, rows ? 0 : sense * step));

            // Just past its edge, from its middle; and how far ahead of the party that is.
            int Beside(PlacedObject f) => (g.FixtureRadius[f.Type] & 0xFFFF) + 1;
            int MiddleOf(PlacedObject f) => sense * (rows ? f.Row - g.PartyY : f.Col - g.PartyX);
            PlacedObject Ahead(int far) => SolidAt(g, g.PartyY + (rows ? sense * far : 0), g.PartyX + (rows ? 0 : sense * far));
            // Room on that side of the fixture, LeastWay wide, where the party stands, beside the fixture and behind it.
            bool WayPast(PlacedObject f, int side) => LaneAt(f, side * Beside(f)) && LaneAt(f, side * (Beside(f) + LeastWay));
            bool LaneAt(PlacedObject f, int side) => RoomBeside(f, side, 0) && RoomBeside(f, side, MiddleOf(f)) && RoomBeside(f, side, MiddleOf(f) + Beside(f));
            bool RoomBeside(PlacedObject f, int side, int ahead) => rows ? RoomAt(g, g.PartyY + sense * ahead, f.Col + side) : RoomAt(g, f.Row + side, g.PartyX + sense * ahead);
        }

        /// <summary>
        /// <see cref="OverABar"/> in step movement: the party steps onto the fixture on the cell ahead, no wider than there, and with its next step off it again,
        /// when no row of cells leads past it. Each step is one cell and asks everything else as ever: walls, doors, figures, the cell's record.
        /// </summary>
        [OriginalBug("DF-E740", "the fork's find, from players' reports: in step movement a fixture on the middle of a passage's cell stopped the party for good, for it never stands beside it; " +
                                "so the chest in Stone Prophet's level 0x17 (29, 1) and the one thing in Menzoberranzan's level 0xd (45, 7) barred the way of the story",
                     "Thomas, 26.12.2026: fixed, but not in PlayStyle.Original: the party steps onto it and on", "0x0004f038, 0x00043664; src/game/party/move.c, move_fixture_blocks")]
        static IEnumerable<Request> OntoABar(GameState g, int ang)
        {
            StepVector(g, 0, ang, out int col, out int row);
            int y = g.PartyY, x = g.PartyX;
            var bar = SolidAt(g, y + row, x + col);
            if (bar == null || row != 0 && col != 0 || 2 * ((g.FixtureRadius[bar.Type] & 0xFFFF) + 1) > LongestStep) yield break;
            if (Walled(1) || Walled(2) || SolidAt(g, y + 2 * row, x + 2 * col) != null || WayPast(1) || WayPast(-1)) yield break;
            yield return Request.Call(Move(g, row, col, bar));

            // A wall nobody walks through, or the end of the map, so many cells ahead.
            bool Walled(int ahead)
            {
                var lv = g.Here.Data;
                int cx = (x + ahead * col) >> 16, cy = (y + ahead * row) >> 16;
                return cx < 0 || cy < 0 || cx >= lv.Width || cy >= lv.Height || !lv.At(cx, cy).IsOpen && !lv.At(cx, cy).Passable && !lv.At(cx, cy).Illusion;
            }
            // Room on the three cells of the row beside the party's, the fixture's and the one behind it.
            bool WayPast(int side)
            {
                for (int k = 0; k <= 2; k++)
                    if (!RoomAt(g, y + k * row + side * col, x + k * col + side * row)) return false;
                return true;
            }
        }

        // The fixture whose square holds the point at the party's height, without asking the game (FixtureBlocks); null for none.
        static PlacedObject SolidAt(GameState g, int row, int col)
        {
            foreach (var f in g.Here.Fixtures)
            {
                int radius = f.Type < g.FixtureRadius.Length ? g.FixtureRadius[f.Type] & 0xFFFF : 0;
                if (radius > 1 && InSquare(row, col, f.Row, f.Col, radius) && SharesHeight(g, f.Raise, f.Type < g.FixtureHeight.Length ? g.FixtureHeight[f.Type] : 0)) return f;
            }
            return null;
        }

        // Whether neither a wall nor a fixture keeps the party from the point.
        static bool RoomAt(GameState g, int row, int col)
        {
            var lv = g.Here.Data;
            for (int y = (row - 0x5800) >> 16; y <= (row + 0x5800) >> 16; y++)
                for (int x = (col - 0x5800) >> 16; x <= (col + 0x5800) >> 16; x++)
                    if (x < 0 || y < 0 || x >= lv.Width || y >= lv.Height || !lv.At(x, y).IsOpen && !lv.At(x, y).Passable) return false;
            return SolidAt(g, row, col) == null;
        }

        /// <summary>The longest step of a walk without step movement, just below 0.69 cells (<see cref="StepVector"/>).</summary>
        const int LongestStep = 0xAFFF;

        /// <summary>The least width of a way round a fixture, 1/64 cell: nobody steers into less (<see cref="OverABar"/>).</summary>
        const int LeastWay = 0x400;

        /// <summary>The most the sidestep's addition (<see cref="MotionState.Slant"/>) changes in a frame, an eighth of a cell: a slant comes and goes about as fast as the step forward brakes; at the player's walking pace as that is.</summary>
        const int SlantRate = 0x2000;

        /// <summary>
        /// The sidestep's addition for this frame, after the axes' speeds are set: while a key for the sidestep to
        /// <paramref name="side"/> (-1 left, 1 right) is held beside one for forward or back it grows until the sidestep is
        /// as long as the step forward or back, so the party walks at 45 degrees; with <paramref name="side"/> 0 it goes back to nothing.
        /// </summary>
        [NotOriginal(NotOriginalKind.Addition, "the owner, 24.12.2026: walking at a slant leads exactly between ahead and aside; the original's sidestep has little more than a third of the speed forward")]
        public static void SteerSlant(GameState g, int side)
        {
            var m = g.Motion;
            int rate = PartyDrive.AtPace(g, SlantRate);
            int along = Math.Abs(StepAlong(m)), own = 0x64 * m.Strafe;
            int wanted = side == 0 ? 0 : side * Math.Max(along, Math.Abs(own)) - own;
            m.Slant += Math.Max(-rate, Math.Min(rate, wanted - m.Slant));
        }

        /// <summary>
        /// The two steps of a frame at a slant, forward (below 0) or back and to the left (below 0) or right: together as
        /// long as the longer of the two the axes would take alone, without the sidestep's addition.
        /// </summary>
        [NotOriginal(NotOriginalKind.Addition, "walking at a slant is no faster than straight on; in the original two steps in one frame add up")]
        static void SlantSteps(MotionState m, out int along, out int across)
        {
            int own = 0x64 * m.Strafe;
            along = StepAlong(m);
            across = Math.Max(-LongestStep, Math.Min(LongestStep, own + m.Slant));
            if (along == 0 && across == 0) return;
            double share = Math.Max(Math.Abs(along), Math.Min(Math.Abs(own), LongestStep)) / Math.Sqrt((double)along * along + (double)across * across);
            along = (int)(along * share);
            across = (int)(across * share);
        }

        // The step forward (below 0) or back the forward value gives by itself.
        static int StepAlong(MotionState m) => m.Forward < 0 ? -Math.Min(0x96 * -m.Forward, LongestStep) : Math.Min(0x64 * m.Forward, LongestStep);
    }
}
