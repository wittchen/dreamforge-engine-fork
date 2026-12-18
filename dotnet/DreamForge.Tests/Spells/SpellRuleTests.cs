// SPDX-License-Identifier: GPL-3.0-only
// The target and member rules of the spells (Simulation/Spells/SpellRules) after revenloft-re's templates (commit
// 10017b3): tests/game/spells/t_tgt2.c with tgtcase.c (tgt2.txt, family dir: every case and its checksum),
// t_som2.c with somcase.c (som2.txt: the readable lines; the checksum runs over the stubs' log and dice),
// t_spb2.c with spbcase.c (spb2.txt: the dexterity lines; the strength lines store the stub's own return value) and
// t_pbf2.c with pbfcase.c (pbf2.txt: every case and its checksum). The fixed bugs B045 (a), B045 (b) and B050 each have
// a test that fails without the fix.
using System;
using System.Collections.Generic;
using System.Linq;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;
using DreamForge.Tests.Items;
using DreamForge.Tests.World;
using NUnit.Framework;

namespace DreamForge.Tests.Spells
{
    public class SpellRuleTests
    {
        // ---- helpers: the party's byte image (struct party_member), the spell numbers of the templates ----

        /// <summary>
        /// The spells' tables of the tests: the cures' numbers of Strahd (area 1), and Slow Poison's spell and effect
        /// number as revenloft-re has them (include/spells.h SPELL_SLOW_POISON; cast.c:1049 passes effect 0x10).
        /// </summary>
        static SpellTables Tables()
        {
            var t = StrahdSpells.Tables;
            return new SpellTables
            {
                RaiseDead = t.RaiseDead, RemoveParalysis = t.RemoveParalysis, NeutralizePoison = t.NeutralizePoison, CureDisease = t.CureDisease,
                SlowPoison = 0x5d, SlowPoisonEffect = 0x10,
            };
        }

        static GameState Party()
        {
            var g = ItemWorld.New(ItemWorld.Types());
            g.Spells = Tables();
            return g;
        }

        /// <summary>A member as the templates' memset leaves it: every field the image holds 0.</summary>
        static void Clear(Character c)
        {
            c.Status = 0;
            c.Race = 0;
            Array.Clear(c.BaseAbility, 0, c.BaseAbility.Length);
            Array.Clear(c.Ability, 0, c.Ability.Length);
            c.ArmourAbsorb = c.StrengthBoost = c.DexBoost = c.Effects = c.AbsorbExtra = c.StoneskinCount = 0;
            Array.Clear(c.EffectTimer, 0, c.EffectTimer.Length);
        }

        /// <summary>
        /// The templates' stub of party_class_level answers one level for every class and member; here each member is a
        /// cleric and a mage of that level (the class slots are not part of the image the checksums read).
        /// </summary>
        static void Levels(GameState g, int level)
        {
            foreach (var c in g.Party)
            {
                c.ClassIds[0] = ItemRules.ClassCleric; c.ClassIds[1] = ItemRules.ClassMage; c.ClassIds[2] = -1;
                c.Levels[0] = c.Levels[1] = level; c.Levels[2] = 0;
            }
        }

        const int RecordSize = 0x248;

        /// <summary>The four records as the templates' g_party holds them (revenloft-re include/records.h), with the fields the cases set and the rules change.</summary>
        static byte[] PartyImage(GameState g)
        {
            var b = new byte[GameState.PartySize * RecordSize];
            void I32(int at, int v) { b[at] = (byte)v; b[at + 1] = (byte)(v >> 8); b[at + 2] = (byte)(v >> 16); b[at + 3] = (byte)(v >> 24); }
            for (int m = 0; m < GameState.PartySize; m++)
            {
                var c = g.Party[m];
                int o = m * RecordSize;
                b[o + 0x10] = (byte)c.Status; b[o + 0x11] = (byte)(c.Status >> 8);
                b[o + 0x14] = (byte)c.Race;
                for (int i = 0; i < Character.Abilities; i++) { b[o + 0x32 + 2 * i] = (byte)c.BaseAbility[i]; b[o + 0x33 + 2 * i] = (byte)c.Ability[i]; }
                I32(o + 0x117, c.ArmourAbsorb);
                I32(o + 0x123, c.StrengthBoost);
                I32(o + 0x127, c.DexBoost);
                I32(o + 0x132, c.Effects);
                for (int k = 0; k < MemberEffects.SpellEffectCount; k++) I32(o + 0x136 + 4 * k, c.EffectTimer[k]);
                I32(o + 0x1ea, c.AbsorbExtra);
                I32(o + 0x1f2, c.StoneskinCount);
            }
            return b;
        }

