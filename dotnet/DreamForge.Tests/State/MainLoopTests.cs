// SPDX-License-Identifier: GPL-3.0-only
// Strahd's main loop (revenloft-re src/app/code2/main.c game_main_loop): the movement intent from the keys, the
// velocities, the motion values, the spin of the view and the mouse look turn. The cases and their numbers are those of
// revenloft-re's main1 driver: accel 10 + k, decel 3 + k per axis k, velocity 3 = 2 and velocity 0 = -5 (odd loops) or
// 4, the key present on the first frame only.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;
using DreamForge.Tests.World;
using NUnit.Framework;

namespace DreamForge.Tests.State
{
    public class MainLoopTests
    {
        static GameState Driver(int loop, PlayStyle style = PlayStyle.Modern)
        {
            var g = new GameState { Facing = 100 };
            g.UseStyle(style);
            for (int k = 0; k < MotionState.Axes; k++)
            {
                g.Motion.Accel[k] = (short)(10 + k);
                g.Motion.Decel[k] = (short)(3 + k);
            }
            g.Motion.Velocity[3] = 2;
            g.Motion.Velocity[0] = (short)(loop % 2 == 1 ? -5 : 4);
            return g;
        }

        static void Hold(GameState g, params int[] keys)
        {
            foreach (int k in keys) g.Input.Held[g.Input.HeldCount++] = (byte)k;
        }

        /// <summary>Steps the loop to its next frame wait; the calls it yields on the way are not run, as nothing runs them here.</summary>
        static void NextFrame(IEnumerator<Request> frames)
        {
            do Assert.That(frames.MoveNext(), Is.True);
            while (frames.Current.Kind != RequestKind.Frame);
        }

        static string Motion(GameState g) => $"({g.Motion.Forward},{g.Motion.Turn},{g.Motion.Strafe})";
        static string Velocity(GameState g) => "(" + string.Join(",", g.Motion.Velocity) + ")";

        [TestCase(0, 0x48, 0, "(-14,0,0)", "(-6,0,0,0,0,0)")]
        [TestCase(1, 0x48, 0x47, "(-36,-48,0)", "(-15,-19,0,0,-19,0)")]
        [TestCase(3, 0x50, 0, "(14,0,0)", "(5,0,0,0,0,0)")]
        [TestCase(4, 0x50, 0x47, "(40,-38,0)", "(14,-15,0,0,0,-15)")]   // B761 kept: velocity 5 starts from 0
        [TestCase(6, 0x49, 0, "(2,27,0)", "(1,11,0,0,0,0)")]
        [TestCase(12, 0x4d, 0, "(2,0,34)", "(1,0,12,0,0,0)")]
        [TestCase(14, 0x4b, 0, "(2,0,-34)", "(1,0,-12,0,0,0)")]
        [TestCase(16, 0x4c, 0, "(0,0,0)", "(0,0,0,0,0,0)")]
        // PlayStyle.Original: main1's own numbers
        [TestCase(0, 0x48, 0, "(-15,0,0)", "(-6,0,0,0,0,0)", PlayStyle.Original)]
        [TestCase(1, 0x48, 0x47, "(-48,-48,0)", "(-19,-19,0,0,-19,0)", PlayStyle.Original)]
        [TestCase(3, 0x50, 0, "(12,0,0)", "(5,0,0,0,0,0)", PlayStyle.Original)]
        [TestCase(4, 0x50, 0x47, "(37,-38,0)", "(15,-15,0,0,0,-15)", PlayStyle.Original)]
        [TestCase(12, 0x4d, 0, "(2,0,12)", "(1,0,12,0,0,0)", PlayStyle.Original)]
        [TestCase(0, 0x48, 0x4b, "(-15,0,0)", "(-6,0,0,0,0,0)", PlayStyle.Original, Description = "two keys: the last one alone")]
        public void AKeyGivesTheFramesMotion(int loop, int key, int held, string motion, string velocity, PlayStyle style = PlayStyle.Modern)
        {
            var g = Driver(loop, style);
            if (held != 0) Hold(g, held);
            g.Input.Key = key;
            using var frames = StrahdMainLoop.Loop(g).GetEnumerator();
            NextFrame(frames);
            Assert.That((Motion(g), Velocity(g), g.Motion.IntentA), Is.EqualTo((motion, velocity, -1)), "first frame");
        }

