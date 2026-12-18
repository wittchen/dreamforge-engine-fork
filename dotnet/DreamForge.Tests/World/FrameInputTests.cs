// SPDX-License-Identifier: GPL-3.0-only
// One Unity frame's keys and pointer as the simulation's raw events (Runtime/World/SimulationKeys.cs,
// SimulationFrameInput): a click or key pressed and let go within the frame reaches the game as a press and its release,
// the presentation's hit stands before the press that brings it, a quick key that closed the menu stays with it; and the
// choice of a figure for a spell (SpellTargets.PickMonster) takes such a tap, a right tap and a quick Escape as the
// original's interrupts would. Also Wizard Eye's steps with the switch "in-between frames" (SceneInBetween).
using System.Collections.Generic;
using DreamForge.Simulation;
using DreamForge.Tests.Spells;
using DreamForge.World;
using NUnit.Framework;
using static DreamForge.Tests.World.TestWorld;

namespace DreamForge.Tests.World
{
    public class FrameInputTests
    {
        const int ScanT = 0x14, ScanEscape = 0x01;
        static readonly int[] Scans = { ScanT, ScanEscape };

        static List<InputEvent> Keys(HashSet<int> down, HashSet<int> swallowed, int[] held, int[] tapped)
        {
            var events = new List<InputEvent>();
            SimulationFrameInput.Keys(events, Scans, down, swallowed, new HashSet<int>(held), new HashSet<int>(tapped));
            return events;
        }

        static List<InputEvent> Tap(int buttons, int sightKind = 0, int sightIndex = -1)
        {
            var events = new List<InputEvent>();
            var last = (150, 100, 0);   // the pointer stood there in the frame before, no button held
            SimulationFrameInput.Pointer(events, ref last, 150, 100, 0, buttons, sightKind, sightIndex);
            Assert.That(last, Is.EqualTo((150, 100, 0)), "no button held after the tap");
            return events;
        }

        // ---- N2: a tap within one Unity frame

        /// <summary>A click pressed and let go within one Unity frame (Input System: up at the frame's end) closes a sentence's page.</summary>
        [Test]
        public void AClickWithinOneFrameClosesThePage()
        {
            var g = new GameState();
            var runner = new SequenceRunner(PartySay.Say(g, -1, 0), g);
            runner.Advance(0, null);
            Assert.That(runner.Advance(9, null).Kind, Is.EqualTo(RequestKind.Frame), "after the 9 ticks it waits for a click");
            runner.Advance(0, Tap(Mouse.ButtonLeft));
            Assert.That((runner.Advance(1, null).Kind, runner.Advance(1, null), g.Screen.PageOpen), Is.EqualTo((RequestKind.Frame, Request.Done, false)),
                        "the press and its release reach the game: the page goes");
        }

        /// <summary>A key pressed and let go within one Unity frame goes down and up again: it closes a picture.</summary>
        [Test]
        public void AKeyWithinOneFrameClosesThePicture()
        {
            var g = new GameState();
            var runner = new SequenceRunner(PicturePage.Show(g, 0), g);
            Assert.That(runner.Advance(0, null).Kind, Is.EqualTo(RequestKind.Frame), "waits for a button or a key");
            var down = new HashSet<int>();
            var events = Keys(down, new HashSet<int>(), new int[0], new[] { ScanT });
            Assert.That(events, Is.EqualTo(new[] { InputEvent.KeyDown(ScanT), InputEvent.KeyUp(ScanT) }));
            Assert.That(down, Is.Empty, "not held afterwards");
            runner.Advance(0, events);
            Assert.That((runner.Advance(1, null).Kind, runner.Advance(1, null), g.Screen.PageOpen), Is.EqualTo((RequestKind.Frame, Request.Done, false)),
                        "the key reaches the game: the picture goes");
        }

        /// <summary>
        /// A quick Escape that closed the engine's menu (swallowed when the game runs again) never reaches the game; the
        /// next quick Escape does.
        /// </summary>
        [Test]
        public void AQuickKeyThatClosedTheMenuStaysWithIt()
        {
            var down = new HashSet<int>();
            var swallowed = new HashSet<int> { ScanEscape };
            Assert.That(Keys(down, swallowed, new int[0], new[] { ScanEscape }), Is.Empty, "swallowed with the menu");
            Assert.That(swallowed, Is.Empty, "let go, it counts again");
            Assert.That(Keys(down, swallowed, new int[0], new[] { ScanEscape }), Is.EqualTo(new[] { InputEvent.KeyDown(ScanEscape), InputEvent.KeyUp(ScanEscape) }));
        }

        // ---- the choice of a figure (SpellTargets.PickMonster through Flame Strike, cast.7a)

        const int FlameStrike = 0x7a, Figure = 2, Pick = 20, Fallback = 200;

        /// <summary>The spell world with every figure in sight; figure <see cref="Figure"/> has 100 hit points.</summary>
        static GameState SpellWorld()
        {
            var g = SpellCastTests.World();
            g.FrameTicks = 5;
            AllInSight(g);
            g.Here.Monsters[Figure].Hp = 100;
            return g;
        }

        static IDictionary<int, InputEvent[]> Input(List<InputEvent> atPick, InputEvent[] fallback, InputEvent[] fallbackUp) => new Dictionary<int, InputEvent[]>
        {
            [Pick] = atPick.ToArray(),
            [Fallback] = fallback,
            [Fallback + 3] = fallbackUp,
        };

