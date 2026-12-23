// SPDX-License-Identifier: GPL-3.0-only
// Stone Prophet's items used from a hand and at the doll's head, with the game's files: what is used up and what stays,
// where the stones lead, what the items with a place change, and every document and picture opened and closed.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;
using NUnit.Framework;

namespace DreamForge.Tests
{
    public class StoneProphetItemUseTests
    {
        const int Hand0 = PartyInventory.SlotHand0, Hand1 = Hand0 + 1, Cursor = -1;
        const int Extra = 0x2e, Healing = 0x31, Herb = 0xa7, Jump = 0x2d, Fly = 0x3b, Ointment = 0x34, Bow = 0x22, Sling = 0x23, Arrow = 0x2b, Bullet = 0x2c, Quiver = 0x175;
        const int Finder = 0x3d, Blinded = 0x10, JumpCell = 0x73;

        /// <summary>The party of the item tests, with the timers and books a save of the game gives its members.</summary>
        static GameState Party()
        {
            var g = StoneProphetItemTests.Party();
            foreach (var c in g.Party)
            {
                c.EffectTimer = new int[StoneProphet.Profile.Saves.EffectCount];
                c.SpellsPerLevel = StoneProphet.Profile.Saves.SpellsPerLevel;
                c.MageSpells = Enumerable.Repeat((byte)0xff, Character.SpellLevels * c.SpellsPerLevel).ToArray();
            }
            g.Clock.GameClock = 5000;
            return g;
        }

        /// <summary>Runs a sequence on the state's clock, the left button (on the automap the right, which leaves it) pressed and released by turns; `each` sees the state at every wait.</summary>
        static void Play(GameState g, IEnumerable<Request> sequence, Action each = null, bool click = true)
        {
            var runner = new SequenceRunner(sequence, g);
            int waits = 0;
            for (var r = runner.Advance(0, null); r.Kind != RequestKind.Done; r = runner.Advance(1, g.UiScreen == WorldClicks.ScreenAutomap ? new[] { InputEvent.Pointer(waits % 8 >= 4 ? Mouse.ButtonRight : 0, 100, 100) } : null))
            {
                Assert.That(++waits, Is.LessThan(3000), "the sequence never ends");
                each?.Invoke();
                g.Input.Buttons = click && waits % 8 >= 4 && g.UiScreen != WorldClicks.ScreenAutomap ? Mouse.ButtonLeft : 0;
            }
            g.Input.Buttons = 0;
        }

        static void Use(GameState g, int hand, int item, Action each = null)
        {
            if (hand == Cursor)
            {
                g.SetHeldItem(item, 1);
                Play(g, g.Story.UseItem(0, Cursor, -1, new Out<int>()), each);
                return;
            }
            g.Party[0].Items[Hand0 + hand] = item;
            g.Party[0].HandCooldown[hand] = 0;
            Play(g, HandUse.UseHand(g, 0, hand, -1), each);
        }

        static int Left(GameState g, int hand) => HandUse.ItemIn(g, 0, hand);
        static int Busy(GameState g) => g.Party[0].HandCooldown[0] == 0 ? 0 : g.Party[0].HandCooldown[0] - g.Clock.GameClock;

        // ------------------------------------------------------------------ drinks

        /// <summary>DF-E350: what could do nothing stays, with a line.</summary>
        [Test]
        public void ADrinkThatWouldDoNothingStays([Values(Extra, Healing, Herb, Jump, Fly, Ointment)] int item, [Values(0, Cursor)] int hand)
        {
            var g = Party();
            g.Party[0].MageSpells[JumpCell] = 0x01;
            g.Here.Data.Header.TwoRowsFlag = 1;
            g.MessageText = "";
            Use(g, hand, item);
            Assert.That((Left(g, hand), Busy(g), g.Party[0].Effects, g.Party[0].Effects2), Is.EqualTo((item, 0, 0, 0)));
            Assert.That(g.MessageText, Is.Not.Empty);
        }

