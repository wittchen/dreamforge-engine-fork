// SPDX-License-Identifier: GPL-3.0-only
// The title's load (revenloft-re src/game/ui/frontend.c, front_title_menu, entry 1): the game's load screen
// (SaveScreens.Load, save_screen_load), with the answer whether a game was loaded. Outside PlayStyle.Original the page for
// loading of the engine's menu (MenuOverlay.PickSave) is there instead, over the title.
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
            if (gameFile.Value != null) throw LevelGone(gameFile.Value);
            if (result.Value == SaveScreens.Done) loaded.Value = 1;
        }

        static IOException LevelGone(Exception e) => new IOException($"The save's level can't be read from the game's LEVELS.DAT: {e.Message}", e);

        /// <summary><see cref="FromTitle"/>'s answer when the player went back: the title stands as it was, not dark.</summary>
        public const int WentBack = -1;

        /// <summary>
        /// The titles' entry for loading. In <see cref="PlayStyle.Original"/>, or with a <paramref name="load"/> of the caller's,
        /// the title goes dark (<paramref name="toDark"/>), then <paramref name="load"/> or <see cref="Run"/> with its answer in
        /// <paramref name="loaded"/>. Else the menu's page for loading over the title: <see cref="WentBack"/>, or once a save is
        /// chosen the title goes dark and it is loaded; 1, or 0 after a word when it does not read. A level of the game's own that is gone throws as in <see cref="Run"/>.
        /// </summary>
        [NotOriginal(NotOriginalKind.Addition, "Thomas, 25.12.2026: the menu's page for loading on the title, with the quick save and the saves the game makes by itself")]
        public static IEnumerable<Request> FromTitle(GameState g, Func<GameState, Out<int>, IEnumerable<Request>> load, IEnumerable<Request> toDark, Out<int> loaded)
        {
            if (load != null || g.Style == PlayStyle.Original || g.SaveScreen == null || g.SaveStore == null)
            {
                yield return Request.Call(toDark);
                yield return Request.Call((load ?? Run)(g, loaded));
                yield break;
            }
            var slot = new Out<int>();
            yield return Request.Call(MenuOverlay.PickSave(g, slot));
            loaded.Value = WentBack;
            if (slot.Value < 0) yield break;
            yield return Request.Call(toDark);
            var read = new Out<bool>();
            var gameFile = new Out<Exception>();
            yield return Request.Call(SaveGames.Load(g, g.SaveStore, slot.Value, read, gameFile));
            if (gameFile.Value != null) throw LevelGone(gameFile.Value);
            loaded.Value = read.Value ? 1 : 0;
            if (!read.Value) yield return Request.Call(MessagePanel.Show(g, g.Phrase(g.SaveScreen.RestoreFailed)));
        }
    }
}
