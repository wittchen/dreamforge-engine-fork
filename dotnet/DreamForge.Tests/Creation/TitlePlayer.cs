// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;

namespace DreamForge.Tests.Creation
{
    /// <summary>The player: moves, clicks and types, and the state runs on.</summary>
    public class TitlePlayer
    {
        public readonly GameState G;
        public readonly List<GameEvent> Events = new List<GameEvent>();
        readonly SequenceRunner runner;
        Request last;

        public TitlePlayer(GameProfile game, Func<string, byte[]> read, Func<GameState, IEnumerable<Request>> sequence)
        {
            G = GameWorld.Create(game, LevelsFile.Open(GameData.Require(game.Key, "LEVELS.DAT")), read);
            runner = new SequenceRunner(sequence(G), G);
            last = runner.Advance(0, null);
        }

        public bool Done => last.Kind == RequestKind.Done;

        public void Wait(int ticks, params InputEvent[] input)
        {
            for (int k = 0; k < ticks && !Done; k++)
            {
                last = runner.Advance(1, k == 0 ? input : null);
                while (G.Events.TryTake(out var e)) Events.Add(e);
            }
        }

        public void Move(int row, int col) => Wait(3, InputEvent.Pointer(0, col, row));

        public void Click(int row, int col, int button = Mouse.ButtonLeft)
        {
            Move(row, col);
            Wait(2, InputEvent.Pointer(button, col, row));
            Wait(16, InputEvent.Pointer(0, col, row));
        }

        public void Escape()
        {
            Wait(1, InputEvent.KeyDown(1));
            Wait(16, InputEvent.KeyUp(1));
        }

        public void Type(string text)
        {
            foreach (char c in text) Wait(2, InputEvent.Key(c));
            Wait(16, InputEvent.Key(TextEntry.Enter));
        }
    }
}
