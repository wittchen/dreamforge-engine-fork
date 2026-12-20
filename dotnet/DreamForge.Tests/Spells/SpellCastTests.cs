// SPDX-License-Identifier: GPL-3.0-only
// Casting (Simulation/Spells/SpellCast.Spell with Strahd's branch table) after revenloft-re's template
// tests/game/spells/t_spl2.c, family cast. (tests/expected/code2/spl2.txt, commit 10017b3): each case is a branch's readable
// effect (the template's checksum runs over its stubbed rules, dice and fixture). Only the branches that need none of the
// rules of SpellRules and SpellStrikes run here; SpellRulePathTests holds the others. With the game state, so the clock's
// stack, the frames and the waits are the runner's.
using System.Collections.Generic;
using System.Linq;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;
using DreamForge.Tests.Items;
using NUnit.Framework;

namespace DreamForge.Tests.Spells
{
    public class SpellCastTests
    {
        internal const int CombatSounds = 300, WorldSounds = 200;

        /// <summary>The item world with Strahd's spell and combat tables, the template's sound bases and member names.</summary>
        internal static GameState World()
        {
            var g = ItemWorld.New(ItemWorld.Types());
            g.Spells = StrahdSpells.Tables;
            g.Combat = StrahdCombat.Tables;
            g.CombatSoundBase = CombatSounds;
            g.WorldSoundBase = WorldSounds;
            g.Controls = StrahdsPossession.Profile.Screen.Controls;     // the view and portrait click areas the target choices read
            for (int m = 0; m < GameState.PartySize; m++) g.Party[m].Name = "Hero" + (char)('A' + m);
            return g;
        }

        /// <summary>The samples played: the queue flushed as the main loop's frame does, then every PlaySample since the last take, in order.</summary>
        internal static int[] Played(GameState g)
        {
            SoundQueue.Flush(g);
            return Events(g).Where(e => e.Kind == GameEventKind.PlaySample).Select(e => e.Sound.Sample).ToArray();
        }

        internal static List<GameEvent> Events(GameState g)
        {
            var list = new List<GameEvent>();
            while (g.Events.TryTake(out var e)) list.Add(e);
            return list;
        }

        /// <summary>
        /// Runs <paramref name="sequence"/> with the game state, a tick at a time; the pointer events of
        /// <paramref name="input"/> go in at their tick. Returns the frames it showed (request kind and wait).
        /// </summary>
        internal static List<Request> Run(GameState g, IEnumerable<Request> sequence, IDictionary<int, InputEvent[]> input = null)
        {
            var frames = new List<Request>();
            var runner = new SequenceRunner(sequence, g);
            Request last = null;
            var r = runner.Advance(0, input != null && input.TryGetValue(0, out var first) ? first : null);
            for (int tick = 1; r.Kind != RequestKind.Done; tick++)
            {
                if (!ReferenceEquals(r, last)) frames.Add(r);
                last = r;
                if (tick > 5000) Assert.Fail("the sequence never ends");
                r = runner.Advance(1, input != null && input.TryGetValue(tick, out var at) ? at : null);
            }
            return frames;
        }

        internal static int Cast(GameState g, int spell, int member, IDictionary<int, InputEvent[]> input = null)
        {
            var result = new Out<int>();
            Run(g, SpellCast.Spell(g, spell, member, result), input);
            return result.Value;
        }

