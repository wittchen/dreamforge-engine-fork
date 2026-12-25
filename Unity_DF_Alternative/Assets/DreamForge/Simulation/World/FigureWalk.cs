// SPDX-License-Identifier: GPL-3.0-only
// The figures' walk in Menzoberranzan: free angles, waiting times in clock ticks, sleep and waking by distance.
// Strahd's Possession's figures are in Monsters.cs.
using System;
using DreamForge.Core;
using DreamForge.Formats;

namespace DreamForge.Simulation
{
    /// <summary>What a figure's record holds besides place, type, flags and hit points in M (S keeps it in its state word).</summary>
    public sealed class FigureWalkState
    {
        /// <summary>The way it faces, 0 to 359 degrees.</summary>
        public int Angle;
        /// <summary>0 walks or stands, 1 and 2 its attacks, 3 (<see cref="Dying"/>) dies, 4 (<see cref="Hit"/>) was hit and falls back to 0.</summary>
        public int State;
        public const int Dying = 3, Hit = 4;
        /// <summary>The attack of its last strike, 1 or 2 (of the moment, not saved).</summary>
        public int Attack = 1;
        /// <summary>The picture within the state.</summary>
        public int Frame;
        /// <summary>The clock tick from which it acts again.</summary>
        public uint ActsAt;
        /// <summary>Steps left in the present direction.</summary>
        public int StepsLeft;
        /// <summary>The ticks at which being turned, slowed, held and paralysed end.</summary>
        public uint TurnedUntil, SlowUntil, HeldUntil, ParalysedUntil;
        /// <summary>P: the tick at which the poison of a weapon in it ends.</summary>
        public uint PoisonedUntil;
        /// <summary>P: a small figure has begun to run; type 0 has sent its missile.</summary>
        public bool Stirred;
        /// <summary>The items it carries, -1 none.</summary>
        public readonly int[] Carried = { -1, -1, -1 };

        /// <summary>A figure facing the level's eighth <paramref name="facing"/> (0 to 7), which counts the other way round.</summary>
        public static FigureWalkState Facing(int facing) => new FigureWalkState { Angle = ((8 - facing) & 7) * 45 };
    }

    /// <summary>What a figure's step asks for beside its picture (<see cref="FigureWalk.Step"/>).</summary>
    public enum FigureEvent
    {
        None,
        /// <summary>It strikes now (<see cref="FigureCombat.Blow"/>).</summary>
        Strikes,
        /// <summary>It has fallen, dead (<see cref="IStoryHooks.FigureFell"/>).</summary>
        Fell,
    }

    /// <summary>One world step of a figure that walks freely, by its number in the level (<see cref="WorldNumbers.FigureStep"/>); whether what is drawn of it changed.</summary>
    public delegate bool FigureStepRule(GameState g, int index, out FigureEvent happens);

    public static class FigureWalk
    {
        // Bits of a figure's flag word in M; dead, absent, flees and slow are PlacedObject's.
        public const int TurnedBit = 0x01, ImmobileBit = 0x04, HeldBit = 0x08, ParalysedBits = 0x440, AwakeBit = 0x10000000, AsleepBit = 0x20000000;
        const int ParalysedBit = 0x400, AiBits = AwakeBit | AsleepBit;

        const int Cell = 0x10000;
        /// <summary>The ticks a figure rests after an attack.</summary>
        const int AfterAttack = 0x24;

