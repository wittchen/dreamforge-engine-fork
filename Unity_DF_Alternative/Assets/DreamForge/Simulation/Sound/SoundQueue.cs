// SPDX-License-Identifier: GPL-3.0-only
// The sound effects' switch and request queue (revenloft-re src/engine/audio/sfx.c, sfx_data.c): requests fill two slots
// over a frame, and a flush plays one sample of them. The simulation keeps both, since only it knows where the game
// flushes (once per main loop frame and in the middle of some sequences); a sample played becomes an event
// (GameEventKind.PlaySample), which the presentation plays on its one channel, a new sample cutting the one before.
using System.Collections.Generic;
using DreamForge.Core;

namespace DreamForge.Simulation
{
    /// <summary>One slot of the effects' queue (g_snd_sfx_q0_*, g_snd_sfx_q1_*): a sample, its volume and its priority, a smaller number winning.</summary>
    public struct SoundRequest
    {
        public int Sample, Volume, Priority;
    }

    /// <summary>The sound effects' state (sfx_data.c): their switch and the queue's two slots.</summary>
    public sealed class SoundState
    {
        /// <summary>The sample number of an empty slot (SFX_NONE).</summary>
        public const int None = -1;

        /// <summary>
        /// g_snd_sfx_enabled: samples play only while it is on (<see cref="SoundQueue.Play"/>). The option byte in
        /// GAME.OPT is <see cref="GameOptions.Sound"/>; options_load and the options screen hand it here
        /// (<see cref="SoundQueue.SetEnabled"/>), and the title switches it on for itself and the creation (DF-E117).
        /// </summary>
        public bool Enabled = true;

        /// <summary>The player's own setting of the effects' and voices' volume, 0 to 100 (the options' slider of Menzoberranzan; S has none).</summary>
        public int PlayerVolume = 100;

        /// <summary>The queue's two slots; an empty one holds sample <see cref="None"/> (sfx_data.c: -1, the volume bytes 0xff).</summary>
        public readonly SoundRequest[] Slots =
        {
            new SoundRequest { Sample = None, Volume = SoundQueue.FullVolume, Priority = None },
            new SoundRequest { Sample = None, Volume = SoundQueue.FullVolume, Priority = None },
        };

        /// <summary>
        /// A sample or voice that plays is heard to its end: what a flush finds in the queue meanwhile is dropped (Stone
        /// Prophet); false: the new one cuts it (S and Menzoberranzan). <see cref="SoundQueue.Play"/> cuts it either way.
        /// </summary>
        public bool PlaysOut;

        // ==== Stage "sound", area "effects and voices in the simulation": whether a sample plays (begin) ====

        /// <summary>
        /// The ticks sample n of RES file f plays (its length and sample rate, read from the game's data), or -1 when the
        /// file or the entry is missing (RES10 lies only in the CD folder); null: no data, every length unknown. Set by
        /// GameWorld.Create.
        /// </summary>
        public System.Func<int, int, int> SampleTicks;
        /// <summary>The clock tick (<see cref="ClockState.Ticks"/>) at which the sample played last started, and its length in ticks.</summary>
        public uint SampleStart;
        public int SampleLength;
        /// <summary>
        /// Whether a sample was played and not stopped; it plays from <see cref="SampleStart"/> for <see cref="SampleLength"/>
        /// ticks, or until stopped when <see cref="LengthUnknown"/>. A clock set back (a load) ends it.
        /// </summary>
        public bool Playing;
        /// <summary>The playing sample's length is unknown (<see cref="SampleTicks"/> gave -1): it counts as playing until it is stopped.</summary>
        public bool LengthUnknown;

        // ==== Stage "sound", area "effects and voices in the simulation": whether a sample plays (end) ====
    }

    public static class SoundQueue
    {
        /// <summary>The RES files the samples are in: the effects (6) and the voices (10, snd_play_voice); the original's numbers in S.</summary>
        public const int EffectsFile = 6, VoicesFile = 10;
        /// <summary>A request's full volume (0xff), which every caller but the door asks for.</summary>
        public const int FullVolume = 0xff;

