// SPDX-License-Identifier: GPL-3.0-only
// A world for the item rule tests without game data: item records made here (class, sub, weight, grip, armour value,
// enchantment), Strahd's tables of the program (numbers, dexterity and encumbrance rows) or tables made here, four
// fighters of strength 16 and dexterity 14 with empty slots, in level 3 of the test world (a dungeon on request).
using System;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;
using DreamForge.Tests.World;

namespace DreamForge.Tests.Items
{
    static class ItemWorld
    {
        public const int Count = 0x150;

        /// <summary>An item record: number, class, sub, weight (half pounds), grip, armour value, enchantment.</summary>
        public struct Def
        {
            public int Item, Kind, Sub, Weight, Grip, Ac, Ench;
            public Def(int item, int kind, int weight = 0, int sub = 0, int grip = 0, int ac = 0, int ench = 0)
            { Item = item; Kind = kind; Weight = weight; Sub = sub; Grip = grip; Ac = ac; Ench = ench; }
        }

        public static ItemTypes Types(params Def[] defs)
        {
            var b = new byte[4 + Count * ItemTypes.RecordSize];
            BitConverter.GetBytes(Count).CopyTo(b, 0);
            foreach (var d in defs)
            {
                int o = 4 + d.Item * ItemTypes.RecordSize;
                b[o + 0x2F] = (byte)d.Kind;
                b[o + 0x30] = (byte)d.Weight;
                b[o + 0x31] = (byte)d.Sub;
                b[o + 0x34] = (byte)(sbyte)d.Ac;
                b[o + 0x35] = (byte)d.Grip;
                b[o + 0x37] = (byte)d.Ench;
            }
            return ItemTypes.Parse(b);
        }

        public static GameState New(ItemTypes types, ItemTables tables = null, bool dungeon = false)
        {
            var g = TestWorld.New(lv => { if (dungeon) lv.Header.Sky = 0xFF; });
            g.ItemTypes = types;
            g.SetItemTables(tables ?? StrahdItems.Tables);
            for (int m = 0; m < GameState.PartySize; m++) g.Party[m] = Member(ItemRules.ClassFighter);
            return g;
        }

        /// <summary>A member of the given classes (level 5 each), strength 16, dexterity 14, 10 of 10 hit points, armour class 10, nothing carried.</summary>
        public static Character Member(params int[] classes)
        {
            var c = new Character { HitPoints = 10, MaxHitPoints = 10, BaseArmourClass = 10 };
            for (int k = 0; k < c.Items.Length; k++) c.Items[k] = -1;
            for (int k = 0; k < 3; k++) { c.ClassIds[k] = k < classes.Length ? classes[k] : -1; c.Levels[k] = 5; }
            int[] abilities = { 16, 14, 12, 12, 12, 12 };
            Array.Copy(abilities, c.Ability, 6);
            Array.Copy(abilities, c.BaseAbility, 6);
            return c;
        }
    }
}
