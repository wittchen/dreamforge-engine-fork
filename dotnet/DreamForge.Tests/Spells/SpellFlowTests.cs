// SPDX-License-Identifier: GPL-3.0-only
// The called sequences of casting (Simulation/Spells/SpellCast, SpellEffects, SpellTargets; Games/Strahd/StrahdItemUse):
// each test checks an effect only the called sequence has, run with the game state, so it fails when the call is lost as
// a plain statement (docs/architecture.md, Testing: control flow). Expected effects from revenloft-re's cast.c, use.c,
// boost.c and the template tests/game/spells/t_spl2.c (tests/expected/code2/spl2.txt, commit 10017b3: deathspell.,
// flame., rayfan., cast., door.), compared by their readable effects.
using System;
using System.Collections.Generic;
using System.Linq;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;
using DreamForge.Tests.Items;
using NUnit.Framework;
using static DreamForge.Tests.World.TestWorld;

namespace DreamForge.Tests.Spells
{
    public class SpellFlowTests
    {
        // ---- helpers: the trace runner, figures, clicks

        const int CombatSounds = SpellCastTests.CombatSounds, WorldSounds = SpellCastTests.WorldSounds, MonsterSounds = 400;
        /// <summary>The frames of the world (GameState.FrameTicks), told apart from the polls (1 tick) and the animation's pictures (3).</summary>
        const int WorldFrame = 5;
        /// <summary>A figure's flag that it hunts the party (the rays strike only those).</summary>
        const int Hunting = 0x10000000;

        /// <summary>The spell world (<see cref="SpellCastTests.World"/>) with the frames of the world and the figures' sounds told apart.</summary>
        static GameState World()
        {
            var g = SpellCastTests.World();
            g.FrameTicks = WorldFrame;
            g.MonsterSoundBase = MonsterSounds;
            return g;
        }

        /// <summary>
        /// Runs <paramref name="sequence"/> with the game state a tick at a time, the events of <paramref name="input"/> at
        /// their tick, and logs in their order the sounds ("sound n"), the sayings ("says line by member") and each frame
        /// that is no poll ("frame" and its ticks); <paramref name="onFrame"/> sees the state at each such frame.
        /// </summary>
        static List<string> Trace(GameState g, IEnumerable<Request> sequence, IDictionary<int, InputEvent[]> input = null, Action<Request> onFrame = null)
        {
            var log = new List<string>();
            var runner = new SequenceRunner(sequence, g);
            Request last = null;
            void Take(Request r)
            {
                while (g.Events.TryTake(out var e))
                {
                    if (e.Kind == GameEventKind.PlaySample) log.Add("sound " + e.Sound.Sample);
                    else if (e.Kind == GameEventKind.PartySays) log.Add($"says {e.Value:x} by {e.Member}");
                }
                if (r.Kind == RequestKind.Frame && !ReferenceEquals(r, last) && r.WaitTicks != 1)
                {
                    log.Add("frame" + r.WaitTicks);
                    onFrame?.Invoke(r);
                }
                last = r;
            }
            InputEvent[] At(int tick) => input != null && input.TryGetValue(tick, out var at) ? at : null;
            var req = runner.Advance(0, At(0));
            Take(req);
            for (int tick = 1; req.Kind != RequestKind.Done; tick++)
            {
                if (tick > 5000) Assert.Fail("the sequence never ends");
                req = runner.Advance(1, At(tick));
                Take(req);
            }
            SoundQueue.Flush(g);     // what is left in the queue plays at the main loop's next frame
            Take(req);
            return log;
        }

        /// <summary>Member <paramref name="member"/> casts <paramref name="spell"/> (<see cref="SpellCast.Spell"/>) under <see cref="Trace"/>.</summary>
        static List<string> Cast(GameState g, int spell, int member, out int result, IDictionary<int, InputEvent[]> input = null, Action<Request> onFrame = null)
        {
            var r = new Out<int>();
            var log = Trace(g, SpellCast.Spell(g, spell, member, r), input, onFrame);
            result = r.Value;
            return log;
        }

        static List<string> Sounds(List<string> log) => log.Where(l => l.StartsWith("sound")).ToList();