        [Test]
        public void TheVelocityBrakesWhenTheKeyIsGone()
        {
            var g = Driver(0);
            g.Input.Key = 0x48;
            using var frames = StrahdMainLoop.Loop(g).GetEnumerator();
            NextFrame(frames);
            g.Input.Key = 0;
            NextFrame(frames);
            Assert.That((Motion(g), Velocity(g)), Is.EqualTo(("(-7,0,0)", "(-3,0,0,0,0,0)")), "second frame");
            NextFrame(frames);
            Assert.That((Motion(g), Velocity(g)), Is.EqualTo(("(0,0,0)", "(0,0,0,0,0,0)")), "third frame");
        }

        /// <summary>
        /// Two keys held together, the older one first, drive both walking axes at once, whichever came last; of two keys
        /// for one axis the last one counts, and step movement keeps to the last key.
        /// </summary>
        [TestCase(0x4b, 0x48, false, "(-14,0,-34)", true)]
        [TestCase(0x48, 0x4b, false, "(-14,0,-34)", true)]
        [TestCase(0x48, 0x51, false, "(-14,0,34)", true)]
        [TestCase(0x4d, 0x50, false, "(40,0,34)", true)]
        [TestCase(0x50, 0x48, false, "(-14,0,0)", false)]
        [TestCase(0x4b, 0x48, true, "(-14,0,0)", false)]
        public void TwoKeysTogetherDriveBothAxes(int older, int newest, bool steps, string motion, bool both)
        {
            var g = Driver(0);
            g.StepMovement = steps;
            Hold(g, older, newest);
            g.Input.Key = newest;
            using var frames = StrahdMainLoop.Loop(g).GetEnumerator();
            NextFrame(frames);
            Assert.That((Motion(g), g.Motion.BothAxes), Is.EqualTo((motion, both)));
        }

        /// <summary>One of the two keys let go: its axis runs out beside the other, and until it stands both steps are walked.</summary>
        [Test]
        public void ASlantRunsOutOnBothAxes()
        {
            var g = Driver(0);
            Hold(g, 0x4b, 0x48);
            g.Input.Key = 0x48;
            using var frames = StrahdMainLoop.Loop(g).GetEnumerator();
            NextFrame(frames);
            g.Input.Held[0] = 0x48;
            g.Input.HeldCount = 1;
            NextFrame(frames);
            Assert.That((g.Motion.Strafe, g.Motion.BothAxes), Is.EqualTo((-20, true)), "the sidestep brakes");
            NextFrame(frames);
            NextFrame(frames);
            Assert.That((g.Motion.Strafe, g.Motion.BothAxes), Is.EqualTo((0, false)), "it stands");
        }

        /// <summary>A preset speed on axis 4 or 5 is kept and accelerated and turns, the forward axis starts by itself; on axis 0 a preset brakes against the intent.</summary>
        [TestCase(0x49, 0x48, 4, 7, "(-24,52,0)", "(-10,21,0,0,21,0)")]
        [TestCase(0x50, 0x47, 5, 7, "(28,-20,0)", "(10,-8,0,0,0,-8)")]
        [TestCase(0x48, 0, 0, 20, "(20,0,0)", "(7,0,0,0,0,0)")]
        public void APresetVelocityCarriesOn(int key, int held, int axis, int preset, string motion, string velocity)
        {
            var g = Driver(0);
            g.Motion.Velocity[3] = 0;
            g.Motion.Velocity[0] = 0;
            g.Motion.Velocity[axis] = (short)preset;
            if (held != 0) Hold(g, held);
            g.Input.Key = key;
            using var frames = StrahdMainLoop.Loop(g).GetEnumerator();
            NextFrame(frames);
            Assert.That((Motion(g), Velocity(g)), Is.EqualTo((motion, velocity)));
        }

