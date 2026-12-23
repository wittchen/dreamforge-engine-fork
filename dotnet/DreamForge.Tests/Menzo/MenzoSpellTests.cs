// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Linq;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;
using DreamForge.Tests.World;
using NUnit.Framework;

namespace DreamForge.Tests.Menzo
{
    /// <summary>Menzoberranzan's spells, scrolls, the helm's powers, the depths and the rest, in the world of the game's save.</summary>
    public class MenzoSpellTests
    {
        // The save's two members stand in the places 1 and 2: a mage and a cleric.
        const int Mage = 1, Cleric = 2;
        const int Hand0 = PartyInventory.SlotHand0, Row = 6 * 18, Hour = 0x438;

        static GameState Start()
        {
            var profile = Menzoberranzan.Profile;
            var g = GameWorld.Create(profile, LevelsFile.Open(GameData.Require(profile.Key, "LEVELS.DAT")), name => System.IO.File.ReadAllBytes(GameData.Require(profile.Key, name)));
            TestWorld.RunClicking(g, GameWorld.Start(g, SaveGame.Open(GameData.RequireSave(profile.Key), profile.Saves)));
            while (g.Events.TryTake(out _)) { }
            return g;
        }

        // Runs `sequence` and presses the button again and again, each time at the next place of the screen or always at (row, column) `at`; a choice that
        // takes none of them is given up by the right button.
        static void ClickEverywhere(GameState g, System.Collections.Generic.IEnumerable<Request> sequence, (int Row, int Col)? at = null)
        {
            var runner = new SequenceRunner(sequence);
            int waits = 0;
            for (var r = runner.Advance(0, null); r.Kind != RequestKind.Done; r = runner.Advance(10, null))
            {
                if (++waits > 20000) Assert.Fail("the sequence never ends");
                if (waits % 2 != 0) (g.Input.PointerRow, g.Input.PointerCol) = at ?? (waits * 7 % 400, waits * 11 % 320);
                g.Input.Buttons = waits % 2 == 0 ? 0 : at == null && waits > 1600 ? Mouse.ButtonRight : 1;
            }
            g.Input.Buttons = 0;
        }

        /// <summary>A line of the book stays in the texts' colour when a click has changed it.</summary>
        [Test]
        public void AChangedLineOfTheBookStaysReadable()
        {
            var g = Start();
            const int text = 0xfd, picture = 0x32, magicMissile = 2;
            var cells = (byte[])g.Party[Mage].MageSpells.Clone();
            var points = Enumerable.Repeat((byte)9, SpellTables.Levels).ToArray();
            for (int k = 0; k < SpellBookScreen.Levels; k++) g.SpellBook.Rows[k] = new SpellBookColumn[cells.Length / SpellTables.Levels];
            TestWorld.RunClicking(g, SpellBookScreen.DrawList(g, SpellBooks.Mage, Mage, picture, 6, cells, points, 0x45));
            int top = g.Spells.Book.ListRows[0] + 0x2d + magicMissile * 0xc, left = g.Spells.Book.ListCols[0];
            int Bright() => Enumerable.Range(top, 0xc).Sum(y => Enumerable.Range(left, 100).Count(x => g.Screen.Pages.Page[g.Screen.Pages.ShowPage].Px[y * 320 + x] == text));
            int before = Bright();
            SpellBookScreen.AdjustCount(g, SpellBooks.Mage, top + 4, left + 0x11, picture, cells, points, 0x45);
            Assert.That((cells[5] & 15, before > 100, Bright() > 100), Is.EqualTo((2, true, true)), $"{before} -> {Bright()}");
        }

        /// <summary>Every scroll's spell bears the scroll's name; a shift by one place in the table would leave hardly any.</summary>
        [Test]
        public void EachScrollCastsWhatItNames()
        {
            var g = Start();
            int same = Enumerable.Range(0xe1, 0x13d - 0xe1 + 1).Count(id => g.ItemTypes[id].Name.Split('\'').Skip(1).FirstOrDefault()?.Trim() == SpellBooks.Name(g, MenzoItemUse.SpellOf(id)).Trim());
            Assert.That(same, Is.GreaterThan(75));
        }

