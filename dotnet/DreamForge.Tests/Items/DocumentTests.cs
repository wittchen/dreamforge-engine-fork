// SPDX-License-Identifier: GPL-3.0-only
// Documents, the magnifying glass and Strahd's story items (Simulation/Screens/DocumentPage.cs, Magnifier.cs,
// Games/Strahd/StrahdStoryItems.cs) against the original's cases (revenloft-re tests/game/items/t_items2.c,
// tests/expected/code2/items2.txt): the map's marks, the lens's place, the tome of evil (B086), the seed puzzle.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;
using DreamForge.Tests.World;
using NUnit.Framework;

namespace DreamForge.Tests.Items
{
    public class DocumentTests
    {
        // ---- made-up pictures, no game data

        static byte[] Res(IEnumerable<byte[]> entries)
        {
            var list = entries.ToList();
            var b = new List<byte>();
            b.AddRange(BitConverter.GetBytes(list.Count));
            int offset = 4 + 4 * list.Count;
            foreach (var e in list) { b.AddRange(BitConverter.GetBytes(offset)); offset += e.Length; }
            foreach (var e in list) b.AddRange(e);
            return b.ToArray();
        }

        // count sprites of rows x cols, every pixel colour (0xFF as transparent: none).
        static byte[] Sprites(int count, int rows, int cols, byte colour, byte transparent = 0xFF)
        {
            var e = new List<byte> { (byte)'E', (byte)'H', SpriteSheet.Type, SpriteSheet.HeaderSize, 0 };
            e.AddRange(new byte[] { (byte)count, (byte)(count >> 8), (byte)rows, (byte)(rows >> 8), (byte)(cols / 8), transparent, ResCompression.None, 0 });
            e.AddRange(Enumerable.Repeat(colour, count * rows * cols));
            return e.ToArray();
        }

        // RES9: every document and mark 10 strips of 8 rows by 160 columns (the original test's picture: 80 rows, 160
        // columns, so it lies at row 92, column 80); RES0: the lens frame at entry 0x4c, see-through so the lens shows.
        // A font: every character 8 rows by 6 columns.
        static byte[] Font()
        {
            var e = new List<byte> { (byte)'E', (byte)'H', SpriteSheet.TableType };
            int header = GameFont.Characters + SpriteSheet.HeaderSize;
            e.Add((byte)header); e.Add((byte)(header >> 8));
            e.AddRange(Enumerable.Repeat((byte)6, GameFont.Characters));
            e.AddRange(new byte[] { (byte)GameFont.Characters, (byte)(GameFont.Characters >> 8), 8, 0, 1, 0xFF, ResCompression.None, 0 });
            e.AddRange(Enumerable.Repeat((byte)1, GameFont.Characters * 8 * 8));
            return e.ToArray();
        }

        // T: every string the same 30 words (the original's text file is XORed with 0xDC).
        static byte[] Strings(int count)
        {
            var text = System.Text.Encoding.ASCII.GetBytes(string.Join(" ", Enumerable.Repeat("WORD", 30)));
            var b = new List<byte>(BitConverter.GetBytes(count));
            int at = 4 + 4 * count;
            for (int k = 0; k < count; k++) b.AddRange(BitConverter.GetBytes(at));
            b.Add((byte)text.Length); b.Add((byte)(text.Length >> 8));
            b.AddRange(text.Select(c => (byte)(c ^ 0xDC)));
            return b.ToArray();
        }

        static GameState WithArt(GameState g)
        {
            var files = new Dictionary<string, byte[]>
            {
                ["RES9"] = Res(Enumerable.Range(0, 0x20).Select(_ => Sprites(10, 8, 160, 7))),
                ["RES0"] = Res(Enumerable.Range(0, 0x4d).Select(k => k == 0x4c ? Sprites(1, 0x55, 0xa0, 0, transparent: 0) : k == 3 || k == 4 ? Font() : Array.Empty<byte>())),
                ["T"] = Strings(0x370),
            };
            g.Art = new ScreenArt(name => files.TryGetValue(name, out var f) ? f : throw new FileNotFoundException(name)) { HudBase = 0 };
            g.InventoryLayout = StrahdInventoryLayout.Layout;
            return g;
        }

