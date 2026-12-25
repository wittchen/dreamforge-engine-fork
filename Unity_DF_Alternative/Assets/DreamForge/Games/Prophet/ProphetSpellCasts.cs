// SPDX-License-Identifier: GPL-3.0-only
// Stone Prophet: what each of its spell numbers does when it is cast (SpellTables.Branches). Most take a form the shared
// code has (Simulation/Spells/SpellCast); the ones only this game knows are the sequences below. A mage's number is its
// level times 18 plus its place, a priest's the same from 0x90 on; the seventh mage level holds what is cast without a book.
using System;
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public static class ProphetSpellCasts
    {
        const int Mage = ItemRules.ClassMage, Cleric = ItemRules.ClassCleric, Paladin = ItemRules.ClassPaladin, Ranger = ItemRules.ClassRanger;
        const int Hour = ClockState.TicksPerHour, TenHours = CombatRules.TicksPerTenHours;

        /// <summary>The spells this file asks for by name: a curse away for a time, the dead raised, the leap.</summary>
        public const int LiftCurse = 0x3a, RaiseDead = 0xdb, Leap = 0x73;
        /// <summary>The effects this file asks for by name.</summary>
        internal const int LeapEffect = 0x1a, FloatEffect = 0x1e, FlyEffect = 0x1f, EvilEffect = 0x22, SleepEffect = 0x23, BarkEffect = 0x24, FreeAction = 0x25;
        const int PoisonSlowed = 0x10, WardedFromUndead = 0xe;
        const int DazedStatus = 0x100;
        /// <summary>The peoples whose rules differ: one that sleeps instead of dying and one that needs neither food nor water.</summary>
        const int Ninth = 9, Tenth = 10, Eighth = 8;

        // The missiles that stand where the spell puts them.
        const int CloudOfDeath = 5, Stench = 7, MageWard = 0xf, PriestWard = 0x10, Burning = 8, Ray = 0xb;

        // ------------------------------------------------------------------ the forms

        // An effect on the member the player picks; the mask is its bit in the first word, 0 for an effect of the second.
        static SpellCastForm Give(int effect, int anim, SpellAmount duration, int sound, int unit = Hour) => new SpellCastForm
        {
            Form = SpellForm.OnMember, EffectMask = effect < Character.FirstWordEffects ? 1 << effect : 0, EffectIndex = effect, Anim = anim, Duration = duration,
            Sound = sound, TickUnit = unit,
        };

        static SpellCastForm Cure(int spell, int anim, int sound) => new SpellCastForm
        { Form = SpellForm.OnMember, EffectMask = -1, EffectIndex = spell, Anim = anim, Duration = Fixed(-1), Sound = sound, Cure = true };

        static SpellCastForm Self(int effect, SpellAmount duration, int unit, int sound, int anim, bool light = false, bool free = false) => new SpellCastForm
        {
            Form = SpellForm.SelfEffect, EffectMask = effect < Character.FirstWordEffects ? 1 << effect : 0, EffectIndex = effect, Duration = duration, TickUnit = unit,
            Sound = sound, Anim = anim, Light = light, NotUsedUp = free,
        };

        /// <summary>The pictures that a conjured item always brings, also when it finds no hand.</summary>
        const int ConjurePictures = 5;

        static SpellCastForm Conjure(int item, int sound, int timer = -1, SpellAmount? duration = null, int unit = Hour) => new SpellCastForm
        {
            Form = SpellForm.Conjure, Item = item, Sound = sound, Anim = ConjurePictures, ItemEffectBit = timer < 0 ? -1 : 1 << timer, ItemTimerSlot = timer,
            Duration = duration ?? Fixed(-1), TickUnit = unit,
        };

        static SpellCastForm Of(SpellForm form, int sound = -1, int anim = -1) => new SpellCastForm { Form = form, Sound = sound, Anim = anim };
        static SpellCastForm Missile(int type) => new SpellCastForm { Form = SpellForm.Missile, MissileType = type };

        // A ray or a fan of rays: the damage once for all, the figures proof against it, its missile type.
        static SpellCastForm Rays(SpellForm form, int spread, int range, SpellAmount damage, int proof, int kind, int sound) => new SpellCastForm
        {
            Form = form, AngleFirst = -spread, AngleLast = spread, RayRange = range, Damage = damage, ImmunityMask = proof, MarkCells = spread == 0 ? 0 : 1, RayKind = kind,
            Sound = sound, GivenUpAborts = true,
        };

        static SpellCastForm Figure(int sound, int proof, Action<GameState, int, PlacedObject> does) => new SpellCastForm
        { Form = SpellForm.OnFigure, Sound = sound, MonsterImmunity = proof, Strikes = (g, caster, index) => At(g, caster, index, does) };

        static IEnumerable<Request> At(GameState g, int caster, int index, Action<GameState, int, PlacedObject> does)
        {
            does(g, caster, g.Here.Monsters[index]);
            yield break;
        }

        static SpellCastForm Own(Func<GameState, int, Out<int>, IEnumerable<Request>> casts) => new SpellCastForm { Form = SpellForm.Own, Casts = casts };

        // Something for the whole party: the sound, the pictures over all, then the work on each the game means.
        static SpellCastForm All(int sound, int anim, Predicate<Character> means, Action<GameState, int, Character> does) => Own((g, caster, result) => ForAll(g, caster, sound, anim, means, does));

        static IEnumerable<Request> ForAll(GameState g, int caster, int sound, int anim, Predicate<Character> means, Action<GameState, int, Character> does)
        {
            yield return Request.Call(Pictures(g, caster, sound, anim, true));
            foreach (var c in g.Party) if (c != null && means(c)) does(g, caster, c);
        }

        [PortedFrom("prophet-code2", "0x0001b95c")]
        [OriginalBug("DF-E677", "the pictures of a spell on all stood as many times over the caster, since the place was asked for the caster each time", "Thomas, 23.12.2026: over each member, as in the other two games", "0x0001ba91, 0x0001baa0")]
        static IEnumerable<Request> Pictures(GameState g, int caster, int sound, int anim, bool all = false)
        {
            SpellEffects.Sound(g, sound);
            int[] panels = SpellTargets.HidePanels(g);
            yield return Request.Call(SpellFx.PlayFx(g, caster, anim, all));
            SpellTargets.RestorePanels(g, panels);
        }

        static SpellAmount Level(int cls, int mul = 1, int add = 0, int div = 1) => SpellAmount.Level(cls, mul, add, div);
        static SpellAmount Fixed(int value) => SpellAmount.Fixed(value);
        static int MageLevel(GameState g, int caster) => CombatRules.ClassLevel(g, Mage, caster);
        static int PriestLevel(GameState g, int caster) => CombatRules.ClassLevel(g, Cleric, caster);
        static bool Lives(Character c) => c.Status < CombatRules.StatusDead;

        static void Lasts(GameState g, Character c, int effect, int ticks)
        {
            MemberEffects.Set(c, effect);
            c.EffectTimer[effect] = g.Clock.GameClock + ticks;
        }

        // A figure held for so many ticks.
        static void Hold(GameState g, PlacedObject m, int ticks)
        {
            m.Flags |= FigureWalk.HeldBit;
            m.Walk.HeldUntil = g.Clock.Ticks + (uint)ticks;
        }

        // ------------------------------------------------------------------ the table

        /// <summary>The spells by number; a number without an entry casts and does nothing, as in the original.</summary>
        [PortedFrom("prophet-code2", "0x0001ed0c, 0x0001d2d4, 0x0001d568, 0x0001d5c8, 0x0001d64c, 0x0001d48c")]
        [OriginalBug("DF-E441", "giving up the choice of a figure or a member used the spell up", "it is kept, as in the other two games (Thomas, 23.12.2026)", "0x00041ee9")]
        [OriginalBug("DF-E661", "two mage's spells against the undead failed by a throw that was turned round, the more often the higher the mage's level",
                     "Thomas, 23.12.2026: they always succeed, as their text says", "0x0001ed0c")]
        [OriginalBug("DF-E662", "the priest's spell and the paladin's gift that make evil out only told that they had failed: what they set was never read",
                     "Thomas, 23.12.2026: every hostile figure has its mark while they last, as the program draws it", "0x0001ed0c, 0x00057a00")]
        [OriginalBugKept("DF-E671", "Thomas, 23.12.2026: kept - what 0x09, 0xb8, 0x75 and 0x76 give is asked for nowhere in the program", "0x0001ed0c")]
        internal static Dictionary<int, SpellCastForm> Branches() => new Dictionary<int, SpellCastForm>
        {
            [0x00] = Give(0, 0, Fixed(0), 3),
            [0x01] = Rays(SpellForm.RayFan, 0x3c, 2, Level(Mage, 2).PlusDice(1, 3), 0x2100, Burning, 7),
            [0x02] = Conjure(0x4f, 0xa, 3, Level(Mage, add: 3)),
            [0x03] = Own(DetectUndead),
            [0x04] = Give(0x1b, 6, Level(Mage), 0x54),
            [0x05] = Give(LeapEffect, 3, Level(Mage).PlusDice(1, 3), 0x68),
            [0x06] = Self(1, Level(Mage), TenHours, 0x34, 1, light: true),
            [0x07] = Missile(6),
            [0x08] = Give(0x1c, 0, Level(Mage, 2), 0x5e),
            [0x09] = Give(2, 0, Level(Mage, 5), 0x42),
            [0x0a] = Conjure(0x4d, 0x60, 1, Level(Mage)),
            [0x0b] = Figure(0x64, 0x140, (g, c, m) => { m.Flags |= FigureWalk.TurnedBit; m.Walk.TurnedUntil = g.Clock.Ticks + 0xa8c0; }),

            [0x12] = Rays(SpellForm.RayAhead, 0, 0x14, SpellAmount.Dice(3, 6), 0x2100, Burning, 0),
            [0x13] = Give(3, 1, Level(Mage, add: 3), 6),
            [0x14] = Self(0x1d, Level(Mage), 0x1518, 0x6d, 2),
            [0x15] = Missile(0xc),
            [0x16] = Missile(2),
            [0x17] = Of(SpellForm.Identify, 0x2d, 5),
            [0x18] = Of(SpellForm.Knock, 0x32),
            [0x19] = Risen(Give(FloatEffect, 1, Level(Mage), 0x5a, TenHours)),
            [0x1a] = Missile(0x17),
            [0x1b] = Own((g, c, r) => BeforeParty(g, c, Stench, MageLevel(g, c) * Hour)),
            [0x1c] = Own((g, c, r) => BeforeParty(g, c, MageWard, 2 * Hour, grows: true)),
            [0x1d] = Of(SpellForm.WizardLock, 0x49),

            [0x24] = Own((g, c, r) => Dispel(g, c, 0x16, 4)),
            [0x25] = Missile(0),
            [0x26] = Missile(4),
            [0x27] = Risen(Give(FlyEffect, 1, Level(Mage).PlusDice(1, 6), 0x57, TenHours)),
            [0x28] = All(0x25, 3, Lives, (g, caster, c) => Lasts(g, c, 4, (MageLevel(g, caster) + 3) * Hour)),
            [0x29] = Figure(0x27, 0x108, (g, c, m) => Hold(g, m, MageLevel(g, c) * 2 * Hour)),
            [0x2a] = Figure(0x2a, 0x102, (g, c, m) => Hold(g, m, MageLevel(g, c) * Hour)),
            [0x2b] = All(0x2e, 2, c => c.Status < ItemRules.StatusGone, (g, caster, c) => c.Effects |= 1 << 5),
            [0x2c] = Missile(1),
            [0x2d] = Give(0x26, 0, Level(Mage, 2), 0x5f),
            [0x2e] = Figure(0x43, 0x100, (g, c, m) => { m.Flags |= PlacedObject.SlowBit; m.Walk.SlowUntil = g.Clock.Ticks + (uint)(0xca8 + MageLevel(g, c) * Hour); }),
            [0x2f] = Conjure(0x50, 0x47, 4, Fixed(1), TenHours),
            [0x30] = Missile(0x18),

            [0x36] = Missile(0x16),
            [0x37] = new SpellCastForm { Form = SpellForm.Remark, Line = Line + 0xbe, Sound = 0x15, Anim = 9 },
            [0x38] = Own(EnchantWeapons),
            [0x39] = Rays(SpellForm.RaysAroundMonster, 0xb4, 1, SpellAmount.Dice(3, 10), 0x900, 9, 0x2c),
            [LiftCurse] = Cure(LiftCurse, 4, 0x40),
            [0x3b] = Give(6, 0, Fixed(0), 0x45),
            [0x3c] = Of(SpellForm.WizardEye, 0x48),

            [0x48] = Own((g, c, r) => Timed(g, c, CloudOfDeath, MageLevel(g, c) * Hour)),
            [0x49] = Missile(3),
            [0x4a] = Figure(0x29, 0x110, (g, c, m) => Hold(g, m, MageLevel(g, c) * Hour)),
            [0x4b] = Own(Travel),

            [0x5a] = Conjure(0x51, 0xb, 5, Level(Mage)),
            [0x5b] = new SpellCastForm { Form = SpellForm.DeathSpell, Damage = SpellAmount.Dice(4, 20), Sound = 0x12 },
            [0x5c] = Own(RayToWall),
            [0x5d] = Give(7, 0, Level(Mage, 10), 0x18, TenHours),
            [0x5e] = Conjure(0x57, 0x33, 0xb, Level(Mage)),
            [0x5f] = Missile(0x19),
            [0x60] = Self(0x11, Level(Mage), Hour, 0x46, 7),

            // Cast without a book: the thief's, the paladin's, the ranger's and what a people has.
            [0x6c] = Own((g, c, r) => Skill(g, c, 0x34, r)),
            [0x6d] = Own(ChangeShape),
            [0x6e] = Cure(0xb4, 4, 0xf),
            [0x6f] = Self(EvilEffect, Level(Paladin, 0x1518, TenHours), 1, 0x50, 7, free: true),
            [0x70] = Own(FindSecretDoor),
            [0x71] = Own((g, c, r) => Skill(g, c, 0x33, r, 2)),
            [0x72] = Own((g, c, r) => Skill(g, c, 0x35, r, 1)),
            [Leap] = Own(LeapAhead),
            [ProphetSpells.LayHands] = Cure(ProphetSpells.LayHands, 3, 0x10),
            [0x75] = Own((g, c, r) => Skill(g, c, 0x38, r, pictures: 3)),
            [0x76] = Own((g, c, r) => Skill(g, c, 0x39, r, 3)),
            [0x77] = Own((g, c, r) => Skill(g, c, 0x32, r, pictures: 9, sound: 0x70, ticks: 2 * Hour * CombatRules.ClassLevel(g, Ranger, c))),
            [0x78] = Of(SpellForm.TurnUndead),

            [0x90] = All(5, 2, Lives, (g, caster, c) => Lasts(g, c, 8, 6 * Hour)),
            [0x91] = Conjure(0x52, 8),
            [0x92] = All(0x71, 2, ProphetRest.Thirsts, (g, caster, c) => c.Water = ProphetItems.HoursOfWater),
            [0x93] = Cure(0x93, 3, 0x10),
            [0x94] = Self(EvilEffect, Level(Cleric, 0x1518, TenHours), 1, 0x50, 8),
            [0x95] = Self(0x14, Fixed(1), TenHours, 0x13, 5),
            [0x96] = Own(FeelAhead),
            [0x97] = Give(9, 2, Fixed(6), 0x30),
            [0x98] = Self(0xa, Level(Cleric, add: 10), TenHours, 0x35, 1, light: true),
            [0x99] = Conjure(0x48, 0x3a),
            [0x9a] = Give(0x27, 0, Level(Cleric, 3), 0x5e),

            [0xa2] = Give(0xb, 3, Level(Cleric, add: 1), 2),
            [0xa3] = new SpellCastForm { Form = SpellForm.Dexterity, EffectMask = 0x2000, Sound = 0x19, Anim = 2 },
            [0xa4] = new SpellCastForm { Form = SpellForm.Strength, EffectMask = 0x1000, Sound = 0x1a, Anim = 2 },
            [0xa5] = Conjure(0x56, 0x1f, 0xa, Level(Cleric, add: 4, div: 2)),
            [0xa6] = Figure(0x28, 0x108, (g, c, m) => Hold(g, m, PriestLevel(g, c) * 2 * Hour)),
            [0xa7] = Give(PoisonSlowed, 4, Level(Cleric), 0x44),
            [0xa8] = Self(0x20, Level(Cleric, 2), Hour, 0x70, 2),
            [0xa9] = Conjure(0x4e, 0x63, 2, Level(Cleric, add: 3)),

            [0xb4] = Cure(0xb4, 4, 0xf),
            [0xb5] = Own((g, c, r) => Dispel(g, c, 0x17, 3)),
            [0xb6] = Give(BarkEffect, 4, Level(Cleric, 5), 0x5b),
            [0xb7] = Give(WardedFromUndead, 2, Level(Cleric), 0x3b, TenHours),
            [0xb8] = Of(SpellForm.PartyBuff, 0x3e, 2),
            [0xb9] = Cure(0xb9, 4, 0x41),
            [0xba] = Own((g, c, r) => BeforeParty(g, c, PriestWard, PriestLevel(g, c) * Hour, grows: true)),

            [0xc6] = Conjure(0x53, 8),
            [0xc7] = Cure(0xc7, 3, 0x11),
            [0xc8] = new SpellCastForm { Form = SpellForm.SelfEffect, EffectMask = 0x8000, EffectIndex = 0xf, Sound = 0x22, Anim = 4 },
            [0xc9] = Give(FreeAction, 4, Level(Cleric), 0x56, TenHours),
            [0xca] = Cure(0xca, 4, 0x3c),
            [0xcb] = Give(0x28, 0, Level(Cleric), 0x5f, TenHours),

            [0xd8] = Conjure(0x54, 8),
            [0xd9] = Cure(0xd9, 3, 0xe),
            [0xda] = Own(FlameStrike),
            [RaiseDead] = Own(Raise),
            [0xdc] = Self(0x29, Level(Cleric), Hour, 0x46, 8),

            [0xea] = Missile(0x14),
            [0xeb] = Cure(0xeb, 3, 0x26),
            [0xec] = Conjure(0x55, 0x23),
        };

        /// <summary>The first string of the party's remarks, and the ration of water the priest's spell gives.</summary>
        const int Line = ProphetInventoryLayout.PlayText;

        /// <summary>The spells' part of the tables.</summary>
        internal static void Fill(SpellTables t)
        {
            t.Branches = Branches();
            t.EffectGiven = EffectGiven;
            t.Targetable = Targetable;
            t.Cures = Cures;
            t.RaysPass = word => (word & FoundWall) == FoundWall;
            t.RayStrikes = RayStrikes;
            t.RaysLight = RaysLight;
            t.DeathStrikes = (g, monster) => g.Here.Monsters[monster].Flags &= ~ProphetFigures.RisesBit;
            t.FlickeringRay = Burning;
            t.RayEndSound = sound => sound == 0 ? 1 : -1;
            t.FlameStrikeFrames = 5;
            t.FlameStrikeSoundFrame = 2;
            t.FlameStrikeSinks = 0x40;
            t.KnockExempt = KnockExempt;
            t.KnockRemark = 0x320;
            t.RemarkingMember = g => PartySay.RandomSpeaker(g);
            t.DetectLabelPicture = 0x48;
            t.DetectLabelColumn = -8;
            t.DetectLabelRow = LabelRow;
            t.DetectLabelEnemiesOnly = true;
            t.CastAdds = g =>
            {
                if (!(g.Story is ProphetHooks hooks) || !hooks.NoRoomToLeap) return null;
                hooks.NoRoomToLeap = false;
                return g.Phrase(", but there is no room");
            };
        }

        /// <summary>The row of the mark over a hostile figure at <paramref name="distance"/>.</summary>
        [PortedFrom("prophet-code2", "0x0005797c")]
        static int LabelRow(GameState g, int distance)
        {
            const int middle = 4 + 0x80, wall = 0xc0;
            int size = Math.Max(2, distance / 8 * 2);
            return middle - size + (g.PartyHeight * size + wall / 2) / wall;
        }

        // ------------------------------------------------------------------ members

        /// <summary>What an effect does beside its bit: the ward against blows by the priest's level, free action ends a paralysis, and who may leap finds it with what is cast without a book.</summary>
        [PortedFrom("prophet-code2", "0x0001c664")]
        static void EffectGiven(GameState g, int effect, int member, int caster)
        {
            const byte once = 0x11, unknown = 0xf;
            const int unread = 0x10;
            var c = g.Party[member];
            switch (effect)
            {
                case BarkEffect:
                    int level = PriestLevel(g, caster);
                    c.BarkSkin = level > 4 ? 5 + (level - 2) / 3 : 5;
                    break;
                case FreeAction:
                    c.Status &= ~CombatRules.StatusParalysed;
                    break;
                case LeapEffect:
                    if ((c.MageSpells[Leap] & unknown) != unknown) break;
                    c.MageSpells[Leap] = once;
                    c.Caster |= unread;
                    break;
            }
        }

        static bool Sleeps(Character c) => c.Race == Ninth && c.HasEffect(SleepEffect);

        /// <summary>Whom a cure (its spell's number) or an effect (its own) can be given to: who has what it cures; else the living, and the sleeping of the ninth people.</summary>
        [PortedFrom("prophet-code2", "0x0001c664")]
        [NotOriginal(NotOriginalKind.Addition, "the program names the spells 0xa7 and 0xb7 here too, but hands on their effects' numbers, so its two rules never held; here they do, by those numbers (session, 23.12.2026)")]
        static bool? Targetable(GameState g, int spell, int member)
        {
            var c = g.Party[member];
            if (c == null || c.Status >= ItemRules.StatusGone) return false;
            switch (spell)
            {
                case RaiseDead: return true;
                case 0xb9: return (c.Status & CombatRules.StatusParalysed) != 0;
                case LiftCurse: return (c.Status & CombatRules.StatusCursed) != 0;
                case 0xca: return (c.Status & (CombatRules.StatusPoisoned | DazedStatus)) != 0;
                case 0xb4: return (c.Status & (CombatRules.StatusDiseased | DazedStatus)) != 0;
                case PoisonSlowed: return (c.Status & CombatRules.StatusPoisoned) != 0;
                case WardedFromUndead when c.Race == Tenth: return false;
                default: return Lives(c) || Sleeps(c);
            }
        }

        /// <summary>The cures that differ from the shared ones; null: the shared ones do it.</summary>
        [PortedFrom("prophet-code2", "0x0001bde8")]
        public static int? Cures(GameState g, int spell, int target, int caster)
        {
            const int healKeeps = 0x88, statusKept = 0x10;
            var c = g.Party[target];
            switch (spell)
            {
                case LiftCurse:
                    c.Status &= ~CombatRules.StatusCursed;
                    c.CurseReturns = g.Clock.GameClock + MageLevel(g, caster) * TenHours;
                    return SpellCast.Cast;
                case 0xca:
                    c.Status &= ~(CombatRules.StatusPoisoned | DazedStatus);
                    return SpellCast.Cast;
                case 0xb4:
                    c.Status &= ~(CombatRules.StatusDiseased | DazedStatus);
                    return SpellCast.Cast;
                case 0xeb:
                    c.Status &= ProphetItems.BlindForGood(c) ? healKeeps | statusKept : healKeeps;
                    c.HitPoints = c.MaxHitPoints;
                    if (c.Race == Ninth) MemberEffects.Set(c, SleepEffect);
                    return SpellCast.Cast;
                case RaiseDead:
                    return RaiseMember(g, c, target, caster);
                default:
                    return null;
            }
        }

        /// <summary>
        /// Raises the dead: not who sleeps, no elf, and only while it has been dead for fewer days than the caster has levels.
        /// It costs a point of constitution and the hit points that went with it. A refusal has its own message and uses the spell up.
        /// </summary>
        [PortedFrom("prophet-code2", "0x0001bde8, 0x00021da8")]
        [OriginalBugKept("B044", "as the original: raising is refused when one of the three level slots is 0; an empty class slot holds -1, so only a member a level drain took to 0 is refused", "0x0001bde8")]
        static int RaiseMember(GameState g, Character c, int target, int caster)
        {
            const int constitution = 2;
            var t = g.Spells;
            int Refuse(string line)
            {
                g.PostMessage(string.Format(g.Phrase(line), c.Name));
                return SpellCast.Refused;
            }
            if ((c.Status & CombatRules.StatusDead) == 0) return Refuse(t.StillAlive);
            if (Sleeps(c)) return Refuse("{0} will wake without help.");
            if (c.Race == PartyMotion.RaceElf) return Refuse(t.NoResurrectElf);
            var who = g.Party[caster];
            int priest = Array.IndexOf(who.ClassIds, Cleric), level = who.ClassIds[0] == Paladin ? who.Levels[0] : priest >= 0 ? who.Levels[priest] : 0;
            if (Array.IndexOf(c.Levels, 0) >= 0 || c.Ability[constitution] == 0 || level <= c.DaysDead) return Refuse(t.NotResurrectable);
            c.DaysDead = 0;
            c.HitPoints = 1;
            c.Status &= ~CombatRules.StatusDead;
            c.Ability[constitution]--;
            LowerHitPoints(g, c, target);
            if (c.Ability[PartyInventory.Strength] < c.BaseAbility[PartyInventory.Strength])
                c.StrengthDrainTick = g.Clock.GameClock + Dice.Roll(g.Random, 2, 4, 0, 0) * TenHours;
            g.PostMessage(string.Format(g.Phrase(t.Resurrected), c.Name));
            return SpellCast.Cast;
        }

        // The hit points a point of constitution less takes: the bonus of each level that had one, shared by the classes.
        static void LowerHitPoints(GameState g, Character c, int member)
        {
            const int constitution = 2;
            int now = c.Ability[constitution], lost = 0, classes = 0;
            for (int slot = 0; slot < Character.Classes && c.ClassIds[slot] != ItemRules.ClassNone; slot++, classes++)
            {
                int cls = c.ClassIds[slot], levels = Math.Min((int)c.Levels[slot], cls < Mage ? 9 : 10);
                if (now > 0) lost += (g.Combat.ConHpBonus[cls / 3, now] - g.Combat.ConHpBonus[cls / 3, now - 1]) * levels;
            }
            if (classes == 0) return;
            c.MaxHitPoints = Math.Max(1, Math.Min(c.MaxHitPoints - lost / classes, Advancement.MaxHp(g, member)));
        }

        /// <summary>The seventh companion has more to say when it is raised, and in one level it goes for good.</summary>
        [PortedFrom("prophet-code2", "0x0001bde8, 0x0001ed0c")]
        static IEnumerable<Request> Raise(GameState g, int caster, Out<int> result)
        {
            const int seventh = ProphetCompanions.Companion7, itsLevel = 0x28, deed = 3, gone = 0x67;
            bool lived = ProphetCompanions.Find(g, seventh) >= 0;
            yield return Request.Call(SpellTargets.CastOnMember(g, -1, RaiseDead, 1, -1, 0x3f, caster, true, 0, result));
            int slot = ProphetCompanions.Find(g, seventh);
            if (lived || slot < 0) yield break;
            if (g.Level != itsLevel)
            {
                yield return Request.Call(ProphetCompanions.Says(g, seventh, 0x378, 0x130, 0x2c));
                yield break;
            }
            ProphetStory.Deed(g, (ProphetHooks)g.Story, deed);
            yield return Request.Call(ProphetCompanions.Says(g, seventh, 0x379, 0x131, 0x2a));
            if (Array.Exists(g.Party[slot].Items, item => item != -1)) yield return Request.Call(ProphetCompanions.Says(g, seventh, 0x377, 0x12f, 0x2b));
            yield return Request.Call(ProphetCompanions.Leaves(g, seventh));
            g.SetQuestFlag(gone);
        }

        // ------------------------------------------------------------------ the caster

        /// <summary>The undead in the level are made out, and the map comes up to show them.</summary>
        [PortedFrom("prophet-code2", "0x0001ed0c")]
        static IEnumerable<Request> DetectUndead(GameState g, int caster, Out<int> result)
        {
            const int effect = 0x12, ticks = 0x708;
            yield return Request.Call(Pictures(g, caster, 0x14, 0));
            var c = g.Party[caster];
            if (!c.HasEffect(effect)) MemberEffects.Count(g, effect, 1);
            Lasts(g, c, effect, ticks);
            yield return Request.Call(AutomapScreen.Screen(g));
        }

        /// <summary>
        /// A spell that takes the party off the ground is not cast where there is no room for it: under one row of walls, and in
        /// the parts of the desert the program names.
        /// </summary>
        [PortedFrom("prophet-code2", "0x0001c664")]
        [OriginalBug("DF-E663", "cast where the party cannot rise, the spell was used up and only then said so", "Thomas, 23.12.2026: a line, and the spell is kept", "0x0001c664, 0x000417b8")]
        static SpellCastForm Risen(SpellCastForm form) => Own((g, caster, result) => Rise(g, caster, form, result));

        static IEnumerable<Request> Rise(GameState g, int caster, SpellCastForm f, Out<int> result)
        {
            if (ProphetDesert.OneRow(g))
            {
                g.PostMessage(g.Phrase("There is no room to rise here."));
                result.Value = SpellCast.Declined;
                yield break;
            }
            yield return Request.Call(SpellTargets.CastOnMember(g, f.EffectMask, f.EffectIndex, f.Anim, f.Duration.Of(g, caster), f.Sound, caster, false, f.TickUnit, result));
        }

        // A skill of the caster's: whether it came off (a thief's: the chance of its column) is not told.
        [PortedFrom("prophet-code2", "0x0001ed0c, 0x0001c664")]
        static IEnumerable<Request> Skill(GameState g, int caster, int effect, Out<int> result, int column = -1, int pictures = -1, int sound = -1, int ticks = 0)
        {
            result.Value = SpellCast.Attempted;
            if (column >= 0 && !ProphetClicks.SkillWorks(g, caster, column)) yield break;
            if (pictures >= 0) yield return Request.Call(Pictures(g, caster, sound, pictures));
            var c = g.Party[caster];
            if (ticks != 0) Lasts(g, c, effect, ticks);
            else MemberEffects.Set(c, effect);
        }

        [PortedFrom("prophet-code2", "0x0001ed0c")]
        static IEnumerable<Request> ChangeShape(GameState g, int caster, Out<int> result)
        {
            if (g.Party[caster].Race != Eighth) yield break;
            result.Value = SpellCast.Attempted;
            yield return Request.Call(ProphetChange.Turn(g, caster));
        }

        /// <summary>The weapons in both hands get a plus until midnight or until magic is dispelled, one more at a time, up to three with their own.</summary>
        [PortedFrom("prophet-code2", "0x0001dffc")]
        static IEnumerable<Request> EnchantWeapons(GameState g, int caster, Out<int> result)
        {
            const int most = 3;
            var c = g.Party[caster];
            for (int slot = PartyInventory.SlotHand0; slot <= PartyInventory.SlotHand1; slot++)
            {
                var type = c.Items[slot] < 0 ? null : g.ItemTypes?[c.Items[slot]];
                if (type == null || type.Kind != 9 && type.Kind != 0xa && type.Kind != 0xb) continue;
                if (c.SlotBonus[slot] < most && c.SlotBonus[slot] + type.Enchantment < most) c.SlotBonus[slot]++;
            }
            yield return Request.Call(Pictures(g, caster, 0x52, 5));
        }

        /// <summary>All magic on the party ends, and every missile within four cells is gone.</summary>
        [PortedFrom("prophet-code2", "0x0001ed0c, 0x0001e8d8")]
        [OriginalBug("DF-E738", "it took the plus the party's own spell had given a weapon too, as did a figure that dispels and the member's death",
                     "Thomas, 25.12.2026: the weapon keeps it until midnight, as in Menzoberranzan", "0x0001cc88")]
        static IEnumerable<Request> Dispel(GameState g, int caster, int sound, int anim)
        {
            const int cells = 4;
            yield return Request.Call(Pictures(g, caster, sound, anim));
            MemberEffects.DispelMagic(g, -1);
            g.Missiles.RemoveAll(m => Math.Abs((m.Row >> 16) - (g.PartyY >> 16)) <= cells && Math.Abs((m.Col >> 16) - (g.PartyX >> 16)) <= cells);
            g.MissileCount = g.Missiles.Count;
            g.FiguresChanged++;
        }

        // ------------------------------------------------------------------ missiles and rays

        // A missile in the direction the player picks, whose life the clock counts.
        [PortedFrom("prophet-code2", "0x0001ed0c")]
        static IEnumerable<Request> Timed(GameState g, int caster, int type, int life)
        {
            var angle = new Out<int>();
            yield return Request.Call(SpellTargets.PickDirection(g, 1, angle));
            yield return Request.Call(Missiles.Launch(g, type, angle.Value, caster, g.PartyY, g.PartyX, life));
        }

        // The first place beyond the party in a direction.
        static void ClearOfParty(GameState g, int angle, out int row, out int col, out int colStep, out int rowStep)
        {
            PartyMotion.StepVector(g, 0x2000, angle, out colStep, out rowStep);
            row = g.PartyY;
            col = g.PartyX;
            while (PartyMotion.PointNearParty(g, row, col)) { row += rowStep; col += colStep; }
        }

        static bool OnMap(GameState g, int row, int col) => row >= 0 && col >= 0 && row >> 16 < g.Here.Data.Height && col >> 16 < g.Here.Data.Width;

        /// <summary>How many pictures of a ward growing lie before its own.</summary>
        const int Growing = 5;

        /// <summary>The pictures of a ward growing, the missile <paramref name="type"/> (<see cref="DrawTables.MorePoses"/>).</summary>
        internal static IEnumerable<(int State, int Frame)> MorePoses(int type)
        {
            if (type != MageWard && type != PriestWard) yield break;
            for (int k = Growing; k > 0; k--) yield return (0, -k);
        }

        /// <summary>A missile that stands right before the party in the direction the player picks, for <paramref name="life"/> game ticks; the wards grow there first.</summary>
        [PortedFrom("prophet-code2", "0x0001d24c, 0x0001e628")]
        [NotOriginal(NotOriginalKind.Addition, "the pictures of a ward growing are shown where it then stands; the original drew them flat over the view, at the column of the click")]
        internal static IEnumerable<Request> BeforeParty(GameState g, int caster, int type, int life, bool grows = false)
        {
            const int growing = 5, growSound = 0x6a, pictureTicks = 3;
            var angle = new Out<int>();
            yield return Request.Call(SpellTargets.PickDirection(g, 1, angle));
            ClearOfParty(g, angle.Value, out int row, out int col, out _, out _);
            if (!OnMap(g, row, col)) yield break;
            if (grows)
            {
                SpellEffects.Sound(g, growSound);
                SoundQueue.Flush(g);
                var shown = ProphetMissiles.Place(g, type, 0, life, row, col);
                for (int k = growing; k >= 0 && shown != null; k--)
                {
                    shown.WideFrame = -k;       // the pictures of its growing lie before its own
                    yield return Request.Call(ProphetMainLoop.Render(g));
                    yield return Request.Frame(pictureTicks);
                }
                if (shown != null) Missiles.RemoveRecord(g, shown, 0);
            }
            yield return Request.Call(Missiles.Launch(g, type, 0, caster, row, col, life));
        }

        /// <summary>The ray that takes everything before it: up to three eighths of a cell per level or the first wall, 100 points for each figure in it.</summary>
        [PortedFrom("prophet-code2", "0x0001dba4")]
        [OriginalBug("DF-E431", "the ray's length was measured in the direction the player picked, but it always went straight ahead",
                     "Thomas, 23.12.2026: it goes where the player pointed, as in Menzoberranzan", "0x0001dba4")]
        [OriginalBug("DF-E454", "its length was measured by letting the party step along it, so an exit within its reach took the party out of the level",
                     "Thomas, 23.12.2026: it is measured as a missile flies, as in Menzoberranzan", "0x0001dba4")]
        [OriginalBug("DF-E704", "in step mode its length was measured in whole cells but counted as eighths, so it went only about a cell far where fewer than five were free",
                     "it is measured in eighths in step mode too (owner, 23 December 2026)", "0x0001dba4, 0x0004fdf4")]
        static IEnumerable<Request> RayToWall(GameState g, int caster, Out<int> result)
        {
            var angle = new Out<int>();
            var fits = new Out<int>();
            yield return Request.Call(SpellTargets.PickDirection(g, 1, angle));
            CombatRules.BreakInvisibility(g, caster);
            bool stepMode = g.StepMovement;
            g.StepMovement = false;     // as for the ray itself (SpellEffects.RayFan)
            ClearOfParty(g, angle.Value, out int row, out int col, out int colStep, out int rowStep);
            bool onMap = OnMap(g, row, col);
            int steps = 0, most = MageLevel(g, caster) * 3;
            while (onMap && steps < most)
            {
                yield return Request.Call(PartyMotion.CanStandAt(g, row, col, PartyMotion.MoverMissile, fits));
                if (fits.Value == 0) break;
                row += rowStep;
                col += colStep;
                steps++;
            }
            g.StepMovement = stepMode;
            if (!onMap) yield break;
            int ahead = angle.Value - g.Facing;
            yield return Request.Call(SpellEffects.RayFan(g, ahead, ahead, steps / 5 + 1, 100, 0x80000, 0, Ray, 0x51, g.PartyX, g.PartyY));
        }

        /// <summary>A wall that was found to hide a way lets a ray through.</summary>
        const int FoundWall = 0xa00;

        /// <summary>The figures that only fire keeps from rising again, and the missiles that are hot enough.</summary>
        static readonly int[] RisesFromAllButFire = { 5, 0x1e }, Hot = { 0, 4, Burning, 0xa, 0xc, 0x14, 0x16, 0x17 };

        [PortedFrom("prophet-code2", "0x0001cdb0")]
        static void RayStrikes(GameState g, int figure, int kind)
        {
            var m = g.Here.Monsters[figure];
            if (kind == Ray || Array.IndexOf(Hot, kind) >= 0 && Array.IndexOf(RisesFromAllButFire, m.Type) >= 0) m.Flags &= ~ProphetFigures.RisesBit;
        }

        [PortedFrom("prophet-code2", "0x0001cdb0")]
        static void RaysLight(GameState g, int kind, List<PlacedObject> points)
        {
            if (kind != Burning) return;
            foreach (var p in points) ProphetMissiles.Ignite(g, kind, p.Col >> 16, p.Row >> 16);
        }

        /// <summary>The pillar of fire on a figure, which sets the webs round it alight.</summary>
        [PortedFrom("prophet-code2", "0x0001dc90")]
        [OriginalBug("DF-E672", "the fire that keeps two kinds of figures from rising again was told so only after the blow, so one it had just slain rose all the same",
                     "Thomas, 23.12.2026: before the blow, as every other fire does", "0x0001dc90")]
        static IEnumerable<Request> FlameStrike(GameState g, int caster, Out<int> result)
        {
            const int pillar = 10;
            var picked = new Out<int>();
            yield return Request.Call(SpellTargets.PickMonster(g, picked));
            if (picked.Value == -1)
            {
                result.Value = SpellCast.Aborted;
                yield break;
            }
            var m = g.Here.Monsters[picked.Value];
            RayStrikes(g, picked.Value, pillar);
            ProphetMissiles.Ignite(g, pillar, m.Col >> 16, m.Row >> 16);
            yield return Request.Call(SpellEffects.FlameStrike(g, picked.Value, 0x20, 0x21));
        }

        // ------------------------------------------------------------------ the level

        /// <summary>
        /// The party goes at once to the cell the player picks on the map (<see cref="ProphetAutomapScreen"/>), in any level it
        /// has mapped; its own cell, leaving the map and one closed place in level 2 give the spell up. Into the edge of the desert it is death.
        /// </summary>
        [PortedFrom("prophet-code2", "0x0001bba0")]
        [OriginalBug("DF-E561", "the desert's western edge did nothing to who came there by this spell", "it harms as the other edges do (Thomas, 23.12.2026)", "0x0001bba0")]
        static IEnumerable<Request> Travel(GameState g, int caster, Out<int> result)
        {
            const int sound = 0x6e, closedLevel = 2, over = 100;
            var hooks = (ProphetHooks)g.Story;
            int col = g.PartyX >> 16, row = g.PartyY >> 16;
            hooks.PicksCell = true;
            hooks.PickedCell = (g.Level, row, col);
            yield return Request.Call(AutomapScreen.Screen(g));
            hooks.PicksCell = false;
            var goal = hooks.PickedCell;
            if (goal == (g.Level, row, col) || goal.Level == closedLevel && goal.Col > 0 && goal.Col < 0xb && goal.Row > 0xe && goal.Row < 0x1a)
            {
                result.Value = SpellCast.Aborted;
                yield break;
            }
            SpellEffects.Sound(g, sound);
            SoundQueue.Flush(g);
            hooks.MovedByStone = true;
            yield return Request.Call(PartyMotion.Teleport(g, col, row, goal.Col, goal.Row, 0, goal.Level));
            hooks.MovedByStone = false;
            if (goal.Level != ProphetDesert.Level || goal.Row > 5 && goal.Row < 0xfa && goal.Col > 5 && goal.Col < 0xfa) yield break;
            for (int i = 0; i < GameState.PartySize; i++)
            {
                var c = g.Party[i];
                if (c != null && Lives(c)) yield return Request.Call(CombatFlow.DamageMember(g, i, c.HitPoints + over));
            }
        }

        /// <summary>The doors that no spell opens.</summary>
        [PortedFrom("prophet-code2", "0x0001e498")]
        static bool KnockExempt(GameState g, int col, int row) => g.Level == 0x14 && row == 0xf && (col == 8 || col == 3) || g.Level == 2 && row == 0x14 && col == 0xa;

        /// <summary>The caster feels along the way ahead up to the first thing that bars it, and says whether a pit that opens is there.</summary>
        [PortedFrom("prophet-code2", "0x0001d924, 0x00039bf0")]
        static IEnumerable<Request> FeelAhead(GameState g, int caster, Out<int> result)
        {
            const int step = 0x5000, pitKind = 8, found = 0xbc, nothing = 0xbd, remark = 0x3c;
            yield return Request.Call(Pictures(g, caster, 0x6f, 0));
            int col = g.PartyX, row = g.PartyY;
            g.SetFacing((g.Facing / 45 + 1) % 8 / 2 * 90);
            var fits = new Out<int>();
            bool pit = false;
            while (!pit)
            {
                PartyMotion.StepVector(g, step, g.Facing, out int colStep, out int rowStep);
                g.PartyX += colStep;
                g.PartyY += rowStep;
                yield return Request.Call(PartyMotion.CanStandAt(g, g.PartyY, g.PartyX, PartyMotion.MoverProbe, fits));
                if (fits.Value == 0) break;
                pit = g.Here.Objects.Find(g.PartyX >> 16, g.PartyY >> 16)?.Kind == pitKind;
            }
            g.PartyX = col;
            g.PartyY = row;
            yield return Request.Call(PartySay.Say(g, caster, Line + (pit ? found : nothing)));
            if (pit) g.PendingStoryEvent = remark;
        }

        /// <summary>
        /// Looks round from the party, a degree to either side at a time, for a wall that hides something: the first one not yet
        /// found, by one chance in three, turns the party to it and stands open for three seconds.
        /// </summary>
        [PortedFrom("prophet-code2", "0x0001e0fc")]
        [OriginalBug("DF-E705", "in step mode the party was turned to the very degree of the wall it found, so it stood askew and its next turns and steps went askew too",
                     "in step mode it faces the nearest quarter (owner, 23 December 2026)", "0x0001e0fc")]
        [NotOriginal(NotOriginalKind.Addition, "a look that leaves the map ends there; the original read on behind its cells")]
        static IEnumerable<Request> FindSecretDoor(GameState g, int caster, Out<int> result)
        {
            const int wall = 0x3f, shownTicks = 0x36;
            result.Value = SpellCast.Attempted;
            var lv = g.Here.Data;
            int found = -1, facing = 0;
            for (int off = 0; off < 0xb4 && found < 0; off++)
                for (int side = 0; side < (off == 0 ? 1 : 2) && found < 0; side++)
                {
                    facing = ((side == 0 ? g.Facing + off : g.Facing - off) % 360 + 360) % 360;
                    found = HiddenAt(g, facing);
                }
            if (found < 0) yield break;
            g.SetFacing(facing);
            yield return Request.Call(SpellEffects.Render(g));
            int word = lv.WordAt(found);
            lv.SetWordAt(found, word & ~wall);
            g.WallsChanged++;
            yield return Request.Call(SpellEffects.Render(g));
            yield return Request.Frame(shownTicks);
            lv.SetWordAt(found, lv.WordAt(found) & ~wall | word & wall);
            g.WallsChanged++;
            yield return Request.Call(SpellEffects.Render(g));
        }

        // The first wall in a direction, when it hides something not yet found and the chance is met; else -1.
        static int HiddenAt(GameState g, int angle)
        {
            const int hides = 0x800, open = 0x200, seen = 0x400, wall = 0x3f;
            var lv = g.Here.Data;
            PartyMotion.StepVector(g, 0x5000, angle, out int colStep, out int rowStep);
            int row = g.PartyY, col = g.PartyX, cell;
            do
            {
                row += rowStep;
                col += colStep;
                if (!OnMap(g, row, col)) return -1;
                cell = (row >> 16) * lv.Width + (col >> 16);
            } while ((lv.WordAt(cell) & wall) == 0);
            int word = lv.WordAt(cell);
            if (cell == 0 || (word & hides) == 0 || (word & open) != 0 || Dice.Roll(g.Random, 1, 3, 0, 0) != 1) return -1;
            int behind;
            do
            {
                row += rowStep;
                col += colStep;
                if (!OnMap(g, row, col)) return -1;
                behind = (row >> 16) * lv.Width + (col >> 16);
            } while (behind == cell);
            return (lv.WordAt(behind) & seen) == 0 ? cell : -1;
        }

        /// <summary>The party's heights in the frames of a leap.</summary>
        [PortedFrom("prophet-code2", "0x0008335c")]
        static readonly int[] LeapHeights = { 242, 272, 302, 332, 362, 362, 332, 302, 272, 242, 212 };

        /// <summary>
        /// The party leaps: up and down again, and in the middle of it two and a third cells ahead, in step mode two, as far as walls let it. It
        /// goes over what would hold a walker and into what would take one away. From the floor only, and where there is room above.
        /// </summary>
        [PortedFrom("prophet-code2", "0x0001de24")]
        [OriginalBug("DF-E678", "in step mode each of the leap's seven steps was a whole cell, so it went up to seven cells, three times as far as in free movement",
                     "Thomas, 23.12.2026: two cells, about as far as in free movement", "0x0001de24")]
        static IEnumerable<Request> LeapAhead(GameState g, int caster, Out<int> result)
        {
            const int firstMove = 2, lastMove = 8, firstCell = 4, secondCell = 6, sound = 0x68, desertRemark = 0x6a;
            result.Value = SpellCast.Attempted;
            SpellEffects.Sound(g, sound);
            SoundQueue.Flush(g);
            if (g.PartyHeight != MenzoHeight.Floor) yield break;
            if (ProphetDesert.OneRow(g))
            {
                if (g.Level == ProphetDesert.Level) g.PendingStoryEvent = desertRemark;
                else if (g.Story is ProphetHooks hooks) hooks.NoRoomToLeap = true;
                yield break;
            }
            PartyMotion.StepVector(g, 0x5555, g.Facing, out int colStep, out int rowStep);
            var fits = new Out<int>();
            for (int k = 0; k < LeapHeights.Length; k++)
            {
                g.PartyHeight = LeapHeights[k];
                if (g.StepMovement ? k == firstCell || k == secondCell : k >= firstMove && k <= lastMove)
                    foreach (var (rows, cols) in new[] { (rowStep, colStep), (rowStep, 0), (0, colStep) })     // along a wall it slides
                    {
                        int level = g.Level, row = g.PartyY, col = g.PartyX;
                        yield return Request.Call(PartyMotion.CanStandAt(g, row + rows, col + cols, PartyMotion.MoverParty, fits));
                        if (g.Level != level || g.PartyY != row || g.PartyX != col)     // a way out took it
                        {
                            g.PartyHeight = MenzoHeight.Floor;
                            yield break;
                        }
                        if (fits.Value == 0) continue;
                        g.PartyY += rows;
                        g.PartyX += cols;
                        break;
                    }
                yield return Request.Call(SpellEffects.Render(g));
            }
        }
    }
}
