// SPDX-License-Identifier: GPL-3.0-only
// Stone Prophet: what the figures and fixtures get when a level is read for the first time. The addresses are the original
// program's (prophet-code2).
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    [NotOriginal(NotOriginalKind.Placeholder, "how the records lie in a save comes with the saves")]
    public sealed class ProphetRecords : LifeRecords
    {
        /// <summary>The abilities of a type (NPCS.DAT + 0x4C) that become bits of its figures, and the bits.</summary>
        const int InvisibleAbility = 0x80, RisesAbility = 0x800;

        [PortedFrom("prophet-code2", "0x000338d4")]
        public override void Placed(GameState g, LifeKind kind, PlacedObject p, Spawn s)
        {
            if (kind == LifeKind.Figure)
            {
                int abilities = g.TypeNumbered(p.Type).Abilities;
                if ((abilities & InvisibleAbility) != 0) p.Flags |= ProphetFigures.InvisibleBit;
                if ((abilities & RisesAbility) != 0) p.Flags |= ProphetFigures.RisesBit;
                if ((p.Flags & g.Numbers.HitPointFlags) != 0) p.Hp = HitPoints(g, p.Type);
            }
            else if (kind == LifeKind.Fixture && HasTwoLooks(p.Type) && Monsters.Below(g, 2) == 1) p.StateBits |= RandomBit;
        }

        /// <summary>The bit half of the fixtures of some types get at random. Nothing in the program reads it; it is kept for the save, as in M.</summary>
        internal const int RandomBit = 0x10;
        static bool HasTwoLooks(int type) => type == 2 || type >= 0x151 && type <= 0x159;

        /// <summary>A new figure's hit points: its type's hit dice in d8, or 6, 7 or 8 for each die by how strong the party is.</summary>
        [PortedFrom("prophet-code2", "0x00039f08")]
        internal static int HitPoints(GameState g, int type)
        {
            int dice = g.TypeNumbered(type).HitDice, difficulty = (g.Story as ProphetHooks)?.Difficulty ?? 0;
            return difficulty == 0 ? Dice.Roll(g.Random, dice, 8, 0, 0) : dice * (5 + difficulty);
        }
    }
}
