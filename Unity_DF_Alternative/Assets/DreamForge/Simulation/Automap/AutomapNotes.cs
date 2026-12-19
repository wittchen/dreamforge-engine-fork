// SPDX-License-Identifier: GPL-3.0-only
// The notes of the automap (revenloft-re src/game/level/amnotes.c, src/game/ui/automap.c, include/c2scrn.h): a chain of
// records in a buffer of 0x800 bytes, each record x, y (map pixels: 8 per map column, 5 per map row, the window's
// margin included), its length (three little-endian shorts) and that many text bytes, a carriage return (0x0D) between
// lines; a record of length 0 ends the chain. Each level keeps its own buffer (LevelState.Notes); the original saves it as the
// automap section of the level's work file (length, then the bytes), and so does a save here (LevelState.ToWork, FromWork).
using System;
using DreamForge.Core;

namespace DreamForge.Simulation
{
    public static class AutomapNotes
    {
        /// <summary>The bytes of a level's notes buffer (g_automap_notes).</summary>
        public const int BufferSize = 0x800;
        /// <summary>A note starts and a character is added only while the chain holds fewer bytes than this (AUTOMAP_NOTES_ROOM).</summary>
        public const int Room = 0x7EE;
        /// <summary>A record's head: x, y and the length.</summary>
        public const int HeadSize = 6;

        /// <summary>The note's x (map pixels down the window), y (map pixels across) and text length at offset <paramref name="note"/>.</summary>
        public static int X(byte[] notes, int note) => (short)(notes[note] | notes[note + 1] << 8);
        public static int Y(byte[] notes, int note) => (short)(notes[note + 2] | notes[note + 3] << 8);
        public static int Length(byte[] notes, int note) => (short)(notes[note + 4] | notes[note + 5] << 8);

        static void Put(byte[] notes, int at, int v) { notes[at] = (byte)v; notes[at + 1] = (byte)(v >> 8); }

        /// <summary>The offset of the chain's ending record (length 0).</summary>
        [PortedFrom("revenloft-re", "src/game/ui/automap.c", "automap_notes_tail")]
        [OriginalBug("DF-E112", "a chain read from a file may be up to 0x7FE bytes long (the reader takes any length below 0x7FF), so its ending record lies partly past the 0x800-byte buffer and the original reads the bytes behind it (the fork's find)",
                     "a record whose head would lie past the buffer, or whose length is negative, ends the chain", "src/game/ui/automap.c:529-534, src/game/level/load.c:452")]
        public static int Tail(byte[] notes)
        {
            int note = 0;
            while (note + HeadSize <= notes.Length && Length(notes, note) > 0) note += HeadSize + Length(notes, note);
            return note;
        }

        /// <summary>The chain's size in bytes without its ending record: what the level's file saves.</summary>
        [PortedFrom("revenloft-re", "src/game/ui/automap.c", "automap_notes_size")]
        [OriginalBug("DF-E112", "the size walks past the buffer as automap_notes_tail does (the fork's find)", "a record whose head would lie past the buffer, or whose length is negative, ends the chain", "src/game/ui/automap.c:540-546")]
        public static int Size(byte[] notes) => Tail(notes);

        /// <summary>
        /// Starts a new note at map pixel (<paramref name="x"/>, <paramref name="y"/>) in the chain's ending record, with an
        /// empty text; returns its offset, or -1 when the chain holds <see cref="Room"/> bytes or more (nothing changes then).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/level/amnotes.c", "automap_note_start")]
        public static int Start(byte[] notes, int x, int y)
        {
            int note = Tail(notes);
            if (note >= Room) return -1;
            Put(notes, note, x);
            Put(notes, note + 2, y);
            Put(notes, note + 4, 0);
            notes[note + HeadSize] = 0;
            return note;
        }

        /// <summary>Whether the chain has room for one more character (fewer than <see cref="Room"/> bytes used).</summary>
        [PortedFrom("revenloft-re", "src/game/level/amnotes.c", "automap_notes_have_room")]
        public static bool HaveRoom(byte[] notes) => Tail(notes) < Room;

        /// <summary>Adds <paramref name="c"/> to note <paramref name="note"/>'s text and ends the text with a zero, as the note input does (text[len++] = key; text[len] = 0).</summary>
        [PortedFrom("revenloft-re", "src/game/ui/automap.c", "automap_edit_note")]
        public static void Add(byte[] notes, int note, byte c)
        {
            int len = Length(notes, note);
            notes[note + HeadSize + len] = c;
            Put(notes, note + 4, len + 1);
            notes[note + HeadSize + len + 1] = 0;
        }

        /// <summary>Takes the last character of note <paramref name="note"/>'s text away, as Backspace in the note input does (note->len--; text[len] = 0); nothing for an empty text.</summary>
        [PortedFrom("revenloft-re", "src/game/ui/automap.c", "automap_edit_note")]
        public static void RemoveLast(byte[] notes, int note)
        {
            int len = Length(notes, note);
            if (len == 0) return;
            Put(notes, note + 4, len - 1);
            notes[note + HeadSize + len - 1] = 0;
        }

        /// <summary>Ends the input of note <paramref name="note"/>: a note left empty is taken out again (its record ends the chain).</summary>
        [PortedFrom("revenloft-re", "src/game/level/amnotes.c", "automap_note_end")]
        public static void End(byte[] notes, int note)
        {
            if (Length(notes, note) != 0) return;
            notes[note + HeadSize] = 0;
            Put(notes, note, 0);
            Put(notes, note + 2, 0);
        }

        /// <summary>Cuts note <paramref name="note"/> out of the chain: the records behind it move up and the freed bytes are cleared.</summary>
        [PortedFrom("revenloft-re", "src/game/level/amnotes.c", "automap_note_remove")]
        public static void Remove(byte[] notes, int note)
        {
            int record = Length(notes, note) + HeadSize;
            int used = Tail(notes);
            int tailBytes = used - (note + record);
            Array.Copy(notes, note + record, notes, note, tailBytes);
            Array.Clear(notes, note + tailBytes, record);
        }

        /// <summary>
        /// Looks for a note on map cell (<paramref name="x"/>, <paramref name="y"/>): the notes are labelled in chain order,
        /// the first letter running A to Z fastest, the second a space and then A, B, ... after each full round. Gives the
        /// label of the note found, or the one the next note would get; true when a note lies on the cell.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/ui/automap.c", "automap_note_label_at")]
        [OriginalBugKept("DF-E105", "kept, the fork's find: the note's cell is its x / 8 and y / 5, but x and y hold the window's margin (6 rows, 4 columns), so the label can stand one cell beside the note in the print and the file", "src/game/ui/automap.c:779-780")]
        [OriginalBug("DF-E112", "the labels walk the chain past the buffer as automap_notes_tail does (the fork's find)", "a record whose head would lie past the buffer, or whose length is negative, ends the chain", "src/game/ui/automap.c:771-792")]
        public static bool LabelAt(byte[] notes, int x, int y, out char first, out char second)
        {
            bool found = false;
            first = 'A';
            second = ' ';
            int note = 0;
            while (note + HeadSize <= notes.Length)
            {
                int len = Length(notes, note);
                if (len <= 0) break;
                if (X(notes, note) / 8 == x && Y(notes, note) / 5 == y) { found = true; break; }
                if (first == 'Z')
                {
                    first = 'A';
                    second = second == ' ' ? 'A' : (char)(second + 1);
                }
                else first++;
                note += HeadSize + len;
            }
            return found;
        }
    }
}
