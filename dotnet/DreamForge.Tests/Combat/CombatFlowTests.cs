// SPDX-License-Identifier: GPL-3.0-only
// The combat sequences (Simulation/Combat/CombatFlow.cs, MemberEffects.cs) without game data, in the item world (four
// fighters of strength 16, level 5, 10 hit points) with Strahd's combat tables and figure types made here. Templates:
// revenloft-re tests/game/combat/t_comb2.c (gameover, mattack; tests/expected/code2/comb2.txt) and
// tests/game/ui/t_story1.c (poison; story1.txt).
using System.Collections.Generic;
using System.Linq;
using DreamForge.Core;
using DreamForge.Games;
using DreamForge.Simulation;
using DreamForge.Tests.Items;
using NUnit.Framework;
using static DreamForge.Tests.World.TestWorld;

namespace DreamForge.Tests.Combat
{
    public class CombatFlowTests
    {
        const int Figure = 4;                       // the test world holds figures 0 to 3 far away
        internal const int Blows = 5;
        const int Strahd = StrahdCombat.Strahd;
        const int MonsterSounds = 100, WorldSounds = 200, UiSounds = 400;
        const int HurtSound = 2, AttackSound = 3;

        internal static GameState NewWorld()
        {
            var g = ItemWorld.New(ItemWorld.Types());
            g.Combat = StrahdCombat.Tables;
            g.MonsterTypes = Enumerable.Range(0, 0x60).Select(k => new MonsterType { Radius = 0x8000, HitDice = 3, Hostile = StrahdHooks.IsHostileType(k), Name = $"T{k}" }).ToArray();
            for (int m = 0; m < GameState.PartySize; m++) { g.Party[m].Name = $"M{m}"; g.Party[m].Thac0 = 15; }
            g.MonsterSoundBase = MonsterSounds;
            g.WorldSoundBase = WorldSounds;
            g.UiSoundBase = UiSounds;
            var t = g.MonsterTypes[Blows];
            t.ToHit = -40;                          // every roll but a 1 hits
            t.AttackCount = 1;
            t.AttackSides = 1;
            t.AttackAdd = 4;                        // 1d1 + 4 per die: 5 points
            t.HurtSound = HurtSound;
            t.AttackSound = AttackSound;
            return g;
        }

        /// <summary>A figure of <paramref name="type"/> on the party's spot, its facing aiming its blow at member 0 (target table entry 1).</summary>
        internal static PlacedObject AddFigure(GameState g, int type, int hp = 50)
        {
            var m = new PlacedObject { Row = g.PartyY, Col = g.PartyX, Type = type, Hp = hp, Face = 1 - g.Facing / 45 };
            g.Here.Monsters.Add(m);
            Assert.That(g.Here.Monsters.IndexOf(m), Is.EqualTo(Figure));
            return m;
        }

        static List<GameEvent> Events(GameState g)
        {
            var list = new List<GameEvent>();
            while (g.Events.TryTake(out var e)) list.Add(e);
            return list;
        }

        // Runs a sequence on its own clock, each wait answered with its ticks, up to max waits; true when it ended.
        static bool RunFor(IEnumerable<Request> sequence, int max)
        {
            var runner = new SequenceRunner(sequence);
            var r = runner.Advance(0, null);
            for (int n = 0; r.Kind != RequestKind.Done && n < max; n++) r = runner.Advance(System.Math.Max(1, r.WaitTicks), null);
            return r.Kind == RequestKind.Done;
        }

        static bool DefeatShown(GameState g) => g.Screen.ShownViewGroup == ViewPicture.HudGroup && g.Screen.ShownViewPicture >= StrahdCombat.Tables.DefeatPicture;

