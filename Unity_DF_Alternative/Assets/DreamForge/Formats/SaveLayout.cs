// SPDX-License-Identifier: GPL-3.0-only
// Where a game keeps the parts of SAVE.DAT and the fields of a character record, and where the names of those
// fields are in T. Descriptors from the game's profile (docs/architecture.md, "Formats"); the defaults are M's
// layout (docs/formats/saves.md), which the reader used before any game set one.
namespace DreamForge.Formats
{
    public sealed class SaveLayout
    {
        /// <summary>Bytes of one character record (party, built-in characters).</summary>
        public int RecordSize = Character.RecordSize;
        /// <summary>Where the four party records start.</summary>
        public int PartyOffset = SaveGame.PartyOffset;
        /// <summary>Built-in characters, found from the end of the file: <see cref="BuiltIns"/> records, then <see cref="Tail"/> bytes of open containers and the <see cref="Version"/>.</summary>
        public int BuiltIns = SaveGame.BuiltIns, Tail = SaveGame.Tail;
        /// <summary>The program's version as the file's last bytes, behind the open containers (P); empty: none. A save read keeps its own (<see cref="SaveGame.Version"/>), which says nothing about its form.</summary>
        public string Version = "";
        /// <summary>Where the s32 level, x and y (16.16, grid units) and angle (degrees) are.</summary>
        public int LevelAt = SaveGame.PositionOffset, XAt = SaveGame.PositionOffset + 8, YAt = SaveGame.PositionOffset + 4,
                   AngleAt = SaveGame.PositionOffset + 12;
        /// <summary>Where the s32 time of day is (16.16 hours); -1 = not known.</summary>
        public int TimeOfDayAt = -1;
        /// <summary>Record offset of the u8 THAC0.</summary>
        public int Thac0At = 0x18A;
        /// <summary>Record offsets of the u8 caster kind and the s32 temporary and extra hit points; -1 = not in the record.</summary>
        public int CasterAt = -1, TempHpAt = -1, AbsorbAt = -1;
        /// <summary>
        /// Record offsets of the run-time part a simulation reads (revenloft-re include/records.h, struct party_member):
        /// s32 hand cooldowns [2], armour absorb, strength and dexterity boosts, identified bits, effect bits, effect
        /// timers [<see cref="EffectCount"/>], hand ready ticks [3], last damage [3], saved strengths [2] and giant strength, item effect bits,
        /// item timers [<see cref="ItemEffectCount"/>], strength drain tick. -1 = not in the record.
        /// </summary>
        public int HandCooldownAt = -1, ArmourAbsorbAt = -1, StrengthBoostAt = -1, DexBoostAt = -1, IdentifiedAt = -1,
                   EffectsAt = -1, EffectTimerAt = -1, HandReadyAt = -1, LastDamageAt = -1, ItemStrengthAt = -1,
                   GiantStrengthAt = -1, ItemEffectsAt = -1, ItemTimerAt = -1, StrengthDrainAt = -1;
        /// <summary>Record offset of the s32 game tick at which a paralysis ends; -1 = not in the record (S).</summary>
        public int ParalysedUntilAt = -1;
        /// <summary>S's timed effects of a member (SPELL_EFFECT_COUNT) and of its spells in hand (ITEM_EFFECT_COUNT).</summary>
        public const int EffectCountS = 26, ItemEffectCountS = 9;
        /// <summary>The timed effects of a member and of its spells in hand, as many as the record has end times.</summary>
        public int EffectCount = EffectCountS, ItemEffectCount = ItemEffectCountS;
        /// <summary>
        /// Record offsets of the s32 second word of effect bits (effects from <see cref="Character.FirstWordEffects"/> on), of the
        /// s32 armour value of the bark skin and of the u8 bonus per item slot [<see cref="Character.ItemSlots"/>]; -1 = not in the record (S).
        /// </summary>
        public int Effects2At = -1, BarkSkinAt = -1, SlotBonusAt = -1, DisguisePortraitAt = -1;
        /// <summary>P: a member's hours of water, and the level and cell of the lock it tried last (s32 each); -1 none.</summary>
        public int WaterAt = -1, TriedLockLevelAt = -1, TriedLockCellAt = -1;
        /// <summary>P: the hours a member is still blinded, and the game tick at which it is dazed no more (s32 each); -1 none.</summary>
        public int BlindHoursAt = -1, DazedUntilAt = -1;
        /// <summary>P: the days since a member's death, and when its held off curse returns.</summary>
        public int DaysDeadAt = -1, CurseReturnsAt = -1;
        /// <summary>S's spells per spell level in a book row (revenloft-re include/spells.h SPELLS_PER_LEVEL).</summary>
        public const int SpellsPerLevelS = 10;
        /// <summary>
        /// Record offset of the mage book's spell cells, eight levels of <see cref="SpellsPerLevel"/> bytes, the priest
        /// book's directly behind (revenloft-re include/records.h: mage_spell +0x6a, priest_spell +0xba); -1 = not read.
        /// </summary>
        public int SpellsAt = -1, SpellsPerLevel = SpellsPerLevelS;
        /// <summary>Record offsets of the spell panel's s8 level shown and u8 first line shown, and of the s32 Stoneskin counter; -1 = not in the record.</summary>
        public int SpellLevelShownAt = -1, SpellFirstShownAt = -1, StoneskinAt = -1;

