// SPDX-License-Identifier: GPL-3.0-only
// What becomes of the ten named companions when a full party gives one up for a new one (roadmap item 48): the quest
// flags of a living one's farewell and of a dead one, read back by the presence of their figures.
using System.Linq;
using DreamForge.Games;
using DreamForge.Simulation;
using NUnit.Framework;

namespace DreamForge.Tests.Playthrough
{
    public static partial class Sections
    {
        /// <summary>
        /// A companion, by the number of its template: the figure and level where it is first met, the figure and level
        /// where it waits after a farewell (type 0: nowhere), and the quest flag the farewell sets (-1: none).
        /// </summary>
        public readonly struct CompanionsWay
        {
            public readonly int Number, Met, MetLevel, Waits, WaitsLevel, LeftFlag;
            public CompanionsWay(int number, int met, int metLevel, int waits, int waitsLevel, int leftFlag)
            {
                Number = number; Met = met; MetLevel = metLevel; Waits = waits; WaitsLevel = waitsLevel; LeftFlag = leftFlag;
            }
            public string Name => StrahdConversations.Named[Number].Name;
            public override string ToString() => Name;
        }

        /// <summary>
        /// The ten. Number 3 waits in level 0x14 only since DF-E156: the original set flag 0x21 alone, which nothing reads.
        /// </summary>
        public static readonly CompanionsWay[] Ways =
        {
            new CompanionsWay(0, 0x2d, 0x15, 0x43, 0x14, 0x19), new CompanionsWay(1, 0x3f, 0x19, 0x45, 0x0a, 0x1c),
            new CompanionsWay(2, 0x2c, 0x00, 0, 0, 0x11), new CompanionsWay(3, 0x2e, 0x08, 0x2f, 0x14, 0x1b),
            new CompanionsWay(4, 0x26, 0x0a, 0x26, 0x0a, -1), new CompanionsWay(5, 0x52, 0x18, 0x52, 0x18, -1),
            new CompanionsWay(6, 0x31, 0x09, 0x44, 0x18, 0x23), new CompanionsWay(7, 0x40, 0x1b, 0x40, 0x1b, -1),
            new CompanionsWay(8, 0x3d, 0x05, 0x3d, 0x05, -1), new CompanionsWay(9, 0x27, 0x17, 0x28, 0x0a, 0x0e),
        };

        /// <summary>
        /// The party is full with <paramref name="way"/>'s companion and another; a third joins from its figure's
        /// conversation and the player gives the first up, living or <paramref name="dead"/>. Its "in the party" flag (4 + n)
        /// goes, a dead one's flag (0xf + n) and the farewell's are set, and its figures stand where the flags say: a living
        /// one where it waits, a dead one nowhere.
        /// </summary>
        public static void GivenUp(StrahdPlayer p, CompanionsWay way, bool dead)
        {
            var g = p.G;
            p.Section = $"{way.Name} given up{(dead ? " dead" : "")}";
            string other = way.Number == 4 ? "GLORIANNA" : "TATIAN";
            p.Needs(flags: way.Number == 2 ? new[] { 0x30 } : null, companions: new[] { way.Name, other });
            int slot = StrahdParty.FindNpc(g, way.Name);
            if (dead)
            {
                g.Party[slot].HitPoints = 0;
                g.Party[slot].Status |= Companions.Dead;
            }
            if (way.Number == 6)
            {
                p.Go(0x15, 32, 9, 180);
                p.Talk(0x2d, new[] { 0, 0 }, slot);
            }
            else
            {
                p.Go(9, 22, 63, 0);
                p.Talk(0x31, new[] { 0, 0 }, slot);
            }
            Assert.That(StrahdParty.FindNpc(g, way.Name), Is.EqualTo(-1), $"{p.Section}: out of the party");
            Assert.That(g.Party[slot].Name, Is.EqualTo(way.Number == 6 ? "GLORIANNA" : "ANSHELM"), $"{p.Section}: the new companion in its place");
            p.AssertNotFlags("in the party", 4 + way.Number);
            Assert.That(p.Flag(0xf + way.Number), Is.EqualTo(dead || way.LeftFlag == 0xf + way.Number), $"{p.Section}: the flag of the dead ({0xf + way.Number:x})");
            if (way.LeftFlag != -1) p.AssertFlags("left the party", way.LeftFlag);
            if (dead)
            {
                p.Go(way.MetLevel, 3, 3, 0);
                Assert.That(p.Figure(way.Met), Is.EqualTo(-1), $"{p.Section}: the dead is not met again");
            }
            if (way.Waits != way.Met && !dead)
            {
                p.Go(way.MetLevel, 3, 3, 0);
                Assert.That(p.Figure(way.Met), Is.EqualTo(-1), $"{p.Section}: not where it was first met");
            }
            if (way.Waits == 0) return;
            p.Go(way.WaitsLevel, 3, 3, 0);
            Assert.That(p.Figure(way.Waits) != -1, Is.EqualTo(!dead), $"{p.Section}: figure {way.Waits:x} in level {way.WaitsLevel:x}");
            if (dead || way.Number != 3) return;
            p.Join(way.Waits, new[] { 0, 0 }, way.Name, other, "ANSHELM");     // conversation 0xd, which the original never reached
            p.AssertFlags("in the party again", 4 + way.Number);
        }
    }
}
