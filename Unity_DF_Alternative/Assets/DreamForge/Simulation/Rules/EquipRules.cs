// SPDX-License-Identifier: GPL-3.0-only

namespace DreamForge.Simulation
{
    /// <summary>
    /// The numbers of a character's equipment slots (save record order from 0x58; the neck is likely), of the item kinds
    /// (OBJECTS.DAT +0x2F) and of the classes (docs/formats/types.md, "Equipping"). Who may wear and wield what is decided
    /// by <see cref="ItemRules"/>, <see cref="HandRules"/> and <see cref="PartyInventory"/>.
    /// </summary>
    public static class EquipRules
    {
        public const int Ring1 = 12, Ring2 = 13, RightHand = 14, LeftHand = 15, Body = 16, Head = 17, Neck = 18, Shoulder = 19, Wrists = 20;
        public const int KindShield = 2, KindHelm = 3, KindArmour = 4, KindRing = 5, KindNecklace = 6, KindWrists = 7, KindCloak = 8, KindBlunt = 9;
        public const int ClassFighter = 0, ClassPaladin = 1, ClassRanger = 2, ClassCleric = 3, ClassMage = 4, ClassThief = 5;
    }
}
