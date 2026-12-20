// SPDX-License-Identifier: GPL-3.0-only
// The music of the sound output (Runtime/Audio/SoundPlayback.cs): the simulation's music commands as the driver calls of
// revenloft-re's music.c, on Unity's audio thread. The group and the timbres are built by the test (MusicFixtures); one
// smoke test plays the user's own game files.
using System.Collections.Generic;
using System.Linq;
using DreamForge.Audio;
using DreamForge.Formats;
using DreamForge.Tests.Music;
using NUnit.Framework;
using static DreamForge.Tests.Music.MusicFixtures;

namespace DreamForge.Tests.Audio
{
    public class MusicPlaybackTests
    {
        const int Rate = 22050;
        const int Group = 4;
        static readonly byte[] Timb = { 1, 0, 5, 0 };              // (patch 5, bank 0): T1

        /// <summary>An endless song on channel 2: program 5, volume 100, then key <paramref name="key"/> for 4 intervals in a FOR 0 loop.</summary>
        static byte[] Endless(byte key) => new byte[]
        {
            0xc1, 0x05, 0xb1, 0x07, 0x64,
            0xb1, 0x74, 0x00,                                        // FOR, count 0: for ever
            0x91, key, 0x64, 0x04, 0x04,                             // key, 4 intervals; wait 4
            0xb1, 0x75, 0x7f,                                        // NEXT
            0xff, 0x2f, 0x00,
        };

        /// <summary>A group as the game's: song 0 holds no note, songs 1 and 2 loop for ever.</summary>
        static readonly byte[] Xmidi = MakeXmidi(
            new SeqDef(new byte[] { 0xff, 0x2f, 0x00 }),
            new SeqDef(Endless(0x3c), Timb),
            new SeqDef(Endless(0x43), Timb));

        static SoundPlayback Make(List<string> log, params string[] args) =>
            new SoundPlayback(Rate, AudioOptions.FromArguments(args), (file, sample) => null, log.Add,
                group => group == Group ? Xmidi : null, () => new TimbreLibrary(MakeLibrary((0, 5, T1))));

        /// <summary>The audio thread renders <paramref name="frames"/> frames; their mean square.</summary>
        static double Play(SoundPlayback p, int frames)
        {
            var data = new float[2 * frames];
            p.Render(data, 2);
            return data.Sum(v => (double)v * v) / data.Length;
        }

        static double Seconds(SoundPlayback p, double s) => Play(p, (int)(s * Rate));

        /// <summary>
        /// As music.c calls the driver: a song started without a fade plays at sequence volume 100 and is heard (the start
        /// rewinds the volume set before it, pfa_seq_start); started with a fade it climbs from silence to the volume asked
        /// for; a volume asked later takes effect only while the song stands at 100 (snd_music_set_volume).
        /// </summary>
        [Test]
        public void AStartRewindsToFullVolumeAFadeClimbsFromSilenceAndTheVolumeFollowsOnlyAtFull()
        {
            var p = Make(new List<string>());
            p.PlayMusic(Group, 1, 0, 90, 105, false);
            double full = Seconds(p, 0.5);
            Assert.That(full, Is.GreaterThan(1e-5), "the song is heard");
            Assert.That((p.MusicSong, p.MusicState, p.MusicVolume), Is.EqualTo((1, SequenceStatus.Playing, 100)), "volume 90 set before the start, rewound to 100");
            p.SetMusicVolume(70);
            Play(p, 1);
            Assert.That(p.MusicVolume, Is.EqualTo(70), "at 100 the volume follows");
            p.SetMusicVolume(60);
            Play(p, 1);
            Assert.That(p.MusicVolume, Is.EqualTo(70), "below 100 it doesn't");

            p.PlayMusic(Group, 2, 2500, 90, 105, false);
            Seconds(p, 1);
            Assert.That(p.MusicSong, Is.EqualTo(2));
            Assert.That(p.MusicVolume, Is.InRange(20, 60), "a second into a fade of 2.5 s to 90");
            Seconds(p, 2);
            Assert.That(p.MusicVolume, Is.EqualTo(90), "the fade's end");
            p.SetMusicVolume(50);
            Play(p, 1);
            Assert.That(p.MusicVolume, Is.EqualTo(90), "faded in to 90: the volume no longer follows (the original's fault 4)");

            p.FadeOutMusic(500);
            Seconds(p, 1);
            Assert.That((p.MusicState, p.MusicVolume), Is.EqualTo((SequenceStatus.Playing, 0)), "faded out, playing on silently");
            Assert.That(Seconds(p, 0.2), Is.LessThan(full / 100), "far below the song at full volume");
        }

