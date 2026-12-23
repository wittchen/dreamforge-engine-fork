// SPDX-License-Identifier: GPL-3.0-only
// The spells' tables and texts a game brings (revenloft-re src/game/ui/menu_data.c, spellpanel_data.c, inventory_data.c,
// src/game/spells/cast_data.c): the slots per class level, the ability tables, the spells per level, the names' base in T,
// the scribing items and the spell panel's layout. The game fills them (WorldRules.Spells); the bare state has empty ones.
using System;
using System.Collections.Generic;
using DreamForge.Core;

namespace DreamForge.Simulation
{
    public sealed class SpellTables
    {
        /// <summary>Spell levels of a slot row (the original's one array of eight counts, B1082).</summary>
        public const int Levels = 8;

        /// <summary>Slots per spell level for each class level, a row of <see cref="Levels"/> per level from 1 (g_mage_slots, g_cleric_slots, g_paladin_slots).</summary>
        public byte[] MageSlots = Array.Empty<byte>(), ClericSlots = Array.Empty<byte>(), PaladinSlots = Array.Empty<byte>();
        /// <summary>The first spell level a mage's intelligence no longer reaches, 0 for none (g_mage_max_level_by_int), by intelligence.</summary>
        public byte[] MageMaxLevelByInt = Array.Empty<byte>();
        /// <summary>How many spells of one level a mage's intelligence lets the book hold (g_mage_max_spells_by_int), by intelligence.</summary>
        public byte[] MageMaxSpellsByInt = Array.Empty<byte>();
        /// <summary>A priest's bonus slots per spell level by wisdom, a row of <see cref="Levels"/> per wisdom (g_priest_bonus_by_wis).</summary>
        public byte[] PriestBonusByWis = Array.Empty<byte>();
        /// <summary>The spells of each spell level in the priest and in the mage book (g_priest_spells_per_level, g_mage_spells_per_level).</summary>
        public int[] PriestSpellsPerLevel = new int[Levels], MageSpellsPerLevel = new int[Levels];

        /// <summary>The string (T) of mage spell 0; spell n's name is this + n, a priest's (from <see cref="PriestBase"/>) too (STR_SPELL_NAMES_MAGE).</summary>
        public int NameBase = -1;
        /// <summary>The first priest spell's number (PRIEST_SPELL_BASE); a cell's spell is level * spells per level + index, plus this for a priest.</summary>
        public int PriestBase;

        /// <summary>The mage scrolls, one per mage spell of the levels the scroll ranges cover (ITEM_SCROLL_MAGE_FIRST, _LAST); the book they go into is the inventory layout's (InventoryLayout.SpellBookItem).</summary>
        public int MageScrollFirst = -1, MageScrollLast = -1;
        /// <summary>Per spell level the last and the first mage scroll item (member_scribe_check's scroll_range).</summary>
        public int[][] ScrollRanges = Array.Empty<int[]>();
        /// <summary>A scroll that holds the same spell as the one before it, so that it and the later ones of its level stand one spell lower (M); -1: none.</summary>
        public int RepeatedScroll = -1;
        /// <summary>The quest flag every reading of a scroll on the book sets; the ticks the scribe message stays in the description bar.</summary>
        public int ScribeQuestFlag = -1, ScribeMessageTicks;
        /// <summary>The scribe messages: not understood, the suffix after the spell's name, already known.</summary>
        public string NotUnderstood = "", Scribed = "", AlreadyKnown = "";

        /// <summary>The spell panel's messages: "%s CASTS " (the member's name, then the spell's), the failed and the aborted cast.</summary>
        public string Casts = "{0}", Fails = "", Aborted = "";
        /// <summary>The cures' messages about raising the dead (a {0} is the member's name).</summary>
        public string Resurrected = "{0}", NotResurrectable = "{0}", NoResurrectElf = "", StillAlive = "{0}";

        /// <summary>
        /// The spell numbers the cures know (spell_apply_cure's cases; -1 is the healing potion's and the ointment's cure, so
        /// none of these may be -1): raise dead, the three cures of wounds, heal, neutralize poison, cure disease, remove
        /// paralysis, lay on hands. <see cref="NoSpell"/>: the game has no such spell.
        /// </summary>
        public int RaiseDead = NoSpell, CureLight = NoSpell, CureSerious = NoSpell, CureCritical = NoSpell, Heal = NoSpell,
                   NeutralizePoison = NoSpell, CureDisease = NoSpell, RemoveParalysis = NoSpell, LayOnHands = NoSpell;
        /// <summary>The most points the cure of serious wounds gives (its dice reach one more than S lets through, B044).</summary>
        public int CureSeriousMost = 0x10;
        /// <summary>A spell number no spell has.</summary>
        public const int NoSpell = int.MinValue;

