// SPDX-License-Identifier: GPL-3.0-only
// The rules of the damage spells (revenloft-re src/game/spells/strike.c, include/c2strike.h): the ray fan, Flame Strike's
// hit and Death Spell as steps; the sequences in SpellCast play the sounds and frames between them. The rules deal no
// damage: each returns the figure it struck (SpellHit), and the sequence deals it (CombatFlow.DamageMonster), so every
// call keeps its place between the game's random numbers.
using System;
using System.Collections.Generic;
using DreamForge.Core;

namespace DreamForge.Simulation
{
    /// <summary>A figure a rule below struck, for the sequence to deal the damage to (struct spell_hit).</summary>
    public sealed class SpellHit
    {
        public int Monster, Damage;
    }

    /// <summary>The rays of a damage spell as steps (struct ray_fan).</summary>
    public sealed class RayFan
    {
        public int Angle, AngleLast, Range, Damage, ImmunityMask, MarkCells, Kind, OriginX, OriginY;
        public int Stage, FaceFrame, Dx, Dy, PosX, PosY, Step, Cell, Monster;
        /// <summary>
        /// The cells marked past the missile table's <see cref="Missiles.Max"/> records (B200 fixed): they have no record and
        /// show no picture, but count as marked, so their figures are struck as in the original.
        /// </summary>
        public readonly List<int> CellsPastTable = new List<int>();
    }

    /// <summary>Death Spell as steps (struct death_spell): the kills left, the cells around the party, the next figure.</summary>
    public sealed class DeathSpellState
    {
        public int KillsLeft, FirstX, FirstY, RowOff, ColOff, Monster;
    }

    public static class SpellStrikes
    {
        /// <summary>RayFanNext's results (RAYS_DONE, RAYS_HIT, RAYS_OFF_MAP).</summary>
        public const int RaysDone = 0, RaysHit = 1, RaysOffMap = 2;

        // The ray fan's stages (RAYS_NEXT_RAY, RAYS_STEP, RAYS_MONSTERS) and the length of a ray's step, 16.16 (RAY_STEP).
        const int StageNextRay = 0, StageStep = 1, StageMonsters = 2;
        const int RayStep = 0xa000;
        // A cell word's door bit and wall bits (struct map_cell: door bit 7, wall bits 0-5).
        const int CellDoor = 0x80, CellWall = 0x3f;
        // A figure's flag word: it hunts the party (MONSTER_HUNTING, bit 4 of byte +0x0b).
        const int Hunting = 0x10000000;
        // The figure type's bits (the dword at +0x31, MonsterType.Immunity): Flame Strike tests 0x21 of the dword at
        // +0x32 (here shifted by 8), Death Spell bit 7 of the byte at +0x31.
        const int FlameStrikeImmune = 0x21 << 8, DeathSpellProof = 0x80;

        // The numbers strike.c names (the explosion's missile type, the ray kind that strikes one figure type, that type, its
        // hit point limit and loss) are the game's: GameState.Spells (ExplosionMissile, SingleTargetRay, SingleTargetType,
        // SingleTargetMaxHp, SingleTargetLoss).

        /// <summary>
        /// Starts the rays of a damage spell: one per degree from <paramref name="angleFirst"/> to <paramref name="angleLast"/>
        /// (relative to the party's facing), each from (<paramref name="originX"/>, <paramref name="originY"/>), 16.16,
        /// up to <paramref name="range"/> steps; every cell a ray enters gets a record of type <paramref name="kind"/>
        /// (with <paramref name="markCells"/> one per cell, in its middle), and every hunting figure there takes
        /// <paramref name="damage"/> unless its type's bits meet <paramref name="immunityMask"/> (tested against the dword at
        /// +0x31, so pre-shifted by 8).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/spells/strike.c", "spell_ray_fan_begin")]
        public static void RayFanBegin(GameState g, RayFan rf, int angleFirst, int angleLast, int range, int damage, int immunityMask, int markCells, int kind, int originX, int originY)
        {
            rf.Angle = angleFirst;
            rf.AngleLast = angleLast;
            rf.Range = range;
            rf.Damage = damage;
            rf.ImmunityMask = immunityMask;
            rf.MarkCells = markCells;
            rf.Kind = kind;
            rf.OriginX = originX;
            rf.OriginY = originY;
            rf.Stage = StageNextRay;
            rf.CellsPastTable.Clear();
        }

