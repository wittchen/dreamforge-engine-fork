// SPDX-License-Identifier: GPL-3.0-only
// The figures' behaviour (revenloft-re src/game/monster/monster.c, src/game/world/interact.c): thinking, walking,
// fluttering, the game's own walkers, and snapping to the grid in step mode. The world step calls them. None of them
// draws or waits: a figure's attack is only started here (state 1); the world step carries it out.
using System;
using DreamForge.Core;

namespace DreamForge.Simulation
{
    /// <summary>
    /// How a figure type thinks and walks where the original names the type (<see cref="IStoryHooks.FigureRole"/>): the
    /// game's own routines for its special figures.
    /// </summary>
    public enum FigureRole
    {
        /// <summary>Thinks and walks by the general rules (mon_think, mon_move, mon_move_ambient).</summary>
        Plain,
        /// <summary>
        /// Its own think routine (<see cref="Monsters.ThinkStalker"/>): turns to the party, wanders the fixed area in mode 3,
        /// attacks next to the party, shoots from afar; a blocked step puts it in mode 3.
        /// </summary>
        Stalker,
        /// <summary>Thinks only while its cell is in view (<see cref="Monsters.ThinkStatic"/>): now and then an attack, else the next frame.</summary>
        Gazer,
        /// <summary>Walks its row with a plain figure's steps to the end cell of the tables without the map and turns at once.</summary>
        Walker,
        /// <summary>Never turns and never walks.</summary>
        Wall,
        /// <summary>A fluttering figure that stays where it is and is gone after frame 3 in mode 2.</summary>
        Perched,
        /// <summary>M: when step movement begins it stands in the middle of its cell and is never moved aside or away.</summary>
        Rooted,
        /// <summary>M: stands ready to strike after a step too, so it does not growl then.</summary>
        Poised,
        /// <summary>M: growls even without a growl sound of its own (the first of the figures' sounds).</summary>
        Grumbler,
    }

    public static class Monsters
    {
        /// <summary>A figure's step when fluttering: 5/16 cell (STEP_LENGTH).</summary>
        public const int StepLength = 0x5000;
        /// <summary>Within 10 cells (16.16) a figure notices the party (NEAR_DISTANCE).</summary>
        public const int NearDistance = 0xA0000;
        /// <summary>From 13 cells on a hunting figure loses the party (FAR_DISTANCE).</summary>
        public const int FarDistance = 0xD0000;
        /// <summary>Close enough to attack, about 1.3 cells (ATTACK_DISTANCE).</summary>
        public const int AttackDistance = 0x15000;
        /// <summary>A fluttering figure wakes when the party is this many cells away or nearer on both axes.</summary>
        const int WakeCells = 4;
        /// <summary>A blocked figure thinks again this many times before it gives up fleeing.</summary>
        const int MoveTries = 3;
        /// <summary>The map word's in-view bit (CELL_IN_VIEW), set by the ray cast each frame.</summary>
        const int CellInView = 0x40;
        /// <summary>The turn per frame towards a wanted heading, by (heading + 8 - wanted) % 8 (g_monster_turn_step).</summary>
        static readonly int[] TurnStep = { 0, 7, 7, 7, 1, 1, 1, 1 };

        // ------------------------------------------------------------------ headings and the stand test

