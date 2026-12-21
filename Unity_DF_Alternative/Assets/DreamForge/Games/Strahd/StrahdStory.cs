// SPDX-License-Identifier: GPL-3.0-only
// Strahd's story events (revenloft-re src/game/story/events.c, src/game/script/trigger.c, src/game/story/cine_story.c):
// the party's remarks on places, the elf's vision, Strahd's return, the possession, Irmgarde breaking the wall, and what
// a film does to the game. Lines are said where the rules say them; films play from their files (a placard without one); conversations run through Simulation.Conversation.
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Simulation;
using static DreamForge.Games.StrahdParty;

namespace DreamForge.Games
{
    public static class StrahdStory
    {
        /// <summary>Story condition "any member able to act".</summary>
        const int AnyMember = 33;
        /// <summary>The first line of the remarks in the game's strings.</summary>
        const int RemarkLines = 0x292;

        /// <summary>
        /// Unless one-shot flag <paramref name="once"/> + 0x80 is set (-1: none), the first of up to four (condition, line)
        /// pairs whose condition a member meets says its line (condition 33: a random member able to act); then the
        /// one-shot flag is set.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/story/events.c", "story_party_remark")]
        public static IEnumerable<Request> Remark(GameState g, int once, int cond1, int line1, int cond2 = -1, int line2 = -1, int cond3 = -1, int line3 = -1,
                                  int cond4 = -1, int line4 = -1)
        {
            if (once != -1) once += 0x80;
            if (once == -1 || g.TestQuestFlag(once) == 0)
            {
                int[] conditions = { cond1, cond2, cond3, cond4 }, lines = { line1, line2, line3, line4 };
                for (int k = 0; k < 4; k++)
                {
                    int line = lines[k] + RemarkLines;
                    if (conditions[k] == AnyMember)
                    {
                        int member = RandomAbleMember(g);
                        if (member != -1) yield return Request.Call(Say(g, member, line));      // B080: nobody able, nothing said
                        break;
                    }
                    int found = FindByCondition(g, conditions[k]);
                    if (found == -1) continue;
                    yield return Request.Call(Say(g, found, line));
                    break;
                }
            }
            if (once != -1) g.SetQuestFlag(once);
        }

