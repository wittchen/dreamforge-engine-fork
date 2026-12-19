// SPDX-License-Identifier: GPL-3.0-only
// Saving the game state into a slot and loading a slot into the running game (revenloft-re src/game/save/save.c:
// save_image_collect, save_write, save_read; src/game/level/load.c: level_save_work and the work file's branch of
// level_read). The slot screens, the quick save and the menu's entries call these (docs/architecture.md, "Saves of
// another game").
using System;
using System.Collections.Generic;
using DreamForge.Core;

namespace DreamForge.Simulation
{
    public static class SaveGames
    {
        /// <summary>The quick save's slot (SAVE00) and the save screen's ten slots (SAVE01 to SAVE10).</summary>
        public const int QuickSlot = 0, FirstSlot = 1, LastSlot = 10;
        /// <summary>The save image's file in a slot.</summary>
        public const string SaveFile = "SAVE.DAT";

        /// <summary>The folder name of slot <paramref name="slot"/>: SAVE00 to SAVE10 (g_save_dir_template).</summary>
        public static string SlotFolder(int slot) => $"SAVE{slot:D2}";

        /// <summary>The file a visited level is kept in within a slot: LEV000.DAT to LEV031.DAT ("work\lev???.dat").</summary>
        public static string LevelFile(int level) => $"LEV{level:D3}.DAT";

        /// <summary>
        /// Writes the running game into slot <paramref name="slot"/> under <paramref name="name"/> (at most the first 49
        /// characters are kept): SAVE.DAT and one LEVnnn.DAT per visited level. True when the slot holds it; false, and the
        /// slot as it was, when it could not be written (save_write's 1).
        /// </summary>
        [NotOriginal(NotOriginalKind.Placeholder, "the scaffold of the stage's area 1: the body follows")]
        public static bool Save(GameState g, ISaveStore store, int slot, string name) => throw new NotImplementedException();

        /// <summary>
        /// Loads slot <paramref name="slot"/> into the running game as save_read does: options, step movement, the active
        /// hand and the random numbers stay; the slot's levels replace the visited ones; then the saved level is entered.
        /// The slot is read whole first: <paramref name="loaded"/> is false, and the game untouched, when the slot holds no
        /// readable save (DF-E60). A sequence: entering the level may say something.
        /// </summary>
        [NotOriginal(NotOriginalKind.Placeholder, "the scaffold of the stage's area 1: the body follows")]
        public static IEnumerable<Request> Load(GameState g, ISaveStore store, int slot, Out<bool> loaded) => throw new NotImplementedException();

        /// <summary>The name saved in slot <paramref name="slot"/> (up to its zero byte), or "" when the slot holds no SAVE.DAT.</summary>
        [NotOriginal(NotOriginalKind.Placeholder, "the scaffold of the stage's area 1: the body follows")]
        public static string SlotName(ISaveStore store, int slot) => throw new NotImplementedException();
    }
}