        /// <summary>
        /// Ranks the four compass headings by how well they lead to a target (<paramref name="colDelta"/>,
        /// <paramref name="rowDelta"/>, 16.16) away: the one along the longer axis 4, then 3, 2, 1; targets on an axis give
        /// 3, 2, 1. Returns the heading of rank 4 - <paramref name="choice"/> (0 the best), or <paramref name="heading"/>
        /// unchanged when none has it; choice 4 is a random heading 0 to 7. The ranks go to <paramref name="ranks"/> (8 bytes) when given.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/monster/monster.c", "mon_pick_heading")]
        [NotOriginal(NotOriginalKind.Addition, "the ranks go to the caller's array instead of the global rank table, which nothing else reads")]
        public static int PickHeading(GameState g, int colDelta, int rowDelta, int heading, int choice, byte[] ranks = null)
        {
            var rank = ranks ?? new byte[8];
            Array.Clear(rank, 0, 8);
            int drow = rowDelta >> 16, dcol = colDelta >> 16;
            int signRow = drow < 0 ? -1 : drow > 0 ? 1 : 0;
            int signCol = dcol < 0 ? -1 : dcol > 0 ? 1 : 0;
            if (dcol == 0)
            {
                if (signRow == -1) { rank[4] = 3; rank[6] = 2; rank[2] = 1; }
                else if (signRow == 1) { rank[0] = 3; rank[6] = 2; rank[2] = 1; }
            }
            else if (drow == 0)
            {
                if (signCol == -1) { rank[6] = 3; rank[4] = 2; rank[0] = 1; }
                else if (signCol == 1) { rank[2] = 3; rank[4] = 2; rank[0] = 1; }
            }
            else if (Math.Abs(dcol) >= Math.Abs(drow))
            {
                if (signCol == -1)
                {
                    rank[6] = 4;
                    if (signRow == signCol) { rank[4] = 3; rank[0] = 2; rank[2] = 1; }
                    else { rank[0] = 3; rank[4] = 2; rank[2] = 1; }
                }
                else
                {
                    rank[2] = 4;
                    if (signRow == -1) { rank[4] = 3; rank[0] = 2; rank[6] = 1; }
                    else { rank[0] = 3; rank[4] = 2; rank[6] = 1; }
                }
            }
            else if (Math.Abs(drow) > Math.Abs(dcol))
            {
                if (signRow == -1)
                {
                    rank[4] = 4;
                    if (signCol == signRow) { rank[6] = 3; rank[2] = 2; rank[0] = 1; }
                    else { rank[2] = 3; rank[6] = 2; rank[0] = 1; }
                }
                else
                {
                    rank[0] = 4;
                    if (signCol == -1) { rank[6] = 3; rank[2] = 2; }
                    else { rank[2] = 3; rank[6] = 2; }
                    rank[4] = 1;
                }
            }
            int wanted = 4 - choice;
            if (wanted != 0)
            {
                for (int dir = 0; dir < 8; dir++)
                    if (rank[dir] == wanted) { heading = dir; break; }
            }
            else heading = Below(g, 8);
            return heading;
        }

        /// <summary>
        /// Whether figure <paramref name="who"/> can stand at (<paramref name="row"/>, <paramref name="col"/>):
        /// move_can_stand_at for a figure, run to its end at once: it never waits (the game's wall rule, teleports and fixtures
        /// that move the party are the party's only), its fixture test is a sub-sequence.
        /// </summary>
        public static bool FigureFits(GameState g, int row, int col, int who)
        {
            var free = new Out<int>();
            var r = new SequenceRunner(PartyMotion.CanStandAt(g, row, col, who, free)).Advance(0, null);
            if (r.Kind != RequestKind.Done) throw new InvalidOperationException("move_can_stand_at waited for a figure");
            return free.Value != 0;
        }

        // ------------------------------------------------------------------ thinking

        /// <summary>
        /// The wandering figure's next frame (six a cycle); when the cycle wraps it stands at a random spot of the fixed
        /// area of the tables (<see cref="CombatTables.WanderRow"/> and the others, random fractions) where it can stand,
        /// and its mode goes back to 0.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/monster/monster.c", "mon_wander_next_target")]
        [OriginalBug("DF-E53", "the fork's find (review N9): the jump sets the figure's row and column but not its cell, which the draw list's sight test, " +
                               "the free-cell test and a gazer's thinking (only while its cell is in view) read, so the figure is drawn or hidden by its old cell until it walks",
                     "the cell follows the jump (Thomas, 18.12.2026: fix)", "src/game/monster/monster.c:92-107")]
        public static void WanderNextTarget(GameState g, PlacedObject m, int index)
        {
            var t = g.Combat;
            int row, col;
            m.Frame = (m.Frame + 1) % 6;
            if (m.Frame != 0) return;
            do
            {
                col = (Below(g, t.WanderCols) + t.WanderCol) << 16;
                col |= Below(g, 0xFFFF);
                row = (Below(g, t.WanderRows) + t.WanderRow) << 16;
                row |= Below(g, 0xFFFF);
            } while (!FigureFits(g, row, col, index));
            m.Top = 0;
            m.Row = row;
            m.Col = col;
            m.Cell = (row >> 16) * g.Here.Data.Width + (col >> 16);   // DF-E53
        }