        static string Sound(int value) => "sound " + value;

        /// <summary>A present figure of <paramref name="type"/> in the middle of the cell (<paramref name="row"/>, <paramref name="col"/>) of the 12 x 12 world, hunting the party.</summary>
        static PlacedObject Hunter(int row, int col, int type, int hp) =>
            new PlacedObject { Type = type, Row = Fx(row, 0x8000), Col = Fx(col, 0x8000), Cell = row * W + col, Hp = hp, Flags = Hunting };

        /// <summary>
        /// The press on <paramref name="figure"/> with the presentation's hit (W4) at <paramref name="tick"/> and its release,
        /// once the choice waits (a press from before it began is used up by its wait for the release, as in the original).
        /// </summary>
        static Dictionary<int, InputEvent[]> ClickOnFigure(int figure, int tick = 20) => new Dictionary<int, InputEvent[]>
        {
            [tick] = new[] { InputEvent.SightHit(WorldClicks.SightFigure, figure), InputEvent.Pointer(Mouse.ButtonLeft, 150, 100) },
            [tick + 3] = new[] { InputEvent.Pointer(0, 150, 100) },
        };

        /// <summary>A click anywhere at <paramref name="tick"/> (the press, its release three ticks later): it answers a saying's wait.</summary>
        static Dictionary<int, InputEvent[]> ClickAt(int tick) => new Dictionary<int, InputEvent[]>
        {
            [tick] = new[] { InputEvent.Pointer(Mouse.ButtonLeft, 150, 100) },
            [tick + 3] = new[] { InputEvent.Pointer(0, 150, 100) },
        };

        // ---- the ray fan (cast.01, rayfan.*)

        /// <summary>
        /// cast.01 (spell_ray_fan from spell_cast): the fan of 2 × mage level + 1d3 strikes the hunting figure in its path
        /// (its hurt sound), then the world's sound for the timed missile's kind 8 (snd_base_world + 0x19), four frames of the
        /// world with the rays' records shown and step movement off, the records of kind 8 taken out and step movement back.
        /// </summary>
        [Test]
        public void RayFanStrikesAFigureThenShowsItsRaysAndTakesThemOut()
        {
            const int Kind = 8;
            var g = World();
            g.Party[2] = ItemWorld.Member(ItemRules.ClassMage);
            g.Party[2].Levels[0] = 4;
            g.PartyX = Fx(2, 0x8000);
            g.PartyY = Fx(5, 0x8000);
            g.Facing = 270;                                   // the fan from 210 to 330 degrees: east
            g.StepMovement = true;
            g.Here.Monsters.Add(Hunter(5, 5, 1, hp: 50));
            var m = g.Here.Monsters[g.Here.Monsters.Count - 1];
            g.Random.Seed(11);
            int damage = 2 * 4 + Dice.Roll(new OriginalRandom(11), 1, 3, 0, 0);   // lvl(4,2) then d(1,3,0,0): the first draw
            var shown = new List<(bool step, int rays)>();
            var log = Cast(g, 1, 2, out int result, onFrame: r => { if (r.WaitTicks == WorldFrame) shown.Add((g.StepMovement, g.Missiles.Count(x => x.Type == Kind))); });
            Assert.That(result, Is.EqualTo(SpellCast.Cast));
            Assert.That(m.Hp, Is.EqualTo(50 - damage), "dmgmon with 2 x level + 1d3");
            Assert.That(log.Where(l => l.StartsWith("sound") || l == "frame" + WorldFrame).ToList(), Is.EqualTo(new[]
            {
                Sound(WorldSounds + 0x19), "frame" + WorldFrame, "frame" + WorldFrame, "frame" + WorldFrame, "frame" + WorldFrame,
            }), "the hurt sound's request replaced by sfxq(base_world + 0x19) (slot 0, the same priority), which plays with the first of the four frames (snd_sfx_flush_queue after its gfx_present_page)");
            Assert.That(shown.Select(s => s.step), Is.All.False, "step movement off while the rays show");
            Assert.That(shown.Select(s => s.rays), Is.All.GreaterThan(0), "the rays' records shown");
            Assert.That((g.Missiles.Count, g.MissileCount), Is.EqualTo((0, 0)), "spell_missiles_remove_kind(8)");
            Assert.That(g.StepMovement, Is.True, "step movement back");
        }