        static List<GameEvent> Events(GameState g)
        {
            var all = new List<GameEvent>();
            while (g.Events.TryTake(out var e)) all.Add(e);
            return all;
        }

        static List<(int Entry, int Row, int Col)> Pictures(IndexedCanvas page, string res) =>
            page.Ops.Where(o => o.What == IndexedCanvas.Op.Kind.Draw && o.Picture.Res == res).Select(o => (o.Picture.Entry, o.Y, o.X)).ToList();

        [Test]
        public void TheMapGetsTheMarksOfItsFlags()
        {
            var g = WithArt(TestWorld.New());
            g.SetQuestFlag(0);
            g.SetQuestFlag(2);
            var run = new SequenceRunner(DocumentPage.Show(g, 5, 0, 0x20, 0x1e, 0x16));
            Assert.That(run.Advance(0, null).Kind, Is.Not.EqualTo(RequestKind.Done), "the document waits for a click");
            var drawn = Pictures(g.Screen.Page, "RES9");
            Assert.That(drawn.Where(p => p.Entry == 17).Select(p => (p.Row, p.Col)).First(), Is.EqualTo((92, 80)), "items2 read_document: the map (entry 5 + 0xc) at row 92, column 80");
            Assert.That(drawn.Where(p => p.Entry != 17).GroupBy(p => p.Entry).Select(p => p.First()), Is.EqualTo(new[] { (27, 3, 38), (29, 129, 27) }),
                        "items2 read_document k=3 and k=9: the marks of flags 0 and 2, not those of 1 and 3");
            Assert.That(TestWorld.RunClicking(g, Rest(run)), Is.GreaterThan(0));
            Assert.That(g.Screen.PageOpen, Is.False, "a click closes it");
            Assert.That(Events(g).Where(e => e.Kind == GameEventKind.PlayMusic).Select(e => e.Sound.Group), Is.EqualTo(new[] { 0x16 }), "its music (none played before, so none comes back)");
        }

        /// <summary>
        /// item_read_document: the music that played is remembered (group, song), faded out and waited for before the
        /// document's own plays; after the click it fades out, is waited for, and the remembered group and song start again
        /// from their beginning (snd_music_play, use.c:477-481).
        /// </summary>
        [Test]
        public void TheMusicBeforeTheDocumentComesBackAfterIt()
        {
            var g = WithArt(TestWorld.New());
            MusicPlayer.Play(g, 9, MusicPlayer.LevelSong);
            Events(g);
            Assert.That(TestWorld.RunClicking(g, DocumentPage.Show(g, 5, 0, 0x20, 0x1e, 0x16)), Is.GreaterThan(0));
            var music = Events(g).Where(e => e.Kind == GameEventKind.PlayMusic || e.Kind == GameEventKind.StopMusic || e.Kind == GameEventKind.FadeOutMusic)
                                 .Select(e => e.ToString()).ToArray();
            Assert.That(music, Is.EqualTo(new[]
            {
                "FadeOutMusic(the music fades out over 2500 ms)", "StopMusic(the music stops)", "PlayMusic(music group 22 song 1 at volume 100, tempo 100)",
                "FadeOutMusic(the music fades out over 2500 ms)", "StopMusic(the music stops)", "PlayMusic(music group 9 song 1 at volume 100, tempo 100)",
            }), "the document's group 0x16 at once, then group 9 again");
        }

        // The rest of a started sequence.
        static IEnumerable<Request> Rest(SequenceRunner run)
        {
            for (var r = run.Advance(10, null); r.Kind != RequestKind.Done; r = run.Advance(10, null)) yield return r;
        }

