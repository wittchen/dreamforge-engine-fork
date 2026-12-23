// SPDX-License-Identifier: GPL-3.0-only
// The sound in Unity: the audio engine's frames through an AudioSource's filter (docs/architecture.md, "Presentation").
using System;
using DreamForge.Core;
using DreamForge.Simulation;
using UnityEngine;

namespace DreamForge.Audio
{
    /// <summary>
    /// Plays the simulation's sound commands in Unity. The main thread hands each command to <see cref="SoundPlayback"/>,
    /// which reads the sample or the music's group and queues it; Unity's audio thread renders the audio engine's frames in OnAudioFilterRead of
    /// an AudioSource that loops a silent clip, taking the queued commands before each block, as revenloft-re's SDL program
    /// renders in SDL's audio callback. So the engine's 120 Hz clock follows the frames played, and a halt of the main
    /// thread (a level's load) leaves no gap. With <c>-mute</c> there is no AudioSource: nothing renders, the commands are
    /// logged. The log says at the start the rate and Unity's DSP buffer, and at the end what was played and what it cost.
    /// One output lasts as long as a game is played (<see cref="End"/>) on an object of its own that a scene's load doesn't destroy: a sample
    /// that plays goes on across a change of scene, as in the original across a change of level, and every new
    /// SimulationHost gets the same output.
    /// </summary>
    [NotOriginal(NotOriginalKind.Addition, "Unity's side of the sound output; revenloft-re's SDL program pulls the frames on SDL's audio thread (audio.c)")]
    public sealed class SoundOutput : MonoBehaviour, ISoundOutput
    {
        /// <summary>The sound options of this start of the program, read once.</summary>
        static AudioOptions options;

        /// <summary>The output of this run of the program; null before the first game and after its object is gone (Unity's null).</summary>
        static SoundOutput current;

        volatile SoundPlayback playback; // rendered by the audio thread; replaced when the output device changes
        volatile bool rendering;         // an AudioSource feeds the audio thread
        AudioSource source;
        int rate;
        SoundFiles files;

        /// <summary>
        /// The sound output for the game <paramref name="gameKey"/>, whose files come from its data folder
        /// (<paramref name="dataFolderOverride"/> as its LevelLoader has it). The first call of a run makes the output on an
        /// object of its own that outlasts the scenes; every later one gives the same output and only names the game that
        /// plays now. <paramref name="host"/> is the object of the LevelLoader that asks; the output doesn't live on it.
        /// </summary>
        public static SoundOutput Attach(GameObject host, string gameKey, string dataFolderOverride)
        {
            if (options == null)
            {
                options = AudioOptions.FromArguments(Environment.GetCommandLineArgs());
                foreach (string given in options.Given) Debug.Log($"[SOUND] given on the command line: {given}");
                foreach (string error in options.Errors) Debug.LogWarning($"[SOUND] {error}");
            }
            if (current == null)
            {
                var keep = new GameObject("DreamForge sound output");
                DontDestroyOnLoad(keep);
                current = keep.AddComponent<SoundOutput>();
                current.Begin();
            }
            current.files.Use(gameKey, dataFolderOverride);
            return current;
        }

        /// <summary>The game is left for the game list in the same process (GameStart.Leave): the sound ends, the next game makes a new output.</summary>
        public static void End()
        {
            if (current != null) Destroy(current.gameObject);
            current = null;
        }

        void Begin()
        {
            files = new SoundFiles((string g, string name, string over, out string error) => DataPaths.Resolve(g, name, over, out error), line => Debug.LogWarning(line));
            rate = AudioSettings.outputSampleRate;
            bool device = rate >= AudioContext.MinRate && rate <= AudioContext.MaxRate;
            if (!device)
            {
                Debug.LogWarning($"[SOUND] Unity gives an output rate of {rate} Hz: no sound device, every command is logged");
                rate = 44100;                                  // only the log's lengths use it
            }
            playback = Make(device ? options : AudioOptions.FromArguments(new[] { AudioOptions.MuteOption }));
            if (options.Mute)
            {
                if (device) Debug.Log("[SOUND] muted: nothing plays, every command is logged");
                return;
            }
            AudioSettings.OnAudioConfigurationChanged += DeviceChanged;   // without a device too: one may come
            if (device) Listen();
        }