        /// <summary>
        /// M's fan: a ray every five degrees from <paramref name="first"/> to <paramref name="last"/> against the facing, from
        /// (<paramref name="originX"/>, <paramref name="originY"/>) on, quarters of a cell apart (halves when
        /// <paramref name="wide"/>), up to a wall, a shut door or three times <paramref name="range"/>; each step leaves a record
        /// of missile type <paramref name="kind"/>. Returns the hunting figures any record of the type touches whose type is not
        /// proof (<paramref name="immunityMask"/>), each once; null when a ray starts beyond the map. What a game lets them light
        /// (<see cref="SpellTables.RaysLight"/>) is in the missiles afterwards and in <paramref name="lit"/>.
        /// </summary>
        [PortedFrom("menzo-code2", "0x0001b5c8, 0x00043178")]
        [OriginalBug("DF-E430", "a ray leaving the map upwards or to the left read cells before the level's, the last figure's follower was struck too, and a ray that started beyond the map left the records of the rays before it",
                     "as decided for Strahd (B204, B201, B051): a step off the map ends the ray, the loop ends at the last figure, the records go", "0x0001b5c8")]
        public static List<int> RaysOnce(GameState g, int first, int last, int range, int immunityMask, bool wide, int kind, int originX, int originY,
                                         HashSet<PlacedObject> lit = null)
        {
            const int step = 0x4000;
            var lv = g.Here.Data;
            var points = new List<PlacedObject>();
            for (int angle = first; angle <= last; angle += 5)
            {
                int face = (int)((uint)g.Random.Next() * 3u >> 15);
                int heading = ((g.Facing + angle) % 360 + 360) % 360;
                PartyMotion.StepVector(g, step, heading, out int dx, out int dy);
                int y = originY, x = originX;
                while (Math.Abs(y - g.PartyY) <= 1 && Math.Abs(x - g.PartyX) <= 1) { y += dy; x += dx; }
                if (y >> 16 > lv.Height || x >> 16 > lv.Width) return null;
                for (int k = 0; k <= range * 3; k++)
                {
                    int row = y >> 16, col = x >> 16;
                    if (row < 0 || col < 0 || row >= lv.Height || col >= lv.Width) break;
                    int cell = row * lv.Width + col, word = lv.WordAt(cell);
                    if ((word & CellDoor) != 0 ? g.Here.Objects.DoorState(col, row) != 0 : (word & CellWall) != 0 && g.Spells.RaysPass?.Invoke(word) != true) break;
                    var point = new PlacedObject
                    {
                        Row = y, Col = x, Cell = cell, Type = kind, Raise = g.PartyHeight - g.Numbers.HeightOnFloor - g.Combat.MissileSinks,
                        Frame = kind == g.Combat.TimedMissile || kind == g.Spells.FlickeringRay ? (int)((uint)g.Random.Next() * 3u >> 15) : face,
                    };
                    points.Add(point);
                    if (g.Missiles.Count < Missiles.Max) g.Missiles.Add(point);
                    y += wide ? 2 * dy : dy;
                    x += wide ? 2 * dx : dx;
                }
            }
            g.MissileCount = g.Missiles.Count;
            int fan = g.Missiles.Count;
            g.Spells.RaysLight?.Invoke(g, kind, points);
            for (int k = fan; k < g.Missiles.Count; k++) lit?.Add(g.Missiles[k]);
            var struck = new List<int>();
            uint half = kind < g.MissileTypes.Length ? (uint)g.MissileTypes[kind].BlockRadius : 0;
            if (half == 1) half = 0x8000;
            bool Touched(PlacedObject m) => points.Exists(r => Math.Abs((long)r.Row - m.Row) <= half && Math.Abs((long)r.Col - m.Col) <= half);
            for (int i = 0; i < g.Here.Monsters.Count; i++)
            {
                var m = g.Here.Monsters[i];
                if (!m.Absent && !m.Dead && (m.Flags & Hunting) != 0 && m.Hp != 0 && Touched(m) && !CombatRules.Proof(g, g.TypeNumbered(m.Type), immunityMask)) struck.Add(i);
            }
            return struck;
        }

