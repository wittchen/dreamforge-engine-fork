// SPDX-License-Identifier: GPL-3.0-only
// The rule part of the conversation interpreter (revenloft-re src/game/script/dialogue.c): loading a script, the text
// variant of the figure's line for the speaker, the answer slots and their texts, and script_dialogue_op, the opcodes
// that change only the conversation's and the game's state. What is drawn, shown, played or waited for (script_step's
// other opcodes, the menu, the screen) is the caller's. The game's own numbers come through IStoryHooks.
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Formats;

namespace DreamForge.Simulation
{
    public static class DialogueRules
    {
        // Character codes (revenloft-re include/codes.h ALIGN_*, ABIL_*, RACE_*, CLASS_*, SEX_*).
        const int AlignLG = 0, AlignLN = 1, AlignNG = 2, AlignTN = 3, AlignCG = 4, AlignCN = 5;
        const int AbilStr = 0, AbilDex = 1, AbilCon = 2, AbilInt = 3, AbilWis = 4, AbilCha = 5;
        const int RaceHuman = 0, RaceHalfElf = 1, RaceHalfling = 2, RaceGnome = 3, RaceDwarf = 4, RaceElf = 5;
        const int ClassFighter = 0, ClassPaladin = 1, ClassRanger = 2, ClassCleric = 3, ClassMage = 4, ClassThief = 5;
        const int SexMale = 0, SexFemale = 1;

        /// <summary>
        /// Script word <paramref name="pc"/>; a word outside the loaded script reads 27, the end, so an empty or cut
        /// script ends instead of running on.
        /// </summary>
        [OriginalBug("DF-E19", "found in the fork's port, not in revenloft-re's list: no operand is checked; a script position behind the script read what an earlier script left in the buffer, or behind the buffer",
                     "a word outside the script reads opcode 27, the end", "src/game/script/dialogue.c:58")]
        public static int Word(GameState g, int pc)
        {
            var s = g.Dialogue.Script;
            return pc >= 0 && pc < s.Length ? s[pc] : DialogueScript.End;
        }

        /// <summary>The script word at the program counter, the counter moved past it (NEXT_WORD).</summary>
        public static int Next(GameState g) => Word(g, g.Dialogue.Pc++);

        /// <summary>
        /// Loads script <paramref name="script"/> (RES9 entry <see cref="DialogueState.ResBase"/> +
        /// <paramref name="script"/> + <see cref="DialogueState.ScriptBase"/>, through <see cref="GameState.DialogueSource"/>)
        /// and sets the program counter to 0; an empty script when the game gives none.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/script/dialogue.c", "dialogue_load_script")]
        public static void LoadScript(GameState g, int script)
        {
            var d = g.Dialogue;
            d.Script = g.DialogueSource?.Invoke(d.ResBase + script + d.ScriptBase) ?? System.Array.Empty<ushort>();
            d.Pc = 0;
        }

        /// <summary>
        /// Evaluates the condition list at the program counter against the speaker (<see cref="DialogueState.Speaker"/>):
        /// pairs (condition, text id) up to the condition 0x21 with the default text id. The first pair whose condition
        /// holds gives the text id, otherwise the default; the program counter ends behind the list. Conditions: 0-5
        /// alignment LG, NG, CG, LN, TN, CN; 6-17 charisma, strength, intelligence, dexterity, constitution, wisdom above 16
        /// or below 10; 0x12-0x17 human, elf, half-elf, dwarf, gnome, halfling; 0x18 elf, dwarf, gnome or halfling;
        /// 0x19-0x1e fighter, ranger, paladin, mage, cleric, thief in any class slot; 0x1f male, 0x20 female.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/script/dialogue.c", "dialogue_select_variant")]
        [OriginalBug("B066", "condition 0x12 (human) was tested twice; the second test changed nothing", "it is tested once", "src/game/script/dialogue.c:175")]
        public static int SelectVariant(GameState g)
        {
            var d = g.Dialogue;
            var m = d.Speaker >= 0 && d.Speaker < GameState.PartySize ? g.Party[d.Speaker] : null;
            bool found = false;
            int target = 0;
            for (;; d.Pc += 2)
            {
                int condition = Word(g, d.Pc);
                if (condition == DialogueScript.ConditionEnd || d.Pc >= d.Script.Length) break;     // DF-E19: the list ends with the script
                if (!found && m != null && Holds(m, condition))
                {
                    found = true;
                    target = Word(g, d.Pc + 1);
                }
            }
            if (!found) target = Word(g, d.Pc + 1);
            d.Pc += 2;
            return target;
        }

