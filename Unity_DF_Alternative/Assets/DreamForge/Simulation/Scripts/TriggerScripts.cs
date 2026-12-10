// SPDX-License-Identifier: GPL-3.0-only
// The trigger scripts of a level (revenloft-re src/game/script/trigger.c): each of the 50 scripts holds up to five
// operations, each with an opcode, a row, a column and two arguments. The state part of an operation is the rule
// CellObjects.Apply; what is done for the player (missiles, sounds, music, the text page, the story) is the caller's.
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Formats;

namespace DreamForge.Simulation
{
    public static class TriggerScripts
    {
        /// <summary>The fixture type of a secret door, the doors trigger operation 0 opens on a cell without a record.</summary>
        public const int SecretDoorFixture = 0x54;

        /// <summary>
        /// Trigger operation 0 on cell (<paramref name="col"/>, <paramref name="row"/>) without a record: the first secret
        /// door fixture on that cell gets frame 1 (open); nothing without one.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/script/trigger.c", "script_open_door_fixture")]
        public static void OpenDoorFixture(GameState g, int col, int row)
        {
            foreach (var f in g.Here.Fixtures)
            {
                if (f.Type != SecretDoorFixture || f.Col >> 16 != col || f.Row >> 16 != row) continue;
                f.StateBits = (f.StateBits & ~(7 << 6)) | 1 << 6;
                g.FiguresChanged++;
                return;
            }
        }

        /// <summary>
        /// Runs trigger script <paramref name="script"/> of the current level (-1: none): each operation's state part on
        /// the cell it names, in order. An operation whose rest is not ported yet goes to the log as a
        /// <see cref="GameEventKind.TriggerOperation"/> event; a cinematic (operation 11 with an argument other than 11,
        /// 12, 13) ends the script, as the original's does after the film.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/script/trigger.c", "script_run_trigger")]
        [NotOriginal(NotOriginalKind.Placeholder, "the missile (3), the sound (5, with B180), the music (6), the text page (7) and the story events and cinematics (11) " +
                                                  "are logged as events; their ports follow")]
        public static IEnumerable<Request> Run(GameState g, int script)
        {
            if (script == -1) yield break;
            var list = g.Here.Data.TriggerLists[script];
            for (int k = 0; k < list.Actions.Length; k++)
            {
                var op = list.Actions[k];
                int rest = g.Here.Objects.Apply(g, op);
                if (rest == CellObjects.OperationDone) continue;
                g.Events.Post(GameEventKind.TriggerOperation, rest, op.Argument);
                if (rest == 11 && op.Argument != 11 && op.Argument != 12 && op.Argument != 13) yield break;
            }
        }
    }
}