        /// <summary>
        /// Goes on with the rays until the next figure is struck: <see cref="RaysHit"/> with it in <paramref name="hit"/> (the
        /// sequence deals the damage, then calls again), <see cref="RaysDone"/> when every ray is fired, or
        /// <see cref="RaysOffMap"/> when a ray starts beyond the map (the spell ends; the records of the fan's kind are taken
        /// out again, B051). A ray leaves the party's area first, then steps on until its range, a wall or a door that is not
        /// open; a step off the map is skipped. Each ray draws a picture frame (0 to 2) from the game's random numbers, and a
        /// record of the timed missile's type one more. The single-target kind hurts only its figure type at few hit points,
        /// which loses them here (the damage returned is 0).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/spells/strike.c", "spell_ray_fan_next")]
        [OriginalBug("B051", "a ray starting beyond the map ended the spell and left the records of the rays before it in the missile table (shown and standing on)",
                     "the rule takes the records of the fan's kind out before it answers that the ray started off the map, as the end of the fan does", "src/game/spells/strike.c:70")]
        [OriginalBug("B200", "each cell a ray marked appended a record without checking the table's 150 records, so a wide fan wrote records over the party's position and the tables behind the table",
                     "at most 150 records; a cell past the table is remembered for the fan alone (marked once, its figures struck as in the original) and shows no picture", "src/game/spells/strike.c:116")]
        [OriginalBug("B201", "the figure loop ran up to and including the figure count, reading (and on a hit writing) the record behind the last figure",
                     "the loop ends at the last figure", "src/game/spells/strike.c:122")]
        [OriginalBug("B204", "a step's bounds check compared the cell's row and column with the map's size from above only, so a ray leaving the map upwards or to the left read cell words before its row or before the map",
                     "a step with a negative row or column is off the map like one beyond it and skipped", "src/game/spells/strike.c:82")]
        [NotOriginal(NotOriginalKind.Inferred, "a new record starts from zeros; the original reused the slot behind the count and set only its position, cell, type and frame, keeping whatever the slot held before")]
        public static int RayFanNext(GameState g, RayFan rf, SpellHit hit)
        {
            var lv = g.Here.Data;
            var monsters = g.Here.Monsters;
            for (;;)
            {
                switch (rf.Stage)
                {
                    case StageNextRay:                      // the ray of rf.Angle leaves the party's area
                    {
                        if (rf.Angle > rf.AngleLast) return RaysDone;
                        rf.FaceFrame = (int)((uint)g.Random.Next() * 3u >> 15);
                        int heading = g.Facing + rf.Angle;
                        while (heading < 0) heading += 360;
                        while (heading >= 360) heading -= 360;
                        PartyMotion.StepVector(g, RayStep, heading, out rf.Dx, out rf.Dy);
                        rf.PosY = rf.OriginY;
                        rf.PosX = rf.OriginX;
                        while (PartyMotion.PointNearParty(g, rf.PosY, rf.PosX))
                        {
                            rf.PosY += rf.Dy;
                            rf.PosX += rf.Dx;
                        }
                        if ((rf.PosY >> 16) > lv.Height || (rf.PosX >> 16) > lv.Width)
                        {
                            MissilesRemoveKind(g, rf.Kind);   // B051: the original left the records of the rays before
                            return RaysOffMap;
                        }
                        rf.Step = 0;
                        rf.Stage = StageStep;
                        break;
                    }
                    case StageStep:                         // step rf.Step of the ray
                    {
                        if (rf.Step > rf.Range)
                        {
                            rf.Angle++;
                            rf.Stage = StageNextRay;
                            break;
                        }
                        rf.PosY += rf.Dy;
                        rf.PosX += rf.Dx;
                        int row = rf.PosY >> 16, col = rf.PosX >> 16;
                        if (row >= lv.Height || col >= lv.Width || row < 0 || col < 0)   // B204: the original tested from above only
                        {
                            rf.Step++;
                            break;
                        }
                        int cell = row * lv.Width + col;
                        int word = lv.WordAt(cell);
                        bool blocked = false;
                        if ((word & CellDoor) != 0)
                        {
                            if (g.Here.Objects.DoorState(col, row) != 0) blocked = true;
                        }
                        else if ((word & CellWall) != 0) blocked = true;
                        if (blocked)
                        {
                            rf.Angle++;
                            rf.Stage = StageNextRay;
                            break;
                        }
                        if (rf.MarkCells != 0 && Marked(g, rf, cell))
                        {
                            rf.Step++;
                            break;
                        }
                        var ray = new PlacedObject();
                        if (rf.MarkCells != 0)               // in the middle of the cell
                        {
                            ray.Col = (rf.PosX & ~0xffff) | 0x8000;
                            ray.Row = (rf.PosY & ~0xffff) | 0x8000;
                        }
                        else
                        {
                            ray.Col = rf.PosX;
                            ray.Row = rf.PosY;
                        }
                        ray.Cell = cell;
                        ray.Type = rf.Kind;
                        ray.Frame = rf.FaceFrame;
                        if (rf.Kind == g.Combat.TimedMissile || rf.Kind == g.Spells.FlickeringRay) ray.Frame = (int)((uint)g.Random.Next() * 3u >> 15);   // the flickering kind
                        if (g.Missiles.Count < Missiles.Max) g.Missiles.Add(ray);
                        else rf.CellsPastTable.Add(cell);     // B200: the original wrote the record behind the table
                        g.MissileCount = g.Missiles.Count;
                        rf.Cell = cell;
                        rf.Monster = 0;
                        rf.Stage = StageMonsters;
                        break;
                    }
                    case StageMonsters:                     // the figures of the cell just marked, from rf.Monster on
                    {
                        for (; rf.Monster < monsters.Count; rf.Monster++)   // B201: the original ran up to and including the count
                        {
                            var m = monsters[rf.Monster];
                            if (!m.Absent && m.Cell == rf.Cell && (m.Flags & Hunting) != 0 && m.Hp != 0)
                            {
                                if (rf.Kind == g.Spells.SingleTargetRay)
                                {
                                    if (m.Type == g.Spells.SingleTargetType && m.Hp <= g.Spells.SingleTargetMaxHp)
                                    {
                                        m.Hp -= g.Spells.SingleTargetLoss;
                                        hit.Monster = rf.Monster++;
                                        hit.Damage = 0;
                                        return RaysHit;
                                    }
                                }
                                else if (!CombatRules.Proof(g, g.TypeNumbered(m.Type), rf.ImmunityMask))
                                {
                                    hit.Monster = rf.Monster++;
                                    hit.Damage = rf.Damage;
                                    return RaysHit;
                                }
                            }
                        }
                        rf.Step++;
                        rf.Stage = StageStep;
                        break;
                    }
                }
            }
        }