        static uint State(GameState g) => Template.Crc(0, PartyImage(g));

        // ---- tgt2, family dir: spell_direction_of_click and spell_direction_default ----

        static readonly string[] DirLines =
        {
            "dir.0 mode=1 step=1 facing=123 clicks=3 last=(170,280) -> 123",
            "dir.1 mode=0 step=1 facing=257 clicks=3 last=(248,81) -> 128",
            "dir.2 mode=1 step=0 facing=213 clicks=2 last=(111,106) -> 231",
            "dir.3 mode=1 step=0 facing=44 clicks=3 last=(204,161) -> 44",
            "dir.4 mode=1 step=0 facing=183 clicks=4 last=(257,236) -> 173",
            "dir.5 mode=1 step=0 facing=304 clicks=3 last=(259,150) -> 262",
            "dir.6 mode=1 step=0 facing=39 clicks=2 last=(221,122) -> 51",
            "dir.7 mode=1 step=0 facing=29 clicks=4 last=(240,287) -> 68",
            "dir.8 mode=1 step=0 facing=345 clicks=3 last=(43,160) -> 345",
            "dir.9 mode=1 step=0 facing=51 clicks=1 last=(205,251) -> 21",
            "dir.10 mode=0 step=0 facing=123 clicks=2 last=(4,148) -> 29",
            "dir.11 mode=0 step=1 facing=90 clicks=3 last=(4,254) -> 128",
            "dir.12 mode=0 step=1 facing=44 clicks=3 last=(196,238) -> 128",
            "dir.13 mode=1 step=0 facing=210 clicks=2 last=(39,157) -> 211",
            "dir.14 mode=0 step=0 facing=297 clicks=2 last=(134,287) -> 255",
            "dir.15 mode=0 step=0 facing=119 clicks=1 last=(4,161) -> 129",
        };

        /// <summary>
        /// tgt2's family dir: 400 cases of t_tgt2.c with tgtcase.c (seed 3110) on Strahd's view area: with step movement
        /// the default direction, else the first click inside the view; the printed lines and dir.crc with the sum. The
        /// template's x is the screen row, its y the column.
        /// </summary>
        [Test]
        public void DirectionsAsTheTemplate()
        {
            var g = TestWorld.New();
            g.Controls = StrahdsPossession.Profile.Screen.Controls;
            short[] xb = { 2, 3, 4, 0x103, 0x104, 0x200, -1 }, yb = { 0x1f, 0x20, 0x9f, 0xa0, 0xa1, 0x11f, 0x120, 0, 0x300 };
            var r = new Template.Rand(3110);
            uint cc = 0;
            long sum = 0;
            var lines = new List<string>();
            for (int n = 0; n < 400; n++)
            {
                int mode = r.Below(2);
                bool step = r.Below(4) == 0;
                int facing = r.Below(360), clicks = 1 + r.Below(4);
                var x = new int[clicks];
                var y = new int[clicks];
                for (int q = 0; q < clicks; q++)
                {
                    if (q < clicks - 1)
                    {
                        x[q] = (short)(r.Below(2) != 0 ? xb[r.Below(7)] : r.Below(0x120));
                        y[q] = (short)(r.Below(2) != 0 ? yb[r.Below(9)] : r.Below(0x140));
                    }
                    else
                    {
                        x[q] = (short)(r.Below(3) != 0 ? 4 + r.Below(0x100) : (r.Below(2) != 0 ? 4 : 0x103));
                        y[q] = (short)(r.Below(3) != 0 ? 0x20 + r.Below(0x100) : yb[1 + r.Below(5)]);
                    }
                }
                g.Facing = facing;
                int result;
                if (step) result = SpellRules.DirectionDefault(g, mode);
                else
                {
                    result = -1;
                    for (int q = 0; result == -1; q++) result = SpellRules.DirectionOfClick(g, mode, x[q], y[q]);
                }
                sum += result;
                cc = Template.CrcLong(Template.CrcLong(cc, n), result);
                if (n < 16) lines.Add($"dir.{n} mode={mode} step={(step ? 1 : 0)} facing={facing} clicks={clicks} last=({x[clicks - 1]},{y[clicks - 1]}) -> {result}");
            }
            Assert.That(lines, Is.EqualTo(DirLines), "the printed cases");
            Assert.That((cc, sum), Is.EqualTo((0xd9a0b007u, 64010L)), "dir.crc and the sum over the 400 cases");
        }

