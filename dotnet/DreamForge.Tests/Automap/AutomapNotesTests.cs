// SPDX-License-Identifier: GPL-3.0-only
// The automap's notes (Simulation/Automap/AutomapNotes, revenloft-re src/game/level/amnotes.c; cases after
// tests/game/level/t_amnr.c): starting a note while there is room, the room for a character, an empty note taken out,
// a note cut out with the chain moving up, the labels, and a chain read from a file that ends past the buffer (DF-E112).
using System.Linq;
using DreamForge.Simulation;
using NUnit.Framework;

namespace DreamForge.Tests.Automap
{
    public class AutomapNotesTests
    {
        // A chain of notes with the given texts, each at (10 * k, 20 * k).
        static byte[] Chain(params string[] texts)
        {
            var notes = new byte[AutomapNotes.BufferSize];
            for (int k = 0; k < texts.Length; k++)
            {
                int note = AutomapNotes.Start(notes, 10 * k, 20 * k);
                foreach (char c in texts[k]) AutomapNotes.Add(notes, note, (byte)c);
                AutomapNotes.End(notes, note);
            }
            return notes;
        }

        static string Text(byte[] notes, int note) =>
            new string(notes.Skip(note + AutomapNotes.HeadSize).Take(AutomapNotes.Length(notes, note)).Select(b => (char)b).ToArray());

        [Test]
        public void ANoteStartsAndAddsOnlyWhileTheChainIsBelowItsRoom()
        {
            var notes = new byte[AutomapNotes.BufferSize];
            int note = AutomapNotes.Start(notes, 3, 4);
            int count = 0;
            while (AutomapNotes.HaveRoom(notes)) { AutomapNotes.Add(notes, note, (byte)'x'); count++; }
            Assert.That(count, Is.EqualTo(AutomapNotes.Room - AutomapNotes.HeadSize), "characters until the chain holds 0x7EE bytes");
            Assert.That(AutomapNotes.Size(notes), Is.EqualTo(AutomapNotes.Room));
            Assert.That(AutomapNotes.Start(notes, 0, 0), Is.EqualTo(-1), "no room for another note");
        }

        [Test]
        public void AnEmptyNoteIsTakenOutAgain()
        {
            var notes = Chain("AB");
            int note = AutomapNotes.Start(notes, 7, 8);
            AutomapNotes.End(notes, note);
            Assert.That(AutomapNotes.Tail(notes), Is.EqualTo(note), "the empty note's record ends the chain");
            Assert.That(notes.Skip(note).Take(AutomapNotes.HeadSize + 1), Is.All.Zero);
            Assert.That(AutomapNotes.Size(notes), Is.EqualTo(AutomapNotes.HeadSize + 2));
        }

        [Test]
        public void ANoteCutOutMovesTheRestUpAndClearsTheFreedBytes()
        {
            var notes = Chain("ONE", "TWO\rLINES", "C");
            int second = AutomapNotes.HeadSize + 3;
            int sizeBefore = AutomapNotes.Size(notes);
            AutomapNotes.Remove(notes, second);
            Assert.That(Text(notes, 0), Is.EqualTo("ONE"));
            Assert.That(Text(notes, second), Is.EqualTo("C"), "the third note moved up");
            Assert.That(AutomapNotes.X(notes, second), Is.EqualTo(20));
            Assert.That(AutomapNotes.Size(notes), Is.EqualTo(sizeBefore - (AutomapNotes.HeadSize + 9)));
            Assert.That(notes.Skip(AutomapNotes.Size(notes)), Is.All.Zero, "everything behind the chain is zero");
        }

        [Test]
        public void NotesAreLabelledInChainOrderAAfterZComesAA()
        {
            var notes = new byte[AutomapNotes.BufferSize];
            for (int k = 0; k < 28; k++)
            {
                int note = AutomapNotes.Start(notes, k * 8, 0);
                AutomapNotes.Add(notes, note, (byte)'n');
            }
            Assert.That(AutomapNotes.LabelAt(notes, 0, 0, out char a1, out char a2), Is.True);
            Assert.That((a1, a2), Is.EqualTo(('A', ' ')));
            AutomapNotes.LabelAt(notes, 25, 0, out char z1, out char z2);
            Assert.That((z1, z2), Is.EqualTo(('Z', ' ')));
            AutomapNotes.LabelAt(notes, 27, 0, out char b1, out char b2);
            Assert.That((b1, b2), Is.EqualTo(('B', 'A')), "the 28th note");
            Assert.That(AutomapNotes.LabelAt(notes, 99, 0, out char n1, out char n2), Is.False);
            Assert.That((n1, n2), Is.EqualTo(('C', 'A')), "the label the next note would get");
        }

        // DF-E112: a chain read from a file may be up to 0x7FE bytes long; its ending record lies past the buffer.
        [Test]
        public void AChainEndingPastTheBufferEndsThereInsteadOfReadingBehindIt()
        {
            var notes = new byte[AutomapNotes.BufferSize];
            notes[4] = 0xF8;                     // one note of 0x7F8 text bytes: the chain is 0x7FE bytes long
            notes[5] = 0x07;
            Assert.That(AutomapNotes.Tail(notes), Is.EqualTo(0x7FE));
            Assert.That(AutomapNotes.HaveRoom(notes), Is.False);
            Assert.That(AutomapNotes.LabelAt(notes, 5, 5, out _, out _), Is.False);
            var negative = new byte[AutomapNotes.BufferSize];
            negative[4] = negative[5] = 0xFF;    // a record of length -1 from a damaged file
            Assert.That(AutomapNotes.Tail(negative), Is.Zero, "a negative length ends the chain");
        }
    }
}