        /// <summary>The captured mouse's motion is the frame's motion; the velocities only brake.</summary>
        [TestCase(40, 0, "(100,0,0)")]
        [TestCase(0, -24, "(0,-30,0)")]
        public void TheCapturedMouseGivesTheMotion(int rows, int cols, string motion)
        {
            var g = Driver(0);
            g.Input.PointerMode = 0;
            using var frames = StrahdMainLoop.Loop(g).GetEnumerator();
            NextFrame(frames);     // the start of the loop reads the counters before the first frame
            short[] v = { 1, 8, 3, 5, 0, 0 };
            v.CopyTo(g.Motion.Velocity, 0);
            g.Input.MotionRow = rows;
            g.Input.MotionCol = cols;
            NextFrame(frames);
            Assert.That((Motion(g), Velocity(g)), Is.EqualTo((motion, "(0,4,0,0,0,0)")));
        }

        [Test]
        public void ASpinnerTurnsTheView()
        {
            var g = Driver(0);
            g.ViewSpin = 1;
            using var frames = StrahdMainLoop.Loop(g).GetEnumerator();
            NextFrame(frames);
            NextFrame(frames);
            Assert.That(g.Facing, Is.EqualTo(115), "15 degrees after the frame");
            g.StepMovement = true;
            g.Facing = 300;
            NextFrame(frames);
            Assert.That(g.Facing, Is.EqualTo(30), "a quarter turn in step movement");
        }

        /// <summary>
        /// A picture that took long: in step movement a key held at its end and let go by the next one turns or steps once,
        /// however long it took. Walking freely, and on a whole screen (a film), the time is made up for.
        /// </summary>
        [TestCase(0x49, 0, -90)]
        [TestCase(0x48, 1, 0)]
        public void InStepMovementATapAfterALongPictureCountsOnce(int key, int cells, int degrees)
        {
            for (int passed = 2; passed <= 40; passed++)
                for (int before = 0; before < 2; before++)
                {
                    var g = TestWorld.New();
                    (g.Facing, g.StepMovement, g.FrameTicks) = (180, true, StrahdMainLoop.FrameTicks);
                    int from = g.PartyY;
                    var runner = new SequenceRunner(StrahdMainLoop.Loop(g), g);
                    runner.Advance(before, null);
                    runner.Advance(Ticks.AtOnce(g, passed), new[] { InputEvent.KeyDown(key) });
                    runner.Advance(0, new[] { InputEvent.KeyUp(key) });
                    for (int k = 0; k < 10; k++) runner.Advance(1, null);
                    Assert.That((g.Facing, from - g.PartyY), Is.EqualTo((180 + degrees, TestWorld.Fx(cells, 0))), $"{passed} ticks, {before} before");
                }
            var other = new GameState { FrameTicks = StrahdMainLoop.FrameTicks };
            Assert.That((Ticks.AtOnce(other, 7), Ticks.AtOnce(other, 40)), Is.EqualTo((7, 18)), "walking freely");
            other.StepMovement = true;
            other.Screen.OpenFull();
            Assert.That(Ticks.AtOnce(other, 7), Is.EqualTo(7), "a whole screen");
        }

        static readonly object[] RealGames =
        {
            new object[] { StrahdsPossession.Profile, (Func<GameState, IEnumerable<Request>>)StrahdMainLoop.Loop },
            new object[] { Menzoberranzan.Profile, (Func<GameState, IEnumerable<Request>>)MenzoMainLoop.Loop },
            new object[] { StoneProphet.Profile, (Func<GameState, IEnumerable<Request>>)ProphetMainLoop.Loop },
        };

