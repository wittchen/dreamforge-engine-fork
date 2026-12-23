// SPDX-License-Identifier: GPL-3.0-only
// Stone Prophet: the layouts of NPCS.DAT and INIT, and where T and RES1 keep what a character record names.
using DreamForge.Core;
using DreamForge.Formats;

namespace DreamForge.Games
{
    public static class ProphetData
    {
        /// <summary>
        /// NPCS.DAT, 0x58 bytes a type; the fields up to the frames are the reader's defaults. The experience is 16 bits:
        /// two types hold a value of their own in the byte behind it.
        /// </summary>
        [PortedFrom("prophet-code2", "0x00030ed8, 0x000338d4, 0x00036f74, 0x0003a444")]
        public static readonly NpcTypeLayout NpcTypes = new NpcTypeLayout
        {
            LightAt = 0x1C, AttacksAt = 0x1D, AttackDiceAt = 0x1E, AttackFlagsAt = 0x21, AttackPicturesAt = 0x23, AttackReachAt = 0x24, AttackStrikeAt = 0x26,
            SecondAttackAt = 0x27, HitDiceAt = 0x30, ArmourClassAt = 0x31, ToHitAt = 0x32, WaitAt = 0x33, ShadeAt = 0x36,
            WaitSize = 1, XpAt = 0x34, XpSize = 2, StepsAt = 0x38, ResistanceAt = 0x40, ImmunityAt = 0x44, FlagsAt = 0x48,
            OpensDoorsBit = 4, GhostBit = 8, UndeadBit = 0x200, MoveBitsAt = 0x4C, MoreMoveBitsAt = 0x4D, GrowlAt = 0x50, SoundsAt = 0x52,
            // Read only for a type whose flag word has the sequence bit: the same bytes as the step lengths.
            SequenceAt = 0x38,
        };

        /// <summary>
        /// INIT: the object types' radius, light, height and height offset; the missile types and sky sets behind them, then
        /// the picture sets of 55 levels.
        /// </summary>
        [PortedFrom("prophet-code2", "0x00030f64, 0x00031098, 0x0003111c, 0x000316e8")]
        public static readonly GameInitLayout Init = new GameInitLayout
        {
            ObjectBlockRadiusAt = 2, ObjectLightAt = 6, ObjectStackHeightAt = 7, ObjectHeightOffsetAt = 8,
            HasSkySets = true, LevelPictureSets = 55,
        };

        /// <summary>
        /// T has two races more than M, so every list behind the races starts two entries later. INIT gives the first
        /// portrait; the women's start 72 entries later.
        /// </summary>
        [PortedFrom("prophet-code2", "0x000260ac, 0x0003ac38")]
        public static readonly CharacterTextLayout Text = new CharacterTextLayout
        {
            PortraitEntry = 520, PortraitPerSex = 72,
            Race = 15, RaceCount = 11, Class = 26, ClassCount = 6, Sex = 32, SexCount = 2, Alignment = 34, AlignmentCount = 6,
            AbilityLabels = 52, ArmourClassLabel = 59, HitPointsLabel = 62, TotalXpLabel = 63,
        };
    }
}
