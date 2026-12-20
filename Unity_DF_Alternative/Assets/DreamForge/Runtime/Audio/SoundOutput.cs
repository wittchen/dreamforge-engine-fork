// SPDX-License-Identifier: GPL-3.0-only
// The sound in Unity: the audio engine's frames through an AudioSource's filter (docs/architecture.md, "Presentation").
using System;
using System.Collections.Generic;
using System.Diagnostics;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Simulation;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace DreamForge.Audio
{
    /// <summary>
    /// Plays the simulation's sound commands in Unity. The main thread runs the audio engine (<see cref="SoundPlayback"/>)
    /// and renders ahead into a ring (<see cref="PcmRing"/>) up to the latency of <c>-audio-latency</c> once a frame;
    /// Unity's audio thread takes the frames in OnAudioFilterRead of an AudioSource that loops a silent clip. So the
    /// engine's 120 Hz clock follows the frames rendered, as in revenloft-re, and the commands reach it on the thread the
    /// simulation runs on. With <c>-mute</c> there is no AudioSource: nothing renders, the commands are logged.
    /// The log says once a second when the audio thread found the ring empty, and at the end what was played.
    /// </summary>
    [NotOriginal(NotOriginalKind.Addition, "Unity's side of the sound output; revenloft-re's SDL program pulls the frames on SDL's audio thread (audio.c)")]
    public sealed class SoundOutput : MonoBehaviour, ISoundOutput
    {
        /// <summary>The sound options of this start of the program, read once.</summary>
        static AudioOptions options;

        SoundPlayback playback;
        volatile PcmRing ring;           // read by the audio thread; replaced when the output device changes
        AudioSource source;
        int rate, target;
        string game, dataOverride;
        readonly Dictionary<int, ResFile> files = new Dictionary<int, ResFile>();
        readonly HashSet<int> missingFiles = new HashSet<int>();
        long missedLogged, renderedFrames;
        float nextMissCheck;
        readonly Stopwatch renderTime = new Stopwatch();

        /// <summary>
        /// The sound output of the game <paramref name="gameKey"/> on <paramref name="host"/> (the object of the game's
        /// LevelLoader); the game's files come from its data folder (<paramref name="dataFolderOverride"/> as the loader has it).
        /// </summary>
        public static SoundOutput Attach(GameObject host, string gameKey, string dataFolderOverride)
        {
            if (options == null)
            {
                options = AudioOptions.FromArguments(Environment.GetCommandLineArgs());
                foreach (string given in options.Given) Debug.Log($"[SOUND] given on the command line: {given}");
                foreach (string error in options.Errors) Debug.LogWarning($"[SOUND] {error}");
            }
            var output = host.GetComponent<SoundOutput>() ?? host.AddComponent<SoundOutput>();
            output.Begin(gameKey, dataFolderOverride);
            return output;
        }

        void Begin(string gameKey, string dataFolderOverride)
        {
            if (playback != null) return;                      // one output per host
            game = gameKey;
            dataOverride = dataFolderOverride;
            rate = AudioSettings.outputSampleRate;
            bool device = rate >= AudioContext.MinRate && rate <= AudioContext.MaxRate;
            if (!device)
            {
                Debug.LogWarning($"[SOUND] Unity gives an output rate of {rate} Hz: no sound device, every command is logged");
                rate = 44100;                                  // only the log's lengths use it
            }
            var given = device ? options : AudioOptions.FromArguments(new[] { AudioOptions.MuteOption });
            playback = new SoundPlayback(rate, given, ReadEntry, line => Debug.Log(line));
            if (given.Mute)
            {
                if (device) Debug.Log("[SOUND] muted: nothing plays, every command is logged");
                return;
            }
            target = (int)((long)options.LatencyMs * rate / 1000);
            ring = new PcmRing(Math.Max(rate, 2 * target));
            Fill();                                            // the first frames before the audio thread asks
            source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0;
            source.loop = true;
            source.clip = AudioClip.Create("DreamForge sound", rate, 2, rate, false);   // silent: the filter writes the frames
            source.Play();
            AudioSettings.OnAudioConfigurationChanged += DeviceChanged;
            AudioSettings.GetDSPBufferSize(out int dsp, out int buffers);
            Debug.Log($"[SOUND] plays at {rate} Hz, rendered {options.LatencyMs} ms ahead ({target} frames), Unity's DSP buffer {dsp} frames x {buffers}");
        }

        /// <summary>
        /// Another output device (headphones, a display's speakers): Unity stops the sources and may change the rate. The
        /// engine starts anew at the new rate (a sample that played is cut) and the source plays again.
        /// </summary>
        void DeviceChanged(bool deviceWasChanged)
        {
            if (source == null) return;
            int now = AudioSettings.outputSampleRate;
            if (now >= AudioContext.MinRate && now <= AudioContext.MaxRate && now != rate)
            {
                rate = now;
                target = (int)((long)options.LatencyMs * rate / 1000);
                playback = new SoundPlayback(rate, options, ReadEntry, line => Debug.Log(line));
                ring = new PcmRing(Math.Max(rate, 2 * target));
                missedLogged = 0;
                renderedFrames = 0;
                Fill();
            }
            source.Play();
            Debug.Log($"[SOUND] the output device changed: plays at {rate} Hz");
        }

        /// <summary>
        /// The whole entry <paramref name="sample"/> of RES file <paramref name="file"/> when it is a digital sound (type
        /// 4), or null; a file that isn't there or can't be read is logged once and stays silent.
        /// </summary>
        byte[] ReadEntry(int file, int sample)
        {
            if (missingFiles.Contains(file)) return null;
            try
            {
                if (!files.TryGetValue(file, out var res))
                {
                    string path = DataPaths.Resolve(game, "RES" + file, dataOverride, out string error);
                    if (path == null)
                    {
                        missingFiles.Add(file);
                        Debug.LogWarning($"[SOUND] RES{file} not found ({error}): its sounds stay silent");
                        return null;
                    }
                    files[file] = res = ResFile.Open(path);
                }
                if (sample < 0 || sample >= res.Entries.Count) return null;
                var e = res.Entries[sample];
                return e.Kind == ResEntryKind.Eh && e.Type == 4 ? res.ReadEntry(e) : null;
            }
            catch (Exception ex) when (ex is System.IO.IOException || ex is System.IO.InvalidDataException || ex is UnauthorizedAccessException)
            {
                missingFiles.Add(file);
                Debug.LogWarning($"[SOUND] RES{file} can't be read ({ex.Message}): its sounds stay silent");
                return null;
            }
        }

        /// <summary>Plays sample <paramref name="sample"/> of RES file <paramref name="file"/> at <paramref name="volume"/> (0 to 255), cutting the one that plays.</summary>
        public void PlaySample(int sample, int file, int volume) => playback.PlaySample(sample, file, volume);

        /// <summary>Stops the sample that plays.</summary>
        public void StopSample() => playback.StopSample();

        /// <summary>The PC speaker's beep.</summary>
        public void Beep() => playback.Beep();

        /// <summary>A song of a music group: logged until the music plays.</summary>
        public void PlayMusic(int group, int song, int fade, int volume, int tempo, bool resume) =>
            playback.Music($"group {group} song {song}, faded in over {fade} ms, volume {volume}, tempo {tempo}{(resume ? ", resumed" : "")}");

        /// <summary>The song fades out: logged until the music plays.</summary>
        public void FadeOutMusic(int fade) => playback.Music($"fades out over {fade} ms");

        /// <summary>The song stops: logged until the music plays.</summary>
        public void StopMusic() => playback.Music("stops");

        /// <summary>The song's volume: logged until the music plays.</summary>
        public void SetMusicVolume(int volume) => playback.Music($"volume {volume}");

        /// <summary>The song's tempo: logged until the music plays.</summary>
        public void SetMusicTempo(int tempo) => playback.Music($"tempo {tempo}");

        void Fill()
        {
            renderTime.Start();
            renderedFrames += playback.Fill(ring, target);
            renderTime.Stop();
        }

        void Update()
        {
            if (ring == null) return;
            Fill();
            if (Time.unscaledTime < nextMissCheck) return;
            nextMissCheck = Time.unscaledTime + 1;
            long missed = ring.Missed;
            if (missed == missedLogged) return;
            Debug.LogWarning(FormattableString.Invariant($"[SOUND] the audio thread found no frames for {(missed - missedLogged) * 1000.0 / rate:0} ms: the main thread came late (-audio-latency raises the margin)"));
            missedLogged = missed;
        }

        void OnAudioFilterRead(float[] data, int channels) => ring?.Read(data, channels);

        void OnDestroy()
        {
            AudioSettings.OnAudioConfigurationChanged -= DeviceChanged;
            if (ring == null) return;
            if (source != null) source.Stop();
            Debug.Log(FormattableString.Invariant($"[SOUND] played {ring.Played * 1.0 / rate:0.0} s, missed {ring.Missed * 1000.0 / rate:0} ms; rendering {renderedFrames * 1.0 / rate:0.0} s took {renderTime.Elapsed.TotalMilliseconds:0} ms"));
        }
    }
}