        // ---- B050: spell_view_has_monster reads the list only ----

        /// <summary>The last frame's draw list built from <paramref name="figures"/>, every one in view.</summary>
        static void DrawFigures(GameState g, params PlacedObject[] figures)
        {
            g.DrawList.Build(new DrawScene
            {
                MonsterTypes = new[] { new MonsterType { Views = 1 } }, Monsters = figures.ToList(), InView = _ => true,
                Project = (int row, int col, ref int column, out int size) => { column = 0x80; size = 0x200; },
            });
        }

        /// <summary>
        /// B050 (fixed): only the list's entries are read. An empty list and one whose only figure is gone have no figure to
        /// pick; a figure in it has. The original read the entry behind the end too (C# throws there).
        /// </summary>
        [Test]
        public void B050OnlyTheListsEntriesCount()
        {
            var g = TestWorld.New();
            DrawFigures(g);
            Assert.That(SpellRules.ViewHasMonster(g), Is.False, "an empty list");
            DrawFigures(g, new PlacedObject { Row = 0x20000, Col = 0x20000, Absent = true });
            Assert.That((g.DrawList.Count, SpellRules.ViewHasMonster(g)), Is.EqualTo((0, false)), "a figure that is gone is not listed");
            DrawFigures(g, new PlacedObject { Row = 0x20000, Col = 0x20000 });
            Assert.That((g.DrawList.Count, SpellRules.ViewHasMonster(g)), Is.EqualTo((1, true)), "a figure in view");
        }

        // ---- som2: the member target rules ----

        static readonly (int n, int spell, int mask, int result, uint state)[] SomLines =
        {
            (0, 5, 0x200000, 0, 0x0d5cb7e4), (1, 100, 0x200000, 0, 0x14e5b9ee), (2, 104, 0x800, 0, 0x2c91be36), (3, 4, 0x800, 0, 0xcf6c0471),
            (4, 113, 0x10, 1, 0x68a0d0b8), (5, 100, 0x200000, 0, 0x721528e5), (6, 18, 0x800, 1, 0xed70291e), (7, 93, 0x40, 1, 0x615bd760),
            (8, 7, 1, 0, 0xc773b4ce), (9, 12, 0x200000, 1, 0xd9b39680), (10, 4, 0x40, 0, 0x544e96be), (11, 123, 0x10, 1, 0x466d8d94),
            (12, 21, 1, 0, 0x4a7a14ce), (13, 123, 1, 1, 0x75f2f8aa), (14, 0, 0x10, 0, 0x7c7434de), (15, 21, 0x10, 1, 0xa6b254ae),
            (16, 12, 1, 1, 0xeb8f16cc), (17, 1, 0x800, 1, 0x12c6f288), (18, 25, 0x200000, 0, 0x5b036c78), (19, 21, 0x800, 1, 0xc1eddb2d),
            (20, 10, 0x10, 1, 0x63cb3719), (21, 104, 0x40, 1, 0xefd74c7e), (22, 123, 0x10, 1, 0x695c226b), (23, 2, 0x800, 0, 0x5519dc18),
            (24, 100, 1, 0, 0x98547043), (25, 25, 0x800, 1, 0x2c0ce0bc), (26, 5, 0x10, 0, 0x42be688e), (27, 25, 0x10, 0, 0xf1622693),
            (28, 100, 1, 0, 0x304aec84), (29, 93, 0x40, 0, 0x6b3f2b9a), (30, 4, 0x200000, 0, 0x108703c3), (31, 13, 0x200000, 0, 0x016b9253),
            (32, 7, 1, 0, 0x0cfdb3e4), (33, 104, 0x800, 0, 0x30132e84), (34, 11, 0x800, 0, 0x5ccae111), (35, 93, 0x800, 0, 0x01005c0f),
            (36, 2, 0x200000, 0, 0xb38bd242), (37, 123, 1, 0, 0x06f79d38), (38, 113, 0x800, 0, 0xf6d2d6df), (39, 8, 1, 1, 0x7d8f8ef2),
        };

