// SPDX-License-Identifier: GPL-3.0-only
// A conversation from start to end (revenloft-re src/game/script/dialogue.c): one script instruction (script_step, with
// the rule part DialogueRules.RuleOp and what is shown, played, asked or loaded), the timers, the play of the loaded
// script with its answer menu (dialogue_play), a companion joining (party_npc_join) and the whole encounter with its
// start, consequences and the play screen drawn again (dialogue_start_encounter). The screen is DialogueScreen's; the
// game's own numbers come through IStoryHooks.
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Formats;

namespace DreamForge.Simulation
{
    public static class Conversation
    {
        /// <summary>The screen number of a conversation (g_ui_screen 2).</summary>
        public const int ScreenConversation = 2;
        // The sound effects' volume (snd_sfx_play: full).
        const int FullVolume = 0xff;
        /// <summary>The most instructions a script runs within one tick; none of the games comes near it.</summary>
        const int StepsPerTick = 100000;

        /// <summary>The screen's calls back into the interpreter: the timers and a branch run to its stop code.</summary>
        public static DialogueCalls Calls { get; } = new DialogueCalls { RunTimers = RunTimers, RunToStop = RunToStop, CloseMouth = CloseMouth };

        /// <summary>
        /// One instruction at the program counter: the end when the conversation is broken off; else the rule part
        /// (<see cref="DialogueRules.RuleOp"/>), or what is shown, played or asked: 2 the figure's line, 5 a companion
        /// joins, 6 an item given, 40 one taken, 4 an answer's text, 19 and 26 an answer added, 20 one removed, 16, 35, 37
        /// and 38 pictures (35 one of several from the game's random numbers), 17 the picture field shown (in a sub-script
        /// then 4 ticks waited and the frame marked), 18 a sub-script run to its stop code, 28 a sound, 29 music (the fade
        /// waited for, tempo 100, the volume of <see cref="ConversationRules"/>, the group's song 1 faded in), 36 a
        /// film that ends the conversation, where the game does not go on; in the second set (<see cref="ScriptForm"/>) 42 a
        /// remark of the party once per flag, 43 a line of anyone's in the bubble, 44 a sub-script begins. <paramref name="step"/> gets <see cref="DialogueState.StepContinue"/> or the
        /// stop code; an unknown opcode does nothing.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/script/dialogue.c", "script_step")]
        [PortedFrom("menzo-code2", "0x00029b18, 0x00029534")]
        [PortedFrom("prophet-code2", "0x0002e1e4, 0x0002dd3c")]
        [OriginalBug("DF-E524", "of several pictures one was drawn by lot that was not the last one shown, and then another by lot in its place",
                     "the one that was tested is drawn (owner, 22 December 2026)", "0x0002dd3c")]
        [OriginalBug("DF-E19", "found in the fork's port, not in revenloft-re's list: the answer of op 4 was not checked and wrote behind the four slots",
                     "an answer outside 0 to 3 changes nothing", "src/game/script/dialogue.c:602-606")]
        [NotOriginal(NotOriginalKind.Placeholder, "the busy pointer while op 38 draws is the presentation's")]
        [NotOriginal(NotOriginalKind.Addition, "a script that jumps in a circle without waiting is an error after StepsPerTick instructions within one tick, so the presentation can say so; the original ran on for ever")]
        public static IEnumerable<Request> Step(GameState g, Out<int> step)
        {
            var d = g.Dialogue;
            if (d.Abort)
            {
                step.Value = DialogueState.StepEnd;
                yield break;
            }
            if (d.StepsTick != g.Clock.Ticks) (d.StepsTick, d.StepsInTick) = (g.Clock.Ticks, 0);
            if (++d.StepsInTick > StepsPerTick) throw new System.IO.InvalidDataException($"conversation {d.Id}: the script runs in a circle at word {d.Pc}");
            int op = DialogueRules.Next(g);
            yield return Request.Call(DialogueRules.RuleOp(g, op, step));
            if (step.Value != DialogueState.ScriptOpUi) yield break;
            step.Value = DialogueState.StepContinue;
            int word, k;
            switch (op)
            {
                case DialogueScript.SayLine:
                    yield return Request.Call(DialogueScreen.SayLine(g, Calls));
                    break;
                case DialogueScript.NpcJoin:
                    yield return Request.Call(NpcJoin(g));
                    break;
                case DialogueScript.GiveItem:
                    word = DialogueRules.Next(g);
                    g.Story?.GiveItem(word);
                    break;
                case DialogueScript.RemoveItem:
                    word = DialogueRules.Next(g);
                    if (g.Story == null || !g.Story.RemoveScriptItem(word)) PartyInventory.RemoveItem(g, word);
                    break;
                case DialogueScript.SetAnswerText:
                    word = DialogueRules.Next(g);
                    k = DialogueRules.Next(g);
                    if (k >= 0 && k < DialogueState.AnswerSlots) d.Answers[k].TextId = word;      // DF-E19
                    DialogueRules.LoadAnswers(g);
                    break;
                case DialogueScript.AddAnswer: DialogueRules.AddAnswer(g, first: false); break;
                case DialogueScript.AddAnswerFirst: DialogueRules.AddAnswer(g, first: true); break;
                case DialogueScript.RemoveAnswer: DialogueRules.RemoveAnswer(g); break;
                case DialogueScript.DrawPicture:
                    DialogueScreen.DrawPicture(g, DialogueRules.Word(g, d.Pc), DialogueRules.Word(g, d.Pc + 1), DialogueRules.Word(g, d.Pc + 2));
                    d.Pc += 3;
                    break;
                case DialogueScript.DrawPictureStrips:
                    DialogueScreen.DrawPictureClipped(g, DialogueRules.Word(g, d.Pc), DialogueRules.Word(g, d.Pc + 1), DialogueRules.Word(g, d.Pc + 2));
                    d.Pc += 3;
                    break;
                case DialogueScript.DrawPictureMirror:
                    DialogueScreen.DrawPictureMirrored(g, DialogueRules.Word(g, d.Pc), DialogueRules.Word(g, d.Pc + 1), DialogueRules.Word(g, d.Pc + 2));
                    d.Pc += 3;
                    break;
                case DialogueScript.DrawPictureRandom:
                    int variants = DialogueRules.Word(g, d.Pc + 1), variant;
                    do variant = (int)((uint)(variants * g.Random.Next()) >> 15);      // RND(n)
                    while (d.Rules.Script.StoryOps && variants > 1 && variant == d.LastVariant);
                    if (variants > 1) d.LastVariant = variant;
                    DialogueScreen.DrawPicture(g, DialogueRules.Word(g, d.Pc) + variant, DialogueRules.Word(g, d.Pc + 2), DialogueRules.Word(g, d.Pc + 3));
                    d.Pc += 4;
                    break;
                case DialogueScript.ShowFrame:
                    if (d.Rules.OpenField != null && !d.MenuActive)
                    {
                        yield return Request.Call(d.Rules.OpenField(g, false));
                        d.MenuActive = true;
                    }
                    else DialogueScreen.ShowFrame(g);
                    if (d.InCall)
                    {

                        g.Clock.FrameMark = d.FrameMark;       // the original's mark, which the polls between did not clear
                        yield return Request.Frame(4);         // clock_wait_ticks(4, 0): 4 ticks from the mark
                        Ticks.FrameMark(g);
                        d.FrameMark = g.Clock.FrameMark;
                    }
                    break;
                case DialogueScript.Call:
                    k = DialogueRules.Next(g);
                    yield return Request.Call(SubScript(g, k));
                    break;
                case DialogueScript.PlaySound:
                    word = DialogueRules.Next(g);
                    if (g.Story == null || g.Story.ScriptSoundPlays(word)) SoundQueue.Play(g, d.ScriptSoundBase + word);
                    break;
                case DialogueScript.PlayMusic:
                    if (g.Story == null || !g.Story.ConversationSkipsMusic(d.Id))
                    {
                        yield return Request.Call(MusicPlayer.WaitFade(g));                                          // snd_music_wait_fade
                        MusicPlayer.SetTempo(g, 100);
                        MusicPlayer.SetVolume(g, d.Rules.MusicVolume);
                        MusicPlayer.PlayFade(g, d.MusicBase + DialogueRules.Next(g), d.Rules.MusicSong, g.Music.FadeTime);
                    }
                    else d.Pc++;
                    break;
                case DialogueScript.PlayCine:
                    word = DialogueRules.Next(g);
                    if (d.Rules.SceneGoesOn)
                    {
                        if (g.Story != null) yield return Request.Call(g.Story.PlayScene(word));
                        break;
                    }
                    g.Screen.Pages.Close();          // cine_begin and cine_end clear both pages: the conversation screen is gone
                    if (g.Story != null) yield return Request.Call(g.Story.PlayScene(word));
                    d.Done = true;
                    step.Value = DialogueState.StepEnd;
                    break;
                case DialogueScript.Remark when d.Rules.Script.AnswersByCondition:
                    word = DialogueRules.Next(g);
                    var (who, line) = DialogueRules.Choose(g, DialogueRules.ReadPairs(g));
                    if (who != -1 && (word == DialogueScript.NoTarget || g.TestQuestFlag(word) == 0)) yield return Request.Call(PartySay.Say(g, who, line + d.TextBase));
                    if (word != DialogueScript.NoTarget) g.SetQuestFlag(word);
                    break;
                case DialogueScript.SayAs when d.Rules.Script.AnswersByCondition:
                    int voice = DialogueRules.Next(g);
                    word = DialogueRules.Next(g);
                    yield return Request.Call(PartySay.Say(g, word, DialogueRules.Next(g) + d.TextBase, voice == DialogueState.VoiceNone ? 0 : voice + d.VoiceBase));
                    break;
                case DialogueScript.MarkCall when d.Rules.Script.AnswersByCondition: d.InCall = true; break;
                default:
                    if (d.Rules.Script.StoryOps && g.Story != null) yield return Request.Call(g.Story.ScriptOp(op, new Out<int>()));
                    break;
            }
        }

