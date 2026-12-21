// SPDX-License-Identifier: GPL-3.0-only
// Strahd's credits after the endings (films 10 and 11): two pictures behind 192 lines that scroll up until a click or a
// key, then the program ends (revenloft-re src/game/ui/credits.c, credits_run; docs/formats/cutscenes.md).
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public static class StrahdCredits
    {
        /// <summary>
        /// The credits: the lines scroll up over their two pictures until a click or a key, then the music and the palette
        /// fade out and the program ends (Thomas, 21.12.2026: "Programm endet").
        /// </summary>
        [NotOriginal(NotOriginalKind.Placeholder, "the credits come with the stage \"films and credits\", area 4; until then nothing is shown")]
        public static IEnumerable<Request> Run(GameState g)
        {
            yield break;
        }
    }
}
