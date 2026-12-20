// SPDX-License-Identifier: GPL-3.0-only
// Strahd's ambience after each frame and the main loop's sound (Games/Strahd/StrahdAmbient, StrahdMainLoop; revenloft-re
// src/app/code2/main.c snd_update_ambient, snd_start_area_music, game_main_loop; src/game/monster/kinds.c
// mon_nearest_hostile_dist).
using System.Collections.Generic;
using System.Linq;
using DreamForge.Core;
using DreamForge.Games;
using DreamForge.Simulation;
using NUnit.Framework;

namespace DreamForge.Tests.World
{
    public class StrahdAmbientTests
    {
        const int Centre = 0x8000;

        static PlacedObject Figure(int type, int row, int col, bool absent = false)
        {
            var m = new PlacedObject { Type = type, Row = row, Col = col };
            m.Absent = absent;
            return m;
        }

        /// <summary>
        /// mon_nearest_hostile_dist: 15 with no figure; the larger of the column and row distance in 16.16, rounded (5.5
        /// cells count 6); figures of type 8, absent ones and those not hostile do not count; the nearest counts.
        /// </summary>
        [Test]
        public void TheNearestHostileFigureCountsByTheLargerAxisRounded()
        {
            var g = MonsterTests.World();
            g.PartyX = 10 << 16 | Centre;
            g.PartyY = 10 << 16 | Centre;
            Assert.That(StrahdAmbient.NearestHostileDistance(g), Is.EqualTo(StrahdAmbient.FarthestHostile), "no figure: 15");
            g.Here.Monsters.Add(Figure(1, 10 << 16 | Centre, 16 << 16));
            Assert.That(StrahdAmbient.NearestHostileDistance(g), Is.EqualTo(6), "5.5 columns, 0 rows: rounded to 6");
            g.Here.Monsters.Add(Figure(StrahdAmbient.SkippedType, 10 << 16 | Centre, 11 << 16 | Centre));
            g.Here.Monsters.Add(Figure(2, 10 << 16 | Centre, 11 << 16 | Centre, absent: true));
            g.Here.Monsters.Add(Figure(0x30, 10 << 16 | Centre, 11 << 16 | Centre));
            Assert.That(StrahdAmbient.NearestHostileDistance(g), Is.EqualTo(6), "type 8, an absent figure and one not hostile, each a cell away, do not count");
            g.Here.Monsters.Add(Figure(3, 13 << 16 | Centre, 11 << 16 | Centre));
            Assert.That(StrahdAmbient.NearestHostileDistance(g), Is.EqualTo(3), "1 column and 3 rows: the larger, 3");
        }

        /// <summary>
        /// snd_update_ambient's music: farther than one cell song 1 at volume 100 - (n - 1) and tempo 107 - (n - 1) / 2; within
        /// one cell song 2 at volume and tempo 100, which reach it (the driver's start rewinds the song to 100, so the volume
        /// passes music.c:815); away again, song 1 goes on where it was halted, faded in, and its volume waits for the fade's end.
        /// </summary>
        [Test]
        public void TheMusicFollowsTheNearestHostileFigure()
        {
            var g = MonsterTests.World();
            g.PartyX = 10 << 16 | Centre;
            g.PartyY = 10 << 16 | Centre;
            MusicPlayer.Play(g, 7, MusicPlayer.LevelSong);
            var figure = Figure(1, 10 << 16 | Centre, 15 << 16 | Centre);
            g.Here.Monsters.Add(figure);
            Music(g);
            StrahdAmbient.Update(g);
            Assert.That(Music(g), Is.EqualTo(new[] { "SetMusicVolume(music volume 96)", "SetMusicTempo(music tempo 105)" }), "5 cells: volume 96, tempo 105");
            figure.Col = 11 << 16 | Centre;
            StrahdAmbient.Update(g);
            Assert.That(Music(g), Is.EqualTo(new[] { "StopMusic(the music stops)", "PlayMusic(music group 7 song 2 at volume 96, tempo 105)", "SetMusicVolume(music volume 100)", "SetMusicTempo(music tempo 100)" }),
                        "1 cell: song 2, started at the driver's 100, so volume and tempo 100 reach it");
            Assert.That((g.Music.Song, g.Music.Volume, g.Music.Tempo), Is.EqualTo((2, 100, 100)));
            StrahdAmbient.Update(g);
            Assert.That(Music(g), Is.Empty, "song 2 plays already");
            figure.Col = 20 << 16 | Centre;
            StrahdAmbient.Update(g);
            Assert.That(Music(g), Is.EqualTo(new[] { "StopMusic(the music stops)", "PlayMusic(music group 7 song 1 resumed at volume 100, its tempo kept, faded in over 2500 ms)", "SetMusicTempo(music tempo 103)" }),
                        "10 cells: song 1 again, faded in; volume 91 kept only while it fades");
        }

        static string[] Music(GameState g)
        {
            var list = new List<string>();
            while (g.Events.TryTake(out var e)) if (e.IsSoundCommand) list.Add(e.ToString());
            return list.ToArray();
        }

