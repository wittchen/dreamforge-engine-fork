// SPDX-License-Identifier: GPL-3.0-only
// Conversation scripts (docs/formats/scripts.md): RES9 entries without an "EH" header, a u16 word count and then that
// many u16 words (revenloft-re src/res/gamefile.c res_script_load). The words are opcodes followed by their operands
// (include/story.h OP_*); this reader knows the opcodes 0 to 41, their operand counts and their jump targets, so a
// script can be walked instruction by instruction without running it. That is the first of the three opcode sets of
// docs/formats/scripts.md; the others give some opcodes other operands and will need their own table.
using System;
using System.Collections.Generic;
using System.IO;
using DreamForge.Core;

namespace DreamForge.Formats
{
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
        /// <summary>The highest opcode this reader knows.</summary>
        public const int LastOpcode = 41;
        /// <summary>The condition that ends op 2's condition list; its pair holds the default text.</summary>
        public const int ConditionEnd = 0x21;
        /// <summary>A jump target or timer script meaning none.</summary>
        public const int NoTarget = 0xffff;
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
        /// unknown opcode or an instruction that runs past the script.
        /// </summary>
        public static int Length(ushort[] s, int pc)
        {
            if (pc < 0 || pc >= s.Length) return -1;
            int op = s[pc], n;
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

        /// <summary>
        /// The script positions the instruction at <paramref name="pc"/> may continue at besides the next instruction: the
        /// answer targets of ops 1 and 3, the targets of ops 8, 9, 13, 33, 34, 19 and 26, the timer script of op 15 and the
        /// targets of ops 18 and 24; <see cref="NoTarget"/> is left out.
        /// </summary>
        public static IEnumerable<int> Targets(ushort[] s, int pc)
        {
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
        public static List<int> Instructions(ushort[] s)
        {
            var starts = new List<int>();
            for (int pc = 0; pc < s.Length;)
            {
                int n = Length(s, pc);
                if (n < 0) throw new InvalidDataException($"word {pc}: opcode {s[pc]} unknown or its operands run past the end");
                starts.Add(pc);
                pc += n;
            }
            return starts;
        }
    }
}
