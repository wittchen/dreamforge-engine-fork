// SPDX-License-Identifier: GPL-3.0-only
// The music module (Simulation/Sound/MusicPlayer; revenloft-re src/engine/audio/music.c) and a level's music
// (Simulation/World/LevelEntry; src/game/level/load.c level_enter). The rules after revenloft-re's tests/engine/audio/t_snd.c
// with tests/expected/code2/snd.txt ("music_switch", "music_start", "set_volume", "wait_fade").
using System.Collections.Generic;
using System.Linq;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;
using DreamForge.Tests.World;
using NUnit.Framework;

namespace DreamForge.Tests.Sound
{
    public class MusicPlayerTests
    {
        static List<string> Taken(GameState g)
        {
            var list = new List<string>();
            while (g.Events.TryTake(out var e)) if (e.IsSoundCommand) list.Add(e.ToString());
            return list;
        }

        // The songs' commands only (played, stopped, faded out): the redraws of a level entry run the ambience, which sets the
        // volume and tempo by the nearest hostile figure as the original's (main.c:157).
        static List<string> Songs(GameState g) => Taken(g).Where(e => !e.StartsWith("SetMusic")).ToList();

        const string Stop = "StopMusic(the music stops)";

        /// <summary>
        /// snd_music_switch: the song that plays stops; a song still loaded goes on where it was halted, faded in from silence
        /// with its own tempo, or at once with the music's tempo; a song not loaded fades in from its beginning (DF-E140, fixed;
        /// the original stayed silent, snd "music_switch case 16": only the stop, cur=4).
        /// </summary>
        [Test]
        public void SwitchResumesALoadedSongAndFadesAnUnloadedOneInFromItsStart()
        {
            var g = new GameState();
            MusicPlayer.Play(g, 9, 1);
            MusicPlayer.Start(g, 2);
            Assert.That(Taken(g), Is.EqualTo(new[]
            {
                "PlayMusic(music group 9 song 1 at volume 100, tempo 100)", Stop, "PlayMusic(music group 9 song 2 at volume 100, tempo 100)",
            }), "song 1 started, then halted for song 2");
            MusicPlayer.Switch(g, 1, 2500);
            Assert.That(Taken(g), Is.EqualTo(new[] { Stop, "PlayMusic(music group 9 song 1 resumed at volume 100, its tempo kept, faded in over 2500 ms)" }),
                        "song 1 was loaded: it goes on, faded in, its tempo untouched (music.c:603-606)");
            MusicPlayer.Switch(g, 2, 0);
            Assert.That(Taken(g), Is.EqualTo(new[] { Stop, "PlayMusic(music group 9 song 2 resumed at volume 100, tempo 100)" }), "without a fade: at once, with the tempo set");

            MusicPlayer.Play(g, 9, 2);              // as a conversation brings back song 2: the group played anew, only song 2 loaded
            Taken(g);
            MusicPlayer.Switch(g, 1, 2500);
            Assert.That(Taken(g), Is.EqualTo(new[] { Stop, "PlayMusic(music group 9 song 1 at volume 100, tempo 100, faded in over 2500 ms)" }),
                        "DF-E140 fixed: song 1 is not loaded, so it fades in from its start (the original stayed silent)");
            Assert.That((g.Music.Song, g.Music.Playing, g.Music.Loaded[1]), Is.EqualTo((1, true, true)), "song 1 plays and is loaded");
        }

        /// <summary>
        /// snd_music_set_volume (music.c:810-821, Thomas, 20.12.2026: as the original's): the volume is kept, but the driver
        /// takes it only when the song plays at its full volume 100: not while a fade runs, not after a fade in to less than 100.
        /// </summary>
        [Test]
        public void TheVolumeReachesTheSongOnlyAtTheDriversFullVolume()
        {
            var g = new GameState();
            g.Clock.Ticks = 1000;
            MusicPlayer.Play(g, 9, 1);
            MusicPlayer.SetVolume(g, 97);
            Assert.That(Taken(g).Last(), Is.EqualTo("SetMusicVolume(music volume 97)"), "started at 100: the driver takes it");
            MusicPlayer.SetVolume(g, 98);
            Assert.That(Taken(g), Is.Empty, "now at 97: kept only");
            Assert.That(g.Music.Volume, Is.EqualTo(98));

            MusicPlayer.SetVolume(g, 100);
            MusicPlayer.Start(g, 2);
            Taken(g);
            MusicPlayer.Switch(g, 1, 2500);         // song 1 fades in from silence to 100 over 46 ticks
            Taken(g);
            g.Clock.Ticks += 45;
            Assert.That(MusicPlayer.SequenceVolume(g), Is.EqualTo(97), "a tick before the fade's end");
            MusicPlayer.SetVolume(g, 99);
            Assert.That(Taken(g), Is.Empty, "in the middle of the fade: kept only");
            g.Clock.Ticks += 1;
            Assert.That(MusicPlayer.SequenceVolume(g), Is.EqualTo(100), "the fade is over");
            MusicPlayer.SetVolume(g, 96);
            Assert.That(Taken(g), Is.EqualTo(new[] { "SetMusicVolume(music volume 96)" }), "at the driver's full volume it takes the new one");
        }