        /// <summary>Runs instructions until one returns a stop code (while (!script_step())).</summary>
        [PortedFrom("revenloft-re", "src/game/script/dialogue.c", "dialogue_answer_menu")]
        [PortedFrom("revenloft-re", "src/game/script/dialogue.c", "script_step")]
        [PortedFrom("revenloft-re", "src/game/script/dialogue.c", "dialogue_run_timers")]
        public static IEnumerable<Request> RunToStop(GameState g)
        {
            var step = new Out<int>();
            do yield return Request.Call(Step(g, step));
            while (step.Value == DialogueState.StepContinue);
        }

        // Script op 18: the sub-script at `pc` to its stop code, then on behind the call.
        static IEnumerable<Request> SubScript(GameState g, int pc)
        {
            var d = g.Dialogue;
            int returnPc = d.Pc;
            d.InCall = true;
            d.Pc = pc;
            yield return Request.Call(RunToStop(g));
            d.InCall = false;
            d.Pc = returnPc;
        }

        /// <summary>
        /// The figure whose line still stands shuts its mouth: the sub-script the script calls for that behind the line
        /// (<see cref="MouthShut"/>) runs now, and the script goes on behind the call. Where something else comes first (a
        /// further line of the same figure), the call stays to come, and <paramref name="open"/> gets the local flags that
        /// let the mouth move, to be set again when the line goes. A script without such a call changes nothing.
        /// </summary>
        [NotOriginal(NotOriginalKind.Addition, "Thomas, 25.12.2026: in a German line that outlasts its English voice the mouth stops with the voice; the original's lines end with it")]
        public static IEnumerable<Request> CloseMouth(GameState g, Out<int> open)
        {
            var d = g.Dialogue;
            int shut = MouthShut(d), flags = d.LocalFlags;
            if (shut < 0) yield break;
            bool inCall = d.InCall, next = DialogueRules.Word(g, d.Pc) == DialogueScript.Call && DialogueRules.Word(g, d.Pc + 1) == shut;
            yield return Request.Call(SubScript(g, shut));
            d.InCall = inCall;
            if (next) d.Pc += 2;
            else open.Value = flags & ~d.LocalFlags;
        }

