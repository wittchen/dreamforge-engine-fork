// SPDX-License-Identifier: GPL-3.0-only
// Stone Prophet: its films and scenes started (0x0002b474): which file, the music's frame around it, what it does to the
// game, the way back to the screen of before. The film's own run is ProphetFilms', the scenes without a file ProphetFilmsScenes'.
using System;
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public static class ProphetFilmsRun
    {
        /// <summary>The music group that goes on through a film and is not faded before it.</summary>
        const int Group3D = 0x3d;
        internal const int FullVolume = 100, FullTempo = 100;

        /// <summary>The first and the last hour of the day's pictures; at the others a film with two versions has its night.</summary>
        [PortedFrom("prophet-code2", "0x0009769c, 0x0002b474")]
        const int DayFrom = 4, DayUntil = 20;

        /// <summary>The members who still live, by whom films 0x0c, 0x0d and 0x11 have their versions.</summary>
        [PortedFrom("prophet-code2", "0x0002b444")]
        internal static int Living(GameState g)
        {
            int n = 0;
            foreach (var c in g.Party) if (c != null && c.Status < CombatRules.StatusDead) n++;
            return Math.Min(n, GameState.PartySize);
        }

        /// <summary>The version of film <paramref name="number"/> that plays now, for those the program chooses by the state of the game.</summary>
        [PortedFrom("prophet-code2", "0x0002b474")]
        public static int VersionOf(GameState g, int number)
        {
            int hour = g.Clock.TimeOfDay >> 16;
            switch (number)
            {
                case ProphetFilms.Third: return g.TestQuestFlag(5) != 0 ? 1 : 0;
                case ProphetFilms.Fifth:
                case ProphetFilms.Tenth: return hour >= DayFrom && hour <= DayUntil ? 0 : 1;
                case ProphetFilms.Film0C:
                case ProphetFilms.Film0D:
                case ProphetFilms.Film11: return Living(g);
                default: return 0;
            }
        }

        /// <summary>
        /// Film or scene <paramref name="number"/>, for whatever starts one: a trigger, an item, a conversation
        /// (<see cref="IStoryHooks.PlayScene"/>). The game's clock stands. The music fades out, then the screen; the film; then the screen of before is
        /// there again, the play screen or a conversation's, the music comes back, and what the film does to the game
        /// (<see cref="Effect"/>) is done, also when Esc ended it. <paramref name="version"/> is film 0x0b's part, from 0.
        /// </summary>
        [PortedFrom("prophet-code2", "0x0002b474, 0x0002b148")]
        [NotOriginal(NotOriginalKind.Addition, "a scene event for the log; without its file (no CD folder) a placard stands in for a film, as in the other two games (DF-E147); " +
                                               "what the film does is done before the screen comes back, so the first picture has it; while a film's music fades out the screen is " +
                                               "black, where the original's last picture stood (owner, 22 December 2026, as in Menzoberranzan)")]
        public static IEnumerable<Request> Play(GameState g, int number, Out<FilmResult> result = null, int version = -1)
        {
            g.Events.Post(GameEventKind.Scene, number);
            if (number >= ProphetFilms.FirstScene)
            {
                yield return Request.Call(ProphetFilmsScenes.Run(g, number));
                yield break;
            }
            Ticks.Push(g, 0);
            var screen = g.Screen;
            var before = screen.FullOpen ? new IndexedCanvas(ScreenLayers.Width, ScreenLayers.Height) : null;
            bool overPlay = screen.FullOverPlay;
            before?.CopyFrom(screen.Full);
            int group = g.Music.Group, song = g.Music.Song;
            if (group != Group3D && group != MusicState.None)
            {
                MusicPlayer.FadeOut(g, g.Music.FadeTime);
                yield return Request.Call(MusicPlayer.WaitFade(g));
            }
            yield return Request.Call(MenzoStory.ToBlack(g));
            yield return Request.Call(File(g, ProphetFilms.FileOf(number, version >= 0 ? version : VersionOf(g, number)), result));
            uint dark = g.Clock.Ticks;
            g.PaletteFadesOut++;
            if (number != ProphetFilms.Film0B) yield return Request.Call(MusicBack(g, group, song, number == ProphetFilms.Logos));
            int left = TitleScreen.FadeTicks - (int)unchecked(g.Clock.Ticks - dark);
            if (left > 0) yield return Request.Frame(left);
            Effect(g, number, version);
            if (before != null)
            {
                screen.OpenFull().CopyFrom(before);
                screen.FullOverPlay = overPlay;
                screen.Version++;
            }
            else
            {
                screen.CloseFull();
                yield return Request.Call(ViewRedraw.Redraw(g));
            }
            g.PaletteFadesIn++;
            Ticks.Pop(g);
        }

        /// <summary>The film's file alone, or the placard in its place.</summary>
        internal static IEnumerable<Request> File(GameState g, int file, Out<FilmResult> result = null, int line = -1)
        {
            if (file < 0) yield break;
            var played = new Out<FilmResult>();
            yield return Request.Call(ProphetFilms.Play(g, file, played, line));
            if (played.Value == FilmResult.None)
            {
                g.Screen.CloseFull();
                yield return Request.Call(Placard.Show(g, MenzoStory.FilmPlacard + ProphetFilms.NumberOf(file)));
                g.Screen.OpenFull();
            }
            if (result != null) result.Value = played.Value;
        }

        /// <summary>The song of before starts anew and fades in, once the film's own music has faded out; <paramref name="hard"/>: that one stops at once.</summary>
        [PortedFrom("prophet-code2", "0x0002b474")]
        [OriginalBug("DF-E580", "the music from before the film was to fade in, but the volume set right after it ended the fade at once: a hard start",
                     "it fades in, as decided for Menzoberranzan (owner, 23 December 2026)", "0x0002b474")]
        internal static IEnumerable<Request> MusicBack(GameState g, int group, int song, bool hard = false)
        {
            bool same = g.Music.Group == group;
            if (hard && !same) MusicPlayer.Stop(g);
            else if (!same && g.Music.Group != MusicState.None)
            {
                MusicPlayer.FadeOut(g, g.Music.FadeTime);
                yield return Request.Call(MusicPlayer.WaitFade(g));
            }
            MusicPlayer.SetTempo(g, FullTempo);
            MusicPlayer.SetVolume(g, FullVolume);
            if (group != MusicState.None && song != MusicState.None) MusicPlayer.PlayFade(g, group, song, same ? 0 : g.Music.FadeTime);
        }

        /// <summary>What film <paramref name="number"/> does to the game.</summary>
        [PortedFrom("prophet-code2", "0x0002b2c8")]
        public static void Effect(GameState g, int number, int version = 0)
        {
            const int left = 0x1ea, figure = 0x44;
            if (g.Here == null) return;
            switch (number)
            {
                case ProphetFilms.Third:
                    g.SetQuestFlag(0x7a);
                    break;
                case ProphetFilms.Fourth:
                    FloorItems.Drop(g, FloorItems.DropCentreColumn, left, 0, g.PartyX, g.PartyY, false, false);
                    foreach (var m in g.Here.Monsters)
                        if (m.Type == figure && !m.Dead && !m.Absent)
                        {
                            m.Hp = 0;
                            m.Absent = true;
                        }
                    g.FiguresChanged++;
                    g.SetQuestFlag(0x5a);
                    break;
                case ProphetFilms.Seventh:
                    ProphetFilmsScenes.SetWall(g, 9, 0x15, 0x24);
                    break;
                case ProphetFilms.Ninth:
                    ProphetFilmsScenes.SetWall(g, 0x14, 3, 0);
                    break;
                case ProphetFilms.Tenth:
                    const int floor = 0x22;
                    g.Here.Data.SetFloorTile(floor);
                    g.WallsChanged++;   // the floor is built with the walls
                    ProphetFilmsScenes.Change(g, ProphetFilmsScenes.FilmFirst, ProphetFilmsScenes.FilmFirst + 1);
                    ProphetFilmsScenes.Change(g, ProphetFilmsScenes.FilmSecond, ProphetFilmsScenes.FilmSecond + 1);
                    g.SetQuestFlag(0x75);
                    LayOutDraughts(g, 10);
                    if (g.TestQuestFlag(0x49) != 0) break;
                    g.SetQuestFlag(0x49);
                    ((ProphetHooks)g.Story).Deeds++;
                    break;
                case ProphetFilms.Film0B when version == 0:
                    g.PendingStoryEvent = g.TestQuestFlag(0x55) != 0 ? 0x53 : 0x54;
                    break;
            }
        }

        /// <summary>So many draughts against foul air in two rows of five, on whatever stands there.</summary>
        [PortedFrom("prophet-code2", "0x00033098, 0x00033034")]
        internal static void LayOutDraughts(GameState g, int count)
        {
            const int draught = 0xa6, firstCol = 3, row = 0xf, turned = 4;
            for (int i = 0; i < count; i++)
            {
                int at = i < 5 ? 0x4000 : 0xc000, col = firstCol + i % 5;
                var item = new PlacedObject { Type = draught, Col = col << 16 | at, Row = row << 16 | at, Cell = row * g.Here.Data.Width + col, Direction = i < 5 ? 0 : turned };
                var under = g.Here.Fixtures.Find(f => f.Row == item.Row && f.Col == item.Col);
                if (under != null && under.Type >= 0 && under.Type < g.FixtureHeight.Length) item.Raise = g.FixtureHeight[under.Type];
                if (g.Here.FloorItems.Count >= FloorItems.Max) g.Here.FloorItems.RemoveAt(0);
                g.Here.FloorItems.Add(item);
            }
            g.FiguresChanged++;
        }

        /// <summary>The program's start: the title, until a game was loaded or a new one began, and then the game.</summary>
        [PortedFrom("prophet-code2", "0x0003d45c")]
        public static IEnumerable<Request> Main(GameState g, SaveGame save, ProgramConfig config)
        {
            g.Options.Store = config.Options;
            OptionsFile.Load(g);
            yield return Request.Call(ProphetTitle.Run(g, save, config));
            yield return Request.Call(ProphetMainLoop.Loop(g));
        }

        // The line a film without an end is shown with when the start option names it: the first it has in the game.
        internal static int LineOf(int file)
        {
            int number = ProphetFilms.NumberOf(file);
            return number == ProphetFilms.Film10 ? ProphetFilmsEnd.FirstSpeech : number == ProphetFilms.Film12 ? ProphetFilmsEnd.LastLines : -1;
        }
    }
}