        /// <summary>
        /// Runs the pending story event and clears it: the party's remarks, the quest flags set before and after them,
        /// the line of Irmgarde (51), the elf's vision (32).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/story/events.c", "story_event_dispatch")]
        [PortedFrom("revenloft-re", "src/game/story/events.c", "story_event_plan")]
        [NotOriginal(NotOriginalKind.Addition, "event 51 without Irmgarde in the party says nothing (the original reads the record before the party's first)")]
        public static IEnumerable<Request> Dispatch(GameState g)
        {
            int e = g.PendingStoryEvent;
            switch (e)
            {
                case 9999: yield return Request.Call(Remark(g, 0, 26, 0, 19, 1, AnyMember, 2)); break;
                case 1: yield return Request.Call(Remark(g, 1, 29, 3, 0, 4, 28, 5, AnyMember, 6)); break;
                case 4:
                    if (!Q(g, 0x84))
                    {
                        yield return Request.Call(Remark(g, 4, AnyMember, 8));
                        yield return Request.Call(Remark(g, -1, AnyMember, 9));
                    }
                    break;
                case 5: yield return Request.Call(Remark(g, 5, 30, 10, AnyMember, 11)); break;
                case 7: yield return Request.Call(Remark(g, -1, 8, 15, 25, 16, AnyMember, 17)); break;
                case 8: yield return Request.Call(Remark(g, 8, 26, 18, 19, 19)); break;
                case 9: yield return Request.Call(Remark(g, 9, AnyMember, 20)); break;
                case 10:
                    if (Q(g, 0x4b)) yield return Request.Call(Remark(g, 10, 26, 21));
                    g.SetQuestFlag(0x8a);
                    break;
                case 12: yield return Request.Call(Remark(g, 12, 27, 26, 0, 26)); break;
                case 13: yield return Request.Call(Remark(g, 13, 29, 27)); break;
                case 14: yield return Request.Call(Remark(g, 14, 29, 28, 27, 28, AnyMember, 29)); break;
                case 15: yield return Request.Call(Remark(g, 15, 10, 30)); break;
                case 16:
                    yield return Request.Call(Remark(g, 16, 27, 31, 0, 31, 26, 33, AnyMember, 32));
                    yield return Request.Call(Remark(g, 17, 28, 34, 19, 35, 21, 36));
                    break;
                case 17:
                case 18:
                    if (!Q(g, 0x92))
                    {
                        yield return Request.Call(Remark(g, 18, AnyMember, 37));
                        if (e != 0x12) yield return Request.Call(Remark(g, -1, AnyMember, 38));
                    }
                    break;
                case 19: yield return Request.Call(Remark(g, 19, 21, 39, AnyMember, 40)); break;
                case 20:
                    g.SetQuestFlag(0x55);
                    if (Q(g, 0x4c) && !Q(g, 0x30)) yield return Request.Call(Remark(g, 20, AnyMember, 41));
                    break;
                case 21: yield return Request.Call(Remark(g, -1, AnyMember, Q(g, 0x49) ? 43 : 42)); break;
                case 22: yield return Request.Call(Remark(g, -1, AnyMember, 44)); break;
                case 23: yield return Request.Call(Remark(g, 23, AnyMember, 45)); break;
                case 24: yield return Request.Call(Remark(g, 24, AnyMember, 46)); break;
                case 25: yield return Request.Call(Remark(g, -1, AnyMember, 47)); break;
                case 26: yield return Request.Call(Remark(g, -1, AnyMember, 48)); break;
                case 28:
                    if (Q(g, 0x4b)) yield return Request.Call(Remark(g, 28, AnyMember, 54));
                    g.SetQuestFlag(0x9c);
                    break;
                case 29: yield return Request.Call(Remark(g, 29, AnyMember, 55)); break;
                case 32: yield return Request.Call(ElfVision(g)); break;
                case 36: yield return Request.Call(Remark(g, 36, 25, 63)); break;
                case 37: yield return Request.Call(Remark(g, 37, 29, 64)); break;
                case 38: yield return Request.Call(Remark(g, 38, AnyMember, 65)); break;
                case 39: yield return Request.Call(Remark(g, 39, AnyMember, 66)); break;
                case 41: yield return Request.Call(Remark(g, 41, AnyMember, Q(g, 0x4d) ? 68 : 69)); break;
                case 42: yield return Request.Call(Remark(g, 42, AnyMember, 70)); break;
                case 43: yield return Request.Call(Remark(g, 43, 34, 71)); break;
                case 44:
                    if (!Q(g, 0xac) && (FindByCondition(g, 0x1b) != -1 || FindByCondition(g, 0) != -1))
                    {
                        yield return Request.Call(Remark(g, 44, 27, 72, 0, 72));
                        yield return Request.Call(Remark(g, -1, AnyMember, 73));
                    }
                    break;
                case 45:
                    yield return Request.Call(Remark(g, 45, AnyMember, 74));
                    yield return Request.Call(Remark(g, -1, AnyMember, 75));
                    break;
                case 46:
                    if (!Q(g, 0x3e)) yield return Request.Call(Remark(g, -1, AnyMember, Q(g, 0x4e) ? 76 : 141));
                    break;
                case 47:
                    if (!Q(g, 0xaf))
                    {
                        yield return Request.Call(Remark(g, 47, AnyMember, 78));
                        yield return Request.Call(Remark(g, -1, AnyMember, RelicsLine(g)));     // the relics are looked for after the first remark
                    }
                    break;
                case 48: yield return Request.Call(Remark(g, 48, AnyMember, 81)); break;
                case 49: yield return Request.Call(Remark(g, 49, AnyMember, 82)); break;
                case 50: yield return Request.Call(Remark(g, 50, 21, 83)); break;
                case 51:
                    int irmgarde = FindNpc(g, "IRMGARDE");
                    if (irmgarde != -1) yield return Request.Call(Say(g, irmgarde, 0x2e6));
                    break;
                case 52: yield return Request.Call(Remark(g, 52, 10, 85)); break;
                case 53: yield return Request.Call(Remark(g, -1, AnyMember, 86)); break;
                case 54: yield return Request.Call(Remark(g, 54, 27, 87, 25, 87, 26, 87)); break;
                case 55: yield return Request.Call(Remark(g, 55, 19, 88)); break;
                case 56:
                    if (Q(g, 0x2b) && !Q(g, 0x4a)) yield return Request.Call(Remark(g, 56, AnyMember, 89));
                    else if (Q(g, 0x4a)) yield return Request.Call(Remark(g, 56, AnyMember, 90));
                    g.SetQuestFlag(0xb8);
                    break;
                case 57: yield return Request.Call(Remark(g, 57, 19, 91)); break;
                case 58: yield return Request.Call(Remark(g, 58, AnyMember, 92)); break;
                case 59: if (Q(g, 0x38)) yield return Request.Call(Remark(g, 59, AnyMember, 93)); break;
                case 60:
                    if (Q(g, 0x4a)) yield return Request.Call(Remark(g, 60, AnyMember, 95));
                    else yield return Request.Call(Remark(g, 60, 30, 94));
                    break;
                case 61:
                    if (Q(g, 0xbd)) break;
                    yield return Request.Call(Remark(g, 61, AnyMember, 96));
                    yield return Request.Call(Remark(g, -1, AnyMember, 137));       // falls into 104
                    break;
                case 104: yield return Request.Call(Remark(g, -1, AnyMember, 137)); break;
                case 62: yield return Request.Call(Remark(g, -1, AnyMember, 97)); break;
                case 63: yield return Request.Call(Remark(g, -1, 30, 98, AnyMember, 98)); break;
                case 64: yield return Request.Call(Remark(g, -1, 30, 99, AnyMember, 99)); break;
                case 65: yield return Request.Call(Remark(g, -1, 30, 100, AnyMember, 100)); break;
                case 66: yield return Request.Call(Remark(g, 66, AnyMember, 101)); break;
                case 67: yield return Request.Call(Remark(g, 67, AnyMember, 102)); break;
                case 68: case 69: case 70: case 71: case 72: yield return Request.Call(Remark(g, e, AnyMember, 103)); break;
                case 73: yield return Request.Call(Remark(g, -1, AnyMember, 104)); break;
                case 74:
                    if (Q(g, 0x9)) g.SetQuestFlag(0xca);
                    else yield return Request.Call(Remark(g, 74, AnyMember, Q(g, 0x50) ? 107 : 106));
                    break;
                case 75: yield return Request.Call(Remark(g, 75, AnyMember, 108)); break;
                case 76: yield return Request.Call(Remark(g, 76, 27, 109, 19, 110, AnyMember, Rnd2(g) + 0x6f)); break;
                case 77: if (Q(g, 0x17)) yield return Request.Call(Remark(g, 77, 27, 113, 0, 113, AnyMember, 114)); break;
                case 78: yield return Request.Call(Remark(g, 78, AnyMember, 115)); break;
                case 79:
                    if (HasItem(g, 0x72)) g.SetQuestFlag(0xcf);
                    else yield return Request.Call(Remark(g, 79, AnyMember, 116));
                    break;
                case 80: if (HasItem(g, 0x72)) yield return Request.Call(Remark(g, 80, AnyMember, 117)); break;
                case 81: if (!Q(g, 0xd1)) yield return Request.Call(Remark(g, -1, AnyMember, 118)); break;
                case 84: if (!Q(g, 0x28)) yield return Request.Call(Remark(g, 84, AnyMember, 124)); break;
                case 85: case 86: case 87: case 88: case 89: case 90: case 91: case 92: case 93:
                    yield return Request.Call(Remark(g, e, AnyMember, e + 40));
                    break;
                case 95: yield return Request.Call(Remark(g, -1, AnyMember, 135)); break;
                case 96: yield return Request.Call(Remark(g, 96, 19, 110, AnyMember, Rnd2(g) + 0x6f)); break;
                case 97: case 98: yield return Request.Call(Remark(g, e, AnyMember, Rnd2(g) + 0x6f)); break;
                case 100: case 101: case 102: case 103: yield return Request.Call(Remark(g, e, AnyMember, e - 78)); break;
                case 105: yield return Request.Call(Remark(g, -1, AnyMember, 143)); break;
                case 106: yield return Request.Call(Remark(g, -1, AnyMember, 144)); break;
                case 107: yield return Request.Call(Remark(g, 107, AnyMember, 145)); break;
            }
            g.PendingStoryEvent = 0;
        }