        /// <summary>
        /// snd_start_area_music: the level's range, another at night from 21 to 4 o'clock, one of k by a random number
        /// ((unsigned)rng_next() * k / 0x8000), queued in slot 1 with priority 6; a level with one sound draws no number,
        /// a level without any queues nothing.
        /// </summary>
        [TestCase(11, 12, 7, 4)]
        [TestCase(11, 21, 11, 4)]
        [TestCase(11, 4, 11, 4)]
        [TestCase(11, 5, 7, 4)]
        [TestCase(6, 12, 34, 4)]
        [TestCase(28, 0, 32, 3)]
        [TestCase(1, 23, 15, 1)]
        [TestCase(7, 12, -1, 0)]
        public void TheAreaSoundIsTheLevelsByTheHour(int level, int hour, int first, int choices)
        {
            var g = MonsterTests.World();
            g.Level = level;
            g.Clock.TimeOfDay = hour << 16;
            g.Random.Seed(5);
            var reference = new OriginalRandom(5);
            StrahdAmbient.StartAreaSound(g);
            int want = first < 0 ? SoundState.None : choices > 1 ? first + (int)((uint)reference.Next() * (uint)choices / 0x8000) : first;
            var q = g.Sound.Slots;
            Assert.That((q[1].Sample, q[0].Sample), Is.EqualTo((want, SoundState.None)), "the request in slot 1");
            if (want != SoundState.None) Assert.That(q[1].Priority, Is.EqualTo(6));
            Assert.That(g.Random.Next(), Is.EqualTo(reference.Next()), "one random number drawn for a range, none otherwise");
        }

        /// <summary>
        /// snd_update_ambient draws one random number every frame, sound or not, and queues the area sound when it is
        /// above 998 of 1000 ((unsigned)(rng_next() * 1000) >> 15 > 0x3e6): 32 of 32768.
        /// </summary>
        [Test]
        public void EachFrameDrawsOneRandomNumberAndNowAndThenQueuesTheAreaSound()
        {
            var g = MonsterTests.World();
            g.Level = 1;                       // one area sound (15): no second number drawn
            g.Random.Seed(1);
            var reference = new OriginalRandom(1);
            int sounds = 0;
            for (int frame = 0; frame < 20000; frame++)
            {
                bool want = (int)((uint)(reference.Next() * 1000) >> 15) > 0x3e6;
                StrahdAmbient.Update(g);
                bool queued = g.Sound.Slots[1].Sample == 15;
                Assert.That(queued, Is.EqualTo(want), $"frame {frame}");
                if (queued) sounds++;
                g.Sound.Slots[1].Sample = SoundState.None;
            }
            Assert.That(sounds, Is.GreaterThan(0), "now and then");
            Assert.That(g.Random.Next(), Is.EqualTo(reference.Next()), "one number a frame");
        }

        /// <summary>
        /// The samples' lengths come from the game's data (GameWorld.Create: the RES entry's Creative Voice File): an effect
        /// of RES6 has a length of some ticks, an entry past the file's end has 0 (nothing plays), and a voice of RES10 has
        /// one when the CD folder is there, else none (-1). Only properties: no value of the game's data is written here.
        /// </summary>
        [Test]
        public void TheGamesDataGiveTheSamplesTheirLength()
        {
            var g = TestWorld.QuickStart();
            int effect = g.Sound.SampleTicks(SoundQueue.EffectsFile, g.UiSoundBase + StrahdRelics.ClosingSound);
            Assert.That(effect, Is.InRange(1, 30 * 19), "an effect plays some ticks, less than half a minute");
            Assert.That(g.Sound.SampleTicks(SoundQueue.EffectsFile, 100000), Is.EqualTo(0), "no such entry: nothing plays");
            int voice = g.Sound.SampleTicks(SoundQueue.VoicesFile, g.Dialogue.VoiceSoundBase);
            Assert.That(voice == -1 || voice > 0, Is.True, "a voice: its length, or none without the CD folder");
        }

        /// <summary>Smoke test: game_main_loop flushes the frame's queue once a frame after the frame is shown (snd_sfx_flush_queue).</summary>
        [Test]
        public void TheMainLoopPlaysTheFramesQueuedSound()
        {
            var g = TestWorld.QuickStart();
            while (g.Events.TryTake(out _)) { }
            SoundQueue.Queue(g, 77, SoundQueue.FullVolume, 0, 0);
            var runner = new SequenceRunner(StrahdMainLoop.Loop(g), g);
            var played = new List<int>();
            var r = runner.Advance(0, null);
            for (int t = 0; t < 6; t++)
            {
                while (g.Events.TryTake(out var e)) if (e.Kind == GameEventKind.PlaySample) played.Add(e.Sound.Sample);
                r = runner.Advance(1, null);
            }
            Assert.That(played.Count(s => s == 77), Is.EqualTo(1), "played once, at the first frame's end");
            Assert.That(played.First(), Is.EqualTo(77));
        }
    }
}
