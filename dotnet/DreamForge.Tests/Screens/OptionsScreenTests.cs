// SPDX-License-Identifier: GPL-3.0-only
// The game menu's options screen and the options file (Simulation/Screens/OptionsScreen, Simulation/State/GameOptions;
// revenloft-re src/game/ui/menu.c options_*). Expected values from revenloft-re's tests/expected/code2/opts1.txt
// (families save., load., draw, background, drag., screen.); opts1 names the screen row x and the column y, so its
// gfx_draw_res(picture, row, column, entry) and text_draw_at(row, column) are written here as picture,row,column.
using System.Collections.Generic;
using System.Linq;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;
using DreamForge.Tests.Items;
using DreamForge.Tests.World;
using NUnit.Framework;

namespace DreamForge.Tests.Screens
{
    public class OptionsScreenTests
    {
        static OptionsLayout L => StrahdSpells.Tables.Menu.Options;

        /// <summary>The options file in memory: what was written last, how often, and whether a write fails.</summary>
        internal sealed class MemoryStore : IOptionsStore
        {
            public byte[] File;
            public bool Fails;
            public int Writes;
            public byte[] Read() => File;
            public bool Write(byte[] bytes)
            {
                Writes++;
                if (Fails) return false;
                File = (byte[])bytes.Clone();
                return true;
            }
        }

        // The ten options in opts1's order: double-click speed, floors, ceiling, sky, dithering, distancing, sound, music, palette, step movement.
        static string Opts(GameState g)
        {
            var o = g.Options;
            return string.Join(" ", g.Input.DoubleClickSpeed, o.Floors, o.Ceiling, g.SkyOption ? 1 : 0, o.SpriteDither, g.Distancing, o.Sound, o.Music, o.PaletteIntensity, g.StepMovement ? 1 : 0);
        }

        static void SetOpts(GameState g, params int[] v)
        {
            var o = g.Options;
            g.Input.DoubleClickSpeed = v[0]; o.Floors = v[1]; o.Ceiling = v[2]; g.SkyOption = v[3] != 0; o.SpriteDither = v[4];
            g.Distancing = v[5]; o.Sound = v[6]; o.Music = v[7]; o.PaletteIntensity = v[8]; g.StepMovement = v[9] != 0;
        }

        // Runs `sequence` with the state: before each wait `step` (the wait's number from 1) sets the input; returns whether it ended within 2000 waits.
        static bool Drive(GameState g, IEnumerable<Request> sequence, System.Action<int> step)
        {
            var runner = new SequenceRunner(sequence, g);
            int waits = 0;
            for (var r = runner.Advance(0, null); r.Kind != RequestKind.Done; r = runner.Advance(System.Math.Max(1, r.WaitTicks), null))
            {
                if (++waits > 2000) return false;
                step(waits);
            }
            return true;
        }

        // The HUD base of the made-up art: the tiles are RES0 entry HudBase + L.Tiles, the controls HudBase + L.Controls.
        const int HudBase = 2;

        // A state with made-up art: font 1 (6 columns a character), 16 stone tiles and the four controls past the HUD base.
        static GameState WithArt()
        {
            var empty = System.Array.Empty<byte>();
            var entries = Enumerable.Repeat(empty, HudBase + L.Controls + 1).ToArray();
            entries[L.Font] = InventoryScreenTests.Sprites(GameFont.Characters, 8, Enumerable.Repeat((byte)6, GameFont.Characters).ToArray());
            entries[HudBase + L.Tiles] = InventoryScreenTests.Sprites(16, OptionsScreen.TileRows);
            entries[HudBase + L.Controls] = InventoryScreenTests.Sprites(4, 8);
            var res0 = InventoryScreenTests.Res(entries);
            return new GameState { Art = new ScreenArt(name => name == "RES0" ? res0 : throw new System.IO.FileNotFoundException(name)) { HudBase = HudBase } };
        }

        // The pictures of RES0 entry `entry` drawn on `page` from call `from` on, as picture,row,column.
        static List<string> Drawn(IndexedCanvas page, int entry, int from = 0) =>
            page.Ops.Skip(from).Where(o => o.What == IndexedCanvas.Op.Kind.Draw && o.Picture.Entry == entry).Select(o => $"{o.Picture.Frame},{o.Y},{o.X}").ToList();