        // ---- Flame Strike (cast.7a, flame.*)

        /// <summary>
        /// cast.7a, flame.s3 (spell_flame_strike after spell_pick_monster): the figure clicked takes 6d8 (its hurt sound), then
        /// sfxq(332), two frames, sfxq(333), two frames, the explosion record shown on each; then the last record is taken
        /// out again and only the record from before is left.
        /// </summary>
        [Test]
        public void FlameStrikeHurtsTheFigureClickedOverFourFrames()
        {
            const int Explosion = 10;
            var g = World();
            AllInSight(g);
            var m = g.Here.Monsters[2];
            m.Hp = 100;
            g.Missiles.Add(new PlacedObject { Type = 3, Cell = 7 });
            g.MissileCount = 1;
            g.Random.Seed(21);
            int damage = Dice.Roll(new OriginalRandom(21), 6, 8, 0, 0);       // d(6,8,0,0), the first draw
            var last = new List<int>();
            var log = Cast(g, 0x7a, 0, out int result, ClickOnFigure(2), r => { if (r.WaitTicks == WorldFrame) last.Add(g.Missiles[g.Missiles.Count - 1].Type); });
            Assert.That(result, Is.EqualTo(SpellCast.Cast));
            Assert.That(m.Hp, Is.EqualTo(100 - damage), "dmgmon with 6d8");
            Assert.That(log.Where(l => l.StartsWith("sound") || l == "frame" + WorldFrame).ToList(), Is.EqualTo(new[]
            {
                Sound(CombatSounds + 0x20), "frame" + WorldFrame, Sound(CombatSounds + 0x21), "frame" + WorldFrame, "frame" + WorldFrame, "frame" + WorldFrame,
            }), "dmgmon's hurt sound replaced by sfxq(332); render present flush, render present sfxq(333) flush, render present flush, render present flush: each sound with its frame");
            Assert.That(last, Is.EqualTo(new[] { Explosion, Explosion, Explosion, Explosion }), "the explosion record on each frame");
            Assert.That((g.Missiles.Select(x => x.Type), g.MissileCount), Is.EqualTo((new[] { 3 }, 1)), "missile_remove(count - 1)");
        }

        // ---- Death Spell (cast.33, deathspell.*)

        /// <summary>
        /// cast.33, deathspell.s1 (spell_death_spell): sfxq(318), then the hostile figure in the 2 × 2 cells ending at the
        /// party's cell takes its hit points + 1 and dies (its death sound, absent); one in the cell after the party's is
        /// spared (DF-E24 kept).
        /// </summary>
        [Test]
        public void DeathSpellSlaysAFigureBesideTheParty()
        {
            var g = World();                                  // the party in cell (column 1, row 9)
            g.Here.Monsters.Add(Hunter(8, 0, 1, hp: 10));
            g.Here.Monsters.Add(Hunter(9, 2, 1, hp: 10));
            var slain = g.Here.Monsters[g.Here.Monsters.Count - 2];
            var spared = g.Here.Monsters[g.Here.Monsters.Count - 1];
            var log = Cast(g, 0x33, 3, out int result);
            Assert.That(result, Is.EqualTo(SpellCast.Cast));
            Assert.That((slain.Absent, slain.Hp <= 0), Is.EqualTo((true, true)), "dmgmon with hp + 1: dead");
            Assert.That((spared.Absent, spared.Hp), Is.EqualTo((false, 10)), "the cell after the party's");
            Assert.That(Sounds(log), Is.EqualTo(new[] { Sound(WorldSounds + g.MonsterTypes[1].DeathSound) }), "sfxq(318), then the death sound, which takes slot 0 from it (the same priority) and plays at the frame's end");
        }

