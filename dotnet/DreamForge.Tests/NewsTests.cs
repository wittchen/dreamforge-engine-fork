// SPDX-License-Identifier: GPL-3.0-only
// The texts of the game list's page "What's new" (Runtime/Launcher/NewsPage.cs, which needs Unity and reads them only when the
// page opens): News.md and News.de.md.
using System.IO;
using System.Linq;
using DreamForge.Tests.Architecture;
using NUnit.Framework;

namespace DreamForge.Tests
{
    public class NewsTests
    {
        /// <summary>The version of each heading, "-" for each point; every heading has the date after ", " that the page asks for.</summary>
        static string[] Outline(string file) =>
            File.ReadAllLines(Path.Combine(RepoRoot.Find(), "Unity_DF_Alternative", "Assets", "DreamForge", "Runtime", "Launcher", "Resources", file))
                .Where(line => line.Trim().Length > 0)
                .Select(line =>
                {
                    if (line.StartsWith("- ")) return "-";
                    Assert.That(line, Does.Match("^## [^,]+, .+"), file);
                    string version = line.Substring(3, line.IndexOf(',') - 3);
                    return char.IsDigit(version[0]) ? version : "next";
                }).ToArray();

        /// <summary>A release written into one text only would be missing for the readers of the other, unnoticed.</summary>
        [Test]
        public void BothLanguagesHaveTheSameReleasesAndPoints() => Assert.That(Outline("News.de.md"), Is.EqualTo(Outline("News.md")));
    }
}