        static bool Q(GameState g, int flag) => g.TestQuestFlag(flag) != 0;

        /// <summary>A random 0 or 1 (RND(2) of the original).</summary>
        static int Rnd2(GameState g) => g.Random.Next() * 2 >> 15;

        /// <summary>The line of the second remark of event 47: 79 when the party holds the five relics, else 80.</summary>
        [PortedFrom("revenloft-re", "src/game/story/events.c", "story_relics_line")]
        public static int RelicsLine(GameState g) =>
            HasItem(g, 0x74) && HasItem(g, 0x5c) && HasItem(g, 0x76) && HasItem(g, 0x8b) && HasItem(g, 0x77) ? 79 : 80;

        /// <summary>Each elf able to act in turn has a vision with a chance of 1 in 2 (line 0x2cd), until one has it.</summary>
        [PortedFrom("revenloft-re", "src/game/party/move.c", "party_elf_vision")]
        public static IEnumerable<Request> ElfVision(GameState g)
        {
            for (int i = 0; i < 4; i++)
            {
                if ((Status(g, i) & CannotAct) != 0 || g.Party[i].Race != 5) continue;
                if (Dice.Roll(g.Random, 1, 2, 0, 0) == 1)
                {
                    yield return Request.Call(Say(g, i, 0x2cd));
                    break;
                }
            }
        }