        /// <summary>
        /// snd_music_wait_fade: the game stands until the fade out has reached silence (what is left of 2500 ms: 46 ticks of
        /// 18.2 a second), then the song stops; without a song nothing waits; with the clock set back (a load) the fade is
        /// over; without a fade toward silence the original would hang, the fork stops at once (DF-E141).
        /// </summary>
        [Test]
        public void TheWaitForAFadeLastsWhatIsLeftOfItThenTheSongStops()
        {
            Assert.That(MusicPlayer.FadeTicks(2500), Is.EqualTo(46), "2500 ms over 100 steps: 302 driver services and one, 2.53 s");
            Assert.That(MusicPlayer.FadeTicks(2500, 55), Is.EqualTo(46), "a conversation's volume 0x37: 301 services and one");
            Assert.That(MusicPlayer.FadeTicks(50), Is.EqualTo(2), "50 ms: 7 services of 83 units for 100 steps of 5, and one: 67 ms, two ticks (pfa_seq.c ramp)");
            Assert.That(MusicPlayer.FadeTicks(2500, 0), Is.EqualTo(0), "no step: at once");
            var g = new GameState();
            g.Clock.Ticks = 500;
            MusicPlayer.Play(g, 9, 1);
            MusicPlayer.FadeOut(g, 2500);
            Assert.That(Taken(g).Last(), Is.EqualTo("FadeOutMusic(the music fades out over 2500 ms)"));
            g.Clock.Ticks += 20;
            g.Clock.FrameMark = 505;                // a frame marked before the fade began
            Assert.That(Wait(g), Is.EqualTo(26), "the 26 ticks left of the fade, not counted from the frame mark");
            Assert.That(g.Clock.FrameMark, Is.EqualTo(505u), "the frame mark stays for the frame's own wait");
            Assert.That(Taken(g), Is.EqualTo(new[] { Stop }), "then the song stops");
            Assert.That(g.Music.Song, Is.EqualTo(MusicState.None));
            Assert.That(Wait(g), Is.EqualTo(0), "no song: nothing to wait for");

            g.Music.FadeTime = 1000;                // the start option -music-fade 1000
            MusicPlayer.Play(g, 9, 1);
            MusicPlayer.FadeOut(g, g.Music.FadeTime);
            Assert.That(Wait(g), Is.EqualTo(19), "1000 ms: 19 ticks");
            g.Music.FadeTime = 0;                   // -music-fade 0: the fade in reads as a start, the volume follows at once
            MusicPlayer.SetVolume(g, 90);
            Taken(g);
            MusicPlayer.PlayFade(g, 9, 1, g.Music.FadeTime);
            Assert.That(Taken(g), Is.EqualTo(new[] { "PlayMusic(music group 9 song 1 at volume 90, tempo 100)", "SetMusicVolume(music volume 90)" }));

            MusicPlayer.Play(g, 9, 1);
            MusicPlayer.FadeOut(g, 2500);
            g.Clock.Ticks -= 10;
            Assert.That(Wait(g), Is.EqualTo(0), "the clock set back: the fade is over");

            MusicPlayer.Play(g, 9, 1);
            Taken(g);
            Assert.That(Wait(g), Is.EqualTo(0), "DF-E141: no fade toward silence, no wait");
            Assert.That(Taken(g), Is.EqualTo(new[] { Stop }), "the song stops at once");
        }