        /// <summary>
        /// som2's printed cases: t_som2.c with somcase.c (seed 3114), the clicks as spell_cast_on_member takes them (a right
        /// click cancels, a click on a portrait of a member who may receive the spell casts it), the result and the checksum
        /// of the party's records. The template's stubs answer the clock, the class level and the dice; here the clock and the
        /// levels are set, and the game's generator is seeded so that its first die gives the stub's roll. Where no seed can
        /// (Stoneskin's bonus of half the level above the stub's roll) a case that casts is passed over. The checksum over all
        /// cases runs over the stubs' log and is not rebuilt.
        /// </summary>
        [Test]
        public void MemberTargetsAsTheTemplate()
        {
            var g = Party();
            g.Controls = new PlayScreenControls();
            ushort[] st = { 0, 0, 0, 0x8000, 0x4000, 0x1000, 0x0800, 0x0400, 0x0c00, 0x1800 };
            int[] sp = { 0x7b, 0x68, 0x71, 0x5d, 0x64 }, mk = { 0x40, 0x800, 1, 0x10, 0x200000 };
            var r = new Template.Rand(3114);
            var seen = new List<(int, int, int, int, uint)>();
            var expected = new List<(int, int, int, int, uint)>();
            int passed = 0;
            for (int n = 0; n < 40; n++)
            {
                for (int m = 0; m < 4; m++)
                {
                    var c = g.Party[m];
                    Clear(c);
                    c.Status = st[r.Below(10)];
                    c.Effects = (int)(r.Next() & 0xffff);
                    c.StoneskinCount = r.Below(9);
                    c.AbsorbExtra = r.Below(9);
                    c.ArmourAbsorb = r.Below(9);
                }
                int[] x0 = new int[4], y0 = new int[4], x1 = new int[4], y1 = new int[4];
                for (int k = 0; k < 4; k++)
                {
                    x0[k] = 10 + k * 60 + r.Below(5);
                    y0[k] = 100 + r.Below(5);
                    x1[k] = x0[k] + 40 + r.Below(30);
                    y1[k] = y0[k] + 30;
                }
                int spell, duration;
                if (r.Below(3) != 0) { spell = r.Below(26); duration = r.Below(6); }
                else { spell = sp[r.Below(5)]; duration = 0; }
                int mask = mk[r.Below(5)];
                r.Below(5);                                        // the animation
                if (r.Below(3) != 0) r.Below(20);                  // the sound
                int caster = r.Below(4), unit = 1 + r.Below(0x438);
                int clock = r.Below(100000), dice = 1 + r.Below(8), level = r.Below(20);
                int clicks = 1 + r.Below(4);
                var cx = new int[clicks];
                var cy = new int[clicks];
                var cb = new int[clicks];
                for (int q = 0; q < clicks; q++)
                {
                    int how = r.Below(5);
                    if ((q == clicks - 1 && r.Below(3) == 0) || how == 0) { cx[q] = r.Below(300); cy[q] = r.Below(200); cb[q] = 2; }
                    else if (how <= 3)
                    {
                        int k = r.Below(4);
                        cx[q] = x0[k] + r.Below(x1[k] - x0[k] + 2);
                        cy[q] = y0[k] + r.Below(32);
                        cb[q] = 1;
                    }
                    else { cx[q] = r.Below(300); cy[q] = r.Below(200); cb[q] = 1; }
                }
                cb[clicks - 1] |= 2;

                g.Controls.Areas = Enumerable.Range(0, 4)
                    .Select(k => new ClickArea(new ScreenBox(y0[k], x0[k], y1[k] - y0[k] + 1, x1[k] - x0[k] + 1), ScreenAction.Portrait, k)).ToArray();
                Levels(g, level);
                g.Clock.GameClock = clock;
                bool stoneskin = mask == CombatRules.EffectStoneskin;
                int die = stoneskin ? dice - level / 2 : dice, sides = stoneskin ? 4 : 8;
                bool seeded = die >= 1 && die <= sides;
                if (seeded) g.Random.Seed(SeedFor(die, sides));

                int result = -1;
                for (int q = 0; result == -1; q++)
                {
                    int i = q < clicks ? q : clicks - 1;
                    if ((cb[i] & 2) != 0) { result = 0; break; }
                    int target = SpellRules.MemberAtClick(g, cx[i], cy[i]);
                    if (target != -1 && SpellRules.MemberTargetable(g, spell, target))
                    {
                        SpellRules.MemberEffectApply(g, mask, spell, duration, caster, unit, target);
                        SpellRules.MemberCastEnd(g, spell, target, caster);
                        result = 1;
                    }
                }
                if (result == 1 && (stoneskin || mask == 1 << MemberEffects.EffectAbsorb) && !seeded) { passed++; continue; }
                seen.Add((n, spell, mask, result, State(g)));
                expected.Add(SomLines[n]);
            }
            Assert.That(seen, Is.EqualTo(expected), "result and the party's checksum per printed case");
            Assert.That(passed, Is.LessThan(5), "cases passed over for want of a seed");
        }

