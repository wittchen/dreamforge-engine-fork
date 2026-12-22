// SPDX-License-Identifier: GPL-3.0-only
// Menzoberranzan above the floor and in the dark: the height bar, who may walk up there, the fall, the way through certain
// walls, and the colours of a party that sees in the dark. The effects are set on the member; what sets them has its own tests.
using System;
using System.IO;
using System.Linq;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;
using DreamForge.Tests.Items;
using DreamForge.Tests.World;
using NUnit.Framework;

namespace DreamForge.Tests.Menzo
{
    public class MenzoHeightTests
    {
        const int BarCol = 200;

        static readonly GameProfile Menzo = Menzoberranzan.Profile;
        GameState g;
        SequenceRunner runner;

        /// <summary>The game's world with a party of four humans, each with a light, in its main loop; the start level has two rows of walls here.</summary>
        [SetUp]
        public void Start()
        {
            g = GameWorld.Create(Menzo, LevelsFile.Open(GameData.Require(Menzo.Key, "LEVELS.DAT")), name => File.ReadAllBytes(GameData.Require(Menzo.Key, name)));
            TestWorld.RunClicking(g, GameWorld.Start(g, SaveGame.Open(GameData.RequireSave(Menzo.Key), Menzo.Saves)));
            for (int i = 0; i < 4; i++)
            {
                g.Party[i] = ItemWorld.Member(ItemRules.ClassFighter);
                g.Party[i].HitPoints = g.Party[i].MaxHitPoints = 100;
                g.Party[i].Items[0] = 0x0f;
            }
            g.Here.Data.Header.TwoRowsFlag = 0;
            runner = new SequenceRunner(Menzo.World.Loop(g), g);
            runner.Advance(0, null);
        }

        void Frames(int n) { for (int i = 0; i < n; i++) runner.Advance(MenzoMainLoop.FrameTicks, null); }
        void Pointer(int buttons, int col, int row) => runner.Advance(0, new[] { InputEvent.Pointer(buttons, col, row) });

        static void Give(Character c, int effect, bool on = true)
        {
            if (effect < Character.FirstWordEffects) throw new ArgumentOutOfRangeException(nameof(effect));
            int bit = 1 << effect - Character.FirstWordEffects;
            c.Effects2 = on ? c.Effects2 | bit : c.Effects2 & ~bit;
        }

        /// <summary>The heights the original's own code gives for these rows, and its limits beyond the bar's ends.</summary>
        [TestCase(0x10c, 384)] [TestCase(0x10d, 382)] [TestCase(0x120, 350)] [TestCase(0x13e, 298)] [TestCase(0x15a, 250)] [TestCase(0x16f, 214)] [TestCase(0x170, 212)]
        [TestCase(0x10b, 384)] [TestCase(0, 384)] [TestCase(0x171, 212)] [TestCase(0x190, 212)]
        public void TheHeightOfARow(int row, int height) => Assert.That(MenzoHeight.HeightAt(row), Is.EqualTo(height));

        /// <summary>The mark is drawn where it was put.</summary>
        [Test]
        public void TheMarkStandsWhereItWasPut() =>
            Assert.That(Enumerable.Range(0x10c, 101).Select(row => MenzoHeight.RowOf(MenzoHeight.HeightAt(row))), Is.EqualTo(Enumerable.Range(0x10c, 101)));

        /// <summary>A click on the bar sets the height, a held button draws it along, beside the bar and let go it stands; without the effect a click does nothing.</summary>
        [Test]
        public void TheBarIsClickedAndDragged()
        {
            Pointer(Mouse.ButtonLeft, BarCol, 0x120);
            Pointer(0, BarCol, 0x120);
            Frames(2);
            Assert.That(g.PartyHeight, Is.EqualTo(MenzoHeight.Floor), "nobody levitates");

            Give(g.Party[2], MenzoHeight.LevitateEffect);
            Pointer(Mouse.ButtonLeft, BarCol, 0x120);
            Frames(2);
            Assert.That(g.PartyHeight, Is.EqualTo(350), "the click");
            Pointer(Mouse.ButtonLeft, BarCol, 0x13e);
            Frames(2);
            Assert.That(g.PartyHeight, Is.EqualTo(298), "dragged");
            Pointer(Mouse.ButtonLeft, BarCol + 20, 0x15a);
            Frames(2);
            Assert.That(g.PartyHeight, Is.EqualTo(298), "beside the bar");
            Pointer(0, BarCol, 0x15a);
            Frames(2);
            Assert.That(g.PartyHeight, Is.EqualTo(298), "let go");
        }

