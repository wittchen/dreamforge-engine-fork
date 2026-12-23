// SPDX-License-Identifier: GPL-3.0-only
// Stone Prophet: where its save file keeps the state.
using System;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public static class ProphetSaves
    {
        /// <summary>
        /// docs/formats/saves.md. The state block is longer than Menzoberranzan's, and eight bytes of version text follow the
        /// open containers. The bytes in front of the party are kept as read: they hold fields of stages still to come.
        /// </summary>
        [PortedFrom("prophet-code2", "0x00017a78, 0x00017ff4")]
        public static readonly SaveLayout Layout = new SaveLayout
        {
            PartyOffset = 0x372A, Version = "Ver 1.10",
            QuestFlagsAt = 0x32, SeeIllusionsAt = 0x52, DetectEnemiesAt = 0x56, DetectMagicAt = 0x5E, DetectUndeadAt = 0x3652, DetectBytes = 4,
            TicksAt = 0x371E, TimeOfDayAt = 0x3722, HeldItemAt = 0x3726, HeldFlagAt = 0x3728,
            SpellsAt = 0x6A, SpellsPerLevel = 18,
            HandCooldownAt = 0x18B, TempHpAt = 0x193, ArmourAbsorbAt = 0x197, ParalysedUntilAt = 0x19B, StrengthBoostAt = 0x1A3, DexBoostAt = 0x1A7, IdentifiedAt = 0x1AB,
            SlotBonusAt = 0x1AF, SpellLevelShownAt = 0x1C4, SpellFirstShownAt = 0x1C5, CasterAt = 0x1C6,
            EffectsAt = 0x1C7, Effects2At = 0x1CB, EffectTimerAt = 0x1CF, EffectCount = 58,
            HandReadyAt = 0x2B7, LastDamageAt = 0x2C3, ItemStrengthAt = 0x2CF, GiantStrengthAt = 0x2D7,
            ItemEffectsAt = 0x2DB, ItemTimerAt = 0x2DF, ItemEffectCount = 12,
            AbsorbAt = 0x30F, StrengthDrainAt = 0x313, StoneskinAt = 0x317, BarkSkinAt = 0x31B,
            WaterAt = 0x327, DazedUntilAt = 0x32B, BlindHoursAt = 0x32F, DaysDeadAt = 0x333, CurseReturnsAt = 0x323, TriedLockLevelAt = 0x337, TriedLockCellAt = 0x33B,
            KeepsFront = true,
            MissileCountAt = 0x372A + SaveGame.PartySize * Character.RecordSize, MissileSize = ProphetRecords.OtherSize, SpellPanelMembers = 0,
            ContainerBonus = true, ChargesFromEnd = 0x18 + SaveGame.BuiltIns * Character.RecordSize + 0x14,
        };

        // What only this game keeps, by its place in the file.
        const int SpinAt = 0x66, HeightAt = 0x3622, PushAngleAt = 0x3646, PushLeftAt = 0x364A, PushesAt = 0x364E, DifficultyAt = 0x3662, WeekDayAt = 0x366E,
                  CleanAirAt = 0x3676, ChangedWallsAt = 0x367A, RationsAt = 0x367E, OnEdgeAt = 0x3682, EdgeHarmsAt = 0x3686, DaysAt = 0x369E, HeldBonusAt = 0x3729,
                  DeedsAt = 0x3666, EndStateAt = 0x368A, EndBeganAt = 0x368E, Film0BPartAt = 0x3692, EndHoursAt = 0x3696,
                  UsedAtPlaceAt = 0x3672, Type36UntilAt = 0x369A, Companion5DueAt = 0x36A2;

        /// <summary>
        /// Bytes no part of the original's program reads or writes, but which it keeps with the save, 0 in every save it began:
        /// how many charges follow that the file has no other room for, those, then whether the warding scroll was read,
        /// whether the rule of item 0x94 is still to come, and the locks (<see cref="PutLocks"/>).
        /// </summary>
        const int FreeAt = 0x36A6, FreeBytes = 0x78, WardingAt = FreeAt + 0x20, Item94At = WardingAt + 1, LocksAt = Item94At + 1;
        /// <summary>The locks' list behind the two bytes for each member, how many it holds, and the bits of a lock that are its cell.</summary>
        const int LockListAt = LocksAt + 2 * GameState.PartySize, MostLocks = (FreeAt + FreeBytes - LockListAt) / 2, CellBits = 11;

        /// <summary>
        /// The counters of what works for the whole party: where each lies, the effects a member adds to it (-1: none), and
        /// the lights that shine in a hand; the last is a switch, 1 while an effect works. The engine asks the party instead
        /// (as DF-E284); the counters are for the file.
        /// </summary>
        [PortedFrom("prophet-code2", "0x0001c664, 0x00019f8c, 0x0001ed0c, 0x00046e7c")]
        static readonly (int At, int Effect, int Other, int[] InHand)[] Counters =
        {
            (0x5A, 0x22, -1, null), (0x3632, 1, 10, new[] { 0x25, 0xd2 }), (0x3636, 0x1e, 0x31, null), (0x363A, 0x1f, -1, null), (0x3656, 0x1d, -1, null), (0x365E, 0x20, 0x32, null),
        };
        const int Switch = 5;

        static int Count(GameState g, int counter)
        {
            var (_, effect, other, inHand) = Counters[counter];
            int n = 0;
            foreach (var c in g.Party)
            {
                if (c == null || (c.Status & Character.StatusEmpty) != 0) continue;
                if (c.HasEffect(effect)) n++;
                if (other >= 0 && c.HasEffect(other)) n++;
                if (inHand != null) n += (Array.IndexOf(inHand, c.Items[PartyInventory.SlotHand0]) >= 0 ? 1 : 0) + (Array.IndexOf(inHand, c.Items[PartyInventory.SlotHand1]) >= 0 ? 1 : 0);
            }
            return counter == Switch ? Math.Min(n, 1) : n;
        }

        static int Value(GameState g, Kept kept, int counter)
        {
            int n = Math.Max(0, Count(g, counter) + kept.Off[counter]);
            return counter == Switch ? Math.Min(n, 1) : n;
        }

        /// <summary>An effect has ended: a counter the loaded save held too low starts anew once nobody has its effect any more.</summary>
        [NotOriginal(NotOriginalKind.Addition, "as in Menzoberranzan (MenzoSaves.CounterEnded): the original's drink of flying leaves its counters wrong too")]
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
        /// Puts this game's own fields into <paramref name="save"/>. What the engine does not know stays as the loaded save had
        /// it, and a counter keeps its distance from what the party has, so a save goes back unchanged.
        /// </summary>
        [PortedFrom("prophet-code2", "0x00017a78")]
        [OriginalBug("DF-E501", "the file holds 20 of the game's 33 item charges: after loading, the other 13 were those of the running program, full again after a new start or empty from another game",
                     "they are kept in bytes of the state block the original saves and never uses (owner, 22 December 2026); a save without them has the charges of the start", "0x00017a78, 0x00017ff4")]
        [OriginalBug("DF-E502", "that the warding scroll has been read was in no save: it still worked after loading an older game, and no more after a new start",
                     "session, 22 December 2026: kept in the same unused bytes, as the scroll is gone", "0x000951f4")]
        internal static void Put(GameState g, SaveGame save, Kept kept, ProphetHooks hooks)
        {
            var f = save.Front = kept.Front != null ? (byte[])kept.Front.Clone() : new byte[Layout.PartyOffset];
            void Int(int at, int v) => MenzoSaves.Set(f, at, v, 4);
            if (MenzoSaves.Int(f, SpinAt, 4) != 0 != (g.ViewSpin != 0)) Int(SpinAt, g.ViewSpin);
            Int(HeightAt, g.PartyHeight);
            if (hooks.PushLeft > 0)
            {
                Int(PushAngleAt, hooks.PushAngle);
                Int(PushLeftAt, hooks.PushLeft);
                Int(PushesAt, 1);
            }
            else Int(PushesAt, 0);
            Int(DifficultyAt, hooks.Difficulty);
            Int(WeekDayAt, hooks.WeekDay);
            Int(CleanAirAt, hooks.CleanAirDrunk);
            Int(ChangedWallsAt, hooks.ChangedWalls);
            Int(RationsAt, hooks.RationsTaken);
            Int(OnEdgeAt, hooks.OnEdge ? 1 : 0);
            Int(EdgeHarmsAt, hooks.EdgeHarms ? 1 : 0);
            Int(DaysAt, hooks.Days);
            Int(DeedsAt, hooks.Deeds);
            Int(EndStateAt, hooks.EndState);
            Int(EndBeganAt, hooks.EndBegan);
            Int(Film0BPartAt, hooks.Film0BPart);
            Int(EndHoursAt, hooks.EndHours);
            Int(UsedAtPlaceAt, hooks.UsedAtPlace);
            Int(Type36UntilAt, unchecked((int)hooks.Type36Until));
            Int(Companion5DueAt, hooks.Companion5Due);
            f[HeldBonusAt] = (byte)g.HeldBonus;
            for (int i = 0; i < Counters.Length; i++) Int(Counters[i].At, Value(g, kept, i));
            int more = Math.Max(0, g.ItemCharges.Length - Layout.Charges);
            f[FreeAt] = (byte)more;
            for (int i = 0; i < more; i++) f[FreeAt + 1 + i] = (byte)g.ItemCharges[Layout.Charges + i];
            f[WardingAt] = (byte)(hooks.WardingRead ? 1 : 0);
            f[Item94At] = (byte)(hooks.Item94Taken ? 1 : 0);
            PutLocks(g, f, hooks);
        }

        /// <summary>
        /// The locks each member failed at as the thief it is now, the latest <see cref="MostLocks"/> of all: for each member how
        /// many and its level as a thief, then two bytes for each lock, its level over the <see cref="CellBits"/> of its cell.
        /// </summary>
        [OriginalBug("DF-E701", "a save held only the last lock each thief had failed at, so after loading he could try all the others again",
                     "they are kept in bytes of the state block the original saves and never uses (owner, 23 December 2026); a save without them has the last one", "0x0003e4c4, 0x00017a78")]
        static void PutLocks(GameState g, byte[] f, ProphetHooks hooks)
        {
            Array.Clear(f, LocksAt, FreeAt + FreeBytes - LocksAt);
            var locks = hooks.FailedLocks.FindAll(k => Array.IndexOf(g.Party, k.Thief) >= 0 && k.ThiefLevel == ProphetHooks.ThiefLevel(k.Thief) && k.Level < 0x10000 >> CellBits && k.Cell < 1 << CellBits);
            locks.RemoveRange(0, Math.Max(0, locks.Count - MostLocks));
            int at = LockListAt;
            for (int m = 0; m < GameState.PartySize; m++)
                foreach (var k in locks)
                {
                    if (k.Thief != g.Party[m]) continue;
                    f[LocksAt + 2 * m]++;
                    f[LocksAt + 2 * m + 1] = (byte)k.ThiefLevel;
                    MenzoSaves.Set(f, at, k.Level << CellBits | k.Cell, 2);
                    at += 2;
                }
        }

        static void TakeLocks(GameState g, byte[] f, ProphetHooks hooks)
        {
            int at = LockListAt;
            for (int m = 0; m < GameState.PartySize; m++)
                for (int n = f[LocksAt + 2 * m]; n > 0 && at < FreeAt + FreeBytes; n--, at += 2)
                {
                    int k = MenzoSaves.Int(f, at, 2);
                    hooks.Remember(g.Party[m], f[LocksAt + 2 * m + 1], k >> CellBits, k & (1 << CellBits) - 1);
                }
        }

        /// <summary>
        /// Makes <paramref name="save"/> the start of a new game: the place the program begins at, nothing done yet, and the
        /// things' charges of <paramref name="g"/>. A clean copy's save holds these values already.
        /// </summary>
        [PortedFrom("prophet-code2", "0x0003dd04")]
        [NotOriginal(NotOriginalKind.Addition, "the original keeps the player's first slot where the game copy's own save lies, so somebody may have saved over it; only the companions' records, " +
                                               "which are in no other file, are still taken from it")]
        internal static void Begin(GameState g, SaveGame save)
        {
            (save.Level, save.X, save.Y, save.Angle) = (0x29, 0xe8 + 0.5, 0x1b + 0.5, 0x2d);
            (save.HeldItem, save.HeldFlag, save.MissileCount) = (-1, 0, 0);
            save.DetectUndead = save.DetectEnemies = save.SeeIllusions = save.DetectMagic = 0;
            if (save.ItemCharges != null) Array.Copy(g.ItemCharges, save.ItemCharges, Math.Min(g.ItemCharges.Length, save.ItemCharges.Length));
            foreach (int at in new[] { SpinAt, PushAngleAt, PushLeftAt, PushesAt, DifficultyAt, WeekDayAt, CleanAirAt, ChangedWallsAt, RationsAt, OnEdgeAt, EdgeHarmsAt, DaysAt, DeedsAt,
                                       EndStateAt, EndBeganAt, Film0BPartAt, EndHoursAt, UsedAtPlaceAt, Type36UntilAt, Companion5DueAt })
                MenzoSaves.Set(save.Front, at, 0, 4);
            foreach (var counter in Counters) MenzoSaves.Set(save.Front, counter.At, 0, 4);
            MenzoSaves.Set(save.Front, HeightAt, g.Numbers.HeightOnFloor, 4);
            save.Front[HeldBonusAt] = 0;
            Array.Clear(save.Front, FreeAt, FreeBytes);
        }

        /// <summary>Takes this game's own fields from <paramref name="save"/>, before its level is entered.</summary>
        [PortedFrom("prophet-code2", "0x00017ff4")]
        internal static void Take(GameState g, SaveGame save, Kept kept, ProphetHooks hooks)
        {
            var f = kept.Front = (byte[])save.Front.Clone();
            int Int(int at) => MenzoSaves.Int(f, at, 4);
            hooks.WeekDay = Int(WeekDayAt);
            hooks.CleanAirDrunk = Int(CleanAirAt);
            hooks.ChangedWalls = Int(ChangedWallsAt);
            hooks.RationsTaken = Int(RationsAt);
            hooks.OnEdge = Int(OnEdgeAt) != 0;
            hooks.EdgeHarms = Int(EdgeHarmsAt) != 0;
            hooks.Days = Int(DaysAt);
            hooks.Deeds = Int(DeedsAt);
            hooks.EndState = Int(EndStateAt);
            hooks.EndBegan = Int(EndBeganAt);
            hooks.Film0BPart = Int(Film0BPartAt);
            hooks.EndHours = Int(EndHoursAt);
            hooks.UsedAtPlace = Int(UsedAtPlaceAt);
            hooks.Type36Until = unchecked((uint)Int(Type36UntilAt));
            hooks.Companion5Due = Int(Companion5DueAt);
            hooks.WardingRead = f[WardingAt] != 0;
            hooks.Item94Taken = f[Item94At] != 0;
            TakeLocks(g, f, hooks);
            g.HeldBonus = f[HeldBonusAt];
            for (int i = 0; i < Counters.Length; i++) kept.Off[i] = Int(Counters[i].At) - Count(g, i);
            for (int i = Layout.Charges; i < g.ItemCharges.Length; i++)
                g.ItemCharges[i] = i - Layout.Charges < f[FreeAt] ? f[FreeAt + 1 + i - Layout.Charges] : g.Items.StartCharges[i];
        }

        internal static int Difficulty(SaveGame save) => Math.Max(0, Math.Min(3, MenzoSaves.Int(save.Front, DifficultyAt, 4)));

        /// <summary>What the entry of the level sets anew: the party's height, on the floor where there is one row of walls, and the push it was in.</summary>
        [PortedFrom("prophet-code2", "0x00017ff4, 0x00034304")]
        internal static void TakePlace(GameState g, SaveGame save, ProphetHooks hooks)
        {
            int Int(int at) => MenzoSaves.Int(save.Front, at, 4);
            g.PartyHeight = g.Here == null || ProphetDesert.OneRow(g) ? g.Numbers.HeightOnFloor : Math.Clamp(Int(HeightAt), MenzoHeight.Floor, MenzoHeight.Highest);
            hooks.PushAngle = Int(PushAngleAt);
            hooks.PushLeft = Int(PushesAt) != 0 ? Int(PushLeftAt) : 0;
        }
    }
}