        /// <summary>cast.04: Light on the caster: the bit, the timer of mage level x ten hours, its sound, the party's light; clock and world back.</summary>
        [Test]
        public void LightLightsTheViewForTheMagesLevel()
        {
            var g = World();
            g.Party[1] = ItemWorld.Member(ItemRules.ClassFighter, ItemRules.ClassMage);
            g.Party[1].Levels[1] = 4;
            g.Clock.GameClock = 9772 - 4 * CombatRules.TicksPerTenHours;
            int running = g.Clock.Running, depth = g.Clock.Depth;
            Assert.That(SkyClock.PartyLight(g), Is.Zero);
            Assert.That(Cast(g, 4, 1), Is.EqualTo(SpellCast.Cast));
            var c = g.Party[1];
            Assert.That((c.Effects & 0x2, c.EffectTimer[1]), Is.EqualTo((0x2, 9772)), "lvl(4,1)=4 clock=9772");
            Assert.That(Played(g), Is.EqualTo(new[] { CombatSounds + 0x34 }), "sfxq(352)");
            Assert.That(SkyClock.PartyLight(g), Is.EqualTo(8), "light_party_boost");
            Assert.That((g.Clock.Running, g.Clock.Depth, g.WorldActive), Is.EqualTo((running, depth, 1)), "push(0) ... pop, the world active again");
        }

        /// <summary>
        /// cast.03 twice (DF-E55): Detect Undead's counter rises once per member's effect, and its end takes it back to 0.
        /// The original counted each cast, so after the end one detection stayed for good.
        /// </summary>
        [Test]
        public void DfE55DetectUndeadCountsAMemberOnce()
        {
            var g = World();
            Cast(g, 3, 2);
            Cast(g, 3, 2);
            Assert.That(g.DetectUndead, Is.EqualTo(1), "two casts by one member");
            MemberEffects.EffectExpire(g, 2, MemberEffects.EffectDetectUndead);
            Assert.That(g.DetectUndead, Is.Zero, "the end takes it back");
            Cast(g, 3, 1);
            Cast(g, 3, 2);
            Assert.That(g.DetectUndead, Is.EqualTo(2), "two members detecting");
        }

        /// <summary>cast.99: a number without a branch casts and does nothing.</summary>
        [Test]
        public void ANumberWithoutABranchCastsNothing()
        {
            var g = World();
            Assert.That(Cast(g, 0x99, 2), Is.EqualTo(SpellCast.Cast));
            Assert.That(Events(g), Is.Empty);
        }

        /// <summary>
        /// cast.00 with the right button (B045 c): giving up the choice of member aborts the cast (-1, nothing used), the
        /// panels come back drawn anew and the clicks are dropped; the original returned 0, a failed cast.
        /// </summary>
        [Test]
        public void B045cGivingUpTheChoiceOfMemberAbortsTheCast()
        {
            var g = World();
            g.Party[2] = ItemWorld.Member(ItemRules.ClassMage);
            g.SpellPanelOpen[0] = SpellPanels.Drawn;
            var input = new Dictionary<int, InputEvent[]>
            {
                [3] = new[] { InputEvent.Pointer(Mouse.ButtonRight, 100, 200) },
                [6] = new[] { InputEvent.Pointer(0, 100, 200) },
            };
            Assert.That(Cast(g, 0, 2, input), Is.EqualTo(SpellCast.Aborted));
            Assert.That(g.MessageText, Is.EqualTo("cast spell on which character?"));
            Assert.That((g.SpellPanelOpen[0], g.SpellPanelOpen[1]), Is.EqualTo((SpellPanels.Redraw, SpellPanels.Closed)), "panels=2,0");
            Assert.That((g.Party[2].Effects & 1, g.Party[2].ArmourAbsorb), Is.EqualTo((0, 0)), "nothing given");
            Assert.That(WorldClicks.Pending(g), Is.False, "clickflush");
        }

        /// <summary>spl3 strength.*.e=1, dexterity.*.e=1: the boost on a member who has it already fails (0) and does nothing.</summary>
        [Test]
        public void ABoostOnAMemberWhoHasItFails()
        {
            var g = World();
            g.Party[1].Effects = 0x1000 | 0x2000;
            Assert.That(Cast(g, 0x5e, 1), Is.EqualTo(SpellCast.Failed), "strength");
            Assert.That(Cast(g, 0x5f, 1), Is.EqualTo(SpellCast.Failed), "dexterity");
            Assert.That(Played(g), Is.Empty, "no sound");
        }

