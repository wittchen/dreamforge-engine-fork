// SPDX-License-Identifier: GPL-3.0-only
// The pause of the game, the same in every game on the simulation (revenloft-re src/app/code2/main.c, game_pause).
using System.Collections.Generic;
using DreamForge.Core;

namespace DreamForge.Simulation
{
    public static class GamePause
    {
        /// <summary>The key code of P, which ends the pause (the code the event reader gives for scan code 0x19).</summary>
        public const int Key = 0x50;
        /// <summary>The message as the original's program has it.</summary>
        public const string Sentence = "Game is paused...Press 'P' to continue";
        /// <summary>
        /// The pause's message (g_msg_game_paused). The pause key is the presentation's (Runtime/World/SimulationKeys.cs: B
        /// goes in as the original's P); when that table changes, change the key named here too.
        /// </summary>
        [NotOriginal(NotOriginalKind.Addition, "Thomas, 15.12.2026: the rebuild pauses on B, P toggles the party panel; " +
                                               "the original says: Game is paused...Press 'P' to continue")]
        public static string Message(GameState g) => g.Phrase(Sentence).Replace("'P'", "'B'");

        /// <summary>
        /// The pause: the world and the game clock stand and the message line says so; it waits until P, held when the
        /// pause began, is let go and pressed again, takes that key, ends the message and goes on.
        /// </summary>
        [PortedFrom("revenloft-re", "src/app/code2/main.c", "game_pause")]
        [NotOriginal(NotOriginalKind.Addition, "a P pressed and let go between two ticks also ends the pause (the request its press posts is read); " +
                                               "the original reads the key without pause, the simulation once a tick; so a P held at the start, let go and pressed again " +
                                               "within one tick is missed, and P must be pressed once more")]
        public static IEnumerable<Request> Run(GameState g)
        {
            g.WorldActive = 0;
            Ticks.Push(g, 0);
            g.PostMessage(Message(g));
            MessageLine.Draw(g);
            while (Keyboard.NextEvent(g, false) == Key) yield return Request.Frame(1);
            g.PauseRequested = 0;
            while (Keyboard.NextEvent(g, false) != Key && g.PauseRequested == 0) yield return Request.Frame(1);
            if (Keyboard.NextEvent(g, false) == Key) Keyboard.NextEvent(g, true);
            g.MessageExpires = g.Clock.Ticks - 1;
            MessageLine.Expire(g);
            Ticks.Pop(g);
            g.WorldActive = 1;
            Keyboard.Drain(g);
            g.PauseRequested = 0;
        }
    }
}