        /// <summary>Each spell of the game runs to its end for a caster in the start level, whatever is clicked.</summary>
        [Test]
        public void EverySpellComesToItsEnd()
        {
            foreach (int spell in MenzoSpells.Tables.Branches.Keys)
            {
                var g = Start();
                foreach (var c in g.Party.Where(c => c != null)) (c.HitPoints, c.MaxHitPoints) = (200, 200);
                var result = new Out<int>();
                Assert.DoesNotThrow(() => ClickEverywhere(g, g.CastSpell(g, spell, Mage, result)), $"spell {spell:x}");
                for (int k = 0; k < 40; k++) ClickEverywhere(g, Missiles.WorldStep(g));
            }
        }

        /// <summary>A night's rest heals and makes every prepared spell ready again.</summary>
        [Test]
        public void ARestHealsAndReadiesTheSpells()
        {
            var g = Start();
            g.Here.Monsters.Clear();
            var cleric = g.Party[Cleric];
            int cell = Enumerable.Range(0, cleric.PriestSpells.Length).First(i => SpellBooks.Memorised(cleric.PriestSpells[i]) is > 0 and < 15);
            SpellBooks.SetLeft(cleric.PriestSpells, cell, 0);
            cleric.HitPoints = cleric.MaxHitPoints - 1;
            int before = g.Clock.GameClock;
            ClickEverywhere(g, Rest.Party(g), (0xd0, 0xb0));       // the question's yes
            Assert.That((SpellBooks.Left(cleric.PriestSpells[cell]), cleric.HitPoints), Is.EqualTo((SpellBooks.Memorised(cleric.PriestSpells[cell]), cleric.MaxHitPoints)));
            Assert.That(g.Clock.GameClock, Is.GreaterThan(before));
        }

        /// <summary>The helm's four powers: ready on whoever wears it, two of them free again after their hours, which a save keeps (DF-E439, DF-E440).</summary>
        [Test]
        public void TheHelmsPowersComeBackAfterTheirHours()
        {
            const int helm3 = 0xa5, lightning = Row + 1, gust = Row + 2;
            var g = Start();
            var hooks = (MenzoHooks)g.Story;
            var c = g.Party[Mage];
            c.Caster = 0;
            for (int k = 0; k < 18; k++) c.MageSpells[Row + k] = 0xff;      // nothing it was born with
            PartyInventory.Put(g, Mage, PartyInventory.SlotHead, helm3, 1, 0);
            Assert.That((c.MageSpells.Skip(Row).Take(4).All(b => b == 0x11), c.Caster), Is.EqualTo((true, 8)));

            c.MageSpells[lightning] = c.MageSpells[gust] = 0x01;
            MenzoHelm.Spent(g, MenzoSpellCasts.HelmLightning);
            MenzoHelm.Spent(g, MenzoSpellCasts.HelmPoison + 2);
            void Hours(int count)
            {
                for (int k = 0; k < count; k++)
                {
                    g.Clock.TimeOfDay = (g.Clock.TimeOfDay + 0x10000) % (24 << 16);
                    MenzoHelm.ClockWentOn(g);
                }
            }
            MenzoHelm.ClockWentOn(g);
            Hours(7);
            Assert.That((c.MageSpells[lightning], c.MageSpells[gust]), Is.EqualTo(((byte)0x01, (byte)0x01)), "seven hours");
            var save = SaveGame.Open(GameData.RequireSave("menzo"), Menzoberranzan.Profile.Saves);
            MenzoSaves.PutHelm(g, save, hooks);
            hooks.HelmWait[0] = hooks.HelmWait[1] = 0;
            MenzoSaves.TakeHelm(g, save, hooks);
            MenzoHelm.ClockWentOn(g);
            Assert.That(hooks.HelmWait, Is.EqualTo(new[] { 17, 1 }));
            Hours(1);
            Assert.That((c.MageSpells[lightning], c.MageSpells[gust]), Is.EqualTo(((byte)0x01, (byte)0x11)), "eight hours");
            Hours(16);
            Assert.That(c.MageSpells[lightning], Is.EqualTo(0x11), "a day");

            PartyInventory.Put(g, Mage, PartyInventory.SlotHead, -1, 0);
            Assert.That((c.MageSpells.Skip(Row).Take(4).All(b => b == 0xff), c.Caster & 8), Is.EqualTo((true, 0)), "off");
        }

