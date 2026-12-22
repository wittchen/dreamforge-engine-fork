// SPDX-License-Identifier: GPL-3.0-only
// The members' hands while playing (revenloft-re src/game/combat/combat.c, src/game/world/interact.c,
// src/game/items/use.c) on items made here; the expected values are worked out from the original's code in each test.
using System.Linq;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;
using DreamForge.Tests.World;
using NUnit.Framework;
using static DreamForge.Tests.Items.ItemWorld;

namespace DreamForge.Tests.Items
{
    public class HandUseTests
    {
        const int LongSword = 0x25, Potion = 0x3F, Helm = 0x0D, SpellItem = 0x7F, Knife = 0x2E;
        const int Quiver = 6, Arrow = 0x0A, Bow = 0x30, Sling = 0x31, Pouch = 0x0B, Stone = 0x0C;
        // Strahd's container types 6 (8 arrows) and 3 (8 stones).
        const int QuiverType = 6, PouchType = 3;

        static GameState Party()
        {
            var g = New(Types(new Def(LongSword, ItemClass.Edged, weight: 8), new Def(Potion, 0x10), new Def(Helm, ItemClass.Helm),
                              new Def(Knife, ItemClass.Thrown, weight: 2), new Def(Quiver, ItemClass.Container, sub: QuiverType),
                              new Def(Arrow, ItemClass.Arrow), new Def(Bow, 0x10), new Def(Sling, 0x10),
                              new Def(Pouch, ItemClass.Container, sub: PouchType), new Def(Stone, ItemClass.Bullet)));
            for (int k = 0; k < 8; k++) { g.Containers[QuiverType].Slots[k] = -1; g.Containers[PouchType].Slots[k] = -1; }
            g.Containers[QuiverType].Mask = g.Containers[PouchType].Mask = 0;
            g.PartyY = TestWorld.Fx(2, 0x8000);
            g.PartyX = TestWorld.Fx(6, 0x8000);
            g.Party[0].Name = "ANYA";
            return g;
        }

        static int Hand(GameState g, int member, int hand) => g.Party[member].Items[PartyInventory.SlotHand0 + hand];
        static void SetHand(GameState g, int member, int hand, int item, int identified = 0)
        {
            g.Party[member].Items[PartyInventory.SlotHand0 + hand] = item;
            PartyInventory.SetSlotIdentified(g, member, PartyInventory.SlotHand0 + hand, identified);
        }

        /// <summary>
        /// party_select_next_hand: from member 0's second hand (1) it skips member 1 (status 0x2000) and member 2's first
        /// hand (a potion: no weapon, nothing to throw) and stops at member 2's second, empty hand (5).
        /// </summary>
        [Test]
        public void TheNextHandSkipsMembersWhoCannotActAndHandsWithoutAWeapon()
        {
            var g = Party();
            g.Party[1].Status = HandUse.StatusNoAction;
            g.Party[2].Items[PartyInventory.SlotHand0] = Potion;
            g.ActiveHand = 1;
            HandUse.SelectNextHand(g);
            Assert.That(g.ActiveHand, Is.EqualTo(5));
        }

        /// <summary>When no other hand qualifies the active hand stays.</summary>
        [Test]
        public void TheActiveHandStaysWhenNoOtherQualifies()
        {
            var g = Party();
            for (int m = 0; m < GameState.PartySize; m++) g.Party[m].Status = HandUse.StatusNoAction;
            g.ActiveHand = 6;
            HandUse.SelectNextHand(g);
            Assert.That(g.ActiveHand, Is.EqualTo(6));
        }

        /// <summary>hud_click_hand: a double click swaps the cursor's item with the hand's, each with its identified bit, and the hand's ready picture goes.</summary>
        [Test]
        public void ADoubleClickSwapsTheCursorsItemWithTheHands()
        {
            var g = Party();
            SetHand(g, 0, 1, Potion, 0);
            g.Party[0].HandReady[1] = 500;
            g.SetHeldItem(LongSword, 1);
            TestWorld.Run(HandUse.ClickHand(g, 0, 1, HandUse.DoubleClick));
            Assert.That((g.HeldItem, g.HeldFlag, Hand(g, 0, 1), PartyInventory.SlotIdentified(g, 0, PartyInventory.SlotHand1), g.Party[0].HandReady[1]),
                        Is.EqualTo((Potion, 0, LongSword, 1, 0)));
        }

        /// <summary>Worn gear does not go into a hand, and a spell item does not leave it.</summary>
        [TestCase(Helm, -1)]
        [TestCase(LongSword, SpellItem)]
        public void WornGearAndSpellItemsDoNotSwap(int held, int inHand)
        {
            var g = Party();
            SetHand(g, 0, 0, inHand);
            g.SetHeldItem(held, 0);
            TestWorld.Run(HandUse.ClickHand(g, 0, 0, HandUse.DoubleClick));
            Assert.That((g.HeldItem, Hand(g, 0, 0)), Is.EqualTo((held, inHand)));
        }

