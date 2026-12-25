// SPDX-License-Identifier: GPL-3.0-only
// Stone Prophet: how its figures walk. As Menzoberranzan's (FigureWalk) by free angles and waiting times in clock ticks, but
// they slide along walls, wake by the party's sight as well as by distance, come up out of the ground, rise again after
// death, and the small ones run when the party comes near. The addresses are the original program's (prophet-code2).
using System;
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public static class ProphetFigures
    {
        /// <summary>The bits of a figure's flag word that only this game has: hidden in the ground, rises again, poisoned by a weapon, has growled, runs from the party.</summary>
        public const int HiddenBit = 0x01000000, RisesBit = 0x2000, PoisonedBit = 0x8000, GrowledBit = 0x10000, SmallBit = PlacedObject.AmbientBit;
        /// <summary>Nobody sees the figure; it does no harm for good.</summary>
        public const int InvisibleBit = 0x20, PeacefulBit = unchecked((int)0x80000000);
        /// <summary>A missile has dazed it: 2 off its attack roll for a while.</summary>
        internal const int DazedBit = 0x400;
        /// <summary>Fire clings to it (<see cref="ProphetCombat.BurningSuffer"/>); its time is that of the daze, which it ends.</summary>
        internal const int BurningBit = 0x40;
        const int AiBits = FigureWalk.AwakeBit | FigureWalk.AsleepBit, ActingBits = AiBits | PlacedObject.ErraticBit | HiddenBit | RisesBit;

        // The states beside FigureWalk's: coming up with the pictures counting down, and up.
        // From StateMarksTime on it moves its feet where it stands, one state less with every picture.
        const int StateRises = 5, StateEmerges = 6, StateMarksTime = 7;
        /// <summary>The types that move their feet between two attacks; the others stand still.</summary>
        static readonly int[] MarksTime = { 3, 8, 0xa, 0xb, 0xc, 0x13, 0x14, 0x16, 0x19, 0x1d, 0x1f };
        const int FirstRisePicture = 0x1e, LastRisePicture = 0x21;

        /// <summary>The ticks every hostile figure waits longer, and type 0x38 in two of its pictures.</summary>
        const int HostileWait = 6, SwayWait = 9, SwayType = 0x38;
        internal const int ShapeChanger = 0x11, ShapeFixture = 0x54;
        const int BurningType = 0x13, EggType = 0x5f, RunnerType = 0x60, RunnerStep = 0x5000, EggPictures = 20;
        /// <summary>The attack flags of a blow from afar; the figures that strike so sometimes stand still for it.</summary>
        const int FarAttack = 0x8d;

        /// <summary>The levels in which the figures notice the party from twice as far: under the open sky.</summary>
        internal static bool FarSight(int level) => level == 0x25 || level == 0x26 || level == 0x29;

        /// <summary>One world step of figure <paramref name="index"/> of the current level (<see cref="WorldNumbers.FigureStep"/>).</summary>
        [PortedFrom("prophet-code2", "0x00037bb0, 0x00044614")]
        [NotOriginal(NotOriginalKind.Addition, "the waiting time divided by the game's figure pace (owner, 22 December 2026: three quarters, as in the other two games); a figure that is away rests, " +
                                               "where the original turns its pictures and moves the small ones on unseen")]
        public static bool Step(GameState g, int index, out FigureEvent happens)
        {
            happens = FigureEvent.None;
            var m = g.Here.Monsters[index];
            var w = m.Walk;
            if (m.Absent) return false;
            if (m.Dead)
            {
                w.State = 0;
                if ((m.Flags & RisesBit) == 0) return false;
            }
            if (g.Clock.Ticks <= w.ActsAt) return false;
            var type = g.TypeNumbered(m.Type);
            int delay = 0;
            bool changed = false;
            switch (w.State)
            {
                case 0:
                    if ((m.Flags & ActingBits) != 0)
                    {
                        changed = Walk(g, m, type, index);
                        if (w.Frame == 0) delay = Monsters.Below(g, 8);
                    }
                    else if ((m.Flags & SmallBit) != 0) changed = Run(g, m, index);
                    else if (type.Frames != 0)
                    {
                        if (m.Type == Type36) changed = Walk(g, m, type, index);      // it has none of the bits, yet its rule near the party
                        w.Frame = (w.Frame + 1) % type.Frames;
                        changed |= type.Frames > 1;
                    }
                    break;
                case 1:
                case 2:
                    var attack = type.Attack(w.State);
                    w.Frame = attack.Pictures == 0 ? 0 : (w.Frame + 1) % attack.Pictures;
                    if (w.Frame == attack.StrikePicture) happens = FigureEvent.Strikes;
                    w.Attack = w.State;
                    if (w.Frame == 0)
                    {
                        int rest = Monsters.Below(g, 36 - 9 * ((g.Story as ProphetHooks)?.Difficulty ?? 0));
                        bool marks = Array.IndexOf(MarksTime, m.Type) >= 0;
                        w.State = !marks ? 0 : StateMarksTime + (type.Wait == 0 ? 0 : rest / (type.Wait + 4));
                        if (!marks) delay = rest;
                    }
                    changed = true;
                    break;
                case 3:
                    w.Frame = (w.Frame + 1) % 4;
                    if (w.Frame == 0)
                    {
                        m.Raise = 0;
                        m.Dead = true;
                        happens = FigureEvent.Fell;
                    }
                    changed = true;
                    break;
                case 4:
                    w.State = 0;
                    changed = true;
                    break;
                case StateRises:
                    if (--w.Frame < FirstRisePicture) w.Frame = w.State = 0;
                    changed = true;
                    break;
                case StateEmerges:
                    if (++w.Frame > LastRisePicture) w.Frame = w.State = 0;
                    changed = true;
                    break;
                default:
                    w.Frame = type.Frames == 0 ? 0 : (w.Frame + 1) % type.Frames;
                    w.State = w.State == StateMarksTime ? 0 : w.State - 1;
                    changed = true;
                    break;
            }
            delay += type.Wait;
            if ((m.Flags & PlacedObject.SlowBit) != 0) delay *= 3;
            if (m.Type == SwayType && (w.Frame == 0 || w.Frame == 4)) delay += SwayWait;
            if (Hostile(g, m)) delay += HostileWait;
            if (g.FigurePaceNow > 0 && g.FigurePaceNow < 100) delay = (delay * 100 + g.FigurePaceNow / 2) / g.FigurePaceNow;
            w.ActsAt = g.Clock.Ticks + (uint)delay;
            return changed;
        }

        /// <summary>Whether the figure is an enemy now: of a hostile type, neither dead nor won over.</summary>
        [PortedFrom("prophet-code2", "0x00043734")]
        public static bool Hostile(GameState g, PlacedObject m) => g.TypeNumbered(m.Type).Hostile && (m.Flags & (PlacedObject.DeadBit | unchecked((int)0x80000000))) == 0;

        // The step of a figure that is awake, asleep, wandering, hidden or rises again.
        [PortedFrom("prophet-code2", "0x00036f74")]
        static bool Walk(GameState g, PlacedObject m, MonsterType type, int index)
        {
            if (m.Dead) return Recover(g, m, type);
            var w = m.Walk;
            FigureWalk.EndStates(g, m);
            if ((m.Flags & PoisonedBit) != 0 && g.Clock.Ticks > w.PoisonedUntil) { w.PoisonedUntil = 0; m.Flags &= ~PoisonedBit; }
            if ((m.Flags & FigureWalk.HeldBit) != 0) return false;
            int dx = Math.Abs(m.Col - g.PartyX), dy = Math.Abs(m.Row - g.PartyY);
            bool seen = Monsters.InView(g, m.Cell);
            if ((m.Flags & HiddenBit) != 0 && ComesUp(m.Type) && dx <= 0x20000 && dy <= 0x20000 && seen)
            {
                m.Flags = m.Flags & ~HiddenBit | FigureWalk.AwakeBit;
                Growl(g, type);
                Rise(m);
                return true;
            }
            WakeOrSleep(g, m, dx, dy, seen);
            if (m.Type == ShapeChanger && (m.Flags & FigureWalk.AsleepBit) != 0) BecomeFixture(g, m);
            if (m.Type == BurningType && (m.Flags & FigureWalk.AwakeBit) != 0) ProphetMissiles.Burn(g, m);
            if (m.Type == Type36 && dx <= 0x18000 && dy <= 0x18000 && Type36Near(g, m)) return true;

            int angle = w.Angle, row, col;
            if ((m.Flags & PlacedObject.ErraticBit) != 0)
            {
                if (w.StepsLeft > 0) w.StepsLeft--;
                if (w.StepsLeft == 0)
                {
                    w.Angle = Monsters.Below(g, 360);
                    w.StepsLeft = Monsters.Below(g, 25) & 0xF;
                }
                if (g.StepMovement) w.Angle = FigureWalk.Quarter(w.Angle);
                int pace = Try(g, m, type, index, out row, out col);
                if (pace != 0 && row == m.Row && col == m.Col) return w.Angle != angle;
                FigureWalk.Take(g, m, type, row, col);
                return true;
            }
            bool changed = false;
            if ((m.Flags & FigureWalk.AwakeBit) != 0)
            {
                if (dx <= 0x10000 || dy <= 0x10000) w.StepsLeft = 0;
                if (w.StepsLeft > 0) w.StepsLeft--;
                else
                {
                    int to = FigureWalk.Bearing(m.Row, m.Col, g.PartyY, g.PartyX);
                    if ((m.Flags & (PlacedObject.FleesBit | FigureWalk.TurnedBit)) != 0 || PartyHides(g, type)) to += 180;
                    to %= 360;
                    w.Angle = g.StepMovement ? FigureWalk.Quarter(to) : to;
                }
                int length = Try(g, m, type, index, out row, out col);
                bool moved = length == 0 || row != m.Row || col != m.Col, strikes = !moved;
                if (moved)
                {
                    FigureWalk.Take(g, m, type, row, col);
                    if ((type.AttackFlags & FarAttack) != 0) strikes = StrikesFromAfar(g, m, type);
                    if (type.Attacks == 2 && (type.SecondAttack.Flags & FarAttack) != 0) strikes = StrikesFromAfar(g, m, type);
                }
                int cols = Math.Abs((m.Col >> 16) - (g.PartyX >> 16)), rows = Math.Abs((m.Row >> 16) - (g.PartyY >> 16));
                if (g.StepMovement && cols + rows == 1) strikes = true;
                if (strikes)
                {
                    int attack = FigureCombat.Choose(g, m, type);
                    if (attack != 0)
                    {
                        w.State = attack;
                        w.Frame = 0;
                    }
                }
                else if ((m.Flags & GrowledBit) == 0 && (type.Growl != 0 || m.Type == 1) && Monsters.InView(g, m.Cell) && (cols <= 2 || rows <= 2))
                {
                    m.Flags |= GrowledBit;
                    Growl(g, type);
                }
                changed = moved || w.Angle != angle;
            }
            EdgeHarms(g, m, type, index);
            return Recover(g, m, type) || changed;
        }

        // The edge of the desert wears down the figures as well, until a flag is set; there none rises again.
        [PortedFrom("prophet-code2", "0x00036f74")]
        [OriginalBug("DF-E561", "on the western edge nothing happened to them, the rule asked for the high columns only", "the west harms them as the other edges do (owner, 23 December 2026)", "0x00037a68")]
        static void EdgeHarms(GameState g, PlacedObject m, MonsterType type, int index)
        {
            const int first = 0x10, last = 0xef, ends = 0x2a;
            if (g.Level != ProphetDesert.Level || g.TestQuestFlag(ends) != 0) return;
            int row = m.Row >> 16, col = m.Col >> 16;
            if (row >= first && row <= last && col >= first && col <= last) return;
            FigureCombat.Hurt(g, index, type.HitDice);
            m.Flags &= ~RisesBit;
        }

        /// <summary>Type 0x36 has a rule of its own near the party, by a song group and a tick; <see cref="ProphetFilmsEnd.Step"/> ends it.</summary>
        public const int Type36 = 0x36;
        const uint Type36Ticks = 0x438;

        [PortedFrom("prophet-code2", "0x00036f74")]
        static bool Type36Near(GameState g, PlacedObject m)
        {
            const int box = 0xc6;
            if (!(g.Story is ProphetHooks hooks) || hooks.MusicBoxPlays || g.Music.Group == ProphetItemUse.BoxMusic || hooks.Type36Until != 0) return false;
            m.Absent = true;
            hooks.Type36Until = g.Clock.Ticks + Type36Ticks;
            g.PendingStoryEvent = PartyInventory.HasItem(g, box) ? 0x44 : 0x42;
            return true;
        }

        static void Growl(GameState g, MonsterType type) => SoundQueue.Queue(g, type.Growl + g.MonsterSoundBase, SoundQueue.FullVolume, 0, 1);

        // Asleep, a figure wakes with the party near on both axes, or farther off but in its sight; awake, it falls asleep the
        // other way round. One that only wanders never falls asleep.
        static void WakeOrSleep(GameState g, PlacedObject m, int dx, int dy, bool seen)
        {
            bool far = FarSight(g.Level);
            int near = far ? 0x60000 : 0x30000, middle = far ? 0xA0000 : 0x50000, wide = far ? 0xD0000 : 0x68000;
            if ((m.Flags & FigureWalk.AsleepBit) != 0)
            {
                if (dx <= near && dy <= near || seen && dx <= wide && dy <= wide) m.Flags = m.Flags & ~AiBits | FigureWalk.AwakeBit;
            }
            else if ((m.Flags & FigureWalk.AwakeBit) != 0 && (dx >= wide && dy >= wide || !seen && dx >= middle && dy >= middle))
                m.Flags = m.Flags & ~AiBits | FigureWalk.AsleepBit;
        }

        // Whether the figures of this type turn away from the party: a living member is invisible, or all of them are to the undead.
        internal const int UndeadAbility = 0x200;

        [PortedFrom("prophet-code2", "0x000368f4")]
        static bool PartyHides(GameState g, MonsterType type)
        {
            if (FigureWalk.PartyInvisible(g)) return true;
            if ((type.Abilities & UndeadAbility) == 0) return false;
            foreach (var c in g.Party)
                if (c != null && c.Status < CombatRules.StatusDead && (c.Effects & CombatRules.EffectInvisibleToUndead) == 0) return false;
            return true;
        }

        [PortedFrom("prophet-code2", "0x00036f74")]
        static bool StrikesFromAfar(GameState g, PlacedObject m, MonsterType type)
        {
            if ((m.Flags & (PlacedObject.FleesBit | FigureWalk.TurnedBit)) != 0) return false;
            int roll = Monsters.Below(g, 100);
            return PartyHides(g, type) ? roll < 20 : roll > 70;
        }

        /// <summary>
        /// Where the figure's step ends, and its length, 0 when it may not step now or gets nowhere. In its way stands
        /// something: it slides along (in step movement one cell across, towards the party); right before the party it stops.
        /// One that cannot slide either turns by 45 degrees to one side, a fleeing one round.
        /// </summary>
        [PortedFrom("prophet-code2", "0x00036ba0, 0x00036994")]
        static int Try(GameState g, PlacedObject m, MonsterType type, int index, out int row, out int col)
        {
            var w = m.Walk;
            row = m.Row;
            col = m.Col;
            if ((m.Flags & FigureWalk.ImmobileBit) != 0 || g.StepMovement && (w.Frame & 1) == 0) return 0;
            int length = FigureWalk.StepOf(type, w.Frame);
            if (length == 0) return 0;
            PartyMotion.StepVector(g, length, w.Angle, out int dCol, out int dRow);
            if (Goes(g, index, m.Row + dRow, m.Col + dCol, ref row, ref col)) return length;
            if (!g.StepMovement)
            {
                if (Goes(g, index, m.Row + dRow, m.Col, ref row, ref col) || Goes(g, index, m.Row, m.Col + dCol, ref row, ref col)) return length;
            }
            else
            {
                int to = FigureWalk.Bearing(m.Row, m.Col, g.PartyY, g.PartyX) % 360;
                bool across = w.Angle == 0 || w.Angle == 180;
                int side = across ? (to < 180 ? -0x10000 : 0x10000) : to < 90 || to > 270 ? 0x10000 : -0x10000;
                if (Goes(g, index, m.Row + (across ? 0 : side), m.Col + (across ? side : 0), ref row, ref col)) return length;
            }
            if ((m.Flags & PlacedObject.FleesBit) != 0)
            {
                m.Flags &= ~PlacedObject.FleesBit;
                w.Angle = (w.Angle + 180) % 360;
            }
            else w.Angle = (w.Angle + ((g.Random.Next() >> 14 & 1) != 0 ? 315 : 45)) % 360;
            return 0;
        }

        // The place is free: there; it is the party's: the figure stays, and that ends the tries as well.
        static bool Goes(GameState g, int index, int toRow, int toCol, ref int row, ref int col)
        {
            if (Monsters.FigureFits(g, toRow, toCol, index))
            {
                row = toRow;
                col = toCol;
                return true;
            }
            return PartyMotion.PointNearParty(g, toRow, toCol);
        }

        static bool ComesUp(int type) => type == 6 || type == 0xd;

        /// <summary>The figure comes up, out of the ground or from the dead; types without the pictures stand at once.</summary>
        [PortedFrom("prophet-code2", "0x00036f30")]
        static void Rise(PlacedObject m)
        {
            int state = RisesIn(m.Type);
            if (state == 0) return;
            m.Walk.State = state;
            m.Walk.Frame = state == StateRises ? LastRisePicture : FirstRisePicture;
        }

        /// <summary>The state a type comes up in, 0 for the types without the pictures.</summary>
        static int RisesIn(int type) => type == 1 || type == 5 || type == 6 || type == 0x15 || type == 0x1e ? StateRises : type == 0xd ? StateEmerges : 0;

        /// <summary>What a type shows beside walking, striking and dying: its coming up, and the small figures' own pictures (<see cref="DrawTables.MorePoses"/>).</summary>
        internal static IEnumerable<(int State, int Frame)> MorePoses(int type)
        {
            int state = RisesIn(type);
            for (int f = FirstRisePicture; state != 0 && f <= LastRisePicture; f++) yield return (state, f);
            for (int f = 0; f < (type == EggType ? EggPictures : type == RunnerType ? 4 : 0); f++) yield return (0, f);
        }

        // A figure that rises again gains hit points with every turn, a dead one too, which stands up above ten.
        [PortedFrom("prophet-code2", "0x00036f74")]
        static bool Recover(GameState g, PlacedObject m, MonsterType type)
        {
            if ((m.Flags & RisesBit) == 0) return false;
            int difficulty = (g.Story as ProphetHooks)?.Difficulty ?? 0;
            switch (m.Type)
            {
                case 1: if (m.Hp < 65 + 13 * difficulty) m.Hp += Dice.Roll(g.Random, 2, 6, 0, 0); break;
                case 0x15: if (m.Hp < 45 + 8 * difficulty) m.Hp += Dice.Roll(g.Random, 1, 6, 0, 0); break;
                case 5:
                case 0x1e: if (m.Hp < (5 + difficulty) * type.HitDice) m.Hp += 3; break;
            }
            if (m.Hp <= 10 || !m.Dead) return false;
            m.Dead = false;
            m.Flags = m.Flags & ~AiBits | FigureWalk.AwakeBit;
            Rise(m);
            Growl(g, type);
            return true;
        }

        [PortedFrom("prophet-code2", "0x00036f74, 0x0001014c")]
        [OriginalBug("DF-E340", "the fixture a shape changer leaves got the fractions of its row and column the wrong way round, so away from a cell's middle it stood mirrored in the cell, " +
                                "and on the next visit was not found on the figure's place", "it stands where the figure stood (owner, 22 December 2026)", "0x0001014c")]
        internal static void BecomeFixture(GameState g, PlacedObject m)
        {
            m.Hp = 0;
            m.Absent = true;
            var f = new PlacedObject { Row = m.Row, Col = m.Col, Cell = m.Cell, Type = ShapeFixture, Holds = new[] { -1, -1 } };
            f.Face = (8 - FigureWalk.Bearing(m.Row, m.Col, g.PartyY, g.PartyX) / 45) & 7;
            g.Here.Fixtures.Add(f);
            g.FiguresChanged++;
        }

        // A small figure waits until the party is in the next cell and sees it; then one plays its pictures where it is, the
        // other runs the way it faces until something stops it, and it is gone.
        [PortedFrom("prophet-code2", "0x000367b0")]
        static bool Run(GameState g, PlacedObject m, int index)
        {
            var w = m.Walk;
            if (!w.Stirred)
            {
                if (!Monsters.InView(g, m.Cell) || Math.Abs((m.Col >> 16) - (g.PartyX >> 16)) > 1 || Math.Abs((m.Row >> 16) - (g.PartyY >> 16)) > 1) return false;
                w.Frame = 0;
                return w.Stirred = true;
            }
            if (m.Type == EggType)
            {
                w.Frame = (w.Frame + 1) % EggPictures;
                m.Absent = w.Frame == 0;
                return true;
            }
            if (m.Type != RunnerType) return false;
            PartyMotion.StepVector(g, RunnerStep, w.Angle, out int dCol, out int dRow);
            if (Monsters.FigureFits(g, m.Row + dRow, m.Col + dCol, index))
            {
                m.Row += dRow;
                m.Col += dCol;
                m.Cell = (m.Row >> 16) * g.Here.Data.Width + (m.Col >> 16);
                w.Frame = (w.Frame + 1) & 3;
            }
            else m.Absent = true;
            return true;
        }
    }
}