        [Test]
        public void TheCaptionTakesItsFontPlaceAndWidth()
        {
            var g = WithArt(TestWorld.New());
            var run = new SequenceRunner(DocumentPage.Show(g, 5, 3, 33, 11, 21));
            run.Advance(0, null);
            var glyphs = g.Screen.Page.Ops.Where(o => o.What == IndexedCanvas.Op.Kind.Draw && o.Picture.Res == "RES0").ToList();
            Assert.That(glyphs.Select(o => o.Picture.Entry).Distinct(), Is.EqualTo(new[] { 4 }), "items2 read_document k=3: caption 2 counted from 0 takes font 4");
            Assert.That((glyphs.Min(o => o.Y), glyphs.Min(o => o.X)), Is.EqualTo((125, 91)), "row 92 + 33, column 80 + 11");
            Assert.That(glyphs.Max(o => o.X) + 6, Is.LessThanOrEqualTo(91 + 138), "wrapped within 160 - 2 x 11 = 138 columns");
            Assert.That(glyphs.Select(o => o.Y).Distinct().Take(2), Is.EqualTo(new[] { 125, 143 }), "lines 18 rows apart");
        }

        [Test]
        public void TheLensShowsThePageBehindAtThePointer()
        {
            var g = WithArt(TestWorld.New());
            var page = g.Screen.OpenPage();
            page.Fill(1);
            var back = new IndexedCanvas(page.Width, page.Height);
            back.Fill(2);
            g.Input.PointerRow = 100;
            g.Input.PointerCol = 130;
            g.MenuRequest = 1;
            var run = new SequenceRunner(Magnifier.Run(g, back));
            Assert.That(run.Advance(0, null).Kind, Is.Not.EqualTo(RequestKind.Done), "the lens waits for the pointer");
            int At(int row, int col) => page.Px[row * page.Width + col];
            Assert.That((At(100, 128), At(139, 227)), Is.EqualTo((2, 2)), "items2 magnifier_run k=0: the lens rows 100 to 139, columns 128 to 227 (column 130 rounded down to 4)");
            Assert.That((At(140, 128), At(100, 228), At(99, 130)), Is.EqualTo((1, 1, 1)), "outside it the page on show");
            Assert.That(Pictures(page, "RES0"), Is.EqualTo(new[] { (0x4c, 93, 99) }), "items2 magnifier_run k=0: the frame (HUD entry 0x4c) at row 93, column 99");
            Assert.That(g.MenuRequest, Is.EqualTo(0), "B210 as the original: the menu request is dropped");
            g.Input.Buttons = 1;
            Assert.That(run.Advance(10, null).Kind, Is.EqualTo(RequestKind.Done), "a button ends it");
        }

        /// <summary>Smoke test: a letter half through the glass from the hand's use, to its end.</summary>
        [Test]
        public void ReadingWithTheGlassEnds()
        {
            var g = WithArt(TestWorld.New());
            g.UiScreen = 7;
            g.FixtureFrames = new int[3];
            g.FixtureFrames[2] = 7;
            var f = TestWorld.Fixture(TestWorld.Fx(2, 0x8000), TestWorld.Fx(2, 0x8000), 2, 0);
            g.Here.Fixtures.Add(f);
            TestWorld.RunClicking(g, DocumentPage.ReadWithGlass(g, 4, 3, 0x40, 0x1e, 0xf));
            Assert.That((g.Screen.PageOpen, g.UiScreen, f.Frame), Is.EqualTo((false, WorldClicks.ScreenView, 1)), "the play screen again with a world step (view_redraw_screen)");
        }

        [Test]
        public void TheGlassOutlastsTheClickThatUsedIt()
        {
            var g = WithArt(TestWorld.New());
            g.Input.Buttons = 1;
            var run = new SequenceRunner(DocumentPage.ReadWithGlass(g, 4, 3, 0x40, 0x1e, 0xf));
            for (int k = 0; k < 3; k++) run.Advance(10, null);
            Assert.That(g.Screen.PageOpen, Is.True, "the button still down from the hand's use does not end it");
            g.Input.Buttons = 0;
            for (int k = 0; k < 3; k++) run.Advance(10, null);
            Assert.That(g.Screen.PageOpen, Is.True, "released, the lens waits");
            g.Input.Buttons = 1;
            Assert.That(Rest(run).Count(), Is.LessThan(100));
            Assert.That(g.Screen.PageOpen, Is.False, "a new click ends it");
        }

