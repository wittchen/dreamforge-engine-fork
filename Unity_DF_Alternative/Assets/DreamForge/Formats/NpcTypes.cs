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
        /// <summary>s16: world steps between two animation or action steps.</summary>
        public int WaitAt = -1;
        /// <summary>u8 x 8: the idle frame sequence, read only when the flag word says the type has one.</summary>
        public int SequenceAt = -1;
        /// <summary>u32: the flag word a new monster of this type starts with.</summary>
        public int FlagsAt = -1;
        /// <summary>u8: hit dice, the d8 a new monster rolls for its hit points.</summary>
        public int HitDiceAt = -1;
        /// <summary>u8: bit 6 the type opens closed doors in its way, bit 7 it passes doors and fixtures (a ghost).</summary>
        public int MoveBitsAt = -1;

        // The fields of combat and of the draw list (S: revenloft-re include/records.h, struct monster_type +0x1a to +0x44).
        /// <summary>u8: pictures of the attack states (unk_1a); u8: light it gives the view columns; u8: flee threshold, also the pictures of state 3.</summary>
        public int AttackPicturesAt = -1, LightAt = -1, FleeAt = -1;
        /// <summary>u8 x 3: the attack dice, count, sides and the sum added.</summary>
        public int AttackDiceAt = -1;
        /// <summary>s8: armour class; u8: to-hit value; u16: experience awarded for its death.</summary>
        public int ArmourClassAt = -1, ToHitAt = -1, XpAt = -1;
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
                    Wait = (short)U16(b, o, l.WaitAt),
                    Flags = l.FlagsAt < 0 ? 0 : BitConverter.ToInt32(b, o + l.FlagsAt),
                    HitDice = U8(b, o, l.HitDiceAt),
                    MoveBits = U8(b, o, l.MoveBitsAt),
                    AttackPictures = U8(b, o, l.AttackPicturesAt),
                    Light = U8(b, o, l.LightAt),
                    Flee = U8(b, o, l.FleeAt),
                    AttackCount = U8(b, o, l.AttackDiceAt),
                    AttackSides = U8(b, o, l.AttackDiceAt < 0 ? -1 : l.AttackDiceAt + 1),
                    AttackAdd = U8(b, o, l.AttackDiceAt < 0 ? -1 : l.AttackDiceAt + 2),
                    ArmourClass = l.ArmourClassAt < 0 ? 0 : (sbyte)b[o + l.ArmourClassAt],
                    ToHit = U8(b, o, l.ToHitAt),
                    Xp = U16(b, o, l.XpAt),
                    Shade = U16(b, o, l.ShadeAt),
                    Immunity = S32(b, o, l.ImmunityAt),
                    AttackBits = S32(b, o, l.AttackBitsAt),
                    KindFlags = S32(b, o, l.KindFlagsAt),
                    Growl = U16(b, o, l.GrowlAt),
                    AttackSound = U16(b, o, l.SoundsAt),
                    HurtSound = U16(b, o, l.SoundsAt < 0 ? -1 : l.SoundsAt + 2),
                    DeathSound = U16(b, o, l.SoundsAt < 0 ? -1 : l.SoundsAt + 4),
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
