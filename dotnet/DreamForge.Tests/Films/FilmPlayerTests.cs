// SPDX-License-Identifier: GPL-3.0-only
// The films' player (Simulation/Screens/FilmPlayer.cs) against made-up films (AnmWriter), after revenloft-re
// tests/engine/cine/t_cine.c (play_frames, run_command): a frame's order (a voice at once, a music change after the old
// song's fade, then picture, queued sound and palette together), how long a frame stands (6 ticks with a picture command
// 3 or 8, 2 in the prologue, else the header's, 0 as 1: DF-E146), Esc peeked after the wait and left (DF-E148), other
// input doing nothing, the caption band, the music group of the ending without the living, the sounds left out, no film
// without a source or file (DF-E147) or from a file that is none, a damaged film ending where the damage begins, and
// cine_end's part left to the caller.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DreamForge.Formats;
using DreamForge.Simulation;
using DreamForge.Tests.Items;
using NUnit.Framework;

namespace DreamForge.Tests.Films
{
    public class FilmPlayerTests
    {
        const int W = AnmFile.Width, H = AnmFile.Height;
        const int SoundBase = 49, ScanEscape = 1, ScanA = 0x1e;

        static byte[] Picture(int colour) => Enumerable.Repeat((byte)colour, W * H).ToArray();

        /// <summary>A film's bytes as the source gives them, from byte <c>badFrom</c> on a read error; whether the player closed it.</summary>
        sealed class Source : MemoryStream
        {
            readonly int? badFrom;
            public bool Closed;
            public Source(byte[] bytes, int? badFrom = null) : base(bytes, false) => this.badFrom = badFrom;
            public override int Read(byte[] buffer, int offset, int count) =>
                Position + count > badFrom ? throw new IOException("made up") : base.Read(buffer, offset, count);
            protected override void Dispose(bool disposing)
            {
                Closed = true;
                base.Dispose(disposing);
            }
        }

        // A state without the game's files; every film is `film`; the streams it opened go to `opened`; `badFrom` as in Source.
        static GameState State(AnmWriter film, List<Source> opened = null, int? badFrom = null)
        {
            var bytes = film.ToArray();
            var g = new GameState { UiSoundBase = SoundBase };
            g.FilmSource = n =>
            {
                var s = new Source(bytes, badFrom);
                opened?.Add(s);
                return s;
            };
            return g;
        }

        /// <summary>What a film did, tick by tick: the events, each picture shown (its top left colour), each palette set (entry 1's red, -1 for none).</summary>
        sealed class Run
        {
            public readonly List<(int tick, GameEvent e)> Events = new List<(int, GameEvent)>();
            public readonly List<(int tick, int colour)> Shown = new List<(int, int)>();
            public readonly List<(int tick, int red)> Palettes = new List<(int, int)>();
            public int MostCalls;
            public bool Done;
            public int Ticks;
            public IEnumerable<GameEvent> Sound => Events.Select(x => x.e).Where(e => e.IsSoundCommand);
        }

        // Plays film `film` one tick at a time for at most `ticks` ticks; before each tick `input` (its number from 1) may
        // give input events; `seen` looks at the screen after each new picture.
        static Run Drive(GameState g, int film, Out<FilmResult> result, bool end = true, int ticks = 2000,
                         Func<int, Run, InputEvent[]> input = null, Action<Run> seen = null)
        {
            var run = new Run();
            int version = g.Screen.Version, palette = g.FilmPaletteVersion;
            void Look(int t)
            {
                while (g.Events.TryTake(out var e)) run.Events.Add((t, e));
                if (g.FilmPaletteVersion != palette)
                {
                    palette = g.FilmPaletteVersion;
                    run.Palettes.Add((t, g.FilmPalette?[3] ?? -1));
                }
                if (g.Screen.Version != version)
                {
                    version = g.Screen.Version;
                    run.Shown.Add((t, g.Screen.Full.Px[0]));
                    run.MostCalls = Math.Max(run.MostCalls, g.Screen.Full.Ops.Count);
                    seen?.Invoke(run);
                }
            }
            var runner = new SequenceRunner(FilmPlayer.Play(g, film, result, end), g);
            var r = runner.Advance(0, null);
            Look(0);
            for (int t = 1; r.Kind != RequestKind.Done && t <= ticks; t++)
            {
                r = runner.Advance(1, input?.Invoke(t, run));
                Look(t);
                run.Ticks = t;
            }
            run.Done = r.Kind == RequestKind.Done;
            return run;
        }

