// SPDX-License-Identifier: GPL-3.0-only
// Menzoberranzan played through on the simulation with the game's data (roadmap item 62): from a new game to the
// ending, section by section, each doing what the player does there (a conversation, an item, a place, a fight)
// through the game's rules, with the quest flags checked on the way. Numbers only: what they stand for is the story's.
using System;
using System.Linq;
using DreamForge.Games;
using DreamForge.Simulation;
using NUnit.Framework;

namespace DreamForge.Tests.Playthrough
{
    public class MenzoPlaythroughTests
    {
        /// <summary>
        /// The whole story in one world: every quest flag, conversation, item and scene comes from the game's rules, none is
        /// set. The ways are not walked: the party is put next to what it clicks or steps onto, but only where a way leads,
        /// past the fixtures too (<see cref="MenzoPlayer"/>), so a place that cannot be reached fails the test. Where a fixture
        /// fills the way the party jumps, flies or runs past it by the game's rules. Also set on the state are the
        /// enemies' hit points and the party's health (the fights are the combat tests'), what is in the hands and packs, and
        /// an item taken out of a container.
        /// </summary>
        [Test]
        public void FromTheNewGameToTheEnding()
        {
            var p = MenzoPlayer.NewGame();
            // What later sections use or give away; anything else in a pack makes room for it.
            p.Keep.UnionWith(new[]
            {
                0xa, 0xc, 0xd, 0xe, 0xf, 0x11, 0x12, 0x13, 0x18, 0x50, 0x5a, 0x70, 0x72, 0x73, 0x76, 0x77, 0x8b, 0x8f, 0xa3, 0x108, 0x13e,
            });
            foreach (var section in new Action<MenzoPlayer>[] { First, Second, Third, Fourth, Fifth, Sixth, Seventh, Eighth }) section(p);
        }

        static void First(MenzoPlayer p)
        {
            p.Section = "first";
            p.Talk(0x32);
            p.Leave(0);
            p.Take(0x73);
            for (int rounds = 0; !p.Flag(0x16); rounds++)
            {
                Assert.That(rounds, Is.LessThan(40), "the last one is gone");
                if (!p.Has(0x73))
                {
                    if (!p.Has(0x72)) p.Take(0x72);
                    p.StandBeforeFixture(0xa3);
                    p.Use(0x72);
                }
                Assert.That(p.StandBeforeFlames(), Is.True, "one is left");
                p.Use(0x73);
            }
            p.Talk(0x33);
            p.Leave(4);
            p.Talk(0x20);
            p.Talk(0x36);
            p.Leave(5);
            p.Talk(0x34);
            Flags(p, 0, 0x15, 0x34, 0x45, 0x4f);

            p.Leave(4);
            p.Leave(8);
            p.Leave(9);
            p.Jump(5, 31, 90, 3, 31);
            while (p.G.Here.FloorItems.Any(i => i.Type == 0xe)) p.Take(0xe);
            p.Jump(3, 31, 270, 5, 31);
            Assert.That(p.Count(0xe), Is.EqualTo(4));
            p.Leave(8);
            p.Leave(4);
            p.Leave(5);
            p.Talk(0x34);
            Flags(p, 0x22);
        }

        static void Second(MenzoPlayer p)
        {
            p.Section = "second";
            p.Leave(4);
            p.Leave(8);
            p.Step(54, 29);
            p.Leave(0xa);
            p.Leave(8);
            p.Leave(0xb);
            p.Talk(0x37);
            Flags(p, 3, 0x18, 0x24);
            p.Step(62, 52);     // a scene leads on
            Assert.That(p.G.Level, Is.EqualTo(0xd));
            p.Talk(0x49);
            Flags(p, 8, 0x40);
        }

        static void Third(MenzoPlayer p)
        {
            p.Section = "third";
            p.RunPast(45, 8, 180, 45, 6);
            p.Leave(0xe, 46, 0);
            p.Leave(0x10);
            p.Step(2, 8);
            p.StrikeDown(0xb);
            p.Leave(0xe);
            p.Leave(0x12);
            p.Talk(0x4a);
            p.Leave(0x15);
            p.TakeAll();
            Flags(p, 0x33);
            p.Leave(0x18);
            p.Talk(0x39);
            Flags(p, 5, 0x13, 0x1a);
            p.TakeAll();
            p.StandBeforeFixture(0x91);
            p.Use(0x50);
            p.TakeAll();
            Assert.That(p.Has(0x8b), Is.True);
            p.Step(48, 34);
            Flags(p, 0x4d);
            p.Leave(0x15);
            p.Leave(0x12);
            p.Step(3, 46);
            p.WalkInto(0xd3);   // a scene leads on
            Assert.That(p.G.Level, Is.EqualTo(0x1e));
        }