        /// <summary>
        /// spell_death_spell (cast.c: snd_sfx_queue before the strikes; spl2 deathspell.s1): the spell's own sound stands in
        /// slot 0 with priority 1 before the first figure takes its damage, and the slain figure's death sound replaces it
        /// there, so only the death sound plays.
        /// </summary>
        [Test]
        public void DeathSpellQueuesItsSoundBeforeTheDeathSound()
        {
            var g = World();                                  // the party in cell (column 1, row 9)
            g.Here.Monsters.Add(Hunter(8, 0, 1, hp: 10));
            var slain = g.Here.Monsters[g.Here.Monsters.Count - 1];
            var beforeEachStrike = new List<(int Sample, int Priority, bool Absent)>();
            IEnumerable<Request> Watched()
            {
                using var spell = SpellEffects.DeathSpell(g, 9, 0x12).GetEnumerator();
                while (spell.MoveNext())
                {
                    beforeEachStrike.Add((g.Sound.Slots[0].Sample, g.Sound.Slots[0].Priority, slain.Absent));
                    yield return spell.Current;
                }
            }
            var log = Trace(g, Watched());
            Assert.That(beforeEachStrike, Is.EqualTo(new[] { (CombatSounds + 0x12, 1, false) }), "sfxq(318, 255, 0, 1) queued before the one strike, the figure still there");
            Assert.That((slain.Absent, Sounds(log)), Is.EqualTo((true, new[] { Sound(WorldSounds + g.MonsterTypes[1].DeathSound) })), "then the death sound took the slot");
        }

        // ---- the party buff, Invisibility, the boosts (cast.67, cast.1b, cast.5e, cast.5f; boost.c)

        const int TicksPerHour = 0x438;                      // CLOCK_TICKS_PER_HOUR

        /// <summary>
        /// Casts <paramref name="spell"/> and returns, for each picture of its animation (the frames with Screen.Fx shown),
        /// the effect bits of the four members ORed together.
        /// </summary>
        static List<int> EffectsDuringTheAnimation(GameState g, int spell, int member, out List<string> log, out int result)
        {
            var seen = new List<int>();
            log = Cast(g, spell, member, out result, onFrame: r => { if (g.Screen.Fx.Members != 0) seen.Add(g.Party.Aggregate(0, (bits, c) => bits | c.Effects)); });
            return seen;
        }

        /// <summary>
        /// cast.67 (spell_party_buff, spell_party_buff_apply): sfxq(362), the animation over the members, and only after it
        /// every member who is not gone has bit 21 for the caster's cleric level in hours; the member gone has nothing.
        /// </summary>
        [Test]
        public void ThePartyBuffReachesEveryMemberNotGoneAfterItsAnimation()
        {
            const int Bit21 = 0x200000;
            var g = World();
            g.Party[1] = ItemWorld.Member(ItemRules.ClassFighter, ItemRules.ClassCleric);
            g.Party[1].Levels[1] = 3;
            g.Party[3].Status |= ItemRules.StatusGone;
            g.Clock.GameClock = 1000;
            var during = EffectsDuringTheAnimation(g, 0x67, 1, out var log, out int result);
            Assert.That(result, Is.EqualTo(SpellCast.Cast));
            Assert.That(during, Is.Not.Empty, "the animation shows");
            Assert.That(during.Select(bits => bits & Bit21), Is.All.Zero, "nothing given while it shows");
            Assert.That(g.Party.Select(c => (c.Effects & Bit21, c.EffectTimer[21])), Is.EqualTo(new[]
            {
                (Bit21, 1000 + 3 * TicksPerHour), (Bit21, 1000 + 3 * TicksPerHour), (Bit21, 1000 + 3 * TicksPerHour), (0, 0),
            }), "spell_party_buff_apply: every member not gone");
            Assert.That(Sounds(log).First(), Is.EqualTo(Sound(CombatSounds + 0x3e)), "sfxq(362)");
        }

        /// <summary>cast.1b (spell_invisibility, spell_invisibility_apply): sfxq(348), the animation, then the caster alone is invisible (EFFECT_INVISIBLE 0x20).</summary>
        [Test]
        public void InvisibilityMakesTheCasterInvisibleAfterItsAnimation()
        {
            const int Invisible = 0x20;
            var g = World();
            var during = EffectsDuringTheAnimation(g, 0x1b, 3, out var log, out int result);
            Assert.That(result, Is.EqualTo(SpellCast.Cast));
            Assert.That(during, Is.Not.Empty, "the animation shows");
            Assert.That(during.Select(bits => bits & Invisible), Is.All.Zero, "not yet while it shows");
            Assert.That(g.Party.Select(c => c.Effects & Invisible), Is.EqualTo(new[] { 0, 0, 0, Invisible }), "the caster");
            Assert.That(Sounds(log).First(), Is.EqualTo(Sound(CombatSounds + 0x30)), "sfxq(348)");
        }