        /// <summary>One is gone, not the same thing in the other hand; only healing from a hand keeps the hand busy.</summary>
        [TestCase(Extra, 10)]
        [TestCase(Healing, 10)]
        [TestCase(Herb, 10)]
        [TestCase(Ointment, 0)]
        [TestCase(ProphetItems.Water, 0)]
        [TestCase(Fly, 0)]
        [TestCase(Jump, 0)]
        [TestCase(0x2f, 0)]
        [TestCase(0x30, 0)]
        [TestCase(0x32, 0)]
        [TestCase(0xa6, 0)]
        [TestCase(0xa8, 0)]
        public void ADrinkIsGoneOnce(int item, int busy)
        {
            foreach (int hand in new[] { 0, Cursor })
            {
                var g = Party();
                g.Party[0].HitPoints = 5;
                g.Party[0].Water = 1;
                g.Party[0].Items[Hand1] = g.Party[0].Items[0] = item;
                g.Here.Data.Header.TwoRowsFlag = 0;
                Use(g, hand, item);
                Assert.That((Left(g, hand), g.Party[0].Items[Hand1], g.Party[0].Items[0], Busy(g)), Is.EqualTo((-1, item, item, hand == 0 ? busy : 0)));
                bool heals = busy != 0 || item == Ointment;
                Assert.That(g.Party[0].HitPoints > 5, Is.EqualTo(heals));
            }
        }

        [TestCase(Fly, 0x1f, 5, 8)]
        [TestCase(0x2f, 19, 5, 8)]
        [TestCase(0x30, 23, 5, 8)]
        [TestCase(0x32, 24, 5, 8)]
        [TestCase(0xa6, 0x21, 2, 10)]
        [TestCase(0xa8, 5, 2, 20)]
        [TestCase(Jump, 0x1a, 5, 8)]
        public void ADrinkWorksForItsTime(int item, int effect, int least, int most)
        {
            var g = Party();
            g.Here.Data.Header.TwoRowsFlag = 0;
            g.Party[2].Status = CombatRules.StatusDead;
            Use(g, 0, item);
            var c = g.Party[0];
            Assert.That(c.HasEffect(effect));
            Assert.That((c.EffectTimer[effect] - g.Clock.GameClock) / (double)CombatRules.TicksPerTenHours, Is.InRange(least, most));
            Assert.That(g.Party.Select(p => p.HasEffect(effect)), Is.EqualTo(new[] { true, item == 0xa8, false, item == 0xa8 }));
        }

        /// <summary>The jump is in the book as long as the potion works; the invisible are seen again.</summary>
        [Test]
        public void WhatADrinkGaveEndsWithIt()
        {
            var g = Party();
            Use(g, 0, Jump);
            Use(g, 0, 0xa8);
            var c = g.Party[0];
            Assert.That((c.MageSpells[JumpCell], c.Caster & 0x10, c.Status & 4), Is.EqualTo(((byte)0x11, 0x10, 4)));
            MemberEffects.EffectExpire(g, 0, 0x1a);
            MemberEffects.EffectExpire(g, 0, 5);
            Assert.That((c.MageSpells[JumpCell], c.Caster & 0x10, c.Status & 4), Is.EqualTo(((byte)0xff, 0, 0)));
        }

        /// <summary>DF-E352: the ointment ends blindness, but not where the companion mark and face 0x2e meet.</summary>
        [Test]
        public void TheOintmentEndsBlindness()
        {
            var g = Party();
            var c = g.Party[0];
            c.Status = Blinded;
            Use(g, 0, Ointment);
            Assert.That((c.Status, Left(g, 0)), Is.EqualTo((0, -1)));
            (c.Status, c.Portrait) = (Blinded | 0x80, 0x2e);
            Use(g, 0, Ointment);
            Assert.That((c.Status, Left(g, 0)), Is.EqualTo((Blinded | 0x80, Ointment)));
        }