        /// <summary>
        /// The stalker's thinking: it turns to the party; in mode 3 it wanders (<see cref="WanderNextTarget"/>) and does not
        /// walk; else 4 % of the time it enters mode 3; next to the party (one cell on both axes) it attacks, 9 % of those
        /// in mode 1; from afar 25 % of the time it attacks in mode 2 (it shoots).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/monster/monster.c", "mon_think_type8_stalker")]
        public static void ThinkStalker(GameState g, PlacedObject m, int index)
        {
            int toCol = g.PartyX - m.Col, toRow = g.PartyY - m.Row;
            int cellsCol = Math.Abs((m.Col >> 16) - (g.PartyX >> 16));
            int cellsRow = Math.Abs((m.Row >> 16) - (g.PartyY >> 16));
            m.Face = PickHeading(g, toCol, toRow, m.Face, 0);
            m.MovePending = true;
            if (m.Top == 3)
            {
                WanderNextTarget(g, m, index);
                m.MovePending = false;
            }
            else if (Below(g, 100) > 0x5F)
            {
                m.Top = 3;
                m.MovePending = false;
                m.Frame = 0;
            }
            else if (cellsCol <= 1 && cellsRow <= 1)
            {
                m.State = 1;
                m.MovePending = false;
                m.Top = 0;
                if (Below(g, 100) > 0x5A) m.Top = 1;
            }
            else if (Below(g, 100) < 0x19)
            {
                m.State = 1;
                m.Top = 2;
                m.MovePending = false;
            }
        }

        /// <summary>The static figure's thinking: 2.5 % of the time it attacks (state 1), else it stands and takes its next frame.</summary>
        [PortedFrom("revenloft-re", "src/game/monster/monster.c", "mon_think_type15_static")]
        [NotOriginal(NotOriginalKind.Addition, "a type without frames keeps its frame (the original divides by 0), as in WorldStep.Step")]
        public static void ThinkStatic(GameState g, PlacedObject m)
        {
            if (Below(g, 1000) >= 0x3CF)
            {
                m.State = 1;
                return;
            }
            m.State = 0;
            int frames = g.TypeNumbered(m.Type).Frames;
            if (frames != 0) m.Frame = (m.Frame + 1) % frames;
        }

        /// <summary>
        /// Whether the party is hidden from figure type <paramref name="type"/>: a living member is invisible, or every
        /// living member is invisible to undead and the type is undead of at most 4 hit dice (also with nobody living).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/monster/monster.c", "mon_cannot_see_party")]
        [OriginalBugKept("B104", "Thomas, 17.12.2026: kept - with nobody living the party counts as hidden, and the hit dice are compared as an unsigned byte; " +
                                 "the data count shows no undead type with 0x80 hit dice or more, so it changes nothing", "src/game/monster/monster.c:234-249")]
        public static bool CannotSeeParty(GameState g, int type)
        {
            bool invisible = false;
            int undeadBlind = 0, living = 0;
            var t = g.TypeNumbered(type);
            for (int i = 0; i < GameState.PartySize; i++)
            {
                var c = g.Party[i];
                if (c.Status >= CombatRules.StatusDead) continue;
                living++;
                if ((c.Effects & CombatRules.EffectInvisible) != 0) invisible = true;
                if ((c.Effects & CombatRules.EffectInvisibleToUndead) != 0 && t.IsUndead && (t.HitDice & 0xFF) <= 4) undeadBlind++;
            }
            return invisible || undeadBlind == living;
        }

