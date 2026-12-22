// SPDX-License-Identifier: GPL-3.0-only
// A film played from its file (CINEnn.ANM, Formats/AnmFile.cs) on the whole-screen layer: the original's cine_play_frames
// with the opening and closing of cine_begin and cine_end that are the film's own (revenloft-re src/engine/cine/player.c).
// The music's frame around a film, the choice of the film and its story effect stay with the caller (StrahdStory.PlayScene).
using System;
using System.Collections.Generic;
using System.IO;
using DreamForge.Core;
using DreamForge.Formats;

namespace DreamForge.Simulation
{
    /// <summary>How a film went, for its caller.</summary>
    public enum FilmResult
    {
        /// <summary>No film ran (no film source, no file, a file that is no film): the caller shows its placard instead.</summary>
        None = 0,
        /// <summary>The film ran to its last frame, or to where its file is damaged.</summary>
        Played = 1,
        /// <summary>Esc ended the film (cine_play's 1).</summary>
        Aborted = 2,
    }

    public static class FilmPlayer
    {
        /// <summary>The ticks a frame with a picture command 3 or 8 stands (g_cine_timed_delay): 6, in the prologue 2.</summary>
        public const int TimedTicks = 6, PrologueTimedTicks = 2;
        /// <summary>The prologue (CINE_SCENE_PROLOGUE) and the ending without the living (CINE_SCENE_ENDING_DEAD).</summary>
        public const int PrologueFilm = 12, EndingDeadFilm = 11;
        /// <summary>The music group the ending without the living plays instead of <see cref="EndingMusic"/>.</summary>
        public const int EndingMusic = 0x15, EndingDeadMusic = 0x30;
        /// <summary>The film's music plays at this tempo and volume (snd_music_set_tempo(100), snd_music_set_volume(100)).</summary>
        public const int MusicTempo = 100, MusicVolume = 100;
        /// <summary>The sounds a film asks for that are not played (3, 0xf, 0x88).</summary>
        public static readonly int[] SkippedSounds = { 3, 0xf, 0x88 };
        /// <summary>A caption is string <see cref="CaptionString"/> + its index (CINE_CAPTION_STRING).</summary>
        public const int CaptionString = 0x324;
        /// <summary>The caption band: its first row and its rows over the whole width; a caption's lines from its first row, each the step lower.</summary>
        public const int CaptionRow = 0x140, CaptionRows = 0x50, CaptionLineStep = 0x10;
        /// <summary>The key that ends a film (KEY_ESCAPE).</summary>
        public const int KeyEscape = 0x1b;

