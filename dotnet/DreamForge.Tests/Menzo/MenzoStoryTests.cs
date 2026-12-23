// SPDX-License-Identifier: GPL-3.0-only
// Menzoberranzan's films and scenes in its world, with the game's files: what starts them, what they do to the party, the
// world map's eighth place, the defeat, the ending, the start with the intro or the films of the start option, the credits,
// and every film of the game once from its first picture to its last. Where only what follows a film counts, a short
// made-up one stands in for the game's.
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

namespace DreamForge.Tests.Menzo
{
    public class MenzoStoryTests
    {
        static readonly GameProfile Menzo = Menzoberranzan.Profile;

        static byte[] Read(string name) => File.ReadAllBytes(name.Contains('/') ? FilmPath(name) : GameData.Require(Menzo.Key, name));

        static string FilmPath(string name)
        {
            string folder = Path.GetDirectoryName(GameData.Require(Menzo.Key, "RES10"));
            string path = Directory.EnumerateFiles(folder, Path.GetFileName(name), new EnumerationOptions { MatchCasing = MatchCasing.CaseInsensitive, RecurseSubdirectories = true }).FirstOrDefault();
            if (path == null) Assert.Ignore("the game copy has no films");
            return path;
        }

        static GameState New() => GameWorld.Create(Menzo, LevelsFile.Open(GameData.Require(Menzo.Key, "LEVELS.DAT")), Read);

        static SaveGame Save() => SaveGame.Open(GameData.RequireSave(Menzo.Key), Menzo.Saves);

        // The world from the game's save; its films are the game's, or two pictures each.
        static GameState Start(bool ownFilms = false)
        {
            var g = New();
            if (!ownFilms) Short(g);
            TestWorld.RunClicking(g, GameWorld.Start(g, Save()));
            while (g.Events.TryTake(out _)) { }
            g.Party[0].Status = g.Party[3].Status = 0;      // the save has two members
            return g;
        }

        static void Short(GameState g, int frames = 2)
        {
            var film = new DfaWriter(8, 400);
            for (int n = 0; n < frames; n++) film.Frame(DfaWriter.Picture(new byte[8 * 400]));
            var bytes = film.ToArray();
            g.FilmSource = n => new MemoryStream(bytes, false);
        }

        // Runs `sequence` in steps of `step` ticks and returns the events; `input` as in SequenceRunner.Advance.
        static List<GameEvent> Run(GameState g, IEnumerable<Request> sequence, int step = 1, int ticks = 30000, Func<int, InputEvent[]> input = null, bool ends = true)
        {
            var events = new List<GameEvent>();
            var runner = new SequenceRunner(sequence, g);
            var r = runner.Advance(0, null);
            for (int t = step; r.Kind != RequestKind.Done && t <= ticks; t += step)
            {
                r = runner.Advance(step, input?.Invoke(t));
                while (g.Events.TryTake(out var e)) events.Add(e);
                if (!ends && events.Any(e => e.Kind == GameEventKind.Defeat)) break;
            }
            while (g.Events.TryTake(out var e)) events.Add(e);
            if (ends) Assert.That(r.Kind, Is.EqualTo(RequestKind.Done), "the sequence ends");
            return events;
        }

        static int[] Scenes(IEnumerable<GameEvent> events) => events.Where(e => e.Kind == GameEventKind.Scene).Select(e => e.Value).ToArray();

        static (int, int, int) Place(GameState g) => (g.Level, g.PartyX >> 16, g.PartyY >> 16);

        static int Trigger(GameState g, int argument)
        {
            var ends = new Out<int>();
            Run(g, g.Story.TriggerStory(argument, ends), input: Clicks);
            return ends.Value;
        }

        // A player who clicks now and then, so that what is said goes on, and leaves a conversation by the right button after a while.
        static InputEvent[] Clicks(int tick) => new[] { InputEvent.Pointer(tick / 12 % 2 != 0 ? 0 : tick > 1500 ? Mouse.ButtonRight : Mouse.ButtonLeft, 0x40, 0xe4) };