        /// <summary>
        /// The figure's decision for this frame (<paramref name="choice"/>: the rank of the heading wanted, 0 the best,
        /// higher after a blocked step). The game's own figures think their way (<see cref="IStoryHooks.FigureRole"/>); an
        /// erratic one takes a random heading and number of steps. Otherwise the generator is seeded from the BIOS counter,
        /// the target is the party (a random point when the party is hidden from it), reversed for a fleeing figure. Within
        /// 10 cells it hunts and may growl, close enough and facing the party it attacks; from 13 cells on a hunting figure
        /// waits. It turns a step a frame (and stands) until it faces the heading wanted; a mode count above 0 walks on.
        /// The generator is seeded again at the end.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/monster/monster.c", "mon_think")]
        [PortedFrom("revenloft-re", "src/engine/gfx/draw.c", "rng_seed_from_ticks")]
        public static void Think(GameState g, PlacedObject m, int index, int choice)
        {
            var role = Role(g, m.Type);
            if (role == FigureRole.Stalker)
            {
                ThinkStalker(g, m, index);
                return;
            }
            if (role == FigureRole.Gazer)
            {
                if (InView(g, m.Cell)) ThinkStatic(g, m);
                return;
            }
            if ((m.Flags & PlacedObject.ErraticBit) != 0)
            {
                m.Face = Below(g, 8);
                m.MovePending = true;
                m.Hp = Below(g, 25);
                return;
            }
            SeedFromBios(g);
            int dcol, drow;
            if (CannotSeeParty(g, m.Type))
            {
                dcol = unchecked(g.Here.Data.Width * g.Random.Next());
                drow = unchecked(g.Here.Data.Height * g.Random.Next());
                dcol = g.PartyX - ((int)((uint)dcol >> 15) << 16);
                drow = g.PartyY - ((int)((uint)drow >> 15) << 16);
            }
            else
            {
                dcol = ((g.PartyX >> 16) - (m.Col >> 16)) << 16;
                drow = ((g.PartyY >> 16) - (m.Row >> 16)) << 16;
            }
            int want = PickHeading(g, dcol, drow, m.Face, choice);
            if ((m.Flags & PlacedObject.FleesBit) != 0) want = (want + 4) % 8;
            if (CannotSeeParty(g, m.Type)) want = (want + 4) % 8;
            if (dcol == 0 || drow == 0) m.Top = 0;
            if (Math.Abs(dcol) <= NearDistance && Math.Abs(drow) <= NearDistance)
            {
                if ((m.Ai & 2) != 0) m.Ai = 1;
                m.MovePending = true;
                if ((m.Flags & PlacedObject.FleesBit) == 0)
                {
                    m.Top = 0;
                    if (Below(g, 1000) > 0x3DE)
                        SoundQueue.Queue(g, g.TypeNumbered(m.Type).Growl + g.MonsterSoundBase, SoundQueue.FullVolume, 0, 1);    // snd_sfx_queue(growl, 0xff, 0, 1)
                    if (Math.Abs(dcol) <= AttackDistance && Math.Abs(drow) <= AttackDistance && choice == 0 && m.Face == want)
                    {
                        m.State = 1;
                        m.Ai = 1;
                        return;
                    }
                }
            }
            else if (Math.Abs(dcol) >= FarDistance || Math.Abs(drow) >= FarDistance)
            {
                if ((m.Ai & 1) != 0)
                {
                    m.Ai = 2;
                    m.MovePending = false;
                }
            }
            else m.MovePending = true;
            var t = g.Combat;
            if (role == FigureRole.Walker && m.Col >> 16 == t.WalkerEndCol && m.Row >> 16 == t.WalkerEndRow && m.Face != want) m.Face = want;
            if (m.Top != 0)
            {
                m.MovePending = true;
                m.Top--;
                return;
            }
            if (choice != 0 && role != FigureRole.Wall)
            {
                m.Face = want;
                m.Top = Below(g, 2) + 1;
                m.MovePending = true;
            }
            if (role == FigureRole.Wall)
            {
                want = m.Face;
                m.MovePending = false;
            }
            if (m.Face != want)
            {
                if (role == FigureRole.Walker) m.Face = want;
                else
                {
                    m.Face = (m.Face + TurnStep[(m.Face + 8 - want) % 8]) % 8;
                    m.MovePending = false;
                }
            }
            else if (!CannotSeeParty(g, m.Type))
            {
                if (!m.MovePending)
                {
                    if (choice == 0 && m.Ai != 0)
                    {
                        m.State = 1;
                        m.Ai = 1;
                    }
                }
                else if ((m.Ai & 2) != 0) m.MovePending = false;
            }
            SeedFromBios(g);
        }

        // ------------------------------------------------------------------ moving