        // Whether a record of the missile table or a cell past it (B200) already lies in cell <paramref name="cell"/>: the
        // original's search through every record up to the count, of any type.
        static bool Marked(GameState g, RayFan rf, int cell)
        {
            foreach (var r in g.Missiles)
                if (r.Cell == cell) return true;
            return rf.CellsPastTable.Contains(cell);
        }

        /// <summary>Takes every record of type <paramref name="kind"/> out of the missile table, the first one found each time; those of <paramref name="kept"/> stay.</summary>
        [PortedFrom("revenloft-re", "src/game/spells/strike.c", "spell_missiles_remove_kind")]
        public static void MissilesRemoveKind(GameState g, int kind, ICollection<PlacedObject> kept = null)
        {
            int rec;
            bool done = false;
            do
            {
                for (rec = 0; rec < g.Missiles.Count; rec++)
                {
                    if (g.Missiles[rec].Type == kind && kept?.Contains(g.Missiles[rec]) != true)
                    {
                        Missiles.Remove(g, rec);
                        break;
                    }
                }
                if (rec == g.Missiles.Count) done = true;
            } while (!done);
        }

        /// <summary>
        /// Flame Strike on figure <paramref name="monster"/>: an explosion record at its place (behind the last record; the
        /// sequence takes the last record out after showing it), then 6d8 damage: true with the damage in
        /// <paramref name="hit"/>, false when the figure's type is immune (the dice are rolled all the same).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/spells/strike.c", "spell_flame_strike_hit")]
        [OriginalBug("DF-E32", "found in the fork's port, not in revenloft-re's list: with 150 missiles in the table the explosion record was written behind it, over the party's position (the record's row and column) and the globals after it",
                     "the record goes into the list as the 151st until the sequence takes it out; nothing behind the table is written. Forced, since C# cannot write past the table; unreachable in play as far as known", "src/game/spells/strike.c:169")]
        [NotOriginal(NotOriginalKind.Inferred, "the explosion record starts from zeros; the original reused the slot behind the count and set only its type, position and cell")]
        public static bool FlameStrikeHit(GameState g, int monster, SpellHit hit)
        {
            var m = g.Here.Monsters[monster];
            var blast = new PlacedObject
            {
                Type = g.Spells.ExplosionMissile,
                Col = m.Col,
                Row = m.Row,
                Cell = m.Cell,
                Raise = g.Spells.FlameStrikeSinks == 0 ? 0 : g.PartyHeight - g.Numbers.HeightOnFloor - g.Spells.FlameStrikeSinks,
            };
            g.Missiles.Add(blast);                      // DF-E32: also as the 151st record
            g.MissileCount = g.Missiles.Count;
            int damage = Dice.Roll(g.Random, 6, 8, 0, 0);
            if (CombatRules.Proof(g, g.TypeNumbered(m.Type), FlameStrikeImmune)) return false;
            hit.Monster = monster;
            hit.Damage = damage;
            return true;
        }

