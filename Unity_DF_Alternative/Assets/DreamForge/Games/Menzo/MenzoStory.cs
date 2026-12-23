// SPDX-License-Identifier: GPL-3.0-only
// Menzoberranzan: its films and scenes started (0x00027ac8): the music's frame around one, what it does to the game, the way
// back to the play screen. The film's own run is MenzoFilms', the scenes without a file MenzoScenes'.
using System;
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public static class MenzoStory
    {
        /// <summary>Film 5: what the party must have for it, and the companion with a rule of its own there, with its item.</summary>
        const int Film5 = 5, Film5Pieces = 0xf, Film5PieceCount = 3, Film5Item = 10, Film5Own = 0xde;
        const string Film5Companion = "MAELDITHAR";

        /// <summary>The quest flags of the way to the world map: the scene before it was played, and the map was shown for it.</summary>
        internal const int SeenFlag = 0x53, MapShownFlag = 0x5a;

        /// <summary>The first words of a film's placard, before its number.</summary>
        public const string FilmPlacard = "Film ";

        /// <summary>
        /// Film or scene <paramref name="number"/>: the film's file, or, for 2, 12, 13 and those from 20 on, a scene in the
        /// view. Then the music of before comes back when the film changed it (not after those that go on into something
        /// with music of its own), the film's effect (<see cref="Effect"/>), and the play screen again. The game's clock runs on
        /// meanwhile, as in the original, but stands for a film that an item in the hand starts. Film 5 has a rule for one companion (<see cref="Film5Companion"/>); the film of the defeat starts
        /// the game anew and never returns. <paramref name="result"/> says how the film went.
        /// </summary>
        [PortedFrom("menzo-code2", "0x00027ac8, 0x00028bc4")]
        [NotOriginal(NotOriginalKind.Addition, "a scene event for the log; without its file (no CD folder) a placard stands in for a film, as in Strahd's Possession (DF-E147), and what follows it goes on")]
        public static IEnumerable<Request> Play(GameState g, int number, Out<FilmResult> result = null)
        {
            if (number == Film5 && !(PartyInventory.CountItem(g, Film5Pieces) >= Film5PieceCount && PartyInventory.HasItem(g, Film5Item)))
            {
                g.PendingStoryEvent = 0x17;
                yield break;
            }
            int companion = number == Film5 ? MemberNamed(g, Film5Companion) : -1;
            if (companion >= 0) yield return Request.Call(MenzoConversations.SayFarewell(g, companion));
            g.Events.Post(GameEventKind.Scene, number);
            int group = g.Music.Group, song = g.Music.Song, effect = number;
            if (MenzoScenes.Is(number))
            {
                var instead = new Out<int> { Value = number };
                yield return Request.Call(MenzoScenes.Run(g, number, instead));
                effect = instead.Value;
            }
            else yield return Request.Call(Film(g, number, result));
            if (number == MenzoFilms.Defeat)
            {
                g.Events.Post(GameEventKind.Defeat);
                for (;;) yield return Request.Frame(CombatFlow.DefeatStepTicks);
            }
            if (Array.IndexOf(OwnMusicAfter, number) < 0) yield return Request.Call(MusicBack(g, group, song));
            yield return Request.Call(Effect(g, effect));
            if (Array.IndexOf(NoRedraw, number) < 0 && g.UiScreen != Conversation.ScreenConversation)     // a conversation goes on, on its own screen
            {
                g.Screen.CloseFull();
                yield return Request.Call(ViewRedraw.Redraw(g));
            }
            if (companion >= 0) yield return Request.Call(Leaves(g, companion, Film5Own));
        }

        /// <summary>The films after which the music is left as it is, and those after which the play screen is not drawn at once.</summary>
        static readonly int[] OwnMusicAfter = { 4, 5, 6, 8, 10, MenzoFilms.Ending };
        static readonly int[] NoRedraw = { MenzoFilms.Logos, MenzoFilms.Opening, MenzoFilms.OpeningSecond, MenzoFilms.OpeningThird, MenzoFilms.Defeat, MenzoFilms.Ending, MenzoFilms.EndingSecond, 8, 9, 0xd };

        /// <summary>The film's file, or the placard in its place; the screen dark before the defeat's.</summary>
        internal static IEnumerable<Request> Film(GameState g, int number, Out<FilmResult> result = null)
        {
            var played = new Out<FilmResult>();
            if (number == MenzoFilms.Defeat) yield return Request.Call(ToBlack(g));
            yield return Request.Call(MenzoFilms.Play(g, number, played));
            if (played.Value == FilmResult.None)
            {
                g.Screen.CloseFull();
                yield return Request.Call(Placard.Show(g, FilmPlacard + number));
            }
            if (result != null) result.Value = played.Value;
        }

        [NotOriginal(NotOriginalKind.Addition, "the fade is the presentation's (GameState.PaletteFadesOut) and stands its ticks; the original's took the machine's time")]
        internal static IEnumerable<Request> FadeOut(GameState g)
        {
            g.PaletteFadesOut++;
            yield return Request.Frame(TitleScreen.FadeTicks);
        }

        /// <summary>The screen fades out and stands empty: the film that follows shows on it.</summary>
        internal static IEnumerable<Request> ToBlack(GameState g)
        {
            yield return Request.Call(FadeOut(g));
            g.Screen.OpenFull();
            g.PaletteFadesIn++;
        }

        /// <summary>When another group plays than <paramref name="group"/>, it fades out and song <paramref name="song"/> of that one comes back.</summary>
        [PortedFrom("menzo-code2", "0x00027ac8, 0x0001e974")]
        internal static IEnumerable<Request> MusicBack(GameState g, int group, int song)
        {
            if (g.Music.Group == group) yield break;
            if (g.Music.Group != MusicState.None)
            {
                MusicPlayer.FadeOut(g, g.Music.FadeTime);
                yield return Request.Call(MusicPlayer.WaitFade(g));
            }
            if (group != MusicState.None) MusicPlayer.PlayFade(g, group, song, g.Music.FadeTime);
        }

        /// <summary>What film <paramref name="number"/> does to the game: where the party stands after it, and what has come there.</summary>
        [PortedFrom("menzo-code2", "0x0002779c")]
        static IEnumerable<Request> Effect(GameState g, int number)
        {
            switch (number)
            {
                case 3:
                    g.PartyX = 5 << 16 | PartyMotion.CellCentre;
                    g.PartyY = 0x22 << 16 | PartyMotion.CellCentre;
                    g.SetFacing(90);
                    break;
                case 4: yield return Request.Call(Goes(g, 0x3e, 2, 0, 0x23)); break;
                case 5: yield return Request.Call(Goes(g, 7, 0x2e, 0, 0xd)); break;
                case 6: yield return Request.Call(Goes(g, 1, 0x3e, 4, 0x1e)); break;
                case 8: g.SetQuestFlag(0x1c); break;
                case 9:
                case 0xd:
                    if (g.TestQuestFlag(MapShownFlag) != 0 || g.TestQuestFlag(SeenFlag) == 0) break;
                    PartyMotion.ToWorldMap(g);
                    g.SetQuestFlag(MapShownFlag);
                    break;
                case 10:
                    yield return Request.Call(FiguresAfterFilm10(g));
                    g.Screen.CloseFull();
                    yield return Request.Call(PartySay.Say(g, 0xe, 0x30c, 0xc3));
                    break;
            }
        }

        static IEnumerable<Request> Goes(GameState g, int col, int row, int turns, int level) =>
            PartyMotion.Teleport(g, g.PartyX >> 16, g.PartyY >> 16, col, row, turns, level);

        /// <summary>A figure of type 4 at its place, and six of type 9 each on a free cell of a part of the level chosen by chance.</summary>
        [PortedFrom("menzo-code2", "0x0002779c")]
        [NotOriginal(NotOriginalKind.Addition, "after 1000 cells that are not free a figure is left out; the original goes on trying for ever")]
        static IEnumerable<Request> FiguresAfterFilm10(GameState g)
        {
            if (!(g.Story is ITriggerHooks figures) || g.Here == null) yield break;
            yield return Request.Call(figures.CreateFigure(4, 0x12, 3));
            var free = new Out<int>();
            for (int k = 0, tries = 0; k < 6 && tries < 1000; tries++)
            {
                int col = (g.Random.Next() * 15 >> 15) + 11, row = (g.Random.Next() * 6 >> 15) + 1;
                yield return Request.Call(PartyMotion.CanStandAt(g, row << 16 | PartyMotion.CellCentre, col << 16 | PartyMotion.CellCentre, PartyMotion.MoverMissile, free));
                if (free.Value == 0) continue;
                k++;
                yield return Request.Call(figures.CreateFigure(9, col, row));
            }
        }

        /// <summary>The place of the member called <paramref name="name"/> in the party, -1 when there is none.</summary>
        internal static int MemberNamed(GameState g, string name) => Array.FindIndex(g.Party, c => c != null && c.Name == name);

        /// <summary>The place of the figurine's owner: the companion of that name, not a member the player made and called so; -1 when there is none.</summary>
        [PortedFrom("menzo-code2", "0x00028b84")]
        internal static int FigurineOwnerIn(GameState g) =>
            Array.FindIndex(g.Party, c => c != null && c.Name == FigurineOwner && (c.Status & MenzoSight.StatusCompanion) != 0);

        /// <summary>
        /// Member <paramref name="member"/> leaves the party for good: its effects end, <paramref name="goes"/> goes with it,
        /// everything else it carries falls before the party; then the defeat, if nobody is left to act, and the next hand.
        /// </summary>
        [PortedFrom("menzo-code2", "0x0002687c, 0x00027ac8")]
        internal static IEnumerable<Request> Leaves(GameState g, int member, params int[] goes)
        {
            LeavesForGood(g, member, goes);
            yield return Request.Call(CombatFlow.CheckAllDown(g));
            HandUse.SelectNextHand(g);
        }

        internal static void LeavesForGood(GameState g, int member, params int[] goes)
        {
            MemberEffects.DispelMagic(g, member);
            SpellPanels.CloseFor(g, member);
            g.Party[member].Name = "";
            foreach (int item in goes) PartyInventory.RemoveItem(g, item);
            PartyInventory.DropPack(g, member, KeptByLeaver);
            g.Party[member].Status = ItemRules.StatusGone;
        }

        internal const int KeptByLeaver = 0x34;

        /// <summary>The game's intro: its four films, until one is ended with Esc or missing.</summary>
        [PortedFrom("menzo-code2", "0x0002df34")]
        public static IEnumerable<Request> Intro(GameState g)
        {
            var film = new Out<FilmResult>();
            foreach (int number in new[] { MenzoFilms.Logos, MenzoFilms.Opening, MenzoFilms.OpeningSecond, MenzoFilms.OpeningThird })
            {
                yield return Request.Call(Play(g, number, film));
                if (film.Value != FilmResult.Played) yield break;
            }
        }

        /// <summary>
        /// The game's ending: its two films, the second also when Esc ended the first; then the game starts anew. No credits
        /// follow: the original shows them from the title's menu only.
        /// </summary>
        [PortedFrom("menzo-code2", "0x0001f3d4")]
        [NotOriginal(NotOriginalKind.Placeholder, "the original's starter shows the title then, which comes with the title")]
        public static IEnumerable<Request> Ending(GameState g)
        {
            yield return Request.Call(Play(g, MenzoFilms.Ending));
            yield return Request.Call(EscapeReleased(g));
            yield return Request.Call(Play(g, MenzoFilms.EndingSecond));
            g.Events.Post(GameEventKind.Defeat);
            for (;;) yield return Request.Frame(CombatFlow.DefeatStepTicks);
        }

        [NotOriginal(NotOriginalKind.Addition, "the next film waits until Esc is let go, which would end it too; the original read its file meanwhile")]
        internal static IEnumerable<Request> EscapeReleased(GameState g)
        {
            while (Keyboard.NextEvent(g, false) == FilmPlayer.KeyEscape) yield return Request.Frame(1);
        }

        const int DefeatLineTicks = 0x36;

        /// <summary>Nobody of the party can act any more: the line about it, its film, and the game starts anew.</summary>
        [PortedFrom("menzo-code2", "0x0001f3f8, 0x0001f438")]
        [NotOriginal(NotOriginalKind.Addition, "the wording of the line is the engine's own")]
        [NotOriginal(NotOriginalKind.Placeholder, "the original's starter shows the title then, which comes with the title")]
        public static IEnumerable<Request> Defeat(GameState g)
        {
            Ticks.FrameMark(g);
            g.PostMessage("Nobody of the party is left standing.");
            MessageLine.Draw(g);
            yield return Request.Frame(DefeatLineTicks);
            yield return Request.Call(Play(g, MenzoFilms.Defeat));
        }

        /// <summary>
        /// The game's start from the game list: its intro once in a start of the program, or in its place the films the start
        /// option names, without what they do to the game; then the game from <paramref name="save"/>.
        /// </summary>
        [PortedFrom("menzo-code2", "0x0002df34")]
        [NotOriginal(NotOriginalKind.Placeholder, "the title and its menu, which start the game, load one, make a party or show the credits, come with a later stage: the game goes on from its start save")]
        [NotOriginal(NotOriginalKind.Addition, "films and credits chosen with a start option (Thomas, 22 December 2026)")]
        public static IEnumerable<Request> Main(GameState g, SaveGame save, ProgramConfig config)
        {
            g.Options.Store = config.Options;
            OptionsFile.Load(g);
            if (!config.IntroDone)
            {
                if (config.Films == null) yield return Request.Call(Intro(g));
                else
                    foreach (int number in config.Films)
                    {
                        yield return Request.Call(number == ProgramConfig.Credits ? MenzoCredits.Run(g) : Film(g, number));
                        yield return Request.Call(EscapeReleased(g));
                    }
                config.IntroDone = true;
                yield return Request.Call(MusicBack(g, MusicState.None, 0));
            }
            g.Screen.CloseFull();
            g.ScreenPalette = SpellBookScreen.NoPalette;
            if (g.PaletteFadesOut > g.PaletteFadesIn) g.PaletteFadesIn = g.PaletteFadesOut;
            yield return Request.Call(GameWorld.Start(g, save));
            g.PendingStoryEvent = 1;      // the first remark, said once
            yield return Request.Call(MenzoMainLoop.Loop(g));
        }

        /// <summary>How long the figurine rests after its scene, in game ticks, and its two numbers: asleep in the pack, awake in the hand.</summary>
        const int FigurineRests = 0x1a5e0;
        public const int Figurine = 0x78, FigurineAwake = 0x79;
        public const string FigurineOwner = "DRIZZT";

        /// <summary>Its owner uses the figurine: its scene, then the awake one lies in the second hand, what that held in the first. Nobody else can.</summary>
        [PortedFrom("menzo-code2", "0x0003b72c")]
        [NotOriginal(NotOriginalKind.Addition, "used from the cursor it wakes there, where the original put it into the second hand, whatever that held")]
        internal static IEnumerable<Request> UseFigurine(GameState g, int member, int hand)
        {
            if (FigurineOwnerIn(g) != member) yield break;
            yield return Request.Call(Play(g, 2));
            if (hand == -1) g.SetHeldItem(FigurineAwake, 0);
            else
            {
                const int first = PartyInventory.SlotHand0, second = first + 1;
                HandUse.ClearHand(g, member, hand);
                if (hand == 0)
                {
                    int kept = PartyInventory.SlotIdentified(g, member, second);
                    PartyInventory.Put(g, member, first, g.Party[member].Items[second], kept);
                }
                PartyInventory.Put(g, member, second, FigurineAwake, 0);
            }
            if (g.Story is MenzoHooks hooks) hooks.FigurineSleepsAt = g.Clock.GameClock + FigurineRests;
        }

        /// <summary>When its time is over the figurine sleeps again, wherever its owner carries it; lying elsewhere, as soon as its owner has it again.</summary>
        [PortedFrom("menzo-code2", "0x00019798")]
        [OriginalBug("DF-E321", "the figurine was sought in its owner's hands only: when it was in neither, whatever the second hand held turned into it, and there were two of them",
                     "session, 22 December 2026: it is sought in all the owner carries and on the cursor, and nothing else changes", "0x00019798")]
        public static void FigurineTires(GameState g)
        {
            if (!(g.Story is MenzoHooks hooks) || hooks.FigurineSleepsAt == 0 || g.Clock.GameClock < hooks.FigurineSleepsAt) return;
            int owner = FigurineOwnerIn(g);
            if (owner < 0) return;
            int slot = Array.IndexOf(g.Party[owner].Items, FigurineAwake);
            if (g.HeldItem == FigurineAwake) g.SetHeldItem(Figurine, 0);
            else if (slot >= 0) PartyInventory.Put(g, owner, slot, Figurine, 0);
            else return;
            hooks.FigurineSleepsAt = 0;
        }
    }
}