        /// <summary>
        /// cast.0c: Identify plays animation 5 over the caster's hands with the panels hidden, then every slot is identified
        /// and the panels come back drawn anew.
        /// </summary>
        [Test]
        public void IdentifyIdentifiesEverySlotAfterItsAnimation()
        {
            var g = World();
            var c = g.Party[0];
            c.Items[0] = 0x10;
            c.Items[5] = 0x11;
            c.Items[PartyInventory.SlotHand0] = 0x12;
            c.Identified = 0;
            g.SpellPanelOpen[0] = SpellPanels.Drawn;
            var seen = new List<(int members, int frame, int panel)>();
            var runner = new SequenceRunner(SpellCast.Spell(g, 0xc, 0, new Out<int>()), g);
            for (var r = runner.Advance(0, null); r.Kind != RequestKind.Done; r = runner.Advance(r.WaitTicks, null))
                seen.Add((g.Screen.Fx.Members, g.Screen.Fx.Frame, g.SpellPanelOpen[0]));
            Assert.That(seen, Is.EqualTo(Enumerable.Range(0, 8).Select(f => (1, f, SpellPanels.Closed))), "8 frames of animation 5 over member 0, the panel hidden");
            Assert.That((g.Screen.Fx.Members, g.SpellPanelOpen[0]), Is.EqualTo((0, SpellPanels.Redraw)), "ui_restore_side_panels");
            Assert.That(c.Identified, Is.EqualTo(1 << 0 | 1 << 5 | 1 << PartyInventory.SlotHand0), "every slot holding an item");
            Assert.That(Played(g), Is.EqualTo(new[] { CombatSounds + 0x2d }), "sfxq(345)");
        }

        /// <summary>cast.14, cast.65: Dispel Magic's sound, then every member's effects end.</summary>
        [Test]
        public void DispelMagicEndsTheEffectsOfTheWholeParty()
        {
            var g = World();
            g.Party[0].Effects = 0x4;
            g.Party[3].Effects = 0x100;
            Assert.That(Cast(g, 0x65, 2), Is.EqualTo(SpellCast.Cast));
            Assert.That(g.Party.Select(c => c.Effects), Is.All.Zero);
            Assert.That(Played(g).First(), Is.EqualTo(CombatSounds + 0x17), "sfxq(323) first");
        }

        /// <summary>cast.58: Turn Undead is cast without a copy used (-2), also with nothing to turn.</summary>
        [Test]
        public void TurnUndeadIsCastWithoutACopyUsed()
        {
            var g = World();
            Assert.That(Cast(g, 0x58, 1), Is.EqualTo(SpellCast.CastNotUsed));
        }

        /// <summary>
        /// The panel's cast reaches the spell (the hook test of the spell's entry): a click on a panel's line casts Light
        /// through GameState.CastSpell, and the effect is the spell's.
        /// </summary>
        [Test]
        public void APanelLineCastsTheSpell()
        {
            var g = World();
            var c = g.Party[0] = ItemWorld.Member(ItemRules.ClassMage);
            c.Name = "HeroA";
            c.Caster = 1;
            c.MageSpells[SpellBooks.At(c, 0, 4)] = (byte)SpellBooks.Cell(1, 1);
            g.SpellPanelMember[0] = 0;
            g.SpellPanelOpen[0] = SpellPanels.Drawn;
            SpellPanels.BuildList(g, 0, 0);
            var l = g.Spells.Panel;
            Run(g, SpellPanels.Click(g, 0, l.FirstLine, l.Columns[0] + l.NameCol + 4));
            Assert.That(c.Effects & 0x2, Is.EqualTo(0x2), "Light cast");
            Assert.That(SpellBooks.Left(c.MageSpells[SpellBooks.At(c, 0, 4)]), Is.Zero, "the copy used");
        }
    }
}
