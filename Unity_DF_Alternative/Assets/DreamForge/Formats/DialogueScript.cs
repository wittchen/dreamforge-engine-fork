// SPDX-License-Identifier: GPL-3.0-only
// Conversation scripts (docs/formats/scripts.md): RES9 entries without an "EH" header, a u16 word count and then that
// many u16 words (revenloft-re src/res/gamefile.c res_script_load). The words are opcodes followed by their operands
// (include/story.h OP_*); this reader knows the opcodes 0 to 41, their operand counts and their jump targets, so a
// script can be walked instruction by instruction without running it. That is the first of the three opcode sets of
// docs/formats/scripts.md; ScriptForm names what the other two have otherwise.
using System;
using System.Collections.Generic;
using System.IO;
using DreamForge.Core;

namespace DreamForge.Formats
{
    /// <summary>What a game's scripts have otherwise than the set <see cref="DialogueScript"/> describes, which the defaults give.</summary>
    public sealed class ScriptForm
    {
        public static readonly ScriptForm Default = new ScriptForm();

        /// <summary>
        /// The answers choose by condition: ops 19 and 26 carry the target, the answer's number and up to
        /// <see cref="DialogueScript.MaxPairs"/> (condition, text) pairs up to that of condition 0x21; op 2 is a voice and one
        /// text. Ops 0, 1 and 4 are gone, 42 to 44 are there.
        /// </summary>
        public bool AnswersByCondition;
        /// <summary>The condition that ends a list of (condition, text) pairs and holds for anyone; its pair has the default text.</summary>
        public int ConditionEnd = DialogueScript.ConditionEnd;
        /// <summary>The third set's opcodes, 45 to 55, are there (P).</summary>
        public bool StoryOps;
    }

    public static class DialogueScript
    {
        // The opcodes (include/story.h).
        public const int SetAnswerTexts = 0, SetAnswerTargets = 1, SayLine = 2, SetAnswerTarget = 3, SetAnswerText = 4, NpcJoin = 5,
                         GiveItem = 6, Return = 7, IfHasItem = 8, IfFlag = 9, SetFlag = 10, ClearFlag = 11, ToggleFlag = 12,
                         IfNotFlag = 13, Menu = 14, StartTimer = 15, DrawPicture = 16, ShowFrame = 17, Call = 18, AddAnswer = 19,
                         RemoveAnswer = 20, Finish = 21, HideMonsters = 22, SetPictureBase = 23, Jump = 24, SetTextBase = 25,
                         AddAnswerFirst = 26, End = 27, PlaySound = 28, PlayMusic = 29, SetLocal = 30, ClearLocal = 31,
                         ToggleLocal = 32, IfLocal = 33, IfNotLocal = 34, DrawPictureRandom = 35, PlayCine = 36,
                         DrawPictureMirror = 37, DrawPictureStrips = 38, SetVoiceBase = 39, RemoveItem = 40, DropItem = 41;
        // Those of the second set (menzo-code2 0x00029b18): a remark once per flag, a line of anyone's, the mark of a sub-script.
        public const int Remark = 42, SayAs = 43, MarkCall = 44;
        // Those of the third set (prophet-code2 0x0002e1e4): pictures left out, jumps on an item's place and count, a promise broken, a deed
        // done, a companion leaves, jumps on the deeds, on any deed, on a broken promise and on the place in a chain, pictures read ahead.
        public const int LeaveOutPictures = 45, IfItemInSlot = 46, IfItemCount = 47, BreakPromise = 48, DoDeed = 49, CompanionLeaves = 50,
                         IfDeeds = 51, IfAnyDeed = 52, IfPromiseBroken = 53, IfChainPlace = 54, PreloadPictures = 55;
        /// <summary>The highest opcode of the first set.</summary>
        public const int LastOpcode = 41;
        /// <summary>The condition that ends op 2's condition list; its pair holds the default text (P has another, <see cref="ScriptForm.ConditionEnd"/>).</summary>
        public const int ConditionEnd = 0x21;
        /// <summary>A jump target or timer script meaning none.</summary>
        public const int NoTarget = 0xffff;
        /// <summary>The (condition, text) pairs an answer or a remark of the second set has at most.</summary>
        public const int MaxPairs = 4;
        /// <summary>The script buffer's size in words (g_dialogue_script, 4096 bytes).</summary>
        public const int MaxWords = 2048;

        /// <summary>The words of a script entry: a u16 count, then that many u16 words; what follows is padding.</summary>
        [PortedFrom("revenloft-re", "src/res/gamefile.c", "res_script_load")]
        [NotOriginal(NotOriginalKind.Addition, "a count running past the entry is an error; the original reads it into its 4096-byte buffer without a check")]
        public static ushort[] Read(byte[] entry)
        {
            if (entry == null || entry.Length < 2) throw new InvalidDataException("script entry shorter than its word count");
            int count = entry[0] | entry[1] << 8;
            if (2 + 2 * count > entry.Length) throw new InvalidDataException($"script of {count} words runs past its entry of {entry.Length} bytes");
            var words = new ushort[count];
            for (int i = 0; i < count; i++) words[i] = (ushort)(entry[2 + 2 * i] | entry[3 + 2 * i] << 8);
            return words;
        }