        /// <summary>Every film of the game, from its first picture to its last, in its time.</summary>
        [Test]
        public void EveryFilmOfTheGameRuns()
        {
            var g = New();
            for (int film = 0; film < MenzoFilms.Files.Length; film++)
            {
                if (MenzoFilms.Files[film] == null) continue;
                int frames, width, height;
                using (var file = DfaFile.Open(new MemoryStream(Read(MenzoFilms.Files[film])), "")) (frames, width, height) = (file.Frames, file.Width, file.Height);
                Assert.That((width, height), Is.EqualTo((320, film == 6 ? 200 : 400)), $"film {film}");
                var result = new Out<FilmResult>();
                uint start = g.Clock.Ticks;
                Run(g, MenzoFilms.Play(g, film, result));
                Assert.That(result.Value, Is.EqualTo(FilmResult.Played), $"film {film}");
                int rate = film == 0 ? 10 : film == 6 ? 9 : 6;
                Assert.That(g.Clock.Ticks - start, Is.EqualTo(MenzoFilms.Due(frames - 1, rate) + 1), $"film {film}");
                Assert.That(g.FilmPalette, Is.Null);
            }
        }

        /// <summary>With the effects off the voice of film 4 is a caption below, for its 540 ticks; with them on there is none.</summary>
        [TestCase(true)]
        [TestCase(false)]
        public void AVoiceThatIsNotHeardIsACaption(bool sound)
        {
            var g = New();
            SoundQueue.SetEnabled(g, sound);
            var bytes = new DfaWriter(320, 400);
            for (int n = 0; n < 0x5f + 185; n++) bytes.Frame(DfaWriter.Picture(new byte[320 * 400]));
            var film = bytes.ToArray();
            g.FilmSource = n => new MemoryStream(film, false);
            var runner = new SequenceRunner(MenzoFilms.Play(g, 4, new Out<FilmResult>()), g);
            runner.Advance(0, null);
            var rows = new HashSet<int>();
            for (int t = 1; t <= MenzoFilms.Due(0x60, 6); t++)
            {
                runner.Advance(1, null);
                for (int k = 0; k < g.Screen.Full.Px.Length; k++)
                    if (g.Screen.Full.Px[k] != 0) rows.Add(k / 320);
                if (t < MenzoFilms.Due(0x5f, 6)) Assert.That(rows, Is.Empty, "before the voice");
            }
            if (sound) Assert.That(rows, Is.Empty);
            else Assert.That((rows.Count > 5, rows.Min() >= 0x140), Is.EqualTo((true, true)));
            runner.Advance(540 + 8, null);
            Assert.That(g.FilmPalette, Is.Not.Null, "the film still runs");
            Assert.That(g.Screen.Full.Px.All(p => p == 0), Is.True, "its time is over");
        }

        /// <summary>A cell's script starts a film; the party stands elsewhere after it, which ends the script.</summary>
        [Test]
        public void AFilmTakesThePartyToAnotherLevel()
        {
            var g = Start();
            Assert.That(Trigger(g, 4), Is.EqualTo(1));
            Assert.That(Place(g), Is.EqualTo((0x23, 0x3e, 2)));
            Assert.That(g.Screen.FullOpen, Is.False, "the play screen shows");
        }

        /// <summary>Film 5 runs only with what the party must have; one companion has a rule of its own there.</summary>
        [Test]
        public void Film5NeedsItsItemsAndHasARuleForOneCompanion()
        {
            var g = Start();
            g.Party[3].Name = "MAELDITHAR";
            g.SetQuestFlag(2);
            var before = Place(g);
            Assert.That(Trigger(g, 5), Is.Zero);
            Assert.That(Place(g), Is.EqualTo(before));

            for (int k = 0; k < 3; k++) PartyInventory.Put(g, 0, 10 + k, 0xf, 0);
            PartyInventory.Put(g, 0, 13, 10, 0);
            Assert.That(Trigger(g, 5), Is.EqualTo(1));
            Assert.That(Place(g), Is.EqualTo((0xd, 7, 0x2e)));
            Assert.That((g.Party[3].Name, g.Party[3].Status & ItemRules.StatusGone), Is.EqualTo(("", ItemRules.StatusGone)));
            Assert.That((g.TestQuestFlag(2), g.TestQuestFlag(0xc)), Is.EqualTo((0, 0)), "alive, it stands at its place again");
        }

