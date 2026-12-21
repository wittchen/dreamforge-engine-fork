// SPDX-License-Identifier: GPL-3.0-only
// The sections of SectionsDepths.cs, each alone from a prepared state (what it needs from earlier ones is set). One after
// another in one world: StrahdPlaythroughTests.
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
        public void GhostsAndDust() => Sections.GhostsAndDust(Alone());

        [Test]
        public void Possession() => Sections.Possession(Alone());

        [Test]
        public void Level5AndVladislav() => Sections.Level5AndVladislav(Alone());

        [Test]
        public void IrmgardesWall() => Sections.IrmgardesWall(Alone());

        [Test]
        public void IrmgardeLeavesForLevelB() => Sections.IrmgardeLeavesForLevelB(Alone());

        [Test]
        public void Level4And3() => Sections.Level4And3(Alone());

        [Test]
        public void TomeOfEvil() => Sections.TomeOfEvil(Alone());

        [Test]
        public void MarkedCellsOfLevel1() => Sections.MarkedCellsOfLevel1(Alone());

        [Test]
        public void RodOfRebirth() => Sections.RodOfRebirth(Alone());

        [Test]
        public void MischaTurnedAway() => Sections.MischaTurnedAway(Alone());

        [Test]
        public void DocumentOfLevel1() => Sections.DocumentOfLevel1(Alone());

        [Test]
        public void LevelBDug() => Sections.LevelBDug(Alone());

        [Test]
        public void Level1AAndRyszard() => Sections.Level1AAndRyszard(Alone());

        [Test]
        public void SpecialScrolls() => Sections.SpecialScrolls(Alone());

        [Test]
        public void SeedPuzzle() => Sections.SeedPuzzle(Alone());

        [Test]
        public void Mirrors() => Sections.Mirrors(Alone());

        [Test]
        public void GlassAndLetter() => Sections.GlassAndLetter(Alone());
    }
}