        static bool HasClass(Character m, int cls) => m.ClassIds[0] == cls || m.ClassIds[1] == cls || m.ClassIds[2] == cls;

        /// <summary>Whether <paramref name="m"/> meets <paramref name="condition"/> (<see cref="SelectVariant"/>).</summary>
        public static bool Holds(Character m, int condition)
        {
            switch (condition)
            {
                case 0: return m.Alignment == AlignLG;
                case 1: return m.Alignment == AlignNG;
                case 2: return m.Alignment == AlignCG;
                case 3: return m.Alignment == AlignLN;
                case 4: return m.Alignment == AlignTN;
                case 5: return m.Alignment == AlignCN;
                case 6: return m.Ability[AbilCha] > 0x10;
                case 7: return m.Ability[AbilCha] < 10;
                case 8: return m.Ability[AbilStr] > 0x10;
                case 9: return m.Ability[AbilStr] < 10;
                case 0xa: return m.Ability[AbilInt] > 0x10;
                case 0xb: return m.Ability[AbilInt] < 10;
                case 0xc: return m.Ability[AbilDex] > 0x10;
                case 0xd: return m.Ability[AbilDex] < 10;
                case 0xe: return m.Ability[AbilCon] > 0x10;
                case 0xf: return m.Ability[AbilCon] < 10;
                case 0x10: return m.Ability[AbilWis] > 0x10;
                case 0x11: return m.Ability[AbilWis] < 10;
                case 0x12: return m.Race == RaceHuman;
                case 0x13: return m.Race == RaceElf;
                case 0x14: return m.Race == RaceHalfElf;
                case 0x15: return m.Race == RaceDwarf;
                case 0x16: return m.Race == RaceGnome;
                case 0x17: return m.Race == RaceHalfling;
                case 0x18: return m.Race == RaceElf || m.Race == RaceDwarf || m.Race == RaceGnome || m.Race == RaceHalfling;
                case 0x19: return HasClass(m, ClassFighter);
                case 0x1a: return HasClass(m, ClassRanger);
                case 0x1b: return HasClass(m, ClassPaladin);
                case 0x1c: return HasClass(m, ClassMage);
                case 0x1d: return HasClass(m, ClassCleric);
                case 0x1e: return HasClass(m, ClassThief);
                case 0x1f: return m.Sex == SexMale;
                case 0x20: return m.Sex == SexFemale;
                default: return false;
            }
        }

        /// <summary>
        /// The text of each used answer slot (text id + text base, from the game's strings) with its [plural|singular]
        /// groups resolved into <see cref="DialogueState.AnswerTexts"/>; the used slots counted into
        /// <see cref="DialogueState.AnswerCount"/>. An unused slot keeps the text it had.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/script/dialogue.c", "dialogue_load_answers")]
        public static void LoadAnswers(GameState g)
        {
            var d = g.Dialogue;
            d.AnswerCount = 0;
            for (int k = 0; k < DialogueState.AnswerSlots; k++)
            {
                if (d.Answers[k].TextId == DialogueState.AnswerEmpty) continue;
                d.AnswerCount++;
                if (d.Rules.Script.AnswersByCondition) ChooseText(g, k);
                int text = d.Rules.Script.AnswersByCondition ? d.Answers[k].Text : d.Answers[k].TextId;
                d.AnswerTexts[k] = PartySay.ExpandAlternatives(g, g.Art?.Text(text + d.TextBase) ?? "");
            }
        }

        /// <summary>
        /// The text of answer <paramref name="slot"/> and who says it, chosen anew each time the answers are loaded, unless
        /// the game gives a speaker of its own (<see cref="IStoryHooks.AnswerSpeaker"/>).
        /// </summary>
        [PortedFrom("menzo-code2", "0x00028574")]
        static void ChooseText(GameState g, int slot)
        {
            ref var a = ref g.Dialogue.Answers[slot];
            int own = g.Story?.AnswerSpeaker(g.Dialogue.Id, a.Text) ?? -1;
            if (own != -1) a.Speaker = own;
            else (a.Speaker, a.Text) = Choose(g, a.Pairs);
        }

