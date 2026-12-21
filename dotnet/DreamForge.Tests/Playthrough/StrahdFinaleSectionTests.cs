// SPDX-License-Identifier: GPL-3.0-only
// The last sections of the playthrough (SectionsFinale), each run alone from the quick start with what it needs set on
// the state.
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
        public void StrahdReturnsAndFalls() => Sections.StrahdReturnsAndFalls(Alone());

        [Test]
        public void ThePartyWalksThroughAnIllusionWall() => Sections.ThroughTheIllusion(Alone());

        [Test]
        public void TheFogHidesTheFiguresFarAhead() => Sections.TheFogHidesWhatIsFar(Alone());

        [Test]
        public void TheFinaleTakesThePartyToTheGate() => Sections.Finale(Alone());

        [Test]
        public void TheEndingPlaysItsFilmAndTheCreditsEndTheProgram() => Sections.Ending(Alone());

        [Test]
        public void WithoutTheLivingTheOtherFilmPlays() => Sections.EndingWithoutTheLiving(Alone());
    }
}
