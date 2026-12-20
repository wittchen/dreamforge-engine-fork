// SPDX-License-Identifier: GPL-3.0-only
// The sound's command-line options (docs/data-setup.md, section 5).
using System;
using System.Collections.Generic;
using DreamForge.Core;

namespace DreamForge.Audio
{
    /// <summary>
    /// What the command line sets for the sound, read once per start of the program: <c>-mute</c> plays nothing and only
    /// logs each command; <c>-sound-volume</c> and <c>-music-volume</c> set the level of effects and speech and of music
    /// in percent (100 as in the original, 0 to 400); <c>-audio-latency</c> how many milliseconds of sound the main thread
    /// renders ahead of Unity's audio thread. None of them changes GAME.OPT or settings.json.
    /// </summary>
    [NotOriginal(NotOriginalKind.Addition, "the sound's switches for the owner's acceptance and for test runs, given on the command line (the stage's plan, 20.12.2026); the original had none")]
    public sealed class AudioOptions
    {
        public const string MuteOption = "-mute", SoundVolumeOption = "-sound-volume", MusicVolumeOption = "-music-volume", LatencyOption = "-audio-latency";

        /// <summary>The render-ahead without <c>-audio-latency</c>: three frames at 60 a second and a DSP buffer of 1024 frames at 48 kHz, rounded up.</summary>
        public const int DefaultLatencyMs = 80;
        /// <summary>The bounds of <c>-audio-latency</c>.</summary>
        public const int MinLatencyMs = 10, MaxLatencyMs = 1000;

        /// <summary>Nothing plays; every command is logged as with sound.</summary>
        public bool Mute { get; private set; }
        /// <summary>Effects and speech in percent of the original's level.</summary>
        public int SoundPercent { get; private set; } = 100;
        /// <summary>Music in percent of the original's level.</summary>
        public int MusicPercent { get; private set; } = 100;
        /// <summary>Milliseconds of sound rendered ahead.</summary>
        public int LatencyMs { get; private set; } = DefaultLatencyMs;
        /// <summary>Each option given, as a log line says it.</summary>
        public List<string> Given { get; } = new List<string>();
        /// <summary>Options with a missing or bad value; their default stays.</summary>
        public List<string> Errors { get; } = new List<string>();

        /// <summary>The options in <paramref name="args"/> (the first occurrence of each counts; names regardless of case).</summary>
        public static AudioOptions FromArguments(string[] args)
        {
            var o = new AudioOptions();
            if (args == null) return o;
            if (Array.FindIndex(args, a => string.Equals(a, MuteOption, StringComparison.OrdinalIgnoreCase)) >= 0)
            {
                o.Mute = true;
                o.Given.Add($"{MuteOption}: nothing plays, every command is logged");
            }
            if (o.Number(args, SoundVolumeOption, 0, 400, "a level in percent", out int sound)) o.SoundPercent = sound;
            if (o.Number(args, MusicVolumeOption, 0, 400, "a level in percent", out int music)) o.MusicPercent = music;
            if (o.Number(args, LatencyOption, MinLatencyMs, MaxLatencyMs, "milliseconds", out int latency)) o.LatencyMs = latency;
            return o;
        }

        bool Number(string[] args, string option, int min, int max, string what, out int value)
        {
            value = 0;
            int at = Array.FindIndex(args, a => string.Equals(a, option, StringComparison.OrdinalIgnoreCase));
            if (at < 0) return false;
            string text = at + 1 < args.Length ? args[at + 1]?.Trim() : null;
            if (!int.TryParse(text, out value) || value < min || value > max)
            {
                Errors.Add($"{option} needs {what} from {min} to {max}");
                value = 0;
                return false;
            }
            Given.Add($"{option} {value}");
            return true;
        }
    }
}
