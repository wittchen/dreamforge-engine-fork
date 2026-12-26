// SPDX-License-Identifier: GPL-3.0-only
// The tables and texts the combat rules read that stand in the original program, not in a data file (revenloft-re
// src/game/combat/cmbtable.c, g_combat_tables; src/game/combat/combat_data.c): the hit point bonus of constitution,
// the hit die and THAC0 steps of each class, the strength adjustments, the member a figure's blow aims at by its facing,
// the saving throws, the item numbers the rules name, and the message lines. The game fills them (docs/architecture.md,
// "Games"); the empty tables here let the rules run without a game.
using System;
using System.Collections.Generic;
using DreamForge.Formats;

namespace DreamForge.Simulation
{
    public sealed class CombatTables
    {
        /// <summary>Hit points per level from constitution 1-19 (con_hp_bonus): row 0 the warrior classes (class / 3 = 0), row 1 the others.</summary>
        public int[,] ConHpBonus = new int[2, 19];
        /// <summary>The hit die of each class (class_hit_die), by class code.</summary>
        public int[] ClassHitDie = Array.Empty<int>();
        /// <summary>THAC0 falls by <see cref="Thac0Points"/> every <see cref="Thac0Levels"/> levels, by class code (cmbt->thac0).</summary>
        public int[] Thac0Points = Array.Empty<int>(), Thac0Levels = Array.Empty<int>();
        /// <summary>The to-hit and the damage adjustment of strength 1-25 (str_hit_adj, str_dmg_adj), index strength - 1.</summary>
        public int[] StrengthHit = new int[25], StrengthDamage = new int[25];
        /// <summary>The member a figure's blow aims at, by (party facing / 45 + figure facing) &amp; 7; 4 and 6 pick member 1 or 2, 5 and 7 member 0 or 1 at random.</summary>
        public int[] TargetByDirection = new int[8];
        /// <summary>The saving throws against death (paralysis, poison, drain) and against spells, by class code and level (save_death, save_spell).</summary>
        public int[,] SaveDeath = new int[0, 23], SaveSpell = new int[0, 23];
        /// <summary>The item whose hit gives the member its damage as temporary hit points (a life drain spell in hand); -1 none.</summary>
        public int TempHitPointItem = -1;
        /// <summary>The hit points a blow never brings a spared member (<see cref="IStoryHooks.SparedSpecialAttacks"/>) to, or below.</summary>
        public int SparedMinHp;
        /// <summary>The message lines.</summary>
        public CombatTexts Texts = new CombatTexts();

        // What differs in a game whose figures walk freely (M); the defaults are S's.

