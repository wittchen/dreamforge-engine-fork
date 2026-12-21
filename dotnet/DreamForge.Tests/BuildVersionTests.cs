// SPDX-License-Identifier: GPL-3.0-only
// The version of a player build (Editor/BuildVersion.cs, called by PlayerBuild): -buildVersion before bundleVersion, and
// only semantic versions, which Velopack's packages need.
using DreamForge.Build;
using NUnit.Framework;

namespace DreamForge.Tests
{
    public class BuildVersionTests
    {
        /// <summary>The command line's version wins; without it the project's bundleVersion holds.</summary>
        [Test]
        public void TheCommandLineVersionBeatsBundleVersion()
        {
            Assert.That(BuildVersion.Choose("0.2.0", "0.1.0", out string problem), Is.EqualTo("0.2.0"));
            Assert.That(problem, Is.Null);
            Assert.That(BuildVersion.Choose(null, "0.1.0", out problem), Is.EqualTo("0.1.0"));
            Assert.That(BuildVersion.Choose("1.0.0-beta.2+odin", "0.1.0", out problem), Is.EqualTo("1.0.0-beta.2+odin"));
        }

        /// <summary>No build under a version Velopack would refuse; the reason names where the version came from.</summary>
        [TestCase("1.0")]
        [TestCase("v1.0.0")]
        [TestCase("01.0.0")]
        [TestCase("1.0.0-")]
        [TestCase("")]
        [TestCase("1.0.0\n")]          // .NET's $ would let a final line break through
        [TestCase("\uff11.0.0")]       // .NET's \d would take a full-width digit
        public void AVersionThatIsNotSemanticStopsTheBuild(string given)
        {
            Assert.That(BuildVersion.Choose(given, "0.1.0", out string problem), Is.Null);
            Assert.That(problem, Does.Contain(BuildVersion.Option));
            Assert.That(BuildVersion.Choose(null, given, out problem), Is.Null);
            Assert.That(problem, Does.Contain("bundleVersion"));
        }
    }
}