        /// <summary>
        /// A song that has played to its end by itself (the driver's status DONE; in S the songs 1 of the groups 16, 17, 25, 30
        /// and 44 have no loop) is only forgotten by snd_music_fade_out and snd_music_wait_fade: no fade, no stop, no wait
        /// (music.c:698, :771), also when a load set the clock back on the way. A song before its end, and one that loops, are
        /// faded out and waited for (46 ticks of 2500 ms).
        /// </summary>
        [Test]
        public void ASongThatEndedByItselfIsForgottenWithoutAWait()
        {
            var g = new GameState();
            g.Music.SongIntervals = (group, k) => group == 44 && k == 1 ? 120 : -1;     // one second, then its end of track; the rest loop
            g.Clock.Ticks = 1000;

            MusicPlayer.PlayFade(g, 44, 1, 2500);
            g.Clock.Ticks += 19;                    // 120 intervals, the first service and one for its phase: 122 services, 18.5 ticks
            Taken(g);
            MusicPlayer.FadeOut(g, 2500);
            Assert.That(Wait(g), Is.EqualTo(0), "the song has ended: nothing to wait for (the fork waited 46 ticks)");
            Assert.That(Taken(g), Is.Empty, "no fade, no stop: the song ended by itself");
            Assert.That((g.Music.Song, g.Music.Playing), Is.EqualTo((MusicState.None, false)), "forgotten");

            MusicPlayer.PlayFade(g, 44, 1, 2500);   // the title's music, then a load from the menu
            g.Clock.Ticks += 15;
            g.Clock.RebaseBootTicks(7);
            g.Clock.Ticks = 7;                      // the save's clock (GameState.Load)
            g.Clock.Ticks += 4;
            MusicPlayer.FadeOut(g, 2500);
            Assert.That(Wait(g), Is.EqualTo(0), "ended after 19 ticks of real time, though the load set the clock back");

            MusicPlayer.PlayFade(g, 44, 1, 2500);
            g.Clock.Ticks += 18;
            MusicPlayer.FadeOut(g, 2500);
            Assert.That(Wait(g), Is.EqualTo(46), "a tick before its end: the fade is waited for");

            MusicPlayer.PlayFade(g, 44, 1, 2500);
            g.Clock.Ticks += 5;
            g.Clock.RebaseBootTicks(2);
            g.Clock.Ticks = 2;                      // a load right after the song began
            MusicPlayer.FadeOut(g, 2500);
            Assert.That(Wait(g), Is.EqualTo(46), "5 ticks of real time: still playing, though the clock went back");

            MusicPlayer.PlayFade(g, 9, 1, 2500);
            g.Clock.Ticks += 100000;
            MusicPlayer.FadeOut(g, 2500);
            Assert.That(Wait(g), Is.EqualTo(46), "a song that loops never ends by itself");
            Assert.That(Taken(g).Last(), Is.EqualTo(Stop), "it stops after the wait");
        }

        // Runs snd_music_wait_fade; the ticks it stood.
        static int Wait(GameState g)
        {
            uint start = g.Clock.Ticks;
            var runner = new SequenceRunner(MusicPlayer.WaitFade(g), g);
            for (var r = runner.Advance(0, null); r.Kind != RequestKind.Done; r = runner.Advance(1, null)) { }
            return (int)(g.Clock.Ticks - start);
        }

        /// <summary>The start option -music-fade: milliseconds 0 to 60000 into the world rules; a bad value or none changes nothing.</summary>
        [Test]
        public void TheFadeTimeOptionSetsTheWorldsFades()
        {
            var w = new WorldRules();
            var set = GameProfile.MusicFadeFromArguments(new[] { "player", "-MUSIC-FADE", " 800 " }, w, out var errors);
            Assert.That((w.MusicFade, set.Count, errors.Count), Is.EqualTo((800, 1, 0)));
            foreach (var bad in new[] { "-1", "60001", "x" })
            {
                var v = new WorldRules();
                Assert.That(GameProfile.MusicFadeFromArguments(new[] { "-music-fade", bad }, v, out errors), Is.Empty, bad);
                Assert.That((v.MusicFade, errors.Count), Is.EqualTo((-1, 1)), bad);
            }
            Assert.That(GameProfile.MusicFadeFromArguments(new[] { "-card-pace", "3" }, w, out errors), Is.Empty);
        }

        /// <summary>
        /// level_enter: a level whose music already plays (its group, song 1) keeps it without a break; another group, or song
        /// 2 of the same group, fades out while the level is read, the entry waits for the fade (46 ticks), and the level's
        /// group fades in with song 1 over 2500 ms.
        /// </summary>
        [Test]
        public void ALevelOfAnotherMusicWaitsForTheFadeAndFadesItsOwnIn()
        {
            var g = TestWorld.New();
            g.LevelSource = n =>
            {
                var lv = TestWorld.NewLevel();
                lv.Header.Music = (byte)(n == 6 || n == 7 ? 16 : 13);
                return lv;
            };
            MusicPlayer.Play(g, 13, MusicPlayer.LevelSong);
            Taken(g);
            Assert.That(Enter(g, 5), Is.Empty, "level 5 has group 13 too: no wait");
            Assert.That(Songs(g), Is.Empty, "and the music goes on");

            Assert.That(Enter(g, 6), Is.EqualTo(new[] { 46 }), "level 6 has group 16: the fade waited for");
            Assert.That(Songs(g), Is.EqualTo(new[]
            {
                "FadeOutMusic(the music fades out over 2500 ms)", Stop, $"PlayMusic(music group 16 song 1 at volume {g.Music.Volume}, tempo {g.Music.Tempo}, faded in over 2500 ms)",
            }));

            MusicPlayer.Start(g, MusicPlayer.NearSong);     // a hostile figure near
            Taken(g);
            Assert.That(Enter(g, 7), Is.EqualTo(new[] { 46 }), "the same group, but song 2: the level's song 1 fades in after the wait");
            Assert.That(Songs(g).Last(), Does.StartWith("PlayMusic(music group 16 song 1 at volume").And.EndWith("faded in over 2500 ms)"));

            MusicPlayer.SetEnabled(g, false);
            Taken(g);
            Assert.That(Enter(g, 5), Is.Empty, "the music off: no fade, no wait");
            Assert.That((Songs(g).Count, g.Music.Group), Is.EqualTo((0, 16)), "nothing plays, the last group stays");
        }

