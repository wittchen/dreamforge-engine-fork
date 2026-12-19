// SPDX-License-Identifier: GPL-3.0-only
// The end of the program (revenloft-re src/app/code2/main.c, game_exit): the title's quit and the game menu's quit.
using System.Collections.Generic;
using DreamForge.Core;

namespace DreamForge.Simulation
{
    public static class GameExit
    {
        /// <summary>
        /// The program ends with exit code <paramref name="code"/>: <see cref="GameEventKind.Exit"/> tells the presentation,
        /// which ends the program, and the sequence never returns, so nothing of the game goes on.
        /// </summary>
        [PortedFrom("revenloft-re", "src/app/code2/main.c", "game_exit")]
        [NotOriginal(NotOriginalKind.Addition, "the devices shut and the text mode set back are the presentation's; until it has ended the program the sequence stands, one frame of the game's main loop at a time")]
        public static IEnumerable<Request> Run(GameState g, int code)
        {
            g.Events.Post(GameEventKind.Exit, code);
            for (;;) yield return Request.Frame(System.Math.Max(1, g.FrameTicks));
        }
    }
}