        /// <summary>
        /// t_cine play_frames.1 and .7, run_command: a voice plays at its command, before the frame is shown; a music command fades
        /// the old song out and waits for it (the old picture stands meanwhile), then starts its group with a fade; only then
        /// the new picture shows, the queued sound plays and the new palette is set, in the same tick; the frame's wait counts
        /// from its start, the fade included; the end stops the sound.
        /// </summary>
        [Test]
        public void AFramesVoiceComesAtOnceItsPictureSoundAndPaletteAfterTheMusicWait()
        {
            var film = new AnmWriter(1)
                .Frame(Anm.Clear(), Anm.PaletteRamp(0), Anm.ScreenOf(Picture(1)))
                .Frame(Anm.Voice(7), Anm.Music(0x15, 0), Anm.Sound(5), Anm.ScreenOf(Picture(2)), Anm.PaletteRamp(1))
                .Frame(Anm.Columns());          // frame 1's tick went by in the fade (the wait counts from the frame's start): frame 2 holds its picture
            var g = State(film);
            MusicPlayer.Play(g, 2, MusicPlayer.LevelSong);
            while (g.Events.TryTake(out _)) { }
            var result = new Out<FilmResult>();
            var run = Drive(g, 1, result);

            Assert.That(run.Done && result.Value == FilmResult.Played, Is.True);
            Assert.That(run.Shown.Take(2), Is.EqualTo(new[] { (0, 1), (run.Shown[1].tick, 2) }), "frame 0 at once, then frame 1");
            int voice = run.Events.First(x => x.e.Kind == GameEventKind.PlaySample).tick;
            int shown = run.Shown[1].tick;
            Assert.That(voice, Is.EqualTo(1), "the voice at its command, when frame 1 begins");
            Assert.That(shown, Is.GreaterThan(voice + 40), "frame 1 shows after the old song's fade (2500 ms)");
            Assert.That(run.Events.Where(x => x.e.Kind == GameEventKind.PlayMusic).Select(x => x.tick), Is.EqualTo(new[] { shown }), "the new song with the picture");
            Assert.That(run.Palettes.Take(2), Is.EqualTo(new[] { (0, 1), (shown, 2) }), "each palette with its picture");
            Assert.That(run.Shown[2].tick, Is.EqualTo(shown + FilmPlayer.TimedTicks), "frame 1 stood no more: its tick went by in the fade");
            Assert.That(run.Sound.Select(e => e.Kind), Is.EqualTo(new[]
            {
                GameEventKind.PlaySample, GameEventKind.FadeOutMusic, GameEventKind.StopMusic, GameEventKind.PlayMusic,
                GameEventKind.PlaySample, GameEventKind.StopSample,
            }), "voice, fade, wait, music, the queued sound after it, the sound stopped at the end");
            var samples = run.Sound.Where(e => e.Kind == GameEventKind.PlaySample).Select(e => (e.Sound.File, e.Sound.Sample));
            Assert.That(samples, Is.EqualTo(new[] { (SoundQueue.VoicesFile, 7), (SoundQueue.EffectsFile, SoundBase + 5) }));
        }

        /// <summary>
        /// t_cine play_frames.2 and .5: a frame with a picture command 3 or 8 stands 6 ticks (the prologue 2), any other the
        /// header's ticks, and 0 in the header as 1 (DF-E146); no frame mark is left after the last frame (the caller's next
        /// wait counts from its own start); the film's palette is black from the start, set again only when it changed and let
        /// go at the end, and the whole screen keeps its picture and fill as its only calls however many frames run.
        /// </summary>
        [TestCase(1, 3, 3, 6)]
        [TestCase(12, 3, 3, 2)]
        [TestCase(10, 0, 1, 6)]
        public void AFrameStandsSixTicksWithAPictureCommandElseTheHeadersTicks(int number, int header, int untimed, int timed)
        {
            var film = new AnmWriter(header)
                .Frame(Anm.ScreenOf(Picture(1)))
                .Frame(Anm.Columns())
                .Frame(Anm.PlanesOf(Picture(3)))
                .Frame(Anm.PaletteRamp())
                .Frame(Anm.ScreenOf(Picture(4)));
            var g = State(film);
            var result = new Out<FilmResult>();
            var run = Drive(g, number, result);

            Assert.That(run.Done && result.Value == FilmResult.Played, Is.True);
            var at = run.Shown.Select(s => s.tick).ToList();
            Assert.That(at.Zip(at.Skip(1), (a, b) => b - a).Take(4), Is.EqualTo(new[] { untimed, timed, timed, untimed }), "the waits of frames 0 to 3");
            Assert.That(run.Ticks - at[4], Is.EqualTo(untimed), "the last frame stands its ticks too");
            Assert.That(g.Clock.FrameMark, Is.EqualTo(0u), "no frame mark left");
            Assert.That(run.Palettes, Is.EqualTo(new[] { (0, 0), (at[3], 1), (run.Ticks, -1) }), "black from the start, set with frame 3, let go at the end");
            Assert.That(run.MostCalls, Is.EqualTo(2), "the fill and the picture");
        }

