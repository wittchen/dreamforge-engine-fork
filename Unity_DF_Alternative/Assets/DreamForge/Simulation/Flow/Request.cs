// SPDX-License-Identifier: GPL-3.0-only
// What a running sequence asks of its host, and the raw input the host sends back (docs/architecture.md, "Control flow").
using System;
using System.Collections.Generic;

namespace DreamForge.Simulation
{
    /// <summary>The kind of a <see cref="Request"/>.</summary>
    public enum RequestKind
    {
        /// <summary>The picture is complete: show it; the sequence goes on after <see cref="Request.WaitTicks"/> ticks.</summary>
        Frame,
        /// <summary>Wait for input of <see cref="Request.Mask"/> or until <see cref="Request.WaitTicks"/> ticks have passed.</summary>
        WaitInput,
        /// <summary>Ask the host a question; the sequence goes on when an <see cref="InputKind.Answer"/> arrives.</summary>
        Ask,
        /// <summary>Run a sub-sequence and go on after it finishes. Handled by <see cref="SequenceRunner"/>; never reaches the host.</summary>
        Call,
        /// <summary>The sequence has finished.</summary>
        Done,
    }

    /// <summary>
    /// One step a resumable sequence yields where the original drew a frame or waited. Waits count from the tick at
    /// which the yielding code ran (the original's <c>clock_frame_mark</c>; simulation code takes no ticks). Stepping
    /// the world is not part of a frame: ported code calls the world step where the original calls it.
    /// </summary>
    public sealed class Request
    {
        public RequestKind Kind { get; }
        /// <summary>Ticks to wait (Frame), or the timeout (WaitInput).</summary>
        public int WaitTicks { get; }
        /// <summary>Which input ends a WaitInput.</summary>
        public InputMask Mask { get; }
        /// <summary>What an Ask asks.</summary>
        public string Question { get; }
        /// <summary>Where the runner puts the result of a WaitInput or the answer to an Ask; may be null.</summary>
        public Out<int> Result { get; }
        internal IEnumerable<Request> Sequence { get; }

        Request(RequestKind kind, int waitTicks, InputMask mask, string question, Out<int> result, IEnumerable<Request> sequence)
        {
            Kind = kind;
            WaitTicks = waitTicks;
            Mask = mask;
            Question = question;
            Result = result;
            Sequence = sequence;
        }

        /// <summary>The finished state <see cref="SequenceRunner.Advance"/> returns at the end.</summary>
        public static readonly Request Done = new Request(RequestKind.Done, 0, InputMask.None, null, null, null);

        /// <summary>Show the picture drawn so far, then wait <paramref name="waitTicks"/> ticks (0: go on at the next advance).</summary>
        public static Request Frame(int waitTicks)
        {
            if (waitTicks < 0) throw new ArgumentOutOfRangeException(nameof(waitTicks));
            return new Request(RequestKind.Frame, waitTicks, InputMask.None, null, null, null);
        }

        /// <summary>
        /// The original's <c>clock_wait_ticks(ticks, flags)</c>: wait for a key or mouse button in <paramref name="mask"/>
        /// or until <paramref name="ticks"/> have passed. <paramref name="result"/> gets what the original returns: the key
        /// code, <see cref="SequenceRunner.MouseResultBase"/> + the buttons (after they are released), or 0 on timeout.
        /// </summary>
        public static Request WaitInput(InputMask mask, int ticks, Out<int> result = null)
        {
            if (ticks < 0) throw new ArgumentOutOfRangeException(nameof(ticks));
            return new Request(RequestKind.WaitInput, ticks, mask, null, result, null);
        }

        /// <summary>Ask the host <paramref name="question"/>; <paramref name="answer"/> gets the code of its answer.</summary>
        public static Request Ask(string question, Out<int> answer)
        {
            return new Request(RequestKind.Ask, 0, InputMask.None, question ?? throw new ArgumentNullException(nameof(question)), answer, null);
        }

        /// <summary>Run <paramref name="sequence"/> to its end, then go on. Its return value, if any, goes through an <see cref="Out{T}"/> it was given.</summary>
        public static Request Call(IEnumerable<Request> sequence)
        {
            return new Request(RequestKind.Call, 0, InputMask.None, null, null, sequence ?? throw new ArgumentNullException(nameof(sequence)));
        }

        public override string ToString()
        {
            switch (Kind)
            {
                case RequestKind.Frame: return $"Frame({WaitTicks})";
                case RequestKind.WaitInput: return $"WaitInput({Mask}, {WaitTicks})";
                case RequestKind.Ask: return $"Ask({Question})";
                default: return Kind.ToString();
            }
        }
    }

    /// <summary>Holds a value a sequence or the runner hands back to the code that asked for it.</summary>
    public sealed class Out<T>
    {
        public T Value { get; set; }
    }

    /// <summary>The input that ends a WaitInput: the original's flags 1 (key) and 2 (mouse button).</summary>
    [Flags]
    public enum InputMask
    {
        None = 0,
        Key = 1,
        Mouse = 2,
    }

    /// <summary>The kind of an <see cref="InputEvent"/>.</summary>
    public enum InputKind
    {
        /// <summary>A key was pressed; <see cref="InputEvent.Code"/> is the key code the original's event reader returns.</summary>
        Key,
        /// <summary>The mouse buttons changed; <see cref="InputEvent.Code"/> is the new button bits (0: all released).</summary>
        Mouse,
        /// <summary>The answer to an Ask; <see cref="InputEvent.Code"/> is its code.</summary>
        Answer,
    }

    /// <summary>Raw input the host passes to <see cref="SequenceRunner.Advance"/>.</summary>
    public readonly struct InputEvent
    {
        public InputKind Kind { get; }
        public int Code { get; }

        public InputEvent(InputKind kind, int code)
        {
            Kind = kind;
            Code = code;
        }

        public static InputEvent Key(int code) => new InputEvent(InputKind.Key, code);
        public static InputEvent Mouse(int buttons) => new InputEvent(InputKind.Mouse, buttons);
        public static InputEvent Answer(int code) => new InputEvent(InputKind.Answer, code);

        public override string ToString() => $"{Kind}({Code})";
    }
}