        /// <summary>The bar is there in a level with two rows of walls only.</summary>
        [Test]
        public void TheBarNeedsTwoRowsOfWalls()
        {
            Give(g.Party[0], MenzoHeight.FlyEffect);
            Assert.That(MenzoHeight.CanChangeHeight(g), Is.True);
            g.Here.Data.Header.TwoRowsFlag = 1;
            Assert.That(MenzoHeight.CanChangeHeight(g), Is.False);
        }

        /// <summary>Above the floor a levitating party stays in its place and turns; one that flies walks, as any does on the floor.</summary>
        [TestCase(MenzoHeight.LevitateEffect, 300, false)] [TestCase(MenzoHeight.FlyEffect, 300, true)] [TestCase(MenzoHeight.LevitateEffect, MenzoHeight.Floor, true)]
        public void WalkingAboveTheFloorNeedsFlying(int effect, int height, bool walks)
        {
            Give(g.Party[1], effect);
            g.PartyHeight = height;
            var from = (g.PartyX, g.PartyY);
            int facing = g.Facing;
            runner.Advance(0, new[] { InputEvent.KeyDown(Keyboard.ScanUp) });
            Frames(6);
            Assert.That((g.PartyX, g.PartyY) != from, Is.EqualTo(walks));
            Assert.That(g.PartyHeight, Is.EqualTo(height));
            runner.Advance(0, new[] { InputEvent.KeyUp(Keyboard.ScanUp), InputEvent.KeyDown(Keyboard.ScanHome) });
            Frames(6);
            Assert.That(g.Facing, Is.Not.EqualTo(facing), "turning");
        }

        /// <summary>As the last effect ends the party falls once: 1 to 8 for each, nothing for the dead, with the soft fall's effect or its ring worn; a drag still held ends too.</summary>
        [Test]
        public void ThePartyFallsAsTheEffectEnds()
        {
            Give(g.Party[0], MenzoHeight.LevitateEffect);
            Give(g.Party[1], MenzoHeight.FeatherFallEffect);
            g.Party[2].Items[PartyInventory.SlotRing1] = 0x43;
            g.Party[3].Status = CombatRules.StatusDead;
            Pointer(Mouse.ButtonLeft, BarCol, 0x120);
            Frames(3);
            Assert.That((g.PartyHeight, g.Party[0].HitPoints), Is.EqualTo((350, 100)), "held up");
            Give(g.Party[0], MenzoHeight.LevitateEffect, on: false);
            Frames(1);
            Assert.That(g.PartyHeight, Is.EqualTo(MenzoHeight.Floor));
            int left = g.Party[0].HitPoints;
            Assert.That(left, Is.InRange(92, 99));
            Assert.That(g.Party.Skip(1).Select(c => c.HitPoints), Is.All.EqualTo(100));
            Pointer(Mouse.ButtonLeft, BarCol, 0x130);
            Frames(3);
            Assert.That((g.PartyHeight, g.Party[0].HitPoints), Is.EqualTo((MenzoHeight.Floor, left)), "it falls once");
        }

        /// <summary>An exit whose record says so lets the party arrive at the top: it falls, or flies on there. Every other way into a level ends on the floor.</summary>
        [Test]
        public void ArrivingThroughAnExit([Values] bool high, [Values] bool flying)
        {
            TestWorld.RunClicking(g, LevelEntry.Enter(g, 50));
            var exit = g.Here.Data.Records.First(r => r.Kind == CellObjects.KindTeleporter && r.Arg6 != g.Level && r.Arg6 != g.Numbers.WorldMapLevel && g.Here.Data.At(r.X, r.Y).IsOpen);
            exit.ClickRow = (byte)(high ? 1 : 0);
            if (flying) Give(g.Party[0], MenzoHeight.FlyEffect);
            g.PartyHeight = 300;
            g.PartyX = exit.X << 16 | PartyMotion.CellCentre;
            g.PartyY = exit.Y << 16 | PartyMotion.CellCentre;
            PartyMotion.ForgetCell(g);
            TestWorld.RunClicking(g, PartyMotion.Move(g, 0, 0));
            Assert.That(g.Level, Is.EqualTo((int)exit.Arg6));
            Assert.That(g.PartyHeight, Is.EqualTo(high && flying ? MenzoHeight.Highest : MenzoHeight.Floor));
            Assert.That(g.Party[0].HitPoints < 100, Is.EqualTo(high && !flying), "hurt by the fall");
        }