        /// <summary>
        /// Moves figure <paramref name="index"/> (type <paramref name="type"/>): it thinks (an erratic one only when its
        /// steps, counted in the hit point field, have run out), then takes the step of its frame along its heading (in step
        /// mode only on even frames, a cell at a time) while its move is pending. A blocked step puts the stalker in mode 3;
        /// any other figure thinks again with the next best heading, up to three times, then stops fleeing. The walker
        /// walks its row eastwards to the end cell without the map, each step as long as a plain figure's of its frame and
        /// on its end cell's row no further than that cell's middle, and takes its next frame; the original's walker stepped
        /// a whole cell, stopped anywhere in the end cell and kept its frame.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/monster/monster.c", "mon_move")]
        [OriginalBugKept("B074", "Thomas, 17.12.2026: kept - the walker walks along its row to the end cell and never asks the map; its step changed, see the walker's step", "src/game/monster/monster.c:362-366")]
        [NotOriginal(NotOriginalKind.Addition, "the walker's step, Thomas, 17.12.2026 ('die geschwindigkeit im spiel eben war viel zu hoch', 'Der ganze Kampf'): its type's step of its frame as a plain figure walks, up to the end cell's middle, and the next frame; the original stepped a whole cell, stopped anywhere in the end cell and kept its frame")]
        [NotOriginal(NotOriginalKind.Addition, "a type without frames keeps its frame (the original divides by 0), as in WorldStep.Step")]
        [OriginalBug("DF-E741", "the fork's find, from players' reports: a Living Wall's steps are 0 long, but a step in step movement is a whole cell; so it left its place " +
                                "(11 of the 16 did), and its death opened a wall elsewhere instead of the passage behind its place",
                     "Thomas, 26.12.2026: fixed, but not in PlayStyle.Original: it stays, also when it does not fit as step movement begins (SnapToGrid); one that an older save has moved opens the wall behind its place (OpenWallBehind)",
                     "src/game/monster/monster.c, mon_move; src/game/world/interact.c:74-98")]
        public static void Move(GameState g, PlacedObject m, MonsterType type, int index)
        {
            var role = Role(g, m.Type);
            var t = g.Combat;
            int tries = 0;
            if ((m.Flags & PlacedObject.ErraticBit) != 0)
            {
                if (m.Hp == 0) Think(g, m, index, 1);
                else
                {
                    m.Hp--;
                    m.MovePending = true;
                }
            }
            else Think(g, m, index, tries);
            while (m.MovePending)
            {
                if (role == FigureRole.Walker)
                {
                    // The original stepped a whole cell until it stood in the end cell; the walker's step since 17.12.2026
                    // goes on to the end cell's middle and no further.
                    int end = t.WalkerEndCol << 16 | PartyMotion.CellCentre;
                    bool onEndRow = m.Row >> 16 == t.WalkerEndRow;
                    if (!onEndRow || m.Col >> 16 != t.WalkerEndCol || m.Col < end)
                    {
                        int step = StepOf(type, m.Frame);
                        if (onEndRow && m.Col < end) step = Math.Min(step, end - m.Col);
                        m.Col += step;
                        m.Cell = (m.Row >> 16) * g.Here.Data.Width + (m.Col >> 16);
                        if (type.Frames != 0) m.Frame = (m.Frame + 1) % type.Frames;
                    }
                }
                else
                {
                    int newCol, newRow;
                    if (!Stays(g, role) && (!g.StepMovement || (m.Frame & 1) == 0))
                    {
                        int angle = (8 - m.Face) * 45;
                        if (angle >= 360) angle -= 360;
                        PartyMotion.StepVector(g, StepOf(type, m.Frame), angle, out int stepCol, out int stepRow);
                        newCol = stepCol + m.Col;
                        newRow = stepRow + m.Row;
                    }
                    else
                    {
                        newCol = m.Col;
                        newRow = m.Row;
                    }
                    if (FigureFits(g, newRow, newCol, index))
                    {
                        m.Cell = (newRow >> 16) * g.Here.Data.Width + (newCol >> 16);
                        m.Col = newCol;
                        m.Row = newRow;
                        if (type.Frames != 0) m.Frame = (m.Frame + 1) % type.Frames;
                    }
                    else if (role == FigureRole.Stalker)
                    {
                        m.Top = 3;
                        m.Frame = 0;
                        m.MovePending = false;
                    }
                    else if (tries < MoveTries)
                    {
                        tries++;
                        m.Top = 0;
                        Think(g, m, index, tries);
                        continue;
                    }
                    else m.Flags &= ~PlacedObject.FleesBit;
                }
                m.MovePending = false;
            }
        }

