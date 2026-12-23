// SPDX-License-Identifier: GPL-3.0-only
// Stone Prophet: what the cells do that the party enters or touches: pits, exits that open at a height, fields that push, turn
// or poison. The addresses are the original program's (prophet-code2).
using System;
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public static class ProphetCells
    {
        const int Floor = MenzoHeight.Floor, Highest = MenzoHeight.Highest;
        /// <summary>An exit in a wall counts the party as below up to here and as above from here.</summary>
        const int WallMiddle = 0x12a;
        const int HazardBit = 0x2000;
        /// <summary>The sound of a floor trigger that has one.</summary>
        const int TriggerSound = 0x3d;
        /// <summary>The region of the desert in which companion 7's rule is asked.</summary>
        const int Region9 = 9;

        /// <summary>The way through a wall that is an exit or a pit (<see cref="WorldNumbers.PassageTouched"/>).</summary>
        [PortedFrom("prophet-code2", "0x0004f038")]
        public static IEnumerable<Request> Touched(GameState g, int col, int row, CellRecord cell, Out<int> result)
        {
            if (!Allowed(g, col, row)) yield break;
            if (cell.Kind == g.LevelLayout.PitKind)
            {
                if (!IsOpen(cell)) yield break;
                result.Value = 1;
                if (g.PartyHeight != Floor) yield break;
                result.Value = 2;
                yield return Request.Call(FallThrough(g, col, row, cell));
                yield break;
            }
            if (!cell.Enabled || !(cell.ClickRow == 2 || (cell.ClickRow == 0 ? g.PartyHeight <= WallMiddle : g.PartyHeight >= WallMiddle))) yield break;
            result.Value = 2;
            yield return Request.Call(Leave(g, col, row, cell));
        }

        /// <summary>What the cell the party has just entered does (<see cref="WorldNumbers.CellEntered"/>).</summary>
        [PortedFrom("prophet-code2", "0x0004f644")]
        public static IEnumerable<Request> Entered(GameState g, int col, int row, CellRecord cell)
        {
            var hooks = (ProphetHooks)g.Story;
            if (hooks.PushLeft > 0) hooks.PushLeft--;
            if (g.Level == ProphetDesert.Level)
            {
                if (g.Here.Data.RegionAt(col, row) == Region9) yield return Request.Call(ProphetStory.Companion7Arrives(g, hooks));
                if (ProphetDesert.OneRow(g)) yield return Request.Call(ProphetHeight.Sink(g));
                yield return Request.Call(ProphetDesert.Edge(g, hooks));
                yield return Request.Call(ProphetFilmsEnd.Arrived(g, hooks, g.Level));
            }
            bool outside = !hooks.OnHazard;
            hooks.OnHazard = IsHazard(g, col, row);
            if (hooks.OnHazard && outside) yield return Request.Call(ProphetCompanions.Says(g, 3, 0x2b9, 0xd6, 0x11));
            if (hooks.OnHazard) yield return Request.Call(Hazard(g));
            if (cell == null) yield break;
            if (cell.Kind == CellObjects.KindMarker)
            {
                if ((cell.Flags & 8) != 0) SoundQueue.Queue(g, g.WorldSoundBase + TriggerSound, SoundQueue.FullVolume, 0, 1);
                if (cell.Enabled) yield return Request.Call(TriggerScripts.Run(g, cell.Trigger));
            }
            else if (cell.Kind == CellObjects.KindSpinner)
            {
                if (!cell.Enabled || g.PartyHeight != Floor) yield break;
                Cry(g, false);
                if (cell.Arg6 == 0) g.Facing = (g.Facing + 180) % 360;
                else g.ViewSpin = 1;
            }
            else if (cell.Kind == g.LevelLayout.PushKind)
            {
                if (!cell.Enabled || g.PartyHeight != Floor) yield break;
                Cry(g, false);
                hooks.PushLeft = cell.Arg7;
                if (cell.Arg6 < 4) hooks.PushAngle = cell.Arg6 switch { 0 => 90, 1 => 0, 2 => 270, _ => 180 };
            }
            else if (cell.Kind == g.LevelLayout.PitKind)
            {
                if (IsOpen(cell) && g.PartyHeight == Floor && Allowed(g, col, row)) yield return Request.Call(FallThrough(g, col, row, cell));
            }
            else if (g.Here.Objects.IsExit(cell) && cell.Enabled)
            {
                if (!Allowed(g, col, row))
                {
                    var m = g.Motion;
                    g.PartyY = m.PreviousY;
                    g.PartyX = m.PreviousX;
                    m.LastRow = g.PartyY >> 16;
                    m.LastCol = g.PartyX >> 16;
                }
                else if (cell.ClickRow >= 1 && g.PartyHeight == Highest || (cell.ClickRow == 0 || cell.ClickRow == 2) && g.PartyHeight == Floor)
                    yield return Request.Call(Leave(g, col, row, cell));
            }
        }

        /// <summary>The time of a fall: a view of 0x100 rows rolls up by 0x20 a tick.</summary>
        const int ViewRows = 0x100, RollStep = 0x20;

        static bool IsOpen(CellRecord pit) => (pit.Flags & 3) != 0;

        static IEnumerable<Request> Leave(GameState g, int col, int row, CellRecord exit)
        {
            var to = ExitDestination.Of(exit, g.LevelLayout.ExitTarget);
            yield return Request.Call(ProphetFilmsEnd.WayTaken(g, (ProphetHooks)g.Story, col, row, to.X, to.Y, to.Level));
            yield return Request.Call(PartyMotion.Teleport(g, col, row, to.X, to.Y, to.Turn, to.Level));
        }

        [PortedFrom("prophet-code2", "0x0004f038, 0x00019d28")]
        [OriginalBug("DF-E342", "through a pit, a party still held up by a spell came out a hair below the floor, where it could neither walk nor fall", "it comes out on the floor (owner, 22 December 2026)", "0x0004f038")]
        static IEnumerable<Request> FallThrough(GameState g, int col, int row, CellRecord pit)
        {
            pit.Flags = (byte)(pit.Flags & ~3 | 1);
            var to = ExitDestination.Of(pit, g.LevelLayout.ExitTarget);
            var hooks = (ProphetHooks)g.Story;
            hooks.Falls = true;
            yield return Request.Call(PartyMotion.Teleport(g, col, row, to.X, to.Y, 0, to.Level));
            yield return Request.Call(Fallen(g, hooks));
            g.PartyHeight = Floor;
            yield return Request.Call(ProphetHeight.Fall(g));
        }

        /// <summary>
        /// The cry of a party that fell, where it comes out: before anything happens there, and over the sound of the way.
        /// Meanwhile the view from above the pit rolls upwards, a step a tick, until all is black; so it stays up to the next scene.
        /// </summary>
        [PortedFrom("prophet-code2", "0x0003413c")]
        internal static IEnumerable<Request> Fallen(GameState g, ProphetHooks hooks)
        {
            if (!hooks.Falls) yield break;
            hooks.Falls = false;
            Cry(g, true);
            for (int rows = RollStep; rows <= ViewRows; rows += RollStep)
            {
                g.Scene.RolledUp = rows;
                yield return Request.Frame(1);
            }
        }

        /// <summary>The ways the story opens: each needs its quest flags.</summary>
        [PortedFrom("prophet-code2", "0x0004efa4")]
        static bool Allowed(GameState g, int col, int row)
        {
            if (g.Level == 0x14 && col == 0x28 && row == 0xf || g.Level == 2 && col == 1 && row == 0x14) return g.TestQuestFlag(0x69) != 0 && g.TestQuestFlag(0x68) != 0;
            return g.Level != ProphetDesert.Level || col != 0xd || row != 0xe0 || g.TestQuestFlag(0x5b) != 0;
        }

        /// <summary>The party cries out, as it is pushed or turned, or falls: with the voice of most of those who can.</summary>
        [PortedFrom("prophet-code2", "0x0004f578")]
        static void Cry(GameState g, bool falls)
        {
            int balance = 0;
            foreach (var c in g.Party)
                if (c != null && c.Status < 0x1000 && (c.Status & 0x200) == 0) balance += c.Sex == 1 ? 1 : -1;
            bool first = balance != 0 ? balance > 0 : Monsters.Below(g, 100) > 50;
            SoundQueue.Play(g, g.WorldSoundBase + (first ? falls ? 0x5a : 0x5b : falls ? 0x5f : 0x39));
        }

        /// <summary>One step of the field that pushes the party. For the main loop, after the clock.</summary>
        [PortedFrom("prophet-code2", "0x0004fed4")]
        [OriginalBug("DF-E343", "a push went on in the next level, and one of no length never ended", "it ends with the level (owner, 22 December 2026), and none has no length (session)", "0x0004f644")]
        public static IEnumerable<Request> Push(GameState g, ProphetHooks hooks)
        {
            if (hooks.PushLeft > 0 && g.Here != null) yield return Request.Call(PartyMotion.MoveDir(g, hooks.PushAngle, 0x4000));
        }

        // ------------------------------------------------------------------ hazards

        public static bool IsHazard(GameState g, int col, int row)
        {
            var lv = g.Here.Data;
            return col >= 0 && row >= 0 && col < lv.Width && row < lv.Height && (lv.WordAt(lv.Width * row + col) & HazardBit) != 0;
        }

        const int WardEffect = 0x21, DiseaseWard = 0xb6, PoisonWardFlag = 0x64, ClassPaladin = 1;

        /// <summary>A cell of foul air: disease, poison or plain harm by the level, for those in the air as well.</summary>
        [PortedFrom("prophet-code2", "0x0004f644")]
        static IEnumerable<Request> Hazard(GameState g)
        {
            bool sickens = g.Level == 0x1f || g.Level == 0x14, poisons = g.Level == 0xc || g.Level == 0x11 || g.Level == 0x16 || g.Level == 0x17;
            for (int i = 0; i < GameState.PartySize; i++)
            {
                var c = g.Party[i];
                if (c == null || c.Status >= CombatRules.StatusDead || c.HasEffect(WardEffect)) continue;
                if (sickens)
                {
                    if (c.ClassIds[0] != ClassPaladin && !ProphetHooks.Has(g, c, DiseaseWard) && !CombatRules.SavingThrow(g, i)) c.Status |= CombatRules.StatusDiseased;
                }
                else if (poisons)
                {
                    if (g.TestQuestFlag(PoisonWardFlag) == 0 && !CombatRules.SavingThrow(g, i)) c.Status |= CombatRules.StatusPoisoned;
                }
                else
                {
                    g.PendingStoryEvent = 0x4e;
                    yield return Request.Call(CombatFlow.DamageMember(g, i, 2));
                }
            }
        }
    }
}