        /// <summary>B520: a click on a busy hand leaves the clock as it was (the original left it stopped).</summary>
        [Test]
        public void ABusyHandLeavesTheClockRunning()
        {
            var g = Party();
            g.Clock.Running = 1;
            SetHand(g, 0, 0, Knife);
            g.Party[0].HandCooldown[0] = 100;
            TestWorld.Run(HandUse.UseHand(g, 0, 0, -1));
            Assert.That((g.Clock.Depth, g.Clock.Running, Hand(g, 0, 0)), Is.EqualTo((0, 1, Knife)));
        }

        /// <summary>item_use_hand: a thrown item flies, the hand takes the next one from the pack with its identified bit, and is busy for 0x12 ticks.</summary>
        [Test]
        public void AThrownItemFromTheHandIsReplacedFromThePack()
        {
            var g = Party();
            g.Clock.GameClock = 1000;
            SetHand(g, 0, 0, Knife, 0);
            g.Party[0].Items[3] = Knife;
            PartyInventory.SetSlotIdentified(g, 0, 3, 1);
            TestWorld.Run(HandUse.UseHand(g, 0, 0, -1));
            Assert.That(g.Here.FloorItems.Select(i => i.Type), Is.EqualTo(new[] { Knife }));
            Assert.That((Hand(g, 0, 0), PartyInventory.SlotIdentified(g, 0, PartyInventory.SlotHand0), g.Party[0].Items[3], g.Party[0].HandCooldown[0]),
                        Is.EqualTo((Knife, 1, -1, 1000 + HandUse.ChargedCooldown)));
        }

        /// <summary>
        /// Smoke over the hand button: a click on member 0's first hand (row 280, column 8) drinks the potion of healing
        /// (Strahd's 0x3F, 2d4 + 2 of the seeded generator): the member feels better, the hand is empty and busy 10 ticks.
        /// </summary>
        [Test]
        public void AClickOnTheHandDrinksTheHealingPotion()
        {
            var g = Party();
            g.Clock.GameClock = 1000;
            g.Party[0].HitPoints = 2;
            SetHand(g, 0, 0, Potion);
            g.Random.Seed(7);
            var copy = new OriginalRandom();
            copy.Seed(7);
            int expected = System.Math.Min(10, 2 + Dice.Roll(copy, 2, 4, 2, 0));
            g.Controls = DreamForge.Games.StrahdsPossession.Profile.Screen.Controls;
            TestWorld.Run(WorldClicks.Click(g, 280, 8, Mouse.ButtonLeft));
            Assert.That((g.Party[0].HitPoints, Hand(g, 0, 0), g.Party[0].HandCooldown[0], g.MessageText),
                        Is.EqualTo((expected, -1, 1000 + HandUse.PotionCooldown, "ANYA feels better.")));
        }

        /// <summary>At full hit points the potion stays.</summary>
        [Test]
        public void AHealthyMemberKeepsThePotion()
        {
            var g = Party();
            SetHand(g, 0, 0, Potion);
            TestWorld.Run(HandUse.UseHand(g, 0, 0, -1));
            Assert.That((Hand(g, 0, 0), g.MessageText), Is.EqualTo((Potion, "ANYA does not need healing.")));
        }

        /// <summary>item_shoot_bow: the first arrow of the quiver flies, identified as it was; the next stays.</summary>
        [Test]
        public void TheBowShootsTheQuiversFirstArrow()
        {
            var g = Party();
            g.Party[0].Items[PartyInventory.SlotKey] = Quiver;
            Containers.StoreSlot(g, QuiverType, 2, Arrow, 1);
            Containers.StoreSlot(g, QuiverType, 5, Arrow, 0);
            TestWorld.Run(HandUse.ShootBow(g, 0, Bow));
            var it = g.Here.FloorItems.Single();
            Assert.That((it.Type, it.Identified, g.Containers[QuiverType].Slots[2], g.Containers[QuiverType].Slots[5]), Is.EqualTo((Arrow, true, -1, Arrow)));
        }

        /// <summary>item_fire_sling: the stone comes from the pouch in the other hand (its slot emptied) or is the loose stone held there (the hand emptied).</summary>
        [TestCase(true)]
        [TestCase(false)]
        public void TheSlingUsesTheStoneInTheOtherHand(bool pouch)
        {
            var g = Party();
            SetHand(g, 0, 0, Sling);
            if (pouch)
            {
                SetHand(g, 0, 1, Pouch);
                Containers.StoreSlot(g, PouchType, 1, Stone, 0);
            }
            else SetHand(g, 0, 1, Stone);
            TestWorld.Run(HandUse.FireSling(g, 0, Sling, 1, StrahdItemUse.SlingAimsAt));
            Assert.That(g.Here.FloorItems.Single().Type, Is.EqualTo(Stone));
            Assert.That(pouch ? g.Containers[PouchType].Slots[1] : Hand(g, 0, 1), Is.EqualTo(-1));
        }