        /// <summary>
        /// opts1 background (srand(4711)): the fill tiles go row after row from the game's random numbers, rand() * 4 >> 15
        /// each, the first row's opening as opts1's head; the whole background draws 1000 fill tiles (25 rows of 40), then
        /// 76 tiles of the top and bottom edges and 46 of the left and right edges, two random numbers per step, then four
        /// corners: 1122 random numbers in all, so the game's numbers after it go on from the 1123rd.
        /// </summary>
        [Test]
        public void TheBackgroundTakesItsTilesFromTheGamesRandomNumbersInTheOriginalsOrder()
        {
            var g = WithArt();
            g.Random.Seed(4711);
            var page = g.Screen.OpenFull();
            OptionsScreen.DrawBackground(g, L, page);
            var tiles = Drawn(page, HudBase + L.Tiles);
            Assert.That(tiles.Take(8), Is.EqualTo(new[] { "3,0,0", "0,0,8", "1,0,16", "0,0,24", "1,0,32", "3,0,40", "3,0,48", "0,0,56" }), "opts1 background head");
            Assert.That(tiles.Count, Is.EqualTo(1000 + 76 + 46 + 4), "fills, edges, corners");
            var after = new OriginalRandom(4711);
            for (int k = 0; k < 1122; k++) after.Next();
            Assert.That(g.Random.Next(), Is.EqualTo(after.Next()), "1122 random numbers drawn");
        }

        /// <summary>
        /// opts1 draw (five sets of options): each line's label at column 15, row 23 + 30 per line, and its control at row
        /// 15 + 30 per line: the double-click speed's handle at column 0x78 + 10 per value, the distancing's + 1 per value,
        /// the palette intensity's + 10 per value, a check box (picture 2 off, 3 on) at 0x78.
        /// </summary>
        [TestCase(new[] { 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 }, "0,15,120 2,45,120 2,75,120 2,105,120 2,135,120 0,165,120 2,195,120 2,225,120 0,255,120 2,285,120")]
        [TestCase(new[] { 9, 1, 1, 1, 1, 128, 1, 1, 14, 1 }, "0,15,210 3,45,120 3,75,120 3,105,120 3,135,120 0,165,248 3,195,120 3,225,120 0,255,260 3,285,120")]
        [TestCase(new[] { 4, 1, 0, 1, 0, 64, 0, 1, 7, 0 }, "0,15,160 3,45,120 2,75,120 3,105,120 2,135,120 0,165,184 2,195,120 3,225,120 0,255,190 2,285,120")]
        [TestCase(new[] { 1, 0, 1, 0, 1, 1, 1, 0, 1, 1 }, "0,15,130 2,45,120 3,75,120 2,105,120 3,135,120 0,165,121 3,195,120 2,225,120 0,255,130 3,285,120")]
        [TestCase(new[] { 5, 1, 1, 0, 0, 100, 0, 0, 3, 1 }, "0,15,170 3,45,120 3,75,120 2,105,120 2,135,120 0,165,220 2,195,120 2,225,120 0,255,150 3,285,120")]
        public void TheLinesStandWhereTheOriginalDrawsThem(int[] options, string controls)
        {
            var g = WithArt();
            SetOpts(g, options);
            var page = g.Screen.OpenFull();
            OptionsScreen.Draw(g, L, page);
            Assert.That(string.Join(" ", Drawn(page, HudBase + L.Controls)), Is.EqualTo(controls), "opts1 draw: the controls");
            var glyphs = page.Ops.Where(o => o.What == IndexedCanvas.Op.Kind.Draw && o.Picture.Entry == L.Font).ToList();
            var labels = Enumerable.Range(0, OptionsScreen.Lines).Select(k => glyphs[L.Labels.Take(k).Sum(t => t.Length)]).Select(o => $"{o.Y},{o.X}");
            Assert.That(string.Join(" ", labels), Is.EqualTo("23,15 53,15 83,15 113,15 143,15 173,15 203,15 233,15 263,15 293,15"), "opts1 draw: each label's first letter");
        }

