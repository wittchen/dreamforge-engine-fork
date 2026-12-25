// SPDX-License-Identifier: GPL-3.0-only
// Menzoberranzan's films (MenzoFilms) with made-up files (DfaWriter): when each picture, sound and voice comes, Esc, the
// colours with their picture (DF-E320), the music, a damaged file. What starts them, with the game's data: MenzoStoryTests.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;
using DreamForge.Tests.Films;
using NUnit.Framework;

namespace DreamForge.Tests.Menzo
{
    public class MenzoFilmTests
    {
        const int ScanEscape = 1, ScanA = 0x1e, CombatSounds = 248;

        /// <summary>What a sequence did, tick by tick.</summary>
        sealed class Seen
        {
            public readonly List<(int Tick, GameEvent E)> Events = new List<(int, GameEvent)>();
            public readonly List<(int Tick, int Colour)> Shown = new List<(int, int)>();
            public readonly List<(int Tick, int Red)> Palettes = new List<(int, int)>();
            public int Ticks;
            public bool Done;
            public (int Tick, int File, int Sample)[] Samples => Events.Where(x => x.E.Kind == GameEventKind.PlaySample).Select(x => (x.Tick, x.E.Sound.File, x.E.Sound.Sample)).ToArray();
            public int[] Scenes => Events.Where(x => x.E.Kind == GameEventKind.Scene).Select(x => x.E.Value).ToArray();
            public bool Has(GameEventKind kind) => Events.Any(x => x.E.Kind == kind);
        }

        static Seen Drive(GameState g, IEnumerable<Request> sequence, int ticks = 20000, Func<int, Seen, InputEvent[]> input = null, int step = 1, Action<Seen> look = null)
        {
            var seen = new Seen();
            int version = g.Screen.Version, palette = g.FilmPaletteVersion;
            void Look(int t)
            {
                while (g.Events.TryTake(out var e)) seen.Events.Add((t, e));
                if (g.FilmPaletteVersion != palette) seen.Palettes.Add((t, g.FilmPalette?[3] ?? -1));
                if (g.Screen.Version != version) seen.Shown.Add((t, g.Screen.Full.Px[0]));
                palette = g.FilmPaletteVersion;
                version = g.Screen.Version;
                look?.Invoke(seen);
            }
            var runner = new SequenceRunner(sequence, g);
            var r = runner.Advance(0, null);
            Look(0);
            for (int t = step; r.Kind != RequestKind.Done && t <= ticks; t += step)
            {
                r = runner.Advance(step, input?.Invoke(t, seen));
                Look(t);
                seen.Ticks = t;
            }
            seen.Done = r.Kind == RequestKind.Done;
            return seen;
        }

        static byte[] Rows(int colour, int width = 8, int height = 400) => Enumerable.Repeat((byte)colour, width * height).ToArray();

        // A film of `frames` pictures, each of its own number (from 1) with a palette of that number.
        static DfaWriter Film(int frames)
        {
            var w = new DfaWriter(8, 400);
            for (int n = 0; n < frames; n++) w.Frame(DfaWriter.Palette((byte)(n % 63 + 1)), DfaWriter.Picture(Rows(n % 200 + 1)));
            return w;
        }

        static GameState State(int frames)
        {
            var bytes = Film(frames).ToArray();
            return new GameState { CombatSoundBase = CombatSounds, FilmSource = n => new MemoryStream(bytes, false) };
        }

        static Seen Play(GameState g, int film, Out<FilmResult> result = null, Func<int, Seen, InputEvent[]> input = null, int step = 1) =>
            Drive(g, MenzoFilms.Play(g, film, result ?? new Out<FilmResult>()), input: input, step: step);