        /// <summary>The people armour never keeps from a mage's spells (M); -1: none.</summary>
        public int ArmourFreeRace = -1;
        /// <summary>The spell panels' layout; null: the game has none (no panel opens).</summary>
        public SpellPanelLayout Panel;

        // ==== Stage "spells and rest", area 2: casting (fields begin) ====
        /// <summary>
        /// strike.c's numbers: the missile type of Flame Strike's explosion record; the ray kind that strikes one figure type
        /// only, that type (which Death Spell spares too), the hit points at or below which the ray takes it, and how many;
        /// -1 and 0: none.
        /// </summary>
        public int ExplosionMissile = -1, SingleTargetRay = -1, SingleTargetType = -1, SingleTargetMaxHp, SingleTargetLoss;
        /// <summary>The priest's Slow Poison and the effect number its cast on a member passes (spell_member_targetable, B045); <see cref="NoSpell"/>: none.</summary>
        public int SlowPoison = NoSpell, SlowPoisonEffect = NoSpell;

        /// <summary>
        /// What each spell number does when it is cast (spell_cast's switch): the form of its branch and the branch's
        /// numbers. A number without an entry (or with <see cref="SpellForm.None"/>) casts and does nothing, as the
        /// original's switch without a matching case.
        /// </summary>
        public System.Collections.Generic.Dictionary<int, SpellCastForm> Branches = new System.Collections.Generic.Dictionary<int, SpellCastForm>();

        /// <summary>The target choice's messages: where to cast, no creature in sight, which creature, which member (cast_data.c).</summary>
        public string CastWhere = "", NoCreatures = "", PickCreature = "", PickMember = "";

        /// <summary>The spell effect animations over the portraits (g_spell_fx_anims); their pictures count from the play screen's (ScreenArt.HudBase).</summary>
        public SpellFxAnim[] FxAnims = Array.Empty<SpellFxAnim>();
        /// <summary>The animation drawn twice, the second copy this many columns to the right (over the second hand button); -1: none.</summary>
        public int FxDrawnTwice = -1, FxSecondColumn;
        /// <summary>The animations' rows count from the top of the member's part of the strip, not from the screen's.</summary>
        public bool FxFromMember;
        /// <summary>What a conjured item drives out of a hand keeps its identified mark and its plus in the pack.</summary>
        public bool DrivenOutKeepsMarks;

        /// <summary>Turn Undead's table by 12 - hit dice + level: a negative entry destroys (-2 lets 2d4 more of the same hit dice be affected), else the roll it needs (g_turn_undead_table).</summary>
        public sbyte[] TurnUndeadTable = Array.Empty<sbyte>();

        /// <summary>The missile kinds whose ray fan plays the world sound <see cref="RayWorldSound"/> instead of the spell's own (spell_ray_fan).</summary>
        public int[] RayWorldSoundKinds = Array.Empty<int>();
        public int RayWorldSound = -1;

        /// <summary>The line a member says when Knock meets a lock whose key cannot be picked (hud_party_say); -1: none.</summary>
        public int KnockRemark = -1;
        /// <summary>The member who says it (party_random_able_member, the game's): -1 for nobody.</summary>
        public Func<GameState, int> RemarkingMember = _ => -1;

        /// <summary>The spell items (ITEM_SPELL_FIRST .. ITEM_SPELL_LAST: no conjured item replaces them), the one that takes both hands and the one that goes only on ammunition (spell_conjure_hand_item); -1: none.</summary>
        public int SpellItemFirst = -1, SpellItemLast = -2, BothHandsSpellItem = -1, AmmunitionSpellItem = -1;