        /// <summary>
        /// opts1 drag.speed: a step of the slider puts its strip back (row 15, column 0x78, 25 rows of 200 columns) and
        /// draws the dragged handle (picture 1) at its new column, 0x82 for the value 1. The strip is drawn again from the
        /// background's tiles: in each of its places the fill tile, then the edge or corner tile the background drew over
        /// it, as the original's grabbed strip holds both: here the top edge's 25 places and the right edge's two, 102 tiles.
        /// </summary>
        [Test]
        public void ASliderStepDrawsItsStripAgainAndTheDraggedHandle()
        {
            var g = WithArt();
            g.Random.Seed(4711);
            var page = g.Screen.OpenFull();
            var tiles = OptionsScreen.DrawBackground(g, L, page);
            var background = page.Ops.Where(o => o.What == IndexedCanvas.Op.Kind.Draw && o.Picture.Entry == HudBase + L.Tiles).ToList();
            int from = page.Ops.Count;
            (g.Input.PointerCol, g.Input.Buttons) = (0x9a, 1);
            Assert.That(Drive(g, OptionsScreen.DragClickSpeed(g, L, tiles), w => g.Input.Buttons = 0), Is.True);
            var strip = page.Ops.Skip(from).ToList();
            Assert.That((strip[0].What, strip[0].X, strip[0].Y, strip[0].W, strip[0].H, strip[0].Colour), Is.EqualTo((IndexedCanvas.Op.Kind.Rect, 120, 15, 200, 25, IndexedCanvas.Clear)), "the strip's place");
            var drawnAgain = strip.Where(o => o.What == IndexedCanvas.Op.Kind.Draw && o.Picture.Entry == HudBase + L.Tiles).ToList();
            var expected = new List<string>();
            for (int row = 0; row < 3 * OptionsScreen.TileRows; row += OptionsScreen.TileRows)
                for (int col = 120; col < ScreenLayers.Width; col += OptionsScreen.TileCols)
                    expected.AddRange(background.Where(o => o.X == col && o.Y == row).Select(o => $"{o.Picture.Frame},{o.Y},{o.X}"));
            Assert.That(drawnAgain.Select(o => $"{o.Picture.Frame},{o.Y},{o.X}"), Is.EqualTo(expected), "each place's tiles as the background drew them");
            Assert.That(drawnAgain.Count, Is.EqualTo(102));
            Assert.That(drawnAgain.All(o => (o.Clip.X, o.Clip.Y, o.Clip.W, o.Clip.H) == (120, 15, 200, 25)), Is.True, "clipped to the strip");
            Assert.That(Drawn(page, HudBase + L.Controls, from), Is.EqualTo(new[] { "1,15,130" }), "opts1 drag.speed: gfx_draw_res(1,15,130)");
            Assert.That(g.Input.DoubleClickSpeed, Is.EqualTo(1));
        }

        /// <summary>
        /// fog.c: the fog limit is the original's unsigned char, so a distancing above 0x80 (an options file may hold any
        /// byte) wraps round: fog range 1 and distancing 255 give 0x80 - 253 = -125, kept as 131.
        /// </summary>
        [Test]
        public void TheFogLimitIsKeptToAByte()
        {
            Assert.That((ViewFog.LimitFor(1, 255), ViewFog.LimitFor(130, 48)), Is.EqualTo((131, 128)));
        }

        /// <summary>
        /// opts1 save. and load.: the file is the 14 bytes in memory order, the view's fog limit at byte 8 and three bytes
        /// after the step movement kept as read (B260); without a file the options stay.
        /// </summary>
        [Test]
        public void TheFileHoldsTheFourteenBytesInTheOriginalsOrder()
        {
            var g = new GameState();
            var store = new MemoryStore();
            g.Options.Store = store;
            Assert.That((OptionsFile.Load(g), Opts(g)), Is.EqualTo((false, "9 1 1 1 1 128 1 1 0 0")), "no file: the defaults stay");
            var file = new byte[] { 3, 1, 0, 1, 1, 70, 1, 0, 9, 1, 1, 0x11, 0x22, 0x33 };
            store.File = file;
            Assert.That(OptionsFile.Load(g), Is.True);
            Assert.That((Opts(g), g.FogLimit), Is.EqualTo(("3 1 0 1 1 70 1 0 1 1", 9)), "load.file: the options and the fog limit");
            g.FogLimit = 0x40;
            g.Options.Floors = 0;
            Assert.That(OptionsFile.Save(g), Is.True);
            Assert.That(store.File, Is.EqualTo(new byte[] { 3, 0, 0, 1, 1, 70, 1, 0, 0x40, 1, 1, 0x11, 0x22, 0x33 }), "save: the state's bytes, the fog limit at 8, the kept bytes at 11 to 13");
        }

