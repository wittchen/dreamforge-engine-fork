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
        /// the cell it names (<see cref="CellObjects.Apply(GameState, TriggerAction)"/>), then what is left: 5 queues sound
        /// effect, 6 fades the music out and plays a group (the number in the two argument bytes), 7 shows a text page of
        /// the game's strings and waits for a click (buttons released, pressed, released), 11 is the game's story
        /// operation, which may end the script (a film). The missile of operation 3 goes to the log as a
        /// <see cref="GameEventKind.TriggerOperation"/> event; undefined operations do nothing.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/script/trigger.c", "script_run_trigger")]
        [OriginalBug("B180", "the sound and music numbers were read as 4 bytes at op + 4, the high half from the next operation's opcode and row",
                     "they are the two argument bytes", "src/game/script/trigger.c:151")]
        [NotOriginal(NotOriginalKind.Placeholder, "the missile (3, missile_launch) is logged as an event; the text page goes to the presentation as an event " +
                                                  "and is drawn with the screens (gfx_draw_text_wrapped in ui_draw_stone_frame); the wait for its click is the original's")]
        public static IEnumerable<Request> Run(GameState g, int script)
        {
            if (script == -1) yield break;
            var list = g.Here.Data.TriggerLists[script];
            for (int k = 0; k < list.Actions.Length; k++)
            {
                var op = list.Actions[k];
                switch (g.Here.Objects.Apply(g, op))
                {
                    case 3:
                        g.Events.Post(GameEventKind.TriggerOperation, 3, op.Argument);
                        break;
                    case 11:
                        if (g.Story == null) break;
                        var ends = new Out<int>();
                        yield return Request.Call(g.Story.TriggerStory(op.Argument, ends));
                        if (ends.Value != 0) yield break;
                        break;
                    case 5:
                        g.Events.Post(GameEventKind.Sound, op.Argument | op.Argument2 << 8, 0xff);      // snd_sfx_queue(id, 0xff, 0, 0); B180
                        break;
                    case 6:
                        g.Events.Post(GameEventKind.MusicFade);                                         // snd_music_fade_out, snd_music_wait_fade
                        g.Events.Post(GameEventKind.Music, op.Argument | op.Argument2 << 8);            // snd_music_play(id, 1); B180
                        break;
                    case 7:
                        g.Events.Post(GameEventKind.TextPage, op.Argument);
                        while (Mouse.PollButtons(g) != 0) yield return Request.Frame(1);
                        while (Mouse.PollButtons(g) == 0) yield return Request.Frame(1);
                        while (Mouse.PollButtons(g) != 0) yield return Request.Frame(1);
                        break;
                }
            }
        }
    }
}
