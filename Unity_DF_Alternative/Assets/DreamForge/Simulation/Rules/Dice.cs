// SPDX-License-Identifier: GPL-3.0-only
// The game's dice roll (revenloft-re src/core/dice.c, the CODE.2 copy).
using DreamForge.Core;

namespace DreamForge.Simulation
{
    public static class Dice
    {
        /// <summary>
        /// Rolls <paramref name="n"/> dice of <paramref name="d"/> sides from the original's generator (each
        /// rand * d >> 15, plus 1, plus <paramref name="perDie"/>), adds <paramref name="bonus"/>; at least 1.
        /// </summary>
        [PortedFrom("revenloft-re", "src/core/dice.c", "dice_roll")]
        public static int Roll(OriginalRandom random, int n, int d, int perDie, int bonus)
        {
            int t = 0;
            for (int k = 0; k < n; k++)
            {
                t += (int)((uint)random.Next() * (uint)d >> 15) + 1;
                t += perDie;
            }
            t += bonus;
            return t < 1 ? 1 : t;
        }
    }
}