        // ---- the draw list's targets (combat_pick_target, item_fire_sling)

        /// <summary>
        /// Figures for the draw list: each at (column, size) in view, the rest of the level (the test world's four far
        /// figures) out of it; the list built into <see cref="GameState.DrawList"/> as the main loop builds it each frame.
        /// </summary>
        internal static void InView(GameState g, params (PlacedObject figure, int column, int size)[] seen)
        {
            g.DrawList.Build(new DrawScene
            {
                MonsterTypes = g.MonsterTypes, Monsters = g.Here.Monsters, InView = _ => true,
                Project = (int row, int col, ref int column, out int size) =>
                {
                    size = 0;
                    foreach (var s in seen)
                        if (s.figure.Row == row && s.figure.Col == col) { column = s.column; size = s.size; }
                },
            });
        }

        /// <summary>A glowing figure of type 1 (hostile, every blow hits) hunting the party, 50 hit points, at cell (row, 3).</summary>
        internal static PlacedObject Target(GameState g, int row, int type = 1)
        {
            var m = new PlacedObject { Row = TestWorld.Fx(row, 0x8000), Col = TestWorld.Fx(3, 0x8000), Type = type, Hp = 50, Flags = PlacedObject.GlowBit, Ai = 1 };
            g.Here.Monsters.Add(m);
            return m;
        }

        static GameState Fighters()
        {
            var g = Party();
            g.Combat = StrahdCombat.Tables;
            for (int m = 0; m < GameState.PartySize; m++) g.Party[m].Thac0 = 15;
            return g;
        }

        /// <summary>
        /// item_use_hand -> party_attack -> combat_pick_target: member 0's empty hand strikes the figure the draw list gives
        /// its left column (column 0x40, scale 0x40 of at least 0x3b) - bare hands 1d2 + 1 for strength 16 - and is busy
        /// 0x12 ticks; the far figures of the level are not touched.
        /// </summary>
        [Test]
        public void AnEmptyHandStrikesTheDrawListsTarget()
        {
            var g = Fighters();
            g.Clock.GameClock = 1000;
            var m = Target(g, 4);
            InView(g, (m, 0x40, 0x200));
            TestWorld.Run(HandUse.UseHand(g, 0, 0, -1));
            Assert.That(m.Hp, Is.InRange(47, 48), "1d2 + 1");
            Assert.That(g.Here.Monsters.Take(4).Select(f => f.Hp), Is.All.EqualTo(0), "the figures out of view");
            Assert.That(g.Party[0].HandCooldown[0], Is.EqualTo(1000 + 0x12));
        }

        /// <summary>
        /// The game's spell items in a hand attack the same way (item_use_hand, use.c:1016-1019 and :834-838): 0x81 (1d8)
        /// is used up by the blow, 0x85 (1d4 + 4 x 2) stays in the hand.
        /// </summary>
        [TestCase(0x81, -1)]
        [TestCase(0x85, 0x85)]
        public void ASpellItemInTheHandStrikesTheDrawListsTarget(int item, int left)
        {
            var g = Fighters();
            var m = Target(g, 4);
            InView(g, (m, 0x40, 0x200));
            SetHand(g, 0, 0, item);
            TestWorld.Run(HandUse.UseHand(g, 0, 0, -1));
            Assert.That((m.Hp < 50, Hand(g, 0, 0)), Is.EqualTo((true, left)));
        }

        /// <summary>
        /// item_fire_sling: the aiming sling (0x5b) shoots at the nearest figure of the draw list below type 0x22 - here the
        /// one at column 0xb0 behind a nearer figure of type 0x30 - so the stone flies 16 degrees right of the facing
        /// ((0xb0 - 0x80) / 3); with no such figure in view nothing flies and the stone stays.
        /// </summary>
        [Test]
        public void TheAimingSlingShootsAtTheNearestFigureOfTheDrawList()
        {
            var g = Party();
            g.Facing = 90;
            SetHand(g, 0, 0, 0x5b);
            SetHand(g, 0, 1, Stone);
            var talker = Target(g, 4, 0x30);
            var figure = Target(g, 6);
            InView(g, (talker, 0x60, 0x300));
            TestWorld.Run(HandUse.FireSling(g, 0, 0x5b, 1, StrahdItemUse.SlingAimsAt));
            Assert.That((Hand(g, 0, 1), g.Here.FloorItems.Count), Is.EqualTo((Stone, 0)), "type 0x30 is no target: the stone stays");
            InView(g, (talker, 0x60, 0x300), (figure, 0xb0, 0x200));
            TestWorld.Run(HandUse.FireSling(g, 0, 0x5b, 1, StrahdItemUse.SlingAimsAt));
            var stone = g.Here.FloorItems.Single();
            Assert.That((stone.Type, stone.Direction, Hand(g, 0, 1)), Is.EqualTo((Stone, 90 - 16, -1)));
        }

