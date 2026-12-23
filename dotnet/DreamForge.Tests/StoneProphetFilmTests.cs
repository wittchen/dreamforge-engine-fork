// SPDX-License-Identifier: GPL-3.0-only
// Stone Prophet's films and scenes in its world, with the game's files: the tracks, every film once from its first picture
// to its last, what starts them, what they do to the game, film 0x0b with its hours, films 0x0c and 0x0d, the credits and
// the start. Where only what surrounds a film counts, a short made-up one stands in for the game's.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;
using DreamForge.Tests.Films;
using DreamForge.Tests.World;
using NUnit.Framework;

namespace DreamForge.Tests
{
    public class StoneProphetFilmTests
    {
        static readonly GameProfile Prophet = StoneProphet.Profile;

        static byte[] Read(string name) => File.ReadAllBytes(name.Contains('/') ? FilmPath(name) : GameData.Require(Prophet.Key, name));

        static string FilmPath(string name)
        {
            string folder = Path.GetDirectoryName(GameData.Require(Prophet.Key, "RES10"));
            string path = Directory.EnumerateFiles(folder, Path.GetFileName(name), new EnumerationOptions { MatchCasing = MatchCasing.CaseInsensitive, RecurseSubdirectories = true }).FirstOrDefault();
            if (path == null) Assert.Ignore("the game copy has no films");
            return path;
        }

        static GameState New() => GameWorld.Create(Prophet, LevelsFile.Open(GameData.Require(Prophet.Key, "LEVELS.DAT")), Read);

        static SaveGame Save()
        {
            var saves = DataPaths.SaveFiles(GameData.Require(Prophet.Key, "INIT"), DataPaths.Folders(Prophet.Key, null));
            if (saves.Count == 0) Assert.Ignore("SAVE01/SAVE.DAT not found");
            return SaveGame.Open(saves[0], Prophet.Saves);
        }

        // Two pictures for every film, with a track that says and plays nothing.
        internal static GameState Short(GameState g, Func<int, byte[]> track = null)
        {
            var film = new DfaWriter(8, 400);
            for (int n = 0; n < 2; n++) film.Frame(DfaWriter.Picture(new byte[8 * 400]));
            var bytes = film.ToArray();
            g.FilmSource = n => new MemoryStream(bytes, false);
            g.FilmTrackSource = n => new MemoryStream(track?.Invoke(n) ?? new byte[0], false);
            return g;
        }

        static GameState Start(int level = -1, int col = 0, int row = 0)
        {
            var g = New();
            Short(g);
            TestWorld.RunClicking(g, GameWorld.Start(g, Save()));
            if (level >= 0) Go(g, level, col, row);
            while (g.Events.TryTake(out _)) { }
            return g;
        }

        static void Go(GameState g, int level, int col, int row) => TestWorld.RunClicking(g, PartyMotion.Teleport(g, 0, 0, col, row, 0, level));

        static ProphetHooks Hooks(GameState g) => (ProphetHooks)g.Story;

        static List<GameEvent> Run(GameState g, IEnumerable<Request> sequence, Func<int, InputEvent[]> input = null, bool ends = true, int ticks = 60000)
        {
            var events = new List<GameEvent>();
            var runner = new SequenceRunner(sequence, g);
            var r = runner.Advance(0, null);
            for (int t = 1; r.Kind != RequestKind.Done && t <= ticks; t++)
            {
                r = runner.Advance(1, input?.Invoke(t));
                while (g.Events.TryTake(out var e)) events.Add(e);
                if (!ends && events.Any(e => e.Kind == GameEventKind.Defeat)) return events;
            }
            while (g.Events.TryTake(out var e)) events.Add(e);
            Assert.That(r.Kind, Is.EqualTo(RequestKind.Done), "the sequence ends");
            return events;
        }

        static InputEvent[] Clicks(int tick) => new[] { InputEvent.Pointer(tick / 12 % 2 == 0 ? Mouse.ButtonLeft : 0, 0x40, 0xe4) };