        /// <summary>A skin lasts two days for the living; the wrapped one can empty it from a hand, the dead one cannot use it.</summary>
        [TestCase(0, ProphetItems.HoursOfWater, true)]
        [TestCase(ProphetItems.WrappedRace, ProphetItems.HoursOfWater, true)]
        [TestCase(ProphetItems.DeadRace, 3, false)]
        public void WaterIsDrunkBySkins(int race, int hours, bool drunk)
        {
            var g = Party();
            var c = g.Party[0];
            (c.Race, c.Water) = (race, 3);
            c.Items[Hand0] = ProphetItems.Water;
            c.Items[1] = ProphetItems.Water;
            Play(g, HandUse.ClickHand(g, 0, 0, Mouse.ButtonLeft));
            Assert.That((c.Water, c.Items[Hand0], c.Items[1]), Is.EqualTo((hours, drunk ? -1 : ProphetItems.Water, ProphetItems.Water)));
        }

        /// <summary>Whoever drinks from a skin of the party's says so, and whoever has none left to drink from.</summary>
        [Test]
        public void ThirstIsTold()
        {
            var g = Party();
            var hooks = (ProphetHooks)g.Story;
            foreach (var c in g.Party.Skip(1)) c.Status = ItemRules.StatusGone;
            int Hour(int hour)
            {
                (g.PendingStoryEvent, g.Party[0].Water) = (0, 0);
                g.Clock.TimeOfDay = hour + 1 << 16;
                Play(g, hooks.HourPassed(hour));
                return g.PendingStoryEvent;
            }
            g.Party[0].Items[0] = g.Party[0].Items[1] = ProphetItems.Water;
            Assert.That(new[] { Hour(5), Hour(5), Hour(5), Hour(12) }, Is.EqualTo(new[] { 5, 5, 6, 6 }));
        }

        /// <summary>From a hand the pictures run over the drinker's portrait and are gone after them, from the cursor there are none.</summary>
        [Test]
        public void DrinkingShowsItsPicturesOverThePortrait()
        {
            var g = Party();
            var seen = new HashSet<(int, int, int)>();
            void Look() { if (g.Screen.Fx.Members != 0) seen.Add((g.Screen.Fx.Members, g.Screen.Fx.Picture, g.Screen.Fx.Row)); }
            Use(g, Cursor, 0x2f, Look);
            Assert.That(seen, Is.Empty);
            Use(g, 0, 0x2f, Look);
            Assert.That(seen, Is.EqualTo(new[] { (1, 44, 0x114 + 36) }));
            Assert.That(g.Screen.Fx.Members, Is.Zero);
        }

        // ------------------------------------------------------------------ bow, slings, charges

        [Test]
        public void TheBowTakesOneArrowItCanShoot()
        {
            var g = Party();
            var c = g.Party[0];
            Use(g, 0, Bow);
            Assert.That((g.Here.FloorItems.Count(f => f.Type == Arrow), Busy(g)), Is.EqualTo((0, 63)), "without a quiver the hand is busy all the same");
            c.Items[PartyInventory.SlotKey] = Quiver;
            var slots = g.Containers[g.ItemTypes[Quiver].Sub].Slots;
            for (int i = 0; i < slots.Length; i++) slots[i] = i == 0 ? 0x0a : i < 3 ? Arrow : -1;
            int before = g.Here.FloorItems.Count;
            Use(g, 0, Bow);
            Assert.That((slots[0], slots[1], slots[2], g.Here.FloorItems.Count - before, Left(g, 0), Busy(g)), Is.EqualTo((0x0a, -1, Arrow, 1, Bow, 63)));
        }

        [Test]
        public void TheSlingTakesTheStoneOfTheOtherHand()
        {
            var g = Party();
            g.Party[0].Items[Hand1] = Bullet;
            int before = g.Here.FloorItems.Count;
            Use(g, 0, Sling);
            Assert.That((g.Party[0].Items[Hand1], g.Here.FloorItems.Count - before, Busy(g)), Is.EqualTo((-1, 1, 54)));
        }