        /// <summary>
        /// Six pictures a second are one each 166 ms from the first on, so the waits are 4, 3, 3, 3 ... ticks and the sixtieth
        /// stands where 60 times 166 ms are over; the film of nine a second has 111 ms, the logos' of ten 100. The rate in the
        /// file does not count.
        /// </summary>
        [TestCase(3, 166)]
        [TestCase(6, 111)]
        [TestCase(MenzoFilms.Logos, 100)]
        public void EachPictureStandsWhereItsTimeFromTheFirstIsOver(int film, int ms)
        {
            var seen = Play(State(61), film);
            Assert.That(seen.Shown.Take(61).Select(x => x.Colour), Is.EqualTo(Enumerable.Range(1, 61)), "every picture shows");
            for (int n = 0; n < 61; n++)
                Assert.That(seen.Shown[n].Tick, Is.EqualTo((int)Math.Ceiling(n * ms / 1000.0 * 1193182 / 65536)), $"picture {n}");
        }

        /// <summary>A pause of the machine holds pictures up; those after it come one each tick until the film is in time again, none is left out.</summary>
        [Test]
        public void AFilmThatIsLateCatchesUpWithoutLosingAPicture()
        {
            var g = State(30);
            var runner = new SequenceRunner(MenzoFilms.Play(g, 3, new Out<FilmResult>()), g);
            runner.Advance(0, null);
            runner.Advance(30, null);       // pictures 1 to 9 are due
            var shown = new List<(int, int)>();
            for (int t = 31; t < 50; t++)
            {
                runner.Advance(1, null);
                shown.Add((t, g.Screen.Full.Px[0]));
            }
            Assert.That(shown.Zip(shown.Skip(1), (a, b) => b.Item2 - a.Item2), Is.All.InRange(0, 1), "none left out");
            Assert.That(shown.Last().Item2, Is.EqualTo((int)(49 / (0.166 * 1193182 / 65536)) + 1), "in time again");
        }

        /// <summary>DF-E320: a picture's colours come with it, not while the one before still stands.</summary>
        [Test]
        public void TheColoursComeWithTheirPicture()
        {
            var seen = Play(State(5), 3);
            Assert.That(seen.Palettes.Take(5).Select(x => x.Tick), Is.EqualTo(seen.Shown.Take(5).Select(x => x.Tick)));
            Assert.That(seen.Palettes.Select(x => x.Red), Is.EqualTo(new[] { 1, 2, 3, 4, 5, -1 }), "and go at the end");
        }

        /// <summary>
        /// The sounds and voices of a film with their pictures: a sound by its RES6 entry, a voice by its number after the
        /// voices' base in RES10; the ship's sound comes back every sixth picture in its part and is stopped after it.
        /// </summary>
        [Test]
        public void SoundsAndVoicesComeWithTheirPictures()
        {
            int At(int frame) => MenzoFilms.Due(frame, 6);
            Assert.That(Play(State(161), 4).Samples, Is.EqualTo(new[] { (At(8), SoundQueue.EffectsFile, 0x9c), (At(0x5f), SoundQueue.VoicesFile, 0xf9) }));
            Assert.That(Play(State(362), 3).Samples, Is.EqualTo(new[] { (At(7), SoundQueue.EffectsFile, CombatSounds + 0x62), (At(0x107), SoundQueue.EffectsFile, CombatSounds + 0x62) }));
            Assert.That(Play(State(237), MenzoFilms.Ending).Samples, Is.EqualTo(new[]
                { (At(0x0b), SoundQueue.VoicesFile, 0x2a), (At(0x8a), SoundQueue.VoicesFile, 0xff), (At(0xa7), SoundQueue.VoicesFile, 0x100) }));
            var ship = Play(State(307), 5);
            Assert.That(ship.Samples.Where(s => s.File == SoundQueue.EffectsFile).Select(s => s.Tick), Is.EqualTo(Enumerable.Range(0, 0xd3).Where(n => n >= 0x3d && n % 6 == 0).Select(At)));
            Assert.That(ship.Events.Where(x => x.E.Kind == GameEventKind.StopSample).Select(x => x.Tick), Does.Contain(At(0xd3)));
        }

