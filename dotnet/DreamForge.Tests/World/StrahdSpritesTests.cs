// SPDX-License-Identifier: GPL-3.0-only
// Strahd's rules after the hit of a click or the pointer in the 3D view: who talks, who greets, which hostile figure
// takes the click, which fixture shows a picture, what picking up an item says and starts (revenloft-re
// src/game/world/interact.c interact_click_sprites, src/game/monster/kinds.c; cases of tests/expected/code2/inter2.txt).
using System.Collections.Generic;
using System.Linq;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;
using NUnit.Framework;
using static DreamForge.Tests.World.TestWorld;

namespace DreamForge.Tests.World
{
    public class StrahdSpritesTests
    {
        static GameState WithFigure(int type, bool absent = false)
        {
            var g = New();
            for (int i = 0; i < 4; i++) g.Party[i] = new Character { Name = "M" + i };
            g.Here.Monsters.Add(Figure(Fx(3, 0), Fx(3, 0), type, absent));
            return g;
        }

        static int Last(GameState g) => g.Here.Monsters.Count - 1;

        static List<GameEvent> Taken(GameState g)
        {
            var list = new List<GameEvent>();
            while (g.Events.TryTake(out var e)) list.Add(e);
            return list;
        }

        static int Click(GameState g, int kind, int index, int fl)
        {
            var handled = new Out<int>();
            RunClicking(g, WorldClicks.Sprites(g, fl, kind, index, handled));
            return handled.Value;
        }

        [TestCase(0x2c, 1, 0x2c - 0x22)]
        [TestCase(0x52, 1, 0x25)]
        [TestCase(0x22, 1, 0)]
        [TestCase(0x46, 1, 0x24)]
        public void OneToTalkToStartsItsConversation(int type, int fl, int conversation)
        {
            var g = WithFigure(type);
            Assert.That(Click(g, WorldClicks.SightFigure, Last(g), fl), Is.EqualTo(1));
            Assert.That(Taken(g).Where(e => e.Kind == GameEventKind.Conversation).Select(e => e.Value), Is.EqualTo(new[] { conversation }));
        }

        [Test]
        public void TheOtherButtonOnOneToTalkToIsNotTaken()
        {
            var g = WithFigure(0x2c);
            Assert.That(Click(g, WorldClicks.SightFigure, Last(g), 2), Is.EqualTo(0));
            Assert.That(Taken(g).Any(e => e.Kind == GameEventKind.Conversation), Is.False);
        }

        [TestCase(0x3b, 0x35, true)]
        [TestCase(0x3b, -1, false)]
        [TestCase(0x3c, 0x36, true)]
        [TestCase(0x3c, 0x35, false)]
        public void TwoTalkOnlyWhileTheirQuestFlagIsSet(int type, int flag, bool talks)
        {
            var g = WithFigure(type);
            if (flag >= 0) g.SetQuestFlag(flag);
            Assert.That(StrahdSprites.IsTalkTarget(g, type), Is.EqualTo(talks));
            g.SetQuestFlag(0x48);
            Assert.That(StrahdSprites.IsTalkTarget(g, type), Is.False, "quest flag 0x48 ends both");
        }

        [TestCase(0x48, 0x34)]
        [TestCase(0x49, 0x33)]
        [TestCase(0x4a, 0x31)]
        [TestCase(0x4d, 0x32)]
        [TestCase(0x4f, 0x35)]
        public void ABystanderGreetsWithThePartysRemark(int type, int line)
        {
            var g = WithFigure(type);
            Assert.That(Click(g, WorldClicks.SightFigure, Last(g), 1), Is.EqualTo(1));
            Assert.That(Taken(g).Where(e => e.Kind == GameEventKind.PartySays).Select(e => e.Value), Is.EqualTo(new[] { 0x292 + line }), "the remark lines start at string 0x292");
        }

        [Test]
        public void ABystanderClickedWithoutTheMainButtonIsPassedOver()
        {
            var g = WithFigure(0x48);
            Assert.That(Click(g, WorldClicks.SightFigure, Last(g), 0), Is.EqualTo(0));
        }