        /// <summary>The scenes' pictures end where INIT's next entry begins, so the departure shows all of its own.</summary>
        [Test]
        public void TheScenesHaveAPlaceForEveryPicture()
        {
            var init = System.IO.File.ReadAllBytes(GameData.Require("menzo", "INIT"));
            Assert.That(MenzoScenes.PictureCount, Is.EqualTo(Decals.TextureBase(init, 18) - Decals.TextureBase(init, 17)));
        }

        /// <summary>The way out of the city plays once, with the film of the flag that is set, and leads to the world map.</summary>
        [TestCase(0x43, 13)]
        [TestCase(0x42, 9)]
        public void TheDepartureLeadsToTheWorldMapOnce(int flag, int film)
        {
            var g = Start();
            foreach (int f in new[] { 0x42, 0x43, 0x53, 0x5a, 0x1c }) g.ClearQuestFlag(f);
            Assert.That((Trigger(g, 0xd), g.WorldMapPending), Is.EqualTo((0, false)), "without a flag nothing happens");
            g.SetQuestFlag(flag);
            g.SetQuestFlag(0x1c);
            PartyInventory.Put(g, 0, 10, 0xa3, 0);
            var films = new List<int>();
            var source = g.FilmSource;
            g.FilmSource = n => { films.Add(n); return source(n); };
            Assert.That((Trigger(g, 0xd), g.WorldMapPending), Is.EqualTo((1, true)));
            Assert.That(films, Is.EqualTo(new[] { film }));
            Assert.That(PartyInventory.HasItem(g, 0xa3), Is.False);
            g.WorldMapPending = false;
            Assert.That((Trigger(g, 0xd), g.WorldMapPending), Is.EqualTo((0, false)), "only once");
        }

        /// <summary>The music a film found comes back after it; the films that go on with their own keep that.</summary>
        [TestCase(3, true)]
        [TestCase(10, false)]
        public void TheMusicOfBeforeComesBack(int film, bool back)
        {
            var g = Start();
            MusicPlayer.Play(g, 1, 0);
            Run(g, MenzoStory.Play(g, film), input: Clicks);
            Assert.That(g.Music.Group == 1, Is.EqualTo(back));
        }

        /// <summary>The world map's eighth place: closed without its item; with it a film plays, the item is gone and the map still shows.</summary>
        [Test]
        public void TheEighthPlaceOfTheWorldMapShowsAFilm()
        {
            var g = Start();
            g.WorldMapPending = true;
            var map = new SequenceRunner(MenzoWorldMap.Run(g), g);
            int[] Click()
            {
                foreach (int buttons in new[] { 0, Mouse.ButtonLeft, 0 })
                    for (int i = 0; i < 40; i++)
                    {
                        map.Advance(5, null);
                        g.Input.PointerRow = 250;
                        g.Input.PointerCol = 260;
                        g.Input.Buttons = buttons;
                    }
                var events = new List<GameEvent>();
                while (g.Events.TryTake(out var e)) events.Add(e);
                return Scenes(events);
            }
            var before = Place(g);
            Assert.That(Click(), Is.Empty);
            PartyInventory.Put(g, 0, 10, 0x13e, 0);
            Assert.That(Click(), Is.EqualTo(new[] { 8 }));
            Assert.That((PartyInventory.HasItem(g, 0x13e), g.TestQuestFlag(0x1c) != 0, g.WorldMapPending, Place(g)), Is.EqualTo((false, true, true, before)));
            Assert.That(g.Screen.Full.Px.Any(p => p > 0), Is.True, "the map is drawn again");
            Assert.That(Click(), Is.Empty, "closed again");
        }