        static int[] Scenes(IEnumerable<GameEvent> events) => events.Where(e => e.Kind == GameEventKind.Scene).Select(e => e.Value).ToArray();

        static byte[] Words(params int[] words) => words.SelectMany(w => new[] { (byte)w, (byte)(w >> 8) }).ToArray();

        // ------------------------------------------------------------------ the files

        [Test]
        public void ATrackIsItsListsAndTheEventsOfEachPicture()
        {
            var track = ActTrack.Read(Words(7, 9, -1, 3, -1, -51, 2, -50, 7, -1, -1, -52, 3, -51, -4, -1, -50));
            Assert.That((track.Lines.ToArray(), track.Sounds.ToArray(), track.Length), Is.EqualTo((new[] { 7, 9 }, new[] { 3 }, 3)));
            Assert.That(track.At(0).Select(e => (e.Kind, e.Value)), Is.EqualTo(new[] { (ActEventKind.Music, 2), (ActEventKind.Line, 7) }));
            Assert.That(track.At(1), Is.Empty);
            Assert.That(track.At(2).Select(e => (e.Kind, e.Value)), Is.EqualTo(new[] { (ActEventKind.Sound, 3), (ActEventKind.Music, ActTrack.FadeOut) }));
            Assert.That((track.At(3), track.At(-1)), Is.EqualTo((new ActEvent[0], new ActEvent[0])));
        }

        /// <summary>All 36 films of the game are there, each with a track as long as itself whose lines have a caption; one of each number runs from its first picture to its last, in its time.</summary>
        [Test]
        public void EveryFilmOfTheGameRuns()
        {
            var g = New();
            Assert.That(ProphetFilms.Files.Length, Is.EqualTo(36));
            for (int file = 0; file < ProphetFilms.Files.Length; file++)
            {
                string name = ProphetFilms.Files[file];
                int frames, number = ProphetFilms.NumberOf(file);
                using (var film = DfaFile.Open(new MemoryStream(Read(name)), "")) frames = film.Frames;
                bool speaks = number == ProphetFilms.Film10 || number == ProphetFilms.Film12;
                if (!speaks)
                {
                    var track = ActTrack.Read(Read(ProphetFilms.Tracks[file]));
                    var events = Enumerable.Range(0, track.Length).SelectMany(track.At).ToList();
                    Assert.That(track.Length, Is.InRange(frames - 1, Math.Max(frames, 500)), name);
                    foreach (var e in events.Where(e => e.Kind == ActEventKind.Line && e.Value != ActTrack.ClearLine)) Assert.That(g.Art.Text(g.Art.FilmTextBase + e.Value), Is.Not.Null, $"{name}: line {e.Value}");
                }
                if (file != Enumerable.Range(0, file + 1).First(n => ProphetFilms.NumberOf(n) == number)) continue;
                var result = new Out<FilmResult>();
                uint start = g.Clock.Ticks;
                Run(g, ProphetFilms.Play(g, file, result, speaks ? 0x48 : -1));
                Assert.That((result.Value, g.FilmPalette), Is.EqualTo((FilmResult.Played, (byte[])null)), name);
                if (!speaks) Assert.That(g.Clock.Ticks - start, Is.EqualTo(MenzoFilms.Due(frames - 1, 6) + 1), name);
                else Assert.That(g.Clock.Ticks - start, Is.GreaterThanOrEqualTo(MenzoFilms.Due(80, 6)), name);
            }
        }

        /// <summary>DF-E506: a line stands as a caption when it cannot be heard, until the track takes it away.</summary>
        [TestCase(true)]
        [TestCase(false)]
        public void AVoiceThatIsNotHeardIsACaption(bool sound)
        {
            var g = New();
            SoundQueue.SetEnabled(g, sound);
            Short(g, n => Words(0, -1, -1, -50, 0, -1));
            var runner = new SequenceRunner(ProphetFilms.Play(g, ProphetFilms.FileOf(ProphetFilms.Opening), new Out<FilmResult>()), g);
            runner.Advance(0, null);
            var rows = Enumerable.Range(0, g.Screen.Full.Px.Length).Where(k => k % 320 >= 8 && g.Screen.Full.Px[k] != IndexedCanvas.Clear).Select(k => k / 320).Distinct().ToList();
            if (sound) Assert.That(rows, Is.Empty);
            else Assert.That((rows.Count > 5, rows.Min() >= 0x140), Is.EqualTo((true, true)));
        }