        // The next sub-script called, from the program counter on and then from the start, that begins by taking back a local
        // flag that is set: the one the mouth's timer asks for. -1 for none.
        static int MouthShut(DialogueState d)
        {
            foreach (int from in new[] { d.Pc, 0 })
                for (int pc = from, words; (words = DialogueScript.Length(d.Script, pc, d.Rules.Script)) > 0; pc += words)
                {
                    int sub = d.Script[pc] == DialogueScript.Call ? d.Script[pc + 1] : -1;
                    if (sub >= 0 && sub + 1 < d.Script.Length && d.Script[sub] == DialogueScript.ClearLocal
                        && (d.LocalFlags & DialogueRules.LocalBit(d.Script[sub + 1])) != 0) return sub;
                }
            return -1;
        }

        /// <summary>
        /// Every timer whose due tick has passed runs its script to a stop code, the program counter kept, and is due
        /// its period after now.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/script/dialogue.c", "dialogue_run_timers")]
        public static IEnumerable<Request> RunTimers(GameState g)
        {
            var d = g.Dialogue;
            for (int k = 0; k < DialogueState.TimerCount; k++)
            {
                if (d.Timers[k].Script == -1 || g.Clock.Ticks <= unchecked((uint)d.Timers[k].Due)) continue;
                int saved = d.Pc;
                bool inCall = d.InCall;
                uint began = g.Clock.Ticks;
                d.Pc = d.Timers[k].Script;
                yield return Request.Call(RunToStop(g));
                d.Pc = saved;
                if (d.Rules.Script.AnswersByCondition) d.InCall = inCall;       // menzo-code2 0x0002a6a8
                d.Timers[k].Due = unchecked((int)(d.Rules.Script.StoryOps ? began : g.Clock.Ticks) + d.Timers[k].Period);      // prophet-code2 0x0002ee80: from its start
            }
        }

