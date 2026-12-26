// SPDX-License-Identifier: GPL-3.0-only
// The saves the game makes by itself (GameState.AutosaveNow): in every new area and every 10 minutes of play, into slots of
// their own by turns (SaveGames.FirstAuto to LastAuto). A due save waits while the party is in danger and is made up for.
using System;
using System.Collections.Generic;
using DreamForge.Core;

namespace DreamForge.Simulation
{
    /// <summary>When the game saves by itself next. No save holds it; a load starts it anew (<see cref="Restart"/>).</summary>
    public sealed class AutosaveState
    {
        /// <summary>The level counted as reached, -1 before a new game's first.</summary>
        public int Area = -1;
        /// <summary>The main loop's rounds since the last save by itself.</summary>
        public int Rounds;
        public bool Due;

        /// <summary>As if just saved in level <paramref name="area"/>.</summary>
        public void Restart(int area)
        {
            Area = area;
            Rounds = 0;
            Due = false;
        }
    }

    [NotOriginal(NotOriginalKind.Addition, "Thomas, 25.12.2026: the game saves by itself in every new area and every 10 minutes")]
    public static class Autosave
    {
        /// <summary>The save's name in its file; the menu shows its own word for it.</summary>
        public const string Name = "AUTOSAVE";

        /// <summary>10 minutes in rounds of the main loop, each <see cref="GameState.FrameTicks"/> ticks of 65536 / 1193182 seconds.</summary>
        public static int Interval(GameState g) => (int)(10 * 60 * 1193182L / 65536 / Math.Max(1, g.FrameTicks));

        /// <summary>For the main loops, once a round where the quick save's key is read: no conversation, film or menu runs there, so only play on the screen counts.</summary>
        public static IEnumerable<Request> EachRound(GameState g)
        {
            var a = g.Autosaving;
            if (!g.AutosaveNow || g.SaveStore == null || g.SaveLayout == null || g.Here == null)
            {
                a.Restart(g.Level);
                yield break;
            }
            if (++a.Rounds >= Interval(g)) a.Due = true;
            if (a.Area != g.Level)
            {
                a.Area = g.Level;
                a.Due = true;
                yield break;        // the next round has drawn the area: what is in view there, and the save's picture
            }
            if (!a.Due || Waits(g)) yield break;
            a.Restart(g.Level);     // after a failure too: the next try is at the next time
            if (!SaveGames.Save(g, g.SaveStore, NextSlot(g.SaveStore), Name)) g.PostMessage(g.ProgramGerman ? "Automatisches Speichern fehlgeschlagen." : "Could not autosave.");
        }

        // A save made now would be one of a lost party, would lose what is about to happen, or be one in a fight.
        static bool Waits(GameState g) => CombatRules.PartyAllDown(g) || g.PendingStoryEvent != 0 || g.DropToCheck != -1 || Rest.EnemyNear(g);

        /// <summary>The slot the next save goes into: the first empty one, else the one saved longest ago.</summary>
        public static int NextSlot(ISaveStore store)
        {
            int next = SaveGames.FirstAuto;
            var oldest = DateTime.MaxValue;
            for (int slot = SaveGames.FirstAuto; slot <= SaveGames.LastAuto; slot++)
            {
                if (!(store.SavedAt(slot) is { } at)) return slot;
                at = at.ToUniversalTime();      // no hour twice or left out when the clocks change
                if (at >= oldest) continue;
                oldest = at;
                next = slot;
            }
            return next;
        }
    }
}
