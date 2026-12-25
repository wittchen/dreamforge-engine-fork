// SPDX-License-Identifier: GPL-3.0-only
// Stone Prophet: what its own item numbers do when they are used. The general part (busy hands, thrown items, weapons) is
// HandUse.UseHand's. What is drunk works from the doll's head as well (hand -1, the item on the cursor), all else only
// from a hand. The addresses are the original program's (prophet-code2).
using System;
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public static class ProphetItemUse
    {
        /// <summary>
        /// Member <paramref name="member"/> uses the item in hand <paramref name="hand"/> (-1: the one on the cursor);
        /// <paramref name="target"/> and <paramref name="handled"/> as in <see cref="IStoryHooks.UseItem"/>. What was
        /// clicked meanwhile is dropped, but not after a scroll or a wand that strikes too.
        /// </summary>
        [PortedFrom("prophet-code2", "0x00046e7c")]
        public static IEnumerable<Request> Use(GameState g, ProphetHooks hooks, int member, int hand, int target, Out<int> handled)
        {
            int id = HandUse.ItemIn(g, member, hand);
            yield return Request.Call(UseIt(g, hooks, member, hand, target, handled));
            if (!KeepsClicks(g, id)) WorldClicks.Flush(g);
        }

        const int WardingScroll = 0xa3;

        static bool KeepsClicks(GameState g, int id)
        {
            var t = g.Items;
            return id >= t.MageScrollFirst && id <= t.PriestScrollLast || id == ProphetFilmsEnd.Item94 || id == WardingScroll || Array.IndexOf(t.StrikingWands, id) >= 0;
        }

        static IEnumerable<Request> UseIt(GameState g, ProphetHooks hooks, int member, int hand, int target, Out<int> handled)
        {
            handled.Value = 1;
            int id = HandUse.ItemIn(g, member, hand);
            var t = g.Items;
            if (Array.IndexOf(t.DrunkAtHead, id) >= 0)
            {
                yield return Request.Call(Drink(g, hooks, member, hand, id));
                yield break;
            }
            if (hand == -1) yield break;
            if (id >= t.MageScrollFirst && id <= t.PriestScrollLast) yield return Request.Call(ReadScroll(g, member, hand, id));
            else if (Array.IndexOf(t.Bows, id) >= 0 || Array.IndexOf(t.Slings, id) >= 0) yield return Request.Call(Shoot(g, member, hand, id));
            else if (Array.IndexOf(t.StrikingWands, id) >= 0) yield return Request.Call(ShootWand(g, member, hand, id, ProphetMissiles.Bolt));
            else if (ShootingWands.TryGetValue(id, out int missile)) yield return Request.Call(ShootWand(g, member, hand, id, missile));
            else if (Array.IndexOf(HoldingStaffs, id) >= 0) yield return Request.Call(HoldFigure(g, member, hand, id));
            else if (Array.IndexOf(FireStaffs, id) >= 0) yield return Request.Call(LayFire(g, member, hand, id));
            else if (id == ProphetCombat.ReturningSpell) yield return Request.Call(ThrowSpell(g, member, hand, target));
            else if (ItemRules.IsHandSpell(g, id)) yield return Request.Call(StrikeWithSpell(g, member, hand, id, target));
            else if (Array.IndexOf(DetectsEnemies, id) >= 0) yield return Request.Call(FindEnemies(g, member, hand, id));
            else if (Stones.TryGetValue(id, out var goal)) yield return Request.Call(TravelByStone(g, hooks, goal));
            else
                switch (id)
                {
                    case 0xc6: PlayMusic(g, hooks, member, hand); break;
                    case 0xd4:
                        ChangeWall(g, hooks, member, hand);
                        if (hooks.ChangedWalls == AllWalls) yield return Request.Call(ProphetFilmsRun.Play(g, ProphetFilms.Ninth));
                        break;
                    case 0xa2: yield return Request.Call(CompleteFixture(g, member, hand)); break;
                    case 0xc7:
                        if (IsNear(g, SpriteKind.Monster, 0x44)) yield return Request.Call(ProphetFilmsRun.Play(g, ProphetFilms.Fourth));
                        HandUse.SetHandCooldown(g, member, hand, PlaceCooldown);
                        break;
                    case ProphetClicks.Key:
                        HandUse.SetHandCooldown(g, member, hand, PlaceCooldown);
                        if (!IsNear(g, SpriteKind.Fixture, ProphetClicks.Keyhole)) break;
                        HandUse.UseUp(g, member, hand);
                        yield return Request.Call(ProphetClicks.Unlock(g));
                        break;
                    case ProphetFilmsEnd.Item94:
                        yield return Request.Call(SpellFx.PlayFx(g, member, HandPictures, false));
                        yield return Request.Call(ProphetFilmsEnd.Ending0D(g));
                        break;
                    case SealItem: OpenSealedDoor(g, member, hand); break;
                    case 0x92: yield return Request.Call(UseAtPlace(g, hooks, member, hand)); break;
                    case 0xa0: yield return Request.Call(hooks.Speak(0x18)); break;
                    case WardingScroll: yield return Request.Call(ReadWarding(g, hooks, member)); break;
                    default: yield return Request.Call(Read(g, id, handled)); break;
                }
        }

        // ------------------------------------------------------------------ what is drunk

        const int TenHours = CombatRules.TicksPerTenHours;
        const int DrinkingSound = 0x3a;

        /// <summary>The spell the jump potion teaches while it works: its cell in the mage's book, its bit among the kinds of casters, the effect.</summary>
        const int JumpCell = 0x73, JumpCaster = 0x10, JumpEffect = 0x1a;
        /// <summary>The effects of the vapour that hides the whole party and of the draught against foul air.</summary>
        const int InvisibleEffect = 5, CleanAirEffect = 0x21, StatusInvisible = 4;

        /// <summary>
        /// Member <paramref name="member"/> drinks <paramref name="id"/>, or rubs it in: the effect, the pictures over its
        /// portrait when it comes from a hand, the item gone. One that would do nothing stays, with a line that says so.
        /// </summary>
        [PortedFrom("prophet-code2", "0x00046e7c, 0x00046a08")]
        [OriginalBug("DF-E350", "a potion that could do nothing was used up: healing at full hit points, flying where there is no room to, the jump for one who knows it",
                     "Thomas, 22.12.2026: it stays, and only the line comes", "0x00046e7c, 0x00046a08")]
        static IEnumerable<Request> Drink(GameState g, ProphetHooks hooks, int member, int hand, int id)
        {
            var c = g.Party[member];
            var texts = g.Items.Texts;
            int now = g.Clock.GameClock;
            switch (id)
            {
                case 0x2d:
                    if (SpellBooks.Memorised(c.MageSpells[JumpCell]) != SpellBooks.NotKnown)
                    {
                        g.PostMessage(string.Format(g.Phrase(texts.SpellKnown), c.Name));
                        yield break;
                    }
                    yield return Request.Call(Swallow(g, member, hand, 7));
                    c.MageSpells[JumpCell] = SpellBooks.Cell(1, 1);
                    c.Caster |= JumpCaster;
                    SetEffect(c, JumpEffect, now + Dice.Roll(g.Random, 1, 4, 0, 4) * TenHours);
                    break;
                case 0x2e: case 0x31: case 0xa7:
                {
                    bool heals = HandRules.NeedsHealing(g, member);
                    int amount = id == 0x2e ? Dice.Roll(g.Random, 3, 8, 3, 0) : id == 0x31 ? Dice.Roll(g.Random, 2, 4, 2, 0) : Dice.Roll(g.Random, 1, 6, 0, 0);
                    HandUse.PotionHeal(g, member, hand, amount, id == 0xa7 ? -1 : DrinkingSound, soundsAtOnce: true);
                    if (heals && hand != -1) yield return Request.Call(SpellFx.PlayFx(g, member, 3, false));
                    yield break;
                }
                case 0x2f: case 0x30: case 0x32:
                    yield return Request.Call(Swallow(g, member, hand, id == 0x2f ? 8 : id == 0x30 ? 0 : 1));
                    TimedPotions.Drink(g, member, id);
                    break;
                case 0x34:
                    if (!ItemRules.OintmentHelps(g, member))
                    {
                        g.PostMessage(string.Format(g.Phrase(texts.NoOintmentNeeded), c.Name));
                        yield break;
                    }
                    yield return Request.Call(Swallow(g, member, hand, 3, silent: true));
                    SpellCures.ApplyCure(g, SpellCures.Potion, member, member);
                    g.PostMessage(string.Format(g.Phrase(texts.FeelsBetter), c.Name));
                    break;
                case 0x3b:
                    if (ProphetDesert.OneRow(g))
                    {
                        g.PostMessage(g.Phrase(texts.NoRoomToFly));
                        yield break;
                    }
                    yield return Request.Call(Swallow(g, member, hand, 1));
                    SetEffect(c, MenzoHeight.FlyEffect, now + Dice.Roll(g.Random, 1, 4, 0, 4) * TenHours);
                    break;
                case 0xa6:
                    yield return Request.Call(Swallow(g, member, hand, 9, silent: true));
                    SetEffect(c, CleanAirEffect, now + Dice.Roll(g.Random, 2, 5, 0, 0) * TenHours);
                    hooks.CleanAirDrunk++;
                    break;
                case 0xa8:
                    yield return Request.Call(Swallow(g, member, hand, 1, silent: true));
                    foreach (var each in g.Party)
                        if (each != null && each.Status < CombatRules.StatusDead)
                        {
                            each.Status |= StatusInvisible;
                            SetEffect(each, InvisibleEffect, now + Dice.Roll(g.Random, 2, 10, 0, 0) * TenHours);
                        }
                    break;
                case ProphetItems.Water when hand == -1 && c.Race == ProphetItems.WrappedRace:
                    g.PendingStoryEvent = 0x3f;     // it does not drink, and the skin stays (0x00028c28)
                    yield break;
                case ProphetItems.Water:
                    SoundQueue.Play(g, g.WorldSoundBase + DrinkingSound);
                    c.Water = ProphetItems.HoursOfWater;
                    break;
            }
            HandUse.UseUp(g, member, hand);
        }

        static void SetEffect(Character c, int effect, int ends)
        {
            if (effect < Character.FirstWordEffects) c.Effects |= 1 << effect;
            else c.Effects2 |= 1 << effect - Character.FirstWordEffects;
            c.EffectTimer[effect] = ends;
        }

        /// <summary>What an effect gave ends with it: the jump the potion taught, and the look of the invisible.</summary>
        [PortedFrom("prophet-code2", "0x00019f8c")]
        internal static void EffectEnded(GameState g, int member, int effect)
        {
            var c = g.Party[member];
            if (effect == InvisibleEffect) c.Status &= ~StatusInvisible;
            if (effect != JumpEffect || c.Race == ProphetItems.AnimalRace || SpellBooks.Memorised(c.MageSpells[JumpCell]) != 1) return;
            c.MageSpells[JumpCell] = SpellBooks.Cell(SpellBooks.NotKnown, SpellBooks.NotKnown);
            c.Caster &= ~JumpCaster;
        }

        /// <summary>The pictures over both hands (<see cref="ProphetSpells.Portraits"/>).</summary>
        const int HandPictures = 5;

        // The drinking sound, and from a hand the pictures of row `pictures`.
        [PortedFrom("prophet-code2", "0x00046b9c")]
        static IEnumerable<Request> Swallow(GameState g, int member, int hand, int pictures, bool silent = false)
        {
            if (!silent) SoundQueue.Play(g, g.WorldSoundBase + DrinkingSound);
            if (hand != -1) yield return Request.Call(SpellFx.PlayFx(g, member, pictures, false));
        }

        // ------------------------------------------------------------------ bow, slings and charges

        /// <summary>The bow and the slings: the hand is busy by the weapon's speed, also when nothing flew.</summary>
        [PortedFrom("prophet-code2", "0x00046e7c, 0x00046090, 0x0004623c")]
        static IEnumerable<Request> Shoot(GameState g, int member, int hand, int id)
        {
            if (Array.IndexOf(g.Items.Bows, id) >= 0) yield return Request.Call(HandUse.ShootBow(g, member, id, sound: -1));
            else yield return Request.Call(HandUse.FireSling(g, member, id, hand ^ 1, (PlacedObject figure) => ProphetFigures.Hostile(g, figure)));
            HandUse.SetHandCooldown(g, member, hand, g.ItemTypes[id].SpeedByte * 9);
        }

        /// <summary>What finds enemies, by its charges.</summary>
        static readonly int[] DetectsEnemies = { 0x3d, 0x186, 0x187, 0x1f5 };
        /// <summary>The game ticks a hand stays busy after an item with charges, twice as long as in the other two games.</summary>
        const int ChargedCooldown = 0x24;

        /// <summary>The wands that shoot beside those that strike as well, and their missiles.</summary>
        [PortedFrom("prophet-code2", "0x00046e7c")]
        static readonly Dictionary<int, int> ShootingWands = new Dictionary<int, int>
        {
            [0x3e] = 0, [0x188] = 0, [0x189] = 0, [0x1f6] = 0, [0x1f7] = 0, [0x1f8] = 0, [0x1f9] = 0, [0x1fa] = 0,
            [0x3f] = 3, [0x18a] = 3, [0x18b] = 3, [0x1fb] = 3, [0x1fc] = 3, [0x1fd] = 3,
            [0x40] = 6, [0x18c] = 6, [0x18d] = 6, [0x1fe] = 6,
        };
        static readonly int[] HoldingStaffs = { 0x41, 0x18e, 0x18f, 0x1ff }, FireStaffs = { 0xc1, 0x184, 0x185 };

        /// <summary>A charge is a missile where the player points; the last one uses the wand up. The hand is busy also without a charge.</summary>
        [PortedFrom("prophet-code2", "0x00046b1c, 0x00046e7c, 0x0001b1cc")]
        [OriginalBug("DF-E560", "the bolt had the strength of the first member also when the second or third held the wand; only the fourth's own counted", "it has the strength of who holds the wand (owner, 23 December 2026)", "0x00046b1c, 0x00042f70")]
        static IEnumerable<Request> ShootWand(GameState g, int member, int hand, int id, int missile)
        {
            if (ItemRules.ChargeLeft(g, id))
            {
                var direction = new Out<int>();
                yield return Request.Call(SpellTargets.PickDirection(g, 1, direction));
                yield return Request.Call(ProphetMissiles.Launch(g, missile, direction.Value, member, g.PartyY, g.PartyX, low: true));
                if (ItemRules.SpendCharge(g, id)) HandUse.ClearHand(g, member, hand);
            }
            HandUse.SetHandCooldown(g, member, hand, ChargedCooldown);
        }

        /// <summary>A charge holds the figure the player picks; giving up, or picking one that cannot be held, costs none.</summary>
        [PortedFrom("prophet-code2", "0x00046e7c, 0x0001b3ac")]
        static IEnumerable<Request> HoldFigure(GameState g, int member, int hand, int id)
        {
            if (ItemRules.ChargeLeft(g, id))
            {
                var picked = new Out<int>();
                yield return Request.Call(SpellTargets.PickMonster(g, picked));
                if (picked.Value != -1 && ProphetCombat.CanBeHeld(g.TypeOf(picked.Value)))
                {
                    ProphetCombat.Hold(g, g.Here.Monsters[picked.Value]);
                    if (ItemRules.SpendCharge(g, id)) HandUse.ClearHand(g, member, hand);
                }
            }
            HandUse.SetHandCooldown(g, member, hand, ChargedCooldown);
        }

        /// <summary>The priest's spell the staff casts, and what it lays down for a mage: a missile that stands, for so many hours.</summary>
        const int PriestsFire = 0xba, MagesFire = 0xf, MagesFireHours = 2;

        /// <summary>A charge lays fire before the party, the priest's or the mage's; who is both gets either, who is neither nothing, and his hand stays free.</summary>
        [PortedFrom("prophet-code2", "0x00046e7c")]
        static IEnumerable<Request> LayFire(GameState g, int member, int hand, int id)
        {
            var c = g.Party[member];
            bool priest = Array.IndexOf(c.ClassIds, ItemRules.ClassCleric) >= 0, mage = SpellBooks.IsMage(g, member);
            if (!priest && !mage) yield break;
            if (priest && mage) priest = Monsters.Below(g, 100) > 50;
            if (ItemRules.ChargeLeft(g, id))
            {
                if (priest) yield return Request.Call(g.CastSpell(g, PriestsFire, member, new Out<int>()));
                else
                {
                    yield return Request.Call(ProphetSpellCasts.BeforeParty(g, member, MagesFire, MagesFireHours * ClockState.TicksPerHour));
                }
                if (ItemRules.SpendCharge(g, id)) HandUse.ClearHand(g, member, hand);
            }
            HandUse.SetHandCooldown(g, member, hand, ChargedCooldown);
        }

        /// <summary>A charge finds the enemies for a while and opens the map; the last one uses the item up.</summary>
        [PortedFrom("prophet-code2", "0x00046e7c")]
        static IEnumerable<Request> FindEnemies(GameState g, int member, int hand, int id)
        {
            if (ItemRules.ChargeLeft(g, id))
            {
                ItemRules.DetectEnemies(g, member);
                if (ItemRules.SpendCharge(g, id)) HandUse.UseUp(g, member, hand);
                yield return Request.Call(AutomapScreen.Screen(g));
            }
            HandUse.SetHandCooldown(g, member, hand, ChargedCooldown);
        }

        // ------------------------------------------------------------------ the spells in a hand

        /// <summary>The spells that strike: some are spent with the blow, also with one that misses.</summary>
        [PortedFrom("prophet-code2", "0x00046e7c, 0x00023b58")]
        static IEnumerable<Request> StrikeWithSpell(GameState g, int member, int hand, int id, int target)
        {
            if (target == -1) target = FigureCombat.PickTarget(g, member);
            var figure = target == -1 ? null : g.Here.Monsters[target];
            var hit = new Out<int>();
            yield return Request.Call(CombatFlow.PartyAttack(g, member, hand, id, target, hit: hit));
            if (hit.Value != 0) ProphetCombat.SpellStruck(g, member, id, figure, g.Party[member].LastDamage[hand]);
            if (ProphetCombat.SpentWithBlow(id)) HandUse.ClearHand(g, member, hand);
        }

        /// <summary>The spell that is thrown at the figure clicked, else at the one a blow would meet, else ahead: the hand waits until it is back.</summary>
        [PortedFrom("prophet-code2", "0x00046708")]
        [OriginalBug("DF-E674", "it was thrown at the foremost enemy in view, whichever was clicked", "Thomas, 23.12.2026: at the figure clicked, as a weapon that is thrown", "0x00046744")]
        static IEnumerable<Request> ThrowSpell(GameState g, int member, int hand, int target)
        {
            if (target == -1) target = FigureCombat.PickTarget(g, member);
            var figure = target == -1 ? null : g.Here.Monsters[target];
            int angle = figure == null ? g.Facing : FigureWalk.Bearing(g.PartyY, g.PartyX, figure.Row, figure.Col) % 360;
            g.Party[member].HandCooldown[hand] = int.MaxValue;
            yield return Request.Call(ProphetMissiles.Launch(g, ProphetMissiles.Returning, angle, member, g.PartyY, g.PartyX));
            if (!g.Missiles.Exists(m => m.Type == ProphetMissiles.Returning && m.Owner == member)) Missiles.BackInHand(g, member);       // no more missiles than the game holds
        }

        // ------------------------------------------------------------------ the stones, and the items with a place

        /// <summary>Where a stone takes the party: the cell, the way it faces then, the level.</summary>
        public readonly struct StoneGoal
        {
            public readonly int Col, Row, Facing, Level;
            public StoneGoal(int col, int row, int facing, int level) { Col = col; Row = row; Facing = facing; Level = level; }
        }

        [PortedFrom("prophet-code2", "0x00046e7c")]
        public static readonly Dictionary<int, StoneGoal> Stones = new Dictionary<int, StoneGoal>
        {
            [0xa9] = new StoneGoal(0xe0, 0x5f, 90, 0x29), [0xaa] = new StoneGoal(0xa0, 0x60, 90, 0x29),
            [0xab] = new StoneGoal(0x61, 0x9f, 90, 0x29), [0xac] = new StoneGoal(0xe4, 0x90, 0, 0x29),
            [0xad] = new StoneGoal(0x74, 0x1f, 90, 0x29), [0xae] = new StoneGoal(0x96, 0xdb, 270, 0x29),
            [0xaf] = new StoneGoal(0x0d, 0xdc, 0, 0x29), [0xb0] = new StoneGoal(0x0a, 0x10, 90, 0x25),
            [0xb1] = new StoneGoal(6, 0x0b, 90, 0x26), [0xb2] = new StoneGoal(0x5b, 0xe1, 270, 0x29),
        };

        const int StoneSound = 0x4c;

        /// <summary>The stone's sound to its end, then the party stands at its goal, without the sound and the line of another way there. The stone stays, the hand is not busy.</summary>
        [PortedFrom("prophet-code2", "0x00046e7c, 0x0004ec3c")]
        static IEnumerable<Request> TravelByStone(GameState g, ProphetHooks hooks, StoneGoal goal)
        {
            SoundQueue.Play(g, g.WorldSoundBase + StoneSound);
            yield return Request.Call(SoundQueue.WaitEnd(g));
            hooks.MovedByStone = true;
            g.Facing = goal.Facing;
            yield return Request.Call(PartyMotion.Teleport(g, g.PartyX >> 16, g.PartyY >> 16, goal.Col, goal.Row, 0, goal.Level));
            hooks.MovedByStone = false;
        }

        /// <summary>The game ticks a hand stays busy after an item with a place, whether it did anything or not.</summary>
        const int PlaceCooldown = 0x12;
        internal const int BoxMusic = ProphetMusic.BoxGroup;
        const int BoxSong = 0;
        /// <summary>The ticks for which a conversation listens for the box's song.</summary>
        const uint BoxHeard = 0x21c;

        /// <summary>The box plays its song once, unless music group 0x3d plays; then the level's music comes back (<see cref="ProphetMusic.Follow"/>).</summary>
        [PortedFrom("prophet-code2", "0x00046e7c")]
        static void PlayMusic(GameState g, ProphetHooks hooks, int member, int hand)
        {
            if (g.Music.Group == ProphetMusic.EndGroup) return;
            MusicPlayer.Play(g, BoxMusic, BoxSong);
            hooks.MusicBoxUntil = g.Clock.Ticks + BoxHeard;
            HandUse.SetHandCooldown(g, member, hand, PlaceCooldown);
        }

        const int SealItem = 0xd5, SealedLevel = 0x14, SealedCol = 8, SealedRow = 0xf, NearHeight = 0xc0, DoorWall = 0x33;

        /// <summary>Before the sealed door the item goes into it, and it opens.</summary>
        [PortedFrom("prophet-code2", "0x00046e7c, 0x00044204")]
        static void OpenSealedDoor(GameState g, int member, int hand)
        {
            HandUse.SetHandCooldown(g, member, hand, PlaceCooldown);
            if (g.Level != SealedLevel || g.Rays.Level != g.Level) return;
            int cell = SealedRow * g.Here.Data.Width + SealedCol;
            if (!Array.Exists(g.Rays.Columns, c => c.Cell == cell && c.Height >= NearHeight)) return;
            var door = g.Here.Objects.Find(SealedCol, SealedRow);
            if (door == null) return;
            HandUse.UseUp(g, member, hand);
            Unseal(door);
            g.Here.Data.SetWallType(SealedCol, SealedRow, DoorWall);
            g.WallsChanged++;
            WorldClicks.ToggleDoor(g, SealedCol, SealedRow, door);
        }

        static void Unseal(CellRecord door) => door.Flags = (byte)(door.Flags & ~0x40 | 4);

        /// <summary>A click on the sealed door with the item on the pointer opens it too, from anywhere it can be clicked; its picture stays.</summary>
        [PortedFrom("prophet-code2", "0x0003e380")]
        internal static void DoorTouched(GameState g, CellRecord door)
        {
            if (g.Level != SealedLevel || door.X != SealedCol || door.Y != SealedRow || g.HeldItem != SealItem) return;
            PartyInventory.RemoveItem(g, SealItem);
            Unseal(door);
        }

        /// <summary>The two pictures on a wall the item takes to, in this order, and what they become.</summary>
        static readonly (int From, int To)[] WallPictures = { (0x7c, 0x7a), (0x7d, 0x7b) };

        /// <summary>So many walls want the item; with the last film 9 plays, and with every use after it.</summary>
        const int AllWalls = 8;

        /// <summary>Whether a figure or a fixture of <paramref name="type"/> stands in view; the original asks for a size as well, but every drawn entry passes.</summary>
        [PortedFrom("prophet-code2", "0x00044124")]
        static bool IsNear(GameState g, SpriteKind kind, int type)
        {
            var all = kind == SpriteKind.Monster ? g.Here.Monsters : g.Here.Fixtures;
            for (int i = 0; i < all.Count; i++) if (all[i].Type == type && g.DrawList.ScaleOf(kind, i) >= 0) return true;
            return false;
        }

        /// <summary>The item completes the fixture it belongs to, and what that shows from then on is seen at once.</summary>
        [PortedFrom("prophet-code2", "0x00046e7c, 0x00046e28")]
        static IEnumerable<Request> CompleteFixture(GameState g, int member, int hand)
        {
            if (!IsNear(g, SpriteKind.Fixture, ProphetFilmsScenes.Broken)) yield break;
            HandUse.UseUp(g, member, hand);
            ProphetFilmsScenes.Change(g, ProphetFilmsScenes.Broken, ProphetFilmsScenes.Whole);
            g.SetQuestFlag(0x74);
            yield return Request.Call(ProphetFilmsRun.Play(g, 0x19));
        }

        /// <summary>The largest wall in view that wants the item takes it and shows another picture.</summary>
        [PortedFrom("prophet-code2", "0x00046e7c, 0x00046c70, 0x00046ce0")]
        [OriginalBug("DF-E366", "whether such a wall is in view was asked for every column of the view, but the one to change was not looked for in the leftmost, so a wall seen only there took the item and stayed as it was",
                     "session, 22 December 2026, as the item would be lost: every column counts both times, and without a changed wall the item stays", "0x00046c70, 0x00046ce0")]
        static void ChangeWall(GameState g, ProphetHooks hooks, int member, int hand)
        {
            HandUse.SetHandCooldown(g, member, hand, PlaceCooldown);
            if (g.Rays.Level != g.Level) return;
            foreach (var (from, to) in WallPictures)
            {
                var wall = LargestWall(g, from);
                if (wall == null) continue;
                ShowPicture(wall, to);
                g.WallsChanged++;
                hooks.ChangedWalls++;
                HandUse.UseUp(g, member, hand);
                return;
            }
        }

        static bool ShowsPicture(CellRecord wall, int picture) => wall != null && wall.Kind == CellObjects.KindSwitch && (wall.Overlay & 0xff) == picture;

        static void ShowPicture(CellRecord wall, int picture) => wall.Overlay = (short)(wall.Overlay & ~0xff | picture);

        /// <summary>Every wall of the level that wants the item has taken it (<see cref="WorldRules.StoryWalls"/>).</summary>
        public static void AllWallsChanged(GameState g)
        {
            foreach (var wall in g.Here.Data.Records)
                foreach (var (from, to) in WallPictures)
                    if (ShowsPicture(wall, from)) ShowPicture(wall, to);
        }

        // The switch with this picture whose wall is the highest in view; of two as high the one nearer to the middle, first to the left.
        static CellRecord LargestWall(GameState g, int picture)
        {
            var columns = g.Rays.Columns;
            int middle = columns.Length / 2, height = 0;
            CellRecord found = null;
            for (int i = 0; i <= middle; i++)
                foreach (int at in new[] { middle - i, middle + i })
                {
                    if (at >= columns.Length || columns[at].Height <= height) continue;
                    int cell = columns[at].Cell, width = g.Here.Data.Width;
                    var wall = g.Here.Objects.Find(cell % width, cell / width);
                    if (!ShowsPicture(wall, picture)) continue;
                    found = wall;
                    height = columns[at].Height;
                }
            return found;
        }

        // ------------------------------------------------------------------ scrolls, documents and pictures

        /// <summary>The first scroll of each level, the mage's six and the priest's six.</summary>
        [PortedFrom("prophet-code2", "0x00044b30")]
        static readonly int[] FirstScroll = { 0xdc, 0xe8, 0xf4, 0x101, 0x108, 0x10c, 0x113, 0x11e, 0x126, 0x12d, 0x133, 0x138 };
        const int MageLevels = 6, SpellsPerLevel = 18, MisreadsBelow = 25;

        /// <summary>The spell of scroll <paramref name="id"/>.</summary>
        [PortedFrom("prophet-code2", "0x00046874")]
        public static int SpellOf(int id) => SpellOf(id, out _);

        static int SpellOf(int id, out int level)
        {
            int row = FirstScroll.Length - 1;
            while (id < FirstScroll[row]) row--;
            level = row % MageLevels;
            return (row < MageLevels ? 0 : ProphetSpells.PriestBase) + level * SpellsPerLevel + id - FirstScroll[row];
        }

        /// <summary>
        /// A scroll is read and gone, unless the reader gives up the choice of its goal. A thief who is neither priest nor
        /// mage misreads one in four: it harms whoever fails the saving throw, and stays.
        /// </summary>
        [PortedFrom("prophet-code2", "0x00046874, 0x00046454, 0x00044484")]
        [OriginalBugKept("DF-E621", "kept (Thomas, 23.12.2026): a misread scroll stays in the hand, where every other reading uses it up", "0x00046874")]
        [OriginalBug("DF-E667", "the two items that are no spell scrolls were told by a number that is the item's for one of them and the spell's for all scrolls, so the scrolls of two spells did nothing, and one of them stayed in the hand for good",
                     "Thomas, 23.12.2026: they are told by the item", "0x00046454")]
        [OriginalBug("DF-E675", "a scroll whose reader gave up the choice of its goal was lost: it had been taken before", "it comes back to the hand, as in the other two games (Thomas, 23.12.2026)", "0x00046874")]
        [NotOriginal(NotOriginalKind.Addition, "the wording of the message is the engine's own")]
        static IEnumerable<Request> ReadScroll(GameState g, int member, int hand, int id)
        {
            bool Is(int cls) => Array.IndexOf(g.Party[member].ClassIds, cls) >= 0;
            int spell = SpellOf(id, out int level);
            if (!Is(ItemRules.ClassThief) || Is(ItemRules.ClassCleric) || Is(ItemRules.ClassMage) || Dice.Roll(g.Random, 1, 100, 0, 0) >= MisreadsBelow)
            {
                yield return Request.Call(SpellCast.FromScroll(g, spell, member, hand));
                yield break;
            }
            for (int i = 0; i < GameState.PartySize; i++)
                if (g.Party[i].Status < CombatRules.StatusDead && !CombatRules.SavingThrowSpell(g, i, -4))
                    yield return Request.Call(CombatFlow.DamageMember(g, i, Dice.Roll(g.Random, 1, 2, level + 1, 0)));
            g.PostMessage(g.Phrase("Misread, the words turn on the readers."));
        }

        /// <summary>
        /// A document: its picture, its text, the text's font, first row and the rows of a line; whether it rustles as it is
        /// opened, the voice that reads it out, the flag of the story it sets once read (-1: none).
        /// </summary>
        public readonly struct Document
        {
            public readonly int Picture, Text, Font, Row, Step, Voice, Flag;
            public readonly bool Rustles;
            public Document(int picture, int text, int font, int row, int step = 0x12, bool rustles = false, int voice = -1, int flag = -1)
            { Picture = picture; Text = text; Font = font; Row = row; Step = step; Rustles = rustles; Voice = voice; Flag = flag; }
        }

        [PortedFrom("prophet-code2", "0x00046e7c")]
        public static readonly Dictionary<int, Document> Documents = new Dictionary<int, Document>
        {
            [7] = new Document(0xe, 0x5d, 8, 0x44),
            [0xda] = new Document(0xf, 0x5e, 8, 0x20),
            [0xdb] = new Document(0x10, 0x5f, 8, 0x44),
            [0x13b] = new Document(0x15, 0x51, 9, 0x32, step: 0x10),
            [0x13c] = new Document(0x15, 0x52, 9, 0x32, step: 0x11),
            [0x13d] = new Document(0x15, 0x53, 9, 0x32, step: 0x11),
            [0x13e] = new Document(0xe, 0x60, 8, 0x68, voice: 0x1bf),
            [0x16a] = new Document(0x10, 0x63, 8, 0x56),
            [0x16b] = new Document(0x10, 0x64, 8, 0x56),
            [0x16d] = new Document(0xe, 0x65, 8, 0x56),
            [0x170] = new Document(0xe, 0x66, 8, 0x32),
            [0x17e] = new Document(1, 0x4d, 8, 0x68, rustles: true),
            [0x17f] = new Document(2, 0x4e, 8, 0x20, rustles: true),
            [0x180] = new Document(2, 0x50, 8, 0x20, rustles: true),
            [0x181] = new Document(1, 0x54, 8, 0x56, rustles: true),
            [0x1d8] = new Document(0x10, 0x4a, 8, 0x56, voice: 0x1be),
            [0x1d9] = new Document(0x12, 0x4b, 8, 0x44),
            [0x1da] = new Document(0xe, 0x4c, 8, 0x32),
            [0x1db] = new Document(0x11, 0x4f, 9, 0x2a, step: 0x10),
            [0x1dc] = new Document(0xf, 0x55, 8, 0x20, flag: 0x61),
            [0x1dd] = new Document(0xf, 0x56, 8, 0x20, flag: 0x61),
            [0x1de] = new Document(0x10, 0x57, 8, 0x44),
            [0x1df] = new Document(0x13, 0x58, 9, 0x44),
            [0x1e0] = new Document(0x14, 0x59, 8, 0x32),
            [0x1e1] = new Document(0x11, 0x5a, 9, 0x2d),
            [0x1f2] = new Document(0x11, 0x5b, 9, 0x2a, step: 0x11),
            [0x1f3] = new Document(1, 0x5c, 8, 0x44, rustles: true),
            [0x1f4] = new Document(0x10, 0x61, 8, 0x9e, flag: 0x26),
            [0x203] = new Document(0xe, 0x62, 8, 0x68),
        };

        /// <summary>The items that are pictures, and the pictures.</summary>
        [PortedFrom("prophet-code2", "0x00046e7c")]
        public static readonly Dictionary<int, int> PictureItems = new Dictionary<int, int>
        {
            [0xd3] = 0x1c, [0x1ed] = 0x17, [0x1f1] = 0x16, [0x200] = 0xb, [0x201] = 0xc, [0x202] = 0xd,
        };

        /// <summary>The string before the first one of the documents and sheets, whose numbers count from 1 (INIT entry 40 names the first); the COLORS entry of picture 0.</summary>
        public const int TextBase = 1332;
        const int PaletteBase = 0x41, RustlingSound = 0x4e;

        // Documents, pictures and the sheets of several parts: looked at, they stay and leave the hand free.
        [PortedFrom("prophet-code2", "0x00046e7c")]
        static IEnumerable<Request> Read(GameState g, int id, Out<int> handled)
        {
            if (Documents.TryGetValue(id, out var d))
            {
                if (d.Rustles)
                {
                    SoundQueue.Queue(g, g.WorldSoundBase + RustlingSound, SoundQueue.FullVolume, 0, 1);
                    SoundQueue.Flush(g);
                }
                yield return Request.Call(DocumentPage.ShowInPalette(g, d.Picture, d.Picture + PaletteBase, d.Text + TextBase, d.Font, d.Row, d.Step, d.Voice));
                if (d.Flag != -1) g.SetQuestFlag(d.Flag);
            }
            else if (PictureItems.TryGetValue(id, out int picture)) yield return Request.Call(PicturePage.Show(g, picture, picture + PaletteBase));
            else if (id >= SheetParts && id < SheetParts + 2 * PartsOfSheet) yield return Request.Call(ShowSheet(g, (id - SheetParts) / PartsOfSheet));
            else handled.Value = 0;
        }

        /// <summary>The first part of the two sheets, and how many parts each has.</summary>
        const int SheetParts = 0x1e2, PartsOfSheet = 4;
        /// <summary>The picture of the first part; the others follow.</summary>
        const int SheetPicture = 3;
        public const int SheetFont = 9, SheetTop = 0xc, SheetStep = 0x15, SheetLeft = 0x2c, SheetRight = 0xc2, ScreenSheet = 7;

        /// <summary>Where the parts of the two sheets lie.</summary>
        [PortedFrom("prophet-code2", "0x000459fc, 0x00045be0")]
        static readonly (int Row, int Col)[] PartPlaces = { (0xf6, 0), (0x68, 0), (0, 0x48), (0, 0), (0xf6, 0), (0x68, 0), (0, 0), (0, 0x30) };

        /// <summary>The strings of each sheet's lines, the left column and the right one, whose last line is empty.</summary>
        [PortedFrom("prophet-code2", "0x00095200, 0x00095212, 0x00095224, 0x00095236")]
        public static readonly int[][] SheetTexts =
        {
            new[] { 7, 15, 23, 31, 66, 19, 27, 11, 3, 46, 59, 41, 1, 9, 17, 25, 53, 72 },
            new[] { 70, 38, 13, 21, 29, 5, 36, 68, 39, 63, 56, 52, 50, 34, 51, 49, 32 },
            new[] { 14, 22, 30, 58, 63, 42, 6, 47, 12, 20, 28, 40, 60, 43, 64, 69, 44, 2 },
            new[] { 8, 16, 24, 61, 54, 37, 45, 65, 48, 62, 4, 55, 73, 35, 10, 18, 26 },
        };

        /// <summary>
        /// Any part shows its whole sheet; over the parts nobody in the party has lies their shape in black. A mouse button
        /// closes it, no key does.
        /// </summary>
        [PortedFrom("prophet-code2", "0x000459fc, 0x00045be0")]
        static IEnumerable<Request> ShowSheet(GameState g, int sheet)
        {
            int oldScreen = g.UiScreen;
            g.UiScreen = ScreenSheet;
            var page = g.Screen.OpenPage();
            for (int part = 0; part < PartsOfSheet; part++) DrawPart(g, page, sheet * PartsOfSheet + part, null);
            var font = g.Art?.Font(SheetFont);
            for (int side = 0; font != null && side < 2; side++)
            {
                var texts = SheetTexts[sheet * 2 + side];
                for (int i = 0; i < texts.Length; i++) page.Text(font, g.Art.Text(TextBase + texts[i]), side == 0 ? SheetLeft : SheetRight, SheetTop + SheetStep * i);
            }
            var black = new byte[256];
            for (int part = 0; part < PartsOfSheet; part++)
                if (!PartyInventory.HasItem(g, SheetParts + sheet * PartsOfSheet + part)) DrawPart(g, page, sheet * PartsOfSheet + part, black);
            g.Screen.Version++;
            while (Mouse.PollButtons(g) != 0) yield return Request.Frame(1);
            while (Mouse.PollButtons(g) == 0 && !Keyboard.Back(g)) yield return Request.Frame(1);
            g.Screen.ClosePage();
            WorldClicks.Flush(g);
            g.UiScreen = oldScreen;
        }

        static void DrawPart(GameState g, IndexedCanvas page, int part, byte[] remap)
        {
            int entry = SheetPicture + part;
            PicturePage.DrawWhole(page, g.Art?.Sheet(PicturePage.Group, entry), entry, PartPlaces[part].Row, PartPlaces[part].Col, remap);
        }

        /// <summary>The scroll anyone reads: its pictures over the reader, and from then on the figures it holds back leave the party be. It stays.</summary>
        [PortedFrom("prophet-code2", "0x00046874")]
        static IEnumerable<Request> ReadWarding(GameState g, ProphetHooks hooks, int member)
        {
            yield return Request.Call(SpellFx.PlayFx(g, member, HandPictures, false));
            hooks.WardingRead = true;
        }

        /// <summary>Item 0x92 counts its uses in one place of level 0x12.</summary>
        [PortedFrom("prophet-code2", "0x00046bdc")]
        static IEnumerable<Request> UseAtPlace(GameState g, ProphetHooks hooks, int member, int hand)
        {
            const int sound = 0x56, level = 0x12, times = 3, conversation = 0x1e;
            SoundQueue.Play(g, g.WorldSoundBase + sound);
            HandUse.SetHandCooldown(g, member, hand, PlaceCooldown);
            int col = g.PartyX >> 16, row = g.PartyY >> 16;
            if (g.Level != level || col < 7 || col > 9 || row < 0x14 || row > 0x16) hooks.UsedAtPlace = 0;
            else if (g.Facing >= 0xe2 && g.Facing <= 0x13a && ++hooks.UsedAtPlace >= times)
            {
                hooks.UsedAtPlace = 0;
                yield return Request.Call(hooks.Speak(conversation));
            }
        }
    }
}
