// SPDX-License-Identifier: GPL-3.0-only
// Walks a conversation's script along every branch without playing it (Simulation/Scripts/Conversation, DialogueRules): who
// says which text, what is said before and after it, and which answers can stand in the answer field together. Conditions,
// quest flags and items count as either way; the script's own flags are kept, as they decide which answers are left.
using System;
using System.Collections.Generic;
using System.Linq;
using DreamForge.Formats;
using DreamForge.Simulation;
using static DreamForge.Formats.DialogueScript;

namespace DreamForge.GameTextTool
{
    enum Says { Figure, Answer, Remark, Other }

    /// <summary>A text of a conversation. <see cref="Speaker"/>: the number SayAs gives (<see cref="PartySay.FirstStranger"/>).</summary>
    sealed class Line
    {
        public int Text, Speaker = -1;
        public Says Says;
        public readonly SortedSet<int> Before = new SortedSet<int>(), After = new SortedSet<int>();
    }

    sealed class ScriptWalk
    {
        /// <summary>An answer: its number in the script, where it goes on, and its texts, one for each condition.</summary>
        sealed record Answer(int Id, int Target, int[] Texts);

        enum Part { Opening, Branch, Ending, Timer }

        // The answers and what was said last go as text, so that two places in the walk compare by value.
        readonly record struct At(int Pc, Part Part, int Menu, string Answers, string Last, int Base, uint Flags, string Returns, bool Done);

        public readonly SortedDictionary<int, Line> Lines = new SortedDictionary<int, Line>();
        /// <summary>The answers that can stand together: for each menu its answers, for each answer its texts.</summary>
        public readonly Dictionary<string, int[][]> Menus = new Dictionary<string, int[][]>();

        readonly ushort[] s;
        readonly ScriptForm form;
        readonly Func<int, IEnumerable<int>> alsoSaid;
        readonly Dictionary<string, Answer[]> answers = new Dictionary<string, Answer[]> { [""] = Array.Empty<Answer>() };
        readonly HashSet<At> seen = new HashSet<At>();
        readonly Stack<At> open = new Stack<At>();

        /// <param name="alsoSaid">The texts the game's rules say in place of one of the script's (IStoryHooks.LineSaid).</param>
        public ScriptWalk(ushort[] script, ScriptForm form, Func<int, IEnumerable<int>> alsoSaid)
        {
            (s, this.form, this.alsoSaid) = (script, form, alsoSaid);
            int firstBase = 0;
            foreach (int pc in Instructions(s, form)) if (s[pc] == SetTextBase) { firstBase = s[pc + 1]; break; }
            Go(new At(0, Part.Opening, -1, "", "", firstBase, 0, "", false));
            while (open.Count > 0) Step(open.Pop());
            // what no branch reached is still a text of this conversation
            int b = firstBase;
            foreach (int pc in Instructions(s, form))
            {
                if (s[pc] == SetTextBase) b = s[pc + 1];
                foreach (var (text, says, speaker) in Texts(pc)) Add(text + b, says, speaker);
            }
        }

        void Go(At at) { if (seen.Add(at)) open.Push(at); }

        Line Add(int text, Says says, int speaker)
        {
            if (!Lines.TryGetValue(text, out var line)) Lines[text] = line = new Line { Text = text, Says = says, Speaker = speaker };
            return line;
        }

        IEnumerable<(int Text, Says Says, int Speaker)> Texts(int pc) => s[pc] switch
        {
            SayLine => new[] { (int)s[pc + 2] }.Concat(alsoSaid(s[pc + 2])).Select(t => (t, Says.Figure, -1)),
            Remark => Pairs(pc, 2).Select(t => (t, Says.Remark, -1)),
            SayAs => new[] { ((int)s[pc + 3], Says.Other, (int)s[pc + 2]) },
            AddAnswer or AddAnswerFirst => Pairs(pc, 3).Select(t => (t, Says.Answer, -1)),
            _ => Array.Empty<(int, Says, int)>(),
        };

        int[] Pairs(int pc, int first) => Enumerable.Range(0, (Length(s, pc, form) - first) / 2).Select(k => (int)s[pc + first + 1 + 2 * k]).Distinct().ToArray();

        // One text after the other: each of last with each of next.
        void Follow(string last, IEnumerable<int> next)
        {
            if (last.Length == 0) return;
            foreach (int a in last.Split(',').Select(int.Parse))
                foreach (int b in next.Where(b => b != a)) { Lines[a].After.Add(b); Lines[b].Before.Add(a); }
        }