        /// <summary>
        /// cast.5e, cast.5f with success (spell_strength_boost, spell_dexterity_boost; boost.c): a cleric of level 6 gets
        /// 6 / 3 + 1 = 3 points, the effect bit (12, 13) and its timer of 6 hours, after the sound and the animation; 1.
        /// </summary>
        [Test]
        public void StrengthAndDexterityRiseWithTheirTimers()
        {
            var g = World();
            var c = g.Party[1] = ItemWorld.Member(ItemRules.ClassFighter, ItemRules.ClassCleric);
            c.Levels[1] = 6;
            c.Ability[0] = c.BaseAbility[0] = 12;
            c.Ability[1] = c.BaseAbility[1] = 12;
            g.Clock.GameClock = 500;
            var strength = EffectsDuringTheAnimation(g, 0x5e, 1, out var strengthLog, out int strengthResult);
            Assert.That((strengthResult, c.Ability[0], c.StrengthBoost), Is.EqualTo((SpellCast.Cast, 15, 3)), "strength 12 + 3");
            Assert.That((c.Effects & 0x1000, c.EffectTimer[12]), Is.EqualTo((0x1000, 500 + 6 * TicksPerHour)), "effect 12 for 6 hours");
            Assert.That((strength.Count > 0, strength.All(bits => (bits & 0x1000) == 0)), Is.EqualTo((true, true)), "after the animation");
            Assert.That(Sounds(strengthLog), Is.EqualTo(new[] { Sound(CombatSounds + 0x1a) }), "sfxq(326)");
            var dexterity = EffectsDuringTheAnimation(g, 0x5f, 1, out var dexterityLog, out int dexterityResult);
            Assert.That((dexterityResult, c.Ability[1], c.DexBoost), Is.EqualTo((SpellCast.Cast, 15, 3)), "dexterity 12 + 3");
            Assert.That((c.Effects & 0x2000, c.EffectTimer[13]), Is.EqualTo((0x2000, 500 + 6 * TicksPerHour)), "effect 13 for 6 hours");
            Assert.That((dexterity.Count > 0, dexterity.All(bits => (bits & 0x2000) == 0)), Is.EqualTo((true, true)), "after the animation");
            Assert.That(Sounds(dexterityLog), Is.EqualTo(new[] { Sound(CombatSounds + 0x19) }), "sfxq(325)");
        }

        // ---- Knock on a lock, the remark (door.*, cast.0d, cast.1e)

        /// <summary>
        /// Knock's world: step movement on (the view's middle column, nothing asked), a lock of <paramref name="key"/> with
        /// script 4 in the cell (column 5, row 3) that column shows, and the record (column 3, row 2) the script opens.
        /// </summary>
        static (GameState g, CellRecord lk, CellRecord opened) LockWorld(byte key)
        {
            var g = World();
            g.Clicks = StrahdsPossession.Profile.Clicks;      // the locks a key can be picked from
            g.StepMovement = true;
            var lv = NewLevel();
            var lk = Record(lv, 3, 5, CellObjects.KindLock, flags: 0x04, trigger: 4, arg6: key);
            var opened = Record(lv, 2, 3, 3, 0x00);
            lv.TriggerLists[4].Actions = new[] { new TriggerAction { Operation = 0, Y = 2, X = 3 } };
            g.Here = g.Levels[3] = new LevelState(3, lv);
            g.Rays.Columns = new ViewColumn[256];
            g.Rays.Columns[SpellRules.DirectionDefault(g, 0)].Cell = 3 * W + 5;
            return (g, lk, opened);
        }