        /// <summary>
        /// Strahd's possession: nothing once it is over (quest flag 0x3d); with quest flag 0x20 it ends (conversation 9,
        /// flags 0x3d set and 0x3c cleared, every member loses the possessed and 0x40 bits); else, unless it is active
        /// (0x3c), the first member who is not gone, dead, in state 0x2000 or a companion is possessed (failing that the
        /// first such companion but Irmgarde, Vladislav and Tatian), with conversation 9 and flag 0x3c.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/script/trigger.c", "story_possess_member")]
        [OriginalBug("B202", "with no member to possess the bit was set in a fifth record (the bytes behind the party)", "no member is possessed", "src/game/script/trigger.c:98")]
        [NotOriginal(NotOriginalKind.Placeholder, "the portraits are redrawn with the screens")]
        public static IEnumerable<Request> PossessMember(GameState g)
        {
            if (Q(g, 0x3d)) yield break;
            if (Q(g, 0x20))
            {
                yield return Request.Call(Conversation(g, 9));
                g.SetQuestFlag(0x3d);
                g.ClearQuestFlag(0x3c);
                foreach (var m in g.Party)
                    if (m != null) m.Status &= ~(Possessed | State40);
                yield break;
            }
            if (Q(g, 0x3c)) yield break;
            const int Unfit = Gone | Dead | State2000;
            int member;
            for (member = 0; member < 4; member++)
                if ((Status(g, member) & Unfit) == 0 && (Status(g, member) & Guest) == 0) break;
            if (member == 4)
            {
                for (member = 0; member < 4; member++)
                {
                    if ((Status(g, member) & Unfit) != 0) continue;
                    string name = g.Party[member].Name;
                    if (name != "IRMGARDE" && name != "VLADISLAV" && name != "TATIAN") break;
                }
            }
            yield return Request.Call(Conversation(g, 9));
            if (member < 4) g.Party[member].Status |= Possessed;      // B202
            g.SetQuestFlag(0x3c);
        }