        /// <summary>The source whose filter gives Unity's audio thread the engine's frames.</summary>
        void Listen()
        {
            rendering = true;
            source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0;
            source.loop = true;
            source.clip = AudioClip.Create("DreamForge sound", rate, 2, rate, false);   // silent: the filter writes the frames
            source.Play();
            AudioSettings.GetDSPBufferSize(out int dsp, out int buffers);
            Debug.Log($"[SOUND] plays at {rate} Hz on Unity's audio thread, DSP buffer {dsp} frames x {buffers}");
        }

        /// <summary>The engine at the current rate, reading the files of the game that plays.</summary>
        SoundPlayback Make(AudioOptions given) =>
            new SoundPlayback(rate, given, files.Read, line => Debug.Log(line), files.ReadMusic, files.Timbres);

        /// <summary>
        /// Another output device (headphones, a display's speakers): Unity stops the sources and may change the rate. The
        /// engine starts anew at the new rate (a sample that played is cut, the song that played starts again from its beginning) and the source plays again.
        /// The first device of a program that started without one is heard from here on.
        /// </summary>
        void DeviceChanged(bool deviceWasChanged)
        {
            int now = AudioSettings.outputSampleRate;
            bool usable = now >= AudioContext.MinRate && now <= AudioContext.MaxRate;
            if (source == null && !usable) return;
            if (usable && (now != rate || source == null))
            {
                Played();
                rate = now;
                var old = playback;
                playback = Make(options);
                playback.ContinueMusicFrom(old);
            }
            if (source == null)
            {
                Listen();
                return;
            }
            source.Play();
            Debug.Log($"[SOUND] the output device changed: plays at {rate} Hz");
        }

        /// <summary>Plays sample <paramref name="sample"/> of RES file <paramref name="file"/> at <paramref name="volume"/> (0 to 255), cutting the one that plays.</summary>
        public void PlaySample(int sample, int file, int volume) => playback.PlaySample(sample, file, volume);

        /// <summary>Stops the sample that plays.</summary>
        public void StopSample() => playback.StopSample();

        /// <summary>The PC speaker's beep.</summary>
        public void Beep() => playback.Beep();

        /// <summary>Song <paramref name="song"/> of group <paramref name="group"/> in place of the one that plays (SoundPlayback.PlayMusic).</summary>
        public void PlayMusic(int group, int song, int fade, int volume, int tempo, bool resume) =>
            playback.PlayMusic(group, song, fade, volume, tempo, resume);

        /// <summary>The song fades out over <paramref name="fade"/> ms.</summary>
        public void FadeOutMusic(int fade) => playback.FadeOutMusic(fade);

        /// <summary>The song stops; its place is kept.</summary>
        public void StopMusic() => playback.StopMusic();

        /// <summary>The music's volume (0 to 100).</summary>
        public void SetMusicVolume(int volume, bool always) => playback.SetMusicVolume(volume, always);

        /// <summary>The music's tempo in percent.</summary>
        public void SetMusicTempo(int tempo) => playback.SetMusicTempo(tempo);

        void OnAudioFilterRead(float[] data, int channels)
        {
            if (rendering) playback?.Render(data, channels);
        }

        /// <summary>The log line of what the audio thread played and what rendering cost.</summary>
        void Played()
        {
            var p = playback;
            if (!rendering || p == null) return;
            Debug.Log(FormattableString.Invariant($"[SOUND] played {p.RenderedFrames * 1.0 / rate:0.0} s at {rate} Hz, {p.Applied} commands; rendering took {p.RenderTime.TotalMilliseconds:0} ms"));
        }

        void OnDestroy()
        {
            AudioSettings.OnAudioConfigurationChanged -= DeviceChanged;
            if (source != null) source.Stop();
            Played();
            rendering = false;
        }
    }
}