        /// <summary>
        /// One world step of figure <paramref name="index"/> of the current level: nothing while it is dead, away or still
        /// waiting. Else it acts by its state (walking or standing; an attack's pictures, in one of which it strikes, then
        /// a pause; dying; back to standing) and waits its type's ticks, three times as long when slow. Returns whether what
        /// is drawn of it changed; <paramref name="happens"/> says what the caller has to let happen.
        /// </summary>
        [PortedFrom("menzo-code2", "0x00030300")]
        [NotOriginal(NotOriginalKind.Addition, "the waiting time divided by the game's figure pace (GameState.FigurePace, rounded), of an attack as of a step; Thomas, 17.12.2026, of Strahd: 'die geschwindigkeit im spiel eben war viel zu hoch'; for M confirmed at the stage's acceptance (Thomas, 22.12.2026)")]
        [OriginalBug("DF-E442", "a figure the spell of confusion had struck stayed harmless for good: only its next action was put off, the mark that keeps it from walking and striking was never taken away",
                     "Thomas, 22.12.2026: the mark goes with the four hours the spell sets", "0x0001ce80, 0x0002fb00")]
        public static bool Step(GameState g, int index, out FigureEvent happens)
        {
            happens = FigureEvent.None;
            var m = g.Here.Monsters[index];
            var w = m.Walk;
            if (m.Absent || m.Dead || HeldByMissile(g, m) || g.Clock.Ticks <= w.ActsAt) return false;
            m.Flags &= ~ImmobileBit;                 // the time it could not act is over
            var type = g.TypeNumbered(m.Type);
            int delay = 0;
            bool changed = false;
            switch (w.State)
            {
                case 0:
                    if ((m.Flags & (AiBits | PlacedObject.ErraticBit)) != 0) changed = Walk(g, m, type, index);
                    else if (type.Frames != 0)
                    {
                        w.Frame = (w.Frame + 1) % type.Frames;
                        if (w.Frame == 0) delay = Monsters.Below(g, 8);
                        changed = type.Frames > 1;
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
                        w.State = 0;
                        delay = AfterAttack;
                    }
                    changed = true;
                    break;
                case FigureWalkState.Dying:
                    w.Frame = (w.Frame + 1) % 4;
                    if (w.Frame == 0)
                    {
                        Fall(m);
                        happens = FigureEvent.Fell;
                    }
                    changed = true;
                    break;
                case FigureWalkState.Hit:
                    w.State = 0;
                    changed = true;
                    break;
            }
            delay += type.Wait;
            if ((m.Flags & PlacedObject.SlowBit) != 0) delay *= 3;
            if (g.FigurePaceNow > 0 && g.FigurePaceNow < 100) delay = (delay * 100 + g.FigurePaceNow / 2) / g.FigurePaceNow;
            w.ActsAt = g.Clock.Ticks + (uint)delay;
            return changed;
        }

        // A missile that holds lies exactly where the figure stands.
        [PortedFrom("menzo-code2", "0x000394ac")]
        static bool HeldByMissile(GameState g, PlacedObject m) =>
            g.Combat.HoldingMissile >= 0 && g.Missiles.Exists(x => x.Type == g.Combat.HoldingMissile && x.Row == m.Row && x.Col == m.Col);

        /// <summary>A flying figure with this bit stays on the floor until the next full hour.</summary>
        public const int KeptDownBit = 0x1000;
        const int HeightStep = 10, Highest = 0xD3;

        // A floating or flying figure that nothing keeps down comes one step nearer to the party's height.
        [PortedFrom("menzo-code2", "0x0002fb00")]
        static void FollowHeight(GameState g, PlacedObject m)
        {
            if ((m.Flags & KeptDownBit) != 0 || Array.IndexOf(g.Numbers.FlyingFigures, m.Type) < 0) return;
            int above = g.PartyHeight - g.Numbers.HeightOnFloor - m.Raise;
            if (Math.Abs(above) < HeightStep) return;
            m.Raise = Math.Max(0, Math.Min(Highest, m.Raise + (above > 0 ? HeightStep : -HeightStep)));
            g.FiguresChanged++;
        }

        // A figure that is awake, asleep or wandering: its timed states end, it wakes or falls asleep, then a wandering
        // one walks its random direction and an awake one turns to the party and walks.
        [PortedFrom("menzo-code2", "0x0002fb00")]
        static bool Walk(GameState g, PlacedObject m, MonsterType type, int index)
        {
            var w = m.Walk;
            FollowHeight(g, m);
            EndStates(g, m);
            if ((m.Flags & (HeldBit | ParalysedBit)) != 0) return false;
            int dx = Math.Abs(m.Col - g.PartyX), dy = Math.Abs(m.Row - g.PartyY);
            if ((m.Flags & AsleepBit) == 0)
            {
                if (dx >= g.Numbers.SleepDistance && dy >= g.Numbers.SleepDistance) m.Flags = m.Flags & ~AiBits | AsleepBit;
            }
            else if (dx <= g.Numbers.WakeDistance && dy <= g.Numbers.WakeDistance) m.Flags = m.Flags & ~AiBits | AwakeBit;

            int angle = w.Angle, row, col;
            if ((m.Flags & PlacedObject.ErraticBit) != 0)
            {
                if (w.StepsLeft > 0) w.StepsLeft--;
                if (w.StepsLeft == 0)
                {
                    w.Angle = Monsters.Below(g, 360);
                    w.StepsLeft = Monsters.Below(g, 25) & 0xF;
                }
                if (g.StepMovement) w.Angle = Quarter(w.Angle);
                int pace = Try(g, m, type, index, out row, out col);
                if (pace == 0) w.StepsLeft = 0;
                if (pace != 0 && row == m.Row && col == m.Col) return w.Angle != angle;
                Take(g, m, type, row, col);
                return true;
            }
            if ((m.Flags & AwakeBit) == 0) return false;

            if (dx < Cell || dy < Cell) w.StepsLeft = 0;
            if (w.StepsLeft > 0) w.StepsLeft--;
            else
            {
                int to = Bearing(m.Row, m.Col, g.PartyY, g.PartyX);
                if ((m.Flags & (PlacedObject.FleesBit | TurnedBit)) != 0 || PartyInvisible(g)) to += 180;
                to %= 360;
                w.Angle = g.StepMovement ? Quarter(to) : to;
            }
            int speed = Try(g, m, type, index, out row, out col);
            var role = Monsters.Role(g, m.Type);
            // A figure that was stopped would strike; so would one that shoots, or is always ready to.
            bool strikes = true, moved = speed == 0 || row != m.Row || col != m.Col;
            if (moved)
            {
                strikes = role == FigureRole.Poised || (type.AttackFlags & NpcAttack.Ranged) != 0
                          || type.Attacks == 2 && (type.SecondAttack.Flags & NpcAttack.Ranged) != 0;
                Take(g, m, type, row, col);
            }
            if (Array.IndexOf(g.Combat.SparingTypes, m.Type) >= 0 && Array.Exists(g.Party, p => p != null && (p.Status & ItemRules.StatusGone) == 0 && p.HasEffect(g.Combat.SparedEffect))) strikes = false;
            if (g.StepMovement)
            {
                int cols = Math.Abs((m.Col >> 16) - (g.PartyX >> 16)), rows = Math.Abs((m.Row >> 16) - (g.PartyY >> 16));
                if (cols + rows == 1) strikes = true;
            }
            if (strikes)
            {
                int attack = g.Numbers.FiguresFight ? FigureCombat.Choose(g, m, type) : 0;
                if (attack != 0)
                {
                    w.State = attack;
                    w.Frame = 0;
                    return true;
                }
            }
            else if ((type.Growl != 0 || role == FigureRole.Grumbler) && Monsters.Below(g, 1000) > (Heard(g) ? 975 : 996))
                SoundQueue.Queue(g, type.Growl + g.MonsterSoundBase, SoundQueue.FullVolume, 0, 1);
            return moved || w.Angle != angle;
        }