        /// <summary>The scroll plays its film where its cell is in sight and is used up; elsewhere it stays.</summary>
        [Test]
        public void TheScrollPlaysItsFilmAtItsPlace()
        {
            var g = Start();
            const int hand = PartyInventory.SlotHand0;
            PartyInventory.Put(g, 0, hand, 0x108, 0);
            Run(g, g.Story.UseItem(0, 0, -1, new Out<int>()));
            Assert.That(g.Party[0].Items[hand], Is.EqualTo(0x108));

            TestWorld.RunClicking(g, LevelEntry.Enter(g, 0x23));
            g.PartyX = 6 << 16 | PartyMotion.CellCentre;
            g.PartyY = 0x21 << 16 | PartyMotion.CellCentre;
            for (int facing = 0; facing < 360; facing += 90)
            {
                g.SetFacing(facing);
                SightCast.Cast(g);
                if (g.Rays.Columns.Any(c => c.Cell == g.Here.Data.Width * 0x20 + 6)) break;
            }
            g.Sound.Enabled = true;
            var events = Run(g, g.Story.UseItem(0, 0, -1, new Out<int>()));
            Assert.That(Scenes(events), Is.EqualTo(new[] { 3 }));
            Assert.That(events.FindIndex(e => e.Kind == GameEventKind.PlaySample), Is.LessThan(events.FindIndex(e => e.Kind == GameEventKind.Scene)), "its sound is over with the film's start");
            Assert.That(g.Sound.Slots.All(x => x.Sample == SoundState.None), Is.True, "and does not come after it");
            Assert.That(g.Party[0].Items[hand], Is.EqualTo(-1));
            Assert.That((Place(g), g.Facing), Is.EqualTo(((0x23, 5, 0x22), 90)));
        }

        /// <summary>The figurine wakes for its owner only, in the second hand, and sleeps again after its time, also in the pack (DF-E321).</summary>
        [Test]
        public void TheFigurineWakesAndTires()
        {
            var g = Start();
            const int first = PartyInventory.SlotHand0, second = first + 1;
            PartyInventory.Put(g, 0, first, MenzoStory.Figurine, 0);
            PartyInventory.Put(g, 0, second, 0x3f, 0);
            g.Party[0].Name = "SOMEONE";
            Run(g, g.Story.UseItem(0, 0, -1, new Out<int>()));
            Assert.That(g.Party[0].Items[first], Is.EqualTo(MenzoStory.Figurine), "not for others");

            g.Party[0].Name = "DRIZZT";
            Run(g, g.Story.UseItem(0, 0, -1, new Out<int>()));
            Assert.That(g.Party[0].Items[first], Is.EqualTo(MenzoStory.Figurine), "nor for a member the player called so");

            g.Party[0].Status |= 0x80;
            var events = Run(g, g.Story.UseItem(0, 0, -1, new Out<int>()));
            Assert.That(Scenes(events), Is.EqualTo(new[] { 2 }));
            Assert.That((g.Party[0].Items[first], g.Party[0].Items[second]), Is.EqualTo((0x3f, MenzoStory.FigurineAwake)));

            PartyInventory.Put(g, 0, second, 0x3c, 0);
            PartyInventory.Put(g, 0, 12, MenzoStory.FigurineAwake, 0);
            MenzoStory.FigurineTires(g);
            Assert.That(g.Party[0].Items[12], Is.EqualTo(MenzoStory.FigurineAwake), "its time is not over");
            g.Clock.GameClock += 0x1a5e0;
            PartyInventory.Put(g, 0, 12, -1, 0);
            MenzoStory.FigurineTires(g);
            PartyInventory.Put(g, 0, 12, MenzoStory.FigurineAwake, 0);
            MenzoStory.FigurineTires(g);
            Assert.That((g.Party[0].Items[second], g.Party[0].Items[12]), Is.EqualTo((0x3c, MenzoStory.Figurine)));
        }

