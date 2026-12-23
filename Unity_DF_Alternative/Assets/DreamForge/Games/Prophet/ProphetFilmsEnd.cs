// SPDX-License-Identifier: GPL-3.0-only
// Stone Prophet: film 0x0b in its four parts, films 0x0c and 0x0d with their texts, and the credits (0x0003c668).
using System;
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public static class ProphetFilmsEnd
    {
        /// <summary>The exit of level 0x14 that sets <see cref="State1"/>: its cell and where it leads.</summary>
        const int FromLevel = 0x14, FromCol = 0x28, FromRow = 0xf, ToLevel = 2, ToCol = 2, ToRow = 0x14;
        /// <summary>The figure type it asks for, and how near.</summary>
        const int Type01 = 1, Near = 4;
        /// <summary>The item this rule asks for.</summary>
        public const int Item94 = 0x94;
        /// <summary>A game hour in ticks, and the count at which the rule applies.</summary>
        const int Hour = 0x438, HourLimit = 5;

        /// <summary>The values of <see cref="ProphetHooks.EndState"/>: the exit was taken; the hours are counted.</summary>
        public const int State1 = 1, State2 = 2;

        const int ExitSound = 0x3f;
        /// <summary>The flag the rule of type 0x36 asks for when it ends.</summary>
        const int Type36Flag = 0x6b;

        /// <summary>The party takes an exit: this one is heard first, to its end; with a figure of type 1 near, that one is absent from then on and the state is <see cref="State1"/>.</summary>
        [PortedFrom("prophet-code2", "0x0004ec3c")]
        public static IEnumerable<Request> WayTaken(GameState g, ProphetHooks hooks, int col, int row, int toCol, int toRow, int toLevel)
        {
            if (g.Level != FromLevel || col != FromCol || row != FromRow || toLevel != ToLevel || toCol != ToCol || toRow != ToRow) yield break;
            var m = g.Here.Monsters.Find(f => f.Type == Type01 && Math.Abs((f.Col >> 16) - (g.PartyX >> 16)) <= Near && Math.Abs((f.Row >> 16) - (g.PartyY >> 16)) <= Near);
            if (m != null)
            {
                m.Hp = 0;
                m.Absent = true;
                hooks.EndState = State1;
            }
            SoundQueue.Queue(g, g.WorldSoundBase + ExitSound, SoundQueue.FullVolume, 0, 1);
            SoundQueue.Flush(g);
            yield return Request.Call(ProphetClicks.SoundEnds(g));
        }

        /// <summary>Each frame, once the party has moved (<see cref="ProphetMainLoop.Loop"/>).</summary>
        [PortedFrom("prophet-code2", "0x0003c668, 0x0003f450")]
        [OriginalBug("DF-E507", "a count of game hours was compared with exactly 5, so the rule was missed when more than one hour passed at once",
                     "from 5 on (owner, 22 December 2026)", "0x0003c668")]
        [NotOriginal(NotOriginalKind.Addition, "the film for the item taken plays in the next frame, not in the middle of the click")]
        public static IEnumerable<Request> Step(GameState g, ProphetHooks hooks)
        {
            if (hooks.Type36Until != 0 && g.Clock.Ticks >= hooks.Type36Until)
            {
                hooks.Type36Until = 0;
                if (g.TestQuestFlag(Type36Flag) == 0) foreach (var m in g.Here.Monsters) if (m.Type == ProphetFigures.Type36) m.Absent = false;
                g.FiguresChanged++;
            }
            if (g.Clock.Ticks >= hooks.MusicBoxUntil) hooks.MusicBoxUntil = 0;
            if (hooks.EndState == State1)
            {
                yield return Request.Call(EnterState2(g, hooks));
                yield break;
            }
            if (hooks.Item94Taken)
            {
                hooks.Item94Taken = false;
                if (hooks.Film0BPart == 3)
                {
                    yield return Request.Call(Quake(g));
                    yield return Request.Call(Quake(g));
                    yield return Request.Call(Film0B(g, hooks, 4));
                }
            }
            if (hooks.EndState != State2) yield break;
            if (g.Clock.GameClock > hooks.EndBegan + (hooks.EndHours + 1) * Hour)
            {
                yield return Request.Call(Quake(g));
                hooks.EndHours = (g.Clock.GameClock - hooks.EndBegan) / Hour;
            }
            if (hooks.EndHours < HourLimit) yield break;     // DF-E507
            bool has = Array.Exists(g.Party, c => c != null && ProphetHooks.Has(g, c, Item94));
            yield return Request.Call(has ? Ending0D(g) : Ending0C(g));
        }

        /// <summary>State 1 on level 2: a figure of type 1 is added, film 0x0b part 1, three records are switched off, state 2.</summary>
        [PortedFrom("prophet-code2", "0x0003c668")]
        static IEnumerable<Request> EnterState2(GameState g, ProphetHooks hooks)
        {
            const int steps = 18, step = 0x1000, col = 0xc, enabled = 4;
            g.WorldActive = 0;
            g.SetFacing(90);
            ProphetFilmsScenes.Centre(g);
            yield return Request.Call(ProphetFilmsScenes.Frame(g));
            var m = ProphetHooks.Create(g, Type01, ToCol << 16 | step, ToRow << 16 | PartyMotion.CellCentre);
            for (int i = 0; i < steps; i++)
            {
                if (m != null)
                {
                    m.Col += step;
                    m.Cell = (m.Row >> 16) * g.Here.Data.Width + (m.Col >> 16);
                }
                g.FiguresChanged++;
                yield return Request.Call(ProphetFilmsScenes.Frame(g));
            }
            g.PartyX = col << 16 | g.PartyX & 0xFFFF;
            g.PartyY = ToRow << 16 | g.PartyY & 0xFFFF;
            PartyMotion.ForgetCell(g);
            hooks.EndState = State2;       // before the film: nothing of this may run twice
            yield return Request.Call(Film0B(g, hooks, 1));
            g.WorldActive = 1;
            foreach (var (x, y) in new[] { (0xb, 0x13), (0xb, 0x15), (0xa, 0x14) })
            {
                var way = g.Here.Objects.Find(x, y);
                if (way == null) continue;
                way.Flags = (byte)(way.Flags & ~enabled);
                if (y == 0x14) way.Arg6 = DoorLeaves.Closed;
            }
            g.WallsChanged++;
            yield return Request.Call(Quake(g));
            hooks.EndBegan = g.Clock.GameClock;
            hooks.EndHours = 0;
            g.SetQuestFlag(0x2a);
        }

        static IEnumerable<Request> Film0B(GameState g, ProphetHooks hooks, int part)
        {
            hooks.Film0BPart = part;
            return ProphetFilmsRun.Play(g, ProphetFilms.Film0B, null, part - 1);
        }

        /// <summary>Parts 2 and 3 of film 0x0b: on leaving level 2, and in one place of the desert.</summary>
        [PortedFrom("prophet-code2", "0x00033e24, 0x0004f644")]
        public static IEnumerable<Request> Arrived(GameState g, ProphetHooks hooks, int oldLevel)
        {
            int col = g.PartyX >> 16, row = g.PartyY >> 16;
            if (oldLevel == ToLevel && hooks.EndState != 0 && hooks.Film0BPart == 1)
            {
                yield return Request.Call(Quake(g));
                yield return Request.Call(Film0B(g, hooks, 2));
            }
            if (g.Level != ProphetDesert.Level || col < 0x92 || col > 0x9a || row < 0xfa || hooks.Film0BPart != 2) yield break;
            yield return Request.Call(Quake(g));
            yield return Request.Call(Film0B(g, hooks, 3));
        }

        const int QuakeSound = 0x60, QuakeShakes = 20;

        /// <summary>The ground shakes: the view one column to the right and one to the left by turns, a tick each.</summary>
        [PortedFrom("prophet-code2", "0x00040c7c")]
        internal static IEnumerable<Request> Quake(GameState g)
        {
            SoundQueue.Play(g, g.WorldSoundBase + QuakeSound);
            for (int i = 0; i < 2 * QuakeShakes; i++)
            {
                Ticks.FrameMark(g);
                g.ViewSlide = i % 2 == 0 ? 1 : -1;
                yield return Request.Frame(1);
            }
            g.ViewSlide = 0;
        }

        // ------------------------------------------------------------------ the endings

        /// <summary>The line of film 0x10 that comes only after film 3, the first of the two that always come, and the first of film 0x12's lines with and without a member of the player's own.</summary>
        const int ThirdSpeech = 0x47;
        internal const int FirstSpeech = 0x48, LastLines = 0x1e;
        const int LastLinesWithout = 0x21, CompanionBit = 0x80;

        /// <summary>The texts after films 0x0d and 0x0c, counted from the game's (INIT 37), how long each stands, the colours of the screen.</summary>
        const int TextBase = 1098, Text0D = 0xd7, SecondText0D = 0xd8, LastText0D = 0xda, Text0C = 0xdb, SecondText0C = 0xdc, TextTicks = 0x6c;
        internal const int Palette = 4;

        /// <summary>Film 0x0d and those that follow it, the texts, the credits; then the game starts anew.</summary>
        [PortedFrom("prophet-code2", "0x0002117c")]
        [NotOriginal(NotOriginalKind.Placeholder, "the original's starter shows the title then, which comes with the title")]
        public static IEnumerable<Request> Ending0D(GameState g)
        {
            yield return Request.Call(Dark(g));
            yield return Request.Call(Film(g, ProphetFilms.Film0D, ProphetFilmsRun.Living(g)));
            if (g.TestQuestFlag(0x7a) != 0) yield return Request.Call(Film(g, ProphetFilms.Film10, 0, ThirdSpeech));
            yield return Request.Call(Film(g, ProphetFilms.Film10, 0, FirstSpeech));
            yield return Request.Call(Film(g, ProphetFilms.Film10, 0, FirstSpeech + 1));
            yield return Request.Call(Film(g, ProphetFilms.Film11, ProphetFilmsRun.Living(g)));
            bool own = Array.Exists(g.Party, c => c != null && c.Status < CombatRules.StatusDead && (c.Status & CompanionBit) == 0);
            int[] pictures = own ? new[] { 2, 0, 1 } : new[] { 2, 0, 0, 1 };
            for (int i = 0; i < pictures.Length; i++) yield return Request.Call(Film(g, ProphetFilms.Film12, pictures[i], (own ? LastLines : LastLinesWithout) + i));
            yield return Request.Call(End(g, Text0D, SecondText0D, LastText0D));
        }

        /// <summary>Film 0x0c, the texts, the credits; then the game starts anew.</summary>
        [PortedFrom("prophet-code2", "0x0002159c")]
        [NotOriginal(NotOriginalKind.Placeholder, "the original's starter shows the title then, which comes with the title")]
        public static IEnumerable<Request> Ending0C(GameState g)
        {
            yield return Request.Call(Dark(g));
            yield return Request.Call(Film(g, ProphetFilms.Film0C, ProphetFilmsRun.Living(g)));
            yield return Request.Call(End(g, Text0C, SecondText0C, -1));
        }

        static IEnumerable<Request> Dark(GameState g)
        {
            yield return Request.Call(MenzoStory.ToBlack(g));
            yield return Request.Call(Quiet(g));
        }

        static IEnumerable<Request> Quiet(GameState g)
        {
            MusicPlayer.FadeOut(g, g.Music.FadeTime);
            yield return Request.Call(MusicPlayer.WaitFade(g));
        }

        static IEnumerable<Request> Film(GameState g, int number, int version, int line = -1)
        {
            g.Events.Post(GameEventKind.Scene, number);
            yield return Request.Call(ProphetFilmsRun.File(g, ProphetFilms.FileOf(number, version), null, line));
            yield return Request.Call(MenzoStory.EscapeReleased(g));
        }

        static IEnumerable<Request> End(GameState g, int first, int second, int last)
        {
            const int row = 0xc3, wrappedRow = 0xc0;
            yield return Request.Call(Quiet(g));
            yield return Request.Call(Text(g, first, row));
            yield return Request.Call(Text(g, second, wrappedRow));
            yield return Request.Call(ProphetFilmsCredits.Run(g));
            if (last >= 0) yield return Request.Call(Text(g, last, row));
            g.Events.Post(GameEventKind.Defeat);
            for (;;) yield return Request.Frame(CombatFlow.DefeatStepTicks);
        }

        /// <summary>A text alone on the black screen, which fades in and out.</summary>
        [PortedFrom("prophet-code2", "0x0002117c, 0x0002159c")]
        static IEnumerable<Request> Text(GameState g, int text, int row)
        {
            const int step = 0xc;
            var page = g.Screen.OpenFull();
            g.FilmHidesPointer = true;
            TextWrap.Draw(page, g.Art?.Font(0), true, row, 0, step, TextWrap.ScreenWidth, g.Art?.Text(TextBase + text) ?? "");
            g.Screen.Version++;
            TitleScreen.ShowPalette(g, Palette);
            yield return Request.Frame(TitleScreen.FadeTicks + TextTicks);
            yield return Request.Call(MenzoStory.FadeOut(g));
        }
    }
}
