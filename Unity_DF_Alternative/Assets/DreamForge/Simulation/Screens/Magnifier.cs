// SPDX-License-Identifier: GPL-3.0-only
// The magnifying glass over a letter (revenloft-re src/game/items/use.c ui_magnifier_run): the lens follows the pointer
// until a click.
using System.Collections.Generic;
using DreamForge.Core;

namespace DreamForge.Simulation
{
    public static class Magnifier
    {
        /// <summary>The lens follows the pointer until a click.</summary>
        [PortedFrom("revenloft-re", "src/game/items/use.c", "ui_magnifier_run")]
        [NotOriginal(NotOriginalKind.Placeholder, "the magnifier is not ported yet: it returns at once")]
        public static IEnumerable<Request> Run(GameState g) { yield break; }
    }
}
