// SPDX-License-Identifier: GPL-3.0-only
// The voice Stone Prophet's party hears at the fixtures of one type.
using System;
using DreamForge.Core;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public static class ProphetVoice
    {
        /// <summary>The fixture that speaks, and how near the party has to be, on each axis, in 1/65536 of a cell.</summary>
        public const int Fixture = 0xe8, Near = 0x40000;

        /// <summary>Each frame: a fixture that speaks does so once, as the party sees its cell and is near; the game goes on meanwhile.</summary>
        [PortedFrom("prophet-code2", "0x000384ec, 0x0002c4c0")]
        [OriginalBug("DF-E642", "a voice longer than one buffer of the driver broke off, since the main loop never filled the next one", "it is heard to its end, as every voice here (session, 23 December 2026)", "0x000384ec, 0x0003d010, 0x0004b4d8")]
        public static void Step(GameState g)
        {
            if (g.Here == null) return;
            foreach (var f in g.Here.Fixtures)
            {
                if (f.Type != Fixture || (f.Flags & ProphetRecords.SpokenBit) != 0 || !Monsters.InView(g, f.Cell)) continue;
                if (Math.Abs(f.Col - g.PartyX) > Near || Math.Abs(f.Row - g.PartyY) > Near) continue;
                SoundQueue.PlayVoice(g, g.Level >= 0xe && g.Level <= 0x11 ? 0x1b7 : g.Level >= 0x15 && g.Level <= 0x17 ? 0x1b8 : 0x1b9);
                f.Flags |= ProphetRecords.SpokenBit;
            }
        }
    }
}