        /// <summary>The bases the program takes from INIT for the films' music, their voices and the texts after films 0x0c and 0x0d.</summary>
        [Test]
        public void TheBasesAreInits()
        {
            var init = Read("INIT");
            Assert.That(new[] { 45, 20, 37 }.Select(n => Decals.TextureBase(init, n)), Is.EqualTo(new[] { 50, 0, 1098 }));
        }

        // ------------------------------------------------------------------ which file, and what a film does

        [Test]
        public void TheProgramChoosesTheVersion()
        {
            var g = Start();
            int At(int hour, int film) { g.Clock.TimeOfDay = hour << 16; return ProphetFilmsRun.VersionOf(g, film); }
            foreach (int film in new[] { ProphetFilms.Fifth, ProphetFilms.Tenth })
                Assert.That(new[] { 3, 4, 20, 21 }.Select(h => At(h, film)), Is.EqualTo(new[] { 1, 0, 0, 1 }), $"film {film}");
            Assert.That(ProphetFilmsRun.VersionOf(g, ProphetFilms.Third), Is.Zero);
            g.SetQuestFlag(5);
            Assert.That(ProphetFilmsRun.VersionOf(g, ProphetFilms.Third), Is.EqualTo(1));
            int living = g.Party.Count(c => c != null && c.Status < CombatRules.StatusDead);
            Assert.That(ProphetFilmsRun.VersionOf(g, ProphetFilms.Film0D), Is.EqualTo(living).And.GreaterThan(0));
            for (int n = 1; n <= 4; n++)
                foreach (int film in new[] { ProphetFilms.Film0D, ProphetFilms.Film0C, ProphetFilms.Film11 }) Assert.That(ProphetFilms.FileOf(film, n), Is.GreaterThanOrEqualTo(0));
        }

        /// <summary>A film from a script: the play screen is back after it, the music of before as well, and the effect is done, also after Esc.</summary>
        [TestCase(false)]
        [TestCase(true)]
        public void AFilmLeadsBackIntoTheGame(bool escape)
        {
            var g = Start();
            MusicPlayer.Play(g, 5, 1);
            int time = g.Clock.GameClock;
            var ends = new Out<int>();
            var events = Run(g, g.Story.TriggerStory(ProphetFilms.Third, ends), t => escape && t % 40 == 0 ? new[] { InputEvent.KeyDown(FilmPlayer.KeyEscape) } : null);
            Assert.That(Scenes(events), Is.EqualTo(new[] { ProphetFilms.Third }));
            Assert.That((g.Screen.FullOpen, g.FilmHidesPointer, g.FilmPalette, ends.Value), Is.EqualTo((false, false, (byte[])null, 0)));
            Assert.That((g.Music.Group, g.Music.Song, g.TestQuestFlag(0x7a) != 0), Is.EqualTo((5, 1, true)));
            Assert.That(g.Clock.GameClock, Is.EqualTo(time), "the game's clock stands");
        }

        /// <summary>From a conversation the film leads back to the conversation's screen.</summary>
        [Test]
        public void AFilmLeadsBackToTheScreenOfAConversation()
        {
            var g = Start();
            var page = g.Screen.OpenFull();
            page.Fill(0x42);
            g.Screen.FullOverPlay = true;
            Run(g, g.Story.PlayScene(ProphetFilms.Third));
            Assert.That((g.Screen.FullOpen, g.Screen.FullOverPlay, g.Screen.Full.Px.All(p => p == 0x42)), Is.EqualTo((true, true, true)));
        }