        /// <summary>What a figure's attack roll need not reach of its number.</summary>
        public int FigureHitBonus;
        /// <summary>The enchantment of a weapon counts as damage too.</summary>
        public bool PlusAddsDamage;
        /// <summary>The same where the original left it out (S): the weapons whose dice hold their enchantment, or that part of it, already (<see cref="CombatRules.PlusDamage"/>); null: none is added.</summary>
        public (int Item, int Part)[] PlusInDice;
        /// <summary>The figure types a weapon's second dice, for the large ones, are rolled against.</summary>
        public int[] LargeTypes = Array.Empty<int>();
        /// <summary>The least a weapon that hits does, also to a figure immune to it.</summary>
        public int LeastDamage = 1;
        /// <summary>A figure's death is worth its type's experience this many times.</summary>
        public int XpFactor = 1;
        /// <summary>The effects that end as their bearer attacks, beside everybody's Invisibility.</summary>
        public int[] EndsOnAttack = { CombatRules.InvisibleToUndeadTimer };
        /// <summary>The status bits of a member whose Invisibility no attack ends.</summary>
        public int KeepsInvisible;
        /// <summary>The sounds of a member's Invisibility that an attack ends, and of the attacker's Invisibility to Undead, from the combat's sound base (GameState.CombatSoundBase); -1 none.</summary>
        public int InvisibleEndSound = -1, UndeadInvisibleEndSound = -1;
        /// <summary>The attack flags of a figure that reaches the party from afar, and those of a touch, which reaches one cell whatever its record says.</summary>
        public int FarFlags = NpcAttack.Ranged, TouchFlags;
        /// <summary>Undead figures up to these hit dice do not see who is Invisible to Undead.</summary>
        public int UndeadSightDice = 4;
        /// <summary>The figure types no blow hits, unless something holds them.</summary>
        public int[] NeverHitTypes = Array.Empty<int>();
        /// <summary>The flag of a figure nobody sees, which is 4 harder to hit; 0: none.</summary>
        public int UnseenBit;
        /// <summary>What a member's status bits change in its attack roll.</summary>
        public (int Status, int Change)[] StatusRollChange = Array.Empty<(int, int)>();
        /// <summary>The bits of a type proof against blunt and against edged weapons.</summary>
        public int BluntBits = MonsterType.ImmuneBlunt, EdgedBits = MonsterType.ImmuneEdged;
        /// <summary>The types, by the sound of their growl, that an enchantment below +2 does not hurt, whatever their bits say.</summary>
        public int[] HardToHurtGrowls = Array.Empty<int>();
        /// <summary>Strength counts for bare hands too.</summary>
        public bool FistsAddStrength;
        /// <summary>The sound of a member's blow that lands, from the world sound base (GameState.WorldSoundBase); -1 none.</summary>
        public int HitSound = -1;
        /// <summary>The status bits a member keeps in death.</summary>
        public int DeathKeeps = 0xE3FF;
        /// <summary>The fixed hit points of the high levels have the bonus of constitution on top.</summary>
        public bool FixedGainWithCon = true;
        /// <summary>The bonus of constitution is added to what a level brings after that is shared among the classes.</summary>
        public bool ConUndivided;
        /// <summary>The members who neither get experience nor share it; null: everybody who can act does.</summary>
        public Func<Character, bool> LearnsNothing;
        /// <summary>A class at this level gets no more experience.</summary>
        public int LastLevel = int.MaxValue;
        /// <summary>The abilities of each class, by class code, that add a tenth to its experience when all of them are 16 or more; empty: none.</summary>
        public int[][] PrimeAbilities = Array.Empty<int[]>();
        /// <summary>The flag of a figure whose fall gives no experience; 0: none.</summary>
        public int NoExperienceBit;
        /// <summary>The flag of a figure of a hostile type that is no enemy any more: nobody strikes it, and harm does not wake it; 0: none.</summary>
        public int PeacefulBit;
        /// <summary>Figures make no sound when they are hurt, and die unheard when they are out of sight or have no sound for it.</summary>
        public bool FiguresDieInSight;
        /// <summary>What else follows when a figure was hurt: the state, its number in the level, and whether it died of it. Null: nothing.</summary>
        public Action<GameState, int, bool> FigureHurt;
        /// <summary>What a game's thrown item does to a figure instead of its dice: the state, the item, the figure's number; returns the damage, -1: its dice. Null: always those.</summary>
        public Func<GameState, PlacedObject, int, int> ItemOnFigure;
        /// <summary>What the thrower adds to the damage of a thrown item. Null: nothing.</summary>
        public Func<GameState, PlacedObject, int> ThrowersBonus;
        /// <summary>The story event of a figure that leaves something behind as it dies; 0 none.</summary>
        public int LootEvent;
        /// <summary>The effects that keep poison from hurting.</summary>
        public int[] PoisonWards = Array.Empty<int>();
        /// <summary>Slow Poison slows a disease as well (S).</summary>
        public bool SlowPoisonSlowsDisease = true;

        // The combat sequences' tables (the defeat's pictures and music, the poison and disease lines, the effects' ends).