        /// <summary>
        /// opts1 drag.: each slider follows the pointer's column while the button is held, (column - 0x90) / 10 (the
        /// distancing column - 0x90), held to 0 .. 9, 0 .. 14 and 0 .. 0x80; nine columns from three starts, and the
        /// palette past its end. A change of the palette's intensity tells the presentation (GameOptions.Version).
        /// </summary>
        [TestCase(0, 0, 0)]
        [TestCase(0, 1, 0)]
        [TestCase(0, 2, 4)]
        [TestCase(1, 0, 0)]
        [TestCase(1, 1, 0)]
        [TestCase(1, 2, 4)]
        [TestCase(2, 0, 0)]
        [TestCase(2, 1, 5)]
        [TestCase(2, 2, 48)]
        public void TheSlidersFollowThePointerColumnHeldToTheirEnds(int slider, int start, int want)
        {
            int[] cols = { 0x80, 0x90, 0x95, 0x9a, 0xa0, 0xc0, 0xe0, 0x120, 0x10 };
            var script = Enumerable.Range(0, 9).Select(x => cols[(x + start * 3) % 9]).ToArray();
            var g = TestWorld.New();
            SetOpts(g, start * 3, 0, 0, 0, 0, start * 50, 0, 0, start * 5, 0);
            int version = g.Options.Version;
            var drag = slider == 0 ? OptionsScreen.DragClickSpeed(g, L, null) : slider == 1 ? OptionsScreen.DragPalette(g, L, null) : OptionsScreen.DragDistancing(g, L, null);
            (g.Input.PointerCol, g.Input.Buttons) = (script[0], 1);
            Assert.That(Drive(g, drag, w => { if (w < script.Length) g.Input.PointerCol = script[w]; else g.Input.Buttons = 0; }), Is.True);
            int value = slider == 0 ? g.Input.DoubleClickSpeed : slider == 1 ? g.Options.PaletteIntensity : g.Distancing;
            Assert.That(value, Is.EqualTo(want));
            if (slider == 1) Assert.That(g.Options.Version, Is.GreaterThan(version), "the palette's changes were told");
        }

        /// <summary>opts1 drag.palette.far: the column past the track gives 16, held to 14; 14 again changes nothing; then 12.</summary>
        [Test]
        public void ThePaletteSliderStopsAtItsEnd()
        {
            var g = TestWorld.New();
            g.Options.PaletteIntensity = 2;
            int[] script = { 0x130, 0x130, 0x110 };
            var seen = new List<int>();
            (g.Input.PointerCol, g.Input.Buttons) = (script[0], 1);
            Drive(g, OptionsScreen.DragPalette(g, L, null), w =>
            {
                seen.Add(g.Options.PaletteIntensity);
                if (w < script.Length) g.Input.PointerCol = script[w]; else g.Input.Buttons = 0;
            });
            Assert.That(seen, Is.EqualTo(new[] { 14, 14, 12 }));
        }

        /// <summary>
        /// opts1 drag.distance and fog.c: the fog limit follows only when the button is let go, 0x80 - ((0x80 - fog range) x
        /// distancing + 0x40) / 128 with C's division (fog range 130 and distancing 48: 128, not 129).
        /// </summary>
        [TestCase(130, 0xc0, 128)]
        [TestCase(30, 0x110, 30)]
        [TestCase(110, 0x10, 128)]
        public void TheFogLimitFollowsTheDistancingWhenTheButtonIsLetGo(int fogRange, int col, int want)
        {
            var g = TestWorld.New();
            g.Here.Data.Header.FogRange = (short)fogRange;
            g.FogLimit = 9;
            int during = -1;
            (g.Input.PointerCol, g.Input.Buttons) = (col, 1);
            Drive(g, OptionsScreen.DragDistancing(g, L, null), w => { if (w == 1) during = g.FogLimit; else g.Input.Buttons = 0; });
            Assert.That((during, g.FogLimit), Is.EqualTo((9, want)));
        }