        /// <summary>
        /// The first of <paramref name="pairs"/> whose condition a member able to act meets, and that member; for condition
        /// 0x21 a member by chance (<see cref="PartySay.RandomSpeaker"/>). With nobody able the last text and -1.
        /// </summary>
        [PortedFrom("menzo-code2", "0x000280fc")]
        [NotOriginal(NotOriginalKind.Addition, "with nobody able to act, or no condition met and none for all, the last text and nobody; the original took what lay on its stack")]
        public static (int Speaker, int Text) Choose(GameState g, (int Condition, int Text)[] pairs)
        {
            foreach (var (condition, text) in pairs)
            {
                if (condition == g.Dialogue.Rules.Script.ConditionEnd)
                {
                    int speaker = PartySay.RandomSpeaker(g, answer: true);
                    if (speaker != -1) return (speaker, text);
                    continue;
                }
                for (int m = 0; m < GameState.PartySize; m++)
                    if (PartySay.CanSpeak(g, m) && g.Dialogue.Rules.Holds(g, g.Party[m], condition)) return (m, text);
            }
            return (-1, pairs.Length > 0 ? pairs[pairs.Length - 1].Text : 0);
        }

        /// <summary>The (condition, text) pairs at the program counter, up to that of condition 0x21 or <see cref="DialogueScript.MaxPairs"/> of them.</summary>
        [PortedFrom("menzo-code2", "0x00029610, 0x00029534")]
        public static (int Condition, int Text)[] ReadPairs(GameState g)
        {
            var pairs = new List<(int, int)>();
            while (pairs.Count < DialogueScript.MaxPairs)
            {
                int condition = Next(g);
                pairs.Add((condition, Next(g)));
                if (condition == g.Dialogue.Rules.Script.ConditionEnd) break;
            }
            return pairs.ToArray();
        }

        /// <summary>
        /// Ops 19 and 26 with answers by condition: an answer that is there already stays where it is; a new one goes into
        /// the first free slot or in front, the others moving down and the fourth dropping out.
        /// </summary>
        [PortedFrom("menzo-code2", "0x00029610")]
        [OriginalBug("DF-E401", "with four answers there, a fifth of op 19 was written behind the table, over the script's position and the text base",
                     "it is read and left out, as an answer too many (session, confirmed by the owner, 22 December 2026; no script adds a fifth)", "0x00029610")]
        static void AddConditional(GameState g, bool first)
        {
            var a = g.Dialogue.Answers;
            int target = Next(g), number = Next(g);
            var pairs = ReadPairs(g);
            int free = System.Array.FindIndex(a, x => x.TextId == DialogueState.AnswerEmpty);
            for (int k = 0; k < (free < 0 ? a.Length : free); k++)
                if (a[k].TextId == number) return;
            if (first)
            {
                for (int k = a.Length - 1; k > 0; k--) a[k] = a[k - 1];
                free = 0;
            }
            if (free >= 0) a[free] = new DialogueAnswer { TextId = number, Target = target, Pairs = pairs, Text = -1 };
            LoadAnswers(g);
        }

        /// <summary>
        /// Ops 19 and 26: an answer (text id, script position) from the next two words into the first free slot
        /// (<paramref name="first"/> false; with no slot free nothing is read) or in front, the others moving down and the
        /// fourth dropping out; then the texts are loaded again.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/script/dialogue.c", "dialogue_add_answer")]
        [OriginalBugKept("DF-E21", "found in the fork's port, not in revenloft-re's list; kept as the original, the owner's decision of 18 December 2026: op 19 with all four slots used reads neither of its two operands, " +
                                   "so they run as the next instructions (the scripts never fill four slots before an op 19)", "src/game/script/dialogue.c:481-487")]
        public static void AddAnswer(GameState g, bool first)
        {
            var d = g.Dialogue;
            if (d.Rules.Script.AnswersByCondition)
            {
                AddConditional(g, first);
                return;
            }
            if (!first)
            {
                for (int k = 0; k < DialogueState.AnswerSlots; k++)
                {
                    if (d.Answers[k].TextId != DialogueState.AnswerEmpty) continue;
                    d.Answers[k].TextId = Next(g);
                    d.Answers[k].Target = Next(g);
                    break;
                }
            }
            else
            {
                for (int k = DialogueState.AnswerSlots - 1; k > 0; k--) d.Answers[k] = d.Answers[k - 1];
                d.Answers[0].TextId = Next(g);
                d.Answers[0].Target = Next(g);
            }
            LoadAnswers(g);
        }

