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

        /// <summary>
        /// Makes <paramref name="save"/> the start of a new game: the place the program begins at, nothing done yet, and the
        /// things' charges of <paramref name="g"/>. A clean copy's save holds these values already.
        /// </summary>
        [PortedFrom("menzo-code2", "0x00033aec")]
        [NotOriginal(NotOriginalKind.Addition, "the original keeps the player's first slot where the game copy's own save lies, so somebody may have saved over it; only the companions' records, " +
                                               "which are in no other file, are still taken from it")]
        internal static void Begin(GameState g, SaveGame save)
        {
            (save.Level, save.X, save.Y, save.Angle) = (1, 6.5, 4.5, 180);
            (save.HeldItem, save.HeldFlag, save.MissileCount) = (-1, 0, 0);
            save.DetectUndead = save.DetectEnemies = save.SeeIllusions = save.DetectMagic = 0;
            if (save.ItemCharges != null) System.Array.Copy(g.ItemCharges, save.ItemCharges, System.Math.Min(g.ItemCharges.Length, save.ItemCharges.Length));
            foreach (int at in new[] { SpinAt, HelmKeptAt, WorldMapAt, BoatRidesAt, FigurineAt, HelmWaitAt }) Set(save.Front, at, 0, 4);
            foreach (var counter in Counters) Set(save.Front, counter.At, 0, counter.Bytes);
            Set(save.Front, BoatFrameAt, 0, 2);
            Set(save.Front, HeightAt, MenzoHeight.Floor, 4);
            Set(save.Front, AreasAt, 1, 2);
            System.Array.Clear(save.Front, BurntAt, g.SwitchedBurn.Length);
            save.Front[SwitchedAt] = save.Front[DayShotAt] = save.Front[HeldBonusAt] = 0;
            foreach (var c in save.Party) c.Status |= Character.StatusEmpty;       // else the counters keep their distance from the old party's effects (Take)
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

        /// <summary>The item that shoots once a day and the helm's hours; four bytes no part of the original's program reads or writes, but which it keeps with the save: the ticks left of the two effects put away with the helm.</summary>
        const int DayShotAt = 0x2F57, HelmWaitAt = 0x2F58, HelmKeptAt = 0x7A;

        [PortedFrom("menzo-code2", "0x0001710c")]
        [OriginalBug("DF-E684", "what was left of the two effects that go with the helm when it is taken off was in no save: loaded without the helm on, they were gone",
                     "Thomas, 23.12.2026: it is kept in bytes of the state block the original saves and never uses; a save without them has nothing left", "0x0001710c, 0x00017664")]
        public static void PutHelm(GameState g, SaveGame save, MenzoHooks h)
        {
            if (save.Front[DayShotAt] != 0 != h.DayShotUsed) save.Front[DayShotAt] = (byte)(h.DayShotUsed ? 1 : 0);
            for (int k = 0; k < h.HelmWait.Length; k++) Set(save.Front, HelmWaitAt + 2 * k, h.HelmWait[k], 2);
            for (int k = 0; k < h.HelmKept.Length; k++) Set(save.Front, HelmKeptAt + 2 * k, System.Math.Clamp(h.HelmKept[k] - g.Clock.GameClock, 0, 0xFFFF), 2);
        }

        [PortedFrom("menzo-code2", "0x00017664")]
        public static void TakeHelm(GameState g, SaveGame save, MenzoHooks h)
        {
            h.DayShotUsed = save.Front[DayShotAt] != 0;
            for (int k = 0; k < h.HelmWait.Length; k++)
            {
                h.HelmWait[k] = Int(save.Front, HelmWaitAt + 2 * k, 2);
                int left = Int(save.Front, HelmKeptAt + 2 * k, 2);
                h.HelmKept[k] = left == 0 ? 0 : g.Clock.GameClock + left;
            }
            h.Hour = -1;
        }

        /// <summary>The height the party had, once its level is entered: the entry puts it on the floor. One the game cannot give, from a damaged file, becomes the nearest it can.</summary>
        [PortedFrom("menzo-code2", "0x00017664, 0x0002d6ec")]
        internal static void TakeHeight(GameState g, SaveGame save) =>
            g.PartyHeight = System.Math.Clamp(Int(save.Front, HeightAt, 4), MenzoHeight.Floor, MenzoHeight.Highest);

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
