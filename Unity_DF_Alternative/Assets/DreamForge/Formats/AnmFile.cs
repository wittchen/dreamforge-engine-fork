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
        /// <summary>The command's first u16: the music's group, the sound, the caption's text, the voice.</summary>
        public int First { get; }
        /// <summary>The command's second u16: the music's song, the caption's font; 0 for the others.</summary>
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

        AnmFile(string name, int frames, int ticksPerFrame)
        {
            Name = name;
            Frames = frames;
            TicksPerFrame = ticksPerFrame;
        }

        /// <summary>
        /// The film on <paramref name="stream"/> (read from where it stands), its header read; the file owns the stream.
        /// <see cref="InvalidDataException"/> when the header is cut short.
        /// </summary>
        [NotOriginal(NotOriginalKind.Placeholder, "the reader of the films comes with the stage \"films and credits\", area 1")]
        public static AnmFile Open(Stream stream, string name = "ANM") => throw new NotImplementedException("stage \"films and credits\", area 1: the reader");

        /// <summary>A playback from frame 0: an empty picture (all colour 0), a black palette.</summary>
        public AnmPlayback Start() => throw new NotImplementedException("stage \"films and credits\", area 1: the reader");

        public void Dispose() => throw new NotImplementedException("stage \"films and credits\", area 1: the reader");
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
        public int PaletteVersion { get; }
        /// <summary>The frames read so far; after the last <see cref="Next"/>, the film's <see cref="AnmFile.Frames"/>.</summary>
        public int Frame { get; }
        /// <summary>The frame read last had a picture command 3 or 8 (g_cine_timed): it waits the timed ticks, not the header's.</summary>
        public bool Timed { get; }

        AnmPlayback() { }

        /// <summary>
        /// Reads the next frame, draws its picture and palette commands and adds the others to <paramref name="events"/>
        /// (cleared first); false when the film has no frame left. Unknown command types are skipped as the original skips
        /// them; type 4, a command longer than <see cref="AnmFile.MaxCommand"/> and a file that ends inside a command are
        /// an <see cref="InvalidDataException"/>.
        /// </summary>
        [NotOriginal(NotOriginalKind.Placeholder, "the decoder of the films comes with the stage \"films and credits\", area 1")]
        public bool Next(List<AnmEvent> events) => throw new NotImplementedException("stage \"films and credits\", area 1: the decoder");
    }
}
