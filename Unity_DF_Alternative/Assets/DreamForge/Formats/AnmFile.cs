// SPDX-License-Identifier: GPL-3.0-only
// CINEnn.ANM, the films: docs/formats/cutscenes.md, ".ANM". Read frame by frame from a stream (a film has up to 57 MB),
// decoded onto one 320 x 400 picture of palette indices that stays from frame to frame, as the original's player keeps
// its drawing page (revenloft-re src/engine/cine/player.c).
using System;
using System.Collections.Generic;
using System.IO;
using DreamForge.Core;

namespace DreamForge.Formats
{
    /// <summary>A film's command (the u16 type in front of each command's data).</summary>
    public enum AnmCommand
    {
        /// <summary>768 bytes, 256 x RGB with 6 bits per component: the palette shown from this frame on.</summary>
        Palette = 0,
        /// <summary>No data: the picture filled with colour 0, the palette black at once.</summary>
        Clear = 1,
        /// <summary>A whole picture in runs, 400 rows of 320 (cine_unpack_rle_frame).</summary>
        Screen = 2,
        /// <summary>Columns changed against the frame before (cine_apply_column_delta); a timed frame.</summary>
        Columns = 3,
        /// <summary>u16 frames, u32 offset from the file's start: frames elsewhere in the file (cine_step_sequence); in no film, read as a format error.</summary>
        Sequence = 4,
        /// <summary>u16 group, u16 song: the music changes.</summary>
        Music = 5,
        /// <summary>u16 sound: a sound of the screens' sounds, played after the frame is shown.</summary>
        Sound = 6,
        /// <summary>u16 text, u16 font: the caption (text 0: none).</summary>
        Caption = 7,
        /// <summary>4 x 0x5000 bytes: a picture of rows 51 to 306, plane by plane; a timed frame.</summary>
        Planes = 8,
        /// <summary>u16 voice: a RES10 entry, spoken at once.</summary>
        Voice = 9,
    }

    /// <summary>
    /// A command of a frame that the decoder does not draw (<see cref="AnmCommand.Music"/>, <see cref="AnmCommand.Sound"/>,
    /// <see cref="AnmCommand.Caption"/>, <see cref="AnmCommand.Voice"/>), with its words as the file has them: music
    /// group and song, the sound, caption text and font, the voice. What they mean is the player's (FilmPlayer).
    /// </summary>
    public readonly struct AnmEvent
    {
        public AnmEvent(AnmCommand command, int first, int second = 0)
        {
            Command = command;
            First = first;
            Second = second;
        }

        public AnmCommand Command { get; }
        /// <summary>The command's first word, signed as the original reads it: the music's group, the sound, the caption's text, the voice.</summary>
        public int First { get; }
        /// <summary>The command's second word: the music's song (signed, the original plays song + 1), the caption's font (unsigned); 0 for the others.</summary>
        public int Second { get; }

        public override string ToString() => $"{Command}({First}, {Second})";
    }

    /// <summary>
    /// A film: u16 frames, u16 ticks a frame waits; then per frame u16 commands, per command u16 type, u32 length and
    /// the data (docs/formats/cutscenes.md, ".ANM"). Open reads the header; <see cref="Start"/> plays it frame by frame.
    /// Owns the stream it was opened on.
    /// </summary>
    public sealed class AnmFile : IDisposable
    {
        /// <summary>The picture: 320 columns, 400 rows (320 of film, 80 of the caption band).</summary>
        public const int Width = 320, Height = 400;
        /// <summary>A palette command's bytes: 256 x RGB, 6 bits per component.</summary>
        public const int PaletteBytes = 768;
        /// <summary>The longest command: the player's buffer g_cine_buf, 320 x 400 bytes.</summary>
        public const int MaxCommand = Width * Height;

        /// <summary>The film's frames (header word 0).</summary>
        public int Frames { get; }
        /// <summary>The ticks a frame without a picture command (3 or 8) waits (header word 1).</summary>
        public int TicksPerFrame { get; }
        /// <summary>The name errors are reported with (the file's name).</summary>
        public string Name { get; }

        readonly Stream stream;
        bool started;

        AnmFile(Stream stream, string name, int frames, int ticksPerFrame)
        {
            this.stream = stream;
            Name = name;
            Frames = frames;
            TicksPerFrame = ticksPerFrame;
        }