        /// <summary>The picture over a detected figure (Detect Undead, Detect Enemies), counted from the play screen's pictures; -1: none.</summary>
        public int DetectLabelPicture = -1;
        /// <summary>The figure types below this number get the label (MON_TYPE_HOSTILE_BELOW); 0: the hostile ones that live.</summary>
        public int DetectLabelTypesBelow;
        /// <summary>The label's group of pictures, where it is an entry of its own there (M); -1: S's, among the play screen's pictures.</summary>
        public int DetectLabelGroup = -1;
        /// <summary>The label's column from the figure's, and its row at a distance where it is not S's (<see cref="DrawList.LabelRow"/>).</summary>
        public int DetectLabelColumn = DrawList.LabelColumnOffset;
        public Func<GameState, int, int> DetectLabelRow;
        /// <summary>M's rays (<see cref="SpellStrikes.RaysOnce"/>): one every five degrees, and a figure in them is struck once.</summary>
        public bool RaysStrikeOnce;
        /// <summary>The effects (by number) of the spells that darken the view.</summary>
        public int[] DarkeningEffects = Array.Empty<int>();
        /// <summary>What a game adds when a spell gives a member an effect: the state, the effect's number, the member, the caster.</summary>
        public Action<GameState, int, int, int> EffectGiven;
        /// <summary>The priests of the game turn the undead, by the ninth cell of their first level.</summary>
        public bool TurnsUndead = true;
        /// <summary>Bits of a type (MonsterType.Immunity) that keep it and the undead behind it in the list from being turned (P); 0: none.</summary>
        public int TurnsNone;
        /// <summary>May the member (the third number) take the spell or effect (the second)? Null, also as the answer: <see cref="SpellRules.MemberTargetable"/>'s own rule.</summary>
        public Func<GameState, int, int, bool?> Targetable;
        /// <summary>A game's own cure: the state, the spell, the target, the caster; the cast's result, null for <see cref="SpellCures.ApplyCure"/>'s own rule.</summary>
        public Func<GameState, int, int, int, int?> Cures;
        /// <summary>Whether a figure is one to pick or to slay, where its own marks count beside its type (P); null: its type alone.</summary>
        public Func<GameState, PlacedObject, bool> HostileFigure;
        /// <summary>A map word whose wall lets the rays through (P: a secret door that was found); null: none.</summary>
        public Func<int, bool> RaysPass;
        /// <summary>What the rays do to a figure they strike before its harm: the state, the figure's index, the rays' missile kind.</summary>
        public Action<GameState, int, int> RayStrikes;
        /// <summary>What Death Spell does to a figure before its harm: the state, the figure's index.</summary>
        public Action<GameState, int> DeathStrikes;
        /// <summary>The rays' sound before their last frame, by the one before the first; -1 none. Null: none.</summary>
        public Func<int, int> RayEndSound;
        /// <summary>The missile type of which every point of a ray has a picture of its own, as one that lies for a time does; -1: none.</summary>
        public int FlickeringRay = -1;
        /// <summary>The frames Flame Strike stands, the one its second sound comes with (0: the first), and how far below the floor its pillar begins.</summary>
        public int FlameStrikeFrames = 4, FlameStrikeSoundFrame = 1, FlameStrikeSinks;
        /// <summary>What the rays set alight where they lie: the state, their kind, their points. What burns then stays behind them.</summary>
        public Action<GameState, int, List<PlacedObject>> RaysLight;
        /// <summary>The doors and locks (column, row) Knock leaves alone; null: none.</summary>
        public Func<GameState, int, int, bool> KnockExempt;
        /// <summary>Dispel Magic takes the plus a spell gave to what a member carries (P).</summary>
        public bool DispelsBonus;
        /// <summary>What a cast adds to its message, once (P: no room to rise); null: nothing.</summary>
        public Func<GameState, string> CastAdds;
        /// <summary>The message of a cast that only says it was tried ({0} the member's name; the spell's follows).</summary>
        public string Attempts = "{0}";
        /// <summary>The game's own window of a member's spells (P), run instead of the panel over the portrait; null: the panel.</summary>
        public Func<GameState, int, IEnumerable<Request>> Window;
        /// <summary>The label over a figure shows with Detect Enemies only (P has another mark for the undead).</summary>
        public bool DetectLabelEnemiesOnly;

        // ==== Stage "spells and rest", area 2: casting (fields end) ====

        // ==== Stage "spells and rest", area 3: rest (fields begin) ====