        [Test]
        public void TheLastMemberFallingPlaysTheDefeatWaitsForAClickAndStands()
        {
            var g = NewWorld();
            for (int m = 1; m < GameState.PartySize; m++) g.Party[m].Status = CombatRules.StatusDead;
            g.Party[0].HitPoints = 3;
            var runner = new SequenceRunner(CombatFlow.DamageMember(g, 0, 5));
            var r = runner.Advance(0, null);
            Assert.That(g.Party[0].Status & CombatRules.StatusDead, Is.Not.Zero, "the member is dead");
            Assert.That((r.Kind, r.WaitTicks, g.Screen.ShownViewPicture), Is.EqualTo((RequestKind.Frame, 0, -1)), "the last frame of the world first");
            g.Random.Seed(77);
            Events(g);
            var steps = new List<(int picture, int wait)>();
            var events = new List<string>();
            for (int n = 0; n < 9; n++)
            {
                r = runner.Advance(r.WaitTicks, null);
                steps.Add((g.Screen.ShownViewPicture - 0x5D, r.WaitTicks));
                events.AddRange(Events(g).Select(e => $"{n}:{e.Kind}:{(e.Kind == GameEventKind.PlaySample ? e.Sound.Sample : e.Kind == GameEventKind.PlayMusic ? e.Sound.Group : e.Value)}"));
            }
            // comb2.txt gameover.page0: pictures hud+0x5d + 0 1 0 1 0 2, each waiting 18; 3 presented, then 4 with the wipe; 5 waiting 18.
            Assert.That(steps, Is.EqualTo(new[] { (0, 18), (1, 18), (0, 18), (1, 18), (0, 18), (2, 18), (3, 0), (4, 18), (5, 18) }));
            Assert.That(g.Screen.ShownViewGroup, Is.EqualTo(ViewPicture.HudGroup), "the play screen's pictures");
            Assert.That(events, Is.EqualTo(new[] { "0:PlayMusic:17", $"7:PlaySample:{UiSounds + 1}" }), "music 0x11 at the start, sound ui + 1 with the wipe (snd_sfx_play, not queued)");
            var reference = new OriginalRandom(77);
            for (int k = 0; k < 400 + 400 * 80; k++) reference.Next();
            Assert.That(g.Random.Next(), Is.EqualTo(reference.Next()), "the wipe draws once per strip and once per 4-pixel step: 32400 numbers");
            for (int n = 0; n < 20; n++) r = runner.Advance(r.WaitTicks + 1, null);
            Assert.That(Events(g).Select(e => e.Kind), Has.No.Member(GameEventKind.Defeat), "it waits for a click");
            g.Input.Buttons = 1;
            r = runner.Advance(1, null);
            g.Input.Buttons = 0;
            Assert.That(Events(g).Count(e => e.Kind == GameEventKind.Defeat), Is.EqualTo(1), "the click ends it with the event");
            for (int n = 0; n < 50; n++) r = runner.Advance(r.WaitTicks + 1, null);
            Assert.That(r.Kind, Is.EqualTo(RequestKind.Frame), "it never returns");
            Assert.That(Events(g), Is.Empty, "and posts nothing more");
        }

        [Test]
        public void AFigureKillingTheLastMemberIsNotStruckBackByTheWard()
        {
            var g = NewWorld();
            g.MonsterTypes[Blows].KindFlags = MonsterType.Undead;
            var m = AddFigure(g, Blows);
            for (int k = 1; k < GameState.PartySize; k++) g.Party[k].Status = CombatRules.StatusDead;
            g.Party[0].HitPoints = 3;
            g.Party[0].Effects |= CombatRules.EffectWard;
            g.Clock.Ticks = 5;
            Assert.That(RunFor(CombatFlow.MonsterAttack(g, Figure), 30), Is.False, "the defeat never returns");
            Assert.That(g.Party[0].Status & CombatRules.StatusDead, Is.Not.Zero, "the blow killed the member");
            Assert.That(m.Hp, Is.EqualTo(50), "the damage came first and the defeat ended the attack before the ward struck back");
            Assert.That(DefeatShown(g), Is.True);
        }

        /// <summary>combat_damage_monster (combat.c:529): a figure wounded and alive queues its pain, snd_sfx_queue(hurt, 0xff, 0, 1).</summary>
        [Test]
        public void AWoundedFigureQueuesItsPain()
        {
            var g = NewWorld();
            AddFigure(g, Blows);
            Assert.That(RunFor(CombatFlow.DamageMonster(g, Figure, 1, 0), 5), Is.True);
            Assert.That((g.Sound.Slots[0].Sample, g.Sound.Slots[0].Priority, g.Sound.Slots[1].Sample), Is.EqualTo((MonsterSounds + HurtSound, 1, SoundState.None)));
        }