        /// <summary>
        /// The film on <paramref name="stream"/> (read from where it stands), its header read; the file owns the stream.
        /// <see cref="InvalidDataException"/> when the header is cut short, the stream then closed.
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/cine/player.c", "cine_play_frames")]
        public static AnmFile Open(Stream stream, string name = "ANM")
        {
            if (stream == null) throw new ArgumentNullException(nameof(stream));
            var header = new byte[4];
            if (ReadAll(stream, header, 4) < 4)
            {
                stream.Dispose();
                throw new InvalidDataException($"{name}: the header is cut short");
            }
            return new AnmFile(stream, name, header[0] | header[1] << 8, header[2] | header[3] << 8);
        }

        /// <summary>
        /// The playback from frame 0: an empty picture (all colour 0), a black palette. A file plays once: a second call is
        /// an <see cref="InvalidOperationException"/> (open the film again to play it again).
        /// </summary>
        public AnmPlayback Start()
        {
            if (started) throw new InvalidOperationException($"{Name}: a film plays once; open it again to play it again");
            started = true;
            return new AnmPlayback(this, stream);
        }

        public void Dispose() => stream.Dispose();

        /// <summary>Reads up to <paramref name="count"/> bytes into <paramref name="buffer"/>; fewer only at the stream's end.</summary>
        internal static int ReadAll(Stream stream, byte[] buffer, int count)
        {
            int got = 0;
            while (got < count)
            {
                int n = stream.Read(buffer, got, count - got);
                if (n <= 0) break;
                got += n;
            }
            return got;
        }
    }

    /// <summary>
    /// A film being played: the picture and the palette as the frames read so far left them. <see cref="Next"/> reads
    /// and decodes one frame; the commands it does not draw come back as <see cref="AnmEvent"/>s in the file's order.
    /// </summary>
    public sealed class AnmPlayback
    {
        /// <summary>The picture, <see cref="AnmFile.Width"/> x <see cref="AnmFile.Height"/> palette indices, row by row; the same array all the film.</summary>
        public byte[] Pixels { get; }
        /// <summary>The palette, <see cref="AnmFile.PaletteBytes"/> bytes with 6 bits per component; the same array all the film.</summary>
        public byte[] Palette { get; }
        /// <summary>Counts every change of <see cref="Palette"/> (a palette command, a clear), so a reader takes it once per change.</summary>
        public int PaletteVersion { get; private set; }
        /// <summary>The frames read so far; after the last <see cref="Next"/>, the film's <see cref="AnmFile.Frames"/>.</summary>
        public int Frame { get; private set; }
        /// <summary>The frame read last had a picture command 3 or 8 (g_cine_timed): it waits the timed ticks, not the header's.</summary>
        public bool Timed { get; private set; }

        /// <summary>A raw picture's planes: 4 x 0x5000 bytes, from byte 0xFF0 of the page (row 51), 80 bytes a row and plane.</summary>
        const int PlaneBytes = 0x5000, PlanesStart = 0xFF0, RowBytes = AnmFile.Width / 4;
        /// <summary>The caption band's first row: rows 320 to 399.</summary>
        const int CaptionBand = 320;

        readonly AnmFile file;
        readonly Stream stream;
        readonly byte[] data = new byte[AnmFile.MaxCommand];     // the command's data, as the original's g_cine_buf: one buffer for the film
        readonly byte[] word = new byte[6];
        int length;                                              // the bytes of data the command brought

        internal AnmPlayback(AnmFile file, Stream stream)
        {
            this.file = file;
            this.stream = stream;
            Pixels = new byte[AnmFile.Width * AnmFile.Height];
            Palette = new byte[AnmFile.PaletteBytes];
        }