        [Test]
        public void TheTenthFilmChangesTheLevelOnceForTheStory()
        {
            var g = Start(12, 5, 0xf);
            int items = g.Here.FloorItems.Count(f => f.Type == 0xa6), deeds = Hooks(g).Deeds;
            for (int n = 1; n <= 2; n++)
            {
                ProphetFilmsRun.Effect(g, ProphetFilms.Tenth);
                Assert.That((g.Here.FloorItems.Count(f => f.Type == 0xa6), Hooks(g).Deeds, g.TestQuestFlag(0x75) != 0), Is.EqualTo((items + 10 * n, deeds + 1, true)));
            }
            Assert.That((g.Here.Data.Header.FloorTile, g.Here.Data.HeaderBytes[7], g.Here.Data.HeaderBytes[8]), Is.EqualTo(((short)0x22, (byte)0x22, (byte)0)), "also in what a save keeps");
            Assert.That(g.Here.FloorItems.All(f => f.Cell == (f.Row >> 16) * g.Here.Data.Width + (f.Col >> 16)), Is.True);
        }

        // ------------------------------------------------------------------ films 0x0b to 0x0d

        static GameState InState2(int hours)
        {
            var g = Start(2, 0xc, 0x14);
            (Hooks(g).EndState, Hooks(g).Film0BPart, Hooks(g).EndBegan) = (ProphetFilmsEnd.State2, 1, g.Clock.GameClock);
            g.Clock.GameClock += hours * 0x438 + 1;
            return g;
        }

        /// <summary>DF-E507: the rule holds from 5 hours on; before that each hour shakes the view once.</summary>
        [TestCase(0, false)]
        [TestCase(1, false)]
        [TestCase(4, false)]
        [TestCase(5, true)]
        [TestCase(6, true)]
        [TestCase(40, true)]
        public void TheHourRuleHoldsFromFiveOn(int hours, bool end)
        {
            var g = InState2(hours);
            var events = Run(g, ProphetFilmsEnd.Step(g, Hooks(g)), Escapes, !end);
            Assert.That((events.Any(e => e.Kind == GameEventKind.Defeat), Hooks(g).EndHours, g.ViewSlide), Is.EqualTo((end, hours, 0)));
            if (end) Assert.That(Scenes(events), Is.EqualTo(new[] { ProphetFilms.Film0C }));
        }

        // Esc ends the credits; it is let go in between.
        static InputEvent[] Escapes(int tick) => tick % 50 == 0 ? new[] { InputEvent.KeyDown(FilmPlayer.KeyEscape) } : tick % 50 == 1 ? new[] { InputEvent.KeyUp(FilmPlayer.KeyEscape) } : null;

        [TestCase(false, false)]
        [TestCase(true, false)]
        [TestCase(true, true)]
        public void Ending0DShowsItsFilms(bool own, bool third)
        {
            var g = InState2(5);
            foreach (var c in g.Party) if (c != null) c.Status = own ? 0 : 0x80;
            if (third) g.SetQuestFlag(0x7a);
            g.Party.First(c => c != null).Items[PartyInventory.SlotHand0] = ProphetFilmsEnd.Item94;
            var events = Run(g, ProphetFilmsEnd.Step(g, Hooks(g)), Escapes, false);
            var films = new List<int> { ProphetFilms.Film0D };
            films.AddRange(Enumerable.Repeat(ProphetFilms.Film10, third ? 3 : 2));
            films.Add(ProphetFilms.Film11);
            films.AddRange(Enumerable.Repeat(ProphetFilms.Film12, own ? 3 : 4));
            Assert.That(Scenes(events), Is.EqualTo(films));
            Assert.That(events.Last().Kind, Is.EqualTo(GameEventKind.Defeat));
        }