        /// <summary>The status bits of a member out of action (CombatRules.PartyAllDown).</summary>
        public int DownStatus = CombatRules.StatusDown;
        /// <summary>A people whose members never stand for the party alone: with only them left it is defeated (P); -1 none.</summary>
        public int CompanionPeople = -1;
        /// <summary>The game's own defeat instead of the one from the tables below (<see cref="CombatFlow.Defeat"/>); null: that one.</summary>
        public Func<GameState, IEnumerable<Request>> OwnDefeat;
        /// <summary>The defeat's first picture, counted from the play screen's pictures (ScreenArt.HudBase); -1 none.</summary>
        public int DefeatPicture = -1;
        /// <summary>The defeat's steps: each the picture after <see cref="DefeatPicture"/> it shows (game_over_sequence's frame table).</summary>
        public int[] DefeatFrames = Array.Empty<int>();
        /// <summary>The step after which the next picture comes at once with the wipe; -1 none.</summary>
        public int DefeatWipeStep = -1;
        /// <summary>The music group the defeat plays at its first step; -1 none.</summary>
        public int DefeatMusic = -1;
        /// <summary>The sound of the wipe, from the interface sound base (GameState.UiSoundBase); -1 none.</summary>
        public int DefeatSound = -1;
        /// <summary>The sound of a miss, a member's or a figure's, from the world sound base (GameState.WorldSoundBase); -1 none.</summary>
        public int MissSound = -1;
        /// <summary>How that of a member's miss stands against other sounds of the same moment.</summary>
        public int MissSoundRank = 1;
        /// <summary>The same of the own sound of a spell in hand that hits.</summary>
        public int SpellSoundRank;
        /// <summary>The missile type a figure's shot launches (<see cref="MonsterStrike.Shoot"/>).</summary>
        public int ShotMissile;
        /// <summary>The line of a member hurt by poison and by disease: {0} the member's name (g_msg_poison, g_msg_disease).</summary>
        public string PoisonFeels = "{0}", DiseaseFeels = "{0}";
        /// <summary>The effects (by number) the party's counters count, one per member who has them.</summary>
        public (int Effect, SpellCounter Counter)[] CountedEffects =
        {
            (MemberEffects.EffectSeeIllusions, SpellCounter.SeeIllusions), (MemberEffects.EffectDetectUndead, SpellCounter.DetectUndead),
            (MemberEffects.EffectDetectMagic, SpellCounter.DetectMagic), (MemberEffects.EffectDetectEnemies, SpellCounter.DetectEnemies),
        };
        /// <summary>The effect with which the party sees invisible figures, but not through walls that are illusions; -1 none.</summary>
        public int SeesInvisibleEffect = -1;
        /// <summary>Whether a member keeps an effect that would end now, by the member and the effect; null: never.</summary>
        public Func<Character, int, bool> KeepsEffect;
        /// <summary>The line of an effect that ends: {0} the member's name, {1} the effect's name (g_effect_possessive_fmt, g_effect_wears_off).</summary>
        public string EffectWearsOff = "{0} {1}";
        /// <summary>The game string of effect 0's name; effect n's is this + n; -1 none.</summary>
        public int EffectNames = -1;
        /// <summary>The spells in hand by their item effect 0 to 8 (g_spell_item_ids): the item an effect's end takes out of the hand.</summary>
        public int[] SpellItems = Array.Empty<int>();

        // (end of the combat sequences' tables)

        // The figures' and missiles' tables (the missiles' dice, sounds and immunities).