        /// <summary>
        /// Requests sample <paramref name="sample"/> at <paramref name="volume"/> (0 to 255) in queue slot
        /// <paramref name="slot"/> (0 or 1) with <paramref name="priority"/>: a request already in the slot with a smaller
        /// priority number (more important) stays, one with an equal or larger number is replaced. The switch is not asked
        /// here; <see cref="Flush"/> plays the result.
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/audio/sfx.c", "snd_sfx_queue")]
        [NotOriginal(NotOriginalKind.Addition, "the effects always count as running (g_snd_sfx_ready): whether a sound device plays them is the presentation's, which has a silent output")]
        public static void Queue(GameState g, int sample, int volume, int slot, int priority)
        {
            ref var s = ref g.Sound.Slots[slot];
            if (s.Sample != SoundState.None && s.Priority < priority) return;
            s.Sample = sample;
            s.Volume = volume;
            s.Priority = priority;
        }

        /// <summary>
        /// Plays one of the queued requests and empties the queue: with both slots filled the one with the smaller
        /// priority number, slot 1 on a tie; with one slot filled that one; with none nothing. The slots keep their
        /// priority and volume, as the original's, which nothing reads once the sample is gone.
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/audio/sfx.c", "snd_sfx_flush_queue")]
        [PortedFrom("prophet-code2", "0x0004b770")]
        [NotOriginal(NotOriginalKind.Addition, "a sample whose length the game's files do not tell holds no other up")]
        [OriginalBugKept("DF-E643", "in Stone Prophet what is queued while a sample or voice plays is never heard; kept (owner, 23 December 2026): what sounds is heard to its end", "prophet-code2 0x0004b770")]
        [NotOriginal(NotOriginalKind.Addition, "the effects always count as running (g_snd_sfx_ready): whether a sound device plays them is the presentation's, which has a silent output")]
        [OriginalBug("B087", "the volume a request was queued with was stored and never used, so every sample played at full volume (a door far away as loud as one close by)",
                     "the request's volume goes with the sample to the presentation (Thomas, 20.12.2026); the bug's other half, the empty snd_sfx_queue_pan_stub that leaves a door between its phases silent, is not part of this fix",
                     "src/engine/audio/sfx.c:371")]
        public static void Flush(GameState g)
        {
            var q = g.Sound.Slots;
            if (g.Sound.PlaysOut && !g.Sound.LengthUnknown && IsPlaying(g)) Clear(g);
            bool first = q[0].Sample != SoundState.None, second = q[1].Sample != SoundState.None;
            if (first && second)
            {
                var played = q[0].Priority < q[1].Priority ? q[0] : q[1];
                Play(g, played.Sample, played.Volume);
                q[1].Sample = SoundState.None;
                q[0].Sample = SoundState.None;
            }
            else if (first)
            {
                Play(g, q[0].Sample, q[0].Volume);
                q[0].Sample = SoundState.None;
            }
            else if (second)
            {
                Play(g, q[1].Sample, q[1].Volume);
                q[1].Sample = SoundState.None;
            }
        }

        /// <summary>Drops what is queued; the sample that plays goes on.</summary>
        [PortedFrom("prophet-code2", "0x0004b830")]
        public static void Clear(GameState g) => g.Sound.Slots[0].Sample = g.Sound.Slots[1].Sample = SoundState.None;

        /// <summary>
        /// Plays sample <paramref name="sample"/> of RES file <paramref name="file"/> at <paramref name="volume"/> (0 to
        /// 255) when the effects are switched on (<see cref="SoundState.Enabled"/>); nothing otherwise. The presentation
        /// stops the sample that plays before it starts this one.
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/audio/sfx.c", "snd_sfx_play")]
        [NotOriginal(NotOriginalKind.Addition, "the effects always count as running (g_snd_sfx_ready): whether a sound device plays them is the presentation's, which has a silent output")]
        [NotOriginal(NotOriginalKind.Addition, "the RES file and the volume go with the sample (the original set the file beforehand, snd_sfx_set_res_type, and had no volume, B087)")]
        public static void Play(GameState g, int sample, int volume = FullVolume, int file = EffectsFile)
        {
            var s = g.Sound;
            if (!s.Enabled) return;
            volume = (volume * s.PlayerVolume + 50) / 100;
            g.Events.Post(GameEventKind.PlaySample, SoundCommand.ForSample(sample, file, volume));
            int ticks = s.SampleTicks?.Invoke(file, sample) ?? -1;      // stage "sound", area "effects and voices in the simulation"
            s.Playing = true;
            s.LengthUnknown = ticks < 0;
            s.SampleStart = g.Clock.Ticks;
            s.SampleLength = System.Math.Max(0, ticks);
        }

