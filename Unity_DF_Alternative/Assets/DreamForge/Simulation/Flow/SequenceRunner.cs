// SPDX-License-Identifier: GPL-3.0-only
// Drives a resumable sequence and the sub-sequences it calls (docs/architecture.md, "Control flow").
using System;
using System.Collections.Generic;
using DreamForge.Core;

namespace DreamForge.Simulation
{
    /// <summary>
    /// Runs a sequence of <see cref="Request"/>s on a stack of iterators: a <see cref="RequestKind.Call"/> pushes the
    /// sub-sequence, its end resumes the caller. The host calls <see cref="Advance"/> with the ticks that have passed and
    /// the raw input since the last call. No threads; the same calls give the same results.
    /// </summary>
    public sealed class SequenceRunner
    {
        /// <summary>What a WaitInput returns for a mouse button: this plus the button bits (the original's 0x1f8).</summary>
        public const int MouseResultBase = 0x1f8;

        readonly Stack<IEnumerator<Request>> stack = new Stack<IEnumerator<Request>>();
        Request pending;
        int deadline;
        int mouseButtons;
        int heldButtons;
        bool waitingForRelease;

        public SequenceRunner(IEnumerable<Request> sequence)
        {
            stack.Push((sequence ?? throw new ArgumentNullException(nameof(sequence))).GetEnumerator());
        }

        /// <summary>The tick counter: the sum of all ticks passed to <see cref="Advance"/>.</summary>
        public int Ticks { get; private set; }

        /// <summary>
        /// Lets <paramref name="ticksElapsed"/> ticks pass and hands over <paramref name="input"/>, in order; input is
        /// looked at before the clock. When that ends the pending request, the sequence runs until it yields the next one.
        /// Returns the request the sequence now waits on: the same instance as before while it still waits,
        /// <see cref="Request.Done"/> at the end.
        /// </summary>
        [NotOriginal(NotOriginalKind.Placeholder, "input that no pending request takes is dropped; the original keyboard keeps a pending key")]
        public Request Advance(int ticksElapsed, IReadOnlyList<InputEvent> input)
        {
            if (ticksElapsed < 0) throw new ArgumentOutOfRangeException(nameof(ticksElapsed));
            Ticks += ticksElapsed;
            bool ended = pending == null;
            if (input != null)
                for (int i = 0; i < input.Count; i++)
                {
                    if (input[i].Kind == InputKind.Mouse) mouseButtons = input[i].Code;
                    if (!ended && Ends(input[i])) ended = true;
                }
            if (!ended && Ends(null)) ended = true;
            if (ended) Run();
            return pending ?? Request.Done;
        }

        // Whether the pending request ends with input event e, or with the clock alone when e is null.
        bool Ends(InputEvent? e)
        {
            switch (pending.Kind)
            {
                case RequestKind.Frame:
                    return e == null && Ticks >= deadline;
                case RequestKind.WaitInput:
                    return PollWait(e);
                case RequestKind.Ask:
                    if (!(e is { Kind: InputKind.Answer } answer)) return false;
                    Answer(answer.Code);
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>
        /// One poll of a WaitInput with input event <paramref name="e"/> (null: the clock only): a key in the mask ends the
        /// wait with its code; a mouse button in the mask is held until all buttons are released, then ends the wait with
        /// 0x1f8 + the buttons first seen, whatever the timeout; else the timeout ends it with 0.
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/core/sys.c", "clock_wait_ticks")]
        bool PollWait(InputEvent? e)
        {
            if (waitingForRelease)
            {
                if (mouseButtons != 0) return false;
                waitingForRelease = false;
                Answer(MouseResultBase + heldButtons);
                return true;
            }
            if (e is { Kind: InputKind.Key } key && (pending.Mask & InputMask.Key) != 0)
            {
                Answer(key.Code);
                return true;
            }
            if (CatchButtons()) return false;
            if (e == null && Ticks >= deadline)
            {
                Answer(0);
                return true;
            }
            return false;
        }

        // A button held while the wait takes the mouse: remember the buttons and wait for the release.
        bool CatchButtons()
        {
            if ((pending.Mask & InputMask.Mouse) == 0 || mouseButtons == 0) return false;
            heldButtons = mouseButtons;
            waitingForRelease = true;
            return true;
        }

        void Answer(int value)
        {
            if (pending.Result != null) pending.Result.Value = value;
        }

        void Run()
        {
            pending = null;
            while (stack.Count > 0)
            {
                var top = stack.Peek();
                if (!top.MoveNext())
                {
                    stack.Pop().Dispose();
                    continue;
                }
                var request = top.Current ?? throw new InvalidOperationException("a sequence yielded null");
                switch (request.Kind)
                {
                    case RequestKind.Call:
                        stack.Push(request.Sequence.GetEnumerator());
                        continue;
                    case RequestKind.Done:
                        throw new InvalidOperationException("a sequence yielded Done; it ends by returning");
                }
                pending = request;
                deadline = Ticks + request.WaitTicks;
                if (request.Kind == RequestKind.WaitInput) CatchButtons();
                return;
            }
        }
    }
}
