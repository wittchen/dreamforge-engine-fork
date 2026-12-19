// SPDX-License-Identifier: GPL-3.0-only
// What the simulation tells the presentation besides the scene (docs/architecture.md, "Simulation and
// Presentation"): sounds, music, scenes and conversations played. In order; the presentation takes them after each Advance.
using System.Collections.Generic;
using DreamForge.Core;

namespace DreamForge.Simulation
{
    public enum GameEventKind
    {
        /// <summary>Play sound effect <see cref="GameEvent.Value"/> at volume <see cref="GameEvent.Member"/> (0 to 255).</summary>
        Sound,
        /// <summary>Play music group <see cref="GameEvent.Value"/>.</summary>
        Music,
        /// <summary>Fade the music out.</summary>
        MusicFade,
        /// <summary>Scene <see cref="GameEvent.Value"/> was played (its effect is in the state).</summary>
        Scene,
        /// <summary>Conversation <see cref="GameEvent.Value"/> was started.</summary>
        Conversation,
        /// <summary>The party took a floor item of type <see cref="GameEvent.Value"/> into its items.</summary>
        ItemTaken,
        /// <summary>An item of type <see cref="GameEvent.Value"/> was laid on the floor.</summary>
        ItemDropped,
        /// <summary>Member <see cref="GameEvent.Member"/> says line <see cref="GameEvent.Value"/> of the game's strings (<see cref="PartySay"/>; for the log, the voice comes with the sound).</summary>
        PartySays,
        /// <summary>Play voice sample <see cref="GameEvent.Value"/> (a RES10 entry: the voice base of the conversations plus the script's numbers) with a line of a conversation.</summary>
        Voice,
        /// <summary>The figure of the conversation says line <see cref="GameEvent.Value"/> of the game's strings (for the log; the voice comes as <see cref="Voice"/>).</summary>
        FigureSays,
        /// <summary>Bring back the music that played before the conversation began, with its volume and tempo (the presentation keeps it from the conversation's <see cref="MusicFade"/>; the simulation keeps no music).</summary>
        MusicResume,
        /// <summary>
        /// The defeat is over: its pictures were shown and the player clicked (game_over_sequence's game_exit(0xc)). The
        /// simulation stands from here on; the presentation goes back to the title (a developer's start to its level), as the original's starter does.
        /// </summary>
        Defeat,
        /// <summary>
        /// The game's ending is over: its film was shown (the game_exit(0xc) after it). The simulation stands from here on;
        /// the presentation goes back to the title, as after the <see cref="Defeat"/>.
        /// </summary>
        GameEnd,
        /// <summary>
        /// The program ends with exit code <see cref="GameEvent.Value"/> (game_exit: 0 from the title's quit, -1 from the
        /// game menu's). The simulation stands from here on; the presentation ends the program.
        /// </summary>
        Exit,
        /// <summary>The PC speaker's short beep (sys_beep: a tone of about 1140 Hz for six clock ticks), as when the automap's text file cannot be written.</summary>
        [NotOriginal(NotOriginalKind.Placeholder, "the presentation does not sound the beep yet; it only logs the event")]
        Beep,
    }

    public readonly struct GameEvent
    {
        public GameEventKind Kind { get; }
        public int Value { get; }
        public int Member { get; }

        public GameEvent(GameEventKind kind, int value = 0, int member = -1)
        {
            Kind = kind;
            Value = value;
            Member = member;
        }

        public override string ToString() => $"{Kind}({Value})";
    }

    /// <summary>The events of the frames since the presentation last took them, oldest first.</summary>
    public sealed class GameEvents
    {
        readonly Queue<GameEvent> queue = new Queue<GameEvent>();

        public int Count => queue.Count;

        public void Post(GameEventKind kind, int value = 0, int member = -1) => queue.Enqueue(new GameEvent(kind, value, member));

        public bool TryTake(out GameEvent e)
        {
            if (queue.Count == 0)
            {
                e = default;
                return false;
            }
            e = queue.Dequeue();
            return true;
        }
    }
}
