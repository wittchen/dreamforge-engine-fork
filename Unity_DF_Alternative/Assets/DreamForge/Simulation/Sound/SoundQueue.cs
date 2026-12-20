// SPDX-License-Identifier: GPL-3.0-only
// The sound effects' switch and request queue (revenloft-re src/engine/audio/sfx.c, sfx_data.c): requests fill two slots
// over a frame, and a flush plays one sample of them. The simulation keeps both, since only it knows where the game
// flushes (once per main loop frame and in the middle of some sequences); a sample played becomes an event
// (GameEventKind.PlaySample), which the presentation plays on its one channel, a new sample cutting the one before.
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

        /// <summary>The queue's two slots; an empty one holds sample <see cref="None"/> (sfx_data.c: -1, the volume bytes 0xff).</summary>
        public readonly SoundRequest[] Slots =
        {
            new SoundRequest { Sample = None, Volume = SoundQueue.FullVolume, Priority = None },
            new SoundRequest { Sample = None, Volume = SoundQueue.FullVolume, Priority = None },
        };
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
        [NotOriginal(NotOriginalKind.Addition, "the effects always count as running (g_snd_sfx_ready): whether a sound device plays them is the presentation's, which has a silent output")]
        [OriginalBug("B087", "the volume a request was queued with was stored and never used, so every sample played at full volume (a door far away as loud as one close by)",
                     "the request's volume goes with the sample to the presentation (Thomas, 20.12.2026); the bug's other half, the empty snd_sfx_queue_pan_stub that leaves a door between its phases silent, is not part of this fix",
                     "src/engine/audio/sfx.c:371")]
        public static void Flush(GameState g)
        {
            var q = g.Sound.Slots;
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
            if (!g.Sound.Enabled) return;
            g.Events.Post(GameEventKind.PlaySample, SoundCommand.ForSample(sample, file, volume));
        }

        /// <summary>Stops the sample that plays, if one does (the presentation knows whether one does).</summary>
        [PortedFrom("revenloft-re", "src/engine/audio/sfx.c", "snd_sfx_stop")]
        [NotOriginal(NotOriginalKind.Addition, "the stop is always told: whether a sample still plays is the presentation's, which ignores the stop when none does")]
        public static void Stop(GameState g) => g.Events.Post(GameEventKind.StopSample, default(SoundCommand));

        /// <summary>Switches the effects on or off (<see cref="SoundState.Enabled"/>); off stops the sample that plays.</summary>
        [PortedFrom("revenloft-re", "src/engine/audio/sfx.c", "snd_sfx_set_enabled")]
        public static void SetEnabled(GameState g, bool on)
        {
            g.Sound.Enabled = on;
            if (!on) Stop(g);
        }
    }
}
