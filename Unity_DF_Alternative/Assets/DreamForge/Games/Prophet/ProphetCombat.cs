// SPDX-License-Identifier: GPL-3.0-only
// Stone Prophet's fight: its numbers, the blow of a figure (four attacks from afar with a roll of their own, a cry, the
// member it falls on, what it does beside its damage), what being hurt does to a figure, and the weapons with rules of
// their own. The addresses are the original program's (prophet-code2).
using System;
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public static class ProphetCombat
    {
        /// <summary>The flags of an attack; the same bits mean other things than in the game before (<see cref="NpcAttack"/>).</summary>
        public const int ShootsBite = 0x01, Paralyses = 0x02, ShootsLightning = 0x04, ShootsFire = 0x08, Blinds = 0x10, Poisons = 0x20, ShootsCloud = 0x80;
        /// <summary>The abilities of a figure type (NPCS.DAT + 0x4C).</summary>
        public const int PoisonousAbility = 1, ParalysingAbility = 2, DrainsLevelAbility = 0x20, DrainsStrengthAbility = 0x40, SickeningAbility = 0x100, DispellingAbility = 0x1000;

        /// <summary>The figure types the rules name.</summary>
        public const int Gazer = 1, Crier = 2, Type5 = 5, Type8 = 8, Type9 = 9, Holder = 0x11, Type15 = 0x15, Type19 = 0x19, CloudType = 0x1a, Type1E = 0x1e;
        /// <summary>The types that lie down for good only by fire and the like.</summary>
        internal static bool RisesAgain(int type) => type == Type5 || type == Type1E;

        /// <summary>The peoples the rules name: one that only some types can hit, one that learns nothing, and two companions'.</summary>
        public const int ShifterRace = 8, NeverLearnsRace = 6;
        public const int StatusBlinded = 0x10, StatusDazed = 0x100;

        [PortedFrom("prophet-code2", "0x000219b0, 0x00020dc4, 0x00020b10, 0x00020c7c, 0x0002337c, 0x0002324c, 0x00021cc0, 0x00021eb0, 0x00023b58, 0x00023a78, 0x000443e0, 0x00044a14, 0x000833a9, 0x000833e1, 0x000833fa")]
        [NotOriginal(NotOriginalKind.Addition, "the wording of the lines is the engine's own")]
        [OriginalBug("DF-E737", "a dazed member still cast every spell", "Thomas, 25.12.2026: casts nothing until the daze ends (CannotCast)", "0x000420f0")]
        [OriginalBug("DF-E552", "clerics got the tenth more experience for a high intelligence, as mages do, not for wisdom", "for wisdom, 16 or more (owner, 23 December 2026)", "0x00044a14")]
        [OriginalBug("DF-E553", "the bonus of constitution was added after a level's hit points were shared among the classes and had no least value, so a level could cost hit points",
                     "a level gives at least one (owner, 23 December 2026)", "0x0002324c")]
        internal static readonly CombatTables Tables = new CombatTables
        {
            PoisonFeels = "The poison burns in {0}.", DiseaseFeels = "The sickness weakens {0}.", EffectWearsOff = "{1} no longer works on {0}.",
            EffectNames = ProphetInventoryLayout.PlayText,
            Texts = new CombatTexts
            {
                LosesLevel = "{0} has lost a level.", GainsLevel = "{0} has reached a new level.",
                MemberMisses = "{0} strikes at {1} and misses.", FigureMisses = "{0} strikes and misses.",
            },
            OwnDefeat = ProphetHooks.Defeat, DownStatus = 0xD000, LootEvent = 0x65, CompanionPeople = ProphetItems.WrappedRace, SlowPoisonSlowsDisease = false,
            SaveDeath = StrahdCombat.Tables.SaveDeath, SaveSpell = StrahdCombat.Tables.SaveSpell,
            ClassHitDie = StrahdCombat.Tables.ClassHitDie, Thac0Points = StrahdCombat.Tables.Thac0Points, Thac0Levels = StrahdCombat.Tables.Thac0Levels,
            ConHpBonus = StrahdCombat.Tables.ConHpBonus, StrengthHit = StrahdCombat.Tables.StrengthHit, StrengthDamage = StrahdCombat.Tables.StrengthDamage,

            // figures
            FarFlags = ShootsBite | ShootsLightning | ShootsFire, TouchFlags = ShootsCloud, UndeadSightDice = int.MaxValue,
            NoExperienceBit = ProphetFigures.RisesBit, PeacefulBit = ProphetFigures.PeacefulBit, FiguresDieInSight = true, FigureHurt = FigureHurt,

            // the spells in hand, by their bit, and what the party's counters count
            SpellItems = new[] { 0, 0x4d, 0x4e, 0x4f, 0x50, 0x51, 0x52, 0x53, 0x54, 0x55, 0x56, 0x57 }, MissileSinks = 0x40,
            TempHitPointItem = DrainingSpell, SpellSoundRank = 2, ReturningMissile = ProphetMissiles.Returning, ReturningMissileItem = ReturningSpell,
            CountedEffects = new[]
            {
                (0x11, SpellCounter.SeeIllusions), (0x29, SpellCounter.SeeIllusions), (0x12, SpellCounter.DetectUndead),
                (0x14, SpellCounter.DetectMagic), (0x19, SpellCounter.DetectEnemies),
            },

            SeesInvisibleEffect = 0x1d,
            KeepsEffect = (c, effect) => effect == RecoveryEffect && c.Race == ProphetItems.WrappedRace && (c.Status & CombatRules.StatusDead) != 0,

            // the party's blows
            LargeTypes = new[] { 3, Type5, Type8, 0xd, 0xe, 0x10, Holder, 0x12, 0x13, CloudType, 0x1c, Type1E },
            PlusAddsDamage = true, LeastDamage = 0, FistsAddStrength = true, HitSound = 0x41, MissSound = 0x42, MissSoundRank = 2, BackstabEffect = 0x34, BackstabEndsWithBlow = true,
            CannotCast = CombatRules.StatusCannotAct | StatusDazed,
            NeverHitTypes = new[] { Gazer, 0xf }, UnseenBit = ProphetFigures.InvisibleBit, StatusRollChange = new[] { (StatusDazed, -2), (StatusBlinded, -4) },
            BluntBits = MonsterType.ImmuneBlunt | 0x10000, EdgedBits = MonsterType.ImmuneEdged | 0x10000, HardToHurtGrowls = new[] { 0x4b, 0x15 },
            EndsOnAttack = new[] { CombatRules.InvisibleToUndeadTimer, 0x35 }, KeepsInvisible = 4, InvisibleEndSound = 0x2f, UndeadInvisibleEndSound = 0x31,

            // thrown things
            BurstingItem = 0xd, BurstingDamage = 0x14, BurstingImmunity = 3, UndeadBaneItem = 0x1d1, ThrownMeetsImmunity = true, MissileImmunityInResistance = true,
            HarmlessMissileItems = new[] { 0xe, 0xf }, ItemOnFigure = WaterOnFigure, ThrowersBonus = ThrowersBonus,
            MissingDice = new[] { (0xa, new MissileDie(1, 6, 0, false)) },      // DF-E745: crossbow bolt, as M's (0x17)

            // death, experience and levels
            DeathKeeps = 0xE3E7, XpFactor = 3, LastLevel = 19, FixedGainWithCon = false, ConUndivided = true,
            LearnsNothing = c => c.Race == NeverLearnsRace || c.Race == ProphetItems.WrappedRace && c.Levels[0] == 7,
            PrimeAbilities = new[]
            {
                new[] { Strength }, new[] { Strength, Charisma }, new[] { Strength, Dexterity, Wisdom }, new[] { Wisdom }, new[] { Intelligence }, new[] { Dexterity },
            },
        };

        const int Strength = 0, Dexterity = 1, Constitution = 2, Intelligence = 3, Wisdom = 4, Charisma = 5;

        // ------------------------------------------------------------------ the saving throws

        /// <summary>What a dwarf's constitution adds to the saving throw.</summary>
        static readonly int[] DwarfBonus = { 0, 0, 0, 0, 1, 1, 1, 2, 2, 2, 2, 3, 3, 3, 4, 4, 4, 4, 5, 5, 5, 5, 5, 5, 5, 5 };
        static readonly (int Item, int Bonus)[] Charms = { (0xb5, 1), (0xca, 2), (0xcb, 3), (0xcc, 4) };
        const int LuckyItem = 0xa4;

        /// <summary>What helps member <paramref name="member"/> in a saving throw: one item in every one; against death and its like the best of four others, and a dwarf's constitution.</summary>
        [PortedFrom("prophet-code2", "0x00021b94, 0x00021c0c, 0x000444d8, 0x00044560")]
        public static int SaveBonus(GameState g, int member, bool spell)
        {
            var c = g.Party[member];
            int bonus = ProphetHooks.Has(g, c, LuckyItem) ? 1 : 0;
            if (spell) return bonus;
            int best = 0;
            foreach (var (item, helps) in Charms) if (ProphetHooks.Has(g, c, item)) best = Math.Max(best, helps);
            return bonus + best + (c.Race == PartyMotion.RaceDwarf ? DwarfBonus[Math.Clamp(c.Ability[Constitution], 0, DwarfBonus.Length - 1)] : 0);
        }

        // ------------------------------------------------------------------ the blow of a figure

        const int HoldsFire = 70, GazeReach = 0x20000, CriedBit = 0x4000, BlowTicksHeld = 0xd8;
        const int CloudMissile = 5, BiteMissile = 0x18;

        /// <summary>
        /// Figure <paramref name="index"/> strikes, in the picture of its attack for it (<see cref="WorldNumbers.FigureBlow"/>).
        /// Each kind of missile its attack has flies by a roll of its own; when none flew and the party is in reach, the blow falls
        /// as any other's.
        /// </summary>
        [PortedFrom("prophet-code2", "0x0002229c")]
        [OriginalBug("DF-E555", "the first blow of a figure of type 2 went by a count left over from its cry, so it always fell on the rear row", "it falls where the others' do (owner, 23 December 2026)", "0x0002229c")]
        [OriginalBug("DF-E557", "the cries of four types were played without the base of the figures' sounds, so three other sounds were heard", "session, 23 December 2026: with the base", "0x0002229c")]
        [NotOriginal(NotOriginalKind.Addition, "session, 23 December 2026: a member who dies of the blow's first effects suffers no more of them")]
        public static IEnumerable<Request> Blow(GameState g, int index)
        {
            var figure = g.Here.Monsters[index];
            var type = g.TypeNumbered(figure.Type);
            var attack = type.Attack(figure.Walk.Attack);
            if (!PartyMotion.SharesHeight(g, figure.Raise, type.Height)) yield break;
            if (figure.Type == Gazer && FigureCombat.Within(g, figure, GazeReach)) yield return Request.Call(Gaze(g));
            yield return Request.Call(ProphetStory.Struck(g, figure));

            bool strikes = FigureCombat.Within(g, figure, FigureCombat.NearReach(g, attack));
            if (attack.Flags != 0)
            {
                g.Random.Seed(g.Clock.Ticks);
                if ((type.Abilities & DispellingAbility) != 0) DispelParty(g);
                foreach (var (flag, missile) in FarAttacks)
                {
                    if ((attack.Flags & flag) == 0 || Monsters.Below(g, 100) <= HoldsFire) continue;
                    int angle = FigureWalk.Bearing(figure.Row, figure.Col, g.PartyY, g.PartyX) % 360;
                    yield return Request.Call(ProphetMissiles.Launch(g, missile, angle, Missiles.CasterFigure, figure.Row, figure.Col, figure.Type | attack.Flags << 8));
                    strikes = missile == CloudMissile && figure.Type == CloudType;
                }
            }
            if (!strikes) yield break;

            bool cries = Array.IndexOf(Criers, figure.Type) >= 0 && (figure.Flags & CriedBit) == 0;
            if (cries) yield return Request.Call(Cry(g, figure));
            int target = Target(g, figure, type);
            bool hit = target >= 0 && Hits(g, target, type, figure);
            if (!hit) g.PostMessage(string.Format(g.Phrase(g.Combat.Texts.FigureMisses), type.Name));
            else yield return Request.Call(Strike(g, index, type, attack, target));
            if (!cries && Monsters.InView(g, figure.Cell)) SoundQueue.Queue(g, type.AttackSound + g.MonsterSoundBase, SoundQueue.FullVolume, 0, 1);
            if (hit) yield return Request.Call(CombatFlow.CheckAllDown(g));
        }

        static readonly (int Flag, int Missile)[] FarAttacks = { (ShootsLightning, 1), (ShootsCloud, CloudMissile), (ShootsBite, BiteMissile), (ShootsFire, 0) };

        // Who fails the saving throw against its gaze dies.
        [PortedFrom("prophet-code2", "0x0002229c")]
        static IEnumerable<Request> Gaze(GameState g)
        {
            for (int i = 0; i < GameState.PartySize; i++)
                if (g.Party[i].Status < CombatRules.StatusDead && !CombatRules.SavingThrowSpell(g, i, 0)) yield return Request.Call(CombatFlow.DamageMember(g, i, All(g.Party[i])));
        }

        // All the hit points a member has, with what a spell or an item gave it.
        [PortedFrom("prophet-code2", "0x00024bc0")]
        static int All(Character c) => c.HitPoints + c.AbsorbExtra + c.TempHitPoints;

        static readonly int[] Criers = { Crier, 0x10, 0x12, 0x1c };

        // Four types cry out before the first blow of each figure; that of one hurts who fails the saving throw.
        [PortedFrom("prophet-code2", "0x0002229c")]
        static IEnumerable<Request> Cry(GameState g, PlacedObject figure)
        {
            figure.Flags |= CriedBit;
            int sound = figure.Type == Crier ? 0x4e : figure.Type == 0x12 ? 0x50 : 0x4f;
            SoundQueue.Queue(g, g.MonsterSoundBase + sound, SoundQueue.FullVolume, 0, 1);
            SoundQueue.Flush(g);
            for (int i = 0; figure.Type == Crier && i < GameState.PartySize; i++)
                if (g.Party[i].Status < CombatRules.StatusDead && !CombatRules.SavingThrowSpell(g, i, 0))
                    yield return Request.Call(CombatFlow.DamageMember(g, i, Dice.Roll(g.Random, 1, 8, 0, 0)));
        }

        // The members a blow can fall on by the eighth it comes from, against the party's facing; of two, either.
        static readonly (int First, int Second)[] ByDirection = { (3, 0), (3, 3), (3, 2), (2, 2), (2, 1), (1, 1), (0, 1), (0, 0) };

        /// <summary>
        /// The member the blow of <paramref name="figure"/> falls on: the one nearest to where it comes from. Without sky the
        /// rear row stands in when the whole front row is down, and one it cannot attack gives way to its neighbour, then to
        /// the other two; under the sky to the next around. -1: nobody can be attacked.
        /// </summary>
        [PortedFrom("prophet-code2", "0x0002229c, 0x00021c58, 0x0008342c")]
        [OriginalBug("DF-E554", "the last row of the table was damaged, so with the party facing one of the eight ways most blows fell on another member than the nearest",
                     "that way follows the rule of the other seven (owner, 23 December 2026)", "0x0008342c")]
        public static int Target(GameState g, PlacedObject figure, MonsterType type)
        {
            g.Random.Seed(g.Clock.Ticks);
            var (first, second) = ByDirection[((figure.Walk.Angle + 22) % 360 / 45 - (g.Facing + 22) % 360 / 45) & 7];
            int target = first == second || Monsters.Below(g, 100) <= 50 ? first : second;
            bool sky = !CombatRules.NoSkyHere(g);
            bool Down(int member) => g.Party[member].Status >= CombatRules.StatusDead;
            if (!sky && Down(1) && Down(2)) target = target == 1 ? 0 : target == 2 ? 3 : target;
            for (int k = 0; k < GameState.PartySize; k++)
            {
                int member = sky ? (target + 3 * k) % GameState.PartySize : target ^ WithoutSky[k];
                if (!CombatRules.MemberUntargetable(g, member, type)) return member;
            }
            return -1;
        }

        static readonly int[] WithoutSky = { 0, 1, 3, 2 };

        /// <summary>The types that can hit the people <see cref="ShifterRace"/>.</summary>
        static readonly int[] HitsShifters = { Gazer, 3, Type8, 0xd, 0xe, 0xf, 0x10, Holder, 0x13, Type15, CloudType, 0x1c, Type1E };

        /// <summary>The attack roll of <paramref name="figure"/> against member <paramref name="member"/>.</summary>
        [PortedFrom("prophet-code2", "0x00020dc4, 0x000446a0")]
        public static bool Hits(GameState g, int member, MonsterType type, PlacedObject figure)
        {
            var c = g.Party[member];
            if (c.Race == ShifterRace && Array.IndexOf(HitsShifters, figure.Type) < 0) return false;
            int roll = Dice.Roll(g.Random, 1, 20, 0, 0);
            if (roll == 20) return true;
            if (roll == 1) return false;
            if (ProphetHooks.Has(g, c, LuckyItem)) roll--;
            if ((c.Effects & CombatRules.EffectStoneskin) != 0)
            {
                MemberEffects.StoneskinBlow(g, member);
                return false;
            }
            if ((c.Effects & CombatRules.EffectInvisible) != 0) roll -= 2;
            if (type.IsUndead && c.HasEffect(CombatRules.InvisibleToUndeadTimer)) roll -= 2;
            if ((figure.Flags & ProphetFigures.DazedBit) != 0) roll -= 2;
            if ((c.Effects & CombatRules.EffectBless) != 0) roll--;
            if ((c.Effects & CombatRules.EffectBlur) != 0) roll -= 2;
            if (MenzoCombat.Glows(g, c)) roll -= 2;
            return roll >= type.ToHit - PartyInventory.ArmourClass(g, member) - 2 + ((figure.Flags & PlacedObject.SlowBit) != 0 ? 4 : 0);
        }

        // A blow that lands: what it does beside its damage, each thing against a saving throw of its own, then the damage.
        [PortedFrom("prophet-code2", "0x0002229c")]
        static IEnumerable<Request> Strike(GameState g, int index, MonsterType type, NpcAttack attack, int member)
        {
            var figure = g.Here.Monsters[index];
            var c = g.Party[member];
            var hooks = g.Story as ProphetHooks;
            if (figure.Type == Holder && hooks != null) hooks.HeldFastUntil = g.Clock.GameClock + BlowTicksHeld;
            int damage = Dice.Roll(g.Random, attack.Count, attack.Sides, attack.Add, hooks?.Difficulty ?? 0);
            if ((type.Abilities & DispellingAbility) != 0) DispelParty(g);
            bool Alive() => c.Status < CombatRules.StatusDead;

            if ((type.Abilities & DrainsStrengthAbility) != 0 && !WardedOff(g, index, type, member) && !CombatRules.SavingThrow(g, member) && c.Race != ProphetItems.DeadRace)
                yield return Request.Call(DrainStrength(g, member));
            if (Alive() && (type.Abilities & DrainsLevelAbility) != 0 && !WardedOff(g, index, type, member) && !CombatRules.SavingThrow(g, member) && c.Race != ProphetItems.DeadRace)
                yield return Request.Call(DrainLevel(g, member));
            if (!Alive()) yield break;
            Afflict(g, figure.Type, attack.Flags, member, false);
            if ((type.Abilities & SickeningAbility) != 0 && c.ClassIds[0] != ItemRules.ClassPaladin && !ProphetHooks.Has(g, c, DiseaseWard)
                && !WardedOff(g, index, type, member) && c.Race != ProphetItems.DeadRace && !CombatRules.SavingThrow(g, member)) c.Status |= CombatRules.StatusDiseased;
            if (damage != 0) yield return Request.Call(CombatFlow.DamageMember(g, member, damage));
        }

        public const int DiseaseWard = 0xb6;
        const int HoldWard = 0x57, FreeActionRing = 0x37, WardFlag = 100, ParalysisTicks = 0x7e90;

        internal static bool InHand(Character c, int item) => c.Items[PartyInventory.SlotHand0] == item || c.Items[PartyInventory.SlotHand0 + 1] == item;

        /// <summary>A member's ward against the undead takes what they do beside their damage, once, and strikes back.</summary>
        [PortedFrom("prophet-code2", "0x0002229c")]
        [NotOriginal(NotOriginalKind.Addition, "session, 23 December 2026: against a figure that is no undead the ward does nothing; the original then read a value nobody had set")]
        static bool WardedOff(GameState g, int index, MonsterType type, int member)
        {
            if (!type.IsUndead || !g.Party[member].HasEffect(CombatRules.WardTimer)) return false;
            CombatRules.WardSpent(g, member);
            FigureCombat.Hurt(g, index, Dice.Roll(g.Random, 1, 6, 0, 0));
            return true;
        }

        // A point of strength for some hours; who has only one left dies, unless something worn lends more.
        [PortedFrom("prophet-code2", "0x0002229c, 0x00028aa0")]
        [NotOriginal(NotOriginalKind.Addition, "session, 23 December 2026: the last point itself is not taken, so that who comes back from the dead has a strength the tables hold")]
        static IEnumerable<Request> DrainStrength(GameState g, int member)
        {
            var c = g.Party[member];
            bool last = PartyInventory.BaseStrength(g, member) <= 1;
            if (!last) PartyInventory.AddStrength(g, member, -1);
            c.StrengthDrainTick = g.Clock.GameClock + Dice.Roll(g.Random, 2, 4, 0, 0) * CombatRules.TicksPerTenHours;
            if (last && c.Ability[0] <= 1) yield return Request.Call(CombatFlow.DamageMember(g, member, All(c)));
        }

        // A level; who has only the first dies as of any wound.
        [PortedFrom("prophet-code2", "0x00021fd0")]
        static IEnumerable<Request> DrainLevel(GameState g, int member)
        {
            var c = g.Party[member];
            if (Array.Exists(c.Levels, l => l > 1))
            {
                int all = All(c);
                Advancement.DrainLevel(g, member);
                if (c.Status >= CombatRules.StatusDead) yield return Request.Call(CombatFlow.DamageMember(g, member, all));     // one of several classes had only its first level
            }
            else
            {
                int slot = Math.Max(0, Array.FindIndex(c.Levels, l => l == 1));
                c.Levels[slot] = 0;
                yield return Request.Call(CombatFlow.DamageMember(g, member, All(c)));
            }
        }

        /// <summary>
        /// The paralysis, the poison and the blinding of an attack with <paramref name="flags"/> of a figure of type
        /// <paramref name="figureType"/>, by its blow or by the bite it sent <paramref name="fromAfar"/>.
        /// </summary>
        [PortedFrom("prophet-code2", "0x0002229c")]
        [OriginalBug("DF-E559", "quest flag 100 warded off the paralysis and the blindness of a bite from afar but not those of a blow", "it wards off both (owner, 23 December 2026)", "0x0002229c")]
        [NotOriginal(NotOriginalKind.Inferred, "status 0x10 is taken for blindness: it takes 4 off the attack roll and does nothing else, and the program has no name for it")]
        [OriginalBug("DF-E670", "the priest's spell that frees a member's limbs only ended a paralysis; while it lasted the next one took hold all the same", "Thomas, 23.12.2026: it wards it off, as the ring does", "0x0002229c")]
        internal static void Afflict(GameState g, int figureType, int flags, int member, bool fromAfar)
        {
            var c = g.Party[member];
            int abilities = g.TypeNumbered(figureType).Abilities;
            bool immune = c.Race == ProphetItems.DeadRace, warded = g.TestQuestFlag(WardFlag) != 0;
            if (fromAfar && immune) return;
            if (((flags & Paralyses) != 0 || (abilities & ParalysingAbility) != 0) && !InHand(c, HoldWard) && !GameClock.WearsRing(c, FreeActionRing)
                && !c.HasEffect(ProphetSpellCasts.FreeAction) && !CombatRules.SavingThrow(g, member) && !immune && !warded)
            {
                c.Status |= CombatRules.StatusParalysed;
                c.ParalysedUntil = g.Clock.GameClock + ParalysisTicks;
                SpellPanels.CloseFor(g, member);
            }
            if (((flags & Poisons) != 0 || (abilities & PoisonousAbility) != 0) && !immune && !CombatRules.SavingThrow(g, member) && !warded) c.Status |= CombatRules.StatusPoisoned;
            if ((flags & Blinds) != 0 && !CombatRules.SavingThrow(g, member) && !warded)
            {
                c.Status |= StatusBlinded;
                if (figureType == Type19) c.BlindHours = Dice.Roll(g.Random, 2, 6, 0, 0);
                else if (figureType == Type8) c.BlindHours = Dice.Roll(g.Random, 1, 4, 0, 0);
            }
        }

        static void DispelParty(GameState g)
        {
            for (int i = 0; i < GameState.PartySize; i++)
                if (g.Party[i].Status < CombatRules.StatusDead) MemberEffects.DispelMagic(g, i);
        }

        // ------------------------------------------------------------------ what being hurt does to a figure

        /// <summary>Any harm to type 0x15 sets a flag; type 9 leaves an item behind; a figure that will not rise is told of when it is seen to fall.</summary>
        [PortedFrom("prophet-code2", "0x00023880")]
        static void FigureHurt(GameState g, int index, bool died)
        {
            const int type15Hurt = 0x57;
            var m = g.Here.Monsters[index];
            if (m.Type == Type15) g.SetQuestFlag(type15Hurt);
            if (!died) return;
            if (m.Type == Type9) FloorItems.Drop(g, g.Numbers.AheadColumn, ProphetItems.Gland, 0, m.Col, m.Row, false, false);
            if ((m.Flags & ProphetFigures.RisesBit) == 0 && FigureCombat.InSight(g, index)) TellFall(g, m.Type);
        }

        [NotOriginal(NotOriginalKind.Addition, "the wording is the engine's own")]
        internal static void TellFall(GameState g, int type) =>
            g.PostMessage(string.Format(type == Type15 || type == Type1E ? g.Phrase("{0} is no more.") : g.Phrase("The {0} is dead."), g.TypeNumbered(type).Name));

        // ------------------------------------------------------------------ the party's weapons

        const int PoisonedWeapon = 0xbf, BaneOfUndead = 0x48;
        const uint PoisonTicks = 0x2a30;

        /// <summary>
        /// The weapons and fists with a rule of their own (<see cref="IStoryHooks.WeaponHit"/>): one poisons what it hits and
        /// keeps two types from rising again, one has other dice against the undead, two peoples strike harder with bare hands.
        /// The figure's immunities still apply.
        /// </summary>
        [PortedFrom("prophet-code2", "0x00023b58, 0x000437bc")]
        [OriginalBug("DF-E550", "the people 8 did no harm with bare hands, as long as they were in human shape", "they strike as all others do (owner, 23 December 2026)", "0x00023b58")]
        [OriginalBug("DF-E551", "weapon 0x48 did 72 points of damage to every figure that is no undead: its own number, left over where the damage belonged",
                     "it does the damage of its record (owner, 23 December 2026)", "0x00023b58")]
        public static void WeaponHit(GameState g, int member, int weapon, PlacedObject figure, ref int damage)
        {
            const int wrappings = 4;
            var c = g.Party[member];
            int strength = CombatRules.StrengthDamageBonus(g, member);
            if (weapon == -1)
            {
                if (c.Race == ProphetItems.WrappedRace)
                {
                    int body = c.Items[PartyInventory.SlotBody];
                    damage = Dice.Roll(g.Random, 1, 5, 0, strength + 1) + (body != -1 && g.ItemTypes[body].Kind == wrappings ? 4 : 0);
                }
                else if (c.Race == ShifterRace && g.TestQuestFlag(ProphetChange.OtherShape) != 0) damage = Dice.Roll(g.Random, 1, 4, 0, strength);
            }
            else if (weapon == BaneOfUndead && g.TypeNumbered(figure.Type).IsUndead) damage = Dice.Roll(g.Random, 2, 4, 0, strength + g.ItemTypes[weapon].Enchantment);
            else if (weapon == PoisonedWeapon)
            {
                if (RisesAgain(figure.Type)) figure.Flags &= ~ProphetFigures.RisesBit;
                figure.Flags |= ProphetFigures.PoisonedBit;
                if (figure.Walk.PoisonedUntil == 0) figure.Walk.PoisonedUntil = g.Clock.Ticks;
                figure.Walk.PoisonedUntil += PoisonTicks;
            }
        }

        // ------------------------------------------------------------------ the spells in a hand

        /// <summary>The spells in a hand the rules name: one that chills, the thrown one that comes back, one that gives what it takes, one that holds.</summary>
        public const int ChillingSpell = 0x4d, ReturningSpell = 0x4e, DrainingSpell = 0x50, HoldingSpell = 0x57;
        const int FirstSpentSpell = 0x52, UndoingSpell = 0x55, BurningSpell = 0x56;
        /// <summary>What lets a dead member of the ninth people recover: it outlives death.</summary>
        const int RecoveryEffect = 0x23;

        /// <summary>Whether a spell in a hand is spent with one blow, whether it hits or not.</summary>
        [PortedFrom("prophet-code2", "0x00046e7c")]
        internal static bool SpentWithBlow(int item) => item == ChillingSpell || item == 0x4f || item == DrainingSpell || item >= FirstSpentSpell && item <= UndoingSpell;

        /// <summary>The damage of the spells in a hand and their sound (<see cref="IStoryHooks.SpellItemDamage"/>); one leaves a figure 1d4 hit points at most.</summary>
        [PortedFrom("prophet-code2", "0x00023b58")]
        [OriginalBug("DF-E672", "what keeps two kinds of figures from rising again was told only after the blow of two spells in the hand, so one that died of it rose all the same", "Thomas, 23.12.2026: before the harm", "0x00023b58")]
        public static int SpellItemDamage(GameState g, int member, int item, PlacedObject figure, out int sound)
        {
            int Roll(int count, int sides, int each = 0, int add = 0) => Dice.Roll(g.Random, count, sides, each, add);
            sound = item == 0x51 ? 0xc : item == UndoingSpell ? 0x24 : item >= FirstSpentSpell && item < UndoingSpell ? 9 : -1;
            int mage = CombatRules.ClassLevel(g, ItemRules.ClassMage, member);
            if ((item == DrainingSpell || item == BurningSpell) && RisesAgain(figure.Type)) figure.Flags &= ~ProphetFigures.RisesBit;
            switch (item)
            {
                case ChillingSpell: return Roll(1, 8, 0, mage);
                case 0x4f: return Roll(2, 4);
                case DrainingSpell: return Roll(mage / 2 + 1, 6);
                case 0x51: return Roll(2, 6);
                case 0x52: return Roll(1, 8);
                case 0x53: return Roll(2, 8, 1);
                case 0x54: return Roll(3, 8, 3);
                case UndoingSpell: return Math.Max(0, figure.Hp - Roll(1, 4));
                case BurningSpell: return Roll(1, 4, 4, 2);
                case HoldingSpell: return Roll(1, 10);
                default: return 0;
            }
        }

        const int NotHeld = 0x20;

        /// <summary>What a spell in the hand of member <paramref name="member"/> does beside the <paramref name="damage"/> it has done to <paramref name="figure"/>.</summary>
        [PortedFrom("prophet-code2", "0x00023b58")]
        public static void SpellStruck(GameState g, int member, int item, PlacedObject figure, int damage)
        {
            if (damage == 0) return;
            var type = g.TypeNumbered(figure.Type);
            if (item == HoldingSpell && ((type.Resistance | type.Immunity) & NotHeld) == 0) Hold(g, figure);
        }

        /// <summary>Whether the staff that holds has any hold on <paramref name="type"/>.</summary>
        internal static bool CanBeHeld(MonsterType type) => (type.Resistance & NotHeld) == 0;

        /// <summary>The figure stands still for up to 0x2d0 ticks, a fifth of the times for none.</summary>
        [PortedFrom("prophet-code2", "0x00023b58, 0x00046e7c")]
        [OriginalBug("DF-E673", "the end of the hold was written where a figure's step does not look, so its next step freed the figure", "Thomas, 23.12.2026: it is held as long as was rolled", "0x000478c5, 0x000240d5")]
        internal static void Hold(GameState g, PlacedObject figure)
        {
            figure.Flags |= FigureWalk.HeldBit;
            figure.Walk.HeldUntil = g.Clock.Ticks + (uint)(Monsters.Below(g, 5) * 0xb4);
        }

        /// <summary>The game ticks between two points of harm the poison of the weapon does.</summary>
        public const int PoisonStep = 0x438;

        [PortedFrom("prophet-code2", "0x0003c534, 0x0003c4d4")]
        internal static void PoisonedSuffer(GameState g)
        {
            for (int i = 0; i < g.Here.Monsters.Count; i++)
                if ((g.Here.Monsters[i].Flags & ProphetFigures.PoisonedBit) != 0 && !g.Here.Monsters[i].Absent) FigureCombat.Hurt(g, i, 1);
        }

        /// <summary>The figures fire clings to take 1d3 in three of the five steps of the timed scripts, before those run.</summary>
        [PortedFrom("prophet-code2", "0x0003c474, 0x0003c534")]
        internal static void BurningSuffer(GameState g)
        {
            const int first = 2, last = 4, stepTicks = 0xB4;
            if (g.Clock.GameClock <= g.TimedScriptMark + stepTicks || g.TimedScriptPhase < first || g.TimedScriptPhase > last) return;
            for (int i = 0; i < g.Here.Monsters.Count; i++)
                if ((g.Here.Monsters[i].Flags & ProphetFigures.BurningBit) != 0 && !g.Here.Monsters[i].Absent) FigureCombat.Hurt(g, i, Dice.Roll(g.Random, 1, 3, 0, 0));
        }

        /// <summary>A skin of water thrown at a figure: it burns two types and keeps them from rising again, two others flee, nobody else minds (<see cref="CombatTables.ItemOnFigure"/>).</summary>
        [PortedFrom("prophet-code2", "0x0001a5fc")]
        static int WaterOnFigure(GameState g, PlacedObject item, int index)
        {
            if (item.Type != ProphetItems.Water) return -1;
            var m = g.Here.Monsters[index];
            if (m.Type == 0xa || m.Type == 0x1f) m.Flags |= PlacedObject.FleesBit;
            if (!RisesAgain(m.Type)) return 0;
            FigureCombat.Hurt(g, index, Dice.Roll(g.Random, 4, 4, 0, 0));
            m.Flags &= ~ProphetFigures.RisesBit;        // after the harm: one that dies of it gives no experience
            return 0;
        }

        [PortedFrom("prophet-code2", "0x0001a5fc")]
        static int ThrowersBonus(GameState g, PlacedObject item)
        {
            const int archersGloves = 0xbc;
            return item.Owner < GameState.PartySize && g.ItemTypes[item.Type].Kind == ItemClass.Arrow && g.Party[item.Owner].Items[PartyInventory.SlotGloves] == archersGloves ? 1 : 0;
        }

        /// <summary>A member has died: its turn with the active hand ends, and it cries out.</summary>
        [PortedFrom("prophet-code2", "0x000219b0")]
        internal static void MemberDied(GameState g, int member)
        {
            const int cry = 0x43;
            g.Party[member].ParalysedUntil = 0;
            if (g.ActiveHand / 2 == member) HandUse.SelectNextHand(g);
            SoundQueue.Queue(g, g.WorldSoundBase + cry + (g.Party[member].Sex == 0 ? 0 : 1), SoundQueue.FullVolume, 0, 1);
            SoundQueue.Flush(g);
        }
    }
}