        /// <summary>
        /// The words of the instruction at <paramref name="pc"/>, its opcode included: ops 0 and 1 a count and as many words,
        /// op 2 a voice and (condition, text) pairs up to the pair of condition 0x21; 3, 4, 8, 9, 13, 19, 26, 33 and 34 two
        /// operands; 15, 16, 37 and 38 three; 35 four; 7, 14, 17, 21 and 27 none; every other known opcode one. -1 for an
        /// unknown opcode or an instruction that runs past the script. What <paramref name="form"/> has otherwise:
        /// <see cref="ScriptForm"/>.
        /// </summary>
        [PortedFrom("menzo-code2", "0x00029b18, 0x00029610, 0x00029534")]
        public static int Length(ushort[] s, int pc, ScriptForm form = null)
        {
            if (pc < 0 || pc >= s.Length) return -1;
            int op = s[pc], n;
            if (form != null && form.AnswersByCondition)
                switch (op)
                {
                    case SetAnswerTexts: case SetAnswerTargets: case SetAnswerText: return -1;
                    case SayLine: return pc + 3 <= s.Length ? 3 : -1;
                    case AddAnswer: case AddAnswerFirst: return WithPairs(s, pc, 3, form.ConditionEnd);
                    case Remark: return WithPairs(s, pc, 2, form.ConditionEnd);
                    case SayAs: return pc + 4 <= s.Length ? 4 : -1;
                    case MarkCall: return 1;
                }
            if (form != null && form.StoryOps && op >= LeaveOutPictures && op <= PreloadPictures)
            {
                switch (op)
                {
                    case LeaveOutPictures: case PreloadPictures:
                        if (pc + 1 >= s.Length) return -1;
                        n = 2 + s[pc + 1];
                        break;
                    case IfItemInSlot: case IfItemCount: n = 4; break;
                    case IfChainPlace: n = 3; break;
                    default: n = 2; break;
                }
                return pc + n <= s.Length ? n : -1;
            }
            switch (op)
            {
                case SetAnswerTexts:
                case SetAnswerTargets:
                    if (pc + 1 >= s.Length) return -1;
                    n = 2 + s[pc + 1];
                    break;
                case SayLine:
                    n = 2;
                    while (true)
                    {
                        if (pc + n + 1 >= s.Length) return -1;
                        bool last = s[pc + n] == ConditionEnd;
                        n += 2;
                        if (last) break;
                    }
                    break;
                case SetAnswerTarget: case SetAnswerText: case IfHasItem: case IfFlag: case IfNotFlag:
                case AddAnswer: case AddAnswerFirst: case IfLocal: case IfNotLocal:
                    n = 3;
                    break;
                case StartTimer: case DrawPicture: case DrawPictureMirror: case DrawPictureStrips:
                    n = 4;
                    break;
                case DrawPictureRandom:
                    n = 5;
                    break;
                case Return: case Menu: case ShowFrame: case Finish: case End:
                    n = 1;
                    break;
                default:
                    if (op > LastOpcode) return -1;
                    n = 2;
                    break;
            }
            return pc + n <= s.Length ? n : -1;
        }

        // An instruction of <paramref name="n"/> words and the pairs behind them.
        static int WithPairs(ushort[] s, int pc, int n, int end)
        {
            for (int k = 0; k < MaxPairs; k++, n += 2)
            {
                if (pc + n + 1 >= s.Length) return -1;
                if (s[pc + n] == end) return n + 2;
            }
            return n;
        }

        /// <summary>
        /// The script positions the instruction at <paramref name="pc"/> may continue at besides the next instruction: the
        /// answer targets of ops 1 and 3, the targets of ops 8, 9, 13, 33, 34, 19 and 26, the timer script of op 15 and the
        /// targets of ops 18 and 24, and those of the third set's jumps; <see cref="NoTarget"/> is left out.
        /// </summary>
        public static IEnumerable<int> Targets(ushort[] s, int pc, ScriptForm form = null)
        {
            if (form != null && form.AnswersByCondition && (s[pc] == AddAnswer || s[pc] == AddAnswerFirst))
            {
                yield return s[pc + 1];
                yield break;
            }
            if (form != null && form.StoryOps && s[pc] >= LeaveOutPictures && s[pc] <= PreloadPictures)
            {
                int at = s[pc] == IfItemInSlot || s[pc] == IfItemCount ? 3 : s[pc] == IfChainPlace ? 2
                       : s[pc] == IfDeeds || s[pc] == IfAnyDeed || s[pc] == IfPromiseBroken ? 1 : 0;
                if (at > 0 && s[pc + at] != NoTarget) yield return s[pc + at];
                yield break;
            }
            switch (s[pc])
            {
                case SetAnswerTargets:
                    for (int k = 0; k < s[pc + 1]; k++) if (s[pc + 2 + k] != NoTarget) yield return s[pc + 2 + k];
                    break;
                case SetAnswerTarget:
                case Call:
                case Jump:
                    if (s[pc + 1] != NoTarget) yield return s[pc + 1];
                    break;
                case IfHasItem: case IfFlag: case IfNotFlag: case IfLocal: case IfNotLocal:
                case AddAnswer: case AddAnswerFirst: case StartTimer:
                    if (s[pc + 2] != NoTarget) yield return s[pc + 2];
                    break;
            }
        }

        /// <summary>
        /// The start of every instruction from word 0 to the end, walked one instruction after another; throws when an
        /// opcode is unknown or an instruction runs past the end.
        /// </summary>
        public static List<int> Instructions(ushort[] s, ScriptForm form = null)
        {
            var starts = new List<int>();
            for (int pc = 0; pc < s.Length;)
            {
                int n = Length(s, pc, form);
                if (n < 0) throw new InvalidDataException($"word {pc}: opcode {s[pc]} unknown or its operands run past the end");
                starts.Add(pc);
                pc += n;
            }
            return starts;
        }
    }
}