        /// <summary>
        /// t_cine play_frames.3 and .4: Esc pressed in frame 0 or 1 ends the film after that frame's wait, the next frame
        /// unshown, with Aborted; the key stays pending (DF-E148); the file is closed; the end stops the sound, clears the
        /// whole screen, lets the film's palette go and shows the pointer again.
        /// </summary>
        [TestCase(0)]
        [TestCase(1)]
        public void EscEndsTheWholeFilmAfterTheFramesWait(int frame)
        {
            var film = new AnmWriter(3);
            for (int k = 0; k < 4; k++) film.Frame(Anm.ScreenOf(Picture(k + 1)));
            var opened = new List<Source>();
            var g = State(film, opened);
            var result = new Out<FilmResult>();
            bool hidden = false;
            var run = Drive(g, 1, result,
                            input: (t, r) => r.Shown.Count == frame + 1 && r.Shown[frame].tick == t - 1 ? new[] { InputEvent.KeyDown(ScanEscape) } : null,
                            seen: r => hidden |= g.FilmHidesPointer);

            Assert.That(run.Done && result.Value == FilmResult.Aborted, Is.True);
            Assert.That(run.Shown.Select(s => s.colour), Is.EqualTo(Enumerable.Range(1, frame + 1).Append(IndexedCanvas.Clear)), "the frames up to it, then the cleared screen");
            Assert.That(run.Ticks - run.Shown[frame].tick, Is.EqualTo(3), "after the frame's wait");
            Assert.That(Keyboard.NextEvent(g, false), Is.EqualTo(FilmPlayer.KeyEscape), "Esc only peeked");
            Assert.That(opened.Single().Closed, Is.True, "the file closed");
            Assert.That(run.Sound.Last().Kind, Is.EqualTo(GameEventKind.StopSample));
            Assert.That(g.Screen.Full.Px.All(k => k == IndexedCanvas.Clear) && g.Screen.FullOpen, Is.True, "the whole screen cleared, still open");
            Assert.That(g.FilmPalette, Is.Null, "the film's palette let go");
            Assert.That(hidden && !g.FilmHidesPointer, Is.True, "the pointer hidden while it ran, shown again");
        }

        /// <summary>
        /// t_cine play_frames.3: a key other than Esc, a click, or Esc let go before the frame's wait ends do nothing; the
        /// film runs to its end.
        /// </summary>
        [TestCase("key")]
        [TestCase("click")]
        [TestCase("esc let go")]
        public void OtherInputDoesNothing(string what)
        {
            var film = new AnmWriter(3);
            for (int k = 0; k < 3; k++) film.Frame(Anm.ScreenOf(Picture(k + 1)));
            var g = State(film);
            var result = new Out<FilmResult>();
            var run = Drive(g, 1, result, input: (t, r) =>
            {
                switch (what)
                {
                    case "key": return t == 1 ? new[] { InputEvent.KeyDown(ScanA) } : null;
                    case "click": return t == 1 ? new[] { InputEvent.Pointer(1, 100, 100) } : t == 2 ? new[] { InputEvent.Pointer(0, 100, 100) } : null;
                    default: return t == 1 ? new[] { InputEvent.KeyDown(ScanEscape) } : t == 2 ? new[] { InputEvent.KeyUp(ScanEscape) } : null;
                }
            });

            Assert.That(run.Done && result.Value == FilmResult.Played, Is.True);
            Assert.That(run.Shown.Select(s => s.colour), Is.EqualTo(new[] { 1, 2, 3, IndexedCanvas.Clear }));
        }

