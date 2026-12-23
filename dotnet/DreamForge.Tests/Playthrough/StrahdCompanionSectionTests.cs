// SPDX-License-Identifier: GPL-3.0-only
// Each of the ten companions given up living, and two of them dead (SectionsCompanions), from the quick start.
using NUnit.Framework;

namespace DreamForge.Tests.Playthrough
{
    public class StrahdCompanionSectionTests
    {
        [Test]
        public void ACompanionGivenUpWaitsWhereItsFlagsSay([ValueSource(typeof(Sections), nameof(Sections.Ways))] Sections.CompanionsWay way) => GivenUp(way, dead: false);

        [TestCase(0)] [TestCase(4)]
        public void ADeadCompanionGivenUpStandsNowhere(int way) => GivenUp(Sections.Ways[way], dead: true);

        static void GivenUp(Sections.CompanionsWay way, bool dead)
        {
            var p = StrahdPlayer.QuickStart();
            p.Alone = true;
            Sections.GivenUp(p, way, dead);
        }
    }
}