        /// <summary>
        /// Starts Death Spell with <paramref name="killsLeft"/> kills (4d20, the sequence rolls them) on the 2 × 2 cells
        /// ending at the party's cell: its column and row and the ones before them.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/spells/strike.c", "spell_death_spell_begin")]
        [OriginalBugKept("DF-E24", "Thomas, 18.12.2026: kept - found in the fork's reading, not in revenloft-re's list: Death Spell strikes the 2 x 2 cells behind and left of the party (its column and row and the ones before them) whatever way it faces, so figures in front of the party are mostly spared",
                         "src/game/spells/strike.c:190-191")]
        public static void DeathSpellBegin(GameState g, DeathSpellState ds, int killsLeft)
        {
            ds.KillsLeft = killsLeft;
            ds.FirstX = (g.PartyX >> 16) - 1;          // the party's map column and row (high halves of the 16.16 positions)
            ds.FirstY = (g.PartyY >> 16) - 1;
            ds.RowOff = 0;
            ds.ColOff = 0;
            ds.Monster = 0;
        }

        /// <summary>
        /// The next figure Death Spell slays: true with it in <paramref name="hit"/> (its hit points + 1 as damage, for the
        /// sequence to deal), false when the cells are done or the kills used up. Every present hostile figure in the cells
        /// counts, except the single-target figure type; one whose type is proof (bit 7 of +0x31) is passed over but ends
        /// the spell when no kill is left.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/spells/strike.c", "spell_death_spell_next")]
        public static bool DeathSpellNext(GameState g, DeathSpellState ds, SpellHit hit)
        {
            var lv = g.Here.Data;
            var monsters = g.Here.Monsters;
            for (; ds.RowOff < 2; ds.RowOff++, ds.ColOff = 0)
            {
                if (ds.FirstY + ds.RowOff < 0 || ds.FirstY + ds.RowOff >= lv.Height) continue;
                int cellY = ds.FirstY + ds.RowOff;
                for (; ds.ColOff < 2; ds.ColOff++, ds.Monster = 0)
                {
                    int cellX = ds.FirstX + ds.ColOff;
                    if (cellX < 0 || cellX >= lv.Width) continue;
                    int cell = lv.Width * cellY + cellX;
                    for (; ds.Monster < monsters.Count; ds.Monster++)
                    {
                        var m = monsters[ds.Monster];
                        if (!m.Absent && SpellRules.HostileFigure(g, m) && m.Type != g.Spells.SingleTargetType && m.Cell == cell)
                        {
                            if (ds.KillsLeft <= 0)
                            {
                                ds.RowOff = 2;                  // the kills are used up: nothing more
                                return false;
                            }
                            if (!CombatRules.Proof(g, g.TypeNumbered(m.Type), DeathSpellProof))
                            {
                                ds.KillsLeft--;
                                hit.Monster = ds.Monster++;
                                hit.Damage = m.Hp + 1;
                                return true;
                            }
                        }
                    }
                }
            }
            return false;
        }
    }
}