        /// <summary>
        /// t_cine play_frames.2 and .6: from a caption command on, every frame fills the band (rows 320 to 399) with colour 0
        /// and prints string 0x324 + index centred from row 320, a line each 16 rows, in the command's font, over the picture;
        /// the caption off leaves the band cleared and prints nothing.
        /// </summary>
        [Test]
        public void ACaptionStandsInItsBandUntilTheNextCaptionCommand()
        {
            var film = new AnmWriter(1)
                .Frame(Anm.ScreenOf(Picture(9)))
                .Frame(Anm.Caption(1, 6))
                .Frame(Anm.Columns())
                .Frame(Anm.Caption(0, 6))
                .Frame(Anm.Columns());
            var g = State(film);
            var empty = Array.Empty<byte>();
            var font = InventoryScreenTests.Sprites(GameFont.Characters, 15, Enumerable.Repeat((byte)8, GameFont.Characters).ToArray());
            var files = new Dictionary<string, byte[]>
            {
                ["RES0"] = InventoryScreenTests.Res(empty, empty, empty, empty, empty, font, font),
                ["T"] = Strings(FilmPlayer.CaptionString + 1, string.Join(" ", Enumerable.Repeat("abcd", 12))),
            };
            g.Art = new ScreenArt(name => files.TryGetValue(name, out var f) ? f : throw new FileNotFoundException(name));
            var frames = new List<string>();
            var result = new Out<FilmResult>();
            Drive(g, 1, result, seen: r =>
            {
                var page = g.Screen.Full;
                if (r.Shown.Count > 5) return;
                var lines = page.Ops.Where(o => o.What == IndexedCanvas.Op.Kind.Draw && o.Picture.Res == "RES0")
                                .GroupBy(o => (o.Y, o.Picture.Entry)).Select(l => $"{l.Key.Y}@{l.Min(o => o.X)} font {l.Key.Entry}");
                frames.Add($"picture {page.Px[100 * W]}, band {page.Px[399 * W]}, lines {string.Join(" ", lines)}");
            });

            Assert.That(frames, Is.EqualTo(new[]
            {
                "picture 9, band 9, lines ",
                "picture 9, band 0, lines 320@4 font 6 336@84 font 6",       // 8 words of 32 and 7 spaces of 8: 312 wide; then 4 words: 152
                "picture 9, band 0, lines 320@4 font 6 336@84 font 6",
                "picture 9, band 0, lines ",
                "picture 9, band 0, lines ",
            }));
        }

        // The game's strings file T (res_string_get): `count` strings, string `number` is `text`, the others empty.
        static byte[] Strings(int number, string text)
        {
            int count = number + 1;
            var b = new List<byte>(BitConverter.GetBytes(count));
            var body = System.Text.Encoding.ASCII.GetBytes(text);
            int at = 4 + 4 * count;
            for (int n = 0; n < count; n++)
            {
                b.AddRange(BitConverter.GetBytes(at));
                at += 2 + (n == number ? body.Length : 0);
            }
            for (int n = 0; n < count; n++)
            {
                int length = n == number ? body.Length : 0;
                b.Add((byte)length);
                b.Add((byte)(length >> 8));
                if (n == number) b.AddRange(body.Select(c => (byte)(c ^ 0xDC)));
            }
            return b.ToArray();
        }

        /// <summary>
        /// t_cine run_command (music): the group, in the ending without the living (film 11) 0x15 as 0x30, the song + 1
        /// (0xffff as 0), faded in at tempo and volume 100.
        /// </summary>
        [TestCase(10, 0x15, 0, 0x15, 1)]
        [TestCase(11, 0x15, 0, 0x30, 1)]
        [TestCase(11, 0x16, 2, 0x16, 3)]
        [TestCase(1, 0x13, -1, 0x13, 0)]
        public void TheMusicCommandStartsItsGroupAndSongPlusOne(int number, int group, int song, int wantGroup, int wantSong)
        {
            var g = State(new AnmWriter(1).Frame(Anm.Music(group, song)));
            g.Music.Tempo = 80;
            g.Music.Volume = 60;
            var result = new Out<FilmResult>();
            var run = Drive(g, number, result);

            var play = run.Sound.Single(e => e.Kind == GameEventKind.PlayMusic).Sound;
            Assert.That((play.Group, play.Song, play.Fade), Is.EqualTo((wantGroup, wantSong, g.Music.FadeTime)));
            Assert.That((g.Music.Tempo, g.Music.Volume), Is.EqualTo((100, 100)));
        }

        /// <summary>t_cine run_command (sound): sounds 3, 0xf and 0x88 are not played; the others from the UI sounds' base.</summary>
        [Test]
        public void SoundsThreeFifteenAndHex88AreLeftOut()
        {
            var film = new AnmWriter(1)
                .Frame(Anm.Sound(3)).Frame(Anm.Sound(0xf)).Frame(Anm.Sound(0x88)).Frame(Anm.Sound(4));
            var g = State(film);
            var run = Drive(g, 1, new Out<FilmResult>());

            var samples = run.Sound.Where(e => e.Kind == GameEventKind.PlaySample).Select(e => (e.Sound.File, e.Sound.Sample));
            Assert.That(samples, Is.EqualTo(new[] { (SoundQueue.EffectsFile, SoundBase + 4) }));
        }