        /// <summary>
        /// Op 20: the answer whose text id is the next word is removed, the later slots move up, the last becomes empty
        /// and the count one less; then the texts are loaded again.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/script/dialogue.c", "dialogue_remove_answer")]
        public static void RemoveAnswer(GameState g)
        {
            var d = g.Dialogue;
            int removed = Next(g);
            for (int k = 0; k < DialogueState.AnswerSlots; k++)
            {
                if (d.Answers[k].TextId != removed) continue;
                for (int j = k; j < DialogueState.AnswerSlots - 1; j++) d.Answers[j] = d.Answers[j + 1];
                d.Answers[DialogueState.AnswerSlots - 1].TextId = DialogueState.AnswerEmpty;
                d.AnswerCount--;
                break;
            }
            LoadAnswers(g);
        }

        /// <summary>
        /// Runs opcode <paramref name="op"/> (already read; its operands at the program counter) when it changes only the
        /// conversation's and the game's state: <paramref name="step"/> gets <see cref="DialogueState.StepContinue"/> or a
        /// stop code (7 return, 14 menu, 27 end), or <see cref="DialogueState.ScriptOpUi"/> when the opcode is the caller's
        /// (nothing done, the program counter unchanged). The bases (25, 23, 39), the answer slots' texts and targets
        /// (0, 1, 3; no texts loaded), the drop at the party (41), the figures leaving (22, the game's
        /// <see cref="IStoryHooks.HideFigures"/>), the jumps on an item (8; the game's own
        /// words first, <see cref="IStoryHooks.HasScriptItem"/>), on a quest flag (9, 13) and on a local flag (33, 34), the plain jump
        /// (24), the quest flags (10, 11, 12), the local flags (30, 31, 32), a timer (15: number, script position or 0xffff
        /// for none, period; due a period from now) and the end after this branch (21). A sequence: the drop checks the
        /// game's item (<see cref="FloorItems.DropChecked"/>).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/script/dialogue.c", "script_dialogue_op")]
        [OriginalBug("DF-E19", "found in the fork's port, not in revenloft-re's list: the answer of ops 0, 1 and 3, the timer of op 15 and the local flag of ops 30 to 34 were not checked " +
                               "and wrote or read behind their tables (a flag of 32 or more shifted by its low five bits)",
                     "an answer outside 0 to 3, a timer outside 0 to 4 and a local flag outside 0 to 31 are read from the script but change nothing and test as clear",
                     "src/game/script/dialogue.c:1000-1055")]
        public static IEnumerable<Request> RuleOp(GameState g, int op, Out<int> step)
        {
            var d = g.Dialogue;
            step.Value = DialogueState.StepContinue;
            int k, word;
            if (d.Rules.Script.AnswersByCondition && (op == DialogueScript.SetAnswerTexts || op == DialogueScript.SetAnswerTargets || op == DialogueScript.SetAnswerText)) yield break;
            switch (op)
            {
                case DialogueScript.End: step.Value = DialogueState.StepEnd; break;
                case DialogueScript.SetTextBase: d.TextBase = Next(g); break;
                case DialogueScript.SetPictureBase: d.PictureBase = Next(g); break;
                case DialogueScript.SetVoiceBase: d.VoiceBase = Next(g); break;
                case DialogueScript.SetAnswerTexts:
                    d.AnswerCount = Next(g);
                    for (k = 0; k < d.AnswerCount; k++)
                    {
                        word = Next(g);
                        if (k < DialogueState.AnswerSlots) d.Answers[k].TextId = word;      // DF-E19
                    }
                    break;
                case DialogueScript.SetAnswerTargets:
                    int count = Next(g);
                    for (k = 0; k < count; k++)
                    {
                        word = Next(g);
                        if (k < DialogueState.AnswerSlots) d.Answers[k].Target = word;      // DF-E19
                    }
                    break;
                case DialogueScript.Return: step.Value = DialogueState.StepReturn; break;
                case DialogueScript.SetAnswerTarget:
                    word = Next(g);
                    k = Next(g);
                    if (k < DialogueState.AnswerSlots) d.Answers[k].Target = word;          // DF-E19
                    break;
                case DialogueScript.DropItem:
                    yield return Request.Call(FloorItems.DropChecked(g, g.Numbers.AheadColumn, Next(g), 0, g.PartyX, g.PartyY, true, false));
                    break;
                case DialogueScript.HideMonsters:
                    word = Next(g);
                    g.Story?.HideFigures(word);
                    break;
                case DialogueScript.Menu: step.Value = DialogueState.StepMenu; break;
                case DialogueScript.IfHasItem:
                    word = Next(g);
                    if (g.Story == null || !g.Story.HasScriptItem(word, out bool has)) has = word != DialogueScript.NoTarget && PartyInventory.HasItem(g, word);
                    JumpIf(g, has);
                    break;
                case DialogueScript.Jump: d.Pc = Word(g, d.Pc); break;
                case DialogueScript.IfFlag: JumpIf(g, Flag(g, Next(g))); break;
                case DialogueScript.IfNotFlag: JumpIf(g, !Flag(g, Next(g))); break;
                case DialogueScript.IfLocal: JumpIf(g, (d.LocalFlags & LocalBit(Next(g))) != 0); break;
                case DialogueScript.IfNotLocal: JumpIf(g, (d.LocalFlags & LocalBit(Next(g))) == 0); break;
                case DialogueScript.SetFlag: g.SetQuestFlag(Next(g)); break;
                case DialogueScript.ClearFlag: g.ClearQuestFlag(Next(g)); break;
                case DialogueScript.ToggleFlag: g.ToggleQuestFlag(Next(g)); break;
                case DialogueScript.SetLocal: d.LocalFlags |= LocalBit(Next(g)); break;
                case DialogueScript.ClearLocal: d.LocalFlags &= ~LocalBit(Next(g)); break;
                case DialogueScript.ToggleLocal: d.LocalFlags ^= LocalBit(Next(g)); break;
                case DialogueScript.StartTimer:
                    k = Next(g);
                    int script = Next(g), period = Next(g);
                    if (k >= DialogueState.TimerCount) break;                                // DF-E19
                    d.Timers[k].Script = script == DialogueScript.NoTarget ? -1 : script;
                    d.Timers[k].Period = period;
                    d.Timers[k].Due = unchecked((int)g.Clock.Ticks + period);
                    break;
                case DialogueScript.Finish: d.Done = true; break;
                case DialogueScript.LeaveOutPictures when d.Rules.Script.StoryOps:
                    d.LeftOut.Clear();
                    for (k = Next(g); k > 0; k--) d.LeftOut.Add(Next(g));
                    break;
                case DialogueScript.PreloadPictures when d.Rules.Script.StoryOps: d.Pc += 1 + Word(g, d.Pc); break;
                case DialogueScript.IfItemInSlot when d.Rules.Script.StoryOps:
                    word = Next(g);
                    JumpIf(g, ItemInSlot(g, word, Next(g)));
                    break;
                case DialogueScript.IfItemCount when d.Rules.Script.StoryOps:
                    word = Next(g);
                    JumpIf(g, PartyInventory.CountItem(g, word) == Next(g));
                    break;
                case DialogueScript.IfChainPlace when d.Rules.Script.StoryOps: JumpIf(g, d.ChainPlace == Next(g)); break;
                default: step.Value = DialogueState.ScriptOpUi; break;
            }
        }

        /// <summary>Whether a member who can act has <paramref name="item"/> in <paramref name="slot"/>, or the pointer holds it; the item 999 is none.</summary>
        [PortedFrom("prophet-code2", "0x0002d594")]
        public static bool ItemInSlot(GameState g, int item, int slot)
        {
            const int pointer = 0x15, none = 999;
            if (item == none) item = -1;
            if (slot == pointer) return g.HeldItem == item;
            for (int m = 0; m < GameState.PartySize; m++)
                if (PartySay.CanSpeak(g, m) && slot < g.Party[m].Items.Length && g.Party[m].Items[slot] == item) return true;
            return false;
        }

        static bool Flag(GameState g, int flag) => g.Story != null && g.Story.ScriptFlag(flag, out bool set) ? set : g.TestQuestFlag(flag) != 0;

        // A conditional jump: to the target word at the program counter, else past it.
        static void JumpIf(GameState g, bool taken)
        {
            var d = g.Dialogue;
            if (taken) d.Pc = Word(g, d.Pc);
            else d.Pc++;
        }

        // Local flag n as its bit; DF-E19: none for n outside 0 to 31.
        internal static int LocalBit(int n) => n >= 0 && n < 32 ? 1 << n : 0;
    }
}
