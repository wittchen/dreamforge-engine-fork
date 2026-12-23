// SPDX-License-Identifier: GPL-3.0-only
// The sections of SectionsFinale that the playthrough (StrahdPlaythroughTests) doesn't go through, each run alone from the
// quick start with what it needs set on the state.
using NUnit.Framework;

namespace DreamForge.Tests.Playthrough
{
    public class StrahdFinaleSectionTests
    {
        static StrahdPlayer Alone()
        {
            var p = StrahdPlayer.QuickStart();
            p.Alone = true;
            return p;
        }

        [Test]
        public void IrmgardeLeavesInTheFinale() => Sections.FinaleWithIrmgarde(Alone());

        [Test]
        public void TheEndingWithoutTheLiving() => Sections.EndingWithoutTheLiving(Alone());
    }
}
