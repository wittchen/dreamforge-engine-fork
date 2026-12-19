// SPDX-License-Identifier: GPL-3.0-only
// The title's load (revenloft-re src/game/ui/frontend.c, front_title_menu, entry 1): the game's load screen
// (SaveScreens.Load, save_screen_load), with the answer whether a game was loaded.
using System.Collections.Generic;
using DreamForge.Core;

namespace DreamForge.Simulation
{
    public static class GameLoad
    {
        /// <summary>
        /// Lets the player load a saved game from the title: the game's load screen on the state's slots
        /// (<see cref="SaveScreens.Load"/> with <see cref="GameState.SaveScreen"/> and <see cref="GameState.SaveStore"/>).
        /// <paramref name="loaded"/> gets 1 when a slot was loaded into the state, 0 when none was: the right button, or a
        /// slot without a readable save, after which the title comes again without a message, as in the original. The
        /// screen stays open; the title closes it or draws itself over it.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/ui/frontend.c", "front_title_menu")]
        [NotOriginal(NotOriginalKind.Addition, "the answer is 1 for a game loaded, where save_screen_load returns 0")]
        [NotOriginal(NotOriginalKind.Addition, "without the game's load screen (GameState.SaveScreen) or slots (GameState.SaveStore) nothing is shown and the answer is 0")]
        public static IEnumerable<Request> Run(GameState g, Out<int> loaded)
        {
            loaded.Value = 0;
            if (g.SaveScreen == null || g.SaveStore == null) yield break;
            var result = new Out<int>();
            yield return Request.Call(SaveScreens.Load(g, g.SaveScreen, g.SaveStore, result));   // done = save_screen_load() == 0
            if (result.Value == SaveScreens.Done) loaded.Value = 1;
        }
    }
}