        static IEnumerable<TestCaseData> ScreenClicks()
        {
            int[] cols = { 0x80, 0xb0, 0x70, 0x90, 0x9c, 0xff, 0x170 };
            int[][] sc = { new[] { 0, 0x80, 3 }, new[] { 1, 0x80, 3 }, new[] { 1, 0xb0, 3 }, new[] { 2, 0x80, 3 }, new[] { 3, 0x80, 3 }, new[] { 4, 0x80, 3 },
                           new[] { 5, 0x80, 3 }, new[] { 6, 0x80, 3 }, new[] { 7, 0x80, 3 }, new[] { 8, 0x80, 3 }, new[] { 9, 0x80, 3 }, new[] { 2, 0x70, 3 }, new[] { 3, 0x80, 25 } };
            string[] want =
            {
                "0 1 0 1 0 40 1 0 7 0", "2 0 0 1 0 40 1 0 7 0", "2 1 0 1 0 40 1 0 7 0", "2 1 1 1 0 40 1 0 7 0", "2 1 0 0 0 40 1 0 7 0",
                "2 1 0 1 1 40 1 0 7 0", "2 1 0 1 0 0 1 0 7 0", "2 1 0 1 0 40 0 0 7 0", "2 1 0 1 0 40 1 1 7 0", "2 1 0 1 0 40 1 0 11 0",
                "2 1 0 1 0 40 1 0 7 1", "2 1 0 1 0 40 1 0 7 0", "2 1 0 1 0 40 1 0 7 0", "0 1 0 1 0 40 1 0 7 0", "2 1 0 1 1 40 1 0 7 0",
            };
            for (int k = 0; k < 15; k++)
            {
                int line = k < 13 ? sc[k][0] : k == 13 ? 0 : 4;
                int col = k < 13 ? sc[k][1] : 0x80;
                int row = k < 13 ? 15 + 30 * line + sc[k][2] : k == 13 ? 10 : 15 + 30 * 4 + 24;
                bool slider = line == 0 || line == 5 || line == 8 || k == 13;
                var drag = slider ? Enumerable.Range(0, 4).Select(i => cols[(i + k) % 7]).ToArray() : new int[0];
                yield return new TestCaseData(col, row, drag, want[k]).SetName($"screen.{k} column {col} row {row}");
            }
        }

        /// <summary>
        /// opts1 screen.0 to 14: the line is (row - 15) / 30 with C's division (row 10 is line 0), the rows 25 to 29 of a
        /// line take no click, nor do the columns left of 0x78; a check box only left of column 0xa8; a slider follows
        /// the columns dragged after the click; switching the music on plays the level's music; switching the sound off
        /// switches the effects off and stops the sample (snd_sfx_set_enabled); the right button leaves the screen, which closes.
        /// </summary>
        [TestCaseSource(nameof(ScreenClicks))]
        public void ClicksPickTheLineByRowAndColumn(int col, int row, int[] drag, string want)
        {
            var g = TestWorld.New();
            g.Here.Data.Header.Music = 5;
            SetOpts(g, 2, 1, 0, 1, 0, 40, 1, 0, 7, 0);
            g.Music.Enabled = false;        // as options_load leaves it with the music option off
            // per wait: the click, the dragged columns, let go, the right button
            var script = new List<(int buttons, int col, int row)> { (1, col, row) };
            script.AddRange(drag.Select(c => (1, c, 0)));
            script.Add((0, 0, 0));
            script.Add((Mouse.ButtonRight, 0, 0));
            bool ended = Drive(g, OptionsScreen.Run(g, L), w =>
            {
                var s = script[System.Math.Min(w - 1, script.Count - 1)];
                (g.Input.Buttons, g.Input.PointerCol, g.Input.PointerRow) = s;
            });
            var music = new List<(int, int, int)>();
            int stops = 0;
            while (g.Events.TryTake(out var e))
            {
                if (e.Kind == GameEventKind.PlayMusic) music.Add((e.Sound.Group, e.Sound.Song, e.Sound.Fade));
                if (e.Kind == GameEventKind.StopSample) stops++;
            }
            Assert.That((ended, g.Screen.FullOpen), Is.EqualTo((true, false)), "the right button left the screen");
            Assert.That(Opts(g), Is.EqualTo(want));
            bool musicOn = want == "2 1 0 1 0 40 1 1 7 0";
            Assert.That(music, Is.EqualTo(musicOn ? new[] { (5, 1, 2500) } : new (int, int, int)[0]), "music switched on fades the level's music (its song 1) in over 2500 ms (menu.c:306)");
            Assert.That(g.Music.Enabled, Is.EqualTo(musicOn), "the music follows the music option");
            bool soundOff = want == "2 1 0 1 0 40 0 0 7 0";
            Assert.That((g.Sound.Enabled, stops), Is.EqualTo((!soundOff, soundOff ? 1 : 0)), "the effects follow the sound option");
        }

