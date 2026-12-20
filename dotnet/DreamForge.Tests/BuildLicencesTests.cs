// SPDX-License-Identifier: GPL-3.0-only
// The licence notices in a player build (Editor/BuildLicences.cs, called by PlayerBuild): where they go and that NOTICE
// and every file of LICENSES arrive unchanged. The copy goes to a temporary folder, not into a build.
using System;
using System.IO;
using DreamForge.Build;
using DreamForge.Tests.Architecture;
using NUnit.Framework;

namespace DreamForge.Tests
{
    public class BuildLicencesTests
    {
        /// <summary>A macOS app gets them in Contents/Resources, a Linux build next to its executable.</summary>
        [Test]
        public void TheNoticesGoIntoTheAppsResourcesOrNextToTheExecutable()
        {
            string root = Path.Combine(Path.GetTempPath(), "dfbuild");
            Assert.That(BuildLicences.Destination(Path.Combine(root, "macOS", "DreamForge.app")),
                Is.EqualTo(Path.Combine(root, "macOS", "DreamForge.app", "Contents", "Resources")));
            Assert.That(BuildLicences.Destination(Path.Combine(root, "Linux64", "DreamForge.x86_64")),
                Is.EqualTo(Path.Combine(root, "Linux64")));
        }

        /// <summary>NOTICE and every licence text of the repository arrive byte for byte, ymfm's among them.</summary>
        [Test]
        public void NoticeAndEveryLicenceArriveUnchanged()
        {
            string repo = RepoRoot.Find();
            string dest = Path.Combine(Path.GetTempPath(), "dreamforge-licences-" + Guid.NewGuid().ToString("N"), "Contents", "Resources");
            try
            {
                var copied = BuildLicences.Copy(repo, dest);
                var licences = Directory.GetFiles(Path.Combine(repo, "LICENSES"));
                Assert.That(copied, Has.Count.EqualTo(1 + licences.Length));
                Assert.That(copied, Does.Contain("LICENSES/ymfm.txt"));
                Assert.That(File.ReadAllBytes(Path.Combine(dest, "NOTICE")), Is.EqualTo(File.ReadAllBytes(Path.Combine(repo, "NOTICE"))));
                foreach (string file in licences)
                    Assert.That(File.ReadAllBytes(Path.Combine(dest, "LICENSES", Path.GetFileName(file))), Is.EqualTo(File.ReadAllBytes(file)), file);
            }
            finally
            {
                Directory.Delete(Path.GetDirectoryName(Path.GetDirectoryName(dest)), true);
            }
        }

        /// <summary>Without NOTICE the copy fails, so PlayerBuild reports the build as failed instead of passing it on without.</summary>
        [Test]
        public void AMissingNoticeFailsTheCopy()
        {
            string empty = Path.Combine(Path.GetTempPath(), "dreamforge-licences-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path.Combine(empty, "LICENSES"));
            try
            {
                Assert.Throws<FileNotFoundException>(() => BuildLicences.Copy(empty, Path.Combine(empty, "out")));
            }
            finally
            {
                Directory.Delete(empty, true);
            }
        }
    }
}