        // DF-E741: the Living Wall never leaves its place.
        static bool Stays(GameState g, FigureRole role) => role == FigureRole.Wall && g.Style != PlayStyle.Original;

        /// <summary>
        /// Moves a fluttering figure: asleep (no move pending) it wakes when its cell is in view and the party is within 4
        /// cells on both axes (some types with a sound); awake it steps 5/16 cell along its heading (a perched one stays)
        /// and takes its next frame. A perched one is gone after frame 3 in mode 2; any other counts a mode up each full
        /// cycle of frames and is gone at mode 3. A blocked step makes it vanish.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/monster/monster.c", "mon_move_ambient")]
        [OriginalBug("B075", "the frame step divided by the type's frame count without a guard, so a type without frames stopped the program",
                     "a type without frames keeps its frame, as in WorldStep.Step; the data count shows no fluttering type without frames", "src/game/monster/monster.c:216")]
        public static void MoveAmbient(GameState g, PlacedObject m, MonsterType type, int index)
        {
            if (!m.MovePending)
            {
                if (InView(g, m.Cell))
                {
                    int cellsCol = Math.Abs((m.Col >> 16) - (g.PartyX >> 16));
                    int cellsRow = Math.Abs((m.Row >> 16) - (g.PartyY >> 16));
                    if (cellsCol <= WakeCells && cellsRow <= WakeCells)
                    {
                        m.MovePending = true;
                        m.Frame = 0;
                        int sound = g.Story?.FigureWakeSound(m.Type) ?? -1;
                        if (sound >= 0) SoundQueue.Queue(g, sound, SoundQueue.FullVolume, 0, 1);    // snd_sfx_queue(sound, 0xff, 0, 1)
                    }
                }
                return;
            }
            var role = Role(g, m.Type);
            int speed = role != FigureRole.Perched ? StepLength : 0;
            int angle = (8 - m.Face) * 45;
            if (angle >= 360) angle -= 360;
            PartyMotion.StepVector(g, speed, angle, out int stepCol, out int stepRow);
            int newCol = stepCol + m.Col, newRow = stepRow + m.Row;
            if (FigureFits(g, newRow, newCol, index))
            {
                m.Cell = (newRow >> 16) * g.Here.Data.Width + (newCol >> 16);
                m.Col = newCol;
                m.Row = newRow;
                if (type.Frames != 0) m.Frame = (m.Frame + 1) % type.Frames;
                if (role == FigureRole.Perched && m.Frame == 3 && m.Top == 2)
                {
                    m.Top = 0;
                    m.Absent = true;
                }
                if (m.Frame == 0)
                {
                    m.Top++;
                    if (m.Top == 3)
                    {
                        m.Top = 0;
                        m.Absent = true;
                    }
                }
            }
            else m.Absent = true;
        }

        // ------------------------------------------------------------------ step mode

        /// <summary>
        /// The step of figure <paramref name="index"/> along its facing turned by <paramref name="turn"/> eighths, a cell in
        /// step mode (move_step_vector's unit step; without step mode it is 0).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/world/interact.c", "mon_grid_step_vector")]
        public static void GridStepVector(GameState g, int index, int turn, out int rowStep, out int colStep)
        {
            var m = g.Here.Monsters[index];
            int angle = m.Walk != null ? (m.Walk.Angle + 180 + turn * 45) % 360 : ((8 - m.Face + 4 + turn) & 7) * 45;
            if (angle >= 360) angle -= 360;
            PartyMotion.StepVector(g, 0, angle, out colStep, out rowStep);
        }