        /// <summary>
        /// cast.0d, door.s2 (spell_knock on a lock whose key is pickable): sfxq(350), the lock's script runs (its record
        /// opened) and the lock is disabled; nobody speaks.
        /// </summary>
        [Test]
        public void KnockRunsTheScriptOfAPickableLock()
        {
            var (g, lk, opened) = LockWorld(0x6a);
            var log = Cast(g, 0xd, 0, out int result);
            Assert.That(result, Is.EqualTo(SpellCast.Cast));
            Assert.That(opened.Flags, Is.EqualTo(0x04), "script_run_trigger: its open");
            Assert.That(lk.Flags & 0x04, Is.Zero, "the lock disabled");
            Assert.That(log, Is.EqualTo(new[] { Sound(CombatSounds + 0x32) }), "sfxq(350), no saying");
        }

        /// <summary>door.s0 (spell_knock on a lock whose key is not pickable): sfxq(350), the lock stays, its script does not run, an able member says 0x320.</summary>
        [Test]
        public void KnockOnALockNotPickableMakesAMemberSpeak()
        {
            var (g, lk, opened) = LockWorld(0x10);
            var log = Cast(g, 0xd, 0, out int result, ClickAt(15));
            Assert.That(result, Is.EqualTo(SpellCast.Cast));
            Assert.That((lk.Flags, opened.Flags), Is.EqualTo(((byte)0x04, (byte)0x00)), "the lock and the record untouched");
            Assert.That(log.Where(l => l.StartsWith("sound") || l.StartsWith("says")).Select(l => l.Split(" by ")[0]).ToList(),
                        Is.EqualTo(new[] { "says 320", Sound(CombatSounds + 0x32) }), "sfxq(350), say(member, 320): the queued sound plays at the frame's end, after the saying");
        }

        /// <summary>cast.1e (SpellForm.Remark): sfxq(321), then the caster says 0x31d.</summary>
        [Test]
        public void TheRemarkSpellMakesTheCasterSpeak()
        {
            var g = World();
            var log = Cast(g, 0x1e, 0, out int result, ClickAt(15));
            Assert.That(result, Is.EqualTo(SpellCast.Cast));
            Assert.That(log.Where(l => l.StartsWith("sound") || l.StartsWith("says")).ToList(), Is.EqualTo(new[] { "says 31d by 0", Sound(CombatSounds + 0x15) }), "sfxq(321) say(0,31d): the queued sound plays at the frame's end, after the saying");
        }

        // ---- the items' hooks (use.c: the staff 0x4f, the fan 0x73)

        const int Hand0 = PartyInventory.SlotHand0;

        /// <summary>
        /// use.c case 0x4f (item_staff_hold after spell_pick_monster): the figure clicked gets flag 8 and a timer of 0 to 4
        /// times 180 ticks, the others nothing; a charge is spent and the hand cools down.
        /// </summary>
        [Test]
        public void TheStaffHoldsTheFigureClickedAndSpendsACharge()
        {
            const int Held = 8;
            var g = World();
            g.ItemTypes = ItemWorld.Types(new ItemWorld.Def(0x4f, 0, sub: 10));
            g.ItemCharges[10] = 12;
            g.Party[1].Items[Hand0] = 0x4f;
            AllInSight(g);
            Trace(g, StrahdItemUse.Use(g, 1, 0, -1, new Out<int>()), ClickOnFigure(2));
            Assert.That(g.Here.Monsters.Select(m => m.Flags & Held).ToList(), Is.EqualTo(new[] { 0, 0, Held, 0 }), "the figure clicked held");
            var timer = g.Here.Monsters[2].Timer;
            Assert.That((timer % 180, timer <= 4 * 180), Is.EqualTo((0, true)), "(rng * 5 >> 15) * 180");
            Assert.That((g.ItemCharges[10], g.Party[1].HandCooldown[0] != 0), Is.EqualTo((11, true)), "item_charge_spend, hud_set_hand_cooldown");
        }

