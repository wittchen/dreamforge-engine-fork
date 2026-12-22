// SPDX-License-Identifier: GPL-3.0-only
// Menzoberranzan: the layouts of NPCS.DAT and INIT.
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public static class MenzoData
    {
        /// <summary>NPCS.DAT, 0x58 bytes a type; the fields up to the frames are the reader's defaults.</summary>
        [PortedFrom("menzo-code2", "0x0002d068, 0x0002fb00, 0x00030300")]
        public static readonly NpcTypeLayout NpcTypes = new NpcTypeLayout
        {
            LightAt = 0x1C, AttacksAt = 0x1D, AttackDiceAt = 0x1E, AttackFlagsAt = 0x21, AttackPicturesAt = 0x23, AttackReachAt = 0x24, AttackStrikeAt = 0x26,
            SecondAttackAt = 0x27, HitDiceAt = 0x30, ArmourClassAt = 0x31, ToHitAt = 0x32, WaitAt = 0x33,
            WaitSize = 1, XpAt = 0x34, XpSize = 4, StepsAt = 0x38, ResistanceAt = 0x40, ImmunityAt = 0x44, FlagsAt = 0x48,
            MoveBitsAt = 0x4C, GrowlAt = 0x50, SoundsAt = 0x52,
            // Read only for a type whose flag word has the sequence bit: the same bytes as the step lengths.
            SequenceAt = 0x38,
        };

        /// <summary>
        /// INIT: the object types' radius, light, height and height offset; the missile types and sky sets behind them as
        /// in S, then the picture sets of the first 55 levels.
        /// </summary>
        [PortedFrom("menzo-code2", "0x0002afdc, 0x0002b6c4, 0x0004a420")]
        public static readonly GameInitLayout Init = new GameInitLayout
        {
            ObjectBlockRadiusAt = 2, ObjectLightAt = 6, ObjectStackHeightAt = 7, ObjectHeightOffsetAt = 8,
            HasSkySets = true, LevelPictureSets = 55,
        };
    }
}
