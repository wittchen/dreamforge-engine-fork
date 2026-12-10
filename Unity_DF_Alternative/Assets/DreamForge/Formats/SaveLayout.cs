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
        /// <summary>Built-in characters, found from the end of the file: <see cref="BuiltIns"/> records, then <see cref="Tail"/> bytes.</summary>
        public int BuiltIns = SaveGame.BuiltIns, Tail = SaveGame.Tail;
        /// <summary>Where the s32 level, x and y (16.16, grid units) and angle (degrees) are.</summary>
        public int LevelAt = SaveGame.PositionOffset, XAt = SaveGame.PositionOffset + 8, YAt = SaveGame.PositionOffset + 4,
                   AngleAt = SaveGame.PositionOffset + 12;
        /// <summary>Where the s32 time of day is (16.16 hours); -1 = not known (M).</summary>
        public int TimeOfDayAt = -1;
        /// <summary>Record offset of the u8 THAC0.</summary>
        public int Thac0At = 0x18A;
        /// <summary>Record offsets of the u8 caster kind and the s32 temporary and extra hit points; -1 = not in the record.</summary>
        public int CasterAt = -1, TempHpAt = -1, AbsorbAt = -1;
    }

    /// <summary>Where the names of character fields are in T, and which RES1 entry is a character's portrait.</summary>
    public sealed class CharacterTextLayout
    {
        /// <summary>RES1 entry of the first portrait; each sex's portraits start <see cref="PortraitPerSex"/> entries later.</summary>
        public int PortraitEntry = CharacterText.PortraitEntry, PortraitPerSex = CharacterText.WomenPortraitOffset;
        /// <summary>A status bit that picks another portrait <see cref="PossessedOffset"/> entries on (0: none).</summary>
        public int PossessedBit = 0, PossessedOffset = 0;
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