        /// <summary>
        /// Reads the next frame, draws its picture and palette commands and adds the others to <paramref name="events"/>
        /// (cleared first; null: they are dropped); false when the film has no frame left. Unknown command types are
        /// skipped as the original skips them; type 4, a command longer than <see cref="AnmFile.MaxCommand"/>, a command
        /// whose data end before what it draws or says, and a file that ends inside a frame are an
        /// <see cref="InvalidDataException"/>.
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/cine/player.c", "cine_play_frames")]
        [PortedFrom("revenloft-re", "src/engine/cine/player.c", "cine_run_command")]
        [NotOriginal(NotOriginalKind.Addition, "a broken file is a format error: the original reads a command longer than its buffer past it and a command shorter than what it draws " +
                                               "from the bytes the commands before left there (it never happens in the 13 films)")]
        public bool Next(List<AnmEvent> events)
        {
            events?.Clear();
            if (Frame >= file.Frames) return false;
            int frame = Frame;
            if (AnmFile.ReadAll(stream, word, 2) < 2) throw Broken(frame, "the file ends before the frame");
            int commands = word[0] | word[1] << 8;
            Timed = false;
            for (int c = 0; c < commands; c++)
            {
                if (AnmFile.ReadAll(stream, word, 6) < 6) throw Broken(frame, $"the file ends inside command {c}'s head");
                int type = word[0] | word[1] << 8;
                uint size = (uint)(word[2] | word[3] << 8 | word[4] << 16 | word[5] << 24);
                if (size > AnmFile.MaxCommand) throw Broken(frame, $"command {c} (type {type}) has {size} bytes, more than the {AnmFile.MaxCommand} of the player's buffer");
                length = (int)size;
                if (AnmFile.ReadAll(stream, data, length) < length) throw Broken(frame, $"the file ends inside command {c} (type {type})");
                Run(frame, type, events);
            }
            Frame = frame + 1;
            return true;
        }

        // cine_run_command: one command's data in `data`, `length` bytes of them.
        void Run(int frame, int type, List<AnmEvent> events)
        {
            switch ((AnmCommand)type)
            {
                case AnmCommand.Palette:
                    Need(frame, type, AnmFile.PaletteBytes);
                    Buffer.BlockCopy(data, 0, Palette, 0, AnmFile.PaletteBytes);
                    PaletteVersion++;
                    break;
                case AnmCommand.Clear:
                    Array.Clear(Pixels, 0, Pixels.Length);
                    Array.Clear(Palette, 0, Palette.Length);
                    PaletteVersion++;
                    break;
                case AnmCommand.Screen:
                    UnpackRows(frame, type);
                    break;
                case AnmCommand.Columns:
                    Timed = true;
                    ApplyColumns(frame, type);
                    break;
                case AnmCommand.Sequence:
                    throw SequenceIsBroken(frame);
                case AnmCommand.Planes:
                    Timed = true;
                    CopyPlanes(frame, type);
                    break;
                case AnmCommand.Music:
                    Need(frame, type, 4);
                    events?.Add(new AnmEvent(AnmCommand.Music, Signed(0), Signed(2)));
                    break;
                case AnmCommand.Sound:
                    Need(frame, type, 2);
                    events?.Add(new AnmEvent(AnmCommand.Sound, Signed(0)));
                    break;
                case AnmCommand.Caption:
                    Need(frame, type, 4);
                    if (Signed(0) == 0) Array.Clear(Pixels, CaptionBand * AnmFile.Width, (AnmFile.Height - CaptionBand) * AnmFile.Width);   // caption off: the band black at once
                    events?.Add(new AnmEvent(AnmCommand.Caption, Signed(0), Unsigned(2)));
                    break;
                case AnmCommand.Voice:
                    Need(frame, type, 2);
                    events?.Add(new AnmEvent(AnmCommand.Voice, Signed(0)));
                    break;
                // any other type: read and passed over (cine_run_command's switch has no default)
            }
        }

        // Type 4 (cine_step_sequence) is in no film and broken in the original (DF-E143).
        [OriginalBug("DF-E143", "found in the fork's reading, not in revenloft-re's list: command 4 (frames elsewhere in the file) never moves on to its next frame " +
                                "(g_cine_seq_next is set once) and its way back counts a whole 0x1F400-byte buffer; no film has one",
                     "command 4 is a format error (InvalidDataException) and not rebuilt", "src/engine/cine/player.c:157-180")]
        Exception SequenceIsBroken(int frame) => Broken(frame, "command 4 (a sequence elsewhere in the file) is in no film and broken in the original; not played");