        // ---- story items

        static GameState InSight(params (int Type, int Cell)[] figures)
        {
            var g = WithArt(TestWorld.New());
            g.View = null;     // no view cast: the redraw after a conversation would mark the cells in view anew
            g.Here.Monsters.Clear();
            foreach (var (type, cell) in figures)
            {
                var f = TestWorld.Figure(TestWorld.Fx(cell / TestWorld.W, 0x8000), TestWorld.Fx(cell % TestWorld.W, 0x8000), type);
                f.Cell = cell;
                g.Here.Monsters.Add(f);
                g.Here.Data.SetWordAt(cell, 0x40);
            }
            return g;
        }

        [Test]
        public void TheTomeOfEvilNeedsAllFourPieces()
        {
            var g = InSight((0x39, 30), (0x3a, 40));
            g.Here.Monsters[1].Absent = true;
            foreach (int f in new[] { 0, 1, 2 }) g.SetQuestFlag(f);
            var run = new SequenceRunner(StrahdStoryItems.TomeOfEvil(g));
            run.Advance(0, null);
            Assert.That((g.TestQuestFlag(0x2c), g.Screen.PageOpen, g.PendingStoryEvent), Is.EqualTo((0, true, 0)),
                        "B086 fixed: three pieces read the tome as the map, no story event");
            g.SetQuestFlag(3);
            TestWorld.RunClicking(g, StrahdStoryItems.TomeOfEvil(g));
            Assert.That(g.TestQuestFlag(0x2c), Is.EqualTo(1), "all four: the puzzle is done");
            Assert.That(Events(g).Where(e => e.Kind == GameEventKind.Conversation).Select(e => e.Value), Is.EqualTo(new[] { 0x17 }), "conversation 0x17");
            Assert.That((g.Here.Monsters[0].Absent, g.Here.Monsters[1].Absent), Is.EqualTo((true, false)), "0x39 leaves, 0x3a comes");
        }

        static List<int> Talks(GameState g) => Events(g).Where(e => e.Kind == GameEventKind.Conversation).Select(e => e.Value).ToList();

        [Test]
        public void TheRodOfRebirthWantsItsFixtureInSight()
        {
            var g = InSight((0x2c, 30), (0x29, 40));
            g.Here.Monsters[0].Absent = true;
            g.Here.Fixtures.Add(new PlacedObject { Type = 0x9b, Cell = 50 });
            TestWorld.RunClicking(g, StrahdStoryItems.RodOfRebirth(g));
            Assert.That((g.TestQuestFlag(0x30), g.Here.Fixtures.Count), Is.EqualTo((0, 1)), "out of sight: nothing");
            g.Here.Data.SetWordAt(50, 0x40);
            TestWorld.RunClicking(g, StrahdStoryItems.RodOfRebirth(g));
            Assert.That((g.TestQuestFlag(0x30), g.Here.Fixtures.Count), Is.EqualTo((1, 0)), "in sight: the fixture goes, flag 0x30");
            Assert.That((g.Here.Monsters[0].Absent, g.Here.Monsters[1].Absent), Is.EqualTo((false, true)), "0x2c comes, 0x29 leaves");
        }

        [Test]
        public void TheThirdSpecialScrollEndsTheCurse()
        {
            var g = InSight((0x37, 30));
            g.Party[0] = ItemWorld.Member(ItemRules.ClassFighter);
            TestWorld.RunClicking(g, StrahdStoryItems.SpecialScroll(g, 0x32, 0, 0));
            Assert.That((g.TestQuestFlag(0x32), g.PendingStoryEvent), Is.EqualTo((0, 0x15)), "before flag 0x43: story event 0x15, the scroll kept");
            g.PendingStoryEvent = 0;
            g.SetQuestFlag(0x43);
            g.SetQuestFlag(0x33);
            TestWorld.RunClicking(g, StrahdStoryItems.SpecialScroll(g, 0x32, 0, 0));
            Assert.That((g.TestQuestFlag(0x32), g.TestQuestFlag(0x27)), Is.EqualTo((1, 0)), "two of three");
            g.SetQuestFlag(0x34);
            TestWorld.RunClicking(g, StrahdStoryItems.SpecialScroll(g, 0x34, 0, 0));
            Assert.That((g.TestQuestFlag(0x27), Talks(g), g.Here.Monsters[0].Absent), Is.EqualTo((1, new List<int> { 0x15 }, true)),
                        "all three: flag 0x27, conversation 0x15, the figure 0x37 leaves");
        }

