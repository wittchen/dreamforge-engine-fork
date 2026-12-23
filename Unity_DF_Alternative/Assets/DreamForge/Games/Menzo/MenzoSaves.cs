// SPDX-License-Identifier: GPL-3.0-only
// Menzoberranzan: where its save file keeps the state.
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public static class MenzoSaves
    {
        /// <summary>
        /// docs/formats/saves.md. The bytes in front of the party are kept as read: they hold fields of stages still to come.
        /// The record's run-time part lies as in S, with more effects, more spells and a few fields between.
        /// </summary>
        [PortedFrom("menzo-code2", "0x0001951c, 0x00019798, 0x0001710c, 0x00017664")]
        public static readonly SaveLayout Layout = new SaveLayout
        {
            QuestFlagsAt = 0x32, SeeIllusionsAt = 0x52, DetectEnemiesAt = 0x56, DetectMagicAt = 0x5E, DetectBytes = 4,
            TicksAt = 0x2F61, TimeOfDayAt = 0x2F65, HeldItemAt = 0x2F69, HeldFlagAt = 0x2F6B,
            SpellsAt = 0x6A, SpellsPerLevel = 18,
            HandCooldownAt = 0x18B, TempHpAt = 0x193, ArmourAbsorbAt = 0x197, ParalysedUntilAt = 0x19B, StrengthBoostAt = 0x1A3, DexBoostAt = 0x1A7, IdentifiedAt = 0x1AB,
            SlotBonusAt = 0x1AF, SpellLevelShownAt = 0x1C4, SpellFirstShownAt = 0x1C5, CasterAt = 0x1C6,
            EffectsAt = 0x1C7, Effects2At = 0x1CB, EffectTimerAt = 0x1CF, EffectCount = 58,
            HandReadyAt = 0x2B7, LastDamageAt = 0x2C3, ItemStrengthAt = 0x2CF, GiantStrengthAt = 0x2D7,
            ItemEffectsAt = 0x2DB, ItemTimerAt = 0x2DF, ItemEffectCount = 12,
            AbsorbAt = 0x30F, StrengthDrainAt = 0x313, StoneskinAt = 0x317, BarkSkinAt = 0x31B, DisguisePortraitAt = 0x31F,
            KeepsFront = true,
            MissileCountAt = SaveGame.PartyOffset + SaveGame.PartySize * Character.RecordSize, MissileSize = 0x34, SpellPanelMembers = 0,
            ContainerBonus = true, ChargesFromEnd = SaveGame.Tail + SaveGame.BuiltIns * Character.RecordSize + 0x14,
        };

        // What only this game keeps, by its place in the file.
        const int SpinAt = 0x66, WorldMapAt = 0x2F12, HeightAt = 0x2F1A, BoatFrameAt = 0x2F3E, BoatRidesAt = 0x2F40, FigurineAt = 0x2F44, AreasAt = 0x2F4A, SwitchedAt = 0x2F4C, BurntAt = 0x2F4D, HeldBonusAt = 0x2F6C;

        /// <summary>
        /// The counters of what works for the whole party: where each lies, its bytes, the two effects a member adds to it
        /// (-1: none), and the switched items that do. The last two are switches, not counters: 1 while the effect works. The engine asks the party instead (DF-E284); the counters are for the file.
        /// </summary>
        [PortedFrom("menzo-code2", "0x0001951c, 0x0003b5f8, 0x00023d30")]
        static readonly (int At, int Bytes, int Effect, int Other, SwitchGroup? Group)[] Counters =
        {
            (0x5A, 4, 0x22, -1, null), (0x62, 4, 0x2b, 0x2c, null), (0x2F22, 4, 0x2d, 0x30, SwitchGroup.Darkness), (0x2F2A, 4, 1, 10, SwitchGroup.Light),
            (0x2F2E, 4, 0x20, 0x2a, null), (0x2F32, 4, 0x1e, 0x31, null), (0x2F36, 4, 0x1f, -1, null), (0x2F56, 1, -1, -1, SwitchGroup.Protection),
            (0x2F5C, 1, 0x32, -1, null), (0x2F5D, 1, 0x2e, -1, null),
        };

        /// <summary>The light that shines while it is in a hand.</summary>
        const int HandLight = 0x33;

        const int FirstSwitch = 8;

        static int Count(GameState g, int counter)
        {
            var (_, _, effect, other, group) = Counters[counter];
            int n = 0;
            foreach (var c in g.Party)
            {
                if (c == null || (c.Status & Character.StatusEmpty) != 0) continue;
                if (effect >= 0 && c.HasEffect(effect)) n++;
                if (other >= 0 && c.HasEffect(other)) n++;
                if (group == SwitchGroup.Light) n += (c.Items[PartyInventory.SlotHand0] == HandLight ? 1 : 0) + (c.Items[PartyInventory.SlotHand1] == HandLight ? 1 : 0);
            }
            if (group != null)
                foreach (var s in g.Items.Switched)
                    if (s.Group == group && PartyInventory.HasItem(g, s.On)) n++;
            return counter >= FirstSwitch ? System.Math.Min(n, 1) : n;
        }

        // The file's value of a counter: never below 0, a switch never above 1.
        static int Value(GameState g, Kept kept, int counter)
        {
            int n = System.Math.Max(0, Count(g, counter) + kept.Off[counter]);
            return counter >= FirstSwitch ? System.Math.Min(n, 1) : n;
        }

        /// <summary>An effect has ended: a counter the loaded save held too low starts anew once nobody has its effect any more.</summary>
        [NotOriginal(NotOriginalKind.Addition, "a counter below what the party had comes from the original's own slip with the drink of flying (DF-E290); kept on, the next flight would be saved as none")]
        internal static void CounterEnded(GameState g, Kept kept)
        {
            for (int i = 0; i < Counters.Length; i++) if (kept.Off[i] < 0 && Count(g, i) == 0) kept.Off[i] = 0;
        }

        /// <summary>What the loaded save held in front of the party, and how far each of its counters was from what the party had.</summary>
        internal sealed class Kept
        {
            public byte[] Front;
            public readonly int[] Off = new int[Counters.Length];
        }

        /// <summary>
        /// Puts this game's own fields into <paramref name="save"/>. What the engine does not know stays as the loaded save
        /// had it. A counter keeps its distance from what the party has, so a save goes back unchanged, and one more
        /// or less makes it one more or less.
        /// </summary>
        [PortedFrom("menzo-code2", "0x0001710c")]
        internal static void Put(GameState g, SaveGame save, Kept kept, MenzoBoat boat, int figurineSleepsAt, int areas)
        {
            var f = save.Front = kept.Front != null ? (byte[])kept.Front.Clone() : new byte[Layout.PartyOffset];
            if (Int(f, SpinAt, 4) != 0 != (g.ViewSpin != 0)) Set(f, SpinAt, g.ViewSpin, 4);
            if (f[WorldMapAt] != 0 != g.WorldMapPending) f[WorldMapAt] = (byte)(g.WorldMapPending ? 1 : 0);
            Set(f, HeightAt, g.PartyHeight, 4);
            if (boat.Rides) Set(f, BoatFrameAt, boat.At, 2);
            if (f[BoatRidesAt] != 0 != boat.Rides) f[BoatRidesAt] = (byte)(boat.Rides ? 1 : 0);
            Set(f, FigurineAt, figurineSleepsAt, 4);
            Set(f, AreasAt, areas, 2);
            var switched = g.Items.Switched;
            int on = 0;
            for (int n = 0; n < switched.Length; n++)
            {
                if (PartyInventory.HasItem(g, switched[n].On)) on |= 1 << n;
                f[BurntAt + n] = (byte)g.SwitchedBurn[n];
            }
            f[SwitchedAt] = (byte)on;       // the ninth has no bit in the original either (DF-E281)
            f[HeldBonusAt] = (byte)g.HeldBonus;
            for (int i = 0; i < Counters.Length; i++) Set(f, Counters[i].At, Value(g, kept, i), Counters[i].Bytes);
        }

        /// <summary>Takes this game's own fields from <paramref name="save"/>, before its level is entered.</summary>
        [PortedFrom("menzo-code2", "0x00017664")]
        internal static void Take(GameState g, SaveGame save, Kept kept, MenzoBoat boat, out int figurineSleepsAt, out int areas)
        {
            var f = kept.Front = (byte[])save.Front.Clone();
            g.WorldMapPending = f[WorldMapAt] != 0;
            boat.Restore(f[BoatRidesAt] != 0 ? Int(f, BoatFrameAt, 2) : -1);
            figurineSleepsAt = Int(f, FigurineAt, 4);
            areas = Int(f, AreasAt, 2);
            for (int n = 0; n < g.SwitchedBurn.Length; n++) g.SwitchedBurn[n] = f[BurntAt + n];
            g.HeldBonus = f[HeldBonusAt];
            for (int i = 0; i < Counters.Length; i++) kept.Off[i] = Int(f, Counters[i].At, Counters[i].Bytes) - Count(g, i);
        }

        // The helm's hours and the item that shoots once a day.
        const int DayShotAt = 0x2F57, HelmWaitAt = 0x2F58;

        [PortedFrom("menzo-code2", "0x0001710c")]
        public static void PutHelm(SaveGame save, MenzoHooks h)
        {
            if (save.Front[DayShotAt] != 0 != h.DayShotUsed) save.Front[DayShotAt] = (byte)(h.DayShotUsed ? 1 : 0);
            for (int k = 0; k < h.HelmWait.Length; k++) Set(save.Front, HelmWaitAt + 2 * k, h.HelmWait[k], 2);
        }

        [PortedFrom("menzo-code2", "0x00017664")]
        public static void TakeHelm(SaveGame save, MenzoHooks h)
        {
            h.DayShotUsed = save.Front[DayShotAt] != 0;
            for (int k = 0; k < h.HelmWait.Length; k++)
            {
                h.HelmWait[k] = Int(save.Front, HelmWaitAt + 2 * k, 2);
                h.HelmKept[k] = 0;
            }
            h.Hour = -1;
        }

        /// <summary>The height the party had, once its level is entered: the entry puts it on the floor.</summary>
        [PortedFrom("menzo-code2", "0x00017664, 0x0002d6ec")]
        internal static void TakeHeight(GameState g, SaveGame save) => g.PartyHeight = Int(save.Front, HeightAt, 4);

        internal static int Int(byte[] b, int at, int bytes)
        {
            int v = 0;
            for (int i = 0; i < bytes; i++) v |= b[at + i] << 8 * i;
            return v;
        }

        internal static void Set(byte[] b, int at, int v, int bytes)
        {
            for (int i = 0; i < bytes; i++) b[at + i] = (byte)(v >> 8 * i);
        }
    }
}