        /// <summary>hud_click_member: a double click puts a held arrow into the quiver's first free slot, a long sword into the first free pack slot; a full pack refuses it.</summary>
        [Test]
        public void ADoubleClickOnThePortraitPutsTheItemAway()
        {
            var g = Party();
            g.Party[0].Items[PartyInventory.SlotKey] = Quiver;
            Containers.StoreSlot(g, QuiverType, 0, Arrow, 0);
            g.SetHeldItem(Arrow, 1);
            TestWorld.Run(HandUse.ClickMember(g, 0, 300, 10, HandUse.DoubleClick));
            Assert.That((g.HeldItem, g.Containers[QuiverType].Slots[1], Containers.SlotIdentified(g, QuiverType, 1)), Is.EqualTo((-1, Arrow, 1)));
            g.Party[0].Items[0] = Potion;
            g.SetHeldItem(LongSword, 0);
            TestWorld.Run(HandUse.ClickMember(g, 0, 300, 10, HandUse.DoubleClick));
            Assert.That((g.HeldItem, g.Party[0].Items[1]), Is.EqualTo((-1, LongSword)));
            for (int k = 0; k < PartyInventory.PackSlots; k++) g.Party[0].Items[k] = Potion;
            g.SetHeldItem(LongSword, 0);
            TestWorld.Run(HandUse.ClickMember(g, 0, 300, 10, HandUse.DoubleClick));
            Assert.That((g.HeldItem, g.MessageText), Is.EqualTo((LongSword, "NOT ENOUGH SPACE IN INVENTORY.")));
        }

        /// <summary>DF-E5 fixed: the pack slot takes the cursor's identified flag, not the bit its former item left.</summary>
        [TestCase(0, 1)]
        [TestCase(1, 0)]
        public void APutAwayItemKeepsItsIdentifiedFlag(int oldBit, int held)
        {
            var g = Party();
            g.Party[0].Identified = oldBit;   // the bit the slot's former item left
            g.SetHeldItem(LongSword, held);
            TestWorld.Run(HandUse.ClickMember(g, 0, 300, 10, HandUse.DoubleClick));
            Assert.That((g.Party[0].Items[0], PartyInventory.SlotIdentified(g, 0, 0)), Is.EqualTo((LongSword, held)));
        }

        /// <summary>DF-E6 fixed: a double click on a gone member's portrait leaves the item on the cursor.</summary>
        [Test]
        public void AGoneMemberTakesNothing()
        {
            var g = Party();
            g.Party[3].Status = ItemRules.StatusGone;
            for (int k = 0; k < g.Party[3].Items.Length; k++) g.Party[3].Items[k] = -1;
            g.SetHeldItem(LongSword, 1);
            TestWorld.Run(HandUse.ClickMember(g, 3, 300, 10, HandUse.DoubleClick));
            Assert.That((g.HeldItem, g.Party[3].Items[0]), Is.EqualTo((LongSword, -1)));
        }

        /// <summary>party_expire_hand_timers: busy and ready times at or before now end, later ones stay.</summary>
        [Test]
        public void PassedHandTimesEnd()
        {
            var g = Party();
            g.Clock.GameClock = 1000;
            var c = g.Party[0];
            c.HandCooldown[0] = 1000; c.HandCooldown[1] = 1001;
            c.HandReady[0] = 999; c.HandReady[2] = 1001;
            HandUse.ExpireTimers(g);
            Assert.That((c.HandCooldown[0], c.HandCooldown[1], c.HandReady[0], c.HandReady[2]), Is.EqualTo((0, 1001, 0, 1001)));
        }

        /// <summary>hud_draw_hand_button's state: 2 ready, 0 busy, 5 for an enchanted item while detect magic lasts.</summary>
        [Test]
        public void TheHandButtonsState()
        {
            var g = New(Types(new Def(LongSword, ItemClass.Edged, weight: 8, ench: 2)));
            SetHand(g, 0, 0, LongSword);
            int ready = PlayScreen.HandState(g, 0, 0);
            g.DetectMagic = 1;
            int magic = PlayScreen.HandState(g, 0, 0);
            g.DetectMagic = 0;
            g.Party[0].HandCooldown[0] = 5;
            int busy = PlayScreen.HandState(g, 0, 0);
            Assert.That((ready, magic, busy), Is.EqualTo((2, 5, 0)));
        }
    }
}