        [Test]
        public void EachChargeCountsAndTheLastOneTakesTheItem()
        {
            var g = Party();
            int slot = g.ItemTypes[Finder].Sub;
            g.ItemCharges[slot] = 2;
            bool map = false;
            Use(g, 0, Finder, () => map |= g.UiScreen == WorldClicks.ScreenAutomap);
            Assert.That(map, Is.True, "the map opens to show them");
            Assert.That((g.ItemCharges[slot], Left(g, 0), Busy(g), g.DetectEnemies), Is.EqualTo((1, Finder, 0x24, 1)));
            Use(g, 0, Finder);
            Assert.That((g.ItemCharges[slot], Left(g, 0), Busy(g), g.DetectEnemies), Is.EqualTo((0, -1, 0x24, 1)));
        }

        /// <summary>What comes with a later stage costs nothing until then.</summary>
        [Test]
        public void WhatIsNotThereYetCostsNothing()
        {
            var g = Party();
            var charges = g.ItemCharges.ToArray();
            foreach (int item in ProphetItemUse.Later.Concat(new[] { 0xdc, 0x112, 0x113, 0x13a }))
            {
                g.Party[0].Items[Hand0] = item;
                var handled = new Out<int>();
                Play(g, g.Story.UseItem(0, 0, -1, handled));
                Assert.That((Left(g, 0), handled.Value, Busy(g)), Is.EqualTo((item, 1, 0)), item.ToString("x"));
            }
            Assert.That(g.ItemCharges, Is.EqualTo(charges));
        }

        // ------------------------------------------------------------------ stones and places

        /// <summary>Every stone leads to its cell, stays and leaves the hand free; no line and no sound of a crossing.</summary>
        [Test]
        public void AStoneBringsThePartyToItsGoal([Range(0xa9, 0xb2)] int stone)
        {
            var g = Party();
            Play(g, LevelEntry.Enter(g, 0));
            var goal = ProphetItemUse.Stones[stone];
            g.MessageText = "";
            var sounds = new List<int>();
            Use(g, 0, stone, () => sounds.AddRange(g.Sound.Slots.Where(s => s.Sample != SoundState.None).Select(s => s.Sample - g.WorldSoundBase)));
            sounds.AddRange(g.Sound.Slots.Where(s => s.Sample != SoundState.None).Select(s => s.Sample - g.WorldSoundBase));
            Assert.That((g.Level, g.PartyX >> 16, g.PartyY >> 16, g.Facing), Is.EqualTo((goal.Level, goal.Col, goal.Row, goal.Facing)));
            Assert.That((Left(g, 0), Busy(g), g.MessageText), Is.EqualTo((stone, 0, "")));
            Assert.That(sounds, Has.No.Member(0x3e).And.No.Member(0x4f));
            Assert.That(TestStand(g), "the party can stand there");
        }

        static bool TestStand(GameState g) => World.TestWorld.CanStandAt(g, g.PartyY, g.PartyX, PartyMotion.MoverParty) != 0;

        [Test]
        public void AStoneOnTheCursorOrInABusyHandDoesNothing()
        {
            var g = Party();
            Use(g, Cursor, 0xa9);
            g.SetHeldItem(-1, 0);
            g.Party[0].Items[Hand0] = 0xa9;
            g.Party[0].HandCooldown[0] = g.Clock.GameClock + 5;
            Play(g, HandUse.UseHand(g, 0, 0, -1));
            Assert.That(g.Level, Is.EqualTo(1));
        }

        /// <summary>The view as if all rays but the first met nothing.</summary>
        static void See(GameState g, int col, int row, int height)
        {
            g.Rays.Level = g.Level;
            g.Rays.Columns = new ViewColumn[256];
            g.Rays.Columns[0].Cell = row * g.Here.Data.Width + col;
            g.Rays.Columns[0].Height = height;
        }

