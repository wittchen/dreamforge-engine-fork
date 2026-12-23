// SPDX-License-Identifier: GPL-3.0-only
// Stone Prophet played through on the simulation with the game's data: from a new game to the ending, section by
// section, each doing what the player does there (a conversation, an item, a place) through the game's rules, with the
// quest flags checked on the way. Numbers only: what they stand for is the story's.
using System;
using System.Linq;
using DreamForge.Games;
using NUnit.Framework;

namespace DreamForge.Tests.Playthrough
{
    public class ProphetPlaythroughTests
    {
        /// <summary>
        /// The whole story in one world: every quest flag, conversation, item and scene comes from the game's rules, none is
        /// set. The ways are not walked: the party is put next to what it clicks or steps onto, but only where a way leads,
        /// past the fixtures too (<see cref="ProphetPlayer"/>), so a place that cannot be reached fails the test. In one
        /// place a fixture fills the way and the party runs past it; the figure that has to come after the party walks by
        /// itself. Also set on the state are the party's health and ailments, the last hit point of what it strikes down (the fights
        /// are the combat tests'), and what is on the pointer, in the hands and packs, and on a head.
        /// </summary>
        [Test]
        public void FromTheNewGameToTheEnding()
        {
            var p = ProphetPlayer.NewGame();
            foreach (var section in new Action<ProphetPlayer>[] { First, Second, Third, Fourth, Fifth, Sixth, Seventh }) section(p);
        }

        static void First(ProphetPlayer p)
        {
            p.Section = "first";
            Keep(p, 0x1ea, 0x1ee, 0x8f, 0x93, 0x5a, 0x5b, 0x5c, 0x1ac);
            p.Leave(0);
            p.Take(0x1ea);
            p.Take(0x93);
            p.Take(0x93);
            p.Leave(1);
            p.Take(0x8f);
            p.Wear(0x8f);
            p.Leave(0);
            p.Leave(0x29);
            p.Leave(0x28, 223, 37);
            p.Talk(0x32);
            Flags(p, 0x1f);
            p.Talk(0x32);
            Flags(p, 0);
            p.Leave(0x29);
            p.Enter(0x53);
            Flags(p, 0xa, 0x20, 0x45, 0x70);
            p.Leave(5);
            p.Take(0x1ac);
            p.Arm(0x1ac);           // an enchanted one, for the figures of the seventh section
            p.Take(0x5c);
            p.Leave(6);
            p.Take(0x5a);
            p.Leave(7);
            p.Take(0x5b);
            p.Take(0x1ee);
            p.Leave(6);
            p.Leave(5);
            p.Leave(4);
            p.Leave(0x29);
        }

        static void Second(ProphetPlayer p)
        {
            p.Section = "second";
            Keep(p, 0x1ea, 0x1eb, 0x1ee, 0xbb, 0x90, 0x9f, 0x8e, 0xd8, 0x61, 0x95);
            p.Leave(0xe);
            p.Leave(0xf);
            p.Take(0xbb);
            p.Take(0xbb);
            p.Leave(0x10);
            p.Take(0x90);
            p.Wear(0x90);
            p.Leave(0xf);
            p.Leave(0xe);
            p.AskToOpen(0x6a);
            p.Take(0x1ea);
            p.Join(0x1ea, 0x1eb);
            p.AskToOpen(0x69);
            p.Take(0x9f);
            Flags(p, 0x89, 0x8a);
            p.Leave(0x29);
            p.Leave(0xc);
            p.Take(0x8e);
            p.Wear(0x8e);
            p.Talk(0x4c);
            Flags(p, 0x6a);
            p.Talk(0x3a);
            Flags(p, 0x3c, 0x75);
            p.Take(0x95);
        }

        static void Third(ProphetPlayer p)
        {
            p.Section = "third";
            Keep(p, 0x1ea, 0x1eb, 0x1ec, 0x1ee, 0x8e, 0x61, 0x95, 0x97, 0x98, 0x9a, 0x1f4, 0xa2, 0xc7);
            p.Leave(0xd);
            p.AskToOpen(0x55, 0x95);
            p.Take(0x98);
            p.Take(0x97);
            p.Take(0x1f4);
            p.Use(0x1f4);
            Flags(p, 0x26);
            p.AskToOpen(0x58, 0x98);
            p.AskToOpen(0x57, 0x97);
            p.Take(0x9a);
            p.Take(0xa2);
            p.Take(0xc7);
            p.AskToOpen(0x5a, 0x9a);
            Flags(p, 0x8c, 0x8e, 0x8f, 0x91);
            p.Talk(0x44);
            p.Use(0xc7);
            Flags(p, 0x5a);
            p.Take(0x1ea);
            p.Join(0x1ea, 0x1ec);
            p.Leave(0xc);
            p.Leave(0x29);
        }

