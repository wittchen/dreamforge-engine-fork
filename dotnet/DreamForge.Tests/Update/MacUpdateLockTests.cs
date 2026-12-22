// SPDX-License-Identifier: GPL-3.0-only
// macOS: the lock an update takes on Velopack's package folder (Runtime/Update/MacUpdateLock.cs).
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using DreamForge.Update;
using NUnit.Framework;

namespace DreamForge.Tests.Update
{
    public class MacUpdateLockTests
    {
        /// <summary>
        /// Whatever the length of the path, the lock lies on the file Velopack's updater looks at, another process can't
        /// take it meanwhile, and it is free afterwards. Velopack's own lock fails on every eighth length, and the update
        /// with it.
        /// </summary>
        [Test]
        public void LocksVelopacksFileForEveryPathLength()
        {
            if (!OperatingSystem.IsMacOS()) Assert.Ignore("macOS only");
            string root = Path.Combine(Path.GetTempPath(), "dreamforge-lock-" + Guid.NewGuid().ToString("N"));
            try
            {
                foreach (int more in Enumerable.Range(1, 8))
                {
                    string folder = Path.Combine(root, new string('ü', more) + new string('x', more % 2));
                    string file = Path.Combine(folder, ".velopack_lock");
                    using (new MacUpdateLock(folder))
                    {
                        Assert.That(Directory.GetFileSystemEntries(folder), Is.EqualTo(new[] { file }), "only Velopack's file");
                        Assert.That(OtherProcessLocks(file), Is.False, "held");
                    }
                    Assert.That(OtherProcessLocks(file), Is.True, "given back");
                }
            }
            finally
            {
                if (Directory.Exists(root)) Directory.Delete(root, true);
            }
        }

        /// <summary>lockf keeps other processes out, not this one, so another process has to ask.</summary>
        static bool OtherProcessLocks(string file)
        {
            var start = new ProcessStartInfo("/usr/bin/python3") { UseShellExecute = false, RedirectStandardError = true };
            foreach (string a in new[] { "-I", "-c", "import fcntl, sys\ntry: fcntl.lockf(open(sys.argv[1], 'r+'), fcntl.LOCK_EX | fcntl.LOCK_NB)\nexcept OSError: sys.exit(7)", file })
                start.ArgumentList.Add(a);
            using var other = Process.Start(start);
            string said = other.StandardError.ReadToEnd();
            other.WaitForExit();
            Assert.That(other.ExitCode, Is.EqualTo(0).Or.EqualTo(7), said);
            return other.ExitCode == 0;
        }
    }
}
