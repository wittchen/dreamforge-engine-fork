// SPDX-License-Identifier: GPL-3.0-only
// Strahd's credits (Games/Strahd/StrahdCredits; revenloft-re src/game/ui/credits.c, credits_run): which line stands in
// which buffer and where it is drawn, the underlines and the wrap, one pass a tick, the end by a click or a pending key,
// and the end of the program without music of the credits' own. Made-up art, no game data: font 5 with 6 columns a
// character and glyphs 10 rows high, string n is "S<n>" (as revenloft-re's tests/game/ui/t_cred1.c), the two pictures
// are opaque. The places at 100 passes (scroll 0xbb6) and 392 passes (0x1fe) are the ones of the two pictures of the
// credits the owner accepted before the build.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;
using DreamForge.Tests.Items;
using NUnit.Framework;

namespace DreamForge.Tests.Films
{
    public class CreditsTests
    {
        const int HudBase = 6, GlyphRows = 10, Advance = 6;

        // T with string n "S<n>" (the file is XORed with 0xDC).
        static byte[] Strings(int count)
        {
            var b = new List<byte>(BitConverter.GetBytes(count));
            var bodies = Enumerable.Range(0, count).Select(n => System.Text.Encoding.ASCII.GetBytes($"S{n}")).ToArray();
            int at = 4 + 4 * count;
            foreach (var t in bodies) { b.AddRange(BitConverter.GetBytes(at)); at += 2 + t.Length; }
            foreach (var t in bodies)
            {
                b.Add((byte)t.Length); b.Add((byte)(t.Length >> 8));
                b.AddRange(t.Select(c => (byte)(c ^ 0xDC)));
            }
            return b.ToArray();
        }

        // A picture of 320 x 200 stored as 200 sprites of one row, as the credits' pictures are; all colour 1, opaque.
        static byte[] HalfScreen()
        {
            var e = new List<byte> { (byte)'E', (byte)'H', SpriteSheet.Type, SpriteSheet.HeaderSize, 0 };
            e.AddRange(new byte[] { 200, 0, 1, 0, 320 / 8, 0xFF, ResCompression.None, 0 });
            e.AddRange(Enumerable.Repeat((byte)1, 320 * 200));
            return e.ToArray();
        }

        static GameState WithArt()
        {
            var entries = Enumerable.Repeat(Array.Empty<byte>(), HudBase + StrahdCredits.LowerPicture + 1).ToArray();
            entries[StrahdCredits.Font] = InventoryScreenTests.Sprites(GameFont.Characters, GlyphRows, Enumerable.Repeat((byte)Advance, GameFont.Characters).ToArray());
            entries[HudBase + StrahdCredits.UpperPicture] = HalfScreen();
            entries[HudBase + StrahdCredits.LowerPicture] = HalfScreen();
            var files = new Dictionary<string, byte[]> { ["RES0"] = InventoryScreenTests.Res(entries), ["T"] = Strings(StrahdCredits.FirstString + StrahdCredits.LineCount) };
            return new GameState { Art = new ScreenArt(name => files.TryGetValue(name, out var f) ? f : throw new FileNotFoundException(name)) { HudBase = HudBase }, UiSoundBase = 40 };
        }

        // The credits started and run until their pass `passes` has drawn: the fade in stands its ticks, then one pass a tick.
        static SequenceRunner AfterPasses(GameState g, int passes)
        {
            var runner = new SequenceRunner(StrahdCredits.Run(g), g);
            runner.Advance(0, null);
            runner.Advance(TitleScreen.FadeTicks + passes - 1, null);
            return runner;
        }

        // The lines on the screen shown: by row, the column of the first glyph and the text.
        static Dictionary<int, (int X, string Text)> Shown(GameState g) =>
            g.Screen.Full.Ops.Where(o => o.What == IndexedCanvas.Op.Kind.Draw && o.Picture.Res == "RES0" && o.Picture.Entry == StrahdCredits.Font)
                .GroupBy(o => o.Y)
                .ToDictionary(r => r.Key, r => (r.Min(o => o.X), new string(r.OrderBy(o => o.X).Select(o => (char)o.Picture.Frame).ToArray())));

        // The underlines on the screen shown, as column,row,width.
        static List<string> Underlines(GameState g) =>
            g.Screen.Full.Ops.Where(o => o.What == IndexedCanvas.Op.Kind.Rect && o.Colour == StrahdCredits.UnderlineColour)
                .Select(o => $"{o.X},{o.Y},{o.W}").OrderBy(s => s).ToList();

        // Line n of the credits as drawn: its text, its first column, its underline when it has one.
        static string Text(int line) => $"S{StrahdCredits.FirstString + line}";
        static int Column(int line) => StrahdCredits.Middle - Text(line).Length * Advance / 2;
        static string Underline(int line, int row) => $"{Column(line)},{row + StrahdCredits.UnderlineDrop},{Text(line).Length * Advance / 2 * 2 + 1}";

