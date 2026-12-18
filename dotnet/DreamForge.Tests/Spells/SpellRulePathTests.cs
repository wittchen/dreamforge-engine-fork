// SPDX-License-Identifier: GPL-3.0-only
// The casting ways through the rules of SpellRules (target.c, memtgt.c): the direction asked or taken in step movement,
// the figure clicked (Thomas, 18.12.2026, W4: the presentation's hit under the click), the portrait clicked. They run on the
// rules (SpellRules, SpellStrikes); expected effects from revenloft-re's t_spl2.c (cast., pickmon.,
// castmem.; tests/expected/code2/spl2.txt, commit 10017b3). The smoke test of the stage's casting: a mage scroll used from
// the hand launches its missile.
using System.Collections.Generic;
using System.Linq;
using DreamForge.Games;
using DreamForge.Simulation;
using DreamForge.Tests.Items;
using NUnit.Framework;
using static DreamForge.Tests.World.TestWorld;

namespace DreamForge.Tests.Spells
{
    public class SpellRulePathTests
    {
        const int Hand0 = PartyInventory.SlotHand0;

        /// <summary>Smoke test: a magic missile scroll used from the hand (step movement: the facing, no question) launches its missile and is used up.</summary>
        [Test]
        public void AMageScrollFromTheHandLaunchesAMissile()
        {
            var g = SpellCastTests.World();
            g.ItemTypes = ItemWorld.Types(new ItemWorld.Def(0xac, ItemClass.Scroll));
            g.StepMovement = true;
            g.Party[0].Items[Hand0] = 0xac;
            SpellCastTests.Run(g, HandUse.UseHand(g, 0, 0, -1));
            Assert.That(g.Missiles.Select(m => (m.Type, m.Owner)), Is.EqualTo(new[] { (6, 0) }), "magic missile, cast by member 0");
            Assert.That((g.Party[0].Items[Hand0], g.MessageText), Is.EqualTo((-1, "HeroA CASTS ")));
        }

        /// <summary>A charged wand of magic missiles fires its missile in the facing (step movement) and spends a charge.</summary>
        [Test]
        public void AWandFiresItsMissileAndSpendsACharge()
        {
            var g = SpellCastTests.World();
            g.ItemTypes = ItemWorld.Types(new ItemWorld.Def(0x4e, 0, sub: 10));
            g.ItemCharges[10] = 12;
            g.StepMovement = true;
            g.Party[1].Items[Hand0 + 1] = 0x4e;
            SpellCastTests.Run(g, StrahdItemUse.Use(g, 1, 1, -1, new Out<int>()));
            Assert.That(g.Missiles.Select(m => (m.Type, m.Owner)), Is.EqualTo(new[] { (6, 1) }));
            Assert.That((g.ItemCharges[10], g.Party[1].HandCooldown[1] != 0), Is.EqualTo((11, true)));
        }

        // A hostile figure of the test world in sight, and the press on it with the presentation's hit (W4), once the choice
        // waits (a press from before it began is used up by its wait for the release, as in the original).
        static Dictionary<int, InputEvent[]> ClickOnFigure(int figure) => new Dictionary<int, InputEvent[]>
        {
            [20] = new[] { InputEvent.SightHit(WorldClicks.SightFigure, figure), InputEvent.Pointer(Mouse.ButtonLeft, 150, 100) },
            [23] = new[] { InputEvent.Pointer(0, 150, 100) },
        };

        /// <summary>cast.29 picked: Hold Monster on the figure clicked: flag 8 and the caster's mage level in hours; its sound.</summary>
        [Test]
        public void HoldMonsterHoldsTheFigureClicked()
        {
            var g = SpellCastTests.World();
            g.Party[1] = ItemWorld.Member(ItemRules.ClassMage);
            AllInSight(g);
            Assert.That(SpellCastTests.Cast(g, 0x29, 1, ClickOnFigure(2)), Is.EqualTo(SpellCast.Cast));
            var m = g.Here.Monsters[2];
            Assert.That((m.Flags & PlacedObject.GlowBit, m.Timer), Is.EqualTo((PlacedObject.GlowBit, 5 * 0x438)));
            Assert.That(SpellCastTests.Events(g).Select(e => e.Value), Does.Contain(SpellCastTests.CombatSounds + 0x29));
            Assert.That(WorldClicks.Pending(g), Is.False, "clickflush");
        }

        /// <summary>cast.19: Escape gives up the choice of a figure: aborted (-1), the figure untouched.</summary>
        [Test]
        public void EscapeAbortsTheChoiceOfAFigure()
        {
            var g = SpellCastTests.World();
            AllInSight(g);
            var input = new Dictionary<int, InputEvent[]> { [2] = new[] { InputEvent.KeyDown(Keyboard.ScanEsc) } };
            Assert.That(SpellCastTests.Cast(g, 0x19, 2, input), Is.EqualTo(SpellCast.Aborted));
            Assert.That(g.Here.Monsters.Select(f => f.Flags & PlacedObject.GlowBit), Is.All.Zero);
        }

        /// <summary>pickmon.s5: no figure in the last frame's list: the message says so and nothing is asked (-1).</summary>
        [Test]
        public void WithoutAFigureInSightNothingIsAsked()
        {
            var g = SpellCastTests.World();
            Assert.That(SpellCastTests.Cast(g, 0x18, 0), Is.EqualTo(SpellCast.Aborted));
            Assert.That(g.MessageText, Is.EqualTo("no visible creatures upon which to cast this spell."));
        }

        /// <summary>
        /// cast.00 with a portrait clicked: Armor on member 1 after its sound and animation 0 over the portrait; the pool from
        /// the caster's mage level (B045 a, the rule's fix).
        /// </summary>
        [Test]
        public void ArmorGoesToTheMemberWhosePortraitIsClicked()
        {
            var g = SpellCastTests.World();
            g.Controls = StrahdsPossession.Profile.Screen.Controls;
            g.Party[2] = ItemWorld.Member(ItemRules.ClassMage);
            var box = g.Controls.Areas[8].Box;      // the portrait of member 1
            int col = box.X + box.W / 2, row = box.Y + box.H / 2;
            var input = new Dictionary<int, InputEvent[]>
            {
                [2] = new[] { InputEvent.Pointer(Mouse.ButtonLeft, col, row) },
                [4] = new[] { InputEvent.Pointer(0, col, row) },
            };
            Assert.That(SpellCastTests.Cast(g, 0, 2, input), Is.EqualTo(SpellCast.Cast));
            Assert.That((g.Party[1].Effects & 1, g.Party[1].ArmourAbsorb), Is.EqualTo((1, 5 + 8)));
            Assert.That(SpellCastTests.Events(g).Select(e => e.Value).First(), Is.EqualTo(SpellCastTests.CombatSounds + 3), "sfxq(303)");
        }
    }
}