        /// <summary>
        /// Plays film <paramref name="film"/> (the file's number, the caller's choice already made) from
        /// <see cref="GameState.FilmSource"/> and says in <paramref name="result"/> whether it ran and whether Esc ended it.
        /// No source, no file (the source gives null or the file is not found) or a file that is no film (not to be read up to
        /// its first frame): <see cref="FilmResult.None"/> at once, nothing drawn or changed. A film damaged further on ends
        /// with the frame before, as after its last. The pointer is hidden,
        /// the whole screen opened; each frame runs its commands (a voice at once; the music's change after the old song's
        /// fade is waited for; a sound queued), then the caption band, then the picture is shown with the queued sound and a
        /// new palette, then the frame stands its ticks, then a peeked Esc ends the film. With <paramref name="end"/> the
        /// film's part of cine_end follows (<see cref="End"/>), after Esc too; without it, and only when a film ran (Played or
        /// Aborted), the caller calls <see cref="End"/> itself, as after the endings, where the credits come first
        /// (cine_story_closed): till then the film's last picture, its palette (<see cref="GameState.FilmPalette"/>, by which
        /// the presentation knows a film) and the hidden pointer stand, so the credits set the palette to null themselves.
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/cine/player.c", "cine_play_frames")]
        [PortedFrom("revenloft-re", "src/engine/cine/player.c", "cine_run_command")]
        [PortedFrom("revenloft-re", "src/engine/cine/player.c", "cine_open_file")]
        [PortedFrom("revenloft-re", "src/engine/cine/player.c", "cine_begin")]
        [OriginalBug("DF-E146", "found in the fork's reading, not in revenloft-re's list: films 10 and 11 give 0 ticks a frame in their header, so their frames without a picture command " +
                                "(the fades, the captions and sounds alone) stood no time at all, as fast as the machine read them",
                     "a frame stands at least 1 tick, as in the other films (Thomas, 21.12.2026: \"1 Takt\")", "src/engine/cine/player.c:286")]
        [OriginalBug("DF-E147", "found in the fork's reading, not in revenloft-re's list: a missing film file loads the standard palette and ends the program (\"...Cannot Find\")",
                     "no film runs and the caller shows its placard instead (Thomas, 21.12.2026: \"Tafel wie heute\")", "src/engine/cine/player.c:309-313")]
        [OriginalBugKept("DF-E148", "kept, the fork's find (Thomas, 21.12.2026: \"Wie im Original\"): Esc is only peeked, once a frame after its wait, and stays the current key while it is held, " +
                                    "so after an ending it ends the credits at once; a second key before the check hides it", "src/engine/cine/player.c:288")]
        [OriginalBugKept("DF-E149", "kept, the fork's find: a music command waits for the old song's fade out to end (up to 2.5 s) before its frame is shown, and Esc is not looked at meanwhile",
                         "src/engine/cine/player.c:213-214")]
        [NotOriginal(NotOriginalKind.Addition, "the reader decodes a frame's commands at once, so command 1's black palette shows with the frame, not at the command: " +
                                               "it differs only where a music command waits in the same frame after it (not counted in the films; each has one command 1)")]
        [NotOriginal(NotOriginalKind.Addition, "a file that is no film counts as a missing one, and a film damaged on its way ends with the frame before the damage: the original checks nothing it reads")]
        public static IEnumerable<Request> Play(GameState g, int film, Out<FilmResult> result, bool end = true)
        {
            result.Value = FilmResult.None;
            var file = Open(g, film);
            if (file == null) yield break;
            try
            {
                var playback = file.Start();
                int timed = film == PrologueFilm ? PrologueTimedTicks : TimedTicks;
                int untimed = Math.Max(1, file.TicksPerFrame);                                    // DF-E146
                var events = new List<AnmEvent>();
                // one picture for the film, its pixels written anew each frame (the page's fill drops the call that drew the last)
                var frame = ScreenLayers.BlockPicture(new short[AnmFile.Width * AnmFile.Height], AnmFile.Width, AnmFile.Height);
                var palette = new byte[AnmFile.PaletteBytes];
                int paletteVersion = playback.PaletteVersion;
                if (!Next(playback, events)) yield break;                                         // no film: nothing changed yet
                bool captionOn = false;
                string caption = "";
                int captionFont = 0;
                g.FilmHidesPointer = true;                                                        // mouse_hide
                var page = g.Screen.OpenFull();
                g.FilmPalette = palette;                                                          // black, as the reader starts
                g.FilmPaletteVersion++;
                result.Value = FilmResult.Played;
                do
                {
                    Ticks.FrameMark(g);
                    foreach (var e in events)
                    {
                        switch (e.Command)
                        {
                            case AnmCommand.Music:
                                int group = e.First == EndingMusic && film == EndingDeadFilm ? EndingDeadMusic : e.First;
                                MusicPlayer.FadeOut(g, g.Music.FadeTime);
                                yield return Request.Call(MusicPlayer.WaitFade(g));
                                MusicPlayer.SetTempo(g, MusicTempo);
                                MusicPlayer.SetVolume(g, MusicVolume);
                                MusicPlayer.PlayFade(g, group, e.Second + 1, g.Music.FadeTime);
                                break;
                            case AnmCommand.Sound:
                                if (Array.IndexOf(SkippedSounds, e.First) < 0)
                                    SoundQueue.Queue(g, e.First + g.UiSoundBase, SoundQueue.FullVolume, 0, 1);
                                break;
                            case AnmCommand.Voice:
                                SoundQueue.PlayVoice(g, e.First);
                                break;
                            case AnmCommand.Caption:
                                captionFont = e.Second;
                                captionOn = e.First != 0;                                         // text 0: the band was cleared by the reader
                                if (captionOn) caption = g.Art?.Text(CaptionString + e.First) ?? "";
                                break;
                        }
                    }
                    Show(g, page, playback.Pixels, frame, captionOn ? caption : null, captionFont);   // pf_video_copy_page
                    SoundQueue.Flush(g);                                                          // snd_sfx_flush_queue
                    if (playback.PaletteVersion != paletteVersion)                                // gfx_set_palette
                    {
                        paletteVersion = playback.PaletteVersion;
                        Array.Copy(playback.Palette, palette, palette.Length);
                        g.FilmPalette = palette;
                        g.FilmPaletteVersion++;
                    }
                    yield return Request.Frame(playback.Timed ? timed : untimed);                 // clock_wait_ticks
                    if (Keyboard.NextEvent(g, false) == KeyEscape)                                // DF-E148: peeked, left
                    {
                        result.Value = FilmResult.Aborted;
                        break;
                    }
                }
                while (Next(playback, events));                                                   // no mark after the last frame
            }
            finally
            {
                file.Dispose();                                                                   // cine_end: the file closed
            }
            if (end) End(g);
        }