        /// <summary>Sets the player's own setting of the effects' and voices' volume (0 to 100), for the samples from here on.</summary>
        [PortedFrom("menzo-code2", "0x00040218")]
        [NotOriginal(NotOriginalKind.Addition, "the original set the driver's volume, which the sample that plays took at once; here the next one has it")]
        public static void SetPlayerVolume(GameState g, int volume) => g.Sound.PlayerVolume = volume;

        /// <summary>Stops the sample that plays, if one does.</summary>
        [PortedFrom("revenloft-re", "src/engine/audio/sfx.c", "snd_sfx_stop")]
        [NotOriginal(NotOriginalKind.Addition, "the stop is always told: the simulation's IsPlaying is its own measure, and the presentation ignores a stop when nothing sounds")]
        public static void Stop(GameState g)
        {
            g.Sound.Playing = false;          // stage "sound", area "effects and voices in the simulation"
            g.Events.Post(GameEventKind.StopSample, default(SoundCommand));
        }

        // ==== Stage "sound", area "effects and voices in the simulation": voices and the sample's end (begin) ====

        /// <summary>
        /// Plays voice sample <paramref name="sample"/> of RES10 on the effects' one channel (it cuts an effect, an effect
        /// cuts it, and "Sound off" silences it too).
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/audio/voice.c", "snd_play_voice")]
        public static void PlayVoice(GameState g, int sample) => Play(g, sample, FullVolume, VoicesFile);

        /// <summary>
        /// Whether the sample played last still plays: from its start until its length (the game data's, in clock ticks)
        /// has passed, until it was stopped or the effects were switched off; a sample whose length is unknown plays
        /// until it is stopped.
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/audio/sfx.c", "snd_sfx_is_playing")]
        [NotOriginal(NotOriginalKind.Addition, "the driver's status is the length the game's data give the sample, counted on the simulation's clock (Thomas, 20.12.2026: the duration from the entry's length and sample rate, computed in the simulation), so the end does not depend on the presentation")]
        public static bool IsPlaying(GameState g)
        {
            var s = g.Sound;
            return s.Playing && (s.LengthUnknown || unchecked(g.Clock.Ticks - s.SampleStart) < (uint)s.SampleLength);
        }

        /// <summary>Waits for the end of the sample that plays, a frame at a time. A sample whose length nobody knows (its file is missing or damaged) has no end: nobody waits for it.</summary>
        [NotOriginal(NotOriginalKind.Addition, "a sample of unknown length is not waited for; the original always has its sound files")]
        public static IEnumerable<Request> WaitEnd(GameState g)
        {
            while (IsPlaying(g) && !g.Sound.LengthUnknown) yield return Request.Frame(1);
        }

        /// <summary>The clock ticks (1193182 / 65536 per second, the PC timer's) a sample of <paramref name="seconds"/> plays, rounded up.</summary>
        public static int TicksOf(double seconds) => (int)System.Math.Ceiling(seconds * 1193182.0 / 65536.0);

        // ==== Stage "sound", area "effects and voices in the simulation": voices and the sample's end (end) ====

        /// <summary>Switches the effects on or off (<see cref="SoundState.Enabled"/>); off stops the sample that plays.</summary>
        [PortedFrom("revenloft-re", "src/engine/audio/sfx.c", "snd_sfx_set_enabled")]
        public static void SetEnabled(GameState g, bool on)
        {
            g.Sound.Enabled = on;
            if (!on) Stop(g);
        }
    }
}
