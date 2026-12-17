// SPDX-License-Identifier: GPL-3.0-only
// What the simulation tells the presentation besides the scene (docs/architecture.md, "Simulation and
// Presentation"): sounds, music, scenes and conversations played, the menu to open, clicks on screen parts the
// presentation handles. In order; the presentation takes them after each Advance.
using System.Collections.Generic;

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
        /// <summary>Open the game menu (the pointer reached the top row).</summary>
        OpenMenu,
        /// <summary>A click went to screen part <see cref="GameEvent.Value"/> (the original's click cases 1 to 18), member <see cref="GameEvent.Member"/>.</summary>
        Click,
        /// <summary>
        /// A trigger script reached operation <see cref="GameEvent.Value"/> whose part is not ported yet (the missile);
        /// <see cref="GameEvent.Member"/> is its argument. For the log.
        /// </summary>
        TriggerOperation,
        /// <summary>The party took a floor item of type <see cref="GameEvent.Value"/> into its items.</summary>
        ItemTaken,
        /// <summary>An item of type <see cref="GameEvent.Value"/> was laid on the floor.</summary>
        ItemDropped,
        /// <summary>Member <see cref="GameEvent.Member"/> says line <see cref="GameEvent.Value"/> of the game's strings (<see cref="PartySay"/>; for the log, the voice comes with the sound).</summary>
        PartySays,
        /// <summary>
        /// The defeat is over: its pictures were shown and the player clicked (game_over_sequence's game_exit). The
        /// simulation stands from here on; the presentation starts the game again from its start save.
        /// </summary>
        Defeat,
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