        /// <summary>
        /// DF-E147: without a source, with a source that gives nothing, or with the file not found, no film runs and nothing
        /// changes; so too with a file that cannot be read or is no film (cut short in its header, no frames, a first frame
        /// that is none).
        /// </summary>
        [TestCase("no source")]
        [TestCase("nothing")]
        [TestCase("not found")]
        [TestCase("cannot be read")]
        [TestCase("two bytes")]
        [TestCase("zeros")]
        [TestCase("no frame")]
        public void WithoutAFileNoFilmRuns(string source)
        {
            var g = new GameState();
            if (source == "nothing") g.FilmSource = n => null;
            if (source == "not found") g.FilmSource = n => throw new FileNotFoundException("CINE01.ANM");
            if (source == "cannot be read") g.FilmSource = n => throw new IOException("CINE01.ANM");
            if (source == "two bytes") g.FilmSource = n => new MemoryStream(new byte[2], false);
            if (source == "zeros") g.FilmSource = n => new MemoryStream(new byte[200], false);
            if (source == "no frame") g.FilmSource = n => new MemoryStream(Enumerable.Repeat((byte)0xff, 200).ToArray(), false);
            int version = g.Screen.Version;
            var result = new Out<FilmResult> { Value = FilmResult.Played };
            var run = Drive(g, 1, result);

            Assert.That(run.Done && run.Ticks == 0 && result.Value == FilmResult.None, Is.True, "at once, no film");
            Assert.That(run.Events, Is.Empty);
            Assert.That((g.Screen.Version, g.Screen.FullOpen, g.FilmHidesPointer, g.FilmPalette), Is.EqualTo((version, false, false, (byte[])null)));
        }

        /// <summary>
        /// A film damaged on its way ends with the last whole frame, which stands its ticks: nothing of the damaged frame is
        /// heard or seen, the file is closed, and the screen and the pointer are the game's again.
        /// </summary>
        [TestCase("data that are none")]
        [TestCase("the file's end")]
        [TestCase("a read error")]
        public void ADamagedFilmEndsWhereTheDamageBegins(string damage)
        {
            var film = new AnmWriter(3)
                .Frame(Anm.PaletteRamp(), Anm.ScreenOf(Picture(1)))
                .Frame(Anm.ScreenOf(Picture(2)));
            int whole = film.ToArray().Length;
            if (damage == "the file's end") film.FramesInHeader = 4;
            else film.Frame(Anm.Voice(7), Anm.Screen(0x80)).Frame(Anm.ScreenOf(Picture(4)));      // a run without its colour
            var opened = new List<Source>();
            var g = State(film, opened, damage == "a read error" ? whole : (int?)null);
            var result = new Out<FilmResult>();
            var run = Drive(g, 1, result);

            Assert.That((run.Done, result.Value, opened.Single().Closed), Is.EqualTo((true, FilmResult.Played, true)));
            Assert.That(run.Shown, Is.EqualTo(new[] { (0, 1), (3, 2), (6, (int)IndexedCanvas.Clear) }), "the two whole frames, then the clear screen");
            Assert.That(run.Sound.Select(e => e.Kind), Is.EqualTo(new[] { GameEventKind.StopSample }), "not the damaged frame's voice, only the film's end");
            Assert.That((g.FilmHidesPointer, g.FilmPalette), Is.EqualTo((false, (byte[])null)));
        }

        /// <summary>Without its end the film leaves its last picture, its sound and the hidden pointer to the caller, who ends it later (as after the endings, the credits first).</summary>
        [Test]
        public void WithoutItsEndTheCallerEndsTheFilm()
        {
            var opened = new List<Source>();
            var g = State(new AnmWriter(1).Frame(Anm.Clear(), Anm.ScreenOf(Picture(2))), opened);
            var result = new Out<FilmResult>();
            var run = Drive(g, 10, result, end: false);

            Assert.That(run.Done && result.Value == FilmResult.Played && opened.Single().Closed, Is.True);
            Assert.That((g.Screen.Full.Px[0], g.FilmHidesPointer, run.Sound.Any(), g.FilmPalette != null), Is.EqualTo(((short)2, true, false, true)),
                        "the last picture stands in its palette, the pointer hidden, no stop");
            FilmPlayer.End(g);
            Assert.That(g.Events.TryTake(out var stop) && stop.Kind == GameEventKind.StopSample, Is.True);
            Assert.That((g.Screen.Full.Px[0], g.FilmHidesPointer, g.FilmPalette), Is.EqualTo((IndexedCanvas.Clear, false, (byte[])null)));
        }
    }
}
