// SPDX-License-Identifier: GPL-3.0-only
// One game frame of the world (revenloft-re src/game/monster/monster.c world_step): the figures' timers and action
// states with their attacks (CombatFlow), walking and fluttering (Monsters), the frames of standing figures and of the
// fixtures, the thrown items in flight and the missiles (Missiles).
using System.Collections.Generic;
using DreamForge.Core;

namespace DreamForge.Simulation
{
    public static class WorldStep
    {
        // Bits of a figure's flag word (include/records.h struct monster +0x08 and +0x0b; include/codes.h).
        const int GlowBit = 0x08, SlowBit = 0x80, AmbientBit = 0x04000000, AiBits = 0x30000000, ErraticBit = 0x40000000;

        /// <summary>
        /// Advances the world by one frame. While the world is active each present figure counts its timer down; at 0 it
        /// stops glowing and acts by its state: 1 attacks (<see cref="CombatFlow.MonsterAttack"/>; state 2, the type's
        /// wait), 2 recovers (state 0, 7), 3 stops fleeing and acts as 0: a figure that hunts or wanders walks
        /// (<see cref="Monsters.Move"/>), a fluttering one flutters (<see cref="Monsters.MoveAmbient"/>), any other steps
        /// through its type's frames; then the type's wait. A slow figure waits three times as long. Every fixture but the
        /// secret door steps through its type's frames. Every floor item in flight moves a step
        /// (<see cref="ThrownItems.Step"/>); one that is done leaves the list. Then the missiles
        /// (<see cref="Missiles.WorldStep"/>). A sequence: an attack, a thrown item's or a missile's hit draw frames and wait.
        /// At a figure pace below the original's the figures take their turn only in a share of the world steps
        /// (<see cref="FiguresTakeTurn"/>); the fixtures, the items in flight and the missiles step every time.
        /// In a game whose figures walk freely they act by the clock instead (<see cref="WorldNumbers.FigureStep"/>), and their pace
        /// is in their waiting time.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/monster/monster.c", "world_step")]
        [NotOriginal(NotOriginalKind.Addition, "a fixture type without frames keeps its frame (the original divides by 0); without a level nothing steps")]
        [NotOriginal(NotOriginalKind.Addition, "the figures take their turn at the game's figure pace (GameState.FigurePace, FiguresTakeTurn); at the original's pace in every world step")]
        [NotOriginal(NotOriginalKind.Addition, "the presentation redraws the figures and floor items after a figure attacked, walked or fluttered, while an item flies or a missile is in the list (FiguresChanged)")]
        [OriginalBug("DF-E7", "found in the fork's port, not in revenloft-re's list: a flight that ended removed the record at the item's index, also when " +
                              "a drop into the full list had moved the records, so another record went and the item stayed",
                     "the item's own record leaves the list wherever it now is", "src/game/monster/monster.c:451-455")]
        public static IEnumerable<Request> Step(GameState g)
        {
            var here = g.Here;
            if (here == null) yield break;
            bool acted = false;
            if (g.WorldActive != 0 && g.Numbers.FiguresWalkFreely)
            {
                for (int i = 0; i < here.Monsters.Count; i++)
                {
                    acted |= g.Numbers.FigureStep(g, i, out var happens);
                    if (happens == FigureEvent.Strikes && g.Numbers.FiguresFight) yield return Request.Call(g.Numbers.FigureBlow(g, i));
                    if (happens == FigureEvent.Fell && g.Story != null) yield return Request.Call(g.Story.FigureFell(i));
                }
            }
            else if (g.WorldActive != 0 && FiguresTakeTurn(g))
            {
                var monsters = here.Monsters;
                for (int i = 0; i < monsters.Count; i++)
                {
                    var m = monsters[i];
                    if (m.Absent) continue;
                    if (m.Timer != 0)
                    {
                        m.Timer = (short)(m.Timer - 1);
                        continue;
                    }
                    var type = g.TypeNumbered(m.Type);
                    if ((m.Flags & GlowBit) != 0) m.Flags &= ~GlowBit;
                    switch (m.State)
                    {
                        case 1:
                            m.State = 2;
                            acted = true;
                            yield return Request.Call(CombatFlow.MonsterAttack(g, i));
                            Wait(m, type.Wait);
                            break;
                        case 2:
                            m.State = 0;
                            Wait(m, 7);
                            break;
                        case 3:
                        case 0:
                            m.State = 0;
                            if ((m.Flags & (AiBits | ErraticBit)) != 0)
                            {
                                Monsters.Move(g, m, type, i);
                                acted = true;
                            }
                            else if ((m.Flags & AmbientBit) != 0)
                            {
                                Monsters.MoveAmbient(g, m, type, i);
                                acted = true;
                            }
                            else if (type.Frames != 0) m.Frame = (m.Frame + 1) % type.Frames;
                            Wait(m, type.Wait);
                            break;
                    }
                }
            }
            foreach (var f in here.Fixtures)
            {
                if (f.Type == g.Numbers.SecretDoorFixture) continue;
                int frames = f.Type < g.FixtureFrames.Length ? g.FixtureFrames[f.Type] : 0;
                if (frames != 0) f.Frame = (f.Frame + 1) % frames;
            }
            var items = here.FloorItems;
            bool flew = false;
            var done = new Out<bool>();
            for (int i = 0; i < items.Count; i++)
            {
                if (!items[i].Flying) continue;
                flew = true;
                var e = items[i];
                yield return Request.Call(ThrownItems.Step(g, e, true, done));
                if (done.Value)
                {
                    int at = items.IndexOf(e);      // a drop into the full list may have moved it (or pushed it out)
                    if (at >= 0) items.RemoveAt(at);
                    else at = 0;                     // pushed out from the front: it was the first
                    i = at - 1;
                }
            }
            if (g.Missiles.Count != 0) acted = true;
            yield return Request.Call(Missiles.WorldStep(g));
            if (flew || acted) g.FiguresChanged++;     // the presentation redraws the figures and floor items
        }

        /// <summary>
        /// Do the figures take their turn in this world step? At the original's pace (<see cref="GameState.FigurePace"/>
        /// outside 1 to 99) always, and nothing is counted. Else the pace is added to <see cref="GameState.FigurePaceRest"/>;
        /// from 100 on they do and 100 comes off. Pace 50 gives a turn every second world step, 40 two in five, without
        /// chance. The world steps until the next turn: (100 - rest + pace - 1) / pace.
        /// </summary>
        [NotOriginal(NotOriginalKind.Addition, "the figures' pace, Thomas, 17.12.2026: 'die geschwindigkeit im spiel eben war viel zu hoch', 'Der ganze Kampf'")]
        public static bool FiguresTakeTurn(GameState g)
        {
            int pace = g.FigurePaceNow;
            if (pace <= 0 || pace >= 100) return true;
            g.FigurePaceRest += pace;
            if (g.FigurePaceRest < 100) return false;
            g.FigurePaceRest -= 100;
            return true;
        }

        static void Wait(PlacedObject m, int ticks) => m.Timer = (short)((m.Flags & SlowBit) != 0 ? ticks * 3 : ticks);
    }
}