        /// <summary>
        /// Strahd returns: conversation 0x1c, quest flag 0x3a, every Strahd (type 8) of the level present again, and the
        /// view drawn with a world step.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/script/trigger.c", "story_strahd_returns")]
        public static IEnumerable<Request> StrahdReturns(GameState g)
        {
            yield return Request.Call(Conversation(g, 0x1c));
            g.SetQuestFlag(0x3a);
            foreach (var m in g.Here.Monsters)
                if (m.Type == 8) m.Absent = false;
            g.FiguresChanged++;
            yield return Request.Call(StrahdMainLoop.WorldStepAndRender(g));
        }

        /// <summary>
        /// Irmgarde breaks the wall at cell (54, 18) when it stands and she is in the party, alive and not paralysed:
        /// quest flag 0x46, story event 0x33, true. Without her in the party story event 0x4a.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/script/trigger.c", "story_irmgarde_breaks_wall")]
        public static bool IrmgardeBreaksWall(GameState g)
        {
            if (Q(g, 0x46)) return false;
            int member = FindNpc(g, "IRMGARDE");
            if (member == -1)
            {
                g.PendingStoryEvent = 0x4a;
                return false;
            }
            if ((g.Party[member].Status & (Paralysed | Dead)) != 0) return false;
            g.Here.Data.SetWallType(54, 18, 0);
            g.WallsChanged++;
            g.SetQuestFlag(0x46);
            g.PendingStoryEvent = 0x33;
            return true;
        }

