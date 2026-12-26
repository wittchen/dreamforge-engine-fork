// SPDX-License-Identifier: GPL-3.0-only
// Menzoberranzan's own side of the fight: its numbers, what its figures' attacks do beside the damage, what protects from
// them, its spells in hand, the deaths that move the story, and the blow of the figurine. The course of the fight is
// FigureCombat's, CombatFlow's and Missiles'.
using System;
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public static class MenzoCombat
    {
        /// <summary>The tables of saving throws, strength, constitution, hit dice and attack numbers are the same as in Strahd's Possession, compared number by number.</summary>
        [PortedFrom("menzo-code2", "0x00067274, 0x00066e2c, 0x00075674, 0x0006726b")]
        [NotOriginal(NotOriginalKind.Addition, "the wording of the lines is the engine's own")]
        [OriginalBug("DF-E378", "a trap's missile that hit figures, and one of a figure or of nobody, looked for its strength in the party's records behind the last member",
                     "session, confirmed by the owner, 22.12.2026: they count as the first level, a trap's twice against figures as the code sets it", "0x00019980, 0x00019d70")]
        [OriginalBug("DF-E437", "against figures every spell missile's damage was multiplied by the caster's mage level, whatever its row of the dice table says; against the party the row was asked",
                     "Thomas, 22.12.2026: the row counts on both sides, as in Strahd's Possession", "0x00019980")]
        [OriginalBugKept("DF-E447", "session, confirmed by Thomas, 23.12.2026: kept - hiding is to add 1d4 to the next blow, but the blow takes the effect away before it is asked for (EndsOnAttack)", "0x000207dc, 0x00020694")]
        public static readonly CombatTables Tables = new CombatTables
        {
            ConHpBonus = StrahdCombat.Tables.ConHpBonus, ClassHitDie = StrahdCombat.Tables.ClassHitDie,
            Thac0Points = StrahdCombat.Tables.Thac0Points, Thac0Levels = StrahdCombat.Tables.Thac0Levels,
            StrengthHit = StrahdCombat.Tables.StrengthHit, StrengthDamage = StrahdCombat.Tables.StrengthDamage,
            TargetByDirection = StrahdCombat.Tables.TargetByDirection,
            SaveDeath = StrahdCombat.Tables.SaveDeath, SaveSpell = StrahdCombat.Tables.SaveSpell,
            TempHitPointItem = VampiricTouch,
            Texts = new CombatTexts
            {
                LosesLevel = "{0} has lost a level.", GainsLevel = "{0} has reached a new level.",
                MemberMisses = "{0} strikes at {1} and misses.", FigureMisses = "{0} strikes and misses.",
            },
            PoisonFeels = "The poison burns in {0}.", DiseaseFeels = "The sickness weakens {0}.", EffectWearsOff = "{1} no longer works on {0}.",
            EffectNames = MenzoInventoryLayout.PlayText,
            CountedEffects = new[]
            {
                (0x11, SpellCounter.SeeIllusions), (0x29, SpellCounter.SeeIllusions), (0x14, SpellCounter.DetectMagic), (0x19, SpellCounter.DetectEnemies),
            },
            SpellItems = new[] { 0x7b, 0x7c, 0x7d, 0x7e, 0x7f, 0x80, 0x81, 0x82, 0x83, 0x84, 0x85, 0x86 },
            OwnDefeat = MenzoStory.Defeat,
            MissSound = 9,

            FigureHitBonus = 2, PlusAddsDamage = true, LargeTypes = new[] { 1, 3, 4, 6, 0xb, 0x13, 0x18 }, LeastDamage = 0, XpFactor = 3,
            EndsOnAttack = new[] { 0x35 }, LootEvent = 0xc, PoisonWards = new[] { WardsPoisonOfOne, 0x23, 0x2e }, SlowPoisonSlowsDisease = false,

            MissileDice = new[]
            {
                new MissileDie(1, 6, 0, true), new MissileDie(1, 6, 0, true), new MissileDie(2, 4, 0, false), new MissileDie(1, 4, 1, true),
                new MissileDie(4, 6, 0, false), default, new MissileDie(1, 4, 0, true), default,
                new MissileDie(1, 2, 0, false), default, default, default,
                default, new MissileDie(1, 4, 0, true), default, default,
                new MissileDie(1, 3, 0, false), default, default, default,
                default, new MissileDie(2, 8, 0, false), new MissileDie(8, 8, 0, false), new MissileDie(4, 4, 0, false),
                new MissileDie(2, 4, 0, false), new MissileDie(4, 4, 0, false), default,
            },
            MissileSounds = new[] { 27, 54, 43, 13, 29, 77, 56, 101, 27, 27, 54, 81, 13, 99, 100, 75, 78, 27, 27, 54, 102, 85, 76, 74, 92, 103, 83 },
            MissileImpactSounds = new[] { 0x1c, 0x37, -1, -1, 0x1e, -1, 0x39 },
            MissileImmunities = new[] { 0x21, 3, 9, 9, 0x21, 0, 1 },
            MissileImmunityInResistance = true, MissilesClearFigures = true, PiercingMissile = 1, MissileSinks = 0x40, MissilesNotSunk = new[] { 1, 5, 7, 0xd, 0x10, 0x16 }, ThrownMeetsImmunity = true,
            FlyingMissiles = new[] { 0, 1, 2, 3, 4, 5, 6, 0xd, 0x10, 0x15, 0x17, 0x18, 0x19 },
            ClockedMissiles = new[] { 5, 7, 8, 9, 0xa, 0xb, 0xc, 0xe, 0x12, 0x13, 0x14, 0x16 }, TimedMissile = Oil, TimedMissileLife = 0x48,
            MissilesPlaced = new[] { MenzoSpellCasts.Web }, HoldingMissile = MenzoSpellCasts.Web, MissileOnFigure = MenzoSpellCasts.MissileOnFigure,
            ReturningMissile = 0xd, ReturningMissileItem = 0x7d, FistsAddStrength = true,
            BackstabEffect = 0x34, ListeningEffect = 0x36, SparedEffect = HiddenFromSome, SparingTypes = new[] { Type19, Type1B, Type1C, 0x1d, 0x1e },
            CannotCast = CombatRules.StatusCannotAct | StatusPetrified,
            TrapMultiplier = 1, NobodyMultiplier = 3, TrapMultiplierOnFigures = 2, NobodyMultiplierOnFigures = 1,
            BurstingItem = 0x1b, BurstingDamage = 0x14, BurstingImmunity = 3, OilMissile = Oil,
            MissingDice = new[]         // DF-E745
            {
                (0x17, new MissileDie(1, 6, 0, false)),     // crossbow bolt: no bolt of the three games has dice; as the arrows, its class (0x39 here, 0x2b in P)
                (0x5c, new MissileDie(1, 4, 0, false)),     // stone: as 0xa4 in S and 0x47 in P
                (0x5d, new MissileDie(1, 4, 1, false)),     // magical stone: 1d4+1 as 0x48 in P (1d4 and its enchantment 1, which it lacks here) and in the AD&D rules; S has 2d4+2 (0xa5)
            },
        };

        const int Oil = 8;

        // The figure types the rules name.
        const int Type1B = 0x1b, Type1C = 0x1c, Type19 = 0x19, PoisonType = 0xa, HalvedType = 0x13;
        /// <summary>The first of the types that see no member hidden from them, and the last; <see cref="Type1B"/> between them does.</summary>
        const int FirstBlind = 0x1a, LastBlind = 0x1f;

        // The effects the rules name, by their number.
        const int FireResistance = 0x13, HalvesOneType = 0x1a, WardsPoisonOfOne = 0x1d, HelpsAtRandom = 0x21, HiddenFromSome = 0x32;
        static readonly int[] HardToHit = { 0x2d, 0x30 }, OwnGlow = { 0x1c, 0x27 }, AnyGlow = { 0x1c, 0x26, 0x27, 0x28 };

        // The items.
        const int VampiricTouch = 0x7f, ChillTouch = 0x7c, HoldWard = 0x86, FreeActionRing = 0x45, FireWardRing = 0x44, ShockWard = 0x1e;
        static readonly int[] SaveHelms = { 0xa3, 0xa4, 0xa5 };

        /// <summary>The game ticks a paralysis lasts: three times ten hours.</summary>
        const int ParalysisTicks = 0x7e90;
        [OriginalBug("DF-E435", "a petrified member still struck, read scrolls, used what it held and drank: the original asks for the status only in the portrait and the conversations",
                     "Thomas, 23.12.2026: it uses nothing until it is healed (ItemTables.StatusUsesNothing), as it casts nothing (CannotCast)", "0x00039d80, 0x00035e50")]
        internal const int StatusPetrified = 0x10;

        /// <summary>
        /// What helps member <paramref name="member"/> in a saving throw: one of three helms (2), an effect that helps by 0 or
        /// 1 as chance has it, and against death and its like another effect (2).
        /// </summary>
        [PortedFrom("menzo-code2", "0x0001f6e4, 0x0001f78c, 0x00038d8c")]
        [OriginalBug("DF-E370", "the helms and the two effects were added to the number to reach, so they made the saving throw harder",
                     "Thomas, 22.12.2026: they help, taken off it", "0x0001f6e4, 0x0001f78c")]
        public static int SaveBonus(GameState g, int member, bool spell)
        {
            var c = g.Party[member];
            int bonus = c.HasEffect(HelpsAtRandom) ? Monsters.Below(g, 2) : 0;
            if (!spell && c.HasEffect(WardsPoisonOfOne)) bonus += 2;
            if (Array.IndexOf(SaveHelms, c.Items[PartyInventory.SlotHead]) >= 0) bonus += 2;
            return bonus;
        }

        /// <summary>The saving throw against what a figure does beside its damage; the figurine's owner always makes it.</summary>
        [PortedFrom("menzo-code2", "0x0001f6e4")]
        static bool Saves(GameState g, int member) => CombatRules.SavingThrow(g, member) | MenzoStory.FigurineOwnerIn(g) == member;

        /// <summary>A figure's roll against member <paramref name="member"/>: 2 less under two of its effects, 2 less in a glow of its own, of what the party carries lit, or of some of the others'.</summary>
        [PortedFrom("menzo-code2", "0x0001f06c")]
        [OriginalBugKept("DF-E453", "session, confirmed by Thomas, 23.12.2026: kept - an empty place in the party seems to glow, its record is all ones, so with fewer than four members every figure hits a little less often", "0x0001f06c")]
        public static int FigureRollChange(GameState g, int member)
        {
            var c = g.Party[member];
            int change = Array.Exists(HardToHit, c.HasEffect) ? -2 : 0;
            return Glows(g, c) ? change - 2 : change;
        }

        /// <summary>A light on <paramref name="c"/> that makes it easier to miss: of its own, of what the party carries lit, or of some of the others'.</summary>
        [PortedFrom("menzo-code2", "0x0001f06c")]
        [PortedFrom("prophet-code2", "0x00020dc4")]
        internal static bool Glows(GameState g, Character c) =>
            Array.Exists(OwnGlow, c.HasEffect) || SwitchedItems.GroupOn(g, SwitchGroup.Protection) || Array.Exists(g.Party, p => p != null && Array.Exists(AnyGlow, p.HasEffect));

        /// <summary>Some of the drow cannot make out a member under one effect.</summary>
        [PortedFrom("menzo-code2", "0x0001f7fc")]
        public static bool HiddenFrom(GameState g, int member, int type) =>
            type >= FirstBlind && type <= LastBlind && type != Type1B && g.Party[member].HasEffect(HiddenFromSome);

        static bool InHand(Character c, int item) => c.Items[PartyInventory.SlotHand0] == item || c.Items[PartyInventory.SlotHand0 + 1] == item;

        /// <summary>
        /// What the blow of a figure of type <paramref name="type"/> does to member <paramref name="member"/> beside its
        /// damage, each against a saving throw of its own: it paralyses for a time, poisons, turns to stone, eats the metal on
        /// the body. Returns the damage, half of one type's under one effect.
        /// </summary>
        [PortedFrom("menzo-code2", "0x0001f8b4, 0x000396f4")]
        public static int FigureHits(GameState g, int type, int member, int flags, int damage)
        {
            var c = g.Party[member];
            if ((flags & NpcAttack.Paralyses) != 0 && !InHand(c, HoldWard) && !GameClock.WearsRing(c, FreeActionRing) && !Saves(g, member))
            {
                c.Status |= CombatRules.StatusParalysed;
                c.ParalysedUntil = g.Clock.GameClock + ParalysisTicks;
                SpellPanels.CloseFor(g, member);
            }
            if ((flags & NpcAttack.Poisons) != 0 && !Saves(g, member)
                && !c.HasEffect(0x23) && !c.HasEffect(0x2e) && !(c.HasEffect(WardsPoisonOfOne) && type == PoisonType)) c.Status |= CombatRules.StatusPoisoned;
            if ((flags & NpcAttack.Petrifies) != 0 && !Saves(g, member)) c.Status |= StatusPetrified;
            if ((flags & NpcAttack.Corrodes) != 0 && !Saves(g, member)) c.Items[SlotBody] = Corroded(c.Items[SlotBody]);
            return type == HalvedType && c.HasEffect(HalvesOneType) ? damage / 2 : damage;
        }

        const int SlotBody = 16;

        static int Corroded(int item) => item switch
        {
            0xc4 or 0xc6 or 0x15d => 0xda,
            0xce or 0xd0 => 0xdc,
            _ => item,
        };

        /// <summary>A ring or an effect wards off fire, an item in hand the lightning.</summary>
        [PortedFrom("menzo-code2", "0x00019d70")]
        public static bool MissileWarded(GameState g, int member, int missileType)
        {
            var c = g.Party[member];
            return missileType == 0 ? GameClock.WearsRing(c, FireWardRing) || c.HasEffect(FireResistance) : missileType == 1 && InHand(c, ShockWard);
        }

        /// <summary>The spells in hand roll as in Strahd's Possession; Chill Touch, which that game lacks, 1d8 and the mage's level, and the one that leaves a few hit points one more of them.</summary>
        [PortedFrom("menzo-code2", "0x000207dc")]
        public static int SpellItemDamage(GameState g, int member, int item, PlacedObject figure, out int sound)
        {
            if (item == ChillTouch)
            {
                sound = -1;
                return Dice.Roll(g.Random, 1, 8, 0, CombatRules.ClassLevel(g, ItemRules.ClassMage, member));
            }
            int before = figure.Hp;
            int damage = StrahdCombat.SpellItemDamage(g, member, item, figure, out sound);
            if (figure.Hp < before) figure.Hp = (short)Math.Min(before, figure.Hp + 1);
            return damage;
        }

        /// <summary>
        /// A member has died: its paralysis and its turn with the active hand end. The figurine's owner does not lie there
        /// dead but leaves for good, with four of its items; the rest falls, and two quest flags say so.
        /// </summary>
        [PortedFrom("menzo-code2", "0x0001f4a4, 0x00028bc4")]
        public static void MemberDied(GameState g, int member)
        {
            g.Party[member].ParalysedUntil = 0;
            if (MenzoStory.FigurineOwnerIn(g) == member)
            {
                MenzoStory.LeavesForGood(g, member, 0x15, 0x16, MenzoStory.Figurine, MenzoStory.FigurineAwake);
                g.ClearQuestFlag(OwnerWithParty);
                g.SetQuestFlag(OwnerGone);
            }
            if (g.ActiveHand / 2 == member) HandUse.SelectNextHand(g);
        }

        /// <summary>The figurine's owner still takes its leave.</summary>
        [PortedFrom("menzo-code2", "0x0001f4a4")]
        public static IEnumerable<Request> MemberDies(GameState g, int member)
        {
            if (MenzoStory.FigurineOwnerIn(g) == member) yield return Request.Call(MenzoConversations.LastWords(g, member));
        }

        const int OwnerWithParty = 1, OwnerGone = 0xb;

        /// <summary>The death of a figure of type 1 sets a flag while another is set.</summary>
        [PortedFrom("menzo-code2", "0x00020534")]
        public static void FigureDied(GameState g, int type)
        {
            if (type == 1 && g.TestQuestFlag(0x58) != 0) g.SetQuestFlag(0x1b);
        }

        /// <summary>
        /// What follows when a dead figure has fallen: types 0x0b, 0x1b and 0x1c have rules of their
        /// own (a line; four new figures on free cells and a flag; what follows with that flag set).
        /// </summary>
        [PortedFrom("menzo-code2", "0x00030120")]
        [NotOriginal(NotOriginalKind.Addition, "after 1000 cells that are not free a figure is left out; the original goes on trying for ever")]
        public static IEnumerable<Request> FigureFell(GameState g, ITriggerHooks figures, int type)
        {
            if (type == Type0B) yield return Request.Call(MenzoEvents.LineAfterType0B(g));
            else if (type == Type1B && g.TestQuestFlag(Type1CFell) != 0) yield return Request.Call(MenzoStory.Ending(g));
            else if (type == Type1C)
            {
                SoundQueue.Queue(g, g.UiSoundBase + 0x2a, SoundQueue.FullVolume, 0, 1);
                g.PendingStoryEvent = Type1CEvent;
                for (int i = 0; i < 4; i++)
                {
                    int col, row, tries = 0;
                    do
                    {
                        col = Monsters.Below(g, 15) + 11;
                        row = Monsters.Below(g, 6) + 1;
                    } while (!Free(g, col, row) && ++tries < 1000);
                    if (tries < 1000) yield return Request.Call(figures.CreateFigure(i == 0 ? Type1B : Type19, col, row));
                }
                g.SetQuestFlag(Type1CFell);
            }
        }

        /// <summary>A figure type; a quest flag; a story event.</summary>
        const int Type0B = 0xb, Type1CFell = 0x57, Type1CEvent = 0x18;

        static bool Free(GameState g, int col, int row) =>
            FloorItems.MissileFits(g, row << 16 | PartyMotion.CellCentre, col << 16 | PartyMotion.CellCentre);

        // ------------------------------------------------------------------ the figurine

        const int FigurineSteps = 4, FigurineBlow = 2, FigurinePicture = 9, FigurineRest = 0x6c, BlowShown = 0x12;

        /// <summary>Hand <paramref name="hand"/> of its owner sends the figurine's beast: the hand is busy until it is back (<see cref="FigurineStep"/>).</summary>
        [PortedFrom("menzo-code2", "0x0003b72c")]
        public static void SendFigurine(GameState g, MenzoHooks hooks, int member, int hand)
        {
            hooks.FigurineStep = 1;
            g.Party[member].HandCooldown[hand] = int.MaxValue;
        }

        /// <summary>
        /// After the scene of each frame while the beast is out: the next picture of its paw over the view, the first at the
        /// view's top, the others at its bottom, all at its right edge. With the second it strikes the figure its owner's hand would, without a roll, for 2d4;
        /// after the fourth the hand rests a while.
        /// </summary>
        [PortedFrom("menzo-code2", "0x00031d14, 0x000206e0")]
        public static void FigurineStep(GameState g, MenzoHooks hooks)
        {
            int step = hooks.FigurineStep;
            if (step == 0) return;
            int owner = MenzoStory.FigurineOwnerIn(g);
            var picture = g.Art?.Sprite(ViewPicture.HudGroup, g.Art.HudBase + FigurinePicture + step, 0);
            if (picture is { } p)
                ViewPicture.ShowHud(g, FigurinePicture + step, ViewPicture.Row + (step == 1 ? 0 : ViewPicture.Size - p.Height), ViewPicture.Col + ViewPicture.Size - p.Width);
            hooks.FigurineStep = step == FigurineSteps ? 0 : step + 1;
            if (owner < 0) return;
            var c = g.Party[owner];
            int hand = c.Items[PartyInventory.SlotHand0] == MenzoStory.FigurineAwake ? 0 : 1;
            if (step == FigurineBlow)
            {
                int target = FigureCombat.PickTarget(g, owner);
                CombatRules.BreakInvisibility(g, owner);
                if (target < 0) SoundQueue.Queue(g, g.WorldSoundBase + Tables.MissSound, SoundQueue.FullVolume, 1, 1);
                else
                {
                    int damage = Dice.Roll(g.Random, 2, 4, 0, 0);
                    SoundQueue.Queue(g, g.UiSoundBase + 0x21, SoundQueue.FullVolume, 0, 0);
                    FigureCombat.Hurt(g, target, damage);
                    c.HandReady[hand] = g.Clock.GameClock + BlowShown;
                    c.LastDamage[hand] = damage;
                }
            }
            if (step == FigurineSteps) c.HandCooldown[hand] = g.Clock.GameClock + FigurineRest;
        }
    }
}
