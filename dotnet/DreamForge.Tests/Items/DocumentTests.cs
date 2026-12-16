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
        static GameState WithArt(GameState g)
        {
            var files = new Dictionary<string, byte[]>
            {
                ["RES9"] = Res(Enumerable.Range(0, 0x20).Select(_ => Sprites(10, 8, 160, 7))),
                ["RES0"] = Res(Enumerable.Range(0, 0x4d).Select(k => k == 0x4c ? Sprites(1, 0x55, 0xa0, 0, transparent: 0) : Array.Empty<byte>())),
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
            Assert.That(Events(g).Where(e => e.Kind == GameEventKind.Music).Select(e => e.Value), Is.EqualTo(new[] { 0x16 }), "its music");
        }

        // The rest of a started sequence.
        static IEnumerable<Request> Rest(SequenceRunner run)
        {
            for (var r = run.Advance(10, null); r.Kind != RequestKind.Done; r = run.Advance(10, null)) yield return r;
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
            TestWorld.RunClicking(g, DocumentPage.ReadWithGlass(g, 4, 3, 0x40, 0x1e, 0xf));
            Assert.That((g.Screen.PageOpen, g.UiScreen), Is.EqualTo((false, WorldClicks.ScreenView)), "the play screen again (view_redraw_screen)");
        }

        // ---- story items

        static GameState InSight(params (int Type, int Cell)[] figures)
        {
            var g = WithArt(TestWorld.New());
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
        }
    }
}
