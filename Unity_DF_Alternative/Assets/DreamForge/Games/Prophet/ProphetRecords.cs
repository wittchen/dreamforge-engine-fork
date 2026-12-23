// SPDX-License-Identifier: GPL-3.0-only
// Stone Prophet: its life records in a save, a place of 16 bytes and a state of 0x32 (figures) or 0x2C bytes (docs/formats/
// levels.md, "The work file (P)"), and what the figures, fixtures and items get when a level is read for the first time.
// An object keeps its record as read; the fields the engine has are put over it, so what the engine does not know yet
// goes back unchanged. The two pointers in the place are the original's own and worked out anew by it when it reads.
using System;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    [PortedFrom("prophet-code2", "0x00031db0, 0x00034304, 0x00017a78, 0x00017ff4")]
    public sealed class ProphetRecords : LifeRecords
    {
        /// <summary>The bytes of a place, and of a whole figure and a whole other record.</summary>
        public const int PlaceSize = 0x10, FigureSize = PlaceSize + 0x32, OtherSize = PlaceSize + 0x2C;

        // Where the fields lie: first those of every state, then a figure's, a fixture's, an item's and a missile's.
        const int AngleAt = PlaceSize, CellAt = AngleAt + 2, TypeAt = AngleAt + 4, FrameAt = AngleAt + 6, ActsAt = AngleAt + 8, BitsAt = AngleAt + 0xC, HeightAt = AngleAt + 0x12;
        const int FlagsAt = AngleAt + 0xE, TurnedAt = AngleAt + 0x14, SlowAt = AngleAt + 0x18, HeldAt = AngleAt + 0x1C, ParalysedAt = AngleAt + 0x20, PoisonedAt = AngleAt + 0x24,
                  StateAt = AngleAt + 0x28, HitPointsAt = AngleAt + 0x2A, CarriedAt = AngleAt + 0x2C;
        const int OffsetAt = AngleAt + 0x20, HoldsAt = AngleAt + 0x28;
        const int RangeAt = AngleAt + 0xE, EndsAt = AngleAt + 0x14;
        /// <summary>
        /// Bytes of a missile's record the program neither sets nor reads, only keeps (what its memory was filled with, or 0):
        /// here lies who sent a bite (<see cref="PlacedObject.Sender"/>), under the mark that tells it from those.
        /// </summary>
        const int SenderAt = AngleAt + 0x18, SenderBits = 0xFFFFFF, SenderMark = 0x5D000000;

        /// <summary>The height of what stands on the floor and of an item lying there; smaller is higher.</summary>
        const int Floor = 0xD4, ItemFloor = 0x114;
        const int StirredBit = 0x10, FlyingBit = 1, IdentifiedBit = 2, WayOutBit = 4, TrapBit = 0x10, OwnerShift = 5;
        /// <summary>The bit half of the fixtures of some types get at random. Nothing in the program reads it; it is kept for the save.</summary>
        const int RandomBit = 0x10;
        /// <summary>The fixture that speaks has spoken (<see cref="ProphetVoice"/>).</summary>
        internal const int SpokenBit = 1;

        public override int SizeOf(LifeKind kind) => kind == LifeKind.Figure ? FigureSize : OtherSize;

        public override PlacedObject Read(LifeKind kind, byte[] b, int o)
        {
            var raw = new byte[SizeOf(kind)];
            Array.Copy(b, o, raw, 0, raw.Length);
            int angle = S16(raw, AngleAt), bits = raw[BitsAt];
            var p = new PlacedObject
            {
                Record = raw, Col = S32(raw, 0), Row = S32(raw, 4), Cell = U16(raw, CellAt), Type = U16(raw, TypeAt), Face = FaceOf(angle),
                Raise = (kind == LifeKind.FloorItem ? ItemFloor : Floor) - S16(raw, HeightAt),
            };
            if (kind == LifeKind.Figure)
            {
                p.Flags = S32(raw, FlagsAt);
                p.Hp = S16(raw, HitPointsAt);
                p.Walk = new FigureWalkState
                {
                    Angle = angle, State = S16(raw, StateAt), Frame = S16(raw, FrameAt), ActsAt = (uint)S32(raw, ActsAt), StepsLeft = bits & 0xF, Stirred = bits >> 4 != 0,
                    TurnedUntil = (uint)S32(raw, TurnedAt), SlowUntil = (uint)S32(raw, SlowAt), HeldUntil = (uint)S32(raw, HeldAt), ParalysedUntil = (uint)S32(raw, ParalysedAt),
                    PoisonedUntil = (uint)S32(raw, PoisonedAt),
                };
                for (int i = 0; i < p.Walk.Carried.Length; i++) p.Walk.Carried[i] = S16(raw, CarriedAt + 2 * i);
                return p;
            }
            if (kind != LifeKind.FloorItem) SetFrame(p, S16(raw, FrameAt));
            if (kind == LifeKind.Fixture)
            {
                p.Flags = raw[FlagsAt] & SpokenBit;
                if (Holding(p.Type)) p.Holds = new[] { S16(raw, HoldsAt), S16(raw, HoldsAt + 2) };
                return p;
            }
            p.Direction = angle;
            p.Owner = bits >> OwnerShift;
            p.Top = (bits & WayOutBit) != 0 ? 1 : 0;
            if (kind == LifeKind.Missile)
            {
                p.Count = S32(raw, EndsAt);
                int sender = S32(raw, SenderAt);
                if (p.Type == ProphetMissiles.Bite && (sender & ~SenderBits) == SenderMark) p.Sender = sender & SenderBits;
                return p;
            }
            p.Count = S32(raw, RangeAt);
            p.Flying = (bits & FlyingBit) != 0;
            p.Identified = (bits & IdentifiedBit) != 0;
            if ((bits & TrapBit) != 0) p.StateBits |= ProphetClicks.TrappedBit;
            return p;
        }

        [OriginalBug("DF-E702", "no save told which figure had sent a bite in flight, so one that struck after loading did harm alone, without its paralysis, poison or blindness",
                     "its sender is kept in bytes of its record the original saves and never uses (owner, 23 December 2026); an older save's bite does harm alone", "0x00017a78, 0x00042f70")]
        public override void Write(LifeKind kind, PlacedObject p, byte[] b, int o)
        {
            var q = p.Record != null ? (byte[])p.Record.Clone() : new byte[SizeOf(kind)];
            if (kind == LifeKind.Fixture && p.Record == null) Empty(q);
            Put(q, 0, p.Col, 4);
            Put(q, 4, p.Row, 4);
            Put(q, CellAt, p.Cell, 2);
            Put(q, TypeAt, p.Type, 2);
            Put(q, HeightAt, (kind == LifeKind.FloorItem ? ItemFloor : Floor) - p.Raise, 2);
            switch (kind)
            {
                case LifeKind.Figure:
                    var w = p.Walk ?? FigureWalkState.Facing(p.Face);
                    Put(q, AngleAt, w.Angle, 2);
                    Put(q, FrameAt, w.Frame, 2);
                    Put(q, ActsAt, (int)w.ActsAt, 4);
                    if (w.Stirred != q[BitsAt] >> 4 > 0) q[BitsAt] = (byte)(w.Stirred ? StirredBit : 0);
                    q[BitsAt] = (byte)(q[BitsAt] & 0xF0 | w.StepsLeft & 0xF);
                    Put(q, FlagsAt, p.Flags, 4);
                    Put(q, TurnedAt, (int)w.TurnedUntil, 4);
                    Put(q, SlowAt, (int)w.SlowUntil, 4);
                    Put(q, HeldAt, (int)w.HeldUntil, 4);
                    Put(q, ParalysedAt, (int)w.ParalysedUntil, 4);
                    Put(q, PoisonedAt, (int)w.PoisonedUntil, 4);
                    Put(q, StateAt, w.State, 2);
                    Put(q, HitPointsAt, p.Hp, 2);
                    for (int i = 0; i < w.Carried.Length; i++) Put(q, CarriedAt + 2 * i, w.Carried[i], 2);
                    break;
                case LifeKind.Fixture:
                    if (p.Face != FaceOf(S16(q, AngleAt))) Put(q, AngleAt, AngleOf(p.Face), 2);
                    Put(q, FrameAt, p.Frame, 2);
                    q[FlagsAt] = (byte)(q[FlagsAt] & ~SpokenBit | p.Flags & SpokenBit);
                    for (int i = 0; p.Holds != null && i < p.Holds.Length; i++) Put(q, HoldsAt + 2 * i, p.Holds[i], 2);
                    break;
                case LifeKind.Missile:
                    Put(q, AngleAt, p.Direction, 2);
                    Put(q, FrameAt, p.Frame, 2);
                    Put(q, EndsAt, p.Count, 4);
                    if (p.Type == ProphetMissiles.Bite && p.Sender != 0) Put(q, SenderAt, SenderMark | p.Sender & SenderBits, 4);
                    q[BitsAt] = (byte)(q[BitsAt] & ~(WayOutBit | 7 << OwnerShift) | (p.Top != 0 ? WayOutBit : 0) | p.Owner << OwnerShift);
                    break;
                default:
                    Put(q, AngleAt, p.Direction, 2);
                    Put(q, RangeAt, p.Count, 4);
                    q[BitsAt] = (byte)(q[BitsAt] & ~(FlyingBit | IdentifiedBit | WayOutBit | TrapBit | 7 << OwnerShift)
                                       | (p.Flying ? FlyingBit : 0) | (p.Identified ? IdentifiedBit : 0) | (p.Top != 0 ? WayOutBit : 0)
                                       | ((p.StateBits & ProphetClicks.TrappedBit) != 0 ? TrapBit : 0) | p.Owner << OwnerShift);
                    break;
            }
            Array.Copy(q, 0, b, o, q.Length);
        }

        // A picture past the seven the three bits hold: an egg has ten.
        static void SetFrame(PlacedObject p, int frame)
        {
            if (frame > 7) p.WideFrame = frame;
            else p.Frame = frame;
        }

        static bool Holding(int type) => type == ProphetClicks.Egg || type == ProphetClicks.Chest;

        // A fixture without anything inside.
        static void Empty(byte[] record)
        {
            Put(record, HoldsAt, -1, 4);
        }

        // ------------------------------------------------------------------ a level read for the first time

        /// <summary>The abilities of a type (NPCS.DAT + 0x4C) that become bits of its figures, and the bits.</summary>
        const int InvisibleAbility = 0x80, RisesAbility = 0x800;

        [PortedFrom("prophet-code2", "0x000338d4, 0x00033640, 0x00033208")]
        public override void Placed(GameState g, LifeKind kind, PlacedObject p, Spawn s)
        {
            if (kind == LifeKind.Figure)
            {
                int abilities = g.TypeNumbered(p.Type).Abilities;
                if ((abilities & InvisibleAbility) != 0) p.Flags |= ProphetFigures.InvisibleBit;
                if ((abilities & RisesAbility) != 0) p.Flags |= ProphetFigures.RisesBit;
                if ((p.Flags & g.Numbers.HitPointFlags) != 0) p.Hp = HitPoints(g, p.Type);
            }
            else if (kind == LifeKind.FloorItem) p.Direction = AngleOf(s.Facing);
            else if (kind == LifeKind.Fixture)
            {
                var raw = p.Record = new byte[OtherSize];
                Empty(raw);
                Put(raw, AngleAt, AngleOf(p.Face), 2);
                var types = g.DrawTables?.FixtureTypes;
                int offset = types == null ? 0 : DrawScene.TypeIn(types, p.Type).HeightOffset;
                if (offset != g.Numbers.HangingOffset) Put(raw, OffsetAt, -offset, 4);
                if (HasTwoLooks(p.Type) && Monsters.Below(g, 2) == 1) raw[BitsAt] |= RandomBit;
            }
        }

        static bool HasTwoLooks(int type) => type == 2 || type >= 0x151 && type <= 0x159;

        /// <summary>A new figure's hit points: its type's hit dice in d8, or 6, 7 or 8 for each die by how strong the party is.</summary>
        [PortedFrom("prophet-code2", "0x00039f08")]
        internal static int HitPoints(GameState g, int type)
        {
            int dice = g.TypeNumbered(type).HitDice, difficulty = (g.Story as ProphetHooks)?.Difficulty ?? 0;
            return difficulty == 0 ? Dice.Roll(g.Random, dice, 8, 0, 0) : dice * (5 + difficulty);
        }

        /// <summary>The level's eighths count the other way round.</summary>
        static int AngleOf(int face) => ((8 - face) & 7) * 45;
        static int FaceOf(int angle) => (8 - angle / 45) & 7;

        static int S16(byte[] b, int o) => (short)(b[o] | b[o + 1] << 8);
        static int U16(byte[] b, int o) => b[o] | b[o + 1] << 8;
        static int S32(byte[] b, int o) => BitConverter.ToInt32(b, o);

        static void Put(byte[] b, int o, int v, int bytes)
        {
            for (int i = 0; i < bytes; i++) b[o + i] = (byte)(v >> 8 * i);
        }
    }
}
