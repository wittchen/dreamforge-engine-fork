// SPDX-License-Identifier: GPL-3.0-only
// The playthrough's sections of SectionsTowns, each alone from the quick start: what it needs from the sections before it
// is set on the state (StrahdPlayer.Needs), the rest is played. One after another in one world: StrahdPlaythroughTests.
using System;
using NUnit.Framework;

namespace DreamForge.Tests.Playthrough
{
    public class StrahdTownsSectionTests
    {
        static void Alone(Action<StrahdPlayer> section)
        {
            var p = StrahdPlayer.QuickStart();
            p.Alone = true;
            section(p);
        }

        [Test] public void IrmgardeJoins() => Alone(Sections.IrmgardeJoins);
        [Test] public void SecondVillage() => Alone(Sections.SecondVillage);
        [Test] public void House14Asks() => Alone(Sections.House14Asks);
        [Test] public void Mansion() => Alone(Sections.Mansion);
        [Test] public void FilmSevenOpensLevelB() => Alone(Sections.FilmSevenOpensLevelB);
        [Test] public void Level9Relic() => Alone(Sections.Level9Relic);
        [Test] public void CompanionsFoundAgain() => Alone(Sections.CompanionsFoundAgain);
        [Test] public void TownCompanions() => Alone(Sections.TownCompanions);
        [Test] public void TownTalk() => Alone(Sections.TownTalk);
        [Test] public void TownRelic() => Alone(Sections.TownRelic);
        [Test] public void TheWallOpens() => Alone(Sections.TheWallOpens);
        [Test] public void FifteenPieces() => Alone(Sections.FifteenPieces);
        [Test] public void PiecesPaid() => Alone(Sections.PiecesPaid);
        [Test] public void RelicOfLevelE() => Alone(Sections.RelicOfLevelE);
        [Test] public void WithoutIrmgarde() => Alone(Sections.WithoutIrmgarde);
        [Test] public void VelikaAtOnce() => Alone(Sections.VelikaAtOnce);
    }
}