        /// <summary>The effect leads through the walls of its table's type, not through another; without it they block, but let a party out that stands in one.</summary>
        [TestCase(0x36, 0x0d)] [TestCase(0x35, 0x0d)] [TestCase(0x28, 0x0d)] [TestCase(0x23, 0x0f)] [TestCase(0x24, 0x0f)] [TestCase(0x21, 0x0f)] [TestCase(0x0e, 0x14)]
        public void TheEffectLeadsThroughCertainWalls(int level, int type)
        {
            TestWorld.RunClicking(g, LevelEntry.Enter(g, level));
            var lv = g.Here.Data;
            var solid = Enumerable.Range(0, lv.Width * lv.Height).Where(c => (lv.WordAt(c) & 0x1880) == 0 && (lv.WordAt(c) & 0x3F) != 0 && (lv.WordAt(c) & 0x3F) != type).ToArray();
            int CanStand(int cell) => TestWorld.CanStandAt(g, cell / lv.Width << 16 | PartyMotion.CellCentre, cell % lv.Width << 16 | PartyMotion.CellCentre, PartyMotion.MoverParty);
            int open = solid[0], shut = solid[^1];
            lv.SetWordAt(open, 0x200 | type);
            g.Here.Fixtures.Clear();
            g.Motion.PreviousX = g.Motion.PreviousY = -0x100000;
            Assert.That(CanStand(open), Is.Zero, "without the effect");
            Give(g.Party[3], MenzoHeight.PasswebEffect);
            Assert.That((CanStand(open), CanStand(shut)), Is.EqualTo((1, 0)), "with it");
            g.Level = 1;
            Assert.That(CanStand(open), Is.Zero, "in another level");
            g.Level = level;
            Give(g.Party[3], MenzoHeight.PasswebEffect, on: false);
            g.Motion.PreviousX = open % lv.Width << 16 | PartyMotion.CellCentre;
            g.Motion.PreviousY = open / lv.Width << 16 | PartyMotion.CellCentre;
            Assert.That(CanStand(open), Is.EqualTo(1), "out of the wall");
        }

        /// <summary>The colours change in the frame after what is carried does: they are those of the dark while a living member lacks one of the items and one of the party is no human.</summary>
        [Test]
        public void TheColoursOfAPartyThatSeesInTheDark()
        {
            const int Elf = 1, Shape = 0x20;
            int set = g.Here.Data.Header.WallSet, light = set + 9, dark = set + 0x1a;
            void Shows(int palette, string when)
            {
                Frames(1);
                Assert.That((g.PaletteSet, g.Scene.PaletteSet), Is.EqualTo((palette, palette)), when);
            }
            Shows(light, "all humans with light");
            foreach (var c in g.Party) c.Items[0] = -1;
            Shows(light, "all humans without");
            g.Party[1].Race = Elf;
            Shows(dark, "one is no human");
            g.SetHeldItem(0x0a, 0);
            Shows(light, "a light on the pointer is everybody's");
            g.SetHeldItem(-1, 0);
            foreach (var c in g.Party.Take(3)) c.Items[5] = 0xa5;
            Shows(dark, "a human still lacks one");
            g.Party[3].Items[5] = 0x11;
            Shows(light, "each has one");
            foreach (var c in g.Party) c.Items[5] = -1;
            g.Party[1].Status = CombatRules.StatusDead;
            Shows(light, "the one that is no human is dead");
            g.Party[1].Status = Shape;
            Shows(light, "it has another shape");
            g.Party[1].Status = 0;
            Shows(dark, "it is back");
            foreach (int i in new[] { 0, 2, 3 }) g.Party[i].Items[5] = 0x11;
            Shows(dark, "it alone lacks a light");
            (g.Party[1].Race, g.Party[1].Status, g.Party[1].ClassIds[0]) = (8, 0x80, ItemRules.ClassRanger);
            Shows(light, "the companion needs none");
        }

        /// <summary>The bar with its mark on the height's row while the party is held up, the empty place's picture else, in the frame's set.</summary>
        [Test]
        public void TheBarIsDrawnWithItsMark()
        {
            var res = ResFile.Open(GameData.Require(Menzo.Key, "RES2"));
            (int, int, int)[] Shown()
            {
                var canvas = new IndexedCanvas(PlayScreenLayout.Width, PlayScreenLayout.Height);
                MenzoHeight.Draw(canvas, 2, (group, entry) => SpriteSheet.Decode(res.ReadEntry(res.Entries[entry])), g);
                return canvas.Ops.Where(o => o.What == IndexedCanvas.Op.Kind.Draw).Select(o => (o.Picture.Entry, o.X, o.Y)).ToArray();
            }
            Assert.That(Shown(), Is.EqualTo(new[] { (172, 193, 263) }));
            Give(g.Party[0], MenzoHeight.LevitateEffect);
            g.PartyHeight = 350;
            Assert.That(Shown(), Is.EqualTo(new[] { (186, 194, 263), (0x41, 194, 0x120) }));
        }
    }
}