        /// <summary>The exit of level 0x14 with a figure of type 1 near sets state 1, which leads to film 0x0b part 1, three records switched off and state 2. Without it nothing begins.</summary>
        [TestCase(true)]
        [TestCase(false)]
        public void TheExitOfLevel14SetsState1(bool near)
        {
            var g = Start(0x14, 0x27, 0xf);
            var hooks = Hooks(g);
            g.Here.Monsters.RemoveAll(m => m.Type == 1);
            if (near) ProphetHooks.Create(g, 1, (0x25 << 16) + 0x8000, (0xf << 16) + 0x8000);
            Run(g, ProphetFilmsEnd.WayTaken(g, hooks, 0x28, 0xf, 2, 0x14, 2));
            Assert.That((hooks.EndState, g.Here.Monsters.Any(m => m.Type == 1 && !m.Absent)), Is.EqualTo((near ? 1 : 0, false)));
            if (!near) return;
            Go(g, 2, 2, 0x14);
            var events = Run(g, ProphetFilmsEnd.Step(g, hooks));
            Assert.That(Scenes(events), Is.EqualTo(new[] { ProphetFilms.Film0B }));
            Assert.That((hooks.EndState, hooks.Film0BPart, hooks.EndHours, g.PartyX >> 16, g.PartyY >> 16, g.WorldActive), Is.EqualTo((2, 1, 0, 0xc, 0x14, 1)));
            Assert.That((g.TestQuestFlag(0x2a) != 0, g.PendingStoryEvent), Is.EqualTo((true, 0x54)));
            foreach (var (x, y) in new[] { (0xb, 0x13), (0xb, 0x15), (0xa, 0x14) })
                if (g.Here.Objects.Find(x, y) is CellRecord way) Assert.That(way.Flags & 4, Is.Zero, $"{x},{y}");
        }

        /// <summary>The other parts of film 0x0b, by place and state; each once and in this order.</summary>
        [Test]
        public void Film0BPlaysItsPartsInOrder()
        {
            var g = InState2(0);
            var hooks = Hooks(g);
            int[] Arrive(int old) => Scenes(Run(g, ProphetFilmsEnd.Arrived(g, hooks, old)));
            Go(g, ProphetDesert.Level, 0x95, 0xf0);
            Assert.That(hooks.Film0BPart, Is.EqualTo(2), "shown on the way");
            while (g.Events.TryTake(out _)) { }
            Assert.That(Arrive(ProphetDesert.Level), Is.Empty);
            g.PartyY = (0xfa << 16) + 0x8000;
            Assert.That(Arrive(ProphetDesert.Level), Is.EqualTo(new[] { ProphetFilms.Film0B }));
            Assert.That((hooks.Film0BPart, Arrive(ProphetDesert.Level).Length), Is.EqualTo((3, 0)));
            hooks.ItemTaken(ProphetFilmsEnd.Item94);
            Assert.That(Scenes(Run(g, ProphetFilmsEnd.Step(g, hooks))), Is.EqualTo(new[] { ProphetFilms.Film0B }));
            Assert.That((hooks.Film0BPart, g.PendingStoryEvent), Is.EqualTo((4, 0x55)));
        }

        /// <summary>A save keeps the state of ProphetFilmsEnd with its hours.</summary>
        [Test]
        public void ASaveKeepsTheStateOfFilm0B()
        {
            var g = InState2(3);
            var hooks = Hooks(g);
            (hooks.EndHours, hooks.Deeds) = (3, 6);
            var bytes = SaveGames.Files(g, "end")[SaveGames.SaveFile];
            var again = New();
            Short(again);
            TestWorld.RunClicking(again, GameWorld.Start(again, SaveGame.Parse(bytes, Prophet.Saves)));
            var now = Hooks(again);
            Assert.That((now.EndState, now.Film0BPart, now.EndBegan, now.EndHours, now.Deeds), Is.EqualTo((hooks.EndState, 1, hooks.EndBegan, 3, 6)));
        }

        // ------------------------------------------------------------------ scenes, defeat, start, credits

        /// <summary>Each scene of the scripts runs to its end in its level and gives the world back.</summary>
        [TestCase(0x14, 4)]
        [TestCase(0x15, 2)]
        [TestCase(0x16, ProphetDesert.Level)]
        [TestCase(0x17, 0x14)]
        [TestCase(0x19, ProphetDesert.Level)]
        [TestCase(0x1b, 0x14)]
        [TestCase(0x1c, 2)]
        public void TheScenesRun(int scene, int level)
        {
            Scene(scene, level, false);
            Scene(scene, level, true);
        }

