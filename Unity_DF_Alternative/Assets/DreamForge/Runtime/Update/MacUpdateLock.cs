// SPDX-License-Identifier: GPL-3.0-only
// macOS: the lock on Velopack's package folder while an update downloads (VelopackUpdater, docs/distribution.md, "Updates in
// the engine"). No Unity and no Velopack in here, so the tests run it.
using System;
using System.IO;
using System.Runtime.InteropServices;
using DreamForge.Core;

namespace DreamForge.Update
{
    /// <summary>
    /// Velopack 1.2.161 locks the file ".velopack_lock" there itself, but gives its path to the system without the zero
    /// byte at the end (Util/LockFile.cs). Under Unity's Mono that goes wrong whenever the path's length is a multiple of 8,
    /// as with the home folder /Users/player (72 bytes): the download failed with "creat failed, errno: 92" (21.12.2026). This takes the
    /// same lock on the same file, so Velopack's updater still sees it, with the path passed as a string.
    /// </summary>
    [NotOriginal(NotOriginalKind.Addition, "updates of the engine itself; the original was sold on a disc")]
    public sealed class MacUpdateLock : IDisposable
    {
        public const string FileName = ".velopack_lock";
        const int ReadWrite = 0x2, CloseOnExec = 0x01000000, TryLock = 2;   // O_RDWR, O_CLOEXEC, F_TLOCK on macOS

        int file;

        /// <summary>Locks <paramref name="folder"/>, making it when it isn't there; throws when another process holds the lock.</summary>
        public MacUpdateLock(string folder)
        {
            string path = Path.Combine(Directory.CreateDirectory(folder).FullName, FileName);
            if (!File.Exists(path)) File.WriteAllBytes(path, Array.Empty<byte>());
            file = open(path, ReadWrite | CloseOnExec);
            if (file < 0) throw new IOException($"can't open the update lock (errno {Marshal.GetLastWin32Error()})");
            if (lockf(file, TryLock, 0) == 0) return;
            int error = Marshal.GetLastWin32Error();
            Dispose();
            throw new IOException($"another update is running (errno {error})");
        }

        public void Dispose()
        {
            if (file >= 0) close(file);   // closing the file gives the lock back
            file = -1;
        }

        [DllImport("libc", SetLastError = true)] static extern int open([MarshalAs(UnmanagedType.LPStr)] string path, int flags);
        [DllImport("libc", SetLastError = true)] static extern int lockf(int file, int command, long length);
        [DllImport("libc")] static extern int close(int file);
    }
}