        [Test]
        public void TheSealedDoorOpensOnlyFromNear()
        {
            var g = Party();
            Play(g, LevelEntry.Enter(g, 0x14));
            var door = g.Here.Objects.Find(8, 0xf);
            Assert.That((door.Kind, door.Enabled), Is.EqualTo((CellObjects.KindDoor, false)));
            See(g, 8, 0xf, 0xbf);
            Use(g, 0, 0xd5);
            Assert.That((Left(g, 0), door.Enabled, Busy(g)), Is.EqualTo((0xd5, false, 0x12)));
            See(g, 8, 0xf, 0xc0);
            Use(g, 0, 0xd5);
            Assert.That((Left(g, 0), door.Enabled, door.Arg7 != 0, Busy(g), g.Here.Data.At(8, 0xf).Byte0 & 0x3f), Is.EqualTo((-1, true, true, 0x12, 0x33)));
        }

        /// <summary>The same door opens to a click with the item on the pointer, and to no other item.</summary>
        [Test]
        public void TheSealedDoorTakesTheItemFromThePointer()
        {
            var g = Party();
            Play(g, LevelEntry.Enter(g, 0x14));
            var door = g.Here.Objects.Find(8, 0xf);
            g.SetHeldItem(0xd4, 1);
            Assert.That((WorldClicks.ToggleDoor(g, 8, 0xf, door), g.HeldItem), Is.EqualTo((false, 0xd4)));
            g.SetHeldItem(0xd5, 1);
            Assert.That((WorldClicks.ToggleDoor(g, 8, 0xf, door), g.HeldItem, door.Enabled), Is.EqualTo((true, -1, true)));
        }

        /// <summary>DF-E366: a wall seen only at the view's left edge changes, and without one the item stays.</summary>
        [Test]
        public void AWallTakesTheItemOnlyWhenItChanges()
        {
            var g = Party();
            int changed = 0;
            for (int level = 0; level < 55; level++)
            {
                if (g.LevelSource(level)?.Records.Any(r => r.Kind == CellObjects.KindSwitch && (r.Overlay & 0xff) is 0x7c or 0x7d) != true) continue;
                Play(g, LevelEntry.Enter(g, level));
                foreach (var wall in g.Here.Data.Records.Where(r => r.Kind == CellObjects.KindSwitch && (r.Overlay & 0xff) is 0x7c or 0x7d).ToArray())
                {
                    if (g.Here.Objects.Find(wall.X, wall.Y) != wall) continue;
                    int from = wall.Overlay & 0xff;
                    See(g, wall.X, wall.Y, 40);
                    Use(g, 0, 0xd4);
                    Assert.That((wall.Overlay & 0xff, Left(g, 0), Busy(g)), Is.EqualTo((from - 2, -1, 0x12)));
                    Use(g, 0, 0xd4);
                    Assert.That((wall.Overlay & 0xff, Left(g, 0)), Is.EqualTo((from - 2, 0xd4)), "nothing left to change");
                    changed++;
                }
            }
            Assert.That(changed, Is.GreaterThanOrEqualTo(8), "the story counts eight");
        }

        /// <summary>The box's song ends by itself, then the level's music plays again; music group 0x3d takes no box.</summary>
        [Test]
        public void TheLevelsMusicComesBackAfterTheBox()
        {
            var g = Party();
            var hooks = (ProphetHooks)g.Story;
            MusicPlayer.Play(g, hooks.LevelGroup, MusicPlayer.LevelSong);
            g.Here.Monsters.Clear();
            Use(g, 0, 0xc6);
            Use(g, 0, 0xc6);
            Assert.That((g.Music.Group, Left(g, 0), Busy(g)), Is.EqualTo((0x31, 0xc6, 0x12)));
            hooks.UpdateAmbient();
            Assert.That(g.Music.Group, Is.EqualTo(0x31));
            g.Clock.Ticks += (uint)g.Music.SongLength;
            hooks.UpdateAmbient();
            Assert.That((g.Music.Group, g.Music.Song), Is.EqualTo((hooks.LevelGroup, MusicPlayer.LevelSong)));
            MusicPlayer.Play(g, 0x3d, MusicPlayer.LevelSong);
            Use(g, 0, 0xc6);
            Assert.That((g.Music.Group, Busy(g)), Is.EqualTo((0x3d, 0)));
        }