        /// <summary>The depths harm from the fourteenth level on, but not who carries one of the guarding items.</summary>
        [Test]
        public void TheDepthsHarmWhoIsNotGuarded()
        {
            var g = Start();
            int At(int level)
            {
                g.Level = level;
                return MenzoSpells.DeepHarm(g, Mage);
            }
            Assert.That((At(12), At(13)), Is.EqualTo((0, 4)));
            g.Party[Mage].Items[3] = 0x11;
            Assert.That((At(13), MenzoSpells.DeepHarm(g, Cleric)), Is.EqualTo((0, 4)));

            g.Here.Monsters.Clear();                               // and it goes on in a rest
            foreach (int member in new[] { Mage, Cleric }) g.Party[member].HitPoints = g.Party[member].MaxHitPoints = 5000;
            int cell = Enumerable.Range(0, g.Party[Cleric].PriestSpells.Length).First(i => SpellBooks.Memorised(g.Party[Cleric].PriestSpells[i]) is > 0 and < 15);
            SpellBooks.SetLeft(g.Party[Cleric].PriestSpells, cell, 0);
            ClickEverywhere(g, Rest.Party(g), (0xd0, 0xb0));
            Assert.That((g.Party[Mage].HitPoints, g.Party[Cleric].HitPoints < 5000), Is.EqualTo((5000, true)));
        }

        /// <summary>The hand that is thrown comes back to its thrower and is ready a little later (DF-E434).</summary>
        [Test]
        public void TheThrownHandComesBack()
        {
            var g = Start();
            g.Here.Monsters.Clear();
            var c = g.Party[Mage];
            c.Items[Hand0] = 0x7d;
            TestWorld.Run(g.Story.UseItem(Mage, 0, -1, new Out<int>()));
            Assert.That((c.HandCooldown[0], g.Missiles.Count), Is.EqualTo((int.MaxValue, 1)));
            for (int k = 0; k < 400 && c.HandCooldown[0] == int.MaxValue; k++) TestWorld.RunClicking(g, Missiles.WorldStep(g));
            Assert.That((c.HandCooldown[0], c.Items[Hand0]), Is.EqualTo((g.Clock.GameClock + 0x5a, 0x7d)));
        }

        /// <summary>The spell ends while the hand flies: it is gone, and the member's hand is free.</summary>
        [Test]
        public void TheThrownHandEndsInFlight()
        {
            var g = Start();
            var c = g.Party[Mage];
            c.Items[Hand0] = 0x7d;
            TestWorld.Run(g.Story.UseItem(Mage, 0, -1, new Out<int>()));
            MemberEffects.SpellItemExpire(g, Mage, Array.IndexOf(g.Combat.SpellItems, 0x7d));
            Assert.That((c.Items[Hand0], c.HandCooldown[0], g.MissileCount), Is.EqualTo((-1, 0, 0)));
        }

        /// <summary>Item 0x147 lets every member jump until its level is left.</summary>
        [Test]
        public void TheJumpOfItem147EndsWithItsLevel()
        {
            var g = Start();
            MenzoSpells.JumpBegins(g);
            Assert.That(g.Party.Skip(Mage).Take(2).All(c => c.MageSpells[Row + 17] == 0x11 && (c.Caster & 0x10) != 0), Is.True);
            MenzoSpells.JumpEnds(g);
            Assert.That(g.Party.Skip(Mage).Take(2).Any(c => c.MageSpells[Row + 17] != 0xff || (c.Caster & 0x10) != 0), Is.False);
        }