        /// <summary>The scenes a script of the world starts: figures, types, a door, a slot of the party.</summary>
        [Test]
        public void TheScenesOfTheScriptsChangeTheWorld()
        {
            var g = Start();
            TestWorld.RunClicking(g, LevelEntry.Enter(g, 0x33));
            int figures = g.Here.Monsters.Count(m => !m.Absent);
            Trigger(g, 0x20);
            Assert.That(g.Here.Monsters.Count(m => !m.Absent), Is.EqualTo(figures + 4));
            Assert.That((g.Containers[24].Slots[0], g.TestQuestFlag(0x4b) != 0), Is.EqualTo((0xa4, true)));

            TestWorld.RunClicking(g, LevelEntry.Enter(g, 0x35));
            g.ClearQuestFlag(0x52);
            g.SetQuestFlag(0x4e);
            figures = g.Here.Monsters.Count(m => m.Type == 0x19);
            Trigger(g, 0x21);
            Trigger(g, 0x21);
            Assert.That(g.Here.Monsters.Count(m => m.Type == 0x19 && m.Walk.Carried[0] == 0x5a), Is.EqualTo(4));
            Assert.That(g.Here.Monsters.Count(m => m.Type == 0x19), Is.EqualTo(figures + 4), "once");

            TestWorld.RunClicking(g, LevelEntry.Enter(g, 0x10));
            Assert.That(g.Here.Monsters.Any(m => m.Type == 0x24), Is.True);
            Trigger(g, 0x1a);
            Assert.That(g.Here.Monsters.Single(m => m.Type == 0xb && m.Hp == 0x41).Dead, Is.False);

            TestWorld.RunClicking(g, LevelEntry.Enter(g, 0x18));
            g.ClearQuestFlag(0x4d);
            Trigger(g, 0x1f);
            Assert.That(g.TestQuestFlag(0x4d), Is.Zero, "not without the items");
            Assert.That(g.Here.Doors.Moving, Is.Zero);
            PartyInventory.Put(g, 0, 10, 0x8b, 0);
            PartyInventory.Put(g, 0, 11, 0x76, 0);
            Trigger(g, 0x1f);
            Assert.That(g.TestQuestFlag(0x4d), Is.Not.Zero);
            Assert.That(g.Here.Objects.Find(0x30, 0x23).Arg7, Is.EqualTo(0xff), "the door opens");

            g.Party[2].Name = MenzoStory.FigurineOwner;
            g.SetQuestFlag(1);
            Trigger(g, 0x1e);
            Assert.That((g.Party[2].Status & ItemRules.StatusGone, g.TestQuestFlag(1), g.TestQuestFlag(0xb) != 0), Is.EqualTo((ItemRules.StatusGone, 0, true)));

            TestWorld.RunClicking(g, LevelEntry.Enter(g, 8));
            Trigger(g, 0xc);
            Assert.That((g.Facing, g.PartyY >> 16 <= 0x1b, g.WorldActive), Is.EqualTo((180, true, 1)));
        }

        /// <summary>Nobody left standing: the film of the defeat, then the game begins anew.</summary>
        [Test]
        public void TheDefeatShowsItsFilmAndStartsAnew()
        {
            var g = Start();
            foreach (var c in g.Party) c.Status |= 0x4000;
            var events = Run(g, CombatFlow.CheckAllDown(g), ends: false);
            Assert.That(Scenes(events), Is.EqualTo(new[] { MenzoFilms.Defeat }));
            Assert.That(events.Last().Kind, Is.EqualTo(GameEventKind.Defeat));
        }

        /// <summary>The ending is two films; Esc in the first does not skip the second. In the intro it skips all that follow.</summary>
        [Test]
        public void EscapeSkipsTheIntroButNotTheSecondEnding()
        {
            InputEvent[] Escape(int t) => t == 1 ? new[] { InputEvent.KeyDown(1) } : t == 6 ? new[] { InputEvent.KeyUp(1) } : null;
            var g = Start();
            Short(g, 20);
            var played = new List<int>();
            var source = g.FilmSource;
            g.FilmSource = n => { played.Add(g.Screen.Full.Resets); return source(n); };
            var events = Run(g, MenzoStory.Ending(g), input: Escape, ends: false);
            Assert.That(g.Screen.Full.Resets - played[1], Is.GreaterThan(19), "the second film shows its pictures");
            Assert.That(Scenes(events), Is.EqualTo(new[] { MenzoFilms.Ending, MenzoFilms.EndingSecond }));
            Assert.That(events.Last().Kind, Is.EqualTo(GameEventKind.Defeat));

            g = New();
            Short(g);
            Assert.That(Scenes(Run(g, MenzoStory.Intro(g), input: Escape)), Is.EqualTo(new[] { MenzoFilms.Logos }));
            Assert.That(Scenes(Run(g, MenzoStory.Intro(g))), Is.EqualTo(new[] { 0, 1, 0x10, 0x11 }));
        }

