// SPDX-License-Identifier: GPL-3.0-only
// What a running sequence asks of its host, and the raw input the host sends back (docs/architecture.md, "Control flow").
using System;
using System.Collections.Generic;
using DreamForge.Core;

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

        /// <summary>Show the picture drawn so far, then wait <paramref name="waitTicks"/> ticks (0: go on at the
        /// next advance; on a game state at once, so that the host never sees that picture).</summary>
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
        /// <summary>Return at once with 0x1f0 (the original's flag 4; no caller passes it).</summary>
        ReturnAtOnce = 4,
    }

    /// <summary>The kind of an <see cref="InputEvent"/>.</summary>
    public enum InputKind
    {
        /// <summary>
        /// A key was pressed; <see cref="InputEvent.Code"/> is the key code the original's event reader returns. With a game
        /// state it is a key typed in text entry (TextEntry.Typed).
        /// </summary>
        Key,
        /// <summary>The mouse buttons changed; <see cref="InputEvent.Code"/> is the new button bits (0: all released).</summary>
        Mouse,
        /// <summary>The answer to an Ask; <see cref="InputEvent.Code"/> is its code.</summary>
        Answer,
        /// <summary>A key went down; <see cref="InputEvent.Code"/> is its scan code (the original's keyboard byte below 0x80).</summary>
        KeyDown,
        /// <summary>A key went up; <see cref="InputEvent.Code"/> is its scan code.</summary>
        KeyUp,
        /// <summary>
        /// The pointer moved or a button changed: <see cref="InputEvent.Code"/> the buttons (1 left, 2 right),
        /// <see cref="InputEvent.X"/> the screen column 0..319, <see cref="InputEvent.Y"/> the screen row 0..399.
        /// </summary>
        Pointer,
        /// <summary>The captured mouse moved: <see cref="InputEvent.X"/> columns, <see cref="InputEvent.Y"/> rows.</summary>
        Motion,
        /// <summary>
        /// What the presentation's hit test found under a click in the view: <see cref="InputEvent.Code"/> the kind (1 figure,
        /// 2 fixture, 3 floor item), <see cref="InputEvent.X"/> its index in the level's records.
        /// </summary>
        SightHit,
        /// <summary>Turn the party by <see cref="InputEvent.Code"/> hundredths of a degree, the facing growing (mouse look).</summary>
        Turn,
        /// <summary>Mouse look went on or off, or a look around began or ended: <see cref="InputEvent.Code"/> 1 with mouse look, 2 more while looking around.</summary>
        Look,
        /// <summary>Mouse look's key for the next hand.</summary>
        NextHand,
        /// <summary>The game plays in another <see cref="PlayStyle"/>, <see cref="InputEvent.Code"/>, from now on.</summary>
        Style,
        /// <summary>
        /// The player's settings of the rules, from now on: <see cref="InputEvent.Code"/> the walking pace in percent,
        /// <see cref="InputEvent.X"/> the <see cref="EnemyPace"/>, <see cref="InputEvent.Y"/> 1 with the pause on sight, 2 more with autosave.
        /// </summary>
        Rules,
        /// <summary>
        /// Something was chosen in the menu over the play screen (<see cref="MenuOverlay"/>): <see cref="InputEvent.Code"/> an entry of
        /// <see cref="GameMenu"/> or what the overlay adds to them, <see cref="InputEvent.X"/> the option or the slot,
        /// <see cref="InputEvent.Y"/> the option's value.
        /// </summary>
        Overlay,
    }

    /// <summary>Raw input the host passes to <see cref="SequenceRunner.Advance"/>.</summary>
    public readonly struct InputEvent
    {
        public InputKind Kind { get; }
        public int Code { get; }
        /// <summary>A second and third value, by kind (see <see cref="InputKind"/>); 0 for the others.</summary>
        public int X { get; }
        public int Y { get; }

        public InputEvent(InputKind kind, int code)
        {
            Kind = kind;
            Code = code;
            X = 0;
            Y = 0;
        }

        public InputEvent(InputKind kind, int code, int x, int y)
        {
            Kind = kind;
            Code = code;
            X = x;
            Y = y;
        }

        public static InputEvent Key(int code) => new InputEvent(InputKind.Key, code);
        public static InputEvent Mouse(int buttons) => new InputEvent(InputKind.Mouse, buttons);
        public static InputEvent Answer(int code) => new InputEvent(InputKind.Answer, code);
        public static InputEvent KeyDown(int scan) => new InputEvent(InputKind.KeyDown, scan);
        public static InputEvent KeyUp(int scan) => new InputEvent(InputKind.KeyUp, scan);
        public static InputEvent Pointer(int buttons, int column, int row) => new InputEvent(InputKind.Pointer, buttons, column, row);
        public static InputEvent Motion(int columns, int rows) => new InputEvent(InputKind.Motion, 0, columns, rows);
        public static InputEvent SightHit(int kind, int index) => new InputEvent(InputKind.SightHit, kind, index, 0);
        [NotOriginal(NotOriginalKind.Addition, "mouse look turns the view at once; the rules take the facing over in the next frame")]
        public static InputEvent Turn(int hundredths) => new InputEvent(InputKind.Turn, hundredths);
        [NotOriginal(NotOriginalKind.Addition, "with mouse look on the view's clicks go by mouse look's rules (InputState.MouseLook, Looking)")]
        public static InputEvent Look(bool on, bool looking) => new InputEvent(InputKind.Look, (on ? 1 : 0) | (looking ? 2 : 0));
        [NotOriginal(NotOriginalKind.Addition, "with mouse look on the right button puts down, so the next hand has a key")]
        public static InputEvent NextHand() => new InputEvent(InputKind.NextHand, 0);
        [NotOriginal(NotOriginalKind.Addition, "the switch between the original's handling and the fork's (PlayStyle)")]
        public static InputEvent Style(PlayStyle style) => new InputEvent(InputKind.Style, (int)style);
        [NotOriginal(NotOriginalKind.Addition, "the player's settings of the rules (GameState.UseRules)")]
        public static InputEvent Rules(int walkingPace, EnemyPace enemies, bool pauseOnSight, bool autosave) =>
            new InputEvent(InputKind.Rules, walkingPace, (int)enemies, (pauseOnSight ? 1 : 0) | (autosave ? 2 : 0));
        [NotOriginal(NotOriginalKind.Addition, "the presentation draws the menu over the play screen and tells what was chosen in it")]
        public static InputEvent Overlay(int choice, int x = 0, int y = 0) => new InputEvent(InputKind.Overlay, choice, x, y);

        public override string ToString() => X == 0 && Y == 0 ? $"{Kind}({Code})" : $"{Kind}({Code}, {X}, {Y})";
    }
}
