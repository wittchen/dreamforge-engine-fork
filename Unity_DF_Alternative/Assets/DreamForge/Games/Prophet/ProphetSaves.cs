// SPDX-License-Identifier: GPL-3.0-only
// Stone Prophet: where its save file keeps the state.
using DreamForge.Core;
using DreamForge.Formats;

namespace DreamForge.Games
{
    public static class ProphetSaves
    {
        /// <summary>
        /// docs/formats/saves.md. Read from the program that writes and reads it, and checked on the save the game ships.
        /// The missiles and what follows them (the game clock, the containers, the charges) are not read yet, nor all of the
        /// record's fields from 0x31F on, which M does not have.
        /// </summary>
        [PortedFrom("prophet-code2", "0x00017a78, 0x00017ff4")]
        public static readonly SaveLayout Layout = new SaveLayout
        {
            // The state block is longer than M's, and eight bytes of version text follow the open containers.
            PartyOffset = 0x372A, Tail = 0x18,
            QuestFlagsAt = 0x32, SeeIllusionsAt = 0x52, DetectEnemiesAt = 0x56, DetectMagicAt = 0x5E,
            TicksAt = 0x371E, TimeOfDayAt = 0x3722, HeldItemAt = 0x3726, HeldFlagAt = 0x3728,
            SpellsAt = 0x6A, SpellsPerLevel = 18,
            HandCooldownAt = 0x18B, TempHpAt = 0x193, ArmourAbsorbAt = 0x197, StrengthBoostAt = 0x1A3, DexBoostAt = 0x1A7, IdentifiedAt = 0x1AB,
            SlotBonusAt = 0x1AF, SpellLevelShownAt = 0x1C4, SpellFirstShownAt = 0x1C5, CasterAt = 0x1C6,
            EffectsAt = 0x1C7, Effects2At = 0x1CB, EffectTimerAt = 0x1CF, EffectCount = 58,
            HandReadyAt = 0x2B7, LastDamageAt = 0x2C3, ItemStrengthAt = 0x2CF, GiantStrengthAt = 0x2D7,
            ItemEffectsAt = 0x2DB, ItemTimerAt = 0x2DF, ItemEffectCount = 12,
            AbsorbAt = 0x30F, StrengthDrainAt = 0x313, StoneskinAt = 0x317, BarkSkinAt = 0x31B,
            WaterAt = 0x327, TriedLockLevelAt = 0x337, TriedLockCellAt = 0x33B,
        };
    }
}