        static readonly InputEvent[] HeldEscape = { InputEvent.KeyDown(ScanEscape) }, EscapeUp = { InputEvent.KeyUp(ScanEscape) };
        static readonly InputEvent[] HeldClickOnFigure = { InputEvent.SightHit(WorldClicks.SightFigure, Figure), InputEvent.Pointer(Mouse.ButtonLeft, 150, 100) };
        static readonly InputEvent[] ClickUp = { InputEvent.Pointer(0, 150, 100) };

        /// <summary>
        /// A tap on a figure within one Unity frame, with the presentation's hit at the press (the hit before the pointer):
        /// the figure is picked and struck. (Should the tap be lost, the held Escape later gives the choice up.)
        /// </summary>
        [Test]
        public void ATapOnAFigurePicksItForTheSpell()
        {
            var g = SpellWorld();
            int result = SpellCastTests.Cast(g, FlameStrike, 0, Input(Tap(Mouse.ButtonLeft, WorldClicks.SightFigure, Figure), HeldEscape, EscapeUp));
            Assert.That((result, g.Here.Monsters[Figure].Hp < 100), Is.EqualTo((SpellCast.Cast, true)), "picked by the tap and struck");
        }

        /// <summary>A right tap within one Unity frame gives the choice up. (Should it be lost, the held click later picks the figure.)</summary>
        [Test]
        public void ARightTapGivesUpTheChoice()
        {
            var g = SpellWorld();
            int result = SpellCastTests.Cast(g, FlameStrike, 0, Input(Tap(Mouse.ButtonRight), HeldClickOnFigure, ClickUp));
            Assert.That((result, g.Here.Monsters[Figure].Hp), Is.EqualTo((SpellCast.Failed, 100)), "given up (Flame Strike then fails), nobody struck");
        }

        /// <summary>A quick Escape within one Unity frame gives the choice up. (Should it be lost, the held click later picks the figure.)</summary>
        [Test]
        public void AQuickEscapeGivesUpTheChoice()
        {
            var g = SpellWorld();
            var escape = Keys(new HashSet<int>(), new HashSet<int>(), new int[0], new[] { ScanEscape });
            int result = SpellCastTests.Cast(g, FlameStrike, 0, Input(escape, HeldClickOnFigure, ClickUp));
            Assert.That((result, g.Here.Monsters[Figure].Hp), Is.EqualTo((SpellCast.Failed, 100)), "given up (Flame Strike then fails), nobody struck");
        }

        // ---- Wizard Eye with in-between frames (B053 kept)

        /// <summary>
        /// Wizard Eye's frames (the party's place moves 0x5000 a frame, then back) as scenes of the switch "in-between
        /// frames": the camera glides along the steps; back from more than two cells it stands at once, back from less it
        /// glides back over one scene's span.
        /// </summary>
        [TestCase(11, true)]
        [TestCase(3, false)]
        public void WizardEyeGlidesAheadAndComesBack(int wallRow, bool far)
        {
            var g = SpellCastTests.World();
            g.Story = null;
            g.Facing = 0;
            g.PartyY = Fx(1, 0x8000);
            for (int col = 0; col < W; col++) SetWord(g.Here.Data, wallRow, col, 0x01);
            g.FrameTicks = 2;
            int startY = g.PartyY;
            var scenes = new List<(long Tick, int Y)>();
            var runner = new SequenceRunner(SpellEffects.WizardEye(g, -1), g);
            Request last = null;
            long tick = 0;
            for (var r = runner.Advance(0, null); r.Kind != RequestKind.Done; r = runner.Advance(1, null), tick++)
            {
                if (!ReferenceEquals(r, last)) scenes.Add((tick, g.PartyY));
                last = r;
            }
            Assert.That(scenes.Count, Is.GreaterThanOrEqualTo(3), "two steps ahead at least, then back");
            Assert.That(scenes[scenes.Count - 1].Y, Is.EqualTo(startY), "the last scene is back home");
            int farthest = scenes[scenes.Count - 2].Y;
            Assert.That(farthest - startY > SceneInBetween.FarthestMove, Is.EqualTo(far), "the eye went farther than two cells");

            double Seconds(long t) => t / SceneInBetween.TicksPerSecond;
            var between = new SceneInBetween();
            between.Take(g.PartyX, startY, 0);   // the scene before the spell
            for (int k = 0; k < scenes.Count - 1; k++)
            {
                between.Take(g.PartyX, scenes[k].Y, Seconds(scenes[k].Tick));
                if (k == 0) continue;
                double half = (Seconds(scenes[k].Tick) - Seconds(scenes[k - 1].Tick)) / 2;
                Assert.That(between.At(Seconds(scenes[k].Tick) + half).Y, Is.InRange(scenes[k - 1].Y + 1, scenes[k].Y - 1), $"step {k} glides");
            }
            var (backTick, _) = scenes[scenes.Count - 1];
            between.Take(g.PartyX, startY, Seconds(backTick));
            if (far) Assert.That(between.At(Seconds(backTick)).Y, Is.EqualTo(startY), "back from farther than two cells: at once");
            else
            {
                double span = Seconds(backTick) - Seconds(scenes[scenes.Count - 2].Tick);
                Assert.That((between.At(Seconds(backTick)).Y, between.At(Seconds(backTick) + span / 2).Y > startY, between.At(Seconds(backTick) + 1.5 * span).Y),
                            Is.EqualTo(((double)farthest, true, (double)startY)), "back from nearer: it glides back over the scene's span");
            }
        }
    }
}