        /// <summary>
        /// The film's part of cine_end once its file is closed: the sound or voice that plays stopped, the whole screen
        /// cleared (it stays open, black), the film's palette gone, the pointer shown again. The music's fade, the story
        /// effect, the play screen's redraw and closing the whole screen are the caller's.
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/cine/player.c", "cine_end")]
        [NotOriginal(NotOriginalKind.Addition, "the film's palette is let go instead of set black: the cleared screen shows black in any palette, and the screens after the film " +
                                               "show in their own palettes, which the original loads next (COLORS, the title's)")]
        public static void End(GameState g)
        {
            SoundQueue.Stop(g);                                                                   // snd_sfx_stop
            g.Screen.Full.Fill(IndexedCanvas.Clear);                                              // both pages cleared
            g.Screen.Version++;
            g.FilmPalette = null;                                                                 // the palette black: the screen is clear
            g.FilmPaletteVersion++;
            g.FilmHidesPointer = false;                                                           // mouse_show
        }

        // The film's next frame; false after the last one and where the file is damaged, which ends the film.
        static bool Next(AnmPlayback playback, List<AnmEvent> events)
        {
            try { return playback.Next(events); }
            catch (IOException) { return false; }
            catch (InvalidDataException) { return false; }
        }

        // Film n's file from the game's source; null when there is no source, no file or none that can be read.
        static AnmFile Open(GameState g, int film)
        {
            try
            {
                var stream = g.FilmSource?.Invoke(film);
                return stream == null ? null : AnmFile.Open(stream, $"CINE{film:00}.ANM");
            }
            catch (IOException) { return null; }                                                  // not found, too
            catch (InvalidDataException) { return null; }
        }

        // The frame on the whole screen: the picture as one drawing (the page filled first, so its calls do not grow), then,
        // with a caption, the band filled with colour 0 and the caption's lines centred from its first row, in the glyphs' own
        // colours read in the film's palette (no text colour is set, g_text_colour 0).
        [PortedFrom("revenloft-re", "src/engine/cine/player.c", "cine_play_frames")]
        static void Show(GameState g, IndexedCanvas page, byte[] pixels, Picture frame, string caption, int font)
        {
            Array.Copy(pixels, 0, frame.Pixels, frame.Start, pixels.Length);
            page.Fill(IndexedCanvas.Clear);
            page.Draw(frame, 0, 0);
            if (caption != null)
            {
                page.Rect(0, CaptionRow, AnmFile.Width, CaptionRows, 0);                          // pf_video_fill_rect(0x140, 0, 0x50, 0x140, 0)
                TextWrap.Draw(page, g.Art?.Font(font), true, CaptionRow, 0, CaptionLineStep, TextWrap.ScreenWidth, caption);
            }
            g.Screen.Version++;
        }
    }
}