        /// <summary>The start plays the intro once in a start of the program, or the chosen films, and then the title stands.</summary>
        [Test]
        public void TheStartPlaysTheIntroOnceOrTheChosenFilms()
        {
            var config = new ProgramConfig();
            List<int> Begin(int ticks)
            {
                var g = New();
                Short(g);
                var played = new List<int>();
                var source = g.FilmSource;
                g.FilmSource = n => { played.Add(n); return source(n); };
                var runner = new SequenceRunner(MenzoStory.Main(g, Save(), config), g);
                for (int t = 0; t < ticks; t += 2) runner.Advance(2, null);
                Assert.That((g.Level, g.Screen.FullOpen, g.ScreenPalette), Is.EqualTo((-1, true, MenzoTitle.Layout.TitlePalette)), "the title");
                return played;
            }
            Assert.That(Begin(600), Is.EqualTo(new[] { 0, 1, 0x10, 0x11 }));
            Assert.That(Begin(100), Is.Empty, "once");
            config = new ProgramConfig { Films = new[] { 11, 5 } };
            Assert.That(Begin(300), Is.EqualTo(new[] { 11, 5 }), "without what they do to the game");
        }

        [TestCase("11,18", new[] { 11, 18 })]
        [TestCase("14, credits", new[] { 14, ProgramConfig.Credits })]
        [TestCase("7", null)]
        [TestCase("99", null)]
        [TestCase("33", null)]          // the character creation's own films
        [TestCase("", null)]
        public void TheStartOptionTakesFilmNumbersAndTheCredits(string value, int[] films)
        {
            Assert.That(GameProfile.FilmsFromArguments(new[] { "-game", "menzo", "-film", value }, Menzo.World, out string error), Is.EqualTo(films));
            Assert.That(error == null, Is.EqualTo(films != null));
            Assert.That(GameProfile.FilmsFromArguments(new[] { "-game" }, Menzo.World, out error), Is.Null);
            Assert.That(error, Is.Null);
        }

        /// <summary>The credits: a line comes in every 16 positions, all 94 in their order and then the first again; a key ends them.</summary>
        [Test]
        public void TheCreditsRunUntilAKey()
        {
            var g = New();
            var lines = new string[MenzoCredits.Buffers];
            var came = new List<string>();
            for (int at = 0; at < MenzoCredits.Wrap + 16; at++)
            {
                MenzoCredits.Lines(g, lines, (MenzoCredits.Start + at) % MenzoCredits.Wrap, null, null);
                if (at % 16 == 0) came.Add(lines[^1]);
            }
            var all = Enumerable.Range(0, MenzoCredits.LineCount).Select(k => g.Art.Text(g.Art.CreditsTextBase + k)).ToArray();
            Assert.That(came.Take(94), Is.EqualTo(all.Skip(93).Concat(all.Take(93))));
            Assert.That(came[94], Is.EqualTo(came[0]));
            Assert.That(came[0], Is.EqualTo(all[93]), "the first to come in is the last line, then the headline");
            Assert.That(came[1], Is.EqualTo(all[0]).And.Not.Empty);

            int shown = 0;
            Run(g, MenzoCredits.Run(g), input: t =>
            {
                if (t == 300) shown = g.Screen.Full.Px.Distinct().Count();
                return t == 300 ? new[] { InputEvent.KeyDown(0x1e) } : null;
            });
            Assert.That(shown, Is.GreaterThan(5));
            Assert.That(g.FilmHidesPointer, Is.False);
        }
    }
}