        void Step(At at)
        {
            int n = at.Pc < s.Length ? Length(s, at.Pc, form) : -1, op = n < 0 ? End : s[at.Pc], next = at.Pc + n;
            var here = answers[at.Answers];
            switch (op)
            {
                case End: case Return: case Menu when at.Part != Part.Ending:
                    Stop(at, op, next);
                    return;
                case SayLine: case Remark: case SayAs:
                    var said = Texts(at.Pc).ToArray();
                    foreach (var (text, says, speaker) in said) Add(text + at.Base, says, speaker);
                    Follow(at.Last, said.Select(x => x.Text + at.Base));
                    Go(at with { Pc = next, Last = string.Join(",", said.Select(x => x.Text + at.Base)) });
                    return;
                case AddAnswer: case AddAnswerFirst:
                    if (here.Any(a => a.Id == s[at.Pc + 2]) || op == AddAnswer && here.Length == DialogueState.AnswerSlots) break;
                    var added = new Answer(s[at.Pc + 2], s[at.Pc + 1], Pairs(at.Pc, 3));
                    Go(at with { Pc = next, Answers = Keep((op == AddAnswer ? here.Append(added) : here.Prepend(added)).Take(DialogueState.AnswerSlots)) });
                    return;
                case RemoveAnswer: Go(at with { Pc = next, Answers = Keep(here.Where(a => a.Id != s[at.Pc + 1])) }); return;
                case SetTextBase: Go(at with { Pc = next, Base = s[at.Pc + 1] }); return;
                case Finish: Go(at with { Pc = next, Done = true }); return;
                case SetLocal: Go(at with { Pc = next, Flags = at.Flags | Bit(at.Pc) }); return;
                case ClearLocal: Go(at with { Pc = next, Flags = at.Flags & ~Bit(at.Pc) }); return;
                case ToggleLocal: Go(at with { Pc = next, Flags = at.Flags ^ Bit(at.Pc) }); return;
                case IfLocal: case IfNotLocal:
                    Go(at with { Pc = (at.Flags & Bit(at.Pc)) != 0 == (op == IfLocal) ? s[at.Pc + 2] : next });
                    return;
                case Call: Go(at with { Pc = s[at.Pc + 1], Returns = next + "," + at.Returns }); return;
                case Jump: Go(at with { Pc = s[at.Pc + 1] }); return;
                case StartTimer:
                    foreach (int t in Targets(s, at.Pc, form)) Go(at with { Pc = t, Part = Part.Timer, Last = "", Returns = "" });
                    break;
                default:
                    foreach (int t in Targets(s, at.Pc, form)) Go(at with { Pc = t });      // a condition: either way
                    break;
            }
            Go(at with { Pc = next });
        }

        uint Bit(int pc) => s[pc + 1] < 32 ? 1u << s[pc + 1] : 0;

        // Back from a sub-script; else the answers stand, each may be chosen, and the player may leave (Conversation.Play).
        void Stop(At at, int op, int next)
        {
            if (at.Returns.Length > 0)
            {
                int cut = at.Returns.IndexOf(',');
                Go(at with { Pc = int.Parse(at.Returns.Substring(0, cut)), Returns = at.Returns.Substring(cut + 1) });
                return;
            }
            if (at.Part == Part.Ending || at.Part == Part.Timer || at.Part == Part.Opening && op != Menu) return;
            int menu = at.Part == Part.Opening ? next : at.Menu;
            Go(at with { Pc = menu, Part = Part.Ending, Menu = -1 });
            if (at.Done && at.Part == Part.Branch) return;
            var here = answers[at.Answers];
            var texts = here.Select(a => a.Texts.Select(t => t + at.Base).ToArray()).ToArray();
            if (here.Length > 0) Menus[string.Join(";", texts.Select(t => string.Join(",", t)))] = texts;
            for (int k = 0; k < here.Length; k++)
            {
                foreach (int t in texts[k]) Add(t, Says.Answer, -1);
                Follow(at.Last, texts[k]);
                Go(new At(here[k].Target, Part.Branch, menu, at.Answers, string.Join(",", texts[k]), at.Base, at.Flags, "", at.Done));
            }
        }

        string Keep(IEnumerable<Answer> list)
        {
            var a = list.ToArray();
            string key = string.Join(";", a.Select(x => $"{x.Id}:{x.Target}:{string.Join(",", x.Texts)}"));
            answers[key] = a;
            return key;
        }
    }
}