        // In step mode a turn snaps to quarters, which the scenes' own small turns must not.
        static void Scene(int scene, int level, bool steps)
        {
            var g = Start(level, 5, 0x12);
            g.StepMovement = steps;
            g.SetFacing(180);
            g.SetQuestFlag(0x73);
            g.SetQuestFlag(0x74);
            g.HeldItem = scene == 0x1b ? 0x1ed : 0x1f1;
            var events = Run(g, g.Story.TriggerStory(scene, new Out<int>()), Clicks);
            Assert.That(Scenes(events).First(), Is.EqualTo(scene));
            Assert.That((g.Screen.FullOpen, g.WorldActive), Is.EqualTo((false, 1)));
            if (scene == 0x17) Assert.That((Scenes(events).Skip(1), g.PartyX >> 16, g.PartyY >> 16, g.Facing), Is.EqualTo((new[] { ProphetFilms.Second }, 7, 0xf, 90)));
            if (scene == 0x16) Assert.That(g.Here.Data.At(0xd, 0xe0).WallType, Is.EqualTo(0x23));
            if (scene == 0x1b) Assert.That((g.TestQuestFlag(0x68) != 0, g.HeldItem), Is.EqualTo((true, -1)));
            if (scene == 0x1c) Assert.That((g.TestQuestFlag(0x69) != 0, g.HeldItem), Is.EqualTo((true, -1)));
        }

        [Test]
        public void TheStartPlaysTheIntroOnceOrTheChosenFilms()
        {
            int[] Seen(ProgramConfig config)
            {
                var g = New();
                Short(g);
                var events = new List<GameEvent>();
                var runner = new SequenceRunner(Prophet.World.Main(g, Save(), config), g);
                bool title = false;
                for (int t = 0; t < 6000 && !title; t++)
                {
                    runner.Advance(1, Escapes(config.Films == null ? 1 : t));
                    title = g.Screen.FullOpen && g.ScreenPalette == ProphetTitle.Layout.TitlePalette && g.FilmPalette == null && g.Music.Group == 1;
                    while (g.Events.TryTake(out var e)) events.Add(e);
                }
                Assert.That((title, g.Here, config.IntroDone), Is.EqualTo((true, (LevelState)null, true)));
                return Scenes(events);
            }
            var program = new ProgramConfig();
            Assert.That(Seen(program), Is.EqualTo(new[] { ProphetFilms.Logos }), "the title's menu and a new game show the others");
            Assert.That(Seen(program), Is.Empty, "once in a start of the program");
            Assert.That(Seen(new ProgramConfig { Films = new[] { 35, ProgramConfig.Credits } }), Is.Empty);
        }

        /// <summary>The credits' letters are dark at both edges of the window, and the last line has left it at the end.</summary>
        [Test]
        public void TheCreditsFadeAtTheEdgesAndEnd()
        {
            Assert.That(new[] { 0, 0x33, 0x34, 0x35, 0x37, 0x51, 0x52, 0xb0 }.Select(ProphetFilmsCredits.Shade), Is.EqualTo(new byte[] { 0, 0, 0, 1, 2, 0xf, 0xf, 0xf }));
            Assert.That((ProphetFilmsCredits.Shade(0x134), ProphetFilmsCredits.Shade(0x133), ProphetFilmsCredits.Shade(0x100)), Is.EqualTo(((byte)0, (byte)1, (byte)0xf)));
            var g = New();
            uint start = g.Clock.Ticks;
            Run(g, ProphetFilmsCredits.Run(g));
            Assert.That(g.Clock.Ticks - start, Is.GreaterThanOrEqualTo(2 * ProphetFilmsCredits.Frames));
            Assert.That(g.FilmHidesPointer, Is.False);
        }
    }
}