        /// <summary>A fan of rays strikes every figure once, however many of its points lie on it (DF-E430).</summary>
        [Test]
        public void AFanStrikesEachFigureOnce()
        {
            var g = Start();
            g.Here.Monsters.Clear();
            var first = TestWorld.Figure(2, 2, 5);
            g.Here.Monsters.Add(first);
            var hit = new System.Collections.Generic.List<int>();
            for (int facing = 0; facing < 360 && hit.Count == 0; facing += 45)
            {
                g.Facing = facing;
                PartyMotion.StepVector(g, 0x10000, facing, out int dx, out int dy);
                (first.Row, first.Col, first.Hp, first.Flags) = (g.PartyY + 2 * dy, g.PartyX + 2 * dx, 100, 0x10000000);
                g.Missiles.Clear();
                hit = SpellStrikes.RaysOnce(g, -45, 45, 3, 0, false, 8, g.PartyX, g.PartyY);
            }
            Assert.That(hit, Is.EqualTo(new[] { 0 }));
        }

        // A hostile figure with a hundred points that stands right before the party in the direction `angle`, or so many eighths of a cell on.
        static PlacedObject Foe(GameState g, int angle, int further = 0)
        {
            PartyMotion.StepVector(g, 0x2000, angle, out int dx, out int dy);
            int steps = 1;
            while (PartyMotion.PointNearParty(g, g.PartyY + steps * dy, g.PartyX + steps * dx)) steps++;
            steps += further;
            var m = TestWorld.Figure(2, 2, Enumerable.Range(0, g.MonsterTypes.Length).First(n => g.TypeNumbered(n) is { Hostile: true, Radius: > 0x4000 } t && (t.Resistance & 0x300) == 0));
            (m.Row, m.Col, m.Hp, m.Walk) = (g.PartyY + steps * dy, g.PartyX + steps * dx, 100, new FigureWalkState());
            m.Cell = (ushort)((m.Row >> 16) * g.Here.Data.Width + (m.Col >> 16));
            g.Here.Monsters.Clear();
            g.Here.Monsters.Add(m);
            return m;
        }

        /// <summary>Some figures spare a party with a hidden member; an empty place in the party, whose record is all ones, hides nobody.</summary>
        [TestCase(false)] [TestCase(true)]
        public void OnlyAHiddenMemberIsSpared(bool hidden)
        {
            var g = Start();
            var m = Foe(g, 0);
            m.Type = g.Combat.SparingTypes[0];
            m.Flags = FigureWalk.AwakeBit;
            if (hidden) g.Party[Cleric].Effects2 |= 1 << g.Combat.SparedEffect - Character.FirstWordEffects;
            bool struck = false;
            for (int k = 0; k < 300 && !struck; k++)
            {
                g.Clock.Ticks += 100;
                FigureWalk.Step(g, 0, out _);
                struck = m.Walk.State != 0;
            }
            Assert.That((g.Party[0].HasEffect(g.Combat.SparedEffect), struck), Is.EqualTo((true, !hidden)));
        }

        /// <summary>The helm's bolt strikes who stands right before the party, whichever way it goes (DF-E443), with either way of moving.</summary>
        [Test]
        public void TheHelmsBoltStrikesTheFoeRightBeforeTheParty([Values] bool steps)
        {
            var g = Start();
            g.StepMovement = steps;
            var view = g.Controls.Areas.First(a => a.Action == ScreenAction.View).Box;
            for (int facing = 0; facing < 360; facing += 45)
            {
                g.Facing = facing;
                g.Missiles.Clear();
                var m = Foe(g, facing);
                ClickEverywhere(g, g.CastSpell(g, MenzoSpellCasts.HelmLightning, Mage, new Out<int>()), (view.Y + view.H / 2, view.X + view.W / 2));
                Assert.That(m.Hp, Is.LessThan(100), $"facing {facing}");
            }
        }