        /// <summary>A seed of the game's generator whose first die of <paramref name="sides"/> sides is <paramref name="die"/>.</summary>
        static uint SeedFor(int die, int sides)
        {
            for (uint s = 0; ; s++)
            {
                var probe = new DreamForge.Core.OriginalRandom(s);
                if (Dice.Roll(probe, 1, sides, 0, 0) == die) return s;
            }
        }

        // ---- B045 (a), (b) ----

        /// <summary>
        /// B045 (a), fixed (Thomas, 18.12.2026): Armour cast by a mage of level 7 on a fighter gives the caster's level + 8
        /// points of armour absorption and clears its timer; the original took the target's mage level (1 without the
        /// class: 9 points).
        /// </summary>
        [Test]
        public void B045ArmoursPoolComesFromTheCaster()
        {
            var g = Party();
            g.Party[1] = ItemWorld.Member(ItemRules.ClassMage);
            g.Party[1].Levels[0] = 7;
            var fighter = g.Party[0];
            fighter.EffectTimer[SpellRules.ArmourEffect] = 1234;
            SpellRules.MemberCastEnd(g, SpellRules.ArmourEffect, 0, 1);
            Assert.That((fighter.ArmourAbsorb, fighter.EffectTimer[SpellRules.ArmourEffect]), Is.EqualTo((15, 0)), "the caster's mage level + 8, no timer");
            g.Party[1].ArmourAbsorb = 0;
            SpellRules.MemberCastEnd(g, SpellRules.ArmourEffect + 2, 0, 1);
            Assert.That(g.Party[1].ArmourAbsorb, Is.EqualTo(0), "another effect leaves the pools alone");
        }

        /// <summary>
        /// B045 (b), fixed (Thomas, 18.12.2026): Slow Poison's cast passes its effect number, and only a poisoned member may
        /// receive it; the original's test never matched, so it went to any living member.
        /// </summary>
        [Test]
        public void B045SlowPoisonGoesToAPoisonedMemberOnly()
        {
            var g = Party();
            int effect = g.Spells.SlowPoisonEffect;
            g.Party[2].Status = CombatRules.StatusPoisoned;
            Assert.That(SpellRules.MemberTargetable(g, effect, 0), Is.False, "a living member who is not poisoned");
            Assert.That(SpellRules.MemberTargetable(g, effect, 2), Is.True, "a poisoned member");
            Assert.That(SpellRules.MemberTargetable(g, 9, 0), Is.True, "another effect number goes to any living member");
        }

