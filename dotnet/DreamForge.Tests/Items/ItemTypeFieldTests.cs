// SPDX-License-Identifier: GPL-3.0-only
// The fields of an OBJECTS.DAT record as revenloft-re include/records.h (struct item_type) names them, read from a
// record made here (no game data): signed sub and magic, grip and speed as bits of the u16 at +0x35.
using DreamForge.Formats;
using NUnit.Framework;

namespace DreamForge.Tests.Items
{
    public class ItemTypeFieldTests
    {
        [Test]
        public void ARecordGivesTheOriginalsFields()
        {
            var b = new byte[4 + ItemTypes.RecordSize];
            b[0] = 1;
            int o = 4;
            b[o + 0x2B] = 7;                    // light
            b[o + 0x2F] = 1;                    // class: container
            b[o + 0x31] = 0xF0;                 // sub -16
            b[o + 0x32] = 0xFE; b[o + 0x33] = 0xFF;   // magic -2
            b[o + 0x34] = 0xFD;                 // ac bonus -3
            b[o + 0x35] = 0x1E;                 // grip 2, speed 7
            b[o + 0x37] = 3;                    // enchantment
            b[o + 0x38] = 1; b[o + 0x39] = 8; b[o + 0x3A] = 2;
            b[o + 0x3B] = 3; b[o + 0x3C] = 6; b[o + 0x3D] = 1;
            var t = ItemTypes.Parse(b)[0];
            Assert.That((t.Light, t.Kind, t.Sub, t.Magic), Is.EqualTo((7, 1, -16, -2)), "(light, class, sub, magic)");
            Assert.That((t.AcBonus, t.Grip, t.Speed, t.Enchantment), Is.EqualTo((-3, 2, 7, 3)), "(ac bonus, grip, speed, enchantment)");
            Assert.That((t.DamageDice, t.DamageSides, t.DamageAdd), Is.EqualTo((1, 8, 2)), "damage");
            Assert.That((t.LargeDice, t.LargeSides, t.LargeAdd), Is.EqualTo((3, 6, 1)), "damage against large");
        }
    }
}
