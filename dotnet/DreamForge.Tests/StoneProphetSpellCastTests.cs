// SPDX-License-Identifier: GPL-3.0-only
// Stone Prophet's spells where its rules are its own, and that a spell of each kind comes to its end.
using System;
using System.Collections.Generic;
using System.Linq;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;
using DreamForge.Tests.World;
using NUnit.Framework;

namespace DreamForge.Tests
{
    public class StoneProphetSpellCastTests
    {
        const int Hour = ClockState.TicksPerHour, TenHours = CombatRules.TicksPerTenHours, Constitution = 2, HighLevel = ProphetDesert.Level;

        static GameState Start() => StoneProphetSaveTests.Started();

        // A caster of the level in the first place, the others fighters of level 1, all awake with fifty points.
        static GameState Party(int cls, int level)
        {
            var g = Start();
            for (int i = 0; i < GameState.PartySize; i++)
            {
                var c = g.Party[i] = Character.Parse(new byte[0x41C], 0, StoneProphet.Profile.Saves);
                (c.Name, c.HitPoints, c.MaxHitPoints, c.Race, c.Water) = ("M" + i, 50, 50, 1, 5);
                c.ClassIds[0] = i == 0 ? cls : 0;
                c.Levels[0] = i == 0 ? level : 1;
                c.ClassIds[1] = c.ClassIds[2] = c.Levels[1] = c.Levels[2] = -1;
                Array.Fill(c.Ability, 16);
                Array.Fill(c.BaseAbility, 16);
                Array.Fill(c.Items, -1);
            }
            g.Here.Monsters.Clear();
            g.Missiles.Clear();     // the shipped save is full of fires about to go out
            g.MissileCount = 0;
            g.PartyHeight = g.Numbers.HeightOnFloor;
            return g;
        }

        // Runs `sequence`; the button is pressed again and again, at the places `at` gives for each press or all over the screen, at last the right one.
        // What lies under it is the figure `figure`; `seen` looks at each tick.
        static int Cast(GameState g, int spell, Func<int, (int Row, int Col)> at = null, int figure = -1, Action seen = null)
        {
            var result = new Out<int>();
            Run(g, g.CastSpell(g, spell, 0, result), at, figure, seen);
            return result.Value;
        }

        static void Run(GameState g, IEnumerable<Request> sequence, Func<int, (int Row, int Col)> at = null, int figure = -1, Action seen = null)
        {
            var runner = new SequenceRunner(sequence, g);
            int waits = 0;
            for (var r = runner.Advance(0, null); r.Kind != RequestKind.Done;)
            {
                if (++waits > 20000) Assert.Fail($"the sequence never ends: screen {g.UiScreen}, level shown {g.Automap.Level}, page {g.Screen.PageOpen}, notice {g.Automap.Notice.Length}");
                seen?.Invoke();
                var (row, col) = at?.Invoke(waits / 2) ?? (waits / 2 * 7 % 400, waits / 2 * 11 % 320);
                var press = InputEvent.Pointer(waits % 2 == 0 ? 0 : waits > 1600 ? Mouse.ButtonRight : Mouse.ButtonLeft, col, row);
                r = runner.Advance(seen != null ? 1 : 10, figure < 0 ? new[] { press } : new[] { InputEvent.SightHit(WorldClicks.SightFigure, figure), press });
            }
            runner.Advance(0, new[] { InputEvent.Pointer(0, 0, 0) });
        }

        // A place on the map: a wall's first, then a floor's away from the party.
        static (int Row, int Col) OnMap(GameState g, int press)
        {
            var a = g.Automap;
            if (a.Cells == null || g.UiScreen != WorldClicks.ScreenAutomap) return (0, 300);
            int here = (g.PartyX >> 16) + a.Width * (g.PartyY >> 16);
            bool Shown(int at) => at % a.Width >= a.OriginX && at % a.Width < a.OriginX + 48 && at / a.Width >= a.OriginY && at / a.Width < a.OriginY + 47;
            bool Floor(int at) => a.Cells[at] == ProphetAutomap.Floor || a.Cells[at] == ProphetAutomap.HazardFloor || a.Cells[at] == ProphetAutomap.EdgeFloor;
            var goals = Enumerable.Range(0, a.Width * a.Height).Where(at => Shown(at) && at != here && Floor(at) == press > 3).ToList();
            int goal = goals.Count == 0 ? here : goals[press % goals.Count];
            return (6 + (goal % a.Width - a.OriginX) * 8 + 4, 4 + (goal / a.Width - a.OriginY) * 5 + 2);
        }