        /// <summary>The places with a fixed rest rule, tested in order before anything else (rest_blocked's level tests); none by default.</summary>
        public RestPlace[] RestPlaces = Array.Empty<RestPlace>();
        /// <summary>
        /// The rest's messages: refused, the healing prompt, the poison and the disease prompt, a spell relearned ({0} the
        /// member's name; the spell's name follows), the time rested in hours ({0}) and minutes ({1}), in minutes only ({0}).
        /// </summary>
        public string RestRefused = "", RestHealPrompt = "", RestPoisoned = "", RestDiseased = "", RestLearned = "{0}",
                      RestHours = "{0} {1}", RestMinutes = "{0}";
        /// <summary>The ticks each 10-minute step of a rest stands (one frame), and each spell relearned (Thomas, 18.12.2026: not in the original; to be set at the acceptance).</summary>
        public int RestStepTicks, RestLearnedTicks;
        /// <summary>A hostile figure nearer than this many cells on both axes refuses the rest, seen or not; 0: no such rule.</summary>
        public int RestNearCells;
        /// <summary>What the place itself does to a member in each ten minutes of a rest (M's deep levels); null: nothing. With its question whether to go on.</summary>
        public Func<GameState, int, int> RestHarm;
        public string RestHarmed = "";
        /// <summary>What a game does in each minute of a rest, after the clock went on.</summary>
        public Action<GameState> RestMinute;
        /// <summary>The same where it can harm or speak (P: thirst): a sequence, given the hour of the day before the minute; null: nothing.</summary>
        public Func<GameState, int, IEnumerable<Request>> RestHour;
        /// <summary>Whether the dead member (the number) recovers in a rest, so that it goes on for them (P); null: none does.</summary>
        public Func<GameState, int, bool> RestCountsDead;
        /// <summary>Whether a figure near the party or in its view refuses the rest; null: a living one of a hostile type.</summary>
        public Func<GameState, PlacedObject, bool> RestFears;
        /// <summary>The steps a ray goes that tests an enclosed space (<see cref="Rest.AreaEnclosed"/>); 0: until a wall ends it.</summary>
        public int RestRaySteps;
        /// <summary>The priest's spell that gives the party water and the item it drinks; <see cref="NoSpell"/>: nobody thirsts in the game.</summary>
        public int WaterSpell = NoSpell, WaterItem = -1;
        /// <summary>Gives the living water where one of them has none; false: nobody lacks any.</summary>
        public Func<GameState, bool> RestWater;
        /// <summary>The questions whether to rest although no priest has prayed for water, and although there is none left to drink.</summary>
        public string RestNoWaterPrayed = "", RestWaterGone = "";
        /// <summary>An item whose bearer gets twice the points back that a day of rest gives; -1: none.</summary>
        public int RestHealingItem = -1;

        // ==== Stage "spells and rest", area 3: rest (fields end) ====

        // ==== Stage "spells and rest", area 4: spell book screens, menu, presentation (fields begin) ====

        /// <summary>The spell book screens' pictures, palettes, lists and words (SpellBookScreen); null: the game has none (no screen is shown).</summary>
        public SpellBookLayout Book;
        /// <summary>The game menu's pictures, places and words (GameMenu); null: the game has none (no menu opens).</summary>
        public GameMenuLayout Menu;
        /// <summary>
        /// The ticks each picture of a spell effect animation stands (<see cref="SpellFx.PlayFx"/>); the original's
        /// <see cref="SpellFx.FrameTicks"/> unless the player build's command line gives another (GameProfile.SpellFxOption).
        /// </summary>
        public int FxFrameTicks = SpellFx.FrameTicks;

        // ==== Stage "spells and rest", area 4: spell book screens, menu, presentation (fields end) ====
    }

    // ==== Stage "spells and rest", area 2: casting (types begin) ====