        /// <summary>A voice that is heard has its caption below the picture in German only.</summary>
        [Test]
        public void InGermanAVoiceHasItsCaption([Values] bool german)
        {
            var menzo = Menzoberranzan.Profile;
            byte[] Data(string name) => File.ReadAllBytes(GameData.Require(menzo.Key, name));
            var g = GameWorld.Create(menzo, LevelsFile.Open(GameData.Require(menzo.Key, "LEVELS.DAT")), Data, german);
            var film = Film(20).ToArray();
            g.FilmSource = n => new MemoryStream(film, false);
            int written = 0;
            var seen = Drive(g, MenzoFilms.Play(g, MenzoFilms.Ending, new Out<FilmResult>()), look: _ => written = Math.Max(written, g.Screen.FullOpen ? g.Screen.Full.Px.Skip(0x140 * 320).Where((c, k) => k % 320 >= 8 && c != IndexedCanvas.Clear).Count() : 0));
            Assert.That(seen.Samples.Count(s => s.File == SoundQueue.VoicesFile), Is.EqualTo(1));
            Assert.That(written > 50, Is.EqualTo(german));
        }

        /// <summary>The music at the first picture; the second ending keeps that of the first until picture 0xba and has its own from 0xc6.</summary>
        [Test]
        public void TheMusicStartsWithTheFirstPicture()
        {
            var seen = Play(State(20), 8);
            var music = seen.Events.First(x => x.E.Kind == GameEventKind.PlayMusic);
            Assert.That(music.Tick, Is.Zero);

            var g = State(325);
            MusicPlayer.Play(g, 0x25, 1);
            while (g.Events.TryTake(out _)) { }
            var end = Play(g, MenzoFilms.EndingSecond);
            Assert.That(end.Events.Where(x => x.E.Kind == GameEventKind.FadeOutMusic).Select(x => x.Tick), Is.EqualTo(new[] { MenzoFilms.Due(0xba, 6) }));
            Assert.That(end.Events.Any(x => x.E.Kind == GameEventKind.PlayMusic && x.Tick < MenzoFilms.Due(0xba, 6)), Is.False, "nothing new till then");
            Assert.That((g.Music.Group, g.Music.Song), Is.EqualTo((0x25, 0)));
        }

        /// <summary>A file that is no film is none (the placard stands in); one cut short ends where the damage begins, and the screen is the game's again.</summary>
        [Test]
        public void ADamagedFileDoesNotStopTheGame()
        {
            var result = new Out<FilmResult>();
            var g = new GameState { FilmSource = n => new MemoryStream(new byte[200], false) };
            Assert.That((Play(g, 3, result).Done, result.Value), Is.EqualTo((true, FilmResult.None)));

            var bytes = Film(10).ToArray();
            g = new GameState { FilmSource = n => new MemoryStream(bytes, 0, bytes.Length * 2 / 3, false) };
            var seen = Play(g, 3, result);
            Assert.That((seen.Done, result.Value, g.FilmHidesPointer, g.FilmPalette), Is.EqualTo((true, FilmResult.Played, false, (byte[])null)));
            Assert.That(seen.Shown.Count, Is.InRange(5, 8));
        }

        /// <summary>Esc ends the film with the next picture, which does not show; another key and the mouse do nothing.</summary>
        [Test]
        public void OnlyEscapeEndsAFilm()
        {
            var result = new Out<FilmResult>();
            var seen = Play(State(40), 3, result, (t, _) => t == 5 ? new[] { InputEvent.KeyDown(ScanA), InputEvent.KeyUp(ScanA), InputEvent.Pointer(1, 100, 100) } : null);
            Assert.That(result.Value, Is.EqualTo(FilmResult.Played));
            Assert.That(seen.Ticks, Is.EqualTo(MenzoFilms.Due(39, 6) + 1));

            seen = Play(State(40), 3, result, (t, _) => t == 11 ? new[] { InputEvent.KeyDown(ScanEscape) } : null);
            Assert.That(result.Value, Is.EqualTo(FilmResult.Aborted));
            Assert.That(seen.Ticks, Is.EqualTo(MenzoFilms.Due(4, 6)), "at the picture after the key");
            Assert.That(seen.Shown.Select(x => x.Colour), Is.EqualTo(new[] { 1, 2, 3, 4, IndexedCanvas.Clear }), "which does not show");
        }
    }
}