        // One spell of each form, and each with a course of its own that no other test runs.
        static readonly int[] Numbers =
        {
            0x00, 0x01, 0x02, 0x03, 0x06, 0x07, 0x12, 0x17, 0x18, 0x19, 0x1b, 0x1c, 0x1d, 0x28, 0x37, 0x38, 0x39, 0x3c, 0x48,
            0x5b, 0x5c, 0x6c, 0x6d, 0x70, 0x78, 0x93, 0xa3, 0xa4, 0xb8,
        };

        /// <summary>A spell of each kind runs to its end for a caster in the start level, whatever is clicked.</summary>
        [TestCaseSource(nameof(Numbers))]
        public void EverySpellComesToItsEnd(int spell)
        {
            var g = Party(spell >= ProphetSpells.PriestBase ? ItemRules.ClassCleric : ItemRules.ClassMage, 9);
            Assert.DoesNotThrow(() => Cast(g, spell, spell == 3 ? n => OnMap(g, n) : null), $"spell {spell:x}");
            for (int k = 0; k < 40; k++) Run(g, Missiles.WorldStep(g));
        }

        // A hostile figure of kind `type` a cell before the party, in the draw list.
        static PlacedObject Before(GameState g, int type)
        {
            PartyMotion.StepVector(g, 0x10000, g.Facing, out int cols, out int rows);
            var m = TestWorld.Figure(g.PartyY + rows, g.PartyX + cols, type);
            (m.Hp, m.Walk, m.Cell) = (60, new FigureWalkState(), (m.Row >> 16) * g.Here.Data.Width + (m.Col >> 16));
            m.Ai |= 1;
            g.Here.Monsters.Add(m);
            Run(g, g.Story.WorldStepAndRender());
            return m;
        }

        /// <summary>The spells that ask for a figure take the one clicked, and do to it what they do.</summary>
        [TestCase(0x29), TestCase(0xda)]
        public void ASpellOnAFigureReachesIt(int spell)
        {
            var g = Party(spell >= ProphetSpells.PriestBase ? ItemRules.ClassCleric : ItemRules.ClassMage, 9);
            Before(g, 6);
            Assert.That(g.DrawList.Find(SpriteKind.Monster, 0), Is.Not.Negative, "it is seen");
            Assert.That(Cast(g, spell, n => (150, 160), 0), Is.Not.EqualTo(SpellCast.Aborted), $"spell {spell:x}");
        }

        // The dead member `target` is asked for by the priest's spell.
        static int Raise(GameState g, int target)
        {
            var result = new Out<int> { Value = g.Spells.Cures(g, ProphetSpellCasts.RaiseDead, target, 0) ?? -99 };
            return result.Value;
        }

        static Character Dead(GameState g, int member, int days)
        {
            var c = g.Party[member];
            (c.Status, c.HitPoints, c.DaysDead) = (CombatRules.StatusDead, 0, days);
            return c;
        }

        [Test]
        public void TheDeadAreRaisedWithinAsManyDaysAsThePriestHasLevels()
        {
            var g = Party(ItemRules.ClassCleric, 7);
            var c = Dead(g, 1, 7);
            Assert.That((Raise(g, 1), c.Status), Is.EqualTo((SpellCast.Refused, CombatRules.StatusDead)), "seven days, level seven");
            c.DaysDead = 6;
            Assert.That((Raise(g, 1), c.Status, c.HitPoints, c.DaysDead, c.Ability[Constitution]), Is.EqualTo((SpellCast.Cast, 0, 1, 0, 15)));
            Assert.That(c.MaxHitPoints, Is.LessThan(50), "the bonus of the constitution lost");
            Dead(g, 2, 0).Race = PartyMotion.RaceElf;
            Assert.That(Raise(g, 2), Is.EqualTo(SpellCast.Refused), "an elf");
            Assert.That(Raise(g, 3), Is.EqualTo(SpellCast.Refused), "who lives");
        }

