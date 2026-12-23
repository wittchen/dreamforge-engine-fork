// SPDX-License-Identifier: GPL-3.0-only
// NPC types (NPCS.DAT), docs/formats/types.md: u32 count, then fixed-size records. Where the fields sit differs
// between the games; the game hands the reader a NpcTypeLayout. The default is M and P (0x58-byte records: shape
// base 0x14, height 0x16, radius 0x18, views 0x1A, frames 0x1B). The fields of drawing, moving and combat the layout names are read.
using System;
using System.IO;
using System.Text;
using DreamForge.Core;

namespace DreamForge.Formats
{
    /// <summary>
    /// Where the fields of an NPC type record sit. The defaults are M and P; a field at -1 is not in the record and
    /// reads as 0 (or null).
    /// </summary>
    public sealed class NpcTypeLayout
    {
        public int RecordSize = 0x58;
        public int ShapeBaseAt = 0x14, HeightAt = 0x16, RadiusAt = 0x18, ViewsAt = 0x1A, FramesAt = 0x1B;
        /// <summary>World steps between two animation or action steps (M: clock ticks), <see cref="WaitSize"/> bytes (S: s16; M: u8).</summary>
        public int WaitAt = -1, WaitSize = 2;
        /// <summary>u8 x 8: the idle frame sequence, read only when the flag word says the type has one.</summary>
        public int SequenceAt = -1;
        /// <summary>u32: the flag word a new monster of this type starts with.</summary>
        public int FlagsAt = -1;
        /// <summary>u8: hit dice, the d8 a new monster rolls for its hit points.</summary>
        public int HitDiceAt = -1;
        /// <summary>u8: how the type moves; <see cref="OpensDoorsBit"/> it opens closed doors in its way, <see cref="GhostBit"/> it passes doors and fixtures.</summary>
        public int MoveBitsAt = -1;
        /// <summary>The byte with eight more of those bits (P), from bit 8 on; -1 none.</summary>
        public int MoreMoveBitsAt = -1;
        /// <summary>The bits of that byte: the type opens doors, the type is a ghost (S, M; P: 4 and 8).</summary>
        public int OpensDoorsBit = 0x40, GhostBit = 0x80;
        /// <summary>The bit there of an undead type, in a layout without <see cref="KindFlagsAt"/>; 0: none (P: 0x200).</summary>
        public int UndeadBit;

        // The fields of combat and of the draw list (S: revenloft-re include/records.h, struct monster_type +0x1a to +0x44).
        /// <summary>u8: pictures of the attack states (unk_1a); u8: light it gives the view columns; u8: flee threshold, also the pictures of state 3.</summary>
        public int AttackPicturesAt = -1, LightAt = -1, FleeAt = -1;
        /// <summary>u8 x 3: the attack dice, count, sides and the sum added.</summary>
        public int AttackDiceAt = -1;
        /// <summary>s8: armour class; u8: to-hit value; experience awarded for its death, <see cref="XpSize"/> bytes (S: u16; M: u32).</summary>
        public int ArmourClassAt = -1, ToHitAt = -1, XpAt = -1, XpSize = 2;
        /// <summary>
        /// M: u8 the number of attacks; u16 the first one's flags; the
        /// second one's record (<see cref="NpcAttack"/>, laid out as the first from its dice on).
        /// </summary>
        public int AttacksAt = -1, AttackFlagsAt = -1, SecondAttackAt = -1;
        /// <summary>u16: half the reach of the first attack; u8: the picture it strikes in (M).</summary>
        public int AttackReachAt = -1, AttackStrikeAt = -1;
        /// <summary>u32: the resistance word (M).</summary>
        public int ResistanceAt = -1;
        /// <summary>u16: added to the shade index of its picture (named lift in revenloft-re, shade_add in the C reference).</summary>
        public int ShadeAt = -1;
        /// <summary>u16 x 4: the step length per frame (where the type has no frame sequence there).</summary>
        public int StepsAt = -1;
        /// <summary>u32: the immunity word (MTYPE_WORD_31: blunt 0x8000, edged 0x4000, magic 0x20000 and 0x40000).</summary>
        public int ImmunityAt = -1;
        /// <summary>u32: the attack word (MTYPE_WORD_39: bit 0 poison, bit 5 paralysis; bits 6 and 7 (0x40, 0x80) the door and ghost bits).</summary>
        public int AttackBitsAt = -1;
        /// <summary>u32: the kind flags (flags: 2 level drain, 4 strength drain, 0x10 disease, 0x20 undead).</summary>
        public int KindFlagsAt = -1;
        /// <summary>u16: the growl sound; u16 x 3: the sounds of its attack, its hurt and its death.</summary>
        public int GrowlAt = -1, SoundsAt = -1;

