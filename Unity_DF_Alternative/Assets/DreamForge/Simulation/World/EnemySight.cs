// SPDX-License-Identifier: GPL-3.0-only
// The pause when an enemy comes into view (GameState.PauseOnSightNow).
using DreamForge.Core;

namespace DreamForge.Simulation
{
    [NotOriginal(NotOriginalKind.Addition, "Thomas, 25.12.2026: the game pauses when an enemy comes into view, if the player wants it")]
    public static class EnemySight
    {
        /// <summary>For how many frames of the main loop no enemy must have been in view before one counts as new: about five seconds.</summary>
        public const int QuietFrames = 45;

        /// <summary>
        /// For the main loops, right after their frame: asks for the pause when an enemy is in the picture and none was for
        /// <see cref="QuietFrames"/>. Only reads what was drawn: it changes no figure and draws no random number. Menus,
        /// conversations, films and the pause itself run inside a frame of the loop and count for nothing.
        /// </summary>
        public static void AfterFrame(GameState g)
        {
            // a scene that comes now goes first, and the picture may still be of the level just left
            if (!g.PauseOnSightNow || g.PendingStoryEvent != 0 || g.Here == null || g.Rays.Level != g.Level) return;
            if (AnyInView(g))
            {
                if (g.EnemyKnownFor == 0) g.PauseRequested = 1;
                g.EnemyKnownFor = QuietFrames;
            }
            else if (g.EnemyKnownFor > 0) g.EnemyKnownFor--;
        }

        static bool AnyInView(GameState g)
        {
            for (int i = 0; i < g.DrawList.Count; i++)
            {
                var e = g.DrawList[i];
                if (e.Kind == SpriteKind.Monster && e.Index < g.Here.Monsters.Count && IsEnemy(g, g.Here.Monsters[e.Index]) && IsShown(g, e) && !InTheDark(g, e)) return true;
            }
            return false;
        }

        /// <summary>A living figure of a hostile type that is not won over.</summary>
        static bool IsEnemy(GameState g, PlacedObject m) =>
            !m.Absent && !m.Dead && m.Walk?.State != FigureWalkState.Dying && (m.Flags & g.Combat.PeacefulBit) == 0 && SpellRules.HostileFigure(g, m);

        /// <summary>Whether it is drawn (an unseen one has no picture, <see cref="DrawTables.Unseen"/>) with its middle in the window and before the wall there.</summary>
        static bool IsShown(GameState g, in DrawEntry e)
        {
            var columns = g.Rays.Columns;
            if (e.Image < 0 || e.Column < 0 || e.Column >= columns.Length) return false;
            return columns[e.Column].SeeThrough != 0 || columns[e.Column].Height <= e.Distance;
        }

        /// <summary>P: the darkest step of its colour tables (<see cref="ViewLayout.ShadeTables"/>) is a single colour, so a figure drawn with it can't be told from the dark; a mark over it can (<see cref="DrawEntry.Marked"/>).</summary>
        static bool InTheDark(GameState g, in DrawEntry e)
        {
            if (g.ViewLayout?.ShadeTables == null || g.View == null || e.Marked) return false;
            var s = g.Scene;     // the frame just drawn
            var shades = RowShade.Build(g.View, g.ViewLayout.LightLevelScale, s.Ambient, s.LightBoost + s.PartyLight, 1, s.PartyDarkness, s.Fog);
            return SpriteShade.Pair(shades, e.Size, e.Shade, e.Light) == 0x808;
        }
    }
}
