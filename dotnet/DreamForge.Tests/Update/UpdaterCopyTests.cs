// SPDX-License-Identifier: GPL-3.0-only
// Where Velopack's Linux updater is copied before an update (Runtime/Update/UpdaterCopy.cs).
using System;
using System.IO;
using DreamForge.Update;
using NUnit.Framework;

namespace DreamForge.Tests.Update
{
    public class UpdaterCopyTests
    {
        /// <summary>
        /// The copy keeps the AppImage's layout: it lies in a folder ending in usr/bin, with the package's sq.version beside
        /// it. Without either, Velopack's updater can't find its app and the update stops after the program has quit, with
        /// no word on the screen (thor, 21.12.2026).
        /// </summary>
        [Test]
        public void CopiesTheUpdaterIntoUsrBinWithItsManifest()
        {
            string root = Path.Combine(Path.GetTempPath(), "dreamforge-updater-" + Guid.NewGuid().ToString("N"));
            try
            {
                string mount = Path.Combine(root, "mount", "usr", "bin");
                Directory.CreateDirectory(mount);
                File.WriteAllText(Path.Combine(mount, "UpdateNix"), "updater");
                File.WriteAllText(Path.Combine(mount, UpdaterCopy.Manifest), "<version>0.1.0</version>");

                string folder = UpdaterCopy.Folder(null, Path.Combine(root, "home"));
                Assert.That(folder, Is.EqualTo(Path.Combine(root, "home", ".cache", "DreamForge", "updater", "usr", "bin")));
                Assert.That(UpdaterCopy.Folder(Path.Combine(root, "cache"), "/unused"), Does.StartWith(Path.Combine(root, "cache")), "$XDG_CACHE_HOME first");

                string copy = UpdaterCopy.Make(Path.Combine(mount, "UpdateNix"), folder);
                Assert.That(copy.Replace('\\', '/'), Does.Contain("/usr/bin/UpdateNix"));
                Assert.That(File.ReadAllText(copy), Is.EqualTo("updater"));
                string manifest = Path.Combine(Path.GetDirectoryName(copy), UpdaterCopy.Manifest);
                Assert.That(File.Exists(manifest), Is.True, "sq.version beside the copy");
                Assert.That(File.ReadAllText(manifest), Does.Contain("0.1.0"));
            }
            finally
            {
                if (Directory.Exists(root)) Directory.Delete(root, true);
            }
        }
    }
}
