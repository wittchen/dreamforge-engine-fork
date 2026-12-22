// SPDX-License-Identifier: GPL-3.0-only
// Menzoberranzan: its life records in a save, a place of 16 bytes and a state of 0x2E (figures) or 0x24 bytes (docs/formats/
// levels.md, "The work file (M)"). An object keeps its record as read; the fields the engine has are put over it, so what
// the engine does not know yet goes back unchanged. The two pointers in the place are the original's own and worked out
// anew by it when it reads.
using System;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    [PortedFrom("menzo-code2", "0x0002d068, 0x0002ce24, 0x0002cc14, 0x00017664")]
    public sealed class MenzoRecords : LifeRecords
    {
        /// <summary>The bytes of a place, and of a whole figure and a whole other record.</summary>
        public const int PlaceSize = 0x10, FigureSize = PlaceSize + 0x2E, OtherSize = PlaceSize + 0x24;

        // Where the fields lie: first those of every state, then a figure's, then the others'.
        const int AngleAt = PlaceSize, CellAt = AngleAt + 2, TypeAt = AngleAt + 4, FrameAt = AngleAt + 6, ActsAt = AngleAt + 8, BitsAt = AngleAt + 0xC, HeightAt = AngleAt + 0x12;
        const int FlagsAt = AngleAt + 0xE, TurnedAt = AngleAt + 0x14, SlowAt = AngleAt + 0x18, HeldAt = AngleAt + 0x1C, ParalysedAt = AngleAt + 0x20,
                  StateAt = AngleAt + 0x24, HitPointsAt = AngleAt + 0x26, CarriedAt = AngleAt + 0x28;
        const int RangeAt = AngleAt + 0xE, OffsetAt = AngleAt + 0x20;

        /// <summary>The height of what stands on the floor and of an item lying there; smaller is higher.</summary>
        const int Floor = 0xD4, ItemFloor = 0x114;
        const int FlyingBit = 1, IdentifiedBit = 2, WayOutBit = 4, OwnerShift = 5;
        /// <summary>The bit half of the fixtures of some types get at random as their level is read.</summary>
        const int RandomBit = 0x10;

        public override int SizeOf(LifeKind kind) => kind == LifeKind.Figure ? FigureSize : OtherSize;

        public override PlacedObject Read(LifeKind kind, byte[] b, int o)
        {
            var raw = new byte[SizeOf(kind)];
            Array.Copy(b, o, raw, 0, raw.Length);
            int angle = S16(raw, AngleAt);
            var p = new PlacedObject
            {
                Record = raw, Col = S32(raw, 0), Row = S32(raw, 4), Cell = U16(raw, CellAt), Type = U16(raw, TypeAt),
                Raise = (kind == LifeKind.FloorItem ? ItemFloor : Floor) - S16(raw, HeightAt),
            };
            int bits = raw[BitsAt];
            switch (kind)
            {
                case LifeKind.Figure:
                    p.Face = FaceOf(angle);
                    p.Flags = S32(raw, FlagsAt);
                    p.Hp = S16(raw, HitPointsAt);
                    p.Walk = new FigureWalkState
                    {
                        Angle = angle, State = S16(raw, StateAt), Frame = S16(raw, FrameAt), ActsAt = (uint)S32(raw, ActsAt), StepsLeft = bits & 0xF,
                        TurnedUntil = (uint)S32(raw, TurnedAt), SlowUntil = (uint)S32(raw, SlowAt), HeldUntil = (uint)S32(raw, HeldAt), ParalysedUntil = (uint)S32(raw, ParalysedAt),
                    };
                    for (int i = 0; i < p.Walk.Carried.Length; i++) p.Walk.Carried[i] = S16(raw, CarriedAt + 2 * i);
                    break;
                case LifeKind.Fixture:
                    p.Face = FaceOf(angle);
                    p.Frame = S16(raw, FrameAt);
                    break;
                default:
                    p.Direction = angle;
                    p.Face = FaceOf(angle);
                    p.Count = S32(raw, RangeAt);
                    p.Flying = (bits & FlyingBit) != 0;
                    p.Identified = (bits & IdentifiedBit) != 0;
                    p.Top = (bits & WayOutBit) != 0 ? 1 : 0;
                    p.Owner = bits >> OwnerShift;
                    if (kind == LifeKind.Missile) p.Frame = S16(raw, FrameAt);
                    break;
            }
            return p;
        }

        public override void Write(LifeKind kind, PlacedObject p, byte[] b, int o)
        {
            var raw = p.Record ?? new byte[SizeOf(kind)];
            var q = (byte[])raw.Clone();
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
                    q[BitsAt] = (byte)(q[BitsAt] & 0xF0 | w.StepsLeft & 0xF);
                    Put(q, FlagsAt, p.Flags, 4);
                    Put(q, TurnedAt, (int)w.TurnedUntil, 4);
                    Put(q, SlowAt, (int)w.SlowUntil, 4);
                    Put(q, HeldAt, (int)w.HeldUntil, 4);
                    Put(q, ParalysedAt, (int)w.ParalysedUntil, 4);
                    Put(q, StateAt, w.State, 2);
                    Put(q, HitPointsAt, p.Hp, 2);
                    for (int i = 0; i < w.Carried.Length; i++) Put(q, CarriedAt + 2 * i, w.Carried[i], 2);
                    break;
                case LifeKind.Fixture:
                    if (p.Face != FaceOf(S16(q, AngleAt))) Put(q, AngleAt, AngleOf(p.Face), 2);
                    if (p.Frame != (S16(q, FrameAt) & 7)) Put(q, FrameAt, p.Frame, 2);
                    break;
                default:
                    Put(q, AngleAt, p.Direction, 2);
                    Put(q, RangeAt, p.Count, 4);
                    q[BitsAt] = (byte)(q[BitsAt] & ~(FlyingBit | IdentifiedBit | WayOutBit | 7 << OwnerShift)
                                       | (p.Flying ? FlyingBit : 0) | (p.Identified ? IdentifiedBit : 0) | (p.Top != 0 ? WayOutBit : 0) | p.Owner << OwnerShift);
                    if (kind == LifeKind.Missile && p.Frame != (S16(q, FrameAt) & 7)) Put(q, FrameAt, p.Frame, 2);
                    break;
            }
            Array.Copy(q, 0, b, o, q.Length);
        }

        /// <summary>What a record holds from the start on beyond the object: a fixture's height offset and random bit, an item's angle.</summary>
        [PortedFrom("menzo-code2", "0x0002ce24, 0x0002cc14, 0x00039480")]
        public override void Placed(GameState g, LifeKind kind, PlacedObject p, Spawn s)
        {
            if (kind == LifeKind.FloorItem) p.Direction = AngleOf(s.Facing);
            if (kind != LifeKind.Fixture) return;
            var raw = p.Record = new byte[OtherSize];
            var types = g.DrawTables?.FixtureTypes;
            int offset = types == null ? 0 : DrawScene.TypeIn(types, p.Type).HeightOffset;
            if (offset != g.Numbers.HangingOffset) Put(raw, OffsetAt, -offset, 4);
            if ((p.Type == 2 || p.Type >= 0x179 && p.Type <= 0x181) && (g.Random.Next() >> 14 & 1) != 0) raw[BitsAt] |= RandomBit;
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