        /// <summary>The dice of each missile type (g_missile_dice), by type.</summary>
        public MissileDie[] MissileDice = Array.Empty<MissileDie>();
        /// <summary>The launch sound of each missile type (missile_launch's sfx_by_type), from the combat sound base.</summary>
        public int[] MissileSounds = Array.Empty<int>();
        /// <summary>The impact sound of each missile type (missile_play_sound), from the combat sound base; -1 silent.</summary>
        public int[] MissileImpactSounds = Array.Empty<int>();
        /// <summary>The immunity bits that spare a figure from each missile type (missile_hit_monsters); 0 spares none.</summary>
        public int[] MissileImmunities = Array.Empty<int>();
        /// <summary>The missile type that stands where it was launched for a life of <see cref="TimedMissileLife"/> plus a random part below <see cref="TimedMissileSpread"/> frames, hitting only in frame 0; -1 none.</summary>
        public int TimedMissile = -1, TimedMissileLife, TimedMissileSpread;
        /// <summary>Missile types from this one on stand still and hit while their place is blocked; the types below fly.</summary>
        public int FirstStandingMissile = int.MaxValue;
        /// <summary>The multiplier of a missile's dice for a trap's or figure's missile (caster 4) and for nobody's (caster -1).</summary>
        public int TrapMultiplier = 1, NobodyMultiplier = 1;
        /// <summary>The same on a figure hit by it; 0: as above.</summary>
        public int TrapMultiplierOnFigures, NobodyMultiplierOnFigures;
        /// <summary>
        /// A missile of a figure or a trap starts clear of the figures around it rather than of the party, breaks nobody's
        /// Invisibility, and any that is done at its launch is gone at once.
        /// </summary>
        public bool MissilesClearFigures;
        /// <summary>The missile types that fly, where it is not those below <see cref="FirstStandingMissile"/>; null: those.</summary>
        public int[] FlyingMissiles;
        /// <summary>The missile types beside the timed one that stay where they are launched, also on top of the party or a figure.</summary>
        public int[] MissilesPlaced = Array.Empty<int>();
        /// <summary>The missile that holds the figure on whose exact place it lies; -1 none.</summary>
        public int HoldingMissile = -1;
        /// <summary>The missile that turns at the first thing it meets and is back at the second (M's flying hand), and the spell item that throws it; -1: none.</summary>
        public int ReturningMissile = -1, ReturningMissileItem = -1;
        /// <summary>The effect of a member who strikes from behind: 4 better to hit until a blow lands, and that one times (thief level - 1) / 4 + 1; -1: none.</summary>
        public int BackstabEffect = -1;
        /// <summary>That effect ends with every blow, also one that misses or finds nobody in reach (P).</summary>
        public bool BackstabEndsWithBlow;
        /// <summary>The effect of one who listens: wandering figures are heard eight times as often; -1: none. The figures some of which do not strike while a member has the other effect.</summary>
        public int ListeningEffect = -1, SparedEffect = -1;
        /// <summary>The status bits of a member who casts nothing (DF-E438); M's petrified and P's dazed have a bit of their own.</summary>
        public int CannotCast = CombatRules.StatusCannotAct;
        public int[] SparingTypes = Array.Empty<int>();
        /// <summary>
        /// What a game's missile does to a figure it meets beside its dice: the state, the missile's type, the figure, its type and
        /// the damage so far (0 when the type is proof against it or the missile has no dice); returns the damage. Null: nothing.
        /// </summary>
        public Func<GameState, int, PlacedObject, MonsterType, int, int> MissileOnFigure;
        /// <summary>The missile types whose life ends at a game tick (<see cref="PlacedObject.Count"/>), <see cref="TimedMissileLife"/> after the launch; null: none, the timed type counts frames.</summary>
        public int[] ClockedMissiles;
        /// <summary>How far below its shooter's height a missile flies, and the types that a member's fly at it.</summary>
        public int MissileSinks;
        public int[] MissilesNotSunk = Array.Empty<int>();
        /// <summary>The missile type that flies on through the figures it hits; -1 none.</summary>
        public int PiercingMissile = -1;
        /// <summary>The bits <see cref="MissileImmunities"/> stand for lie in the resistance word, from its second byte on.</summary>
        public bool MissileImmunityInResistance;
        /// <summary>A thrown item meets the figure's immunities as a weapon in hand does.</summary>
        public bool ThrownMeetsImmunity;
        /// <summary>The area the stalker wanders in its mode 3 (mon_wander_next_target): rows from <see cref="WanderRow"/>, <see cref="WanderRows"/> of them; columns likewise.</summary>
        public int WanderRow, WanderRows, WanderCol, WanderCols;
        /// <summary>The cell where the walker's way along its row ends (mon_move, mon_think).</summary>
        public int WalkerEndRow = -1, WalkerEndCol = -1;
        /// <summary>The thrown item that bursts on a figure: its dice and, unless the figure has <see cref="BurstingImmunity"/>, <see cref="BurstingDamage"/> more; -1 none.</summary>
        public int BurstingItem = -1, BurstingDamage, BurstingImmunity;
        /// <summary>The dice of the arrows that have none in the game's item file (<see cref="Missiles"/>, DF-E739); none set: they do no damage.</summary>
        public MissileDie ArrowDice;
        /// <summary>The dice of single missiles that have none in the game's item file (<see cref="Missiles"/>, DF-E745).</summary>
        public (int Item, MissileDie Dice)[] MissingDice = Array.Empty<(int, MissileDie)>();
        /// <summary>The thrown item that slays an undead figure; -1 none.</summary>
        public int UndeadBaneItem = -1;
        /// <summary>The thrown items that end their flight at the party without harm (missile_hit_party).</summary>
        public int[] HarmlessMissileItems = Array.Empty<int>();
        /// <summary>The missile type the fiery oil bursts into where it lands (thrown_item_step); -1 none.</summary>
        public int OilMissile = -1;

