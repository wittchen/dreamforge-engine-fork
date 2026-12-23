// SPDX-License-Identifier: GPL-3.0-only
// Stone Prophet: its missiles' own ways: which fly and which burn on their place for a time, the fire that sets webs alight,
// the will-o'-the-wisp that never stops, and what each does to the party and the figures it meets. The addresses are the
// original program's.
using System;
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public static class ProphetMissiles
    {
        /// <summary>The fire that burns on its place, and the light that wanders about.</summary>
        public const int Fire = 8, Wisp = 0x1a;
        internal const int Bolt = 1;
        /// <summary>The weapon a spell puts into the hand, thrown: it comes back.</summary>
        internal const int Returning = 0xd;
        /// <summary>The fire that goes on burning in the figure it strikes.</summary>
        const int Clinging = 0x16;
        const int SlowBolt = 5, Hold = 7;
        /// <summary>A figure's bite sent from afar, which keeps its sender (<see cref="PlacedObject.Sender"/>).</summary>
        internal const int Bite = 0x18;

        /// <summary>The dice of each type; the ones without do harm by a rule of their own or none.</summary>
        [PortedFrom("prophet-code2", "0x0008316c")]
        static readonly MissileDie[] Harm =
        {
            new MissileDie(1, 6, 0, true), new MissileDie(1, 6, 0, true), new MissileDie(2, 4, 0, false), new MissileDie(1, 4, 1, true),
            new MissileDie(4, 6, 0, false), default, new MissileDie(1, 4, 0, true), default,
            new MissileDie(1, 2, 0, false), default, default, default,
            new MissileDie(2, 4, 0, false), new MissileDie(1, 4, 0, true), default, new MissileDie(1, 4, 0, false),
            new MissileDie(4, 1, 0, false), default, default, default,
            new MissileDie(2, 8, 0, false), default, new MissileDie(4, 4, 0, false), new MissileDie(2, 4, 0, false),
            new MissileDie(4, 4, 0, false), new MissileDie(6, 6, 0, false), default,
        };

        /// <summary>The sounds of a launch and of an impact, from the combat's; -1 none.</summary>
        [PortedFrom("prophet-code2", "0x00095178, 0x0001b120")]
        static readonly int[] LaunchSounds = { 27, 54, 43, 13, 29, 77, 56, 101, 7, 44, 32, 81, 105, 99, 100, 107, 107, -1, 41, 39, 85, 42, 74, 92, 103, 61, -1 };

        static int ImpactSound(int type) => type switch { 0 => 0x1c, 0xc => 0x1c, 1 => 0x37, 4 => 0x1e, 6 => 0x39, _ => -1 };

        /// <summary>The bits of a figure type's resistance that spare it a missile's harm.</summary>
        [PortedFrom("prophet-code2", "0x0001a5fc")]
        static int SparedBy(int type) => type switch
        {
            0 => 0x2100, 4 => 0x2100, 0xa => 0x2100, 0xc => 0x2100, 0x14 => 0x2100, 1 => 0x300, 2 => 0x900, 3 => 0x900, 9 => 0x900, 0x19 => 0x900,
            SlowBolt => 0x180, 6 => 0x100, Hold => 0x400, Bite => 0x400, Fire => 0x2000, 0xb => 0x80000, 0xf => 0x10000, 0x10 => 0x10000, 0x16 => 0x1100, 0x17 => 0x1100,
            _ => 0,
        };

        [PortedFrom("prophet-code2", "0x00043f74, 0x00043fc8")]
        static bool Hot(int type) => type == 0 || type == 4 || type == Fire || type == 0xa || type == 0xc || type == 0x14;
        static bool Cold(int type) => type == 2 || type == 3 || type == 9 || type == 0x19;
        /// <summary>How far above the floor's zero a trap's or figure's missile is (<see cref="PlacedObject.Raise"/>).</summary>
        const int TrapRaise = -0x40;
        /// <summary>The types a member's spell sends as low as a trap does; the others leave at the party's own height.</summary>
        [PortedFrom("prophet-code2", "0x0001ed0c")]
        static readonly int[] Sunk = { 2, 3, 4, 6, 0xc, 0x14, 0x16, 0x17, 0x18, 0x19 };
        /// <summary>More of them than this, and one that meets a wall is gone.</summary>
        const int WispsStay = 75;
        const int WebBit = 0x4000;

        [PortedFrom("prophet-code2", "0x00043d98")]
        public static bool Flies(int type) => type <= 6 || type == 0xc || type == 0xd || type == 0x14 || type >= 0x16 && type <= 0x1a;

        [PortedFrom("prophet-code2", "0x00043e54")]
        static bool Timed(int type) => type == 5 || type >= 7 && type <= 0xb || type >= 0xe && type <= 0x10 || type == 0x12 || type == 0x13 || type == 0x15;

        /// <summary>How many cells round a flying missile the webs catch fire; 0: it is not hot.</summary>
        [PortedFrom("prophet-code2", "0x0003da98")]
        static int Heat(int type) => type switch { 4 => 1, 8 => 2, 0xc => 3, 0 => 4, 0xa => 5, 0x14 => 6, _ => 0 };

        /// <summary>
        /// A missile of a trap or figure stands at (<paramref name="row"/>, <paramref name="col"/>), heading
        /// <paramref name="angle"/> degrees; one that lasts a time ends after <paramref name="ticks"/> of the game clock. None
        /// when as many as the game holds are there.
        /// </summary>
        [NotOriginal(NotOriginalKind.Addition, "session, 23 December 2026: what burns by itself is as strong as on the lowest difficulty; the original counted 5 to 7 for it, which only who is warded against fire would feel")]
        [PortedFrom("prophet-code2", "0x00042f70")]
        public static PlacedObject Place(GameState g, int type, int angle, int ticks, int row, int col)
        {
            if (g.Missiles.Count >= Missiles.Max) return null;
            var m = new PlacedObject { Row = row, Col = col, Type = type, Owner = Missiles.CasterTrap, Raise = TrapRaise };
            Turn(m, angle);
            m.Cell = CellOf(g, row, col);
            if (type == Returning) m.Top = 1;       // on its way out
            if (Timed(type)) m.Count = g.Clock.GameClock + ticks;
            g.Missiles.Add(m);
            g.MissileCount = g.Missiles.Count;
            g.FiguresChanged++;
            return m;
        }

        /// <summary>
        /// A missile flies from (<paramref name="row"/>, <paramref name="col"/>): heard when a member sends it or its place is
        /// in view, and brought clear at once of the figures round a trap or a figure, of the party round a member. A bite
        /// keeps what figure sent it and with which attack (<paramref name="sender"/>: the type, the flags 8 bits higher). One that
        /// stands on its place does so for <paramref name="life"/> ticks. A member who sends one is no longer unseen;
        /// it flies <paramref name="low"/> from a wand, whatever its type.
        /// </summary>
        [PortedFrom("prophet-code2", "0x00042f70, 0x0004370c")]
        [OriginalBug("DF-E378", "on the lowest difficulty the strength of the missiles of traps and figures was read behind the party's four records, from bits of the quest flags",
                     "their strength is 1 there and 5, 6 and 7 on the others (session, 23 December 2026, as Thomas decided for Menzoberranzan)", "0x0001a5fc, 0x0001ac34")]
        [OriginalBug("DF-E376", "on its way out of the figures a missile passed by number 5 and the difficulty of the list, not by the one that sent it",
                     "it is brought clear of every figure (as Thomas decided for Menzoberranzan)", "0x00042f70")]
        public static IEnumerable<Request> Launch(GameState g, int type, int angle, int caster, int row, int col, int sender = 0, int life = 0, bool low = false)
        {
            bool member = caster >= 0 && caster < GameState.PartySize;
            if (member) CombatRules.BreakInvisibility(g, caster);
            var m = Place(g, type, angle, Math.Max(life, 0), row, col);
            if (m == null) yield break;
            m.Owner = member ? caster : Missiles.CasterTrap + ((g.Story as ProphetHooks)?.Difficulty ?? 0);
            if (member && !low && Array.IndexOf(Sunk, type) < 0) m.Raise = 0;
            m.Sender = sender;
            int sound = type >= 0 && type < LaunchSounds.Length ? LaunchSounds[type] : -1;
            if (sound != -1 && Heard(g, m)) SoundQueue.Queue(g, g.CombatSoundBase + sound, SoundQueue.FullVolume, 0, 1);
            var done = new Out<bool>();
            while (Flies(type) && !done.Value && (member ? PartyMotion.PointNearParty(g, m.Row, m.Col) : PartyMotion.HitsMonster(g, m.Row, m.Col, PartyMotion.MoverMissile)))
            {
                yield return Request.Call(Fly(g, m, !member, member, done));
                if (!member) NextPicture(g, m);
                if (type != Returning || m.Top != 0) continue;
                Missiles.BackInHand(g, caster);     // what it met stood right before the party
                done.Value = true;
            }
            if (done.Value) Missiles.RemoveRecord(g, m, 0);
        }

        static bool Heard(GameState g, PlacedObject m) => m.Owner < GameState.PartySize || Monsters.InView(g, m.Cell);

        /// <summary>One world step of a missile (<see cref="WorldNumbers.MissileStep"/>): what flies meets what is in its way, what stands harms who stands in it, a fire once in the round of its pictures.</summary>
        [PortedFrom("prophet-code2", "0x00042dcc")]
        public static IEnumerable<Request> Step(GameState g, PlacedObject m, Out<bool> done)
        {
            done.Value = false;
            if (g.WorldActive != 0)
            {
                if (Flies(m.Type)) yield return Request.Call(Fly(g, m, true, true, done));
                else if ((m.Type != Fire || m.Frame == 0) && !FloorItems.MissileFits(g, m.Row, m.Col))
                {
                    yield return Request.Call(HitParty(g, m, new Out<bool>()));
                    HitFigures(g, m);
                }
                if (Timed(m.Type) && m.Count < g.Clock.GameClock) done.Value = true;
                if (done.Value) yield break;
            }
            NextPicture(g, m);
        }

        static void NextPicture(GameState g, PlacedObject m)
        {
            int frames = m.Type >= 0 && m.Type < g.MissileTypes.Length ? g.MissileTypes[m.Type].Frames : 0;
            if (frames != 0) m.Frame = (m.Frame + 1) % frames;
        }

        const int BouncingLevel = 0x37;

        // A flying missile's step: three quarters of a cell, one type slower and the wisp a sixth of a cell in a new random
        // direction each time. What bars the way ends it, a wall also the ones that fly through figures and the party.
        [PortedFrom("prophet-code2", "0x000427b0, 0x0003dbec")]
        [OriginalBug("DF-E562", "a missile that met the party on its way out of the figures was not used up by that and struck a second time", "session, 23 December 2026: it strikes once", "0x000428f9")]
        static IEnumerable<Request> Fly(GameState g, PlacedObject m, bool hitsParty, bool hitsFigures, Out<bool> done)
        {
            int length = m.Type == SlowBolt ? 0x5555 : m.Type == Wisp ? 0x28b6 : Missiles.StepDistance;
            if (m.Type == Wisp) Turn(m, Monsters.Below(g, 80) * 45 / 10);
            int row = m.Row, col = m.Col;
            PartyMotion.StepVector(g, length, m.Direction, out int dCol, out int dRow);
            m.Row += dRow;
            m.Col += dCol;
            m.Cell = CellOf(g, m.Row, m.Col);
            if (m.Type == Returning)
            {
                TurnOrArrive(g, m, hitsParty, done);
                yield break;
            }
            if (Heat(m.Type) > 0) Ignite(g, m.Type, m.Col >> 16, m.Row >> 16);
            if (FloorItems.MissileFits(g, m.Row, m.Col)) yield break;
            var met = new Out<bool>();
            if (hitsParty) yield return Request.Call(HitParty(g, m, met));
            if (hitsFigures && HitFigures(g, m)) met.Value = true;
            bool wall = !InMap(g, m.Col >> 16, m.Row >> 16) || (g.Here.Data.WordAt(m.Cell) & 0x3F) != 0;
            bool both = hitsParty && hitsFigures;
            PlayImpact(g, m);
            if (!wall)
            {
                done.Value = (both || met.Value) && m.Type != Bolt && m.Type != SlowBolt && m.Type != Wisp;
                yield break;
            }
            bool bounces = m.Type == Bolt && g.Level == BouncingLevel;
            done.Value = m.Type == Wisp ? g.Missiles.Count > WispsStay : !bounces || g.Missiles.Count >= Missiles.Max;
            if (done.Value) yield break;
            m.Row = row;
            m.Col = col;
            m.Cell = CellOf(g, row, col);
            if (bounces) Turn(m, Bounced(g, m.Direction));
        }

        /// <summary>The thrown weapon goes no further from the party than this many cells, in either direction of the map.</summary>
        const int ReturningReach = 15;

        // The thrown weapon after a step: a figure, whom it hits, a wall or the end of its reach turns it back; on its way
        // back it hits nobody, and the first thing in its way, the party or not, is the end: the hand has it again.
        [PortedFrom("prophet-code2", "0x000427b0, 0x00042f70")]
        [OriginalBug("DF-E451", "thrown slantwise it was still over the party after its first step, was taken for one on its way back and struck nobody",
                     "as confirmed for Menzoberranzan (owner, 23 December 2026): only a figure or the end of its way turns it", "0x00042bcb")]
        static void TurnOrArrive(GameState g, PlacedObject m, bool worldStep, Out<bool> done)
        {
            bool free = FloorItems.MissileFits(g, m.Row, m.Col);
            if (free && Math.Abs((m.Row >> 16) - (g.PartyY >> 16)) < ReturningReach && Math.Abs((m.Col >> 16) - (g.PartyX >> 16)) < ReturningReach) return;
            if (m.Top == 0)
            {
                done.Value = true;
                Missiles.BackInHand(g, m.Owner);
                return;
            }
            bool met = !free && HitFigures(g, m);
            if (!free && !worldStep && !met && InMap(g, m.Col >> 16, m.Row >> 16) && (g.Here.Data.WordAt(m.Cell) & 0x3F) == 0) return;      // the party it leaves
            m.Top = 0;
            Turn(m, (m.Direction + 180) % 360);
        }

        // Mostly straight back, else to a side.
        [PortedFrom("prophet-code2", "0x000427b0")]
        static int Bounced(GameState g, int angle)
        {
            if (Monsters.Below(g, 100) < 75) return (angle + 180) % 360;
            int roll = Monsters.Below(g, 100);
            if (roll == 80) return angle;
            int turn = roll < 40 ? 90 : roll < 80 ? 45 : Monsters.Below(g, 360);
            return (angle + (Monsters.Below(g, 100) < 50 ? turn : 360 - turn)) % 360;
        }

        [PortedFrom("prophet-code2", "0x0001b120")]
        static void PlayImpact(GameState g, PlacedObject m)
        {
            int sound = ImpactSound(m.Type);
            if (sound != -1 && Heard(g, m)) SoundQueue.Queue(g, g.CombatSoundBase + sound, SoundQueue.FullVolume, 1, 1);
        }

        // What multiplies the dice of a type that has a strength: 5 to 7 for a trap's or figure's by the difficulty, 1 on the
        // lowest, a member's mage level.
        static int Strength(GameState g, PlacedObject m) => m.Owner > Missiles.CasterTrap ? m.Owner : m.Owner == Missiles.CasterTrap ? 1 : Missiles.MageLevel(g, m.Owner);

        static MissileDie DiceOf(int type) => type >= 0 && type < Harm.Length ? Harm[type] : default;

        const int MissesBy = 72, DazeStep = 0x438;

        /// <summary>
        /// Missile <paramref name="m"/> against the enemies whose place holds it; whether there was one. Its resistance spares
        /// a figure the harm. What burns keeps two types from rising again; cold hurts one type twice as much and two more, heat
        /// those two less.
        /// </summary>
        [PortedFrom("prophet-code2", "0x0001a5fc")]
        [OriginalBug("DF-E563", "the slow cloud (type 5) did nothing to figures: its rule stood behind the one that a missile without dice does no harm", "its rule holds (owner, 23 December 2026)", "0x0001a752, 0x0001a905")]
        public static bool HitFigures(GameState g, PlacedObject m)
        {
            bool met = false;
            var dice = DiceOf(m.Type);
            for (int i = 0; i < g.Here.Monsters.Count; i++)
            {
                var figure = g.Here.Monsters[i];
                if (figure.Absent || figure.Dead || figure.Walk.State == FigureWalkState.Dying || !ProphetFigures.Hostile(g, figure)) continue;
                var type = g.TypeNumbered(figure.Type);
                if (!Missiles.InSquare(m.Row, m.Col, figure.Row, figure.Col, type.Radius)) continue;
                met = true;
                if ((type.Resistance & SparedBy(m.Type)) != 0 || (m.Type == Hold || m.Type == Bite) && type.IsUndead) continue;
                if (m.Type == Fire && (figure.Type == 1 || figure.Type == ProphetCombat.Type15 || figure.Type == ProphetCombat.Type1E)) continue;
                if (m.Type == Hold)
                {
                    figure.Flags |= ProphetFigures.DazedBit;
                    figure.Walk.ParalysedUntil = g.Clock.Ticks + (uint)(Dice.Roll(g.Random, 1, 4, 1, 0) * DazeStep);
                }
                if (m.Type == Clinging)
                {
                    figure.Flags = figure.Flags & ~ProphetFigures.DazedBit | ProphetFigures.BurningBit;
                    figure.Walk.ParalysedUntil = g.Clock.Ticks + (uint)(Dice.Roll(g.Random, 1, 4, 1, 0) * DazeStep);
                }
                if (m.Type == SlowBolt) FigureCombat.Hurt(g, i, CloudHarm(g, figure, type));
                if (dice.Count == 0 || (m.Type == 0xf || m.Type == 0x10) && Monsters.Below(g, 100) < MissesBy) continue;
                if (ProphetCombat.RisesAgain(figure.Type) && (Hot(m.Type) || m.Type == 0x16 || m.Type == 0x17)) figure.Flags &= ~ProphetFigures.RisesBit;
                int damage = Dice.Roll(g.Random, dice.Count, dice.Sides, dice.Add, 0);
                if (dice.Multiply) damage *= Strength(g, m);
                else if (m.Type == 0xf) damage *= Strength(g, m) / 3;
                bool feelsBoth = figure.Type == 0xa || figure.Type == 0x1f;
                if (dice.Multiply || m.Type == 0xf) { }     // no more and no less for these
                else if (Cold(m.Type)) damage = figure.Type == 0x13 ? damage * 2 : feelsBoth ? damage + dice.Count : damage;
                else if (Hot(m.Type) && feelsBoth) damage -= dice.Count;
                if (damage >= 0) FigureCombat.Hurt(g, i, damage);
            }
            return met;
        }

        const int NoFireFlag = 99, FireRing = 0x36, FireResistance = 0x13, ShockWard = 0x10, WrappedHealing = 0x23, FlyingHeight = 0x134;

        /// <summary>
        /// Missile <paramref name="m"/> against the party when it is at its place (<paramref name="met"/>): every member who can
        /// act takes its dice, half of them with a saving throw. A flag keeps all fire off, a ring, an effect or an item in hand
        /// help against fire or lightning, and four types have rules of their own.
        /// </summary>
        [PortedFrom("prophet-code2", "0x0001ac34, 0x0002229c")]
        [OriginalBug("DF-E556", "the paralysis, poison and blindness of a bite sent from afar were asked for only at the launch, when it had not arrived yet: they came with the next launch of any figure, and that one's, or never",
                     "they work where it strikes, as the figure that sent it has them (owner, 23 December 2026)", "0x00022616, 0x0001ac34")]
        [OriginalBug("DF-E558", "types 0xf and 0x10 miss a member in 72 of 100 cases, and after the first one missed they missed all the others", "session, 23 December 2026: a roll for each", "0x0001ac34")]
        [OriginalBug("DF-E371", "what wards a member against fire or lightning made its saving throw harder", "it helps (as Thomas decided for Menzoberranzan)", "0x00021c0c")]
        public static IEnumerable<Request> HitParty(GameState g, PlacedObject m, Out<bool> met)
        {
            if (!Missiles.InSquare(m.Row, m.Col, g.PartyY, g.PartyX, Missiles.PartyHitRadius)) yield break;
            met.Value = true;
            var dice = DiceOf(m.Type);
            bool hot = Hot(m.Type);
            for (int i = 0; i < GameState.PartySize; i++)
            {
                var c = g.Party[i];
                if ((c.Status & CombatRules.StatusCannotAct) != 0 || hot && g.TestQuestFlag(NoFireFlag) != 0) continue;
                int helps = 0, damage = 0;
                if (dice.Count != 0) damage = Dice.Roll(g.Random, dice.Count, dice.Sides, dice.Add, 0) * (dice.Multiply ? Strength(g, m) : 1);
                if (hot && c.Race == ProphetItems.WrappedRace) MemberEffects.Clear(c, WrappedHealing);
                if (dice.Count != 0 && (hot && (GameClock.WearsRing(c, FireRing) || c.HasEffect(FireResistance)) || m.Type == Bolt && ProphetCombat.InHand(c, ShockWard)))
                {
                    damage = Dice.Roll(g.Random, dice.Count, dice.Sides - 2, dice.Add, 0) * Strength(g, m);
                    helps = 2;
                }
                switch (m.Type)
                {
                    case Bite:
                        if (m.Sender != 0) ProphetCombat.Afflict(g, m.Sender & 0xFF, m.Sender >> 8, i, true);
                        break;
                    case SlowBolt:
                        if (m.Frame == 0 && c.Race == ProphetItems.DeadRace) continue;
                        damage = CloudHarm(g, m, i);
                        break;
                    case Hold:
                        if (c.Race == ProphetItems.DeadRace) continue;
                        if (CombatRules.SavingThrow(g, i)) break;
                        c.Status |= ProphetCombat.StatusDazed;
                        c.DazedUntil = g.Clock.GameClock + Dice.Roll(g.Random, 1, 4, 1, 0) * DazeStep;
                        break;
                    case 0xf:
                    case 0x10:
                        if (Monsters.Below(g, 100) < MissesBy) damage = 0;
                        break;
                    case Fire:
                        if (g.PartyHeight > FlyingHeight) damage = 0;
                        break;
                }
                if (CombatRules.SavingThrowSpell(g, i, helps) && m.Type != SlowBolt) damage /= 2;
                if (damage != 0) yield return Request.Call(CombatFlow.DamageMember(g, i, damage));
            }
            yield return Request.Call(CombatFlow.CheckAllDown(g));
        }

        // The slow cloud on a figure: the weak die, of those with 4 and 5 hit dice some, the strong lose a few hit points.
        [PortedFrom("prophet-code2", "0x0001a5fc")]
        static int CloudHarm(GameState g, PlacedObject figure, MonsterType type)
        {
            if (type.HitDice >= 6) return Dice.Roll(g.Random, 1, 10, 0, 0);
            bool dies = type.HitDice < 4 || Monsters.Below(g, 10) < (type.HitDice == 4 ? 8 : 4);
            return dies ? figure.Hp : Dice.Roll(g.Random, 0, 0, 0, 0);
        }

        // The slow cloud in its first picture: half of all the hit points for the weak, a few for the strong; one point in the others.
        [PortedFrom("prophet-code2", "0x0001ac34")]
        static int CloudHarm(GameState g, PlacedObject m, int member)
        {
            var c = g.Party[member];
            if (m.Frame != 0) return 1;
            int level = c.Levels[0];
            bool half = level < 4 || level < 6 && !CombatRules.SavingThrow(g, member, level == 4 ? -4 : 0);
            return half ? (c.HitPoints + c.AbsorbExtra + c.TempHitPoints) / 2 : Dice.Roll(g.Random, 1, 10, 0, 0);
        }

        /// <summary>
        /// The party tries to walk, whether it gets anywhere or not: what missiles are there strike it. A flying one is gone
        /// then, but for those that fly through, and the thrown weapon is in its hand again; the wisp is heard and stays, and
        /// the first time a companion has a word for it.
        /// </summary>
        [PortedFrom("prophet-code2", "0x0004e51c")]
        public static IEnumerable<Request> Met(GameState g)
        {
            const int sound = 0x58, met = 0x79, margin = 1000;
            bool wisp = false;
            foreach (var m in g.Missiles.ToArray())
            {
                int reach = (m.Type >= 0 && m.Type < g.MissileTypes.Length ? g.MissileTypes[m.Type].BlockRadius : 0) + margin;
                if (Math.Abs(m.Col - g.PartyX) > reach || Math.Abs(m.Row - g.PartyY) > reach) continue;
                if (m.Type == Wisp)
                {
                    wisp = true;
                    continue;
                }
                yield return Request.Call(HitParty(g, m, new Out<bool>()));
                PlayImpact(g, m);
                if (Flies(m.Type) && m.Type != Bolt && m.Type != SlowBolt) Missiles.RemoveRecord(g, m, 0);
                if (m.Type == Returning) Missiles.BackInHand(g, m.Owner);
            }
            if (!wisp) yield break;
            SoundQueue.Queue(g, g.WorldSoundBase + sound, SoundQueue.FullVolume, 0, 1);
            if (g.TestQuestFlag(met) != 0) yield break;
            SoundQueue.Flush(g);
            yield return Request.Call(ProphetCompanions.Says(g, 3, 0x2ba, 0xd7, 0x10));
            g.SetQuestFlag(met);
        }


        static void Turn(PlacedObject m, int angle)
        {
            m.Direction = angle;
            m.Face = 8 - (angle + 22) % 360 / 45;
        }

        static int CellOf(GameState g, int row, int col) => unchecked((ushort)((row >> 16) * g.Here.Data.Width + (col >> 16)));

        static bool InMap(GameState g, int col, int row) => col >= 0 && row >= 0 && col < g.Here.Data.Width && row < g.Here.Data.Height;

        /// <summary>The webs round a hot missile of <paramref name="type"/> at a cell catch fire; the last column and row of the square are left out, as in the original.</summary>
        [PortedFrom("prophet-code2", "0x0003da98")]
        public static void Ignite(GameState g, int type, int col, int row)
        {
            int r = Heat(type);
            var lv = g.Here.Data;
            for (int x = col - r; x < col + r; x++)
                for (int y = row - r; y < row + r; y++)
                {
                    if (!InMap(g, x, y)) continue;
                    int cell = lv.Width * y + x;
                    if ((lv.WordAt(cell) & WebBit) == 0) continue;
                    PlaceFire(g, x, y);
                    lv.SetWordAt(cell, lv.WordAt(cell) & ~WebBit);
                    g.WallsChanged++;
                }
        }

        static void PlaceFire(GameState g, int col, int row) =>
            Place(g, Fire, 0, (Dice.Roll(g.Random, 1, 6, 0, 0) + 4) * 18, row << 16 | PartyMotion.CellCentre, col << 16 | PartyMotion.CellCentre);

        static readonly (int Col, int Row)[] Around = { (0, 0), (0, 1), (1, 0), (0, -1), (-1, 0), (1, 1), (-1, -1), (-1, 1), (1, -1) };

        /// <summary>A burning figure sets its cell and the eight around it on fire, each that does not burn yet.</summary>
        [PortedFrom("prophet-code2", "0x0003d768")]
        [NotOriginal(NotOriginalKind.Addition, "cells past the end of the map do not burn (the original put its fires there too)")]
        public static void Burn(GameState g, PlacedObject figure)
        {
            foreach (var (dCol, dRow) in Around)
            {
                int col = (figure.Col >> 16) + dCol, row = (figure.Row >> 16) + dRow;
                if (InMap(g, col, row) && !Burns(g, col, row)) PlaceFire(g, col, row);
            }
        }

        static bool Burns(GameState g, int col, int row)
        {
            foreach (var m in g.Missiles)
                if (m.Type == Fire && m.Col >> 16 == col && m.Row >> 16 == row) return true;
            return false;
        }
    }
}