        static void Fourth(ProphetPlayer p)
        {
            p.Section = "fourth";
            Keep(p, 0x1ec, 0x1ee, 0x1ef, 0x1f0, 0x8e, 0xa2, 0xc6);
            p.Step(13, 223);
            Flags(p, 0x5b);
            p.Leave(0x26);
            p.Leave(0xa);
            p.Take(0xc6);
            p.Leave(0xb);
            p.Take(0x1ee);
            p.Join(0x1ee, 0x1ef);
            p.Leave(0xa);
            p.Leave(0x26);
            p.Leave(0x29);
            p.Use(0xc6);
            p.Talk(0x36);
            Flags(p, 0x73);
            p.StandBeforeFixture(0xe9);
            p.Use(0xa2);
            Flags(p, 0x74);
            p.Enter(0xeb);
            p.Take(0x1ee);
            p.Join(0x1ee, 0x1f0);
            p.Leave(0x29);
        }

        static void Fifth(ProphetPlayer p)
        {
            p.Section = "fifth";
            Keep(p, 0x1ec, 0x1f0, 0x8e, 0x9b, 0x9c, 0x9d, 0x9e, 0x60, 0x92);
            p.Leave(0x15);
            p.Leave(0x17);
            p.ClickWall(1, 35);
            p.TakeOutOfChest(0x9e);
            p.AskToOpen(0x5e, 0x9e);
            p.TakeOutOfChest(0x9c);
            p.TakeOutOfChest(0x9d);
            p.AskToOpen(0x5c, 0x9c);
            p.AskToOpen(0x5d, 0x9d);
            p.TakeOutOfChest(0x9b);
            p.AskToOpen(0x5b, 0x9b);
            Flags(p, 0x92, 0x93, 0x94, 0x95);
            p.RunPast(30, 1, 90, 28, 1);
            p.Leave(0x17, 25, 1);
            p.TakeOutOfChest(0x60);
            p.Leave(0x17, 9, 2);
            p.Take(0x92);
            p.Leave(0x15);
            p.Leave(0x29);
        }

        static void Sixth(ProphetPlayer p)
        {
            p.Section = "sixth";
            Keep(p, 0x1ea, 0x1ec, 0x1ed, 0x1ee, 0x1f0, 0x1f1, 0x8e, 0x92, 0xce, 0xd5, 0xd7, 0xd4);
            p.Leave(0x25);
            p.Leave(0x14);
            p.Leave(0x13);
            p.Take(0xce);
            p.Leave(0x14);
            p.Leave(0x12);
            p.Take(0xd7);
            p.Stand(8, 21, 270);
            for (int n = 0; n < 3; n++) p.Use(0x92);
            Assert.That(p.Has(0xd5), Is.True);
            p.Leave(0x14);
            p.Stand(9, 15, 90);
            p.Use(0xd5);
            p.Frames(ProphetPlayer.DoorFrames);
            p.Take(0x1ea);
            p.Join(0x1ea, 0x1ed);
            p.Leave(0x25);
            p.Leave(0x29);
            p.Step(159, 224);       // the floor gives way
            Assert.That(p.G.Level, Is.EqualTo(2));
            while (p.G.Here.FloorItems.Any(i => i.Type == 0xd4)) p.Take(0xd4);
            p.Leave(3);
            while (p.G.Here.FloorItems.Any(i => i.Type == 0xd4)) p.Take(0xd4);
            Assert.That(p.Count(0xd4), Is.EqualTo(8));
            p.Leave(2);
            foreach (int row in new[] { 5, 7, 9, 11 })
                foreach (int facing in new[] { 90, 270 })
                {
                    p.Stand(20, row, facing);
                    p.Use(0xd4);
                }
            Assert.That(p.Has(0xd4), Is.False, "each was used up");
            p.Take(0x1ee);
            p.Join(0x1ee, 0x1f1);
            p.Unlock(1, 19, 0x1f1);
            Flags(p, 0x69);
            p.Leave(0x29);
            p.Leave(0x25);
            p.Leave(0x14);
            p.Unlock(40, 14, 0x1ed);
            Flags(p, 0x68);
        }

        // A figure comes after the party to the exit; what follows it runs to the credits.
        static void Seventh(ProphetPlayer p)
        {
            p.Section = "seventh";
            Keep(p, 0xce, 0xd7, 0x94);
            p.StandBeforeFixture(0xba);
            p.Use(0xce);
            Flags(p, 0x77);
            p.Unlock(37, 16, 0xd7);
            p.StrikeDownAll(0xb);
            p.StrikeDownAll(0x13);
            p.Lead(1, 39, 15, 2);
            p.Leave(2, 40, 15);
            Flags(p, 0x2a);
            p.Leave(0x29);
            p.Take(0x94);
            Assert.That(p.Ended, Is.False);
            p.Use(0x94);
            Assert.That(p.Ended, Is.True);
            Assert.That(p.Shown(ProphetFilms.Film0D) && p.Shown(ProphetFilms.Film12), Is.True, "the end, not a defeat");
        }

        static void Keep(ProphetPlayer p, params int[] items)
        {
            p.Keep.Clear();         // what later sections use or give away; anything else in a pack makes room for it
            p.Keep.UnionWith(items);
        }

        static void Flags(ProphetPlayer p, params int[] flags) =>
            Assert.That(flags.Where(f => !p.Flag(f)).Select(f => f.ToString("x")), Is.Empty, $"{p.Section}: flags not set");
    }
}