        [Test]
        public void TheGoldenDustSpeaksToEachFigureOnce()
        {
            var g = InSight((0x3b, 30), (0x3c, 40));
            g.Party[0] = ItemWorld.Member(ItemRules.ClassFighter);
            TestWorld.RunClicking(g, StrahdStoryItems.GoldenDust(g, 0, 0));
            Assert.That((g.TestQuestFlag(0x35), g.TestQuestFlag(0x36), Talks(g)), Is.EqualTo((1, 1, new List<int> { 0x19, 0x1a })), "both, in the figures' order");
            TestWorld.RunClicking(g, StrahdStoryItems.GoldenDust(g, 0, 0));
            Assert.That(Talks(g), Is.Empty, "not again");
        }

        [Test]
        public void ThePickDigsOnlyAtItsPlace()
        {
            var g = WithArt(TestWorld.New(width: 8, height: 0x80));
            g.Level = 0xb;
            g.PartyX = TestWorld.Fx(3, 0x8000);
            g.PartyY = TestWorld.Fx(0x76, 0x8000);
            TestWorld.RunClicking(g, StrahdStoryItems.DigWithPick(g));
            Assert.That(g.TestQuestFlag(0x40), Is.EqualTo(0), "row 0x76 is outside 0x77 to 0x79");
            g.PartyY = TestWorld.Fx(0x78, 0x8000);
            TestWorld.RunClicking(g, StrahdStoryItems.DigWithPick(g));
            Assert.That((g.TestQuestFlag(0x40), g.TestQuestFlag(0xbb), g.TestQuestFlag(0x9d)), Is.EqualTo((1, 1, 0)), "column 3, row 0x78 on level 0xb; remark 59 counts as said, not 29: DF-E157");
            Assert.That(g.Here.FloorItems.Select(o => (int)o.Type), Does.Contain(0x71), "item 0x71 out of the ground");
        }

        [Test]
        public void TheSeedPuzzleWantsAMarkerOnEachGoal()
        {
            var g = WithArt(TestWorld.New(width: 24, height: 24));
            g.Level = StrahdStoryItems.SeedPuzzleLevel;
            void Marker(int col, int row) => g.Here.FloorItems.Add(new PlacedObject { Type = StrahdHooks.PuzzleMarker, Col = TestWorld.Fx(col, 0x8000), Row = TestWorld.Fx(row, 0x8000) });
            Marker(13, 19); Marker(11, 21); Marker(13, 23); Marker(14, 21);
            TestWorld.RunClicking(g, StrahdStoryItems.CheckSeedPuzzle(g));
            Assert.That(g.TestQuestFlag(StrahdStoryItems.SeedPuzzleSolved), Is.EqualTo(0), "one marker off its goal (14, 21 for 15, 21)");
            Marker(15, 21);
            TestWorld.RunClicking(g, StrahdStoryItems.CheckSeedPuzzle(g));
            Assert.That(g.TestQuestFlag(StrahdStoryItems.SeedPuzzleSolved), Is.EqualTo(1), "all four goals covered");
            Assert.That(Events(g).Where(e => e.Kind == GameEventKind.Scene).Select(e => e.Value), Is.EqualTo(new[] { 8 }), "film 8");
            Assert.That(g.Party.Where(c => c != null).SelectMany(c => c.Items).Concat(new[] { g.HeldItem }), Does.Contain(0x73), "and item 0x73 for the party");
        }
    }
}
