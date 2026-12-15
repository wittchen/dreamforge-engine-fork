// SPDX-License-Identifier: GPL-3.0-only
// Strahd's Possession: the play screen's click areas and movement zones in the profile (PlayScreenControls). Points
// as (x = column, y = row) on the 320 x 400 screen; expected values read from revenloft-re
// (src/game/world/interact_data.c g_click_boxes, src/engine/input/mouse_data.c g_move_panel_zones and
// g_view_click_zones, the axes in src/app/code2/main.c; commit 10017b3), whose tables are written as row, column.
using DreamForge.Games;
using DreamForge.Simulation;
using NUnit.Framework;

namespace DreamForge.Tests
{
    public class StrahdControlsTests
    {
        static readonly PlayScreenControls Controls = StrahdsPossession.Profile.Screen.Controls;

        static (ScreenAction, int, int) Area(int x, int y)
        {
            var a = Controls.AreaAt(x, y);
            return (a.Action, a.Member, a.Index);
        }

        [Test]
        public void ClickAreas()
        {
            Assert.That(Area(160, 100).Item1, Is.EqualTo(ScreenAction.View), "3D view");
            Assert.That(Area(10, 290), Is.EqualTo((ScreenAction.Hand, 0, 0)), "hand 0 of member 0");
            Assert.That(Area(28, 290), Is.EqualTo((ScreenAction.Caster, 0, 0)), "caster icon of member 0");
            Assert.That(Area(45, 290), Is.EqualTo((ScreenAction.Hand, 0, 1)), "hand 1 of member 0");
            Assert.That(Area(305, 290), Is.EqualTo((ScreenAction.Hand, 3, 1)), "hand 1 of member 3");
            Assert.That(Area(30, 350), Is.EqualTo((ScreenAction.Portrait, 0, 0)), "portrait 0");
            Assert.That(Area(54, 350), Is.EqualTo((ScreenAction.SpellBar, -1, 0)), "spell bar 0");
            Assert.That(Area(265, 350), Is.EqualTo((ScreenAction.SpellBar, -1, 1)), "spell bar 1");
            Assert.That(Area(160, 282).Item1, Is.EqualTo(ScreenAction.StepToggle), "compass window: step mode");
            Assert.That(Area(130, 300).Item1, Is.EqualTo(ScreenAction.MovePanel), "movement panel");
            Assert.That(PlayScreenControls.MoveAt(Controls.PanelZones, 130, 300), Is.EqualTo(Move.None), "movement panel outside its zones");
            // edges are included
            Assert.That(Area(195, 391).Item1, Is.EqualTo(ScreenAction.MovePanel), "(195, 391)");
            Assert.That(Area(196, 391).Item1, Is.EqualTo(ScreenAction.None), "(196, 391)");
            Assert.That(Area(287, 259).Item1, Is.EqualTo(ScreenAction.View), "(287, 259)");
            Assert.That(Area(288, 259).Item1, Is.EqualTo(ScreenAction.None), "(288, 259)");
        }

        [Test]
        public void MovementPanel()
        {
            var points = new[] { (160, 300), (137, 325), (183, 325), (160, 340), (137, 360), (183, 360), (160, 375) };
            var moves = System.Array.ConvertAll(points, p => PlayScreenControls.MoveAt(Controls.PanelZones, p.Item1, p.Item2));
            Assert.That(moves, Is.EqualTo(new[] { Move.Forward, Move.TurnLeft, Move.TurnRight, Move.Forward, Move.StrafeLeft, Move.StrafeRight, Move.Back }));
        }

        [Test]
        public void ViewZonesInThirds()
        {
            var points = new[] { (40, 10), (160, 10), (280, 10), (40, 120), (280, 120), (160, 120), (40, 220), (160, 220), (280, 220), (40, 88) };
            var moves = System.Array.ConvertAll(points, p => PlayScreenControls.MoveAt(Controls.ViewZones, p.Item1, p.Item2));
            Assert.That(moves, Is.EqualTo(new[]
            {
                Move.ForwardTurnLeft, Move.Forward, Move.ForwardTurnRight, Move.TurnLeft, Move.TurnRight, Move.None,
                Move.StrafeLeft, Move.Back, Move.StrafeRight,
                Move.ForwardTurnLeft,   // row 88 belongs to the top row: the first zone wins
            }));
            Assert.That(PlayScreenControls.ZoneAt(Controls.ViewZones, 280, 220), Is.EqualTo(7), "zone 7 (cursor 10)");
        }
    }
}