        [Test]
        public void ACurseLiftedComesBack()
        {
            var g = Party(ItemRules.ClassMage, 7);
            var c = g.Party[1];
            c.Status = CombatRules.StatusCursed;
            Assert.That(g.Spells.Cures(g, ProphetSpellCasts.LiftCurse, 1, 0), Is.EqualTo(SpellCast.Cast));
            Assert.That((c.Status, c.CurseReturns), Is.EqualTo((0, g.Clock.GameClock + 7 * TenHours)));
            g.Clock.GameClock = c.CurseReturns - 1;
            MemberEffects.ExpireEffects(g);
            Assert.That(c.Status, Is.Zero);
            g.Clock.GameClock++;
            MemberEffects.ExpireEffects(g);
            Assert.That((c.Status, c.CurseReturns), Is.EqualTo((CombatRules.StatusCursed, 0)));
        }

        /// <summary>The party leaps two cells and more over free ground, in step mode two, and comes down where it cannot go on.</summary>
        [TestCase(false, 7 * 0x5555), TestCase(true, 2 * 0x10000)]
        public void ALeapEndsOnTheFloor(bool steps, int length)
        {
            var g = Party(ItemRules.ClassMage, 5);
            TestWorld.RunClicking(g, PartyMotion.Teleport(g, g.PartyX >> 16, g.PartyY >> 16, 0xa0, 0x60, 0, HighLevel));
            g.Here.Monsters.Clear();
            var lv = g.Here.Data;
            bool Free(int x, int y)
            {
                (g.PartyX, g.PartyY) = (TestWorld.Fx(x, 0x8000), TestWorld.Fx(y, 0x8000));
                return !ProphetDesert.OneRow(g) && Enumerable.Range(-4, 9).All(dy => Enumerable.Range(-4, 9).All(dx => (lv.WordAt((y + dy) * lv.Width + x + dx) & 0x3F) == 0 && g.Here.Objects.Find(x + dx, y + dy) == null));
            }
            Assert.That(Enumerable.Range(10 * lv.Width, 200 * lv.Width).Any(at => at % lv.Width > 10 && at % lv.Width < lv.Width - 10 && Free(at % lv.Width, at / lv.Width)), Is.True, "an open place");
            int far = 0;
            g.StepMovement = steps;
            for (int angle = 0; angle < 360; angle += 90)
            {
                g.SetFacing(angle);
                (int x, int y) = (g.PartyX, g.PartyY);
                Assert.That(Cast(g, ProphetSpellCasts.Leap), Is.EqualTo(SpellCast.Attempted));
                Assert.That(g.PartyHeight, Is.EqualTo(g.Numbers.HeightOnFloor));
                far = Math.Max(far, Math.Abs(g.PartyX - x) + Math.Abs(g.PartyY - y));
                (g.PartyX, g.PartyY) = (x, y);
            }
            Assert.That(far, Is.EqualTo(length).Within(0x100));
        }

        /// <summary>DF-E704: with a wall five cells ahead the ray strikes a figure three cells away, in step mode too.</summary>
        [Test]
        public void TheRayIsAsLongInStepMode([Values] bool steps)
        {
            const int ray = 0x5c, away = 3, wall = 5, hunting = 0x10000000, proof = 0x80000;
            var g = Party(ItemRules.ClassMage, 14);
            TestWorld.RunClicking(g, PartyMotion.Teleport(g, g.PartyX >> 16, g.PartyY >> 16, 0xa0, 0x60, 0, HighLevel));
            g.Here.Monsters.Clear();
            g.StepMovement = steps;
            g.SetFacing(0);
            int col = g.PartyX >> 16, row = g.PartyY >> 16;
            var lv = g.Here.Data;
            for (int k = 0; k <= wall; k++) lv.SetWordAt((row + k) * lv.Width + col, k == wall ? 1 : 0);
            int type = Enumerable.Range(1, 0x20).First(t => !CombatRules.Proof(g, g.TypeNumbered(t), proof));
            var m = new PlacedObject { Type = type, Hp = 1000, Flags = g.TypeNumbered(type).Flags | hunting, Walk = FigureWalkState.Facing(0), Row = g.PartyY + (away << 16), Col = g.PartyX, Cell = (row + away) * lv.Width + col };
            g.Here.Monsters.Add(m);
            Cast(g, ray, _ => (100, 160));
            Assert.That((m.Hp < 1000, g.StepMovement), Is.EqualTo((true, steps)));
        }