        [Test]
        public void AWardStrikesBackAfterTheDamageAndBeforeTheAttackSound()
        {
            var g = NewWorld();
            g.MonsterTypes[Blows].KindFlags = MonsterType.Undead;
            var m = AddFigure(g, Blows);
            g.Party[0].Effects |= CombatRules.EffectWard;
            g.Party[0].EffectTimer[CombatRules.WardTimer] = 1000;
            g.Clock.Ticks = 5;
            Assert.That(RunFor(CombatFlow.MonsterAttack(g, Figure), 5), Is.True);
            Assert.That(g.Party[0].HitPoints, Is.EqualTo(5), "5 points of damage");
            Assert.That(m.Hp, Is.InRange(50 - 12, 50 - 2), "2d6 back");
            Assert.That((g.Party[0].Effects & CombatRules.EffectWard, g.Party[0].EffectTimer[CombatRules.WardTimer]), Is.EqualTo((0, 0)), "the ward is spent");
            Assert.That((g.Sound.Slots[0].Sample, g.Sound.Slots[0].Priority), Is.EqualTo((MonsterSounds + AttackSound, 1)),
                        "the figure's pain, then the attack sound: queued later at the same priority, the attack sound took slot 0 from the pain");
        }

        [Test]
        public void ABlowThatSparesItsTargetStillEndsInThePartyDownCheck()
        {
            var g = NewWorld();
            AddFigure(g, Blows);
            for (int k = 1; k < GameState.PartySize; k++) g.Party[k].Status = CombatRules.StatusDead;
            g.Party[0].Name = "VLADISLAV";
            g.Party[0].Status = StrahdParty.Guest | CombatRules.StatusParalysed;   // the whole party is down already
            g.Clock.Ticks = 5;
            Assert.That(RunFor(CombatFlow.MonsterAttack(g, Figure), 30), Is.False, "the defeat never returns");
            Assert.That(g.Party[0].HitPoints, Is.EqualTo(10), "Vladislav is never brought to 10 or below: no wound");
            Assert.That(DefeatShown(g), Is.True, "the check at the end of the attack starts the defeat");
        }

        /// <summary>
        /// The world step carries out the attack of a figure in state 1 whose wait has run out (monster.c:420-425: state 2,
        /// combat_monster_attack, then the type's wait): the blow's 5 points fall on member 0.
        /// </summary>
        [Test]
        public void TheWorldStepCarriesOutAFiguresAttack()
        {
            var g = NewWorld();
            g.MonsterTypes[Blows].Wait = 6;
            var m = AddFigure(g, Blows);
            m.State = 1;
            g.Clock.Ticks = 5;
            Run(WorldStep.Step(g));
            Assert.That((g.Party[0].HitPoints, m.State, (int)m.Timer), Is.EqualTo((5, 2, 6)));
        }

        [Test]
        public void StrahdInModeTwoShootsInsteadOfStriking()
        {
            var g = NewWorld();
            var m = new PlacedObject { Row = g.PartyY, Col = g.PartyX + (3 << 16), Type = Strahd, Hp = 50, Face = 6, Top = 2 };
            g.Here.Monsters.Add(m);
            int before = g.Missiles.Count;
            var runner = new SequenceRunner(CombatFlow.MonsterAttack(g, Figure));
            var r = runner.Advance(0, null);
            for (int n = 0; r.Kind != RequestKind.Done && n < 100; n++) r = runner.Advance(System.Math.Max(1, r.WaitTicks), null);
            Assert.That(g.Missiles.Count, Is.EqualTo(before + 1), "one missile launched");
            Assert.That(g.Party.Select(c => c.HitPoints), Has.All.EqualTo(10), "no blow");
        }

        [Test]
        public void PoisonGoesOnPastASlowPoisonedMemberOffItsPhase()
        {
            var g = NewWorld();
            g.Party[1].Status = CombatRules.StatusPoisoned | CombatRules.StatusDiseased;
            g.Party[1].Effects = MemberEffects.EffectSlowPoison;
            g.Party[2].Status = CombatRules.StatusPoisoned;
            Run(MemberEffects.PoisonDiseaseTick(g, 1));
            // story1.txt "poison phase=1 slow=1": the slow-poisoned member takes nothing, its disease neither (party.c:131 leaves
            // the member's whole step); B079 fixed: the member after it does.
            Assert.That((g.Party[1].HitPoints, g.Party[2].HitPoints), Is.EqualTo((10, 9)));
            Assert.That(g.MessageText, Is.EqualTo("M2 FEELS THE EFFECT OF POISON."));
            Run(MemberEffects.PoisonDiseaseTick(g, 0));
            Assert.That((g.Party[1].HitPoints, g.Party[2].HitPoints), Is.EqualTo((6, 8)), "story1.txt poison phase=0: damage(1,1); the disease's 3 with it (party.c:139-146)");
        }

