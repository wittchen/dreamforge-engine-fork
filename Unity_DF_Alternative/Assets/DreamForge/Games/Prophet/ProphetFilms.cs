// SPDX-License-Identifier: GPL-3.0-only
// Stone Prophet: its films (docs/formats/cutscenes.md, "Stone Prophet's films"). A film is a file of pictures (.DFA,
// Formats/DfaFile.cs) with a track of the same name beside it (.ACT, Formats/ActTrack.cs) that starts the music, the sounds
// and the lines. Which film plays where, and what it does to the game, is ProphetFilmsRun's.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public static class ProphetFilms
    {
        /// <summary>The films by the program's numbers. Several have more than one file, see <see cref="FileOf"/>.</summary>
        public const int Logos = 0, Opening = 1, Second = 2, Third = 3, Fourth = 4, Fifth = 5, Seventh = 7, Ninth = 9, Tenth = 0xa, Film0B = 0xb, Film0C = 0xc, Film0D = 0xd,
                         Defeat = 0xe, Card = 0xf, Film10 = 0x10, Film11 = 0x11, Film12 = 0x12;
        /// <summary>From this number on it is a scene in the view and has no file (<see cref="ProphetFilmsScenes"/>).</summary>
        public const int FirstScene = 0x14;

        /// <summary>The files, by the number the program gives the film and the letters it writes into its name. Films 0x0c, 0x0d and 0x11 are by the members who live; none for a party without any.</summary>
        [PortedFrom("prophet-code2", "0x00084b84")]
        static readonly (int Film, string[] Names)[] Table =
        {
            (Logos, new[] { "LOGOS" }), (Opening, new[] { "OPEN" }), (Second, new[] { "AWAKE" }), (Third, new[] { "SHIP1", "SHIP2" }), (Fourth, new[] { "RAYS" }),
            (Fifth, new[] { "SLAB-D", "SLAB-N" }), (6, new[] { "HISTORY" }), (Seventh, new[] { "FALCON-D" }), (8, new[] { "CGEN" }), (Ninth, new[] { "TEARS" }),
            (Tenth, new[] { "WATER-D", "WATER-N" }), (Film0B, new[] { "BATTLE-1", "BATTLE-2", "BATTLE-3", "BATTLE-4" }),
            (Film0C, new[] { null, "FAIL-1", "FAIL-2", "FAIL-3", "FAIL-4" }), (Film0D, new[] { null, "WIN-1", "WIN-2", "WIN-3", "WIN-4" }),
            (Defeat, new[] { "DEATH" }), (Card, new[] { "CARD-M1" }), (Film10, new[] { "URCHSPK" }),
            (Film11, new[] { null, "WIN-1B", "WIN-2B", "WIN-3B", "WIN-4B" }), (Film12, new[] { "WINCAP1", "WINCAP2", "WINCAP3" }),
        };

        static readonly (int Film, int Version, string Name)[] All = Table.SelectMany(f => f.Names.Select((name, i) => (f.Film, i, name))).Where(f => f.name != null).ToArray();

        /// <summary>The path of each film's file and of its track below a folder of the game; the places are the numbers of the start option -film.</summary>
        public static readonly string[] Files = Array.ConvertAll(All, f => "CINE/" + f.Name + ".DFA"), Tracks = Array.ConvertAll(All, f => "CINE/" + f.Name + ".ACT");

        /// <summary>The place in <see cref="Files"/> of film <paramref name="number"/> in its version (from 0); -1 when there is none.</summary>
        public static int FileOf(int number, int version = 0) => Array.FindIndex(All, f => f.Film == number && f.Version == version);

        /// <summary>The program's number of the film at place <paramref name="file"/>.</summary>
        public static int NumberOf(int file) => file >= 0 && file < All.Length ? All[file].Film : -1;

        /// <summary>The pictures a second; the rate in the file does not count.</summary>
        const int Rate = 6;

        /// <summary>The music group of film 0 (INIT's); the defeat has that of film 0x0c. The volume and the tempo a film's music starts at.</summary>
        const int MusicBase = 50, FilmTempo = 100;
        /// <summary>The volume of the films' music.</summary>
        internal const int FilmVolume = 70;

        /// <summary>The RES10 entry of line 0 (INIT's). A line's caption is the string of its number, counted from <see cref="ScreenArt.FilmTextBase"/>.</summary>
        const int VoiceBase = 0;

        /// <summary>
        /// The captions of film 3. Its track has lines nobody speaks between those that are heard: they part a long line's
        /// caption, and stand only when the lines cannot be heard.
        /// </summary>
        [PortedFrom("prophet-code2", "0x00084bd0, 0x0002a2d0")]
        static readonly Dictionary<int, int> ThirdCaptions = new Dictionary<int, int>
        {
            [0xb] = 0xb, [0x5d] = 0xc, [0x5e] = 0xd, [0x5f] = 0xe, [0xc] = 0xb, [0xd] = 0xf, [0x60] = 0x10, [0x61] = 0xc, [0xe] = 0xd, [0x62] = 0xe,
        };
        const int ThirdSpokenFrom = 0xb, ThirdSpokenTo = 0xe;

        /// <summary>Where a caption stands: its first row, the rows of a line, the columns it is centred in; its font, and the colour of the letters.</summary>
        const int CaptionRow = 0x140, CaptionStep = 0xc, CaptionWidth = 0x140, CaptionFont = 0;
        const byte LetterColour = 0xf, CaptionColour = 0xff;

        /// <summary>The pictures a film without an end stands at least; then it ends with its line.</summary>
        const int SpeechFrames = 0xf0 / 3;

        [PortedFrom("prophet-code2", "0x0002a260")]
        static readonly byte[] CaptionLetters = MakeLetters();

        static byte[] MakeLetters()
        {
            var map = new byte[256];
            for (int k = 0; k < map.Length; k++) map[k] = (byte)k;
            map[LetterColour] = CaptionColour;
            return map;
        }

        static bool Speaks(int number) => number == Film10 || number == Film12;

        /// <summary>
        /// Plays the file at place <paramref name="file"/> of <see cref="Files"/>: six pictures a second. The events of
        /// a picture's track come as soon as the one before stands, its caption with it. Esc ends the film. Films <see cref="Film10"/> and <see cref="Film12"/> have no track: their pictures come
        /// again and again while <paramref name="line"/> is said, for <see cref="SpeechFrames"/> pictures at least.
        /// <paramref name="result"/> says whether the film ran; without its file nothing happens.
        /// </summary>
        [PortedFrom("prophet-code2", "0x0002a718, 0x00058aa4, 0x00058cc0, 0x00058d64")]
        [OriginalBug("DF-E506", "with the sounds off, or without a sound card, a film showed no caption for what could not be heard, but for a part of film 3's",
                     "a line that cannot be heard shows its caption (owner, 22 December 2026, as in Menzoberranzan)", "0x0002a2d0")]
        [NotOriginal(NotOriginalKind.Addition, "the last picture stands one tick, so it is seen at all; every picture stands at least that long")]
        public static IEnumerable<Request> Play(GameState g, int file, Out<FilmResult> result, int line = -1)
        {
            result.Value = FilmResult.None;
            int number = NumberOf(file);
            var film = number < 0 ? null : Open(g, file);
            if (film == null) yield break;
            var track = Speaks(number) ? null : Track(g, file);
            result.Value = FilmResult.Played;
            SoundQueue.Stop(g);
            var picture = ScreenLayers.BlockPicture(new short[film.Width * ScreenLayers.Height], film.Width, ScreenLayers.Height);
            var palette = new byte[DfaFile.PaletteBytes];
            int paletteVersion = -1;
            string caption = null;
            g.FilmHidesPointer = true;
            var page = g.Screen.OpenFull();
            uint start = g.Clock.Ticks;
            try
            {
                for (int n = 0; ; n++)
                {
                    if (!Next(film))
                    {
                        if (!Speaks(number) || n == 0) break;
                        film.Dispose();
                        film = Open(g, file);
                        paletteVersion = -1;
                        if (film == null || !Next(film)) break;
                    }
                    bool escape = n == 0 && Escape(g);
                    if (!escape && track != null)
                        foreach (var e in track.At(n)) Do(g, number, track, e, ref caption);
                    else if (!escape && n == 0 && line >= 0) Say(g, number, line, ref caption);
                    if (n > 0)
                    {
                        int early = MenzoFilms.Due(n, Rate) - (int)unchecked(g.Clock.Ticks - start);
                        Ticks.FrameMark(g);
                        yield return Request.Frame(Math.Max(1, early));
                        escape = Escape(g);
                    }
                    if (escape)
                    {
                        result.Value = FilmResult.Aborted;
                        break;
                    }
                    if (Speaks(number) && n > SpeechFrames && !SoundQueue.IsPlaying(g)) break;
                    Show(g, page, film, picture, caption);
                    if (film.PaletteVersion == paletteVersion) continue;
                    paletteVersion = film.PaletteVersion;
                    Array.Copy(film.Palette, palette, palette.Length);
                    g.FilmPalette = palette;
                    g.FilmPaletteVersion++;
                }
            }
            finally { film?.Dispose(); }
            if (result.Value == FilmResult.Played)
            {
                Ticks.FrameMark(g);
                yield return Request.Frame(1);
            }
            FilmPlayer.End(g);
        }

        static bool Escape(GameState g) => Keyboard.NextEvent(g, false) == FilmPlayer.KeyEscape;

        [PortedFrom("prophet-code2", "0x0002a718, 0x0002a600")]
        static void Do(GameState g, int number, ActTrack track, ActEvent e, ref string caption)
        {
            switch (e.Kind)
            {
                case ActEventKind.Music when e.Value == ActTrack.FadeOut:
                    MusicPlayer.FadeOut(g, g.Music.FadeTime);
                    break;
                case ActEventKind.Music when e.Value == ActTrack.StopMusic:
                    MusicPlayer.Stop(g);
                    break;
                case ActEventKind.Music:
                    MusicPlayer.SetTempo(g, FilmTempo);
                    MusicPlayer.SetVolume(g, FilmVolume);
                    MusicPlayer.PlayFade(g, MusicBase + (number == Defeat ? Film0C : number), e.Value, g.Music.FadeTime);
                    break;
                case ActEventKind.Sound:
                    if (track.Sounds.Contains(e.Value)) SoundQueue.Play(g, g.UiSoundBase + e.Value);
                    break;
                case ActEventKind.Line when e.Value == ActTrack.ClearLine:
                    caption = null;
                    break;
                case ActEventKind.Line:
                    if (track.Lines.Contains(e.Value)) Say(g, number, e.Value, ref caption);
                    break;
            }
        }

        /// <summary>Line <paramref name="line"/> is spoken, or its caption stands until the next one when it cannot be heard; in German both (<see cref="ScreenArt.PlaysGerman"/>).</summary>
        [PortedFrom("prophet-code2", "0x0002a2d0, 0x0002a388")]
        [NotOriginal(NotOriginalKind.Addition, "Thomas, 25.12.2026: in German the captions always show")]
        static void Say(GameState g, int number, int line, ref string caption)
        {
            int text = line;
            bool german = g.Art?.PlaysGerman == true;
            if (number == Third)
            {
                ThirdCaptions.TryGetValue(line, out text);
                if (line < ThirdSpokenFrom || line > ThirdSpokenTo)
                {
                    if (!g.Sound.Enabled || german) caption = Caption(g, text);
                    return;
                }
            }
            bool heard = MenzoFilms.Heard(g, VoiceBase + line);
            if (heard) SoundQueue.PlayVoice(g, VoiceBase + line);
            if (!heard || german) caption = Caption(g, text);
        }

        static string Caption(GameState g, int text) => g.Art == null || g.Art.FilmTextBase < 0 ? null : g.Art.Text(g.Art.FilmTextBase + text);

        static bool Next(DfaFile film)
        {
            try { return film.Next(); }
            catch (IOException) { return false; }
            catch (InvalidDataException) { return false; }
        }

        static DfaFile Open(GameState g, int file)
        {
            var stream = Stream(g.FilmSource, file);
            if (stream == null) return null;
            try { return DfaFile.Open(stream, Files[file]); }
            catch (IOException) { return null; }
            catch (InvalidDataException) { return null; }
        }

        // The film's track; without one it runs silently, as in the original.
        static ActTrack Track(GameState g, int file)
        {
            using (var stream = Stream(g.FilmTrackSource, file))
            {
                if (stream == null) return new ActTrack();
                var bytes = new MemoryStream();
                stream.CopyTo(bytes);
                return ActTrack.Read(bytes.ToArray());
            }
        }

        static Stream Stream(Func<int, Stream> source, int file)
        {
            try { return source?.Invoke(file); }
            catch (IOException) { return null; }                                                  // not there, or held by another program
        }

        [PortedFrom("prophet-code2", "0x0002a27c")]
        static void Show(GameState g, IndexedCanvas page, DfaFile film, Picture picture, string caption)
        {
            Array.Clear(picture.Pixels, picture.Start, film.Width * ScreenLayers.Height);
            for (int i = 0; i < film.Width * Math.Min(film.Height, ScreenLayers.Height); i++) picture.Pixels[picture.Start + i] = film.Pixels[i];
            page.Fill(IndexedCanvas.Clear);
            page.Draw(picture, 0, 0);
            if (!string.IsNullOrEmpty(caption)) TextWrap.Draw(page, g.Art?.Font(CaptionFont), true, CaptionRow, 0, CaptionStep, CaptionWidth, caption, CaptionLetters);
            g.Screen.Version++;
        }
    }
}