        /// <summary>The attack on a hostile figure is WorldClicks.Sprites'; the game's rules leave such a click alone.</summary>
        [TestCase(0x10, false, 0)]
        [TestCase(0x50, false, 0)]
        [TestCase(0x10, true, 0)]
        [TestCase(0x47, false, 0)]
        public void AHostileFigureIsLeftToTheAttack(int type, bool absent, int handled)
        {
            var g = WithFigure(type, absent);
            Assert.That(Click(g, WorldClicks.SightFigure, Last(g), 1), Is.EqualTo(handled));
        }

        [TestCase(0x52, 1)]
        [TestCase(0x71, 2)]
        [TestCase(0x6e, 8)]
        [TestCase(0x91, 9)]
        public void AFixtureWithAPictureShowsIt(int type, int picture)
        {
            var g = New();
            g.Here.Fixtures.Add(Fixture(Fx(3, 0), Fx(3, 0), type, 0));
            var handled = new Out<int>();
            var runner = new SequenceRunner(WorldClicks.Sprites(g, 1, WorldClicks.SightFixture, g.Here.Fixtures.Count - 1, handled));
            runner.Advance(0, null);
            Assert.That(g.UiScreen, Is.EqualTo(PicturePage.ScreenPicture), "the picture stands until a click");
            Assert.That(g.Screen.PageOpen, Is.True);
            Assert.That(g.TestQuestFlag(0x53), Is.EqualTo(0), "the flag comes after the picture");
            int waits = 0;
            for (var r = runner.Advance(0, null); r.Kind != RequestKind.Done && waits < 100; r = runner.Advance(10, null)) g.Input.Buttons = ++waits % 2;
            g.Input.Buttons = 0;
            Assert.That(g.Screen.PageOpen, Is.False, "a click closes the picture");
            Assert.That(g.TestQuestFlag(0x53) != 0, Is.EqualTo(type == 0x6e), "only the picture of 0x6e sets quest flag 0x53");
        }

        [Test]
        public void AFixtureWithoutAPictureIsPassedOver()
        {
            var g = New();
            g.Here.Fixtures.Add(Fixture(Fx(3, 0), Fx(3, 0), 0x77, 0));
            Assert.That(Click(g, WorldClicks.SightFixture, g.Here.Fixtures.Count - 1, 1), Is.EqualTo(0));
        }

        [TestCase(WorldClicks.SightFigure, 0x2c, 2)]
        [TestCase(WorldClicks.SightFigure, 0x48, 2)]
        [TestCase(WorldClicks.SightFigure, 0x10, 1)]
        [TestCase(WorldClicks.SightFigure, 0x47, 0)]
        [TestCase(WorldClicks.SightFixture, 0x91, 2)]
        [TestCase(WorldClicks.SightFixture, 0x77, 0)]
        public void ThePointerShowsWhatTheClickWouldDo(int kind, int type, int target)
        {
            var g = WithFigure(type);
            g.Here.Fixtures.Add(Fixture(Fx(3, 0), Fx(3, 0), type, 0));
            int index = kind == WorldClicks.SightFigure ? Last(g) : g.Here.Fixtures.Count - 1;
            Assert.That(WorldClicks.PointerTarget(g, kind, index), Is.EqualTo(target));
            g.UiScreen = PicturePage.ScreenPicture;
            Assert.That(WorldClicks.PointerTarget(g, kind, index), Is.EqualTo(0), "a picture over the view hides what is under it");
        }

        [Test]
        public void AnItemPickedUpIsNamedInTheMessageLine()
        {
            var g = New();
            g.Clicks = StrahdsPossession.Profile.Clicks;
            var types = new byte[4 + ItemTypes.RecordSize * 3];
            types[0] = 3;
            System.Text.Encoding.ASCII.GetBytes("Lantern").CopyTo(types, 4 + ItemTypes.RecordSize * 2);
            g.ItemTypes = ItemTypes.Parse(types);
            g.Here.FloorItems.Add(new PlacedObject { Type = 2, Row = Fx(3, 0), Col = Fx(3, 0) });
            Assert.That(Click(g, WorldClicks.SightFloorItem, g.Here.FloorItems.Count - 1, 1), Is.EqualTo(1));
            Assert.That(g.MessageText, Is.EqualTo("You pick up Lantern"));
        }
    }
}