        /// <summary>Seven steps of the way ahead are felt; the party stands where it stood and faces along the map.</summary>
        [Test]
        public void FeelingAheadLeavesThePartyWhereItIs()
        {
            var g = Party(ItemRules.ClassCleric, 5);
            g.SetFacing(100);
            (int x, int y) = (g.PartyX, g.PartyY);
            Cast(g, 0x96);
            Assert.That((g.PartyX, g.PartyY, g.Facing), Is.EqualTo((x, y, 90)));
        }

        [Test]
        public void MagicOnThePartyAndTheMissilesNearItEnd()
        {
            var g = Party(ItemRules.ClassMage, 5);
            MemberEffects.Set(g.Party[2], 4);
            g.Party[2].EffectTimer[4] = g.Clock.GameClock + Hour;
            g.Missiles.Clear();
            ProphetMissiles.Place(g, 0, 0, 0, g.PartyY, g.PartyX + (4 << 16));
            ProphetMissiles.Place(g, 0, 0, 0, g.PartyY, g.PartyX - (5 << 16));
            Cast(g, 0x24);
            Assert.That((g.Party[2].HasEffect(4), g.Missiles.Count), Is.EqualTo((false, 1)));
        }

        /// <summary>The party goes to the cell clicked on the map; a wall is no goal and the choice goes on.</summary>
        [Test]
        public void TheMapsCellIsWhereThePartyGoes()
        {
            var g = Party(ItemRules.ClassMage, 9);
            var hooks = (ProphetHooks)g.Story;
            int x = g.PartyX >> 16, y = g.PartyY >> 16, level = g.Level;
            Assert.That(Cast(g, 0x4b, n => OnMap(g, n)), Is.EqualTo(SpellCast.Cast));
            Assert.That((g.PartyX >> 16, g.PartyY >> 16), Is.Not.EqualTo((x, y)));
            Assert.That((g.PartyX >> 16, g.PartyY >> 16, g.Level), Is.EqualTo((hooks.PickedCell.Col, hooks.PickedCell.Row, hooks.PickedCell.Level)));
            Assert.That((g.Here.Data.WordAt((g.PartyY >> 16) * g.Here.Data.Width + (g.PartyX >> 16)) & 0x3F, hooks.PicksCell, hooks.MovedByStone), Is.EqualTo((0, false, false)));
        }

        // ---- what the second reading of the program found ----

        /// <summary>What lets the ninth people recover outlives their death, no other effect and no other people's does.</summary>
        [Test]
        public void TheNinthPeoplesRecoveryOutlivesDeath([Values(0, 9)] int race, [Values] bool dead)
        {
            const int recovery = 0x23, bless = 3;
            var g = Party(ItemRules.ClassFighter, 1);
            var c = g.Party[0];
            c.Race = (byte)race;
            MemberEffects.Set(c, recovery);
            MemberEffects.Set(c, bless);
            if (dead) c.Status = CombatRules.StatusDead;
            MemberEffects.DispelMagic(g, 0);
            Assert.That((c.HasEffect(recovery), c.HasEffect(bless)), Is.EqualTo((race == 9 && dead, false)));
        }