        /// <summary>
        /// A key tapped while the saved level's first picture is made, before the main loop runs, turns the party once; one
        /// pressed before, in the title or a menu, does not. In PlayStyle.Original the loop forgets both, as the original's does.
        /// </summary>
        [TestCaseSource(nameof(RealGames))]
        public void ATapWhileAGameLoadsCountsOnce(GameProfile profile, Func<GameState, IEnumerable<Request>> loop)
        {
            var saves = DataPaths.SaveFiles(GameData.Require(profile.Key, "INIT"), DataPaths.Folders(profile.Key, null));
            if (saves.Count == 0) Assert.Ignore("SAVE01/SAVE.DAT not found");
            var levels = LevelsFile.Open(GameData.Require(profile.Key, "LEVELS.DAT"));

            int Turns(PlayStyle style, bool tap)
            {
                var g = GameWorld.Create(profile, levels, name => System.IO.File.ReadAllBytes(GameData.Require(profile.Key, name)));
                g.UseStyle(style);
                g.StepMovement = true;
                (g.Motion.IntentA, g.Motion.IntentB) = (1, 1);      // an arrow key in the title
                bool loads = true;
                IEnumerable<Request> Game()
                {
                    yield return Request.Call(GameWorld.Start(g, SaveGame.Open(saves[0], profile.Saves)));
                    loads = false;
                    g.PendingStoryEvent = 0;        // the arrival's page waits for a click
                    yield return Request.Call(loop(g));
                }
                var runner = new SequenceRunner(Game(), g);
                runner.Advance(0, null);
                Assert.That(loads, Is.True, "the level's first picture stands");
                if (tap) runner.Advance(0, new[] { InputEvent.KeyDown(Keyboard.ScanPageUp), InputEvent.KeyUp(Keyboard.ScanPageUp) });
                int turns = 0;
                for (int k = 0, facing = g.Facing; k < 20; k++, facing = g.Facing)
                {
                    runner.Advance(1, null);
                    if (g.Facing != facing) turns++;
                }
                Assert.That(loads, Is.False, "the main loop runs");
                return turns;
            }

            Assert.That((Turns(PlayStyle.Modern, true), Turns(PlayStyle.Modern, false), Turns(PlayStyle.Original, true)), Is.EqualTo((1, 0, 0)));
        }

        /// <summary>Mouse look's turn is taken over in whole degrees in the next frame, the rest waits.</summary>
        [Test]
        public void TheMouseLookTurnIsTakenOverInWholeDegrees()
        {
            var g = new GameState { Facing = 359 };
            var runner = new SequenceRunner(StrahdMainLoop.Loop(g), g);
            runner.Advance(0, new[] { InputEvent.Turn(250) });
            Assert.That(g.Facing, Is.EqualTo(359), "the first frame ran before the event");
            runner.Advance(2, null);
            Assert.That((g.Facing, g.Input.TurnHundredths), Is.EqualTo((1, 50)), "2 degrees, 0.5 left");
            runner.Advance(0, new[] { InputEvent.Turn(-300) });
            runner.Advance(2, null);
            Assert.That((g.Facing, g.Input.TurnHundredths), Is.EqualTo((359, -50)), "-2 degrees, -0.5 left");
        }

        /// <summary>Two runs with the same input give the same state after 200 frames.</summary>
        [Test]
        public void TheLoopIsDeterministic()
        {
            Assert.That(Run(), Is.EqualTo(Run()));
            Assert.That(Run(), Does.Not.StartWith("0:"), "the run moved");
        }

        static string Run()
        {
            var g = new GameState { Facing = 90, Controls = StrahdsPossession.Profile.Screen.Controls };
            var runner = new SequenceRunner(StrahdMainLoop.Loop(g), g);
            uint seed = 12345;
            long sum = 0;
            int[] keys = { 0x48, 0x50, 0x4b, 0x4d, 0x47, 0x49, 0x4c, 0x39 };
            for (int frame = 0; frame < 200; frame++)
            {
                seed = seed * 1103515245 + 12345;
                var input = new List<InputEvent>();
                int k = keys[(seed >> 16) % keys.Length];
                if ((seed & 0x300) == 0) input.Add(InputEvent.KeyDown(k));
                if ((seed & 0x300) == 0x100) input.Add(InputEvent.KeyUp(k));
                if ((seed & 0x7000) == 0) input.Add(InputEvent.Pointer(1, 150, 300 + (int)(seed >> 24) % 80));
                if ((seed & 0x7000) == 0x1000) input.Add(InputEvent.Pointer(0, 150, 300));
                if ((seed & 0x30000) == 0) input.Add(InputEvent.Turn((int)(seed >> 20) % 500 - 250));
                runner.Advance(2, input);
                sum = sum * 31 + g.Motion.Forward * 7 + g.Motion.Turn * 3 + g.Motion.Strafe + g.Facing;
                foreach (var v in g.Motion.Velocity) sum = sum * 31 + v;
            }
            return $"{sum}:{g.Clock.Ticks}:{g.Clock.GameClock}:{g.Facing}:{g.Input.HeldCount}:{g.Random.Next()}";
        }