        // ---- spb2: the dexterity spell; the strength spell's cap ----

        static readonly (int n, int member, int result, uint state)[] DexLines =
        {
            (1, 3, 1, 0x5033f585), (3, 1, 0, 0x019d7814), (5, 0, 1, 0x17bcfa49), (7, 0, 1, 0x87a76f27), (9, 1, 1, 0x05867e0d),
            (11, 0, 1, 0x6cfaff43), (13, 0, 1, 0x117a62f4), (15, 2, 0, 0x8cdbdf0b), (17, 0, 1, 0x0dd6aaa6), (19, 2, 1, 0xa718a6c1),
            (21, 2, 1, 0xccfe0509), (23, 0, 1, 0x7120fc0d), (25, 0, 1, 0xfdd80b6d), (27, 0, 1, 0x5b5b5b25), (29, 2, 1, 0xe98ccfc9),
            (31, 2, 1, 0x9b42e47c), (33, 0, 1, 0xbc83b812), (35, 3, 1, 0x10804ba1), (37, 2, 0, 0x1857da0f), (39, 3, 1, 0x256a9160),
        };

        /// <summary>
        /// spb2's printed dexterity cases (t_spb2.c with spbcase.c, seed 3113; the odd cases): refused when the member has the
        /// effect, else applied; the result and the party's checksum. The strength cases are not compared: the template's
        /// stub of member_add_strength returns a made-up value the rule stores, where the port adds the strength.
        /// </summary>
        [Test]
        public void DexterityAsTheTemplate()
        {
            var g = Party();
            var r = new Template.Rand(3113);
            var seen = new List<(int, int, int, uint)>();
            for (int n = 0; n < 40; n++)
            {
                for (int m = 0; m < 4; m++)
                {
                    var c = g.Party[m];
                    Clear(c);
                    int keep = r.Below(3) != 0 ? 0x3000 : 0;
                    c.Effects = (int)(r.Next() & 0x3fff) & ~keep;
                    c.Race = r.Below(6);
                    c.BaseAbility[0] = r.Below(2) != 0 ? 3 + r.Below(16) : 15 + r.Below(4);
                    c.Ability[1] = r.Below(2) != 0 ? 3 + r.Below(17) : 16 + r.Below(4);
                    c.StrengthBoost = r.Below(5);
                    c.DexBoost = r.Below(5);
                    c.EffectTimer[MemberEffects.EffectStrength] = 11;
                    c.EffectTimer[MemberEffects.EffectDexterity] = 22;
                }
                int member = r.Below(4), level = r.Below(22), clock = r.Below(200000);
                if ((n & 1) == 0) continue;
                Levels(g, level);
                g.Clock.GameClock = clock;
                int result = 0;
                if ((g.Party[member].Effects & 1 << MemberEffects.EffectDexterity) == 0)
                {
                    SpellRules.DexterityBoostApply(g, member);
                    result = 1;
                }
                seen.Add((n, member, result, State(g)));
            }
            Assert.That(seen, Is.EqualTo(DexLines));
        }