        // Enters level `level`; the waits (WaitInput's ticks) on the way.
        static List<int> Enter(GameState g, int level)
        {
            var waits = new List<int>();
            var runner = new SequenceRunner(g.EnterLevel(level), g);
            int guard = 0;
            for (var r = runner.Advance(0, null); r.Kind != RequestKind.Done; r = runner.Advance(System.Math.Max(1, r.WaitTicks), null))
            {
                if (r.Kind == RequestKind.WaitInput) waits.Add(r.WaitTicks);
                if (++guard > 1000) Assert.Fail("the entry never ends");
            }
            return waits;
        }

        sealed class Bytes : IOptionsStore
        {
            public byte[] File;
            public byte[] Read() => File;
            public bool Write(byte[] bytes) => false;
        }

        /// <summary>
        /// options_load (menu.c:127-136) at a start of the program: with the music byte of GAME.OPT off, the music is off and a
        /// level's entry plays nothing; on, the level's music fades in.
        /// </summary>
        [TestCase(0, false)]
        [TestCase(1, true)]
        public void TheOptionsFileSwitchesTheMusic(int music, bool plays)
        {
            var g = TestWorld.New();
            g.LevelSource = n =>
            {
                var lv = TestWorld.NewLevel();
                lv.Header.Music = 21;
                return lv;
            };
            g.Music.Enabled = !plays;
            g.Options.Store = new Bytes { File = new byte[] { 3, 1, 1, 1, 1, 70, 1, (byte)music, 9, 0, 1, 0, 0, 0 } };
            Assert.That(OptionsFile.Load(g), Is.True);
            Assert.That(g.Music.Enabled, Is.EqualTo(plays));
            Enter(g, 5);
            var songs = Songs(g);
            Assert.That(songs.Count, Is.EqualTo(plays ? 1 : 0), "the level's music, or none");
            if (plays) Assert.That(songs[0], Does.StartWith("PlayMusic(music group 21 song 1 at volume 100,").And.EndWith("faded in over 2500 ms)"));
        }

        /// <summary>
        /// The round trip of the music after a load (and the smoke test of the level's music on real data): the quick start
        /// plays its level's group, song 1; a game saved in level 5 and loaded into a game in level 7 fades level 5's group
        /// in, as save_read enters the saved level (level_enter's music rule).
        /// </summary>
        [Test]
        public void ALoadedGameFadesItsLevelsMusicIn()
        {
            var g = TestWorld.QuickStart();
            Assert.That((g.Music.Group, g.Music.Song), Is.EqualTo((g.Here.Data.Header.Music, MusicPlayer.LevelSong)), "the quick start's level music");
            Assert.That(Songs(g).Last(), Does.Contain("song 1 at volume 90,"), "at game_init's volume 0x5a, which every new state of S starts with");
            TestWorld.RunClicking(g, g.EnterLevel(5));
            int five = g.Here.Data.Header.Music;
            var store = new MemorySaveStore();
            Assert.That(SaveGames.Save(g, store, 2, "MUSIC"), Is.True, "saved");

            var h = TestWorld.QuickStart();
            TestWorld.RunClicking(h, h.EnterLevel(7));
            Assert.That(h.Music.Group, Is.Not.EqualTo(five), "levels 5 and 7 play different groups");
            Taken(h);
            var loaded = new Out<bool>();
            TestWorld.RunClicking(h, SaveGames.Load(h, store, 2, loaded));
            Assert.That(loaded.Value, Is.True, "loaded");
            Assert.That((h.Music.Group, h.Music.Song), Is.EqualTo((five, MusicPlayer.LevelSong)), "level 5's music");
            Assert.That(Songs(h).Last(), Does.StartWith($"PlayMusic(music group {five} song 1 at volume").And.EndWith("faded in over 2500 ms)"), "faded in");
        }
    }
}
