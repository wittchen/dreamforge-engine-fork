// SPDX-License-Identifier: GPL-3.0-only
// Drives a resumable sequence and the sub-sequences it calls (docs/architecture.md, "Control flow").
using System;
using System.Collections.Generic;
using DreamForge.Core;

namespace DreamForge.Simulation
{
    /// <summary>
    /// The game state the runner drives (docs/architecture.md, "Simulation"): the raw clock, the raw input, and the
    /// keyboard and mouse as clock_wait_ticks reads them. With hooks the runner hands every input event to the state,
    /// lets the ticks pass one by one and ends waits as the original does.
    /// </summary>
    public interface IRunnerHooks
    {
        /// <summary>One raw tick: the counter goes up and the tick hook runs (the timer interrupt).</summary>
        void Tick();
        /// <summary>The raw tick counter.</summary>
        uint Ticks { get; }
        /// <summary>One raw input event, as the keyboard or mouse handler would have seen it.</summary>
        void Input(InputEvent e);
        /// <summary>A wait of <paramref name="ticks"/> starts: the tick it ends at (from the frame mark if there is one).</summary>
        uint StartWait(int ticks);
        /// <summary>Whether a key is pending (pf_key_pending).</summary>
        bool KeyPending();
        /// <summary>Takes the pending key and returns its code (eng_next_event with ENG_EVENT_WAIT).</summary>
        int TakeKey();
        /// <summary>The buttons the mouse driver reports now (pf_mouse_read_status).</summary>
        int MouseButtons { get; }
        /// <summary>The quit check the wait runs on every pass (sys_poll_quit): the keyboard handler's requests are applied.</summary>
        void Poll();
    }

    /// <summary>
    /// Runs a sequence of <see cref="Request"/>s on a stack of iterators: a <see cref="RequestKind.Call"/> pushes the
    /// sub-sequence, its end resumes the caller. The host calls <see cref="Advance"/> with the ticks that have passed and
    /// the raw input since the last call. No threads; the same calls give the same results.
    /// </summary>
    public sealed class SequenceRunner
    {
        /// <summary>What a WaitInput returns for a mouse button: this plus the button bits (the original's 0x1f8).</summary>
        public const int MouseResultBase = 0x1f8;
        /// <summary>What a WaitInput with <see cref="InputMask.ReturnAtOnce"/> returns when no key or button ended it.</summary>
        public const int ReturnAtOnceResult = 0x1f0;

        readonly Stack<IEnumerator<Request>> stack = new Stack<IEnumerator<Request>>();
        Request pending;
        int deadline;
        int mouseButtons;
        int heldButtons;
        bool waitingForRelease;
        readonly IRunnerHooks hooks;
        uint hookDeadline;

        /// <summary>A runner without a game state: input events end waits directly and the clock is the runner's own.</summary>
        [NotOriginal(NotOriginalKind.Placeholder, "input that no pending request takes is dropped; the original keyboard keeps a pending key (the runner with a game state does)")]
        public SequenceRunner(IEnumerable<Request> sequence)
        {
            stack.Push((sequence ?? throw new ArgumentNullException(nameof(sequence))).GetEnumerator());
        }

        /// <summary>A runner on a game state: input goes to the state, the ticks pass one by one, waits read the state.</summary>
        public SequenceRunner(IEnumerable<Request> sequence, IRunnerHooks hooks) : this(sequence)
        {
            this.hooks = hooks ?? throw new ArgumentNullException(nameof(hooks));
        }

        /// <summary>The tick counter: the sum of all ticks passed to <see cref="Advance"/>.</summary>
        public int Ticks { get; private set; }

