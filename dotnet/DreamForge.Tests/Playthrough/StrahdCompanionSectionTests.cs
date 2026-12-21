// SPDX-License-Identifier: GPL-3.0-only
// Each of the ten companions given up, living and dead (SectionsCompanions), from the quick start.
using NUnit.Framework;

namespace DreamForge.Tests.Playthrough
{
    public class StrahdCompanionSectionTests
    {
        [Test]
        public void ACompanionGivenUpWaitsWhereItsFlagsSay([ValueSource(typeof(Sections), nameof(Sections.Ways))] Sections.CompanionsWay way, [Values(false, true)] bool dead)
        {
            var p = StrahdPlayer.QuickStart();
            p.Alone = true;
            Sections.GivenUp(p, way, dead);
        }
    }
}
