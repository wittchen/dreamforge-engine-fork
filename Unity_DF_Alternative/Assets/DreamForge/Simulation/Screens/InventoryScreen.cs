// SPDX-License-Identifier: GPL-3.0-only
// The inventory screen (revenloft-re src/game/ui/inventory.c): four member columns with paper doll and pack grid or
// character sheet, drawn into the whole-screen layer, its clicks taken while the world stands. A sequence: it waits
// for clicks in the middle of its functions (docs/architecture.md, "Control flow").
using System.Collections.Generic;
using DreamForge.Core;

namespace DreamForge.Simulation
{
    public static class InventoryScreen
    {
        /// <summary>The inventory screen's loop: shows it, takes its clicks and keys until the player leaves it.</summary>
        [PortedFrom("revenloft-re", "src/game/ui/inventory.c", "inventory_loop")]
        [NotOriginal(NotOriginalKind.Placeholder, "the inventory screen is not ported yet: it returns at once")]
        public static IEnumerable<Request> Run(GameState g) { yield break; }

        /// <summary>A click with buttons <paramref name="mode"/> at (<paramref name="x"/>, <paramref name="y"/>) on the inventory screen.</summary>
        [PortedFrom("revenloft-re", "src/game/ui/inventory.c", "inventory_panel_click")]
        [NotOriginal(NotOriginalKind.Placeholder, "the inventory screen is not ported yet: the click does nothing")]
        public static IEnumerable<Request> Click(GameState g, int x, int y, int mode) { yield break; }
    }
}
