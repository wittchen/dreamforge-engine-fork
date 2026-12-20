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
        [NotOriginal(NotOriginalKind.Placeholder, "the sound output does not sound the beep yet (SilentSoundOutput); it is logged")]
        Beep,

        // ==== Stage "sound", area "building block": the sound commands (begin) ====
        // What the presentation's sound output does (ISoundOutput); the values are in GameEvent.Sound (SoundCommand). A new
        // sound command goes into GameEvent.IsSoundCommand and SimulationHost.Sound too.

        /// <summary>
        /// Play a sample on the one channel, cutting the one that plays (snd_sfx_play): <see cref="SoundCommand.Sample"/>
        /// of RES file <see cref="SoundCommand.File"/> at <see cref="SoundCommand.Volume"/> (0 to 255). Posted by
        /// SoundQueue.Play when the effects are on.
        /// </summary>
        PlaySample,
        /// <summary>Stop the sample that plays, if one does (snd_sfx_stop).</summary>
        StopSample,
        /// <summary>
        /// Play song <see cref="SoundCommand.Song"/> of group <see cref="SoundCommand.Group"/> at
        /// <see cref="SoundCommand.Volume"/> (0 to 100) and <see cref="SoundCommand.Tempo"/> (or its own tempo, SoundCommand.KeepTempo), in place of the song that
        /// plays: faded in from silence over <see cref="SoundCommand.Fade"/> ms (0: at once), and from where it was halted
        /// when <see cref="SoundCommand.Resume"/> (snd_music_start, start_fade_in, switch, play, play_fade).
        /// </summary>
        PlayMusic,
        /// <summary>Fade the song that plays out to silence over <see cref="SoundCommand.Fade"/> ms; it plays on silently (snd_music_fade_out).</summary>
        FadeOutMusic,
        /// <summary>Stop the song that plays at once (snd_music_stop); its place is kept for a later <see cref="PlayMusic"/> with <see cref="SoundCommand.Resume"/>.</summary>
        StopMusic,
        /// <summary>
        /// Set the song's volume to <see cref="SoundCommand.Volume"/> (0 to 100) at once: the driver call of
        /// snd_music_set_volume, posted only where the original makes it (music.c:815, the simulation keeps that rule).
        /// </summary>
        SetMusicVolume,
        /// <summary>Set the song's tempo to <see cref="SoundCommand.Tempo"/> percent at once (snd_music_set_tempo).</summary>
        SetMusicTempo,

        // ==== Stage "sound", area "building block": the sound commands (end) ====
    }

    public readonly struct GameEvent
    {
        public GameEventKind Kind { get; }
        public int Value { get; }
        public int Member { get; }
        /// <summary>The values of a sound command (<see cref="IsSoundCommand"/>); all 0 for the other kinds.</summary>
        public SoundCommand Sound { get; }

        public GameEvent(GameEventKind kind, int value = 0, int member = -1)
        {
            Kind = kind;
            Value = value;
            Member = member;
            Sound = default;
        }

        /// <summary>A sound command of <paramref name="kind"/> with its values <paramref name="sound"/>.</summary>
        public GameEvent(GameEventKind kind, SoundCommand sound)
        {
            Kind = kind;
            Value = 0;
            Member = -1;
            Sound = sound;
        }

        /// <summary>Whether the event is one of the sound output's commands (the sound commands and <see cref="GameEventKind.Beep"/>).</summary>
        public bool IsSoundCommand
        {
            get
            {
                switch (Kind)
                {
                    case GameEventKind.PlaySample:
                    case GameEventKind.StopSample:
                    case GameEventKind.PlayMusic:
                    case GameEventKind.FadeOutMusic:
                    case GameEventKind.StopMusic:
                    case GameEventKind.SetMusicVolume:
                    case GameEventKind.SetMusicTempo:
                    case GameEventKind.Beep:
                        return true;
                    default:
                        return false;
                }
            }
        }

        public override string ToString() => IsSoundCommand ? $"{Kind}({Sound.Describe(Kind)})" : $"{Kind}({Value})";
    }

    /// <summary>The events of the frames since the presentation last took them, oldest first.</summary>
    public sealed class GameEvents
    {
        readonly Queue<GameEvent> queue = new Queue<GameEvent>();

        public int Count => queue.Count;

        public void Post(GameEventKind kind, int value = 0, int member = -1) => queue.Enqueue(new GameEvent(kind, value, member));

        /// <summary>Posts the sound command <paramref name="kind"/> with its values <paramref name="sound"/> (SoundCommand's <c>For…</c> methods).</summary>
        public void Post(GameEventKind kind, SoundCommand sound) => queue.Enqueue(new GameEvent(kind, sound));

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
