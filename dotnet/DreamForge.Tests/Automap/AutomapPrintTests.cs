// SPDX-License-Identifier: GPL-3.0-only
// The automap's text file (Simulation/Automap/AutomapPrint, revenloft-re src/game/ui/automap.c): the map's text after
// tests/expected/code2/amap4.txt print.4 and print.7 (built as tests/game/ui/t_amap4.c builds them), the note list in the
// file form after notelist.5, .6, .7 and .9 (bytes and CRC of the template), the text as UTF-8, the file name with its
// digits in order (B033), the beep when nothing can be written and a smoke test on the quick start.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using DreamForge.Games;
using DreamForge.Simulation;
using DreamForge.Tests.World;
using NUnit.Framework;

namespace DreamForge.Tests.Automap
{
    public class AutomapPrintTests
    {
        // The test world with the game's automap layout and a map of `width` x `height` class bytes, all `fill`.
        static GameState World(int width, int height, byte fill)
        {
            var g = TestWorld.New();
            g.Automap.Layout = StrahdAutomap.Layout;
            g.Automap.Level = g.Level;
            g.Automap.Live = true;
            g.Automap.Width = width;
            g.Automap.Height = height;
            Array.Fill(g.Automap.Cells, AutomapCells.None);
            for (int i = 0; i < width * height; i++) g.Automap.Cells[i] = fill;
            g.Here.Fixtures.Clear();
            return g;
        }

        // t_amap4's note(): a note at map pixel (x, y) with `text` at the chain's end.
        static void Note(byte[] notes, int x, int y, string text)
        {
            int note = AutomapNotes.Start(notes, x, y);
            foreach (char c in text) AutomapNotes.Add(notes, note, (byte)c);
        }

        static PlacedObject Fixture(int type, int x, int y) => new PlacedObject { Type = type, Col = x << 16, Row = y << 16 };

        // A line of the note list: `start` filled with spaces to 79 characters, then CR LF.
        static string Line(string start) => start.PadRight(AutomapPrint.LineLength) + "\r\n";

        static byte[] Bytes(string s) => s.Select(c => (byte)c).ToArray();

        static uint Crc(byte[] b)
        {
            uint c = 0xFFFFFFFF;
            foreach (byte x in b)
            {
                c ^= x;
                for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? c >> 1 ^ 0xEDB88320 : c >> 1;
            }
            return ~c;
        }

        [Test]
        public void TheMapsTextIsTheTemplatesFileForm()
        {
            // print.4 (and print.5, the same file): walls, glyph classes, a cell not shown, fixtures and labels
            var g = World(4, 3, 1);
            var cells = g.Automap.Cells;
            cells[1] = 0x20; cells[2] = 0x33; cells[3] = 0x34; cells[5] = AutomapCells.None; cells[6] = 2; cells[7] = 0x2E; cells[9] = 5; cells[10] = 3;
            g.Here.Fixtures.AddRange(new[] { Fixture(0x3C, 1, 1), Fixture(0x41, 2, 1), Fixture(0x42, 3, 1), Fixture(0x3B, 0, 0) });
            Note(g.Here.Notes, 8, 5, "ab");
            Note(g.Here.Notes, 16, 10, "c\rd");
            Note(g.Here.Notes, 24, 0, "e");
            byte[] print4 = AutomapPrint.Print(g);
            string map4 = "\u00FE\u00DB\u00DB\r\n\u00DFA\u00DB\r\n\u00B2*B\r\nC\u00FE\u00DB\r\n";
            byte[] expected4 = Bytes(map4 + Line("A : ab") + "\n" + Line("B : c") + Line("    d") + "\n" + Line("C : e") + "\n" + "\r\n");
            Assert.That((expected4.Length, Crc(expected4)), Is.EqualTo((349, 0xDAF00920u)), "the expectation is the template's print.4");
            Assert.That(print4, Is.EqualTo(expected4), "print.4");
            Assert.That(AutomapPrint.ToText(print4).Substring(0, 20), Is.EqualTo("■██\r\n▀A█\r\n▓*B\r\nC■█\r\n"), "print.4's map as text");

            // print.7: a door without a record beside open floor picks one of the glyph tiles (0x21), under a label
            g = World(4, 3, 1);
            cells = g.Automap.Cells;
            cells[1] = 0x20; cells[4] = (byte)'/'; cells[5] = 3;
            Note(g.Here.Notes, 8, 5, "f");
            byte[] print7 = AutomapPrint.Print(g);
            byte[] expected7 = Bytes("\u00DB\u00FA\u00DB\r\n\u00DFA\u00DB\r\n\u00DB\u00DB\u00DB\r\n\u00DB\u00DB\u00DB\r\n" + Line("A : f") + "\n" + "\r\n");
            Assert.That((expected7.Length, Crc(expected7)), Is.EqualTo((104, 0x735894A1u)), "the expectation is the template's print.7");
            Assert.That(print7, Is.EqualTo(expected7), "print.7");
            Assert.That(AutomapPrint.ToText(print7).Substring(0, 5), Is.EqualTo("█·█\r\n"), "print.7's first line as text");
        }

