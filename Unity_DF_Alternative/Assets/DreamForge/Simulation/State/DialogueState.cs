// SPDX-License-Identifier: GPL-3.0-only
// The state of a conversation (revenloft-re src/game/script/dialogue.c, its globals g_dialogue_*, g_handover_*, and
// dlgstate.c's colour map): the loaded script and its program counter, the four answer slots, the five timers, the
// bases, the speaker, the flags of the run, and the INIT entries the conversations count from. The interpreter, the
// conversation screen and the companions read and write it as the original did its globals.
using System;
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Formats;

namespace DreamForge.Simulation
{
    /// <summary>One answer slot: the text id (relative to the text base, <see cref="DialogueState.AnswerEmpty"/> for an unused slot) and the script position its branch starts at (struct dialogue_answer).</summary>
    public struct DialogueAnswer
    {
        public int TextId, Target;
        /// <summary>With answers by condition (<see cref="ScriptForm.AnswersByCondition"/>) <see cref="TextId"/> is only the answer's number: the pairs its text comes from, and the text and the member they last gave.</summary>
        public (int Condition, int Text)[] Pairs;
        public int Text, Speaker;
    }

    /// <summary>What a game's conversations do otherwise than Strahd's Possession's, which the defaults give.</summary>
    public sealed class ConversationRules
    {
        public ScriptForm Script = ScriptForm.Default;
        /// <summary>The volume of a conversation's own music (script op 29).</summary>
        public int MusicVolume = 0x37;
        /// <summary>After a conversation that began in silence and had music of its own the level's music comes (DF-E583); false: that music plays on.</summary>
        public bool LevelMusicAfterSilence;
        /// <summary>A film or scene of script op 36 does not end the conversation.</summary>
        public bool SceneGoesOn;
        /// <summary>Script op 17 shows the whole page once and then only the picture field, not until the menu came up.</summary>
        public bool PageShownOnce;
        /// <summary>The conversations without a screen of their own: their script runs over the play screen up to its menu or its end.</summary>
        public Func<int, bool> OverView = _ => false;
        /// <summary>The conversations after whose end the screen stays dark, because what started them goes on with a screen of its own.</summary>
        public Func<int, bool> StaysDark = _ => false;
        /// <summary>The conversations a right click leaves at the answers; elsewhere it counts as a left one.</summary>
        public Func<int, bool> RightClickLeaves = _ => true;
        /// <summary>Whether a member meets a condition of the scripts.</summary>
        public Func<GameState, Character, int, bool> Holds = (g, c, condition) => DialogueRules.Holds(c, condition);
        /// <summary>
        /// A picture field that opens before the first picture and closes at the end, as large as the first picture is
        /// (<see cref="DialogueState.Field"/>); <see cref="OpenField"/>'s second argument is true when the answers are on the page already. Null: the layout's field.
        /// </summary>
        public Func<GameState, bool, IEnumerable<Request>> OpenField;
        public Func<GameState, IEnumerable<Request>> CloseField;
        /// <summary>"Anyone" is first a member of the player's own who is able, and never one of this people, but for an answer nobody else can give (-1: as in Menzoberranzan).</summary>
        public int SilentRace = -1;
        /// <summary>The pointer shows no held item while a conversation has the screen.</summary>
        public bool HidesHeldItem;
        /// <summary>The companions who will not leave when they are asked (<see cref="IStoryHooks.CompanionAsked"/>).</summary>
        public Func<GameState, int, bool> Refuses = (g, slot) => false;
        /// <summary>The song of a group that op 29 plays.</summary>
        public int MusicSong = MusicPlayer.LevelSong;
        /// <summary>The COLORS entry of the conversation screen, which then comes out of the dark and goes back into it; -1: it shows in the view's palette, without fades.</summary>
        public int Palette = -1;
        /// <summary>The entry of each conversation, where they have their own (<see cref="Palette"/> then only says that there are any).</summary>
        public Func<GameState, int, int> PaletteOf;
        /// <summary>The conversation's text as it goes on, for the game's print button; null: the game has none.</summary>
        public ConversationPrint Print;
    }