        /// <summary>
        /// Lets <paramref name="ticksElapsed"/> ticks pass and hands over <paramref name="input"/>, in order; input is
        /// looked at before the clock. When that ends the pending request, the sequence runs until it yields the next one.
        /// Returns the request the sequence now waits on: the same instance as before while it still waits,
        /// <see cref="Request.Done"/> at the end.
        /// </summary>
        public Request Advance(int ticksElapsed, IReadOnlyList<InputEvent> input)
        {
            if (ticksElapsed < 0) throw new ArgumentOutOfRangeException(nameof(ticksElapsed));
            if (hooks != null) return AdvanceOnState(ticksElapsed, input);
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

        // With a game state: each input event goes to the state, then the pending request is polled; then the ticks
        // pass one by one, the request polled after each.
        Request AdvanceOnState(int ticksElapsed, IReadOnlyList<InputEvent> input)
        {
            if (pending == null) RunOnState();
            if (input != null)
                for (int i = 0; i < input.Count; i++)
                {
                    hooks.Input(input[i]);
                    if (pending != null && EndsOnState(input[i])) RunOnState();
                }
            for (int t = 0; t < ticksElapsed; t++)
            {
                Ticks++;
                hooks.Tick();
                if (pending != null && EndsOnState(null)) RunOnState();
            }
            return pending ?? Request.Done;
        }

        // Runs the sequence to its next request and starts its wait; polls it once before the clock is looked at, as the
        // original's do-while does, and runs on while that ends it.
        void RunOnState()
        {
            do
            {
                Run();
                if (pending == null) return;
                if (pending.Kind == RequestKind.Frame || pending.Kind == RequestKind.WaitInput)
                    hookDeadline = hooks.StartWait(pending.WaitTicks);
            } while (EndsOnState(null));
        }

        bool EndsOnState(InputEvent? e)
        {
            switch (pending.Kind)
            {
                case RequestKind.Frame:
                    hooks.Poll();
                    return e == null && Reached(hooks.Ticks, hookDeadline);
                case RequestKind.WaitInput:
                    hooks.Poll();
                    return PollWaitOnState(e);
                case RequestKind.Ask:
                    if (!(e is { Kind: InputKind.Answer } answer)) return false;
                    Answer(answer.Code);
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>
        /// One pass of clock_wait_ticks' loop on the game state: a pending key in the mask ends the wait with its code; a
        /// mouse button in the mask is held until all buttons are released, then ends it with 0x1f8 + the buttons first
        /// seen; with flag 4 it ends at once with 0x1f0; else the deadline ends it with 0 (compared by the difference, Reached).
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/core/sys.c", "clock_wait_ticks")]
        [OriginalBug("B096", "flag 4 (return at once) was cleared before the loop, so 0x1f0 was never returned",
                     "flag 4 returns 0x1f0 when no key or button ended the wait (no caller passes it)", "src/engine/core/sys.c:123")]
        bool PollWaitOnState(InputEvent? e)
        {
            if (waitingForRelease)
            {
                if (hooks.MouseButtons != 0) return false;
                waitingForRelease = false;
                Answer(MouseResultBase + heldButtons);
                return true;
            }
            if ((pending.Mask & InputMask.Key) != 0 && hooks.KeyPending())
            {
                Answer(hooks.TakeKey());
                return true;
            }
            if ((pending.Mask & InputMask.Mouse) != 0 && hooks.MouseButtons != 0)
            {
                heldButtons = hooks.MouseButtons;
                waitingForRelease = true;
                return false;
            }
            if ((pending.Mask & InputMask.ReturnAtOnce) != 0)
            {
                Answer(ReturnAtOnceResult);
                return true;
            }
            if (e == null && Reached(hooks.Ticks, hookDeadline))
            {
                Answer(0);
                return true;
            }
            return false;
        }

        /// <summary>
        /// Whether the tick counter <paramref name="now"/> has reached <paramref name="deadline"/>, compared by their
        /// difference, so a deadline past the counter's wrap at 2^32 still lies ahead.
        /// </summary>
        [NotOriginal(NotOriginalKind.Addition, "the deadline is compared by the difference, not unsigned: a deadline that wrapped ended the wait at once, " +
                                               "and the runner passes no ticks between its steps, so a loop of frames never ended; the original's timer goes on in its interrupt")]
        static bool Reached(uint now, uint deadline) => unchecked((int)(now - deadline)) >= 0;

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