        /// <summary>
        /// Film <paramref name="scene"/> (scene 7 only once, quest flag 0x25): scene 2 is the one for the number of members
        /// left (2-5), the ending 10 the one without the living (11) when none is left; then its story effect. The music's
        /// frame of a film (cine_begin, cine_end): before it the music is remembered (group, song, tempo, volume) and faded
        /// out, the prologue's excepted; after it the music fades out again; after a film in the game the remembered music
        /// comes back, faded in once the fade is waited for (not after scenes 2 to 7, which stop it and enter a level with its
        /// own music); after the intro and the prologue only the fade is waited for. The film plays from its file
        /// (<see cref="FilmPlayer"/>); without one a placard stands in. <paramref name="result"/>, when given, gets whether the
        /// film ran and whether Esc ended it (cine_play's return). After the endings (10, 11) the credits follow, even after
        /// Esc, and end the program (cine_story_closed): the rest of cine_end never runs, so the film's music plays on into
        /// them, nothing fades, no effect and no redraw follow, the clock stays held and, after a film, the pointer hidden. Clicks
        /// made during a film are dropped by the redraw after it (view_redraw_screen's ui_click_flush), as in the original.
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/cine/player.c", "cine_play")]
        [PortedFrom("revenloft-re", "src/game/story/cine_story.c", "cine_story_may_play")]
        [PortedFrom("revenloft-re", "src/engine/cine/player.c", "cine_begin")]
        [PortedFrom("revenloft-re", "src/engine/cine/player.c", "cine_end")]
        [PortedFrom("revenloft-re", "src/game/story/cine_story.c", "cine_story_closed")]
        [NotOriginal(NotOriginalKind.Addition, "a scene event for the log")]
        [NotOriginal(NotOriginalKind.Addition, "without the film's file (no CD folder) a placard stands in, where the original ended the program (DF-E147; Thomas, 21.12.2026: \"Tafel wie heute\"), and the credits follow it after the endings")]
        public static IEnumerable<Request> PlayScene(GameState g, int scene, Out<FilmResult> result = null)
        {
            if (scene == 7 && Q(g, 0x25)) yield break;
            if (scene == 2)
            {
                int n = 0;
                for (int k = 0; k < 4; k++)
                    if ((Status(g, k) & Gone) == 0) n++;
                scene += n - 1;
            }
            if (scene == EndingScene)
            {
                int n = 0;
                for (int k = 0; k < 4; k++)
                    if ((Status(g, k) & 0xFFFF) < Dead && (Status(g, k) & Guest) == 0) n++;
                if (n == 0) scene = EndingDeadScene;
            }
            g.Events.Post(GameEventKind.Scene, scene);
            // ==== Stage "sound", area "music in the simulation": the film's frame of the music (begin) ====
            var music = g.Music;
            int group = MusicState.None, song = MusicState.None, tempo = music.Tempo, volume = music.Volume;
            if (scene != PrologueScene)
            {
                song = music.Song;                                                                                  // cine_begin
                group = music.Group;
                tempo = music.Tempo;
                volume = music.Volume;
                MusicPlayer.FadeOut(g, music.FadeTime);
            }
            // ==== Stage "sound", area "music in the simulation": the film's frame of the music (end) ====
            Ticks.Push(g, 0);                                                                                       // cine_begin: the clock held
            bool ending = scene == EndingScene || scene == EndingDeadScene;
            var played = new Out<FilmResult>();
            yield return Request.Call(FilmPlayer.Play(g, scene, played, end: !ending));                             // cine_play_frames, cine_end's own part
            if (played.Value == FilmResult.None) yield return Request.Call(Placard.Show(g, ScenePlacard + scene));
            if (result != null) result.Value = played.Value;
            if (ending)
            {
                yield return Request.Call(StrahdCredits.Run(g));                                                    // cine_story_closed: credits_run, which ends the program
                yield break;
            }
            MusicPlayer.FadeOut(g, music.FadeTime);                                                                 // cine_end
            yield return Request.Call(SceneEffect(g, scene));
            // ==== Stage "sound", area "music in the simulation": the music after the film (begin) ====
            if (scene != IntroScene && scene != PrologueScene)
            {
                if (!SceneEntersOwnMusic(scene))
                {
                    if (music.Group != MusicState.None)
                    {
                        MusicPlayer.FadeOut(g, music.FadeTime);
                        yield return Request.Call(MusicPlayer.WaitFade(g));
                    }
                    if (group != MusicState.None)                                                                   // MUSIC_KEEP_ALL: no music before the film
                    {
                        MusicPlayer.Stop(g);
                        MusicPlayer.SetTempo(g, tempo);
                        MusicPlayer.SetVolume(g, volume);
                        MusicPlayer.PlayFade(g, group, song, music.FadeTime);
                    }
                }
            }
            else if (music.Group != MusicState.None)
            {
                MusicPlayer.FadeOut(g, music.FadeTime);
                yield return Request.Call(MusicPlayer.WaitFade(g));
            }
            // ==== Stage "sound", area "music in the simulation": the music after the film (end) ====
            if (scene != IntroScene && scene != PrologueScene)
            {
                if (played.Value != FilmResult.None) g.Screen.CloseFull();                                          // the film's cleared screen gives way to the play screen
                yield return Request.Call(ViewRedraw.Redraw(g));                                                    // cine_end: the play screen drawn again
            }
            Ticks.Pop(g);
        }

        /// <summary>
        /// Whether film <paramref name="scene"/>'s story effect stopped the music and entered a level with its own (scenes 2 to 7:
        /// cine_story_effect gives MUSIC_SCENE_OWN), so cine_end brings back nothing.
        /// </summary>
        public static bool SceneEntersOwnMusic(int scene) => scene >= 2 && scene <= 7;     // stage "sound", area "music in the simulation"