        [Test]
        public void TakingBackAStrengthBoostStopsAtOne()
        {
            var g = NewWorld();
            var c = g.Party[0];
            g.Clock.GameClock = 500;
            c.Ability[PartyInventory.Strength] = 3;                     // drained while giant strength lasted
            c.GiantStrengthSaved = 4;
            c.Effects = PartyInventory.EffectGiantStrength;
            c.EffectTimer[MemberEffects.EffectGiantStrength] = 400;
            var d = g.Party[1];
            d.Ability[PartyInventory.Strength] = 2;
            d.StrengthBoost = 3;
            d.Effects = 1 << MemberEffects.EffectStrength;
            d.EffectTimer[MemberEffects.EffectStrength] = 400;
            var e = g.Party[2];
            e.Ability[PartyInventory.Strength] = 20;
            e.GiantStrengthSaved = 4;
            e.Effects = PartyInventory.EffectGiantStrength;
            e.EffectTimer[MemberEffects.EffectGiantStrength] = 400;
            MemberEffects.ExpireEffects(g);
            Assert.That(new[] { c, d, e }.Select(x => x.Ability[PartyInventory.Strength]), Is.EqualTo(new[] { 1, 1, 16 }), "B1104: never below 1 (the original: 255, 255, 16)");
            Assert.That(new[] { c, d, e }.Select(x => (x.Effects, x.EffectTimer[MemberEffects.EffectGiantStrength], x.EffectTimer[MemberEffects.EffectStrength])), Has.All.EqualTo((0, 0, 0)), "the effects ended");
        }

        /// <summary>
        /// DF-E12 (Thomas, 17.12.2026: fix): member 1's attack breaks the Invisibility of all four (party_break_invisibility
        /// clears the bit, the timers run on); when member 0's timer runs out the effect ends and its bit stays clear. The
        /// original toggles the bit (cast.c:63), so the member became invisible again for good. Member 0 also has Bless
        /// running, so party_expire_effects looks at its timers (cast.c:150).
        /// </summary>
        [Test]
        public void InvisibilityBrokenByAnAttackStaysBrokenWhenItsTimerRunsOut()
        {
            var g = NewWorld();
            var c = g.Party[0];
            const int invisible = 5, bless = 8;
            c.Effects = CombatRules.EffectInvisible | CombatRules.EffectBless;
            c.EffectTimer[invisible] = 400;
            c.EffectTimer[bless] = 99999;
            CombatRules.AttackResolve(g, 1, -1, -1, new MemberBlow());
            Assert.That(c.Effects, Is.EqualTo(CombatRules.EffectBless), "the attack breaks it");
            g.Clock.GameClock = 500;
            MemberEffects.ExpireEffects(g);
            Assert.That((c.Effects, c.EffectTimer[invisible]), Is.EqualTo((CombatRules.EffectBless, 0)), "still visible, the timer done");
        }

        [Test]
        public void DeathDispelsTheMembersEffects()
        {
            var g = NewWorld();
            var c = g.Party[0];
            c.Ability[PartyInventory.Strength] = 18;
            c.StrengthBoost = 2;
            c.Effects = 1 << MemberEffects.EffectStrength | 1 << MemberEffects.EffectDetectUndead;
            c.EffectTimer[MemberEffects.EffectStrength] = 99999;
            g.DetectUndead = 1;
            c.ItemEffects = 1 << 1;
            c.ItemTimer[1] = 99999;
            c.Items[PartyInventory.SlotHand0] = StrahdCombat.VampiricTouch;
            c.HitPoints = 2;
            Run(CombatFlow.DamageMember(g, 0, 5));
            Assert.That(c.Status & CombatRules.StatusDead, Is.Not.Zero);
            Assert.That((c.Effects, c.ItemEffects, c.EffectTimer[MemberEffects.EffectStrength], c.ItemTimer[1]), Is.EqualTo((0, 0, 0, 0)), "every effect ended");
            Assert.That((c.Ability[PartyInventory.Strength], g.DetectUndead, c.Items[PartyInventory.SlotHand0]), Is.EqualTo((16, 0, -1)), "and undone: the boost, the counter, the spell in hand");
        }

    }
}
