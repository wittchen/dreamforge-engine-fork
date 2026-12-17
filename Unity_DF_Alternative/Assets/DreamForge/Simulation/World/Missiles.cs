// SPDX-License-Identifier: GPL-3.0-only
// The missiles in flight (revenloft-re src/game/combat/missile.c, src/game/ui/spellpanel.c missile_step): launched by
// figures, traps, items and spells, stepped by the world step, hitting the party and the figures. GameState.Missiles
// holds them; GameState.MissileCount is kept equal to its count.
using System;
using System.Collections.Generic;

namespace DreamForge.Simulation
{
    public static class Missiles
    {
        /// <summary>At most this many missiles fly at once (MISSILE_MAX).</summary>
        public const int Max = 150;

        /// <summary>
        /// Launches a missile of type <paramref name="type"/> from (<paramref name="row"/>, <paramref name="col"/>), 16.16,
        /// heading <paramref name="angle"/> degrees, by <paramref name="caster"/> (0 to 3 a member, 4 and up a figure or
        /// trap, -1 nobody) (missile_launch). A sequence: a missile that hits at once draws a frame.
        /// </summary>
        public static IEnumerable<Request> Launch(GameState g, int type, int angle, int caster, int row, int col) => throw new NotImplementedException("scaffold: figures and missiles");
    }
}