        /// <summary>
        /// Before a new song the music stops with the silent song 0, and the commands after it wait until the driver has
        /// played it to its end (snd_music_stop's wait): one service, then the new song starts.
        /// </summary>
        [Test]
        public void TheNextSongWaitsForTheSilentSong()
        {
            var p = Make(new List<string>());
            p.PlayMusic(Group, 1, 0, 100, 100, false);
            Seconds(p, 0.1);
            long taken = p.Applied;
            p.PlayMusic(Group, 2, 0, 100, 100, false);
            p.SetMusicTempo(102);
            Play(p, 1);
            Assert.That(p.Applied, Is.EqualTo(taken + 1), "the stop taken, the start waits for song 0");
            Assert.That(p.MusicSong, Is.EqualTo(-1));
            Play(p, Rate / AudioContext.ServicesPerSecond + 1);
            Assert.That(p.Applied, Is.EqualTo(taken + 3), "after one service: the start and the tempo");
            Assert.That((p.MusicSong, p.MusicState), Is.EqualTo((2, SequenceStatus.Playing)));
        }

        /// <summary>
        /// A song halted and switched back to goes on (snd_music_switch: resume, its volume set before and kept, no
        /// rewind), so the group stays loaded across the commands; a group other than the loaded one is loaded once.
        /// </summary>
        [Test]
        public void AHaltedSongResumesInTheGroupStillLoaded()
        {
            var log = new List<string>();
            var p = Make(log);
            p.PlayMusic(Group, 1, 0, 100, 100, false);
            Seconds(p, 0.3);
            p.StopMusic();
            Seconds(p, 0.1);
            Assert.That(p.MusicSong, Is.EqualTo(-1), "stopped");
            p.PlayMusic(Group, 1, 0, 80, 100, true);
            Assert.That(Seconds(p, 0.3), Is.GreaterThan(1e-5), "heard again");
            Assert.That((p.MusicSong, p.MusicState, p.MusicVolume), Is.EqualTo((1, SequenceStatus.Playing, 80)), "resumed at 80, not restarted at 100");
            Assert.That(log.Count(l => l.Contains("loaded")), Is.EqualTo(1), "the group loaded once");
            Assert.That(log.Last(), Is.EqualTo("[SOUND] music group 4 song 1 resumed at volume 80, tempo 100"));

            p.PlayMusic(Group + 1, 1, 0, 100, 100, false);
            Seconds(p, 0.2);
            Assert.That(log.Last(), Does.EndWith("; group 5: no such music entry"));
            Assert.That((p.MusicSong, p.MusicState), Is.EqualTo((1, SequenceStatus.Stopped)), "no group: the old one released, nothing plays");
        }

        /// <summary>Muted, every music command is logged and nothing is queued.</summary>
        [Test]
        public void MutedTheMusicIsLoggedOnly()
        {
            var log = new List<string>();
            var p = Make(log, "-mute");
            p.PlayMusic(Group, 1, 2500, 90, 100, false);
            p.FadeOutMusic(2500);
            p.SetMusicVolume(50);
            p.SetMusicTempo(105);
            p.StopMusic();
            Assert.That(Seconds(p, 0.2), Is.EqualTo(0.0));
            Assert.That(p.Applied, Is.Zero);
            Assert.That(log, Has.Count.EqualTo(5));
            Assert.That(log[0], Is.EqualTo("[SOUND] music group 4 song 1 at volume 90, tempo 100, faded in over 2500 ms; group 4 loaded, 3 songs (muted)"));
        }

        /// <summary>The user's own game: song 1 of the first group comes from RES5 with the timbres of SAMPLE.AD and is heard.</summary>
        [Test]
        public void SongOneOfTheFirstGroupOfTheGameIsHeard()
        {
            var files = new SoundFiles((string game, string name, string over, out string error) =>
            {
                error = null;
                return GameData.Require(game, name);
            }, w => Assert.Fail(w));
            files.Use("strahd", null);
            var log = new List<string>();
            var p = new SoundPlayback(Rate, null, files.Read, log.Add, files.ReadMusic, files.Timbres);
            p.PlayMusic(0, 1, 0, 100, 100, false);
            double energy = 0;
            for (int k = 0; k < 10 && energy == 0; k++) energy = Seconds(p, 0.5);
            Assert.That(energy, Is.GreaterThan(0), "heard within five seconds");
            Assert.That((p.MusicSong, p.MusicState), Is.EqualTo((1, SequenceStatus.Playing)));
            Assert.That(log.Single(), Does.Contain("group 0 loaded"));
        }
    }
}
