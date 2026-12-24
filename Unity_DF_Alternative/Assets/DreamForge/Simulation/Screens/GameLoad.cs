// SPDX-License-Identifier: GPL-3.0-only
// The title's load (revenloft-re src/game/ui/frontend.c, front_title_menu, entry 1): the game's load screen
// (SaveScreens.Load, save_screen_load), with the answer whether a game was loaded.
using System;
using System.Collections.Generic;
using System.IO;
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
        /// screen stays open; the title closes it or draws itself over it. When the save reads but its level has to come from
        /// the game's own LEVELS.DAT (the shipped start save of M and P holds none) and that file can't be read, it throws, as
        /// a new game does then: the player gets the notice of a game that broke off, with the file's name.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/ui/frontend.c", "front_title_menu")]
        [NotOriginal(NotOriginalKind.Addition, "the answer is 1 for a game loaded, where save_screen_load returns 0")]
        [NotOriginal(NotOriginalKind.Addition, "without the game's load screen (GameState.SaveScreen) or slots (GameState.SaveStore) nothing is shown and the answer is 0")]
        [NotOriginal(NotOriginalKind.Addition, "a file of the game that has gone or is damaged is told (owner, 23.12.2026: a notice, then the title); the title came again without a word")]
        public static IEnumerable<Request> Run(GameState g, Out<int> loaded)
        {
            loaded.Value = 0;
            if (g.SaveScreen == null || g.SaveStore == null) yield break;
            var result = new Out<int>();
            var gameFile = new Out<Exception>();
            yield return Request.Call(SaveScreens.Load(g, g.SaveScreen, g.SaveStore, result, gameFile));   // done = save_screen_load() == 0
            if (gameFile.Value != null) throw new IOException($"The save's level can't be read from the game's LEVELS.DAT: {gameFile.Value.Message}", gameFile.Value);
            if (result.Value == SaveScreens.Done) loaded.Value = 1;
        }
    }
}