        static void Fourth(MenzoPlayer p)
        {
            p.Section = "fourth";
            p.Talk(0x3a);
            Flags(p, 0x58);
            p.StrikeDown(1);
            Flags(p, 0x1b);
            p.Talk(0x3a);
            Flags(p, 0x35);
            Assert.That(p.Count(0x77), Is.EqualTo(3));
            p.Leave(0x21);
            p.Take(0x49);
            p.Use(0x49);        // over what stands in the way
            p.ClickWall(26, 15);
            p.Take(0xd);
            p.ClickWall(26, 15);
            Flags(p, 0x55);
            p.TakeAll();
            p.Step(42, 1);      // a scene leads on
            Assert.That(p.G.Level, Is.EqualTo(0x23));
        }

        static void Fifth(MenzoPlayer p)
        {
            p.Section = "fifth";
            p.Leave(0x24);
            p.Talk(0x3c);
            Flags(p, 0x54);
            p.Leave(0x23);
            p.Stand(8, 32, 90);
            p.Use(0x108);
            Assert.That(p.Has(0x108), Is.False, "the item is used up");
            p.TakeAll();
            p.Leave(0x26);
            p.Talk(0x3b);
            Flags(p, 0x3a);
            p.WalkInto(MenzoBoat.Fixture);
            Assert.That(p.Boat.Rides, Is.True);
            while (p.Boat.Rides) p.Frames(1);
            Assert.That(p.G.PartyY >> 16, Is.GreaterThan(100), "the ride ends far on");
            p.Leave(0x28);
            p.Leave(MenzoPlayer.WorldMap);
        }

        static void Sixth(MenzoPlayer p)
        {
            p.Section = "sixth";
            p.Travel(189, 169);
            p.Leave(0x2a);
            p.Talk(0x3d);
            Flags(p, 0x42);
            Assert.That(p.Has(0x70), Is.True);
            p.Talk(0x47);
            Flags(p, 0x28);
            p.Leave(0x2b);
            p.Leave(MenzoPlayer.WorldMap);
            p.Travel(144, 30);
            p.Talk(0x3e);
            Flags(p, 0x26);
            p.Leave(MenzoPlayer.WorldMap);
            Assert.That(p.Has(0x13e), Is.True);
            p.Travel(260, 250, arrives: false);
            Flags(p, 0x1c);
            Assert.That(p.Has(0x13e), Is.False, "the item is used up there");
        }

        static void Seventh(MenzoPlayer p)
        {
            p.Section = "seventh";
            p.Travel(189, 169);
            p.Leave(0x2a);
            p.Talk(0x47);
            Flags(p, 0x2a);
            p.Leave(0x2b);      // the way out leads onto the map by itself
            Assert.That(p.OnTheWorldMap, Is.True);
            p.Travel(180, 270);
            p.Talk(0x40);
            Flags(p, 0x23, 0x2d);
            p.Leave(MenzoPlayer.WorldMap);
            p.Travel(30, 160);
            p.Talk(0x53);
            Flags(p, 0x2f, 0x41);
            p.Leave(MenzoPlayer.WorldMap);
            p.Travel(115, 297);
            p.Talk(0x50);
            Flags(p, 0x46);
            p.Leave(MenzoPlayer.WorldMap);
            p.Travel(45, 74);
            p.TakeOutOf(0x17a, 0xc);
            p.Leave(MenzoPlayer.WorldMap);
            p.Travel(115, 297);
            p.Talk(0x50);
            Flags(p, 0x4e);
            p.Leave(MenzoPlayer.WorldMap);
            p.Travel(270, 60);
            p.Step(27, 8);
            for (int n = 0; p.Count(0x5a) < 4; n++)
            {
                Assert.That(n, Is.LessThan(4), "four of the item are there");
                if (p.G.Here.FloorItems.Exists(f => f.Type == 0x5a)) p.Take(0x5a);
                else p.TakeFrom(0x19, 0x5a);
            }
            p.Leave(MenzoPlayer.WorldMap);
        }

        static void Eighth(MenzoPlayer p)
        {
            p.Section = "eighth";
            p.Travel(14, 240);
            p.Talk(0x44);
            Flags(p, 0x4c);
            p.Leave(0x32);
            p.Talk(0x45);
            p.Leave(0x33);
            p.Step(30, 1);
            Flags(p, 0x4b);
            p.TakeOutOf(0x179, 0x94);
            p.Leave(0x32);
            p.Step(18, 6);
            p.StrikeDown(0x1c);
            Flags(p, 0x57);
            Assert.That(p.Ended, Is.False);
            p.StrikeDown(0x1b);
            Assert.That(p.Ended, Is.True);
            Assert.That(p.Shown(MenzoFilms.EndingSecond), Is.True, "the end, not a defeat");
        }

        static void Flags(MenzoPlayer p, params int[] flags) =>
            Assert.That(flags.Where(f => !p.Flag(f)).Select(f => f.ToString("x")), Is.Empty, $"{p.Section}: flags not set");
    }
}
