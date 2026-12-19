// SPDX-License-Identifier: GPL-3.0-only
// The steps of character creation (revenloft-re src/game/chargen/chargen.c): the wait for a card, the member screen and
// a made member's review, sex, race, classes, alignment, portrait, the review with the attribute editor, keep or
// delete and the name, the main loop and leaving it. They draw through CreationScreen and CreationCards and decide by
// CreationRules (the stage's area 3).
//
// GERÜST (area 4): the signatures are the contract between the packages "cards" and "flow"; the bodies marked as
// placeholders are the package "flow"'s to port.
using System;
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Formats;

namespace DreamForge.Simulation
{
    public static class CharacterCreation
    {
        /// <summary>The main loop's result when both members were made (CHARGEN_EXIT_PLAY), and when not.</summary>
        public const int ExitPlay = 0xa, ExitNone = 0;
        /// <summary>The screen after the last, where the main loop starts over (CHARGEN_STEP_DONE).</summary>
        public const int StepDone = 7;

        /// <summary>
        /// The character creation in the game's program: its set-up (chargen_init's screen part: the palette, the colour
        /// tables, the records), the main loop with the title animation, and leaving it (chargen_finish_and_exit):
        /// <paramref name="party"/> gets the members made, with their starting equipment (<paramref name="itemKind"/>: an
        /// item's kind, OBJECTS.DAT +0x2F), when both were made, else stays null.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/chargen/chargen.c", "chargen_init")]
        [PortedFrom("revenloft-re", "src/game/chargen/chargen.c", "chargen_finish_and_exit")]
        [NotOriginal(NotOriginalKind.Placeholder, "area 4, package flow: not ported yet; no party is made")]
        public static IEnumerable<Request> Run(GameState g, CreationLayout l, CreationTables t, SaveLayout layout, Func<int, int> itemKind, Out<Character[]> party)
        {
            party.Value = null;
            yield break;
        }

        /// <summary>The main loop (chargen_main_loop): the title animation, then the screens one after the other until the member screen is left; <paramref name="result"/> gets <see cref="ExitPlay"/> when both members were made, else <see cref="ExitNone"/>.</summary>
        [PortedFrom("revenloft-re", "src/game/chargen/chargen.c", "chargen_main_loop")]
        [NotOriginal(NotOriginalKind.Placeholder, "area 4, package flow: not ported yet")]
        public static IEnumerable<Request> MainLoop(CreationScreen c, Out<int> result)
        {
            result.Value = ExitNone;
            yield break;
        }

        /// <summary>
        /// Waits until a button is pressed on a card and gives its hit code (<see cref="CreationRules.HitTest"/>) in
        /// <paramref name="hit"/>, the buttons in the rules' state; on the review screen the keypad's + and - give 7 and 9.
        /// Escape at the wait leaves the creation (<see cref="CreationScreen.Left"/>).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/chargen/chargen.c", "chargen_wait_choice")]
        [NotOriginal(NotOriginalKind.Placeholder, "area 4, package flow: not ported yet")]
        public static IEnumerable<Request> WaitChoice(CreationScreen c, Out<int> hit)
        {
            hit.Value = CreationRules.HitNone;
            yield break;
        }
    }
}
