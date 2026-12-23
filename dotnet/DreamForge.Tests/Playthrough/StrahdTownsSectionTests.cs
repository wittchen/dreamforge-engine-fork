// SPDX-License-Identifier: GPL-3.0-only
// The sections of SectionsTowns that the playthrough (StrahdPlaythroughTests) doesn't go through, each alone from the
// quick start: what it needs from the sections before it is set on the state (StrahdPlayer.Needs), the rest is played.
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

        [Test] public void RelicOfLevelE() => Alone(Sections.RelicOfLevelE);
        [Test] public void WithoutIrmgarde() => Alone(Sections.WithoutIrmgarde);
        [Test] public void VelikaAtOnce() => Alone(Sections.VelikaAtOnce);
    }
}