        /// <summary>A returning hand thrown slantwise strikes, too (DF-E451).</summary>
        [Test]
        public void TheThrownHandStrikesSlantwise()
        {
            var g = Start();
            int thrown = 0;
            for (int facing = 45; facing < 360; facing += 90)
            {
                g.Facing = facing;
                g.Missiles.Clear();
                var m = Foe(g, facing, 12);
                g.Here.Monsters.Clear();
                bool free = TestWorld.CanStandAt(g, m.Row, m.Col, PartyMotion.MoverProbe) != 0;
                g.Here.Monsters.Add(m);
                if (!free) continue;
                thrown++;
                TestWorld.RunClicking(g, Missiles.Launch(g, g.Combat.ReturningMissile, facing, Mage, g.PartyY, g.PartyX));
                for (int k = 0; k < 40 && g.Missiles.Count > 0; k++) TestWorld.RunClicking(g, Missiles.WorldStep(g));
                Assert.That(m.Hp, Is.LessThan(100), $"facing {facing}");
            }
            Assert.That(thrown, Is.GreaterThan(0));
        }

        /// <summary>The ray that takes everything before it takes the party through no exit (DF-E454).</summary>
        [Test]
        public void TheRayLeavesThePartyInItsLevel()
        {
            var g = Start();
            g.Here.Monsters.Clear();
            g.StepMovement = true;
            var here = g.Here;
            int cast = 0;
            foreach (var exit in here.Data.Records.Where(r => here.Objects.IsExit(r) && r.Enabled).ToArray())
                for (int facing = 0; facing < 360; facing += 90)
                {
                    PartyMotion.StepVector(g, 0x10000, facing, out int dx, out int dy);
                    (g.PartyY, g.PartyX, g.Facing) = ((exit.Y << 16 | 0x8000) - dy, (exit.X << 16 | 0x8000) - dx, facing);
                    if (TestWorld.CanStandAt(g, g.PartyY, g.PartyX, PartyMotion.MoverProbe) == 0) continue;
                    cast++;
                    TestWorld.RunClicking(g, g.CastSpell(g, 0x60, Mage, new Out<int>()));
                    Assert.That((g.Here == here, g.PartyTeleported), Is.EqualTo((true, false)), $"exit {exit.Y}, {exit.X}, facing {facing}");
                }
            Assert.That(cast, Is.GreaterThan(0));
        }

        /// <summary>In step mode the ray that takes everything before it reaches a figure two cells away before a wall four cells away (DF-E681).</summary>
        [Test]
        public void TheRayReachesPastTheFirstCellInStepMode()
        {
            const int hunting = 0x10000000;     // a ray strikes only figures that have noticed the party
            var g = Start();
            int cast = 0;
            for (int y = 0; y < g.Here.Data.Height; y++)
                for (int x = 0; x < g.Here.Data.Width; x++)
                    for (int facing = 0; facing < 360; facing += 90)
                    {
                        g.StepMovement = true;
                        PartyMotion.StepVector(g, 0x10000, facing, out int dx, out int dy);
                        bool Free(int cells) => TestWorld.CanStandAt(g, (y << 16 | 0x8000) + cells * dy, (x << 16 | 0x8000) + cells * dx, PartyMotion.MoverProbe) != 0;
                        g.Here.Monsters.Clear();
                        if (!Enumerable.Range(0, 4).All(Free) || Free(4)) continue;
                        (g.PartyY, g.PartyX, g.Facing) = (y << 16 | 0x8000, x << 16 | 0x8000, facing);
                        var m = Foe(g, facing);
                        (m.Row, m.Col) = (g.PartyY + 2 * dy, g.PartyX + 2 * dx);
                        m.Cell = (ushort)((m.Row >> 16) * g.Here.Data.Width + (m.Col >> 16));
                        m.Flags |= hunting;
                        cast++;
                        var view = g.Controls.Areas.First(a => a.Action == ScreenAction.View).Box;
                        ClickEverywhere(g, g.CastSpell(g, 0x60, Mage, new Out<int>()), (view.Y + view.H / 2, view.X + view.W / 2));
                        Assert.That((m.Hp, g.StepMovement), Is.EqualTo((0, true)), $"cell {x}, {y}, facing {facing}");
                    }
            Assert.That(cast, Is.GreaterThan(0));
        }