        /// <summary>
        /// use.c case 0x73 (spell_ray_fan from the hand, kind 0xb): the ray in the facing (step movement) strikes only the
        /// single-target figure type at 10 hit points or fewer, which loses 2 (then dmgmon with 0: its hurt sound); the
        /// combat sound + 0 for this kind, four frames with the ray's records, which are taken out after.
        /// </summary>
        [Test]
        public void TheFanOfRaysStrikesItsFigureType()
        {
            const int Kind = 0xb, SingleTargetType = 8;
            var g = World();
            var types = g.MonsterTypes;
            g.MonsterTypes = Enumerable.Range(0, SingleTargetType + 1).Select(k => k < types.Length ? types[k] : new MonsterType { Radius = 0x2000, Hostile = true }).ToArray();
            g.ItemTypes = ItemWorld.Types(new ItemWorld.Def(0x73, 0));
            g.Party[0].Items[Hand0] = 0x73;
            g.PartyX = Fx(2, 0x8000);
            g.PartyY = Fx(5, 0x8000);
            g.Facing = 270;                                   // east
            g.StepMovement = true;
            g.Here.Monsters.Add(Hunter(5, 3, SingleTargetType, hp: 10));
            g.Here.Monsters.Add(Hunter(5, 3, 1, hp: 10));
            var struck = g.Here.Monsters[g.Here.Monsters.Count - 2];
            var other = g.Here.Monsters[g.Here.Monsters.Count - 1];
            var rays = new List<int>();
            var log = Trace(g, StrahdItemUse.Use(g, 0, 0, -1, new Out<int>()), onFrame: r => { if (r.WaitTicks == WorldFrame) rays.Add(g.Missiles.Count(x => x.Type == Kind)); });
            Assert.That((struck.Hp, other.Hp), Is.EqualTo((8, 10)), "the single-target type loses 2, the other is spared");
            // The item's use does not stop the world (item_use_hand pushes the clock only), so the figures near the party act
            // in the frames' world steps and their sounds follow; only the sounds with the first frame are the fan's.
            Assert.That(log.TakeWhile(l => l != "frame" + WorldFrame).Where(l => l.StartsWith("sound")).ToList(),
                        Is.EqualTo(new[] { Sound(CombatSounds + 0) }),
                        "dmgmon(0)'s hurt sound replaced by sfxq(base_combat + 0) (slot 0, the same priority), which plays with the first frame (snd_sfx_flush_queue)");
            Assert.That(log.Count(l => l == "frame" + WorldFrame), Is.EqualTo(4), "four frames");
            Assert.That(rays, Is.All.GreaterThan(0), "the ray's records shown");
            Assert.That((g.Missiles.Count, g.StepMovement), Is.EqualTo((0, true)), "the records taken out, step movement back");
        }

        // ---- the choice of a figure with a full click ring (review finding 2)

        /// <summary>
        /// Review finding 2 (fixed in 8086934): 19 presses into the view without a figure would fill the click ring
        /// (InputState.ClickRingSize 20), and the next press, dropped, would answer with a stale miss; the original read only
        /// the pointer (cast.c:240) and dropped the ring at the end. Now the 20th press on the figure picks it: Hold Monster
        /// holds it (flag 8) and the cast is not aborted by the Escape that would end a choice still waiting.
        /// </summary>
        [Test]
        public void TheFigureIsPickedAfterNineteenMissesFilledTheRing()
        {
            const int Misses = InputState.ClickRingSize - 1;
            var g = World();
            g.Party[1] = ItemWorld.Member(ItemRules.ClassMage);
            AllInSight(g);
            var input = new Dictionary<int, InputEvent[]>();
            for (int k = 0; k < Misses; k++)
            {
                input[20 + 6 * k] = new[] { InputEvent.Pointer(Mouse.ButtonLeft, 150, 100) };     // no figure under it
                input[23 + 6 * k] = new[] { InputEvent.Pointer(0, 150, 100) };
            }
            foreach (var e in ClickOnFigure(2, 20 + 6 * Misses)) input[e.Key] = e.Value;
            input[20 + 6 * Misses + 30] = new[] { InputEvent.KeyDown(Keyboard.ScanEsc) };        // ends a choice still waiting
            Cast(g, 0x29, 1, out int result, input);
            Assert.That(result, Is.EqualTo(SpellCast.Cast), "the figure picked, not given up");
            Assert.That(g.Here.Monsters.Select(m => m.Flags & PlacedObject.GlowBit).ToList(), Is.EqualTo(new[] { 0, 0, PlacedObject.GlowBit, 0 }), "the figure clicked held");
        }
    }
}
