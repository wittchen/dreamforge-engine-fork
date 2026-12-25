// SPDX-License-Identifier: GPL-3.0-only
// Menzoberranzan: its films (docs/formats/cutscenes.md, "Menzoberranzan's films"). The files (.DFA, Formats/DfaFile.cs) hold
// pictures and colours only; the music, the sounds, the voices and the captions stand in the program, by frame number.
// Which film plays where, and what it does to the game, is MenzoStory's.
using System;
using System.Collections.Generic;
using System.IO;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public static class MenzoFilms
    {
        /// <summary>The films by their numbers: the game's intro, the endings, the defeat and those of the story.</summary>
        public const int Logos = 0, Opening = 1, OpeningSecond = 0x10, OpeningThird = 0x11, Ending = 0xb, EndingSecond = 0x12, Defeat = 0xe;

        /// <summary>The height of the screen; a film of half of it shows each row twice.</summary>
        const int Rows = ScreenLayers.Height;

        /// <summary>The clock ticks in a second (the PC timer's).</summary>
        const double TicksPerSecond = 1193182.0 / 65536.0;

        /// <summary>A sound (RES6) or a voice (its own number, see <see cref="VoiceEntry"/>) that starts at a frame.</summary>
        readonly struct Cue
        {
            public readonly int Number, Frame;
            public Cue(int number, int frame) { Number = number; Frame = frame; }
        }

        /// <summary>A sound that comes back every so many frames between two of them.</summary>
        readonly struct Loop
        {
            public readonly int Number, Every, First, Last;
            public Loop(int number, int every, int first, int last) { Number = number; Every = every; First = first; Last = last; }
        }

        sealed class Film
        {
            public string File;
            /// <summary>The pictures a second; the rate in the file does not count.</summary>
            public int Rate = 6;
            /// <summary>The music at the first frame, and whether it fades in.</summary>
            public int Music, Song;
            public bool Fades = true;
            public Cue[] Sounds = Array.Empty<Cue>(), Voices = Array.Empty<Cue>();
            public Loop? Repeats;
        }

        /// <summary>The sound of the ship's film, which plays on through its part of the pictures.</summary>
        const int Waves = 0x92;

        /// <summary>The sound the item's film plays twice, counted from the combat's sounds.</summary>
        const int Strike = 0x62;

        [PortedFrom("menzo-code2", "0x0006883c, 0x00025c84, 0x00025ebc, 0x00027320")]
        static Film[] Table(int combatSounds)
        {
            var films = new Film[EndingSecond + 1];
            films[Logos] = new Film { File = "LOGOS", Rate = 10, Music = 0x33, Fades = false };
            films[Opening] = new Film
            {
                File = "OPEN-A", Music = 0x23, Fades = false,
                Sounds = new[] { new Cue(0x17b, 0x0e), new Cue(0x17e, 0x54), new Cue(0x17c, 0x70), new Cue(0x17b, 0xbf), new Cue(0x17b, 0x111), new Cue(0x130, 0x147), new Cue(0x17d, 0x16b) },
            };
            // 2, 7, 12, 15, 19 and 20 have a name in the program, but the game has no file for them: 2, 12 and 20 are scenes in the
            // view (MenzoScenes), nothing starts the others
            films[3] = new Film { File = "CINEM3", Music = 0x2b, Sounds = new[] { new Cue(combatSounds + Strike, 7), new Cue(combatSounds + Strike, 0x107) } };
            films[4] = new Film { File = "CINEM4", Music = 0x26, Sounds = new[] { new Cue(0x9c, 8) }, Voices = new[] { new Cue(3, 0x5f) } };
            films[5] = new Film { File = "CINEM5", Music = 0x2a, Voices = new[] { new Cue(4, 0x104) }, Repeats = new Loop(Waves, 6, 0x3d, 0xd2) };
            films[6] = new Film { File = "CINEM6", Rate = 9, Music = 0x29, Sounds = new[] { new Cue(0x163, 0xff) }, Repeats = new Loop(Waves, 10, 0, 0xf2) };
            films[8] = new Film { File = "CINEM8", Music = 0x24, Sounds = new[] { new Cue(0x16c, 4), new Cue(0xd1, 0x6f) }, Voices = new[] { new Cue(5, 0x9e), new Cue(6, 0xfc) } };
            films[9] = new Film { File = "CINEM9", Music = 0x27, Voices = new[] { new Cue(7, 300) } };
            films[10] = new Film { File = "CINEM10", Music = 0x2c, Sounds = new[] { new Cue(0xdd, 0x1a) }, Voices = new[] { new Cue(8, 0x3e) } };
            films[Ending] = new Film { File = "END-A", Music = 0x25, Song = 1, Voices = new[] { new Cue(FirstLine, 0x0b), new Cue(9, 0x8a), new Cue(10, 0xa7) } };
            films[0xd] = new Film { File = "CINEM13", Music = 0x27, Voices = new[] { new Cue(7, 300) } };
            films[Defeat] = new Film { File = "DEATH", Music = 0x2f, Song = 1, Fades = false, Voices = new[] { new Cue(Laugh, 0x2c) } };
            films[OpeningSecond] = new Film { File = "OPEN-B", Music = 0x23, Song = 1, Voices = new[] { new Cue(0, 10), new Cue(1, 0x4d) } };
            films[OpeningThird] = new Film
            {
                File = "OPEN-C", Music = 0x23, Song = 2, Fades = false,
                Sounds = new[] { new Cue(0x179, 0x14), new Cue(0x17a, 0x2c), new Cue(0x98, 0xdf) }, Voices = new[] { new Cue(2, 0), new Cue(Cry, 0x109) },
            };
            films[EndingSecond] = new Film
            {
                File = "END-B", Music = MusicState.None,    // the music of the film before plays on until EndMusicOut
                Sounds = new[] { new Cue(0x172, 0x15) }, Voices = new[] { new Cue(SecondLine, 0x6e), new Cue(0xb, 0xc6), new Cue(Laugh, 300) },
            };
            return films;
        }

        /// <summary>In the second ending the music fades out at one frame and another song in at a later one.</summary>
        const int EndMusicOut = 0xba, EndMusicIn = 0xc6, EndMusic = 0x25;

        /// <summary>Two voices whose captions stand apart from the others', and two that say nothing: they have no caption.</summary>
        const int FirstLine = 0x2a, SecondLine = 0x2b, Laugh = -0x19, Cry = -0x17;

        /// <summary>The RES10 entry of voice 0, the captions' first string (INIT's), and the strings of the two apart.</summary>
        const int VoiceBase = 0xf6, FirstLineText = 0x1c4, SecondLineText = 0x1c5;

        /// <summary>Where a caption stands: its first row, the rows of a line, the columns it is centred in; its font and how long it stands.</summary>
        const int CaptionRow = 0x140, CaptionStep = 0xc, CaptionWidth = 0x140, CaptionFont = 9, CaptionTicks = 0x21c;

        /// <summary>The path of each film's file below a folder of the game, by the film's number.</summary>
        public static readonly string[] Files = Array.ConvertAll(Table(0), f => f == null ? null : "CINE/" + f.File + ".DFA");

        /// <summary>The RES10 entry of voice <paramref name="number"/>.</summary>
        [PortedFrom("menzo-code2", "0x00027154")]
        static int VoiceEntry(int number) => number == FirstLine || number == SecondLine ? number : number + VoiceBase;

        [PortedFrom("menzo-code2", "0x00027154")]
        static string Caption(GameState g, int number) =>
            number == Laugh || number == Cry ? "" : g.Art?.Text(number == FirstLine ? FirstLineText : number == SecondLine ? SecondLineText : g.Art.FilmTextBase + number) ?? "";

        /// <summary>The ticks from the first picture to picture <paramref name="frame"/> of a film with <paramref name="rate"/> pictures a second.</summary>
        [PortedFrom("menzo-code2", "0x0003d764, 0x0003de10")]
        [NotOriginal(NotOriginalKind.Addition, "the original waits on a clock of hundredths of a second; here the simulation's clock counts, the tick after the moment")]
        public static int Due(int frame, int rate) => (int)Math.Ceiling(frame * (long)(1000 / rate) * TicksPerSecond / 1000);

        /// <summary>
        /// Plays film <paramref name="number"/>'s file: picture n stands from <see cref="Due"/>(n) on, counted from the first,
        /// so a late one does not push the rest. With each picture first the music, the sounds and the voice that belong to it,
        /// then a look at the keys: Esc ends the film (the original still showed that picture for the moment until the screen changed). The last picture gives way at once. A voice
        /// that cannot be heard (no effects, no entry) shows its caption on the pictures instead, until the next one or for
        /// 540 ticks; in German every voice shows it (<see cref="ScreenArt.PlaysGerman"/>). <paramref name="result"/> says whether the film ran; without its file nothing happens.
        /// </summary>
        [PortedFrom("menzo-code2", "0x00025c30, 0x00025c84, 0x00025ebc, 0x0003d5ec, 0x0003d764, 0x0003d8fc")]
        [OriginalBug("DF-E320", "a film's new colours were set as soon as they were read, while the picture before was still shown, which flashed in the wrong colours until its time was up",
                     "the new colours come with their picture (Thomas, 22 December 2026)", "0x0003d764")]
        [NotOriginal(NotOriginalKind.Addition, "the last picture stands one tick, so it is seen at all; every picture stands at least that long")]
        [NotOriginal(NotOriginalKind.Addition, "Thomas, 25.12.2026: in German the captions always show; the original has them only for a voice that is not heard")]
        public static IEnumerable<Request> Play(GameState g, int number, Out<FilmResult> result)
        {
            result.Value = FilmResult.None;
            var films = Table(g.CombatSoundBase);
            var film = number >= 0 && number < films.Length ? films[number] : null;
            var file = film == null ? null : Open(g, number, film.File);
            if (file == null) yield break;
            using (file)
            {
                result.Value = FilmResult.Played;
                SoundQueue.Stop(g);
                var picture = ScreenLayers.BlockPicture(new short[file.Width * Rows], file.Width, Rows);
                var palette = new byte[DfaFile.PaletteBytes];
                int paletteVersion = -1;
                string caption = null;
                uint captionStart = 0;
                g.FilmHidesPointer = true;
                var page = g.Screen.OpenFull();
                uint start = g.Clock.Ticks;
                for (int n = 0; Next(file); n++)
                {
                    if (n > 0)
                    {
                        int early = Due(n, film.Rate) - (int)unchecked(g.Clock.Ticks - start);
                        Ticks.FrameMark(g);
                        yield return Request.Frame(Math.Max(1, early));
                    }
                    Music(g, number, film, n);
                    if (film.Repeats is Loop r && n >= r.First && n <= r.Last && n % r.Every == 0) SoundQueue.Play(g, r.Number);
                    if (film.Repeats is Loop over && n == over.Last + 1 && number == 5) SoundQueue.Stop(g);
                    foreach (var s in film.Sounds)
                        if (s.Frame == n) SoundQueue.Play(g, s.Number);
                    foreach (var v in film.Voices)
                    {
                        if (v.Frame != n) continue;
                        bool heard = Heard(g, VoiceEntry(v.Number));
                        if (heard) SoundQueue.PlayVoice(g, VoiceEntry(v.Number));
                        if (heard && g.Art?.PlaysGerman != true) continue;
                        caption = Caption(g, v.Number);
                        captionStart = g.Clock.Ticks;
                    }
                    if (caption != null && unchecked(g.Clock.Ticks - captionStart) > CaptionTicks) caption = null;
                    if (Keyboard.NextEvent(g, false) == FilmPlayer.KeyEscape)
                    {
                        result.Value = FilmResult.Aborted;
                        break;
                    }
                    Show(g, page, file, picture, caption);
                    if (file.PaletteVersion == paletteVersion) continue;
                    paletteVersion = file.PaletteVersion;       // DF-E320
                    Array.Copy(file.Palette, palette, palette.Length);
                    g.FilmPalette = palette;
                    g.FilmPaletteVersion++;
                }
                if (result.Value == FilmResult.Played)
                {
                    Ticks.FrameMark(g);
                    yield return Request.Frame(1);
                }
            }
            FilmPlayer.End(g);
        }

        [PortedFrom("menzo-code2", "0x00025ebc")]
        [OriginalBug("DF-E580", "the music of the ending's second film was to fade in, but the volume set right after it ended the fade at once",
                     "it fades in (Thomas, 23 December 2026)", "0x00025ebc")]
        static void Music(GameState g, int number, Film film, int frame)
        {
            if (number == EndingSecond)
            {
                if (frame == EndMusicOut) MusicPlayer.FadeOut(g, g.Music.FadeTime);
                else if (frame == EndMusicIn) MusicPlayer.PlayFade(g, EndMusic, 0, g.Music.FadeTime);
            }
            else if (frame == 0)
            {
                if (film.Fades) MusicPlayer.PlayFade(g, film.Music, film.Song, g.Music.FadeTime);
                else MusicPlayer.Play(g, film.Music, film.Song);
            }
        }

        // A voice plays: the effects are on, and the game's data have it (without a measure of the data, it is taken to be there).
        [PortedFrom("menzo-code2", "0x000452f8")]
        internal static bool Heard(GameState g, int entry) => g.Sound.Enabled && (g.Sound.SampleTicks == null || g.Sound.SampleTicks(SoundQueue.VoicesFile, entry) > 0);

        /// <summary>The film's next picture; a file that is damaged there ends the film.</summary>
        static bool Next(DfaFile file)
        {
            try { return file.Next(); }
            catch (IOException) { return false; }
            catch (InvalidDataException) { return false; }
        }

        // The film's file; null when there is none or it is no film, and the placard with its number stands in.
        static DfaFile Open(GameState g, int number, string name)
        {
            Stream stream;
            try { stream = g.FilmSource?.Invoke(number); }
            catch (IOException) { return null; }                                                  // not there, or held by another program
            if (stream == null) return null;
            try { return DfaFile.Open(stream, name + ".DFA"); }
            catch (IOException) { return null; }
            catch (InvalidDataException) { return null; }
        }

        [PortedFrom("menzo-code2", "0x00025c30, 0x0003d5ec")]
        static void Show(GameState g, IndexedCanvas page, DfaFile file, Picture picture, string caption)
        {
            int times = Math.Max(1, Rows / file.Height);        // the film of 200 rows ran in a screen mode of as many
            for (int row = 0; row < Rows && row / times < file.Height; row++)
                for (int col = 0, from = row / times * file.Width; col < file.Width; col++)
                    picture.Pixels[picture.Start + row * file.Width + col] = file.Pixels[from + col];
            page.Fill(IndexedCanvas.Clear);
            page.Draw(picture, 0, 0);
            if (!string.IsNullOrEmpty(caption)) TextWrap.Draw(page, g.Art?.Font(CaptionFont), true, CaptionRow, 0, CaptionStep, CaptionWidth, caption);
            g.Screen.Version++;
        }
    }
}