        /// <summary>The look for hidden walls shows the one it opens, and that it is shut again; in step mode it leaves the party facing a quarter (DF-E680).</summary>
        [Test]
        public void AFoundWallIsShownOpen()
        {
            const int hides = 0x800, open = 0x200, wall = 0x3f, find = 0x78;
            var g = Start();
            var file = LevelsFile.Open(GameData.Require("menzo", "LEVELS.DAT"));
            int found = 0;
            for (int n = 0; n < Menzoberranzan.Profile.LevelCount && found == 0; n++)
            {
                var data = file.ReadLevel(n, Menzoberranzan.Profile.Levels);
                int w = data.Width;
                for (int c = w; c < data.Cells.Length - w && found == 0; c++)
                {
                    if ((data.WordAt(c) & (hides | open)) != hides || (data.WordAt(c) & wall) == 0) continue;
                    int from = new[] { c - 1, c + 1, c - w, c + w }.FirstOrDefault(k => (data.WordAt(k) & wall) == 0, -1);
                    if (from < 0) continue;
                    TestWorld.RunClicking(g, GameWorld.Start(g, null, n, from % w, from / w, 0));
                    g.StepMovement = true;
                    for (int t = 0; t < 40 && found == 0; t++)
                    {
                        g.Facing = 0;
                        int before = g.WallsChanged, facing = 0;
                        TestWorld.RunClicking(g, g.CastSpell(g, find, Mage, new Out<int>()));
                        found = g.WallsChanged - before;
                        facing = g.Facing;
                        Assert.That(facing % 90, Is.Zero);
                    }
                }
            }
            Assert.That(found, Is.EqualTo(2), "open, and shut again");
        }

        /// <summary>The hours that pass in a rest do to the figures what they do in play: at the fourth the night's vanish under the open sky.</summary>
        [Test]
        public void TheNightEndsInARestToo()
        {
            var g = Start();
            TestWorld.RunClicking(g, LevelEntry.Enter(g, 0));
            var night = TestWorld.Figure(2, 2, 0x19);
            (night.Hp, night.Absent) = (10, false);
            g.Here.Monsters.Add(night);
            foreach (int hour in new[] { 3, 4 })
            {
                Assert.That(night.Absent, Is.False);
                g.Clock.TimeOfDay = hour << 16;
                g.Spells.RestMinute(g);
            }
            Assert.That(night.Absent, Is.True);
        }

        /// <summary>Who is petrified casts nothing (DF-E438), and a line without a copy left casts nothing either (DF-E452).</summary>
        [Test]
        public void ThePanelCastsOnlyWhatIsThere()
        {
            var g = Start();
            var c = g.Party[Mage];
            var layout = g.Spells.Panel;
            int panel = SpellPanels.Of(g, Mage), casts = 0;
            g.CastSpell = (_, __, ___, result) => { casts++; result.Value = SpellCast.Cast; return Enumerable.Empty<Request>(); };
            c.SpellLevelShown = 0;
            SpellPanels.Toggle(g, Mage);
            var line = g.SpellPanelLines[panel][0];
            int cell = SpellBooks.At(c, line.Level, line.Slot), row = layout.RowOf(panel) + layout.LinesRow + 1, col = layout.Columns[panel] + 20;
            int left = SpellBooks.Left(c.MageSpells[cell]);
            void Click() { g.SpellPanelBusyUntil[panel] = 0; TestWorld.Run(SpellPanels.Click(g, panel, row, col)); }
            c.Status |= 0x10;
            Click();
            c.Status &= ~0x10;
            Assert.That((line.Kind, casts, SpellBooks.Left(c.MageSpells[cell])), Is.EqualTo((0, 0, left)), "petrified");
            for (int i = 0; i < c.MageSpells.Length; i++) if (SpellBooks.Memorised(c.MageSpells[i]) != SpellBooks.NotKnown) SpellBooks.SetLeft(c.MageSpells, i, 0);
            Click();
            Assert.That((casts, SpellBooks.Left(c.MageSpells[cell]), g.SpellPanelLines[panel].Count(l => l.Kind == 0)), Is.EqualTo((0, 0, 0)), "none left");
        }