        /// <summary>Dispelling ends the effects on the party, but not what its own spell gave a weapon (DF-E738).</summary>
        [Test]
        public void DispellingLeavesAWeaponsPlus()
        {
            const int bless = 3;
            var g = Party(ItemRules.ClassFighter, 1);
            var c = g.Party[0];
            MemberEffects.Set(c, bless);
            c.SlotBonus[PartyInventory.SlotHand0] = 2;
            MemberEffects.DispelMagic(g, -1);
            Assert.That((c.HasEffect(bless), c.SlotBonus[PartyInventory.SlotHand0]), Is.EqualTo((false, 2)));
        }

        /// <summary>The greatest cure leaves nobody blind but the companion with that one face, whom nothing cures.</summary>
        [Test]
        public void OnlyTheBlindCompanionStaysBlind([Values(0x2d, 0x2e)] int face, [Values] bool companion)
        {
            const int blind = 0x10, companionMark = 0x80;
            var g = Party(ItemRules.ClassFighter, 1);
            var c = g.Party[0];
            c.Portrait = (byte)face;
            c.Status = blind | (companion ? companionMark : 0);
            Assert.That(ProphetSpellCasts.Cures(g, 0xeb, 0, 0), Is.EqualTo(SpellCast.Cast));
            Assert.That((c.Status & blind) != 0, Is.EqualTo(companion && face == 0x2e));
        }

        /// <summary>Who dies of Death Spell stays dead.</summary>
        [Test]
        public void DeathSpellKeepsFiguresFromRising()
        {
            var g = Party(ItemRules.ClassMage, 14);
            var m = TestWorld.Figure(g.PartyY, g.PartyX, 5);
            (m.Hp, m.Flags, m.Walk) = (3, FigureWalk.AwakeBit | ProphetFigures.RisesBit, new FigureWalkState { Attack = 1 });
            m.Cell = (g.PartyY >> 16) * g.Here.Data.Width + (g.PartyX >> 16);
            g.Here.Monsters.Clear();
            g.Here.Monsters.Add(m);
            Run(g, SpellEffects.DeathSpell(g, 10, 0x12));
            Assert.That((m.Hp <= 0, m.Flags & ProphetFigures.RisesBit), Is.EqualTo((true, 0)));
        }

        /// <summary>The mage's spell shows invisible figures and leaves illusions walls; what sees through those sees the figures too.</summary>
        [TestCase(0x1d, true, false)]
        [TestCase(0x11, true, true)]
        [TestCase(0x29, true, true)]
        [TestCase(-1, false, false)]
        public void WhichSpellSeesWhat(int effect, bool figures, bool walls)
        {
            var g = Start();       // with its empty places
            if (effect >= 0) MemberEffects.Set(Array.Find(g.Party, c => c.Status == 0), effect);
            foreach (var (counted, counter) in g.Combat.CountedEffects)
                if (counted == effect && counter == SpellCounter.SeeIllusions) g.SeeIllusions++;
            Assert.That((PartyInventory.SeesInvisible(g), PartyInventory.SeesHidden(g)), Is.EqualTo((figures, walls)));
        }

        /// <summary>A figure nobody sees has no picture, but it is in the list, where a blow finds it; one that hides in the ground is not.</summary>
        [Test]
        public void AnUnseenFigureCanBeStruck()
        {
            var tables = ProphetDrawList.Numbers(new DrawTables());
            var m = TestWorld.Figure(0, 0, 6);
            m.Flags = ProphetFigures.InvisibleBit;
            Assert.That((tables.Hidden(m), tables.Unseen(m, false), tables.Unseen(m, true)), Is.EqualTo((false, true, false)));
            m.Flags = ProphetFigures.HiddenBit;
            Assert.That((tables.Hidden(m), tables.Unseen(m, false)), Is.EqualTo((true, false)));

            var g = Party(ItemRules.ClassMage, 9);
            m = Before(g, 6);
            Assert.That(FigureCombat.PickTarget(g, 0), Is.Zero, "seen");
            m.Flags |= ProphetFigures.InvisibleBit;
            Run(g, g.Story.WorldStepAndRender());
            Assert.That((FigureCombat.PickTarget(g, 0), g.DrawList[g.DrawList.Find(SpriteKind.Monster, 0)].Image), Is.EqualTo((0, -1)), "unseen");
        }
    }
}