    /// <summary>The forms of spell_cast's branches: each spell number's entry says which code runs (<see cref="SpellCastForm"/>).</summary>
    public enum SpellForm
    {
        /// <summary>No branch: cast, nothing done.</summary>
        None,
        /// <summary>A fan of rays from the party at fixed angles (spell_ray_fan).</summary>
        RayFan,
        /// <summary>One ray in the direction the player picks (spell_pick_direction, spell_ray_fan).</summary>
        RayAhead,
        /// <summary>Rays all round a monster the player picks.</summary>
        RaysAroundMonster,
        /// <summary>Flame Strike on a monster the player picks (spell_flame_strike).</summary>
        FlameStrike,
        /// <summary>An effect or a cure on a member the player picks (spell_cast_on_member).</summary>
        OnMember,
        /// <summary>An effect bit and timer on the caster, with a counter or the light.</summary>
        SelfEffect,
        /// <summary>Every slot of the caster identified, with an animation over the hands.</summary>
        Identify,
        /// <summary>An item conjured into the caster's hands (spell_conjure_hand_item).</summary>
        Conjure,
        /// <summary>A picked monster slowed.</summary>
        Slow,
        /// <summary>A picked monster held for a time.</summary>
        Hold,
        /// <summary>The party-wide effect (spell_party_buff).</summary>
        PartyBuff,
        /// <summary>Invisibility (spell_invisibility).</summary>
        Invisibility,
        /// <summary>The strength boost on the caster (spell_strength_boost).</summary>
        Strength,
        /// <summary>The dexterity boost on the caster (spell_dexterity_boost).</summary>
        Dexterity,
        /// <summary>A missile in the direction the player picks (missile_launch).</summary>
        Missile,
        /// <summary>Wizard Lock on the view column the player picks (spell_lock_door).</summary>
        WizardLock,
        /// <summary>Knock on the view column the player picks (spell_knock).</summary>
        Knock,
        /// <summary>Dispel Magic on the whole party.</summary>
        DispelMagic,
        /// <summary>Wizard Eye (spell_wizard_eye).</summary>
        WizardEye,
        /// <summary>Death Spell (spell_death_spell).</summary>
        DeathSpell,
        /// <summary>The caster says a line.</summary>
        Remark,
        /// <summary>Turn Undead (spell_turn_undead); cast without a copy used.</summary>
        TurnUndead,
        /// <summary>The game's own work on the figure the player picks (<see cref="SpellCastForm.Strikes"/>), unless its type is proof against it.</summary>
        OnFigure,
        /// <summary>The game's own spell (<see cref="SpellCastForm.Casts"/>).</summary>
        Own,
    }

    /// <summary>
    /// An amount of a spell's branch: (the caster's level in <see cref="Class"/> / <see cref="Div"/>) x <see cref="Mul"/> +
    /// <see cref="Add"/> + the dice; without a class the level term is 0.
    /// </summary>
    public struct SpellAmount
    {
        /// <summary>The class whose level counts (ItemRules.Class*), <see cref="NoClass"/> for none.</summary>
        public int Class, Div, Mul, Add;
        /// <summary>The dice (dice_roll(count, sides, add, bonus)); none with a count of 0.</summary>
        public int DiceCount, DiceSides, DiceAdd, DiceBonus;
        public const int NoClass = -1;

        public static SpellAmount Fixed(int value) => new SpellAmount { Class = NoClass, Div = 1, Mul = 1, Add = value };
        public static SpellAmount Level(int cls, int mul = 1, int add = 0, int div = 1) => new SpellAmount { Class = cls, Div = div, Mul = mul, Add = add };
        public static SpellAmount Dice(int count, int sides, int bonus = 0) => new SpellAmount { Class = NoClass, Div = 1, Mul = 1, DiceCount = count, DiceSides = sides, DiceBonus = bonus };
        public SpellAmount PlusDice(int count, int sides) { var a = this; a.DiceCount = count; a.DiceSides = sides; return a; }

        /// <summary>The amount for caster <paramref name="caster"/>: the level first, then the dice, in the original's order.</summary>
        public int Of(GameState g, int caster)
        {
            int v = Class != NoClass ? CombatRules.ClassLevel(g, Class, caster) / (Div == 0 ? 1 : Div) * Mul : 0;
            v += Add;
            if (DiceCount > 0) v += DreamForge.Simulation.Dice.Roll(g.Random, DiceCount, DiceSides, DiceAdd, DiceBonus);
            return v;
        }
    }