        /// <summary>
        /// Command 2: 400 rows; per row control bytes c until 320 pixels stand: c below 0x80 is c + 1 literal bytes,
        /// c of 0x80 and above the next byte 0x101 - c times (0x80: 129). What a row's last run brings past 320 is
        /// dropped.
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/gfx/x86/misc.asm", "cine_unpack_rle_frame")]
        [OriginalBug("B120", "the row is unpacked into g_text_buf, which has 177 bytes: every row writes 320 and a run past 320 more, over the bytes behind it",
                     "each row is unpacked into the picture's row; what a run brings past 320 is dropped", "src/engine/gfx/x86/misc.asm:984-1018")]
        [OriginalBug("B024", "no bound on runs (as B120)", "a run ends at the row's end", "src/engine/gfx/x86/misc.asm:1003-1018")]
        void UnpackRows(int frame, int type)
        {
            int p = 0;
            for (int y = 0; y < AnmFile.Height; y++)
            {
                int row = y * AnmFile.Width, x = 0;
                while (x < AnmFile.Width)
                {
                    if (p >= length) throw Short(frame, type);
                    int c = data[p++];
                    if (c < 0x80)
                    {
                        int n = c + 1;
                        if (p + n > length) throw Short(frame, type);
                        Buffer.BlockCopy(data, p, Pixels, row + x, Math.Min(n, AnmFile.Width - x));
                        p += n;
                        x += n;
                    }
                    else
                    {
                        int n = 0x101 - c;
                        if (p >= length) throw Short(frame, type);
                        byte v = data[p++];
                        for (int end = row + Math.Min(x + n, AnmFile.Width), i = row + x; i < end; i++) Pixels[i] = v;
                        x += n;
                    }
                }
            }
        }

        /// <summary>
        /// Command 3: u16 groups; per group the column moves right by a u16 (from the group before's column, 0 at the
        /// start) and u16 runs follow; per run the row moves down by a u16 (from where the run before ended, 0 at the
        /// group's start), then a u16 length and that many colours going down the column.
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/gfx/x86/misc.asm", "cine_apply_column_delta")]
        [OriginalBug("B121", "a column of 320 or more lands in a later row (byte x / 4 of the row), and a run of length 0 loops 2^32 times",
                     "columns of 320 or more are dropped, a run of length 0 writes nothing", "src/engine/gfx/x86/misc.asm:882-939")]
        [OriginalBug("DF-E142", "found in the fork's reading, not in revenloft-re's list: a run going down past row 399 goes on writing past the picture " +
                                "(the page's unused rest, then the next page and beyond), as B121 does to the right",
                     "rows of 400 or more are dropped", "src/engine/gfx/x86/misc.asm:913-928")]
        void ApplyColumns(int frame, int type)
        {
            int p = 0;
            int groups = Word(ref p, frame, type);
            long x = 0;
            for (int g = 0; g < groups; g++)
            {
                x += Word(ref p, frame, type);
                int runs = Word(ref p, frame, type);
                long y = 0;
                for (int r = 0; r < runs; r++)
                {
                    y += Word(ref p, frame, type);
                    int n = Word(ref p, frame, type);
                    if (p + n > length) throw Short(frame, type);
                    for (int i = 0; i < n; i++, y++)
                        if (x < AnmFile.Width && y < AnmFile.Height) Pixels[y * AnmFile.Width + x] = data[p + i];
                    p += n;
                }
            }
        }

        /// <summary>
        /// Command 8: plane p of 0x5000 bytes after plane p - 1, its byte k the pixel x = ((0xFF0 + k) % 80) * 4 + p,
        /// y = (0xFF0 + k) / 80: rows 51 to 306, the rest of the picture as it stood.
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/gfx/x86/misc.asm", "cine_copy_planar_picture")]
        void CopyPlanes(int frame, int type)
        {
            Need(frame, type, 4 * PlaneBytes);
            for (int plane = 0, s = 0; plane < 4; plane++)
                for (int k = PlanesStart; k < PlanesStart + PlaneBytes; k++)
                    Pixels[k / RowBytes * AnmFile.Width + k % RowBytes * 4 + plane] = data[s++];
        }

        int Word(ref int p, int frame, int type)
        {
            if (p + 2 > length) throw Short(frame, type);
            int v = data[p] | data[p + 1] << 8;
            p += 2;
            return v;
        }

        int Signed(int at) => (short)(data[at] | data[at + 1] << 8);
        int Unsigned(int at) => data[at] | data[at + 1] << 8;

        void Need(int frame, int type, int bytes)
        {
            if (length < bytes) throw Short(frame, type);
        }

        Exception Short(int frame, int type) => Broken(frame, $"a command of type {type} ends before its data do ({length} bytes)");

        Exception Broken(int frame, string what) => new InvalidDataException($"{file.Name}: frame {frame}: {what}");
    }
}