        /// <summary>
        /// Picture 7a (pass 100, scroll 0xbb6): the 13 lines scrolled in since 0xaf0 are 191, 0, 1, ..., 11, so line 191
        /// stands in buffer 4 at row 82 - 6 + 64 = 140, line 0 in buffer 5 at row 156, lines 1 to 10 below it 16 rows
        /// apart, the last (row 316) cut at the window's edge (row 317), line 11 below the window only on the draw page;
        /// buffers 0 to 3 are still empty (the credits begin with an empty screen). Lines 0 and 4 are underlined, 12 rows
        /// below their tops.
        /// </summary>
        [Test]
        public void AtTheHundredthPassLineZeroStandsInTheFifthBufferAndTheLinesStopAtTheWindowsEdge()
        {
            var g = WithArt();
            AfterPasses(g, 100);
            var expected = Enumerable.Range(0, 11).ToDictionary(line => 156 + 16 * line, line => (Column(line), Text(line)));
            expected[140] = (Column(191), Text(191));
            Assert.That(Shown(g), Is.EquivalentTo(expected), "lines 0 to 10, centred on column 160");
            Assert.That(Underlines(g), Is.EqualTo(new[] { Underline(0, 156), Underline(4, 220) }.OrderBy(s => s)), "the headings 0 and 4");
            var drawn = g.Screen.Pages.Draw.Ops.Count(o => o.What == IndexedCanvas.Op.Kind.Draw && o.Y == 332 && o.Picture.Entry == StrahdCredits.Font);
            Assert.That(drawn, Is.EqualTo(Text(11).Length), "line 11 is drawn at row 332, below the window");
        }

        /// <summary>
        /// Picture 7b (pass 392): the counter wrapped at 0xc00, so the pass draws at 0x1fe (row offset 14): lines 32 to 46
        /// stand at rows 84 to 308, line 31 above the window; the underlines follow the line's number mod 192 (34, 38, 42).
        /// The pass after it draws 2 rows higher.
        /// </summary>
        [Test]
        public void AfterTheWrapTheLinesAndTheirUnderlinesFollowTheCounterAndMoveTwoRowsAPass()
        {
            var g = WithArt();
            var runner = AfterPasses(g, 392);
            var expected = Enumerable.Range(32, 15).ToDictionary(line => 84 + 16 * (line - 32), line => (Column(line), Text(line)));
            Assert.That(Shown(g), Is.EquivalentTo(expected), "lines 32 to 46");
            Assert.That(Underlines(g), Is.EqualTo(new[] { Underline(34, 116), Underline(38, 180), Underline(42, 244) }.OrderBy(s => s)), "the headings 34, 38, 42");
            Assert.That(g.Screen.Full.Ops.Count, Is.LessThan(150), "the screen holds the calls of one pass (two pictures, 17 lines, their underlines), not of all passes");
            runner.Advance(1, null);
            Assert.That(Shown(g).Keys.Min(), Is.EqualTo(82), "one tick later: line 32 two rows higher");
        }

        /// <summary>
        /// A click ends the credits; then the music fades out and stops, both pages are cleared and the program ends with
        /// exit code 0. The credits start no music of their own: the song that played before (the ending film's) plays on
        /// until the end. Their palette is COLORS entry 13 and their sound the interface's 0x11.
        /// </summary>
        [Test]
        public void AClickEndsTheCreditsAndTheProgramWithoutMusicOfTheirOwn()
        {
            var g = WithArt();
            MusicPlayer.Play(g, 22, 1);
            while (g.Events.TryTake(out _)) { }
            var runner = AfterPasses(g, 3);
            Assert.That(g.ScreenPalette, Is.EqualTo(StrahdCredits.Palette), "the credits' palette");
            Assert.That(Shown(g), Is.Empty, "the first passes show only empty buffers");
            runner.Advance(0, new[] { InputEvent.Pointer(1, 160, 200) });
            runner.Advance(1, new[] { InputEvent.Pointer(0, 160, 200) });
            runner.Advance(200, null);
            var events = new List<GameEvent>();
            while (g.Events.TryTake(out var e)) events.Add(e);
            var kinds = events.Select(e => e.Kind).Where(k => k != GameEventKind.PlaySample).ToList();
            Assert.That(kinds, Is.EqualTo(new[] { GameEventKind.FadeOutMusic, GameEventKind.StopMusic, GameEventKind.Exit }), "fade, stop, end; no music started");
            Assert.That(events.Single(e => e.Kind == GameEventKind.Exit).Value, Is.EqualTo(0), "exit code 0");
            Assert.That(events.Single(e => e.Kind == GameEventKind.PlaySample).Sound.Sample, Is.EqualTo(40 + StrahdCredits.Sound), "the sound at the fade in");
            Assert.That(g.Screen.Full.Ops.Count(o => o.What == IndexedCanvas.Op.Kind.Draw), Is.Zero, "both pages cleared");
        }

        /// <summary>
        /// DF-E155: a key pending when the loop begins (Escape still held from skipping the ending's film) ends the credits
        /// before their first pass; the program ends.
        /// </summary>
        [Test]
        public void AKeyStillHeldEndsTheCreditsBeforeTheirFirstPass()
        {
            var g = WithArt();
            var runner = new SequenceRunner(StrahdCredits.Run(g), g);
            runner.Advance(0, new[] { InputEvent.KeyDown(Keyboard.ScanEsc) });
            runner.Advance(TitleScreen.FadeTicks, null);
            Assert.That(g.Screen.Pages.Page.Sum(p => p.Ops.Count(o => o.What == IndexedCanvas.Op.Kind.Draw && o.Picture.Entry == StrahdCredits.Font)), Is.Zero, "no line drawn");
            runner.Advance(200, null);
            var exits = new List<int>();
            while (g.Events.TryTake(out var e)) if (e.Kind == GameEventKind.Exit) exits.Add(e.Value);
            Assert.That(exits, Is.EqualTo(new[] { 0 }), "the program ends");
        }
    }
}