        /// <summary>The petrified use neither what they hold nor their bare fists; the priests' spell that heals everything frees them.</summary>
        [Test]
        public void ThePetrifiedUseNothingUntilHealed()
        {
            var g = Start();
            var c = g.Party[Mage];
            for (int armed = 0; armed < 2; armed++)
            {
                if (armed == 0) c.Items[PartyInventory.SlotHand0] = c.Items[PartyInventory.SlotHand1] = -1;
                else c.Items[PartyInventory.SlotHand0] = 0x1c;
                c.HandCooldown[0] = c.HandCooldown[1] = 0;
                Assert.That(HandRules.Usable(g, Mage, 0), Is.True, "before");
                c.Status |= 0x10;
                Assert.That(HandRules.Usable(g, Mage, 0), Is.False, "petrified");
                SpellCures.ApplyCure(g, g.Spells.Heal, Mage, Cleric);
                Assert.That(HandRules.Usable(g, Mage, 0), Is.True, "healed");
            }
        }

        /// <summary>A click in the view gives the bearing of the ray through its column: a figure clicked on lies there.</summary>
        [TestCase(40)] [TestCase(160)] [TestCase(250)]
        public void AClickInTheViewPointsAlongItsRay(int column)
        {
            var g = Start();
            g.Facing = 90;
            var view = g.Controls.Areas.First(a => a.Action == ScreenAction.View).Box;
            int bearing = SpellRules.DirectionOfClick(g, 1, view.Y + 5, view.X + column);
            PartyMotion.StepVector(g, 0xc0000, bearing, out int dx, out int dy);
            int shown = 0;
            SightCast.Cast(g);
            g.Rays.Camera.Project(g.PartyY + dy, g.PartyX + dx, ref shown, out _);
            Assert.That(shown, Is.EqualTo(column).Within(6), $"bearing {bearing}");
        }

        /// <summary>The row of the small mark over a foe, worked out from the original's formula (0x4af18): on the floor (0xd4), at a wall's height (0xc0) and at the top.</summary>
        [TestCase(0xd4, 0x200, 145)]
        [TestCase(0xc0, 0x200, 132)]
        [TestCase(0x180, 0x200, 260)]
        [TestCase(0xd4, 4, 132)]
        public void TheRowOfAFoesMark(int height, int distance, int row)
        {
            var g = Start();
            g.PartyHeight = height;
            Assert.That(g.Spells.DetectLabelRow(g, distance), Is.EqualTo(row));
        }

        /// <summary>A living foe is marked while a member's spell makes evil out; a dead one is not.</summary>
        [Test]
        public void EvilMadeOutBearsAMark()
        {
            var g = Start();
            var m = Foe(g, 0);
            int Mark() => g.DrawTables.FigureMark(g, m).Image;
            int before = Mark();
            g.Party[Mage].Effects2 |= 1 << 0x22 - Character.FirstWordEffects;
            int evil = Mark();
            g.Party[Mage].Effects2 |= 1 << 0x2b - Character.FirstWordEffects;
            int near = Mark();
            m.Dead = true;
            Assert.That((before, evil, near > evil, Mark()), Is.EqualTo((-1, 0x18, true, -1)));
        }
    }
}
