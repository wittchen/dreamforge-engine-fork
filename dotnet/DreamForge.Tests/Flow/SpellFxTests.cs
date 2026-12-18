using System.Collections.Generic;
using System.Linq;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;
using DreamForge.Tests.Items;
using NUnit.Framework;

namespace DreamForge.Tests.Flow
{
    // Expected series read from spell_play_fx, revenloft-re src/game/spells/cast.c:351-390 (commit 10017b3a), with the
    // animation table g_spell_fx_anims of src/game/spells/cast_data.c:42-49 as the game brings it (StrahdSpells). Each
    // frame: mark (:359/:371), the picture over the portrait, then clock_wait_ticks(3, 0) (:367/:384); a clock that steps
    // one tick at a time therefore sees the frames at ticks 0, 3, 6, ... The picture is state (ScreenLayers.Fx), which the
    // play screen draws (PlayScreen.Compose); at the end the portraits are drawn without it (:387-389).
    public class SpellFxTests
    {
        static GameState World()
        {
            var g = ItemWorld.New(ItemWorld.Types());
            g.Spells = StrahdSpells.Tables;
            return g;
        }

        // Runs the animation with the game state and writes down the picture at each frame: tick, members, frame, column, second column.
        static List<string> Play(GameState g, int who, int anim, bool all)
        {
            var log = new List<string>();
            var runner = new SequenceRunner(SpellFx.PlayFx(g, who, anim, all), g);
            var fx = g.Screen.Fx;
            Request last = null;
            for (var r = runner.Advance(0, null); r.Kind != RequestKind.Done; r = runner.Advance(1, null))
            {
                if (r.Kind != RequestKind.Frame) Assert.Fail($"unexpected {r}");
                if (!ReferenceEquals(r, last)) log.Add($"t{runner.Ticks} m{fx.Members:x} f{fx.Frame} c{fx.Column} s{fx.SecondColumn} r{fx.Row:x} p{fx.Picture:x}");
                last = r;
                if (runner.Ticks > 1000) Assert.Fail("the animation does not end");
            }
            log.Add($"t{runner.Ticks} end m{fx.Members:x}");
            return log;
        }

        // Animation 5 over member 3 (as cast.c:1064 plays it over the caster): 8 frames of picture 0x47 at row 0x114,
        // column 4 of the member's column and the second copy 0x21 further (:362-363), three ticks each.
        [Test]
        public void OneMemberGetsAFramePerThreeTicksAndAnimationFiveTwice()
        {
            var log = Play(World(), 3, 5, false);
            var expected = new List<string>();
            for (int step = 0; step < 8; step++) expected.Add($"t{3 * step} m8 f{step} c4 s37 r114 p47");
            expected.Add("t24 end m0");
            Assert.That(log, Is.EqualTo(expected));
        }

        // The ticks per picture are the spell tables' (SpellTables.FxFrameTicks; the player build's -spell-fx sets them):
        // with 5 the frames of animation 5 come at ticks 0, 5, 10, ...
        [Test]
        public void ThePicturesStandTheTablesTicks()
        {
            var g = World();
            g.Spells = new SpellTables { FxAnims = StrahdSpells.Tables.FxAnims, FxDrawnTwice = StrahdSpells.Tables.FxDrawnTwice,
                                         FxSecondColumn = StrahdSpells.Tables.FxSecondColumn, FxFrameTicks = 5 };
            var log = Play(g, 3, 5, false);
            var expected = new List<string>();
            for (int step = 0; step < 8; step++) expected.Add($"t{5 * step} m8 f{step} c4 s37 r114 p47");
            expected.Add("t40 end m0");
            Assert.That(log, Is.EqualTo(expected));
        }

        // Animation 2 over all members (cast.c:602): member 1 dead (0x4000) and member 3 gone (0x8000) are skipped (:374),
        // members 0 and 2 get the same frame (:372); no second copy.
        [Test]
        public void AllMembersSkipTheDeadAndGone()
        {
            var g = World();
            g.Party[1].Status = 0x4000;
            g.Party[2].Status = 0x0800;
            g.Party[3].Status = 0x8000;
            var log = Play(g, 0, 2, true);
            var frames = new[] { 0, 1, 2, 3, 4, 2, 3, 4, 2, 3, 4, 2, 3, 4, 2, 1, 0 };   // cast_data.c:45, 0x11 frames
            var expected = frames.Select((f, step) => $"t{3 * step} m5 f{f} c4 s-1 r138 p44").ToList();
            expected.Add("t51 end m0");
            Assert.That(log, Is.EqualTo(expected));
        }

        // The play screen draws the frame standing in the state over the members it plays over: RES0 entry HUD base +
        // the picture, its frame, at (member column + column, row), and the second copy further right (cast.c:361-363).
        [Test]
        public void ThePlayScreenDrawsTheFrameOverThePortraits()
        {
            var g = World();
            var res0 = InventoryScreenTests.Res(InventoryScreenTests.Sprites(8, 8));
            g.Art = new ScreenArt(name => name == "RES0" ? res0 : throw new System.IO.FileNotFoundException(name)) { HudBase = 3 };
            var fx = g.Screen.Fx;
            fx.Members = 1 << 2;
            fx.Picture = 0x47;
            fx.Frame = 5;
            fx.Row = 0x114;
            fx.Column = 4;
            fx.SecondColumn = 0x25;
            var sheet = SpriteSheet.Decode(InventoryScreenTests.Sprites(8, 8));
            var l = StrahdsPossession.Profile.Screen;
            var canvas = PlayScreen.Compose(l, 4, (group, entry) => sheet, g.Party, type => -1, StrahdsPossession.Profile.Text, g);
            var drawn = canvas.Ops.Where(o => o.What == IndexedCanvas.Op.Kind.Draw && o.Picture.Entry == 3 + 0x47).Select(o => (o.X, o.Y, o.Picture.Frame)).ToList();
            int col = l.Strip.Columns[2];
            Assert.That(drawn, Is.EqualTo(new[] { (col + 4, 0x114, 5), (col + 0x25, 0x114, 5) }));

            fx.Members = 0;
            canvas = PlayScreen.Compose(l, 4, (group, entry) => sheet, g.Party, type => -1, StrahdsPossession.Profile.Text, g);
            Assert.That(canvas.Ops.Count(o => o.What == IndexedCanvas.Op.Kind.Draw && o.Picture.Entry == 3 + 0x47), Is.Zero, "after the animation");
        }
    }
}
