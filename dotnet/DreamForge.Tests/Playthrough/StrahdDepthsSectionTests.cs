// SPDX-License-Identifier: GPL-3.0-only
// The sections of SectionsDepths.cs that the playthrough (StrahdPlaythroughTests) doesn't go through, each alone from a
// prepared state (what it needs from earlier ones is set).
using NUnit.Framework;

namespace DreamForge.Tests.Playthrough
{
    public class StrahdDepthsSectionTests
    {
        static StrahdPlayer Alone()
        {
            var p = StrahdPlayer.QuickStart();
            p.Alone = true;
            return p;
        }

        [Test]
        public void MischaTurnedAway() => Sections.MischaTurnedAway(Alone());

        [Test]
        public void LevelBDug() => Sections.LevelBDug(Alone());
    }
}