    /// <summary>One conversation timer (struct dialogue_timer, script op 15): the script position it runs (-1 unused), its period in ticks and the tick it is due after.</summary>
    public struct DialogueTimer
    {
        public int Script, Period, Due;
    }

    public sealed class DialogueState
    {
        /// <summary>Answer slots, answer text bytes per slot, conversation timers (DIALOGUE_ANSWER_SLOTS, ANSWER_TEXT_SIZE, DIALOGUE_TIMERS).</summary>
        public const int AnswerSlots = 4, AnswerTextSize = 0x100, TimerCount = 5;
        /// <summary>The text id of an unused answer slot; the voice number of a line without a voice (ANSWER_EMPTY, VOICE_NONE).</summary>
        public const int AnswerEmpty = 0xffff, VoiceNone = 0xffff;
        /// <summary>The text colour the selected answer draws in <see cref="HighlightColour"/> (TEXT_REMAP_HIGHLIGHT and its entry in the colour map).</summary>
        public const int TextRemapHighlight = 0x1b, HighlightColour = 0x45;
        /// <summary>What one script instruction returns (STEP_CONTINUE, STEP_RETURN op 7, STEP_MENU op 14, STEP_END op 27 or 36 or the abort flag).</summary>
        public const int StepContinue = 0, StepReturn = 1, StepMenu = 2, StepEnd = 3;
        /// <summary>The rule part of an instruction left it to the caller: nothing done, the program counter unchanged (SCRIPT_OP_UI).</summary>
        public const int ScriptOpUi = -1;

        // The INIT entries the conversations count from; the game fills them (res_load_game_data).
        /// <summary>The RES9 entry the conversation screen's pictures and the scripts count from (gd->res_base_dialogue, INIT entry 15); -1 none.</summary>
        public int ResBase = -1;
        /// <summary>The scripts' offset behind <see cref="ResBase"/>: script n is RES9 entry ResBase + ScriptBase + n (g_dialogue_script_base, INIT entry 17).</summary>
        public int ScriptBase;
        /// <summary>The RES10 entry the voices count from (gd->snd_base_dialogue, INIT entry 16); -1 none.</summary>
        public int VoiceSoundBase = -1;
        /// <summary>The sound effect script op 28 counts from (gd->snd_base_script, INIT entry 13); -1 none.</summary>
        public int ScriptSoundBase = -1;
        /// <summary>The song group script op 29 counts from.</summary>
        public int MusicBase;