        /// <summary>
        /// Plays the loaded script from word 0 to the menu (op 14) or the end; at the menu the picture field's corners
        /// and the answer menu, then the rest of the script from behind op 14 to the end (a further op 14 is passed over);
        /// last what the game does after it (<see cref="IStoryHooks.ConversationPlayed"/>).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/script/dialogue.c", "dialogue_play")]
        public static IEnumerable<Request> Play(GameState g)
        {
            var d = g.Dialogue;
            var step = new Out<int>();
            d.Pc = 0;
            do yield return Request.Call(Step(g, step));
            while (step.Value != DialogueState.StepMenu && step.Value != DialogueState.StepEnd);
            if (step.Value != DialogueState.StepEnd && !(d.Done && d.Rules.Script.AnswersByCondition) && !d.Rules.OverView(d.Id))
            {
                int saved = d.Pc;
                DialogueScreen.DrawFrameCorners(g);
                yield return Request.Call(DialogueScreen.AnswerMenu(g, Calls));
                d.Pc = saved;
                do yield return Request.Call(Step(g, step));
                while (step.Value != DialogueState.StepEnd);
            }
            if (d.Rules.CloseField != null && !d.Rules.OverView(d.Id)) yield return Request.Call(d.Rules.CloseField(g));
            if (g.Story != null) yield return Request.Call(g.Story.ConversationPlayed(d.Id));
        }

        /// <summary>
        /// Script op 5: the companion of the next script word joins in the first empty slot; with the party full the player
        /// chooses whom it replaces (<see cref="DialogueScreen.ChooseMemberToDrop"/>, which hands the chosen member's items
        /// over), the companion takes that slot, and the replaced member's open spell panel closes. With nobody to choose the companion does not join and its word is
        /// passed over (DF-E16).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/script/dialogue.c", "party_npc_join")]
        [OriginalBug("DF-E16", "found in the fork's port, not in revenloft-re's list: with the party full and nobody to choose (only living members of the party, the possessed or state 0x40) the choice waited for ever",
                     "Thomas, 17.12.2026: the companion does not join; its template word is passed over and the conversation goes on", "src/game/script/dialogue.c:366-380")]
        public static IEnumerable<Request> NpcJoin(GameState g)
        {
            if (Companions.JoinFreeSlot(g)) yield break;
            var chosen = new Out<int>();
            yield return Request.Call(DialogueScreen.ChooseMemberToDrop(g, chosen));
            if (chosen.Value < 0)
            {
                g.Dialogue.Pc++;      // DF-E16: the template word
                yield break;
            }
            yield return Request.Call(Companions.Replace(g, chosen.Value));
            SpellPanels.CloseFor(g, chosen.Value);
        }

