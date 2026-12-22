// SPDX-License-Identifier: GPL-3.0-only
// Item types (OBJECTS.DAT), docs/formats/types.md: u32 count, then 0x41-byte records. Name (char[40]) at 0x00,
// shape base (u16) at 0x28, views (u8) at 0x2A, inventory icon (u16) at 0x2D, kind (u8) at 0x2F; the other fields as
// revenloft-re include/records.h (struct item_type) names them.
using DreamForge.Core;
using System;
using System.IO;
using System.Text;

namespace DreamForge.Formats
{
    public sealed class ItemType
    {
        public int Index;
        public string Name;
        public int ShapeBase, Views, Icon, Kind;
        /// <summary>+0x34, s8: armour class change when worn (INFERRED, see docs/formats/types.md).</summary>
        public int ArmourClass;
        /// <summary>+0x37: magic plus (documented).</summary>
        public int MagicPlus;
        /// <summary>+0x30, u8: weight in half-pounds. OBSERVED: the original's message bar shows half this value
        /// (long sword 8 -> "WEIGHT:4", mace 20 -> 10, mage scroll 1 -> 0.5).</summary>
        public int Weight;
        /// <summary>+0x35, u8: the whole byte of <see cref="Grip"/> (bits 0-1, 2 = two-handed: quarterstaff, two-handed
        /// sword, halberd, composite bow, javelin of lightning) and <see cref="Speed"/> (bits 2-5).</summary>
        public int Hands;
        /// <summary>+0x38, u8: number of damage dice; non-zero on weapons.</summary>
        public int DamageDice;
        /// <summary>+0x2B, u8: the light the item gives.</summary>
        public int Light;
        /// <summary>+0x31, s8: the container type (class 1) or the charges slot (a charged item).</summary>
        public int Sub;
        /// <summary>+0x32, s16: non-zero for a magic item.</summary>
        public int Magic;
        /// <summary>Bits 0-1 of the u16 at +0x35: grip, 2 = two-handed (the original reads <see cref="Hands"/>'s low bits).</summary>
        public int Grip;
        /// <summary>Bits 2-5 of the u16 at +0x35: speed, ticks between blows / 9.</summary>
        public int Speed;
        /// <summary>+0x36, u8: the speed in the second game's data, ticks between blows / 9 (menzo-code2 0x0003a720); there the byte at +0x35 is the grip alone.</summary>
        public int SpeedByte;
        /// <summary>+0x39, +0x3A: damage sides and add (damage = <see cref="DamageDice"/> d sides + add).</summary>
        public int DamageSides, DamageAdd;
        /// <summary>+0x3B..+0x3D: damage against large targets: dice, sides, add.</summary>
        public int LargeDice, LargeSides, LargeAdd;

        /// <summary>+0x34 as the original names it: the armour class bonus (shown negated).</summary>
        public int AcBonus => ArmourClass;
        /// <summary>+0x37 as the original names it: the enchantment.</summary>
        public int Enchantment => MagicPlus;
    }

    public sealed class ItemTypes
    {
        public const int RecordSize = 0x41;

        /// <summary>
        /// INFERRED from data, not in docs: kind 12 is a key. All 18 items of kind 12 in M are named "... KEY",
        /// and every lock's key item (record byte 0x06) is one of them.
        /// </summary>
        public const int KeyKind = 12;

        readonly ItemType[] types;
        public int Count => types.Length;

        ItemTypes(ItemType[] t) { types = t; }

        public ItemType this[int i] => i >= 0 && i < types.Length ? types[i] : null;

        public string Name(int i) => this[i]?.Name ?? $"item {i}";

        public static ItemTypes Open(string path) => Parse(File.ReadAllBytes(path));

        [PortedFrom("revenloft-re", "include/records.h", "struct item_type")]
        public static ItemTypes Parse(byte[] b)
        {
            if (b.Length < 4) throw new InvalidDataException("OBJECTS.DAT: too short");
            int n = BitConverter.ToInt32(b, 0);
            if (n < 0 || 4 + (long)n * RecordSize > b.Length)
                throw new InvalidDataException($"OBJECTS.DAT: {n} records don't fit in {b.Length} bytes");
            var t = new ItemType[n];
            for (int i = 0; i < n; i++)
            {
                int o = 4 + i * RecordSize;
                int len = 0;
                while (len < 40 && b[o + len] != 0) len++;
                t[i] = new ItemType
                {
                    Index = i,
                    Name = Encoding.GetEncoding(28591).GetString(b, o, len),   // Latin-1
                    ShapeBase = b[o + 0x28] | b[o + 0x29] << 8,
                    Views = b[o + 0x2A],
                    Icon = b[o + 0x2D] | b[o + 0x2E] << 8,
                    Kind = b[o + 0x2F],
                    ArmourClass = (sbyte)b[o + 0x34],
                    MagicPlus = b[o + 0x37],
                    Weight = b[o + 0x30],
                    Hands = b[o + 0x35],
                    DamageDice = b[o + 0x38],
                    Light = b[o + 0x2B],
                    Sub = (sbyte)b[o + 0x31],
                    Magic = (short)(b[o + 0x32] | b[o + 0x33] << 8),
                    Grip = b[o + 0x35] & 3,
                    Speed = b[o + 0x35] >> 2 & 0xF,
                    SpeedByte = b[o + 0x36],
                    DamageSides = b[o + 0x39],
                    DamageAdd = b[o + 0x3A],
                    LargeDice = b[o + 0x3B],
                    LargeSides = b[o + 0x3C],
                    LargeAdd = b[o + 0x3D],
                };
            }
            return new ItemTypes(t);
        }
    }
}