        /// <summary>
        /// Step mode begins (or a level is entered in it): every present hostile figure stands in the middle of its cell,
        /// its facing rounded to 90 degrees; then each one that cannot stand there tries a step in a random direction and,
        /// blocked again, comes back in a random cell (<see cref="CombatRules.RespawnRandomCell"/>).
        /// In a game whose figures walk freely the allies stand in the middle too, no facing is rounded, and a figure with
        /// nowhere to stand stays in the middle of its cell.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/world/interact.c", "mon_snap_to_grid")]
        [OriginalBug("DF-E53", "the fork's find (review N9): a figure that steps aside when it snaps to the grid keeps its old cell, which the draw list's sight test, " +
                               "the free-cell test and a gazer's thinking (only while its cell is in view) read",
                     "the cell follows the step (Thomas, 18.12.2026: fix)", "src/game/world/interact.c:74-98")]
        [OriginalBug("DF-E262", "the fork's find: in Menzoberranzan a figure with nowhere to stand when it snaps to the grid dies and is gone, its items on the floor (31 of 759 figures in a count over its levels)",
                     "it lives and stays in the middle of its cell (Thomas, 22.12.2026: fix)", "0x00035558")]
        [PortedFrom("menzo-code2", "0x00035558, 0x00035500")]
        public static void SnapToGrid(GameState g)
        {
            var monsters = g.Here.Monsters;
            for (int i = 0; i < monsters.Count; i++)
            {
                var m = monsters[i];
                if (m.Absent || m.Walk != null && m.Dead || !Snaps(g, m)) continue;
                Centre(m);
                if (m.Walk == null) m.Face &= 6;
            }
            for (int i = 0; i < monsters.Count; i++)
            {
                var m = monsters[i];
                if (m.Absent || m.Walk != null && m.Dead || !Snaps(g, m) || Role(g, m.Type) == FigureRole.Rooted || Stays(g, Role(g, m.Type))) continue;
                int row = m.Row, col = m.Col;
                if (!FigureFits(g, row, col, i))
                {
                    GridStepVector(g, i, Below(g, 8), out row, out col);
                    row += m.Row;
                    col += m.Col;
                    if (!FigureFits(g, row, col, i))
                    {
                        if (m.Walk == null) CombatRules.RespawnRandomCell(g, i);     // else it stays (DF-E262)
                        continue;
                    }
                }
                m.Row = row;
                m.Col = col;
                m.Cell = (row >> 16) * g.Here.Data.Width + (col >> 16);   // DF-E53
            }
        }

        /// <summary>Whether a figure stands in the middle of its cell in step movement: a hostile one; where figures walk freely an ally as well.</summary>
        internal static bool Snaps(GameState g, PlacedObject m) =>
            g.TypeNumbered(m.Type).Hostile || m.Walk != null && g.Automap.IsAlly != null && g.Automap.IsAlly(g, m.Type);

        /// <summary>The figure stands in the middle of its cell.</summary>
        internal static void Centre(PlacedObject m)
        {
            m.Row = (m.Row & ~0xFFFF) | PartyMotion.CellCentre;
            m.Col = (m.Col & ~0xFFFF) | PartyMotion.CellCentre;
        }

        // ------------------------------------------------------------------ helpers

        /// <summary>The game's role of figure type <paramref name="type"/>; without story rules every figure is plain.</summary>
        public static FigureRole Role(GameState g, int type) => g.Story?.FigureRole(type) ?? FigureRole.Plain;

        /// <summary>
        /// The step length of frame <paramref name="frame"/>: the type's four step words; frames 4 to 7 read the words behind
        /// them as the original does (the immunity dword at +0x31 and the flag dword at +0x35, low word first).
        /// </summary>
        static int StepOf(MonsterType type, int frame)
        {
            if (frame < type.Steps.Length) return type.Steps[frame];
            switch (frame)
            {
                case 4: return type.Immunity & 0xFFFF;
                case 5: return (type.Immunity >> 16) & 0xFFFF;
                case 6: return type.Flags & 0xFFFF;
                default: return (type.Flags >> 16) & 0xFFFF;
            }
        }

        /// <summary>The cell's in-view mark (g->level_map[cell] &amp; CELL_IN_VIEW).</summary>
        [NotOriginal(NotOriginalKind.Addition, "a cell off the map is not in view (the original read past its map)")]
        public static bool InView(GameState g, int cell)
        {
            var lv = g.Here.Data;
            return cell >= 0 && cell < lv.Width * lv.Height && (lv.WordAt(cell) & CellInView) != 0;
        }

        /// <summary>The generator seeded from the BIOS counter's low word (rng_seed_from_ticks((unsigned short)clock_boot_ticks())).</summary>
        static void SeedFromBios(GameState g) => g.Random.Seed((ushort)g.Clock.BootTicks);

        /// <summary>A random number below <paramref name="n"/>: (rng_next() * n) &gt;&gt; 15, unsigned.</summary>
        public static int Below(GameState g, int n) => (int)(unchecked((uint)(g.Random.Next() * n)) >> 15);
    }
}