        [Test]
        public void TheNoteListIsTheTemplatesFileForm()
        {
            byte[] List(Action<byte[]> notes)
            {
                var buffer = new byte[AutomapNotes.BufferSize];
                notes(buffer);
                var output = new List<byte>();
                AutomapPrint.NoteList(buffer, output);
                return output.ToArray();
            }
            Assert.That(List(n => { }), Is.EqualTo(Bytes("\r\n")), "notelist.4: no notes");
            Assert.That(List(n => Note(n, 10, 10, "hello")), Is.EqualTo(Bytes(Line("A : hello") + "\n\r\n")), "notelist.5");
            var cases = new (string id, Action<byte[]> notes, int length, uint crc)[]
            {
                ("notelist.6", n => { Note(n, 10, 10, "two\rlines"); Note(n, 20, 20, "\r\rx"); }, 409, 0x023D9B98),
                ("notelist.7", n => { for (int i = 0; i < 30; i++) Note(n, i, i, ((char)('a' + i % 26)).ToString()); }, 2462, 0x0E2F84AA),
                ("notelist.9", n => { for (int i = 0; i < 55; i++) Note(n, i, i, "a"); Note(n, 60, 60, "end\r"); }, 4594, 0x68A5A626),
            };
            foreach (var c in cases)
            {
                byte[] list = List(c.notes);
                Assert.That((list.Length, Crc(list)), Is.EqualTo((c.length, c.crc)), c.id);
            }
            byte[] wrapped = List(cases[1].notes);
            Assert.That(Encoding.ASCII.GetString(wrapped, 26 * (AutomapPrint.LineLength + 3), 4), Is.EqualTo("AA: "), "notelist.7: the 27th note is labelled AA");
        }

        /// <summary>The other games' form: one CR LF after each note, an empty line only behind a text that ends in a line break.</summary>
        [Test]
        public void ANoteMayEndInOneLineEnd()
        {
            var buffer = new byte[AutomapNotes.BufferSize];
            Note(buffer, 10, 10, "one");
            Note(buffer, 20, 20, "two\r");
            var output = new List<byte>();
            AutomapPrint.NoteList(buffer, output, true);
            Assert.That(output, Is.EqualTo(Bytes(Line("A : one") + Line("B : two") + "\r\n\r\n")));
        }

        [Test]
        public void TheFileNamesDigitsAreHundredsTensUnits()
        {
            // B033: the original's save.* names level 12 AUTO021.MAP, level 123 AUTO132.MAP, level 31 AUTO013.MAP
            var layout = StrahdAutomap.Layout;
            Assert.That(new[] { 0, 7, 12, 123, 31 }.Select(level => AutomapPrint.FileName(layout, level)),
                        Is.EqualTo(new[] { "AUTO000.MAP", "AUTO007.MAP", "AUTO012.MAP", "AUTO123.MAP", "AUTO031.MAP" }));
            var a = new AutomapState { Layout = layout, FileFolder = Path.Combine("x", "y") };
            Assert.That(AutomapPrint.FilePath(a, 12), Is.EqualTo(Path.Combine("x", "y", "AUTOMAPS", "AUTO012.MAP")), "below the folder, in the game's subfolder");
        }

        [Test]
        public void WithoutAFolderOrWhenTheFileCannotBeWrittenNothingIsWrittenAndTheGameBeeps()
        {
            var g = World(2, 2, 1);
            g.Automap.FileFolder = null;
            Assert.That(AutomapPrint.SaveFile(g, 3), Is.False, "no folder");
            Assert.That(g.Events.TryTake(out var e) && e.Kind == GameEventKind.Beep, Is.True, "no folder: the beep");

            string blocker = Path.Combine(Path.GetTempPath(), "dreamforge-automap-" + Guid.NewGuid().ToString("N"));
            File.WriteAllText(blocker, "a file where the folder would be");
            try
            {
                g.Automap.FileFolder = blocker;
                Assert.That(AutomapPrint.SaveFile(g, 3), Is.False, "the folder is a file");
                Assert.That(g.Events.TryTake(out e) && e.Kind == GameEventKind.Beep, Is.True, "the folder is a file: the beep");
                Assert.That(File.ReadAllText(blocker), Is.EqualTo("a file where the folder would be"), "nothing written");
            }
            finally
            {
                File.Delete(blocker);
            }
        }

        [Test]
        public void SmokeTheQuickStartsMapIsSavedAsUtf8Text()
        {
            var g = TestWorld.QuickStart();
            var a = g.Automap;
            a.Level = g.Level;
            a.Live = true;
            Assert.That(AutomapCells.Load(g, g.Level), Is.True);
            while (g.Events.TryTake(out _)) { }
            string folder = Path.Combine(Path.GetTempPath(), "dreamforge-automap-" + Guid.NewGuid().ToString("N"));
            try
            {
                a.FileFolder = folder;
                Assert.That(AutomapPrint.SaveFile(g, g.Level), Is.True, "saved");
                Assert.That(AutomapPrint.SaveFile(g, g.Level), Is.True, "saved again over the file");
                Assert.That(g.Events.Count, Is.Zero, "no beep");
                string path = AutomapPrint.FilePath(a, g.Level);
                Assert.That(path, Does.StartWith(folder));
                byte[] raw = File.ReadAllBytes(path);
                Assert.That(raw.Take(3), Is.Not.EqualTo(new byte[] { 0xEF, 0xBB, 0xBF }), "no byte order mark");
                string text = new UTF8Encoding(false, true).GetString(raw);
                Assert.That(text, Is.EqualTo(AutomapPrint.ToText(AutomapPrint.Print(g))), "the map's text");
                string[] lines = text.Split("\r\n");
                Assert.That(lines.Take(a.Width).All(l => l.Length == a.Height), Is.True, "a line per map column, a character per map row");
                Assert.That(text, Does.Contain("·"), "seen floor");
            }
            finally
            {
                if (Directory.Exists(folder)) Directory.Delete(folder, true);
            }
        }
    }
}