        // ------------------------------------------------------------------ documents and pictures

        [Test]
        public void TheTextsCountFromTheEntryOfInit()
        {
            var init = File.ReadAllBytes(GameData.Require(StoneProphet.Profile.Key, "INIT"));
            Assert.That(ProphetItemUse.TextBase, Is.EqualTo(Decals.TextureBase(init, 40) - 1));
        }

        /// <summary>Every document and picture shows a whole page in colours of its own and leaves the play screen, the hand and the item as they were.</summary>
        [Test]
        public void EveryDocumentAndPictureOpensAndCloses()
        {
            var g = Party();
            foreach (int item in ProphetItemUse.Documents.Keys.Concat(ProphetItemUse.PictureItems.Keys))
            {
                string name = item.ToString("x");
                bool isText = ProphetItemUse.Documents.TryGetValue(item, out var d);
                int picture = isText ? d.Picture : ProphetItemUse.PictureItems[item], calls = 0, palette = -1, empty = -1;
                Use(g, 0, item, () =>
                {
                    if (!g.Screen.FullOpen || calls != 0) return;
                    (calls, palette, empty) = (g.Screen.Full.Ops.Count, g.ScreenPalette, g.Screen.Full.Px.Count(p => p < 0));
                });
                Assert.That((palette, empty), Is.EqualTo((picture + 0x41, 0)), name);
                Assert.That(g.Art.PaletteSix(palette), Is.Not.Null, name);
                if (isText)
                {
                    Assert.That(g.Art.Text(ProphetItemUse.TextBase + d.Text).Length, Is.GreaterThan(10), name);
                    Assert.That(g.Art.Font(d.Font), Is.Not.Null, name);
                    Assert.That(calls, Is.GreaterThan(1), name + ": the writing");
                    if (d.Flag != -1) Assert.That(g.TestQuestFlag(d.Flag), Is.Not.Zero, name);
                }
                Assert.That((g.Screen.FullOpen, g.Screen.PageOpen, g.ScreenPalette, Left(g, 0), Busy(g)), Is.EqualTo((false, false, SpellBookScreen.NoPalette, item, 0)), name);
            }
        }

        /// <summary>Any part shows its whole sheet; the more parts the party has, in a bag too, the less of it is black.</summary>
        [Test]
        public void ASheetShowsThePartsThePartyHas([Values(0x1e2, 0x1e6)] int first)
        {
            var g = Party();
            int black = int.MaxValue, screen = -1;
            for (int n = 0; n < 4; n++)
            {
                if (n > 0) g.Party[n].Items[0] = first + n;
                int now = -1, open = -1;
                Use(g, 0, first, () =>
                {
                    if (!g.Screen.PageOpen) return;
                    Assert.That(g.Screen.Page.Px.Count(p => p < 0), Is.LessThan(320 * 400 / 10));
                    (now, open) = (g.Screen.Page.Px.Count(p => p == 0), g.UiScreen);
                });
                Assert.That(now, Is.InRange(0, black - 1000), "part " + n);
                (black, screen) = (now, open);
                Assert.That((g.Screen.PageOpen, Left(g, 0)), Is.EqualTo((false, first)));
            }
            Assert.That(screen, Is.EqualTo(7));
            foreach (int n in ProphetItemUse.SheetTexts.SelectMany(t => t)) Assert.That(g.Art.Text(ProphetItemUse.TextBase + n), Is.Not.Empty);
        }
    }
}