        // The conversation running (or the last one).
        /// <summary>How the game's conversations differ; its hooks set it.</summary>
        public ConversationRules Rules = new ConversationRules();
        /// <summary>The conversation's number (g_dialogue_id).</summary>
        public int Id;
        /// <summary>The instructions run in the clock's tick <see cref="StepsTick"/> (a script that runs in a circle, <see cref="Conversation.Step"/>).</summary>
        public int StepsInTick;
        public uint StepsTick;
        /// <summary>The loaded script as its 16-bit words (g_dialogue_script); empty before the first.</summary>
        public ushort[] Script = Array.Empty<ushort>();
        /// <summary>The index of the next script word (g_dialogue_pc).</summary>
        public int Pc;
        /// <summary>The four answer slots (g_dialogue_answers).</summary>
        public readonly DialogueAnswer[] Answers = new DialogueAnswer[AnswerSlots];
        /// <summary>The text of each used answer slot with its [plural|singular] groups resolved (g_dialogue_answer_text), loaded by the rules; an unused slot keeps the text it had ("" before the first).</summary>
        public readonly string[] AnswerTexts = { "", "", "", "" };
        /// <summary>The used answer slots (g_dialogue_answer_count); op 0 sets it, loading the texts counts it.</summary>
        [OriginalBugKept("DF-E18", "found in the fork's port, not in revenloft-re's list; kept (plan of the stage, 17.12.2026): the answer count and the text base are not reset when a conversation starts " +
                                   "(every script sets its text base among its first three instructions)", "src/game/script/dialogue.c:898-904")]
        public int AnswerCount;
        /// <summary>The bases the script's text ids, picture numbers and voice numbers count from (g_dialogue_text_base op 25, g_dialogue_picture_base op 23, g_dialogue_voice_base op 39); the text base is not reset when a conversation starts (DF-E18, kept).</summary>
        public int TextBase, PictureBase, VoiceBase;
        /// <summary>
        /// The party member who spoke the last answer (g_dialogue_speaker): the figure's lines pick their text variant for
        /// this member. Set only when an answer is spoken, never reset when a conversation starts (DF-E17, kept).
        /// </summary>
        [OriginalBugKept("DF-E17", "found in the fork's port, not in revenloft-re's list; kept (plan of the stage, 17.12.2026): the speaker is not reset when a conversation starts, " +
                                   "so its first line picks its variant for the member who answered last in the conversation before (0 after the start)", "src/game/script/dialogue.c:898-904")]
        public int Speaker;
        /// <summary>The conversation ends after the running branch (g_dialogue_done, op 21 and op 36).</summary>
        public bool Done;
        /// <summary>The conversation is broken off (g_dialogue_abort); the original never sets it, it is only reset and tested.</summary>
        public bool Abort;
        /// <summary>The answer menu has been shown in this conversation (g_dialogue_menu_active): op 17 then shows only the picture field.</summary>
        public bool MenuActive;
        /// <summary>A sub-script of op 18 is running (g_dialogue_in_call): op 17 then waits 4 ticks and marks the frame.</summary>
        public bool InCall;
        /// <summary>
        /// The tick of the last frame mark of a sub-script's op 17, 0 none: the original's frame mark stays through the
        /// polls of the line and the menu, the fork's one-tick waits clear the clock's (Ticks.WaitDeadline), so the
        /// conversation keeps its own and op 17 waits from it.
        /// </summary>
        [NotOriginal(NotOriginalKind.Addition, "the conversation's copy of g_frame_mark_tick, which the fork's polls of one tick would clear; set when a conversation starts and at each op 17 in a sub-script")]
        public uint FrameMark;
        /// <summary>The conversation's local flags, flag n in bit n (g_dialogue_local_flags, ops 30 to 34).</summary>
        public int LocalFlags;
        /// <summary>How many conversations have run before this one on the same screen (<see cref="IStoryHooks.NextConversation"/>).</summary>
        public int ChainPlace;
        /// <summary>The pictures op 45 has forbidden, and the one op 35 drew last.</summary>
        public readonly HashSet<int> LeftOut = new HashSet<int>();
        public int LastVariant = -1;
        /// <summary>The picture field of this conversation, where the first picture sets it; empty before that.</summary>
        public ScreenBox Field;
        /// <summary>The five timers (g_dialogue_timers, op 15).</summary>
        public readonly DialogueTimer[] Timers = new DialogueTimer[TimerCount];
        /// <summary>Party members the party panel draws greyed out, 1 each (g_dialogue_member_greyed): the members who do not speak, the members who cannot be dropped.</summary>
        public readonly int[] Greyed = new int[GameState.PartySize];
        /// <summary>The colour map the selected answer's text draws with: the identity but entry <see cref="TextRemapHighlight"/> (dlgs->text_remap); set when a conversation starts.</summary>
        public readonly byte[] TextRemap = new byte[256];

        // The hand-over of a replaced member's items to the companion who takes the slot (g_handover_items, g_handover_ident_bits).
        /// <summary>The replaced member's 21 item slots, -1 empty.</summary>
        public readonly int[] HandoverItems = new int[Character.ItemSlots];
        /// <summary>The replaced member's identified bits, slot k in bit k.</summary>
        public int HandoverIdentified;
        /// <summary>What a spell gave each of these items (<see cref="Character.SlotBonus"/>).</summary>
        public readonly int[] HandoverBonus = new int[Character.ItemSlots];
    }
}
