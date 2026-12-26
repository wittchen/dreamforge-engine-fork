// SPDX-License-Identifier: GPL-3.0-only
// The pause when an enemy comes into view (EnemySight): once for each appearance, only for what the player sees as an
// enemy, and without touching the game.
using System;
using System.Collections.Generic;
using System.Linq;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;
using NUnit.Framework;

namespace DreamForge.Tests.World
{
    public class EnemySightTests
    {
        const int Middle = 0x80, Size = 0x200;
        const int Peaceful = 5;

        // One enemy, figure 0, whose place in the picture Draw gives; the other figures of the test world are away.
        static GameState World(PlayStyle style = PlayStyle.Modern, bool wanted = true)
        {
            var g = TestWorld.New();
            foreach (var m in g.Here.Monsters.Skip(1)) m.Absent = true;
            g.MonsterTypes = g.MonsterTypes.Concat(new[] { new MonsterType(), new MonsterType() }).ToArray();     // 4 and 5 are not hostile
            g.UseStyle(style);
            g.UseRules(100, EnemyPace.Normal, wanted, false);
            g.Rays.Level = g.Level;
            g.Rays.Columns = new ViewColumn[0x100];
            return g;
        }

        // The frame's picture, with the figures of the level at a column or with none, and the check after it: whether it asks for the pause.
        static bool Frame(GameState g, bool inView = true, int column = Middle, DrawTables tables = null, int size = Size)
        {
            var scene = new DrawScene
            {
                MonsterTypes = g.MonsterTypes, Monsters = g.Here.Monsters, InView = _ => inView,
                Project = (int row, int col, ref int at, out int s) => { at = column; s = size; },
            };
            if (tables != null) scene.Tables = tables;
            g.DrawList.Build(scene);
            g.PauseRequested = 0;
            EnemySight.AfterFrame(g);
            return g.PauseRequested != 0;
        }

        /// <summary>The first frame with the enemy asks for the pause, the next ones don't, nor does one that was gone for less than five seconds; after them it is a new one.</summary>
        [Test]
        public void ThePauseComesOnceForEachAppearance()
        {
            var g = World();
            Assert.That(Frame(g, inView: false), Is.False, "nobody there");
            Assert.That(Frame(g), Is.True, "it comes into view");
            for (int i = 0; i < 200; i++) Assert.That(Frame(g), Is.False, $"still there, frame {i}");
            for (int i = 1; i < EnemySight.QuietFrames; i++) Assert.That(Frame(g, inView: false), Is.False);
            Assert.That(Frame(g), Is.False, "back too soon");
            for (int i = 0; i < EnemySight.QuietFrames; i++) Assert.That(Frame(g, inView: false), Is.False);
            Assert.That(Frame(g), Is.True, "a new one");
        }

        static readonly (string What, Action<GameState> Hide, Action<GameState> Show)[] NoEnemy =
        {
            ("of a peaceful type", g => g.Here.Monsters[0].Type = Peaceful, g => g.Here.Monsters[0].Type = 0),
            ("won over", g => { g.Combat.PeacefulBit = 0x40; g.Here.Monsters[0].Flags |= 0x40; }, g => g.Here.Monsters[0].Flags = 0),
            ("dead", g => g.Here.Monsters[0].Dead = true, g => g.Here.Monsters[0].Dead = false),
            ("dying", g => g.Here.Monsters[0].Walk = new FigureWalkState { State = FigureWalkState.Dying }, g => g.Here.Monsters[0].Walk.State = 0),
            ("behind the wall", g => g.Rays.Columns[Middle].Height = Size + 1, g => g.Rays.Columns[Middle].Height = Size),
            ("of the level just left", g => g.Rays.Level = 7, g => g.Rays.Level = g.Level),
            ("before a scene", g => g.PendingStoryEvent = 1, g => g.PendingStoryEvent = 0),
            ("not to pause for", g => g.UseRules(100, EnemyPace.Normal, false, false), g => g.UseRules(100, EnemyPace.Normal, true, false)),
            ("in the original's style", g => g.UseStyle(PlayStyle.Original), g => g.UseStyle(PlayStyle.Modern)),
        };

        static IEnumerable<string> NoEnemies => NoEnemy.Select(c => c.What);

        /// <summary>No pause for a figure that is no enemy the player sees; for the same figure as an enemy it comes.</summary>
        [TestCaseSource(nameof(NoEnemies))]
        public void NoPauseForAFigure(string what)
        {
            var (_, hide, show) = NoEnemy.First(c => c.What == what);
            var g = World();
            hide(g);
            Assert.That(Frame(g), Is.False, what);
            show(g);
            Assert.That(Frame(g), Is.True, "as an enemy in view");
        }

        /// <summary>A figure whose middle lies beside the window is not in the picture yet.</summary>
        [TestCase(-1)]
        [TestCase(0x100)]
        public void NoPauseBesideTheWindow(int column)
        {
            var g = World();
            Assert.That(Frame(g, column: column), Is.False);
            Assert.That(Frame(g), Is.True);
        }

        /// <summary>Stone Prophet's invisible enemies stay in the draw list without a picture: the pause gives none away, but comes for a party that sees them.</summary>
        [Test]
        public void ThePauseGivesNoInvisibleEnemyAway()
        {
            var g = World();
            var m = g.Here.Monsters[0];
            m.Flags |= ProphetFigures.InvisibleBit;
            var tables = new DrawTables { Unseen = (figure, sees) => ProphetDrawList.Numbers(new DrawTables()).Unseen(figure, sees || g.Rays.SeesInvisible) };
            Assert.That(Frame(g, tables: tables), Is.False);
            Assert.That(g.DrawList.Count, Is.EqualTo(1), "it is in the list");
            g.Rays.SeesInvisible = true;
            Assert.That(Frame(g, tables: tables), Is.True);
        }

        /// <summary>In Stone Prophet's fog a far enemy is drawn all black: the pause waits until it can be seen, and is not used up before.</summary>
        [Test]
        public void ThePauseWaitsUntilTheEnemyLeavesTheDark()
        {
            var g = World();
            g.View = ViewTables.ParseAngles(new byte[ViewTables.AnglesBytes]);
            g.ViewLayout = ProphetView.Layout;
            g.Scene.Fog = true;
            const int near = 0x400;
            Assert.That(Frame(g, size: 0x100), Is.False, "far off in the dark");
            Assert.That(Frame(g, size: near), Is.True, "near the party's light");
            g.EnemyKnownFor = 0;
            g.Scene.Fog = false;
            g.Scene.Ambient = 0;
            Assert.That(Frame(g, size: 0x100), Is.True, "without the fog, by day");
        }

        /// <summary>The check draws no random number and leaves the figures as they are.</summary>
        [Test]
        public void TheCheckOnlyReads()
        {
            var g = World();
            var m = g.Here.Monsters[0];
            Frame(g, inView: false);
            var before = (m.Flags, m.State, m.Timer, m.Row, m.Col, m.Frame, m.Hp);
            g.Random.Seed(5);
            Assert.That(Frame(g), Is.True);
            int next = g.Random.Next();
            g.Random.Seed(5);
            Assert.That(next, Is.EqualTo(g.Random.Next()));
            Assert.That((m.Flags, m.State, m.Timer, m.Row, m.Col, m.Frame, m.Hp), Is.EqualTo(before));
        }
    }
}