    /// <summary>One spell number's branch of spell_cast: its form and the numbers the branch passes (only those its form reads).</summary>
    public sealed class SpellCastForm
    {
        public SpellForm Form;
        /// <summary>The branch's sound, and a sound queued before it (Negative Plane Protection, Raise Dead), both from the combat sound base; -1 none.</summary>
        public int Sound = -1, FirstSound = -1;
        /// <summary>The second sound (Flame Strike's).</summary>
        public int Sound2 = -1;
        /// <summary>The effect bits set and the effect (timer) number (spell_cast_on_member's effect_mask and spell_or_effect; a cure's spell number).</summary>
        public int EffectMask, EffectIndex;
        /// <summary>The animation over the portrait (spell_play_fx), -1 none (also of a self effect and a remark, over the caster); whether the member's spell is a cure.</summary>
        public int Anim = -1;
        public bool Cure;
        /// <summary>The duration in <see cref="TickUnit"/> game ticks (0: no timer).</summary>
        public SpellAmount Duration;
        public int TickUnit;
        /// <summary>A self effect that lights the view (shade_set_boost).</summary>
        public bool Light;
        /// <summary>A self effect or a game's own spell that takes no copy off the book.</summary>
        public bool NotUsedUp;
        /// <summary>Giving up the choice of the figure the rays start from keeps the spell (M); else it fails.</summary>
        public bool GivenUpAborts;
        /// <summary>What <see cref="SpellForm.OnFigure"/> does to a figure: the state, the caster, the figure's index.</summary>
        public Func<GameState, int, int, IEnumerable<Request>> Strikes;
        /// <summary>What <see cref="SpellForm.Own"/> does: the state, the caster, and how it went (<see cref="SpellCast"/>), set to cast before.</summary>
        public Func<GameState, int, Out<int>, IEnumerable<Request>> Casts;
        /// <summary>The conjured item, its item effect bit (-1 none) and timer slot.</summary>
        public int Item = -1, ItemEffectBit = -1, ItemTimerSlot = -1;
        /// <summary>The missile type (Missile), the rays' missile kind (ray forms).</summary>
        public int MissileType, RayKind;
        /// <summary>The rays: first and last angle against the facing, range, immunity mask, whether they mark the cells.</summary>
        public int AngleFirst, AngleLast, RayRange, ImmunityMask, MarkCells;
        /// <summary>The damage (ray forms, Death Spell's kills).</summary>
        public SpellAmount Damage;
        /// <summary>The monster flag a slow or hold spell sets, and the immunity bits (MonsterType.Immunity) that spare a monster.</summary>
        public int MonsterFlag, MonsterImmunity;
        /// <summary>The line the caster says (Remark).</summary>
        public int Line = -1;
    }

    /// <summary>The party-wide counters a self effect can raise.</summary>
    public enum SpellCounter { None, DetectUndead, SeeIllusions, DetectMagic, DetectEnemies }

    // ==== Stage "spells and rest", area 2: casting (types end) ====

    /// <summary>The spell panels over the party strip, in the original's pixels (revenloft-re src/game/ui/spellpanel.c).</summary>
    public sealed class SpellPanelLayout
    {
        /// <summary>
        /// Every member has a panel of their own (M), over the portrait: the tabs in the first rows, the scroll strip
        /// <see cref="ScrollRow"/> rows under the top (its columns up to <see cref="ScrollCols"/> turn on, the others back), the names in
        /// their order; the first tab shows <see cref="UnreadLevel"/>, what is cast without a book.
        /// </summary>
        public bool PerMember, Sorted;
        public int UnreadLevel = -1, ScrollRow, ScrollRows, NameWidth;
        /// <summary>The top of each panel, where they differ (null: <see cref="Row"/> for all).</summary>
        public int[] Rows;
        public int RowOf(int panel) => Rows?[panel] ?? Row;
        /// <summary>The RES file of the pictures, and how many entries one palette set has.</summary>
        public int Group, SetStride = 1;
        /// <summary>Entries of that file, each plus the palette set: the panel's picture and the level tabs' marker (one picture per level).</summary>
        public int PanelEntry, TabEntry;
        /// <summary>The left column of each panel (members 0 and 1, members 2 and 3) and the row of the panel's top.</summary>
        public int[] Columns = { 0, 0 };
        public int Row;
        /// <summary>The tab marker: row under the top, column from the panel's, the columns per level.</summary>
        public int TabRow, TabCol, TabStep = 1;
        /// <summary>The spell names: first row under the top, column from the panel's, rows per line (at least 1), lines shown (also the scroll step), font.</summary>
        public int LinesRow, NameCol, LineStep = 1, Visible, Font;
        /// <summary>The tints of the names (rows of the status tints): a mage spell, every name while the panel is busy, the panel member's caster icon.</summary>
        public int MageTint, BusyTint, OwnerTint;
        /// <summary>The click zones: the scroll strip's last column from the panel's, the last row that scrolls up, the tabs' last row, the first spell line's row, the tabs' first column from the panel's.</summary>
        public int ScrollCols, ScrollUpLast, TabsLast, FirstLine, TabsCol;
        /// <summary>The rows of an empty party slot's picture still drawn above an open panel (hud_draw_party_panels: gfx_draw_picture_part).</summary>
        public int EmptyRowsShown;
        /// <summary>The ticks of the game clock a panel stays greyed after a cast (SPELLPANEL_BUSY_TICKS).</summary>
        public int BusyTicks;
    }
}
