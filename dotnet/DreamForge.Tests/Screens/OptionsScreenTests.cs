// SPDX-License-Identifier: GPL-3.0-only
// The game menu's options screen and the options file (Simulation/Screens/OptionsScreen, Simulation/State/GameOptions;
// revenloft-re src/game/ui/menu.c options_*). Expected values from revenloft-re's tests/expected/code2/opts1.txt
// (families save., load., drag., screen.).
using System.Collections.Generic;
using System.Linq;
using DreamForge.Core;
using DreamForge.Games;
using DreamForge.Simulation;
using DreamForge.Tests.World;
using NUnit.Framework;

namespace DreamForge.Tests.Screens
{
    public class OptionsScreenTests
    {
        static OptionsLayout L => StrahdSpells.Tables.Menu.Options;

        /// <summary>The options file in memory: what was written last, how often, and whether a write fails.</summary>
        sealed class MemoryStore : IOptionsStore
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
        /// the columns dragged after the click; switching the music on plays the level's music; the right button leaves
        /// the screen, which closes.
        /// </summary>
        [TestCaseSource(nameof(ScreenClicks))]
        public void ClicksPickTheLineByRowAndColumn(int col, int row, int[] drag, string want)
        {
            var g = TestWorld.New();
            g.Here.Data.Header.Music = 5;
            SetOpts(g, 2, 1, 0, 1, 0, 40, 1, 0, 7, 0);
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
            var music = new List<int>();
            while (g.Events.TryTake(out var e)) if (e.Kind == GameEventKind.Music) music.Add(e.Value);
            Assert.That((ended, g.Screen.FullOpen), Is.EqualTo((true, false)), "the right button left the screen");
            Assert.That(Opts(g), Is.EqualTo(want));
            Assert.That(music, Is.EqualTo(want == "2 1 0 1 0 40 1 1 7 0" ? new[] { 5 } : new int[0]), "music switched on plays the level's music");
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