        // The game menu with the pointer on its options entry; the test world with the game's tables.
        static GameState MenuWorld()
        {
            var g = TestWorld.New();
            g.Spells = StrahdSpells.Tables;
            (g.Input.PointerRow, g.Input.PointerCol) = (10, Simulation.GameMenu.Options * g.Spells.Menu.EntryCols + 5);
            return g;
        }

        // Drives the game menu: press the options entry, let go; at wait 3 `onScreen` (a click on the screen) or none; then the
        // right button with the pointer below the strip, then let go. Returns whether the options screen stood.
        static bool OptionsFromTheMenu(GameState g, (int col, int row)? click = null)
        {
            bool shown = false;
            int offset = click == null ? 0 : 2;
            Assert.That(Drive(g, Simulation.GameMenu.Run(g), w =>
            {
                shown |= g.Screen.FullOpen;
                if (w == 1) g.Input.Buttons = 1;
                else if (w == 2) g.Input.Buttons = 0;
                else if (click != null && w == 3) (g.Input.Buttons, g.Input.PointerCol, g.Input.PointerRow) = (1, click.Value.col, click.Value.row);
                else if (click != null && w == 4) g.Input.Buttons = 0;
                else if (w == 3 + offset) (g.Input.Buttons, g.Input.PointerRow) = (Mouse.ButtonRight, 100);
                else g.Input.Buttons = 0;
            }), Is.True, "the menu ended");
            return shown;
        }

        /// <summary>The menu's options entry shows the options screen, then writes the options file (options_save); a write that fails says so.</summary>
        [TestCase(false)]
        [TestCase(true)]
        public void TheOptionsEntryShowsTheScreenThenWritesTheFile(bool fails)
        {
            var g = MenuWorld();
            var store = new MemoryStore { Fails = fails };
            g.Options.Store = store;
            bool shown = OptionsFromTheMenu(g);
            Assert.That((shown, store.Writes), Is.EqualTo((true, 1)), "the screen stood, the file was written once");
            if (fails) Assert.That(g.MessageText, Is.EqualTo(L.SaveFailed));
            else Assert.That(store.File, Is.EqualTo(OptionsFile.ToBytes(g)));
        }

        /// <summary>The game's start-up reads the options file (game_init: options_load) from the place the starter gives.</summary>
        [Test]
        public void TheStartUpReadsTheOptionsFile()
        {
            var g = new GameState { FrameTicks = StrahdMainLoop.FrameTicks, TitleLayout = StrahdTitle.Layout };
            var store = new MemoryStore { File = new byte[] { 3, 1, 0, 1, 1, 70, 1, 0, 9, 1, 1, 0, 0, 0 } };
            IEnumerable<Request> LoadInto(GameState s, Out<int> loaded)
            {
                loaded.Value = 1;
                yield break;
            }
            (g.Input.PointerRow, g.Input.PointerCol, g.Input.Buttons) = (293, 100, 1);       // the title menu's load
            Assert.That(Drive(g, StrahdMainLoop.GameInit(g, null, new ProgramConfig { IntroDone = true, Options = store }, LoadInto), w => { }), Is.True);
            Assert.That((Opts(g), g.Options.Store), Is.EqualTo(("3 1 0 1 1 70 1 0 1 1", store)));
        }

        /// <summary>Smoke: the menu's options, the sky switched off: the frame no longer seeds the random numbers after the sky (view_render_scene).</summary>
        [Test]
        public void SkyOffStopsTheSeedAfterTheSky()
        {
            var g = MenuWorld();
            var h = g.Here.Data.Header;
            (h.Sky, h.CeilingColour) = (0, 0);
            bool Seeds()
            {
                g.Clock.Ticks = 777;
                g.Random.Seed(1234);
                StrahdMainLoop.SeedAfterSky(g);
                return g.Random.Next() == new OriginalRandom(777).Next();
            }
            Assert.That(Seeds(), Is.True, "with the sky on the frame seeds");
            Assert.That(OptionsFromTheMenu(g, (0x80, 15 + 30 * OptionsScreen.Sky + 5)), Is.True);
            Assert.That((g.SkyOption, Seeds()), Is.EqualTo((false, false)), "sky off, no seed");
        }
    }
}
