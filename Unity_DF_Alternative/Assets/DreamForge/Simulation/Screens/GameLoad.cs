// SPDX-License-Identifier: GPL-3.0-only
// Loading a saved game (revenloft-re src/game/save/save.c, save_screen_load): the one place the title's "continue" and,
// when the save screen comes, the game menu's load call, with the answer whether a game was loaded.
using System.Collections.Generic;
using DreamForge.Core;

namespace DreamForge.Simulation
{
    public static class GameLoad
    {
        /// <summary>
        /// Lets the player load a saved game; <paramref name="loaded"/> gets 1 when a game was loaded into the state, 0 when
        /// none was (the list closed). The original's save_screen_load answers the other way round (0 loaded, 1 not).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/save/save.c", "save_screen_load")]
        [NotOriginal(NotOriginalKind.Placeholder, "the presentation's list of saves (GameState.LoadRequested) stands in for the save screen; a save loaded there starts the game anew from it " +
                                                  "(SimulationHost.Begin), so this sequence goes on only when the list closed without a load and answers 0")]
        [NotOriginal(NotOriginalKind.Addition, "the answer is 1 for a game loaded, where save_screen_load returns 0")]
        public static IEnumerable<Request> Run(GameState g, Out<int> loaded)
        {
            g.Screen.ClosePage();
            g.LoadRequested = true;
            while (g.LoadRequested) yield return Request.Frame(1);
            loaded.Value = 0;
        }
    }
}