        [PortedFrom("menzo-code2", "0x00039500")]
        static bool Heard(GameState g) => g.Combat.ListeningEffect >= 0 && Array.Exists(g.Party, p => p != null && p.Status < CombatRules.StatusParalysed && p.HasEffect(g.Combat.ListeningEffect));

        /// <summary>The figure's states whose time is over end: slowed, turned, held, paralysed.</summary>
        public static void EndStates(GameState g, PlacedObject m)
        {
            var w = m.Walk;
            uint now = g.Clock.Ticks;
            if ((m.Flags & PlacedObject.SlowBit) != 0 && now > w.SlowUntil) { w.SlowUntil = 0; m.Flags &= ~PlacedObject.SlowBit; }
            if ((m.Flags & TurnedBit) != 0 && now > w.TurnedUntil) { w.TurnedUntil = 0; m.Flags &= ~TurnedBit; }
            if ((m.Flags & HeldBit) != 0 && now > w.HeldUntil) { w.HeldUntil = 0; m.Flags &= ~HeldBit; }
            if ((m.Flags & ParalysedBits) != 0 && now > w.ParalysedUntil) { w.ParalysedUntil = 0; m.Flags &= ~ParalysedBits; }
        }

        // Where the step of the figure's picture along its angle ends, and the step's length, 0 when it may not step now
        // (unable to move, or in step movement on an even picture). A figure in whose way something stands stays, and counts
        // as free all the same: the original slides it along the wall and lets it dodge only when the point is away from
        // the party, but asks that of the party's own place.
        [PortedFrom("menzo-code2", "0x0002f7c8, 0x0002f8e0")]
        [OriginalBugKept("DF-E250", "Thomas, 22.12.2026: as the original - a figure stops at the first corner; the sliding along walls and the dodge by 45 or 315 degrees " +
                                    "that the program holds never run", "0x0002f7c8")]
        static int Try(GameState g, PlacedObject m, MonsterType type, int index, out int row, out int col)
        {
            var w = m.Walk;
            row = m.Row;
            col = m.Col;
            if ((m.Flags & ImmobileBit) != 0 || g.StepMovement && (w.Frame & 1) == 0) return 0;
            int length = StepOf(type, w.Frame);
            if (length == 0) return 0;
            PartyMotion.StepVector(g, length, w.Angle, out int colStep, out int rowStep);
            if (Monsters.FigureFits(g, row + rowStep, col + colStep, index))
            {
                row += rowStep;
                col += colStep;
            }
            return length;
        }

        /// <summary>The figure stands at (<paramref name="row"/>, <paramref name="col"/>) now and takes its next walking picture.</summary>
        public static void Take(GameState g, PlacedObject m, MonsterType type, int row, int col)
        {
            m.Row = row;
            m.Col = col;
            m.Cell = (row >> 16) * g.Here.Data.Width + (col >> 16);
            if (type.Frames != 0) m.Walk.Frame = (m.Walk.Frame + 1) % type.Frames;
        }