        public const int SequenceLength = 8;
    }

    /// <summary>
    /// One of a figure type's attacks in M's record: u8 dice, sides and sum added, u16 flags, u8 pictures, u16 half its
    /// reach (1/65536 of a cell), u8 the picture it strikes in (nine bytes; byte 4 is not read).
    /// </summary>
    public sealed class NpcAttack
    {
        /// <summary>The flags of an attack: it petrifies, paralyses, poisons, corrodes; from afar with a bolt of lightning (4) or a ball of fire (8).</summary>
        public const int Petrifies = 0x01, Paralyses = 0x02, Lightning = 0x04, Fire = 0x08, Poisons = 0x20, Corrodes = 0x40;
        /// <summary>The flags of an attack from afar.</summary>
        public const int Ranged = Lightning | Fire;
        public int Count, Sides, Add, Flags, Pictures;
        /// <summary>Half its reach (16.16) and the picture it strikes in.</summary>
        public int HalfReach, StrikePicture;
    }

    public sealed class NpcType
    {
        public int Index;
        public string Name;
        public int ShapeBase, Height, Radius, Views;
        /// <summary>Animation frames (M: walk frames; S: idle frames, documented in revenloft-re as frames).</summary>
        public int Frames;
        /// <summary>World steps between two animation or action steps (0 where the layout has no such field).</summary>
        public int Wait;
        /// <summary>The flag word a new monster starts with (0 where the layout has none).</summary>
        public int Flags;
        /// <summary>Hit dice (<see cref="NpcTypeLayout.HitDiceAt"/>); the bits of <see cref="NpcTypeLayout.MoveBitsAt"/>.</summary>
        public int HitDice, MoveBits;
        /// <summary>Idle frame sequence (8 bytes) when the type has one: frame f shows picture row Sequence[f]; else null.</summary>
        public byte[] Sequence;

        // Combat and the draw list (0 where the layout has no such field; NpcTypeLayout names them).
        public int AttackPictures, Light, Flee;
        public int AttackCount, AttackSides, AttackAdd;
        public int ArmourClass, ToHit, Xp, Shade;
        /// <summary>M: the number of attacks, the first one's flags, and the second attack.</summary>
        public int Attacks, AttackFlags;
        /// <summary>M: half the reach of the first attack (16.16) and the picture it strikes in.</summary>
        public int AttackHalfReach, AttackStrikePicture;
        public NpcAttack SecondAttack = new NpcAttack();
        public int Resistance;
        /// <summary>The step length per frame (four values; all 0 where the layout has none).</summary>
        public int[] Steps = new int[4];
        public int Immunity, AttackBits, KindFlags;
        public int Growl, AttackSound, HurtSound, DeathSound;

        // Bits of the flag word (revenloft-re include/records.h, struct monster +0x08 and +0x0b).
        const int SlowBit = 0x80, AmbientBit = 0x04 << 24, SequenceBit = 0x08 << 24, AiBits = 0x30 << 24, ErraticBit = 0x40 << 24;

        /// <summary>Walks about (ai or erratic): the original moves it with mon_move.</summary>
        [PortedFrom("revenloft-re", "src/game/monster/monster.c", "world_step")]
        public bool Moves => (Flags & (AiBits | ErraticBit)) != 0;
        /// <summary>Flutters about (bats, rats, crows): the original moves it with mon_move_ambient.</summary>
        [PortedFrom("revenloft-re", "include/records.h", "struct monster.ambient")]
        public bool Ambient => (Flags & AmbientBit) != 0;
        /// <summary>Waits three times as long between steps (MONSTER_SLOW).</summary>
        [PortedFrom("revenloft-re", "include/codes.h", "MONSTER_SLOW")]
        public bool Slow => (Flags & SlowBit) != 0;
        /// <summary>The flag word says the type has an idle frame sequence (has_frame_table).</summary>
        public bool HasSequence => (Flags & SequenceBit) != 0;
    }

    public sealed class NpcTypes
    {
        /// <summary>Record size of the default layout (M, P).</summary>
        public const int RecordSize = 0x58;

        readonly NpcType[] types;
        public int Count => types.Length;

        NpcTypes(NpcType[] t) { types = t; }

        public NpcType this[int i] => i >= 0 && i < types.Length ? types[i] : null;

        /// <param name="layout">The game's record layout; null = M and P.</param>
        public static NpcTypes Open(string path, NpcTypeLayout layout = null) => Parse(File.ReadAllBytes(path), layout);

