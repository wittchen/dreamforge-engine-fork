// SPDX-License-Identifier: GPL-3.0-only
// Menzoberranzan: what each of its spell numbers does when it is cast (SpellTables.Branches). Most take a form the shared
// code has (Simulation/Spells/SpellCast); the ones only this game knows are the sequences below. A mage's number is its
// level times 18 plus its place, a priest's the same from 0x90 on; the seventh mage level holds what is cast without a book.
using System;
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public static class MenzoSpellCasts
    {
        const int Mage = ItemRules.ClassMage, Cleric = ItemRules.ClassCleric;
        const int Hour = ClockState.TicksPerHour, TenHours = CombatRules.TicksPerTenHours;

        /// <summary>The helm's numbers in the seventh mage level, whose readiness <see cref="MenzoHelm"/> keeps.</summary>
        public const int HelmPoison = 0x6c, HelmLightning = 0x6d, HelmGust = 0x6e, HelmCharm = 0x6f, LayHands = 0x71;

        // The missiles a spell launches with a life of its own, and the one that holds a figure.
        internal const int CloudOfDeath = 5, Stench = 7, Web = 0xc, AcidBolt = 0x17;
        const int Blades = 0x16, Ray = 0xb;
        internal const int LightningBolt = 1;

        // ------------------------------------------------------------------ the forms

        // An effect on the member the player picks; the mask is its bit in the first word, 0 for an effect of the second.
        static SpellCastForm Give(int effect, int anim, SpellAmount duration, int sound, int unit = Hour, bool free = false) => new SpellCastForm
        {
            Form = SpellForm.OnMember, EffectMask = effect < Character.FirstWordEffects ? 1 << effect : 0, EffectIndex = effect, Anim = anim, Duration = duration,
            Sound = sound, TickUnit = unit, NotUsedUp = free,
        };

        static SpellCastForm Cure(int spell, int anim, int sound, int firstSound = -1) => new SpellCastForm
        { Form = SpellForm.OnMember, EffectMask = -1, EffectIndex = spell, Anim = anim, Duration = SpellAmount.Fixed(-1), Sound = sound, FirstSound = firstSound, Cure = true };

        static SpellCastForm Self(int effect, SpellAmount duration, int unit, int sound, bool light = false, bool free = false) => new SpellCastForm
        {
            Form = SpellForm.SelfEffect, EffectMask = effect < Character.FirstWordEffects ? 1 << effect : 0, EffectIndex = effect, Duration = duration, TickUnit = unit,
            Sound = sound, Light = light, NotUsedUp = free,
        };

        static SpellCastForm Conjure(int item, int sound, int timer = -1, SpellAmount? duration = null, int unit = Hour) => new SpellCastForm
        {
            Form = SpellForm.Conjure, Item = item, Sound = sound, ItemEffectBit = timer < 0 ? -1 : timer == 0xa ? 0x400 : timer == 0xb ? 0x800 : 1 << timer, ItemTimerSlot = timer,
            Duration = duration ?? SpellAmount.Fixed(-1), TickUnit = unit,
        };

        static SpellCastForm Of(SpellForm form, int sound = -1, int anim = -1) => new SpellCastForm { Form = form, Sound = sound, Anim = anim };
        static SpellCastForm Missile(int type) => new SpellCastForm { Form = SpellForm.Missile, MissileType = type };

        // A ray or a fan of rays: the damage once for all, the figures proof against it, its missile type.
        static SpellCastForm Rays(SpellForm form, int spread, int range, SpellAmount damage, int proof, int kind, int sound) => new SpellCastForm
        { Form = form, AngleFirst = -spread, AngleLast = spread, RayRange = range, Damage = damage, ImmunityMask = proof, MarkCells = spread == 0 ? 0 : 1, RayKind = kind, Sound = sound };

        static SpellCastForm Figure(int sound, int proof, Action<GameState, int, PlacedObject> does) => new SpellCastForm
        { Form = SpellForm.OnFigure, Sound = sound, MonsterImmunity = proof, Strikes = (g, caster, index) => At(g, caster, index, does) };

        static IEnumerable<Request> At(GameState g, int caster, int index, Action<GameState, int, PlacedObject> does)
        {
            does(g, caster, g.Here.Monsters[index]);
            yield break;
        }

        static SpellCastForm Own(Func<GameState, int, Out<int>, IEnumerable<Request>> casts, bool free = false) => new SpellCastForm { Form = SpellForm.Own, Casts = casts, NotUsedUp = free };

        static SpellCastForm KeptWhenGivenUp(SpellCastForm form)
        {
            form.GivenUpAborts = true;
            return form;
        }

        static SpellAmount Level(int cls, int mul = 1, int add = 0, int div = 1) => SpellAmount.Level(cls, mul, add, div);
        static SpellAmount Fixed(int value) => SpellAmount.Fixed(value);
        static int MageLevel(GameState g, int caster) => CombatRules.ClassLevel(g, Mage, caster);
        static int PriestLevel(GameState g, int caster) => CombatRules.ClassLevel(g, Cleric, caster);

        // A figure held for so many ticks.
        static void Hold(GameState g, PlacedObject m, int ticks)
        {
            m.Flags |= FigureWalk.HeldBit;
            m.Walk.HeldUntil = g.Clock.Ticks + (uint)ticks;
        }

        // ------------------------------------------------------------------ the table

        /// <summary>The spells by number; a number without an entry casts and does nothing, as in the original.</summary>
        [PortedFrom("menzo-code2", "0x0001ce80, 0x0001ba10")]
        [OriginalBug("DF-E441", "giving up the choice of a figure for one priest's spell of the fifth level, or having no figure in sight, used the spell up; every other spell with such a choice is kept",
                     "Thomas, 22.12.2026: it is kept", "0x0001e30d")]
        [OriginalBugKept("DF-E446", "session, confirmed by Thomas, 23.12.2026: kept - the priest's spell 0x96 lasts by the mage level, which a priest does not have (1)", "0x0001dd4c")]
        [OriginalBugKept("DF-E448", "session, confirmed by Thomas, 23.12.2026: kept - the wall of blades hurts in every frame whoever stands in it", "0x00038438")]
        [NotOriginal(NotOriginalKind.Placeholder, "the skill against a trapped item (0x72) lays its effect, but nothing asks for it: the program never traps an item")]
        [NotOriginal(NotOriginalKind.Inferred, "the armour spell (0x00) ends when its points are used up, as its text says and Strahd's Possession does; the original counted them and let it last for good (0x0001afec, 0x0001f4a4)")]
        internal static Dictionary<int, SpellCastForm> Branches() => new Dictionary<int, SpellCastForm>
        {
            [0x00] = Give(0, 0, Fixed(0), 3),
            [0x01] = Rays(SpellForm.RayFan, 0x3c, 2, Level(Mage, 2).PlusDice(1, 3), 0x2100, 8, 7),
            [0x02] = Conjure(0x7e, 0xa, 3, Level(Mage, add: 3)),
            [0x03] = Give(0x1a, 0, Level(Mage), 0x58),
            [0x04] = Self(1, Level(Mage), TenHours, 0x34, light: true),
            [0x05] = Missile(6),
            [0x06] = Give(2, 0, Level(Mage, 5), 0x42),
            [0x07] = Give(0x1b, 6, Level(Mage), 0x54),
            [0x08] = Give(0x1c, 0, Level(Mage, 2), 0x5e),
            [0x09] = Conjure(0x7c, 0x60, 1, Level(Mage)),
            [0x0a] = Figure(0x64, 0x100, (g, c, m) => { m.Flags |= FigureWalk.TurnedBit; m.Walk.TurnedUntil = g.Clock.Ticks + 0xa8c0; }),

            [0x12] = Rays(SpellForm.RayAhead, 0, 0x14, SpellAmount.Dice(3, 6), 0x2100, 8, 0),
            [0x13] = Give(3, 1, Level(Mage, add: 3), 6),
            [0x14] = Of(SpellForm.Identify, 0x2d, 5),
            [0x15] = Give(0x1d, 1, Level(Mage, add: 2), 0x59),
            [0x16] = Missile(2),
            [0x17] = Give(0x2d, 1, Level(Mage, Hour, TenHours), 0x4f, 1),
            [0x18] = Give(0x1e, 1, Level(Mage), 0x5a, TenHours),
            [0x19] = Missile(0x18),
            [0x1a] = Own((g, c, r) => BeforeParty(g, c, Stench, MageLevel(g, c) * Hour)),
            [0x1b] = new SpellCastForm { Form = SpellForm.OnFigure, Sound = 0x43, MonsterImmunity = 0x100, Strikes = CatchInWeb },

            [0x24] = Of(SpellForm.DispelMagic, 0x16),
            [0x25] = Missile(0),
            [0x26] = Missile(4),
            [0x27] = Give(4, 1, Level(Mage, add: 3), 0x25),
            [0x28] = Figure(0x43, 0x100, (g, c, m) => { m.Flags |= PlacedObject.SlowBit; m.Walk.SlowUntil = g.Clock.Ticks + (uint)(0xca8 + MageLevel(g, c) * Hour); }),
            [0x29] = Figure(0x27, 0x108, (g, c, m) => Hold(g, m, MageLevel(g, c) * 2 * Hour)),
            [0x2a] = Of(SpellForm.Invisibility, 0x30, 2),
            [0x2b] = Missile(LightningBolt),
            [0x2c] = Conjure(0x7f, 0x47, 4, Fixed(1), TenHours),
            [0x2d] = Give(0x1f, 1, Level(Mage).PlusDice(1, 6), 0x57, TenHours),
            [0x2e] = Give(0x26, 0, Level(Mage, 2), 0x5f),
            [0x2f] = Missile(0x19),

            [0x36] = KeptWhenGivenUp(Rays(SpellForm.RaysAroundMonster, 0xb4, 7, SpellAmount.Dice(3, 10), 0x900, 9, 0x2c)),
            [0x37] = Give(6, 0, Fixed(0), 0x45),
            [0x38] = Of(SpellForm.WizardEye, 0x48),
            [0x39] = Missile(AcidBolt),
            [0x3a] = Figure(0x4b, 0x100, (g, c, m) => m.Flags |= FigureCombat.BacklashBit),
            [0x3b] = Own(MenzoStoryItems.CastFilmSpell),
            [0x3c] = Figure(0x66, 0x100, (g, c, m) => { m.Flags |= FigureWalk.ImmobileBit; m.Walk.ActsAt = g.Clock.Ticks + 0x10e0; }),
            [0x3d] = Own(EnchantWeapons),

            [0x48] = Missile(3),
            [0x49] = Figure(0x29, 0x110, (g, c, m) => Hold(g, m, MageLevel(g, c) * Hour)),
            [0x4a] = Give(0x20, 0, Level(Mage, 2), 0x5d),
            [0x4b] = Give(0x21, 0, Level(Mage, add: 4), 0x61),
            [0x4c] = Own((g, c, r) => Timed(g, c, CloudOfDeath, MageLevel(g, c) * Hour)),

            [0x5a] = Conjure(0x80, 0xb, 5, Level(Mage)),
            [0x5b] = Own(DeathAround),
            [0x5c] = Conjure(0x86, 0x33, 0xb, Level(Mage)),
            [0x5d] = Rays(SpellForm.RayAhead, 0, 0x14, SpellAmount.Dice(3, 6), 0x900, 9, 0x3d),
            [0x5e] = Self(0x11, Level(Mage), Hour, 0x46),
            [0x5f] = Give(7, 0, Level(Mage, 10), 0x18, TenHours),
            [0x60] = Own(RayToWall),

            // Cast without a book: the helm's four, the paladin's, the thief's, the ranger's and what a people has.
            [HelmPoison] = Give(0x2e, 0, Fixed(2), 0x59),
            [HelmLightning] = Own(HelmBolt),
            [HelmGust] = Own(GustOfWind),
            [HelmCharm] = Give(0x32, 1, Fixed(3), 6, free: true),
            [0x70] = Own(SenseFoes, free: true),
            [LayHands] = Cure(LayHands, 3, 0x10),
            [0x72] = Skill(0x33), [0x73] = Skill(0x34), [0x74] = Skill(0x39), [0x75] = Skill(0x35), [0x76] = Skill(0x36, Hour), [0x77] = Skill(0x38),
            [0x78] = Own(FindSecretDoor, free: true),
            [0x79] = Give(0x31, 1, Fixed(3), 0x5a, TenHours, free: true),
            [0x7a] = Give(0x30, 1, Fixed(0x3b10), 6, 1, free: true),
            [0x7b] = Give(0x2c, 0, Fixed(8), 0x53, free: true),
            [0x7c] = Self(0x14, Fixed(1), TenHours, 0x13, free: true),
            [0x7d] = Own(Jump, free: true),

            [0x90] = Give(8, 2, Fixed(6), 5),
            [0x91] = Cure(0x91, 3, 0x10),
            [0x92] = Conjure(0x81, -1),
            [0x93] = Self(0x14, Fixed(1), TenHours, 0x13),
            [0x94] = Self(0xa, Level(Cleric, add: 10), TenHours, 0x35, light: true),
            [0x95] = Conjure(0x5d, 0x38),
            [0x96] = Self(0x22, Level(Mage, 0x1518, TenHours), 1, 0x50),
            [0x97] = Give(0x2b, 0, Level(Cleric, 4), 0x53),
            [0x98] = Give(0x27, 0, Level(Cleric, 3), 0x5e),

            [0xa2] = Give(0xb, 3, Level(Cleric, add: 1), 2),
            [0xa3] = Conjure(0x85, 0x1f, 0xa, Level(Cleric, add: 4, div: 2)),
            [0xa4] = Figure(0x28, 0x108, (g, c, m) => Hold(g, m, PriestLevel(g, c) * 2 * Hour)),
            [0xa5] = Give(0x10, 4, Level(Cleric), 0x44),
            [0xa6] = new SpellCastForm { Form = SpellForm.Strength, EffectMask = 0x1000, Sound = 0x1a, Anim = 2 },
            [0xa7] = new SpellCastForm { Form = SpellForm.Dexterity, EffectMask = 0x2000, Sound = 0x19, Anim = 2 },
            [0xa8] = Conjure(0x7b, 0x4e, 0, Level(Cleric, 2)),
            [0xa9] = Conjure(0x7d, 0x63, 2, Level(Cleric, add: 3)),

            [0xb4] = Give(0x23, 4, Level(Cleric, add: 1), 0x59),
            [0xb5] = Cure(0xb5, 4, 0xf),
            [0xb6] = Of(SpellForm.DispelMagic, 0x17),
            [0xb7] = Give(0x24, 4, Level(Cleric, 5), 0x5b),
            [0xb8] = Of(SpellForm.PartyBuff, 0x3e, 2),
            [0xb9] = Cure(0xb9, 4, 0x41),

            [0xc6] = Cure(0xc6, 3, 0x11),
            [0xc7] = Conjure(0x82, 8),
            [0xc8] = new SpellCastForm { Form = SpellForm.SelfEffect, EffectMask = 0x8000, EffectIndex = 0xf, Sound = 0x22 },
            [0xc9] = Cure(0xc9, 4, 0x3c),
            [0xca] = Give(0x2a, 0, Level(Cleric, 2), 0x5d),
            [0xcb] = Give(0x25, 4, Level(Cleric), 0x44, TenHours),
            [0xcc] = Give(0x28, 0, Level(Cleric), 0x5f, TenHours),

            [0xd8] = Cure(0xd8, 3, 0xe),
            [0xd9] = Conjure(0x83, 8),
            [0xda] = new SpellCastForm { Form = SpellForm.FlameStrike, Sound = 0x20, Sound2 = 0x21, GivenUpAborts = true },
            [0xdb] = Self(0x29, Level(Cleric), Hour, 0x46),
            [0xdc] = Cure(0xdc, 1, 0x42, firstSound: 0x3f),

            [0xea] = Cure(0xea, 3, 0x26),
            [0xeb] = Conjure(0x84, 0x23),
            [0xec] = Own((g, c, r) => BeforeParty(g, c, Blades, PriestLevel(g, c) * Hour)),
            [0xed] = Missile(0x15),
        };

        internal const int FreeAction = 0x25;

        /// <summary>What an effect does beside its bit: the vestment's ward against blows by the priest's level, free action ends a paralysis.</summary>
        [PortedFrom("menzo-code2", "0x0001afec")]
        internal static void EffectGiven(GameState g, int effect, int member, int caster)
        {
            const int vestment = 0x24;
            var c = g.Party[member];
            if (effect == vestment)
            {
                int level = PriestLevel(g, caster);
                c.BarkSkin = level > 4 ? 5 + (level - 2) / 3 : 5;
            }
            else if (effect == FreeAction) c.Status &= ~CombatRules.StatusParalysed;
        }

        // ------------------------------------------------------------------ missiles

        // A missile in the direction the player picks, whose life the clock counts.
        [PortedFrom("menzo-code2", "0x0001ce80")]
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

        /// <summary>A missile that stands right before the party in the direction the player picks, for <paramref name="life"/> game ticks.</summary>
        [PortedFrom("menzo-code2", "0x0001b988")]
        static IEnumerable<Request> BeforeParty(GameState g, int caster, int type, int life)
        {
            var angle = new Out<int>();
            yield return Request.Call(SpellTargets.PickDirection(g, 1, angle));
            ClearOfParty(g, angle.Value, out int row, out int col, out _, out _);
            if (OnMap(g, row, col)) yield return Request.Call(Missiles.Launch(g, type, 0, caster, row, col, life));
        }

        /// <summary>The web lies on the figure's place and holds it while it lasts; under the open sky it finds nothing to hang on.</summary>
        [PortedFrom("menzo-code2", "0x0001ba10")]
        static IEnumerable<Request> CatchInWeb(GameState g, int caster, int index)
        {
            var m = g.Here.Monsters[index];
            if (g.Here.Data.Header.Sky == ViewLayout.NoSky)
                yield return Request.Call(Missiles.Launch(g, Web, 0, caster, m.Row, m.Col, MageLevel(g, caster) * 0x5460));
        }

        /// <summary>
        /// What a spell's missile does to a figure beside its dice: the cloud of death kills up to three hit dice, four and five
        /// by chance, else 1d10; the stench stuns for 2 to 5 hours; the acid keeps the figure marked as long.
        /// </summary>
        [PortedFrom("menzo-code2", "0x00019980")]
        internal static int MissileOnFigure(GameState g, int missile, PlacedObject m, MonsterType type, int damage)
        {
            const int stunned = 0x400, marked = 0x40;
            switch (missile)
            {
                case CloudOfDeath:
                    if (CombatRules.Proof(g, type, 0x180)) return 0;
                    int some = Dice.Roll(g.Random, 1, 10, 0, 0);
                    bool dies = type.HitDice < 4 || type.HitDice == 4 && Monsters.Below(g, 10) < 8 || type.HitDice == 5 && Monsters.Below(g, 10) < 4;
                    return dies ? m.Hp : some;
                case Stench:
                case AcidBolt:
                    m.Flags = m.Flags & ~FigureWalk.ParalysedBits | (missile == Stench ? stunned : marked);
                    m.Walk.ParalysedUntil = g.Clock.Ticks + (uint)(Dice.Roll(g.Random, 1, 4, 1, 0) * Hour);
                    return missile == Stench ? 0 : damage;
                default:
                    return damage;
            }
        }

        /// <summary>The ray that takes everything before it: up to three eighths of a cell per level or the first wall, 100 points for each figure in it.</summary>
        [PortedFrom("menzo-code2", "0x0001c178")]
        [OriginalBug("DF-E431", "the ray's length was measured in the direction the player picked, but it always went straight ahead",
                     "Thomas, 22.12.2026: it goes where the player pointed, as the other rays do", "0x0001c178")]
        [OriginalBug("DF-E454", "its length was measured by letting the party step along it, so an exit within its reach took the party out of the level",
                     "session, confirmed by Thomas, 23.12.2026: it is measured as a missile flies, which goes through nothing and sets off nothing", "0x0001c178, 0x00043664")]
        [OriginalBug("DF-E681", "in step mode its length was measured in whole cells but counted as eighths, so before a wall less than five cells away it reached about one cell",
                     "Thomas, 23.12.2026: it is measured in eighths of a cell whichever way the party moves", "0x0001c178")]
        static IEnumerable<Request> RayToWall(GameState g, int caster, Out<int> result)
        {
            var angle = new Out<int>();
            var fits = new Out<int>();
            yield return Request.Call(SpellTargets.PickDirection(g, 1, angle));
            CombatRules.BreakInvisibility(g, caster);
            bool stepMode = g.StepMovement;
            g.StepMovement = false;
            ClearOfParty(g, angle.Value, out int row, out int col, out int colStep, out int rowStep);
            g.StepMovement = stepMode;
            if (!OnMap(g, row, col)) yield break;
            int steps = 0, most = MageLevel(g, caster) * 3;
            while (steps < most)
            {
                yield return Request.Call(PartyMotion.CanStandAt(g, row, col, PartyMotion.MoverMissile, fits));
                if (fits.Value == 0) break;
                row += rowStep;
                col += colStep;
                steps++;
            }
            int ahead = angle.Value - g.Facing;
            yield return Request.Call(SpellEffects.RayFan(g, ahead, ahead, steps / 5 + 1, 100, 0, 0, Ray, 0x51, g.PartyX, g.PartyY));
        }

        /// <summary>The helm's lightning: nobody's bolt, and the helm needs a day (<see cref="MenzoHelm"/>).</summary>
        [PortedFrom("menzo-code2", "0x0001ce80")]
        [OriginalBug("DF-E443", "it started in the middle of the party, and in slanting directions its first step ended still among the members, whom it burnt",
                     "Thomas, 22.12.2026: it starts before the party, and strikes at once who stands there", "0x0001ce80, 0x000385ec")]
        static IEnumerable<Request> HelmBolt(GameState g, int caster, Out<int> result)
        {
            var angle = new Out<int>();
            yield return Request.Call(SpellTargets.PickDirection(g, 1, angle));
            ClearOfParty(g, angle.Value, out int row, out int col, out _, out _);
            yield return Request.Call(Missiles.Launch(g, LightningBolt, angle.Value, Missiles.CasterTrap, row, col, raise: 0x40, strikesAtOnce: true));
            MenzoHelm.Spent(g, HelmLightning);
        }

        // ------------------------------------------------------------------ figures

        /// <summary>
        /// All hostile figures within five cells per level to every side, seen or not, fall unless their type is proof.
        /// </summary>
        [PortedFrom("menzo-code2", "0x0001c000")]
        [OriginalBug("DF-E432", "the original rolled 4d20 and did not use the roll, so every hostile figure around fell",
                     "Thomas, 22.12.2026: at most as many figures as the roll says, as in Strahd's Possession", "0x0001c000")]
        static IEnumerable<Request> DeathAround(GameState g, int caster, Out<int> result)
        {
            const int proof = 0x80;
            int victims = Dice.Roll(g.Random, 4, 20, 0, 0);
            int cells = MageLevel(g, caster) * 10, firstCol = (g.PartyX >> 16) - cells / 2, firstRow = (g.PartyY >> 16) - cells / 2;
            SpellEffects.Sound(g, 0x12);
            for (int i = 0; i < g.Here.Monsters.Count && victims > 0; i++)
            {
                var m = g.Here.Monsters[i];
                int col = (m.Col >> 16) - firstCol, row = (m.Row >> 16) - firstRow;
                if (m.Absent || m.Dead || col < 0 || col >= cells || row < 0 || row >= cells) continue;
                var type = g.TypeNumbered(m.Type);
                if (!type.Hostile || CombatRules.Proof(g, type, proof)) continue;
                victims--;
                yield return Request.Call(CombatFlow.DamageMonster(g, i, m.Hp + 1, 0));
            }
        }

        /// <summary>
        /// The helm's gust: for ten frames it drives the figures in sight that are off the floor away from the party; the one of
        /// air it tears at too (6d6). The helm needs eight hours.
        /// </summary>
        [PortedFrom("menzo-code2", "0x0001c550, 0x0001c4bc")]
        static IEnumerable<Request> GustOfWind(GameState g, int caster, Out<int> result)
        {
            const int ofAir = 4, frames = 10;
            for (int frame = 0; frame < frames; frame++)
            {
                for (int i = 0; i < g.Here.Monsters.Count; i++)
                {
                    if (g.DrawList.ScaleOf(SpriteKind.Monster, i) == -1) continue;
                    var m = g.Here.Monsters[i];
                    if (frame == 0 && m.Type == ofAir) yield return Request.Call(CombatFlow.DamageMonster(g, i, Dice.Roll(g.Random, 6, 6, 0, 0), 0));
                    if (m.Raise == 0) continue;
                    PartyMotion.StepVector(g, 0x5000, FigureWalk.Bearing(g.PartyY, g.PartyX, m.Row, m.Col) % 360, out int colStep, out int rowStep);
                    if (!Monsters.FigureFits(g, m.Row + rowStep, m.Col + colStep, i)) continue;
                    m.Row += rowStep;
                    m.Col += colStep;
                    m.Cell = (m.Row >> 16) * g.Here.Data.Width + (m.Col >> 16);
                    g.FiguresChanged++;
                }
                yield return Request.Call(SpellEffects.Render(g));
            }
            MenzoHelm.Spent(g, HelmGust);
        }

        /// <summary>The caster says when a hostile figure is within six cells, seen or not.</summary>
        [PortedFrom("menzo-code2", "0x0001ca28")]
        [NotOriginal(NotOriginalKind.Addition, "a line in the message bar in the engine's words, with the caster's name; the original showed a page with the portrait, and spoke of the dead and the absent too. Session, 22.12.2026")]
        static IEnumerable<Request> SenseFoes(GameState g, int caster, Out<int> result)
        {
            const int cells = 6;
            foreach (var m in g.Here.Monsters)
            {
                int row = (m.Row >> 16) - (g.PartyY >> 16), col = (m.Col >> 16) - (g.PartyX >> 16);
                if (m.Absent || m.Dead || row < -cells || row >= cells || col < -cells || col >= cells || !g.TypeNumbered(m.Type).Hostile) continue;
                g.PostMessage(string.Format(g.Phrase("{0} feels that something evil is close."), g.Party[caster].Name));
                yield break;
            }
        }

        // ------------------------------------------------------------------ the caster

        // A skill: the caster alone, with a cure's sound and pictures; an effect of the second word, for a time or until it is used.
        [PortedFrom("menzo-code2", "0x0001b328, 0x0001aaa8")]
        static SpellCastForm Skill(int effect, int ticks = 0) => Own((g, caster, result) => UseSkill(g, caster, effect, ticks), free: true);

        static IEnumerable<Request> UseSkill(GameState g, int caster, int effect, int ticks)
        {
            int[] panels = SpellTargets.HidePanels(g);
            SpellEffects.Sound(g, 0x10);
            yield return Request.Call(SpellFx.PlayFx(g, caster, 3, false));
            var c = g.Party[caster];
            MemberEffects.Set(c, effect);
            if (ticks != 0) c.EffectTimer[effect] = g.Clock.GameClock + ticks;
            SpellTargets.RestorePanels(g, panels);
        }

        /// <summary>The weapons in both hands get a plus until midnight, one more at a time, up to three.</summary>
        [PortedFrom("menzo-code2", "0x0001c69c")]
        [OriginalBug("DF-E685", "only a weapon of exactly plus three was refused, so one with more of its own went on up to plus eight",
                     "Thomas, 23.12.2026: a weapon of plus three or more takes no other", "0x0001c69c")]
        static IEnumerable<Request> EnchantWeapons(GameState g, int caster, Out<int> result)
        {
            const int most = 3;
            SpellEffects.Sound(g, 0x52);
            int[] panels = SpellTargets.HidePanels(g);
            yield return Request.Call(SpellFx.PlayFx(g, caster, 5, false));
            SpellTargets.RestorePanels(g, panels);
            var c = g.Party[caster];
            result.Value = SpellCast.Failed;
            for (int slot = PartyInventory.SlotHand0; slot <= PartyInventory.SlotHand1; slot++)
            {
                var type = c.Items[slot] < 0 ? null : g.ItemTypes?[c.Items[slot]];
                if (type == null || type.Kind != 9 && type.Kind != 0xa && type.Kind != 0xb) continue;
                if (c.SlotBonus[slot] >= most || c.SlotBonus[slot] + type.Enchantment >= most) continue;
                c.SlotBonus[slot]++;
                result.Value = SpellCast.Cast;
            }
        }

        // ------------------------------------------------------------------ the level

        /// <summary>
        /// Looks round from the party, a degree to either side at a time, for a wall that hides something: the first one not yet
        /// found, by one chance in three, turns the party to it and stands open for three seconds.
        /// </summary>
        [PortedFrom("menzo-code2", "0x0001c7a0")]
        [OriginalBug("DF-E680", "in step mode the party was left facing the wall at a slant, and its quarter turns and steps went on from there",
                     "Thomas, 23.12.2026: it turns to the nearest quarter", "0x0001c7a0")]
        [NotOriginal(NotOriginalKind.Addition, "a look that leaves the map ends there; the original read on behind its cells")]
        static IEnumerable<Request> FindSecretDoor(GameState g, int caster, Out<int> result)
        {
            const int wall = 0x3f, shownTicks = 0x36;
            SpellEffects.Sound(g, 0x48);
            var lv = g.Here.Data;
            int found = -1, facing = 0;
            for (int off = 1; off < 0xb4 && found < 0; off++)
                for (int side = 0; side < 2 && found < 0; side++)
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

        /// <summary>The party's heights in the twelve frames of a jump.</summary>
        static readonly int[] JumpHeights = { 242, 272, 302, 332, 362, 362, 332, 302, 272, 242, 212, 0 };

        /// <summary>The party jumps: up and down again, and in the middle of it two and a third cells ahead, in step mode two, as far as walls let it; from the floor only, and only in the levels with two rows of walls.</summary>
        [PortedFrom("menzo-code2", "0x0001c3b8")]
        [OriginalBug("DF-E679", "in step mode each of the jump's seven steps was a whole cell, so it went up to seven cells, three times as far as in free movement",
                     "Thomas, 23.12.2026: two cells, about as far as in free movement, as in Stone Prophet (DF-E678)", "0x0001c3b8")]
        static IEnumerable<Request> Jump(GameState g, int caster, Out<int> result)
        {
            const int firstMove = 2, lastMove = 8, firstCell = 4, secondCell = 6;
            if (g.PartyHeight != MenzoHeight.Floor || g.Here.Data.Header.TwoRowsFlag != 0)
            {
                result.Value = SpellCast.Failed;
                yield break;
            }
            PartyMotion.StepVector(g, 0x5555, g.Facing, out int colStep, out int rowStep);
            var fits = new Out<int>();
            for (int k = 0; k < JumpHeights.Length; k++)
            {
                g.PartyHeight = Math.Clamp(JumpHeights[k], MenzoHeight.Floor, MenzoHeight.Highest);
                if (g.StepMovement ? k == firstCell || k == secondCell : k >= firstMove && k <= lastMove)
                    foreach (var (rows, cols) in new[] { (rowStep, colStep), (rowStep, 0), (0, colStep) })     // along a wall it slides
                    {
                        yield return Request.Call(PartyMotion.CanStandAt(g, g.PartyY + rows, g.PartyX + cols, PartyMotion.MoverProbe, fits));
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