        /// <summary>The length of the step in picture <paramref name="frame"/>: the record holds four; from picture 4 on the original reads the words behind them.</summary>
        [OriginalBugKept("DF-E251", "Thomas, 22.12.2026: as the original - the step lengths of pictures 4 to 7 are the resistance and immunity words " +
                                    "(one walking type of the game's data has more than four pictures)", "0x0002f8e0")]
        public static int StepOf(MonsterType type, int frame)
        {
            if (frame < type.Steps.Length) return type.Steps[frame];
            int word = frame < 6 ? type.Resistance : type.Immunity;
            return (word >> 16 * (frame & 1)) & 0xFFFF;
        }

        /// <summary>
        /// The angle from a figure to the party, 0 to 360 degrees (0 towards rising rows, 90 towards falling columns): the
        /// arc tangent of the two distances' ratio cut to 1/256, above 16 to 1/16 and above 256 to whole, rounded to degrees
        /// (the original's three tables).
        /// </summary>
        [PortedFrom("menzo-code2", "0x00010690")]
        public static int Bearing(int row, int col, int partyRow, int partyCol)
        {
            long dy = (long)partyRow - row, dx = (long)col - partyCol;
            int quarter = 0;
            if (dy < 0) { quarter = 2; dy = -dy; }
            if (dx < 0) { quarter |= 1; dx = -dx; }
            int a = 90;
            if (dy != 0)
            {
                long ratio = (dx << 8) / dy;
                int shift = ratio < 0x100 ? 0 : ratio < 0x1000 ? 4 : 8;
                if (ratio < 0x10000) a = (int)Math.Round(Math.Atan((ratio >> shift << shift) / 256.0) * (180 / Math.PI));
            }
            return quarter == 0 ? a : quarter == 1 ? 360 - a : quarter == 2 ? 180 - a : 180 + a;
        }

        /// <summary>Step movement's four directions (the original's rounding).</summary>
        public static int Quarter(int angle) => (angle / 45 + 1) % 8 / 2 * 90;

        /// <summary>Whether a living member is invisible, which turns the figures away.</summary>
        public static bool PartyInvisible(GameState g)
        {
            for (int i = 0; i < GameState.PartySize; i++)
                if (g.Party[i].Status < CombatRules.StatusDead && (g.Party[i].Effects & CombatRules.EffectInvisible) != 0) return true;
            return false;
        }

        /// <summary>
        /// Figure <paramref name="index"/> of the current level dies where it is: what it carries falls to the floor (to the
        /// party's place where it cannot lie, so also while the figure itself still stands there), then it lies on the
        /// ground, dead. What the story does for single types is not here.
        /// </summary>
        [PortedFrom("menzo-code2", "0x00043458, 0x00030120")]
        [NotOriginal(NotOriginalKind.Placeholder, "what follows in the story when one of its four types dies (IStoryHooks.FigureFell) does not here; nobody arrives where one of them stands")]
        public static void Die(GameState g, int index)
        {
            var m = g.Here.Monsters[index];
            DropCarried(g, m, true);
            Fall(m);
        }

        /// <summary>Figure <paramref name="index"/> of the current level leaves it, and what it carries stays on the floor as when it dies.</summary>
        [PortedFrom("prophet-code2", "0x0004ec3c")]
        public static void Leave(GameState g, int index)
        {
            var m = g.Here.Monsters[index];
            DropCarried(g, m, true);
            m.Absent = true;
        }

        /// <summary>What figure <paramref name="m"/> carries falls to the floor where it stands, or, with <paramref name="fits"/>, at the party where it cannot lie; whether there was anything.</summary>
        internal static bool DropCarried(GameState g, PlacedObject m, bool fits)
        {
            bool any = false;
            var carried = m.Walk?.Carried ?? Array.Empty<int>();
            for (int k = 0; k < carried.Length; k++)
            {
                if (carried[k] < 0) continue;
                any = true;
                int row = m.Row, col = m.Col;
                if (fits && g.StepMovement)
                {
                    row = row & ~0xFFFF | PartyMotion.CellCentre;
                    col = col & ~0xFFFF | PartyMotion.CellCentre;
                }
                if (fits && !FloorItems.MissileFits(g, row, col))
                {
                    row = g.PartyY;
                    col = g.PartyX;
                }
                FloorItems.Drop(g, g.Numbers.AheadColumn, carried[k], 0, col, row, false, false);
                carried[k] = -1;
            }
            return any;
        }

        static void Fall(PlacedObject m)
        {
            m.Raise = 0;
            m.Dead = true;
        }
    }
}