        /// <param name="layout">The game's record layout; null = M and P.</param>
        [PortedFrom("revenloft-re", "src/res/gamedata.c", "res_load_monster_types")]
        public static NpcTypes Parse(byte[] b, NpcTypeLayout layout = null)
        {
            var l = layout ?? new NpcTypeLayout();
            if (b.Length < 4) throw new InvalidDataException("NPCS.DAT: too short");
            int n = BitConverter.ToInt32(b, 0);
            if (n < 0 || 4 + (long)n * l.RecordSize > b.Length)
                throw new InvalidDataException($"NPCS.DAT: {n} records of 0x{l.RecordSize:X} bytes don't fit in {b.Length} bytes");
            var t = new NpcType[n];
            for (int i = 0; i < n; i++)
            {
                int o = 4 + i * l.RecordSize;
                int len = 0;
                while (len < 20 && b[o + len] != 0) len++;
                var type = new NpcType
                {
                    Index = i,
                    Name = Encoding.GetEncoding(28591).GetString(b, o, len),   // Latin-1
                    ShapeBase = U16(b, o, l.ShapeBaseAt),
                    Height = U16(b, o, l.HeightAt),
                    Radius = U16(b, o, l.RadiusAt),
                    Views = U8(b, o, l.ViewsAt),
                    Frames = U8(b, o, l.FramesAt),
                    Wait = l.WaitSize == 1 ? U8(b, o, l.WaitAt) : (short)U16(b, o, l.WaitAt),
                    Flags = l.FlagsAt < 0 ? 0 : BitConverter.ToInt32(b, o + l.FlagsAt),
                    HitDice = U8(b, o, l.HitDiceAt),
                    MoveBits = U8(b, o, l.MoveBitsAt) | (l.MoreMoveBitsAt < 0 ? 0 : U8(b, o, l.MoreMoveBitsAt) << 8),
                    AttackPictures = U8(b, o, l.AttackPicturesAt),
                    Light = U8(b, o, l.LightAt),
                    Flee = U8(b, o, l.FleeAt),
                    AttackCount = U8(b, o, l.AttackDiceAt),
                    AttackSides = U8(b, o, l.AttackDiceAt < 0 ? -1 : l.AttackDiceAt + 1),
                    AttackAdd = U8(b, o, l.AttackDiceAt < 0 ? -1 : l.AttackDiceAt + 2),
                    ArmourClass = l.ArmourClassAt < 0 ? 0 : (sbyte)b[o + l.ArmourClassAt],
                    ToHit = U8(b, o, l.ToHitAt),
                    Xp = l.XpSize == 4 ? S32(b, o, l.XpAt) : U16(b, o, l.XpAt),
                    Shade = U16(b, o, l.ShadeAt),
                    Immunity = S32(b, o, l.ImmunityAt),
                    AttackBits = S32(b, o, l.AttackBitsAt),
                    KindFlags = S32(b, o, l.KindFlagsAt),
                    Growl = U16(b, o, l.GrowlAt),
                    AttackSound = U16(b, o, l.SoundsAt),
                    HurtSound = U16(b, o, l.SoundsAt < 0 ? -1 : l.SoundsAt + 2),
                    DeathSound = U16(b, o, l.SoundsAt < 0 ? -1 : l.SoundsAt + 4),
                    Attacks = U8(b, o, l.AttacksAt),
                    AttackFlags = U16(b, o, l.AttackFlagsAt),
                    AttackHalfReach = U16(b, o, l.AttackReachAt),
                    AttackStrikePicture = U8(b, o, l.AttackStrikeAt),
                    Resistance = S32(b, o, l.ResistanceAt),
                };
                int second = l.SecondAttackAt;
                if (second >= 0)
                    type.SecondAttack = new NpcAttack
                    {
                        Count = U8(b, o, second), Sides = U8(b, o, second + 1), Add = U8(b, o, second + 2), Flags = U16(b, o, second + 3),
                        Pictures = U8(b, o, second + 5), HalfReach = U16(b, o, second + 6), StrikePicture = U8(b, o, second + 8),
                    };
                for (int k = 0; k < type.Steps.Length; k++) type.Steps[k] = U16(b, o, l.StepsAt < 0 ? -1 : l.StepsAt + 2 * k);
                if (l.SequenceAt >= 0 && type.HasSequence)
                {
                    type.Sequence = new byte[NpcTypeLayout.SequenceLength];
                    Array.Copy(b, o + l.SequenceAt, type.Sequence, 0, NpcTypeLayout.SequenceLength);
                }
                t[i] = type;
            }
            return new NpcTypes(t);
        }

        static int U8(byte[] b, int o, int at) => at < 0 ? 0 : b[o + at];
        static int U16(byte[] b, int o, int at) => at < 0 ? 0 : b[o + at] | b[o + at + 1] << 8;
        static int S32(byte[] b, int o, int at) => at < 0 ? 0 : BitConverter.ToInt32(b, o + at);
    }
}