        /// <summary>
        /// The strength spell: the bonus 1 + cleric level / 3 is cut so that the rolled strength reaches 17 for a halfling
        /// and 18 for the others, added through the strength rule and kept; the effect runs cleric level hours.
        /// </summary>
        [Test]
        public void StrengthIsCutAtTheRacesCap()
        {
            var g = Party();
            Levels(g, 6);
            g.Clock.GameClock = 1000;
            var halfling = g.Party[0];
            halfling.Race = PartyInventory.RaceHalfling;
            halfling.BaseAbility[0] = halfling.Ability[0] = 16;
            SpellRules.StrengthBoostApply(g, 0);
            Assert.That((halfling.StrengthBoost, halfling.Ability[0], halfling.Effects & 1 << MemberEffects.EffectStrength, halfling.EffectTimer[MemberEffects.EffectStrength]),
                        Is.EqualTo((1, 17, 1 << MemberEffects.EffectStrength, 1000 + 6 * ClockState.TicksPerHour)), "3 cut to 1: rolled 16 reaches 17");
            var human = g.Party[1];
            human.BaseAbility[0] = human.Ability[0] = 16;
            SpellRules.StrengthBoostApply(g, 1);
            Assert.That((human.StrengthBoost, human.Ability[0]), Is.EqualTo((2, 18)), "3 cut to 2: rolled 16 reaches 18");
        }

        // ---- pbf2: the party-wide effect and Invisibility ----

        static readonly uint[] PartyStates =
        {
            0x59a04677, 0x8f168abd, 0x8166a174, 0x9658d30c, 0x90b1c3d2, 0xa2944840, 0x37ae7c3c, 0xb1fe2d54, 0xc99c33b2, 0x676aa77e,
            0x6de9d511, 0xd7cc9655, 0x0dd8ed01, 0x541530bd, 0x6cbef8c3, 0x45b5cbef, 0xcb225958, 0xc973f1e5, 0xb94605f4, 0x3e2abb4f,
            0xb90e4ad0, 0xb4755383, 0x29e950d7, 0x38aa9ecc, 0x4b7aaf13, 0xe0d8c01e, 0x5ae690d6, 0xc4fd20c7, 0x7c81cc8a, 0xfc69a8ad,
            0xbc0d587c, 0x1b95430e, 0xac14aace, 0xc9764296, 0xb5ff19af, 0xa3ccfcee, 0x81863397, 0xca9340b1, 0x24392999, 0xb6afccd8,
        };

        /// <summary>
        /// pbf2 (t_pbf2.c with pbfcase.c, seed 3115): 600 cases, the party-wide effect on the even ones and Invisibility on the
        /// odd ones; the party's checksum of the 40 printed cases and party.crc over all. The checksum also runs over the
        /// stubs' log, which the party-wide effect writes once per member not gone (" lvl(3,caster)=level clock=clock");
        /// the test writes it from the same count, so party.crc proves the 600 records (B047 kept: with every member gone
        /// Invisibility sets nothing).
        /// </summary>
        [Test]
        public void PartyEffectsAsTheTemplate()
        {
            var g = Party();
            ushort[] st = { 0, 0, 0x8000, 0x4000, 0x1000, 0x8400, 0x0800 };
            var r = new Template.Rand(3115);
            uint cc = 0;
            var states = new List<uint>();
            for (int n = 0; n < 600; n++)
            {
                for (int m = 0; m < 4; m++)
                {
                    var c = g.Party[m];
                    Clear(c);
                    c.Status = st[r.Below(7)];
                    c.Effects = (int)r.Next();
                    c.EffectTimer[MemberEffects.EffectPartyWide] = r.Below(1000);
                    c.EffectTimer[0] = (int)r.Next();
                }
                int caster = r.Below(4), level = r.Below(20), clock = r.Below(100000);
                Levels(g, level);
                g.Clock.GameClock = clock;
                string log = "";
                if ((n & 1) != 0) SpellRules.InvisibilityApply(g, caster);
                else
                {
                    SpellRules.PartyBuffApply(g, caster);
                    foreach (var c in g.Party)
                        if ((c.Status & ItemRules.StatusGone) == 0) log += $" lvl(3,{caster})={level} clock={clock}";
                }
                uint state = State(g);
                cc = Template.Crc(Template.CrcLong(Template.CrcLong(cc, 0), (int)state), System.Text.Encoding.ASCII.GetBytes(log));
                if (n < 40) states.Add(state);
            }
            Assert.That(states, Is.EqualTo(PartyStates), "the printed cases' checksums");
            Assert.That(cc, Is.EqualTo(0x7a7a0f01u), "party.crc");
        }
    }
}