        // A conversation in a row knows by its local flags how many went before it.
        static int ChainFlag(DialogueState d) => d.ChainPlace > 0 ? 1 << d.ChainPlace + 15 : 0;

        // What each conversation begins with, also one that follows another on the same screen.
        static void Reset(DialogueState d)
        {
            d.Done = false;
            d.PictureBase = 0;
            d.VoiceBase = 0;
            d.MenuActive = false;
            d.InCall = false;
            d.LastVariant = 0;
            d.Field = default;
            for (int k = 0; k < DialogueState.TimerCount; k++) d.Timers[k].Script = -1;
            for (int k = 0; k < DialogueState.AnswerSlots; k++) d.Answers[k].TextId = DialogueState.AnswerEmpty;
        }

        /// <summary>
        /// Conversation <paramref name="encounter"/>, and those that follow it on its screen (<see cref="IStoryHooks.NextConversation"/>): the music remembered (group, song, volume, tempo) and faded out (not
        /// for the game's conversations that keep it),
        /// the world stopped and the game clock held; the run's state reset (flags, picture and voice bases, menu, call,
        /// local flags, timers, the highlight colour map, the answers; the text base, the answer count and the speaker are
        /// not, DF-E17, DF-E18); the conversation screen opened with its background and party panel, the script loaded and
        /// played (<see cref="Play"/>); then the game's consequences (<see cref="IStoryHooks.ConversationEnded"/>), the music
        /// back (faded out, the fade waited for, its volume and tempo, faded in; not when there was none or the consequences
        /// say so), the screen closed and the play screen drawn again while the world still stands, the clicks dropped, the
        /// world, the screen and the clock as before.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/script/dialogue.c", "dialogue_start_encounter")]
        [PortedFrom("menzo-code2", "0x0002ab28, 0x0002aa40")]
        [PortedFrom("prophet-code2", "0x0002f50c")]
        [OriginalBug("DF-E523", "in a row of figures who speak by turns each one's colours were loaded, but only the first one's shown",
                     "each figure shows in its own (owner, 22 December 2026)", "0x0002f43c, 0x0002f50c")]
        [OriginalBug("DF-E583", "in Menzoberranzan and Stone Prophet the music of a conversation that began in silence played on in the level afterwards, and all music stayed at the conversation's lower volume",
                     "the level's music comes at its own volume (Thomas, 23 December 2026)", "0x0002ab28; prophet-code2 0x0002f50c")]
        [NotOriginal(NotOriginalKind.Addition, "the conversation screen closes when its script has run, before the consequences, so a level entry's redraw and the redraw at the end show the play screen; " +
                                               "the Conversation event for the log")]
        public static IEnumerable<Request> Start(GameState g, int encounter, int chainPlace = 0)
        {
            var d = g.Dialogue;
            bool ownScreen = !d.Rules.OverView(encounter);
            bool keepsMusic = !ownScreen || g.Story != null && g.Story.ConversationKeepsMusic(encounter);
            g.Events.Post(GameEventKind.Conversation, encounter);
            var music = g.Music;
            int musicGroup = music.Group, musicSong = music.Song, musicVolume = music.Volume, musicTempo = music.Tempo;
            if (!keepsMusic) MusicPlayer.FadeOut(g, music.FadeTime);
            int savedWorld = g.WorldActive;
            g.WorldActive = 0;
            var flagsAtStart = (uint[])g.QuestFlags.Clone();
            Ticks.Push(g, 0);
            d.ChainPlace = chainPlace;
            d.LocalFlags = ChainFlag(d);
            d.Abort = false;
            d.LeftOut.Clear();
            Reset(d);
            int savedScreen = g.UiScreen;
            g.UiScreen = ScreenConversation;
            g.Input.MovePanelActive = 0;
            g.Input.ViewZoneActive = 0;
            for (int k = 0; k < d.TextRemap.Length; k++) d.TextRemap[k] = (byte)k;
            d.TextRemap[g.DialogueLayout?.TextColour ?? DialogueState.TextRemapHighlight] = g.DialogueLayout?.HighlightColour ?? DialogueState.HighlightColour;
            d.FrameMark = g.Clock.FrameMark;
            d.Id = encounter;
            DialogueRules.LoadScript(g, encounter);
            bool fades = ownScreen && d.Rules.Palette >= 0;
            if (fades)
            {
                g.PaletteFadesOut = System.Math.Max(g.PaletteFadesOut, g.PaletteFadesIn) + 1;       // the credits leave the fades in one ahead (TitleScreen.ShowPalette)
                yield return Request.Frame(TitleScreen.FadeTicks);
                g.ScreenPalette = d.Rules.PaletteOf?.Invoke(g, encounter) ?? d.Rules.Palette;
                g.ScreenPaletteDimmed = false;
            }
            if (ownScreen)
            {
                g.Screen.Pages.Open();
                if (g.DialogueLayout != null) DialogueScreen.DrawBackground(g);
            }
            yield return Request.Call(Play(g));
            for (int next; ownScreen && (next = g.Story?.NextConversation(encounter) ?? -1) >= 0;)
            {
                encounter = next;
                g.Events.Post(GameEventKind.Conversation, encounter);
                Reset(d);
                d.LocalFlags = ChainFlag(d);
                d.Id = encounter;
                DialogueRules.LoadScript(g, encounter);
                if (fades) g.ScreenPalette = d.Rules.PaletteOf?.Invoke(g, encounter) ?? d.Rules.Palette;      // DF-E523
                WorldClicks.Flush(g);
                if (g.DialogueLayout != null) DialogueScreen.DrawBackground(g);
                yield return Request.Call(Play(g));
            }
            if (fades)
            {
                if (g.PaletteFadesOut == g.PaletteFadesIn) g.PaletteFadesOut++;
                yield return Request.Frame(TitleScreen.FadeTicks);
                g.ScreenPalette = SpellBookScreen.NoPalette;
            }
            if (ownScreen) g.Screen.Pages.Close();       // what follows draws the play screen over the pages (a level entry's redraw, the redraw below)
            var musicBack = new Out<int> { Value = 1 };
            if (g.Story != null) yield return Request.Call(g.Story.ConversationEnded(encounter, flagsAtStart, musicBack));
            if (d.Rules.LevelMusicAfterSilence && musicSong == MusicState.None && music.Song != MusicState.None && g.Here != null)
            {
                (musicGroup, musicSong) = LevelEntry.PlaceMusic(g);
            }
            if (!keepsMusic && musicBack.Value != 0 && musicGroup != MusicState.None && musicSong != MusicState.None)
            {
                MusicPlayer.FadeOut(g, music.FadeTime);
                yield return Request.Call(MusicPlayer.WaitFade(g));
                MusicPlayer.SetVolume(g, musicVolume);
                MusicPlayer.SetTempo(g, musicTempo);
                MusicPlayer.PlayFade(g, musicGroup, musicSong, music.FadeTime);
            }
            else if (d.Rules.LevelMusicAfterSilence && !keepsMusic && music.Song == MusicState.None)       // the music is switched off
            {
                MusicPlayer.SetVolume(g, musicVolume);
                MusicPlayer.SetTempo(g, musicTempo);
            }
            if (!d.Rules.StaysDark(encounter))
            {
                yield return Request.Call(ViewRedraw.Redraw(g));      // still with the world stopped (dialogue.c:945 before :947)
                if (fades) g.PaletteFadesIn = g.PaletteFadesOut;
            }
            WorldClicks.Flush(g);
            g.WorldActive = savedWorld;
            g.UiScreen = savedScreen;
            Ticks.Pop(g);
        }
    }
}