        /// <summary>The films after which cine_end does not draw the play screen again (CINE_SCENE_INTRO, CINE_SCENE_PROLOGUE).</summary>
        public const int IntroScene = 0, PrologueScene = 12;

        /// <summary>The first words of a film's placard, before its number.</summary>
        public const string ScenePlacard = "Scene ";

        /// <summary>The endings: the party's victory and the victory without the living (cine_begin picks 11 for 10).</summary>
        public const int EndingScene = 10, EndingDeadScene = 11;

        /// <summary>The file of film n, in the CD folder (cine_open_file).</summary>
        public const string FilmFile = "CINE{0:D2}.ANM";

        /// <summary>Conversation <paramref name="number"/> (<see cref="Simulation.Conversation.Start"/>, with an event for the log).</summary>
        [PortedFrom("revenloft-re", "src/game/script/dialogue.c", "dialogue_start_encounter")]
        public static IEnumerable<Request> Conversation(GameState g, int number) => Simulation.Conversation.Start(g, number);

        /// <summary>
        /// What a film does to the game: 1 quest flag 0x2b; 2-5 the party to level 0xc (cell 0x16, 0xd, facing 0); 6 to
        /// level 0xc (0x17, 0x17, facing 0x10e); 7 to level 0xb (2, 0x41, facing 0x10e) with quest flag 0x25, item 0x6e and
        /// the story door gone; 9 the party to cell (0x15, 0x2b), facing 0xb4. Scenes 2 to 7 first wait for the music's fade
        /// and stop it, so the level they enter fades its own music in.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/story/cine_story.c", "cine_story_effect")]
        public static IEnumerable<Request> SceneEffect(GameState g, int scene)
        {
            switch (scene)
            {
                case 1:
                    g.SetQuestFlag(0x2b);
                    break;
                case 2: case 3: case 4: case 5:
                    yield return Request.Call(EndMusic(g));
                    yield return Request.Call(Put(g, 0x16, 0xd, 0, 0xc));
                    break;
                case 6:
                    yield return Request.Call(EndMusic(g));
                    yield return Request.Call(Put(g, 0x17, 0x17, 0x10e, 0xc));
                    break;
                case 7:
                    yield return Request.Call(EndMusic(g));
                    yield return Request.Call(Put(g, 2, 0x41, 0x10e, 0xb));
                    g.SetQuestFlag(0x25);
                    GiveItem(g, 0x6e);
                    RemoveStoryDoor(g);
                    break;
                case 9:
                    g.PartyX = 0x15 << 16 | (g.PartyX & 0xFFFF);
                    g.PartyY = 0x2b << 16 | (g.PartyY & 0xFFFF);
                    g.Facing = 0xb4;
                    break;
            }
        }

        // snd_music_wait_fade, snd_music_stop (stage "sound", area "music in the simulation").
        static IEnumerable<Request> EndMusic(GameState g)
        {
            yield return Request.Call(MusicPlayer.WaitFade(g));
            MusicPlayer.Stop(g);
        }

        static IEnumerable<Request> Put(GameState g, int col, int row, int facing, int level)
        {
            g.PartyX = col << 16 | 0x8000;
            g.PartyY = row << 16 | 0x8000;
            g.Facing = facing;
            yield return Request.Call(LevelEntry.Enter(g, level));
        }

        /// <summary>The story door (fixture type 0x3c at row 0x1f, column 0xd) leaves the level's fixtures.</summary>
        [PortedFrom("revenloft-re", "src/game/story/cine_end.c", "level_remove_story_door")]
        static void RemoveStoryDoor(GameState g)
        {
            var fixtures = g.Here?.Fixtures;
            if (fixtures == null) return;
            for (int i = 0; i < fixtures.Count; i++)
            {
                var f = fixtures[i];
                if (f.Row >> 16 != 0x1f || f.Col >> 16 != 0xd || f.Type != 0x3c) continue;
                fixtures.RemoveAt(i);
                g.FiguresChanged++;
                return;
            }
        }
    }
}