        // ---- world step and draw list (world_step_and_render) ------------------------------------------------------------

        /// <summary>
        /// A frame steps the world, from the main loop and from the story hook the game's sequences call: a figure whose
        /// wait has run out in state 1 attacks and turns to state 2 (world_step).
        /// </summary>
        [TestCase(true, Description = "the main loop's frame")]
        [TestCase(false, Description = "IStoryHooks.WorldStepAndRender")]
        public void AFrameStepsTheWorld(bool mainLoop)
        {
            var g = TestWorld.New();
            var m = g.Here.Monsters[0];
            m.State = 1;
            if (mainLoop) Assert.That(new SequenceRunner(StrahdMainLoop.Loop(g), g).Advance(0, null).Kind, Is.EqualTo(RequestKind.Frame));
            else TestWorld.Run(g.Story.WorldStepAndRender());
            Assert.That(m.State, Is.EqualTo(2));
        }

        /// <summary>
        /// Smoke: a hunting hostile figure at the party, its wait run out, decides to attack in one frame of the main loop
        /// and strikes in a following one (mon_think, then combat_monster_attack from world_step): the party takes damage.
        /// </summary>
        [Test]
        public void SmokeAHostileFigureAtThePartyAttacksInTheMainLoop()
        {
            var g = Combat.CombatFlowTests.NewWorld();
            var m = Combat.CombatFlowTests.AddFigure(g, Combat.CombatFlowTests.Blows);
            m.Ai = 1;
            var runner = new SequenceRunner(StrahdMainLoop.Loop(g), g);
            runner.Advance(0, null);
            int frames = 0;
            while (g.Party.All(c => c.HitPoints == 10) && ++frames < 100) runner.Advance(2, null);
            Assert.That(g.Party.Sum(c => c.HitPoints), Is.LessThan(40), $"after {frames} frames");
        }

        /// <summary>
        /// A frame builds the draw list once, after the world step: a hit two-layer figure in sight takes one coin from the
        /// game's generator per build (view_collect_monsters), so after the first frame the generator is one number further
        /// than in the same frame without the draw list's tables, which builds nothing.
        /// </summary>
        [Test]
        public void AFrameBuildsTheDrawListOnce()
        {
            GameState FirstFrame(bool tables)
            {
                var g = TestWorld.New();
                g.MonsterTypes[1].Views = 8;
                g.MonsterTypes[1].Frames = 4;
                g.Facing = 0;     // along the rows: the cell ahead of the party's (9, 1) is (10, 1)
                var hit = TestWorld.Figure(TestWorld.Fx(10, 0x8000), TestWorld.Fx(1, 0x8000), 1);
                hit.Cell = 10 * TestWorld.W + 1;
                hit.State = 3;
                hit.Timer = 100;
                g.Here.Monsters.Add(hit);
                if (tables) g.DrawTables = new DrawTables { TwoLayerFigure = 1 };
                Assert.That(new SequenceRunner(StrahdMainLoop.Loop(g), g).Advance(0, null).Kind, Is.EqualTo(RequestKind.Frame));
                Assert.That(hit.State, Is.EqualTo(3), "the figure is still hit");
                return g;
            }
            GameState built = FirstFrame(true), none = FirstFrame(false);
            Assert.That((built.DrawList.Count, none.DrawList.Count), Is.EqualTo((1, 0)), "the figure in sight is listed");
            none.Random.Next();     // the one coin
            Assert.That(Enumerable.Range(0, 4).Select(_ => built.Random.Next()), Is.EqualTo(Enumerable.Range(0, 4).Select(_ => none.Random.Next())));
        }