        // The game state blocks a simulation reads (revenloft-re include/save_fmt.h, struct save_image). -1 = not read.
        /// <summary>Where the <see cref="QuestFlagBytes"/> bytes of quest flags are (bit i of byte i / 8).</summary>
        public int QuestFlagsAt = -1, QuestFlagBytes = 0x20;
        /// <summary>Where the spell effect counters are: s16 detect undead, s16 detect enemies, s32 see illusions, s16 detect magic.</summary>
        public int DetectUndeadAt = -1, DetectEnemiesAt = -1, SeeIllusionsAt = -1, DetectMagicAt = -1;
        /// <summary>The bytes of the counters of detected undead, enemies and magic: 2 in S, 4 in M and P.</summary>
        public int DetectBytes = 2;
        /// <summary>Where the u32 raw timer tick count is.</summary>
        public int TicksAt = -1;
        /// <summary>Where the s16 item held by the cursor and its u8 identified flag are.</summary>
        public int HeldItemAt = -1, HeldFlagAt = -1;
        /// <summary>
        /// Where the s32 count of flying missiles is. That many records of <see cref="MissileSize"/> bytes follow (at
        /// most <see cref="MissilesMax"/>), then <see cref="SpellPanelMembers"/> s32 spell panel members and the s32 game clock.
        /// </summary>
        public int MissileCountAt = -1, MissileSize = 0x16, MissilesMax = 150, SpellPanelMembers = 2;
        /// <summary>Where the s32 ambient light and the s32 light boost after it are, counted back from the end of the file; -1 = not there.</summary>
        public int AmbientFromEnd = -1;
        /// <summary>
        /// Where the item charges (a byte each, up to the built-in characters) start, counted back from the end of the file, in a game
        /// without the light there (M); -1 = behind the light boost (<see cref="AmbientFromEnd"/>), or not read.
        /// </summary>
        public int ChargesFromEnd = -1;
        /// <summary>Each container type has a byte per slot behind its mask: the bonus of the item in it (M).</summary>
        public bool ContainerBonus = false;
        /// <summary>
        /// The bytes in front of the party are kept as read and written back, with the named fields put over them, so that a
        /// field this engine does not know yet goes back unchanged (M); false: they are written from zeros (S, whose every field is named).
        /// </summary>
        public bool KeepsFront = false;
        /// <summary>The bytes behind the built-in characters.</summary>
        public int BehindBuiltIns => Tail + Version.Length;
        /// <summary>The item charges a save holds: what lies between the start of the end blocks (behind the light, where that is there) and the built-in characters.</summary>
        public int Charges => EndBlocksFromEnd < 0 ? 0 : System.Math.Max(0, EndBlocksFromEnd - (AmbientFromEnd >= 0 ? 8 : 0) - BehindBuiltIns - BuiltIns * RecordSize);
        /// <summary>Where the end blocks start, counted back from the end of the file: the light or the charges; -1 = neither.</summary>
        public int EndBlocksFromEnd => AmbientFromEnd >= 0 ? AmbientFromEnd : ChargesFromEnd;
    }

    /// <summary>Where the names of character fields are in T, and which RES1 entry is a character's portrait.</summary>
    public sealed class CharacterTextLayout
    {
        /// <summary>RES1 entry of the first portrait; each sex's portraits start <see cref="PortraitPerSex"/> entries later.</summary>
        public int PortraitEntry = CharacterText.PortraitEntry, PortraitPerSex = CharacterText.WomenPortraitOffset;
        /// <summary>A status bit that picks another portrait <see cref="PossessedOffset"/> entries on (0: none).</summary>
        public int PossessedBit = 0, PossessedOffset = 0;
        /// <summary>A status bit that shows the portrait <see cref="Character.DisguisePortrait"/> instead (0: none).</summary>
        public int DisguisedBit = 0;
        /// <summary>How far past the first portrait the pictures of speakers who are no members lie, less their number.</summary>
        public int StrangerOffset = 0;
        /// <summary>The first T entry of each list, and how many entries it has.</summary>
        public int Race = CharacterText.Race, RaceCount = CharacterText.RaceCount;
        public int Class = CharacterText.Class, ClassCount = CharacterText.ClassCount;
        public int Sex = CharacterText.Sex, SexCount = CharacterText.SexCount;
        public int Alignment = CharacterText.Alignment, AlignmentCount = CharacterText.AlignmentCount;
        /// <summary>T entries of the six ability labels (STR first) and of the sheet's labels.</summary>
        public int AbilityLabels = CharacterText.AbilityLabels;
        public int ArmourClassLabel = 57, HitPointsLabel = 60, TotalXpLabel = 61;
    }
}