        // (end of the figures' and missiles' tables)
    }

    public sealed class CombatTexts
    {
        /// <summary>A member loses a level (g_fmt_loses_level), gains one (g_fmt_gains_level).</summary>
        public string LosesLevel = "{0}", GainsLevel = "{0}";
        /// <summary>A member's blow misses a figure (g_fmt_member_misses: {0} the member, {1} the figure type).</summary>
        public string MemberMisses = "{0} {1}";
        /// <summary>A figure's blow misses: {0} the figure type's name (g_fmt_monster_misses).</summary>
        public string FigureMisses = "{0}";
    }

    /// <summary>What a figure's attack comes to (combat_monster_strike, MSTRIKE_*).</summary>
    public enum MonsterStrike
    {
        /// <summary>Out of reach: nothing happens.</summary>
        None,
        /// <summary>The figure's gaze slays each member that fails a saving throw (<see cref="CombatRules.MonsterSlays"/>).</summary>
        Slay,
        /// <summary>The figure shoots a missile in the direction the blow gives.</summary>
        Shoot,
        /// <summary>No member can be attacked: the miss sound.</summary>
        Nobody,
        /// <summary>The attack roll failed: the message and the miss sound.</summary>
        Missed,
        /// <summary>A hit: the drain, <see cref="CombatRules.MonsterAfflicts"/>, the damage.</summary>
        Hit,
        /// <summary>Missed: the target's Stoneskin took the blow (one blow less on its counter, its end with the last, DF-E22), then as <see cref="Missed"/>.</summary>
        Stoneskin,
    }

    /// <summary>The attack roll of a figure (combat_monster_hit_roll, MHIT_*).</summary>
    public enum MonsterHit { Miss, Hit, Stoneskin }

    /// <summary>What damage did to a figure (combat_monster_take_damage, MDMG_*).</summary>
    public enum MonsterDamage
    {
        /// <summary>Hit points left: the pain sound.</summary>
        Hurt,
        /// <summary>Dead: the death sound, <see cref="CombatRules.RemoveMonster"/>, the experience.</summary>
        Dead,
        /// <summary>It rises again: the view redrawn, encounter 1.</summary>
        Revived,
        /// <summary>Dead, and the game's scripts and music for it follow, then as <see cref="Dead"/>.</summary>
        DeadWithScripts,
    }

    /// <summary>A figure's blow on the party (struct monster_blow).</summary>
    public sealed class MonsterBlow
    {
        /// <summary>The member attacked (not set for <see cref="MonsterStrike.Nobody"/>).</summary>
        public int Target = -1;
        /// <summary><see cref="MonsterStrike.Shoot"/>: the missile's direction in degrees.</summary>
        public int Angle;
        /// <summary>The target takes no special attacks and is never brought to <see cref="CombatTables.SparedMinHp"/> hit points or below.</summary>
        public bool Spared;
        /// <summary><see cref="MonsterStrike.Hit"/>: the damage roll.</summary>
        public int Damage;
        /// <summary>The target's ward strikes back.</summary>
        public bool Retaliate;
        /// <summary>The target loses a level (<see cref="Advancement.DrainLevel"/>).</summary>
        public bool Drain;
        /// <summary>The damage is applied.</summary>
        public bool Wound;
    }

    /// <summary>A member's blow on a figure (struct member_blow).</summary>
    public sealed class MemberBlow
    {
        /// <summary>The figure attacked, -1 none in reach.</summary>
        public int Monster = -1;
        /// <summary>The attack roll's result: hit or not.</summary>
        public bool Hit;
        /// <summary>The d20 the attack roll showed, before its roll bonus; 0 when no roll was made (a glowing figure is always hit).</summary>
        public int Roll;
        /// <summary>A hit: the damage dealt.</summary>
        public int Damage;
        /// <summary>A hit: the spell item's sound (from the combat sound base), -1 none.</summary>
        public int Sound = -1;
    }
}