        /// <summary>
        /// The draw list is built only after the frame's own ray cast (view_render_scene before view_draw_sprites in
        /// world_step_and_render): a frame that starts without view tables casts nothing and builds nothing, also when the
        /// tables are back after the world step. Building would draw the coin of the hit two-layer figure, whose cell is
        /// still marked in view from an earlier cast, from the game's generator.
        /// </summary>
        [Test]
        public void TheDrawListIsBuiltOnlyAfterTheFramesOwnCast()
        {
            GameState Frame(bool viewBackInTheStep)
            {
                var g = TestWorld.New();
                var view = g.View;
                g.View = null;
                g.MonsterTypes[1].Views = 8;
                g.MonsterTypes[1].Frames = 4;
                var hit = TestWorld.Figure(TestWorld.Fx(10, 0x8000), TestWorld.Fx(1, 0x8000), 1);
                hit.Cell = 10 * TestWorld.W + 1;
                hit.State = 3;
                hit.Timer = 100;
                g.Here.Monsters.Add(hit);
                g.Here.Data.SetWordAt(hit.Cell, g.Here.Data.WordAt(hit.Cell) | 0x40);     // in view from an earlier cast
                g.Here.Monsters[0].State = 1;     // attacks in the world step: the game's special strike is asked first
                g.DrawTables = new DrawTables { TwoLayerFigure = 1 };
                var hooks = DispatchProxy.Create<IStoryHooks, ViewInTheStep>();
                ((ViewInTheStep)(object)hooks).Set(g.Story, () => { if (viewBackInTheStep) g.View = view; });
                g.Story = hooks;
                TestWorld.Run(g.Story.WorldStepAndRender());
                Assert.That(g.Here.Monsters[0].State, Is.EqualTo(2), "the figure attacked in the world step");
                Assert.That(g.View != null, Is.EqualTo(viewBackInTheStep));
                return g;
            }
            GameState back = Frame(true), none = Frame(false);
            Assert.That(back.Random.Next(), Is.EqualTo(none.Random.Next()), "no coin drawn: no draw list without the frame's cast");
        }

        /// <summary>The game's story hooks, with an action run when a figure's attack asks for its special strike (in the world step).</summary>
        public class ViewInTheStep : DispatchProxy
        {
            IStoryHooks inner;
            Action onStrike;

            public void Set(IStoryHooks hooks, Action strike)
            {
                inner = hooks;
                onStrike = strike;
            }

            protected override object Invoke(MethodInfo method, object[] args)
            {
                if (method.Name == nameof(IStoryHooks.SpecialStrike)) onStrike();
                return method.Invoke(inner, args);
            }
        }

        /// <summary>
        /// view_render_scene draws the sky only with a sky set, a ceiling other than 0x2C and the Sky option on; then
        /// view_draw_sky seeds the game's random numbers from the raw tick count (frame.c:86-89, sky.c:41).
        /// </summary>
        [TestCase(3, 0x10, true, true)]
        [TestCase(0xFF, 0x10, true, false)]
        [TestCase(3, 0x2C, true, false)]
        [TestCase(3, 0x10, false, false)]
        public void TheSkySeedsTheRandomNumbers(int sky, int ceiling, bool option, bool seeded)
        {
            var g = DreamForge.Tests.World.TestWorld.New(lv => { lv.Header.Sky = (byte)sky; lv.Header.CeilingColour = (byte)ceiling; });
            g.SkyOption = option;
            g.Clock.Ticks = 777;
            g.Random.Seed(12345);
            StrahdMainLoop.SeedAfterSky(g);
            int expected = new DreamForge.Core.OriginalRandom(seeded ? 777u : 12345u).Next();
            Assert.That(g.Random.Next(), Is.EqualTo(expected));
        }
    }
}
