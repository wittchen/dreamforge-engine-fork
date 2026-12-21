// SPDX-License-Identifier: GPL-3.0-only
// Where Velopack's Linux updater is copied before an update, and the copy (VelopackUpdater.AppImageLocator,
// docs/distribution.md, "Updates in the engine"). No Unity and no Velopack in here, so the tests run it.
using System.IO;
using DreamForge.Core;

namespace DreamForge.Update
{
    [NotOriginal(NotOriginalKind.Addition, "updates of the engine itself; the original was sold on a disc")]
    public static class UpdaterCopy
    {
        /// <summary>Velopack's manifest of the installed package, which the updater reads beside itself.</summary>
        public const string Manifest = "sq.version";

        /// <summary>
        /// The copy's folder: $XDG_CACHE_HOME (<paramref name="cacheHome"/>, else ~/.cache under <paramref name="home"/>)
        /// /DreamForge/updater/usr/bin. Not /tmp, which may forbid running programs. It ends in usr/bin because the updater
        /// finds its app from its own path, as in the AppImage, and refuses a path without "/usr/bin/" (thor, 21.12.2026:
        /// "Could not locate '/usr/bin/' in executable path").
        /// </summary>
        public static string Folder(string cacheHome, string home) =>
            Path.Combine(string.IsNullOrEmpty(cacheHome) ? Path.Combine(home, ".cache") : cacheHome, "DreamForge", "updater", "usr", "bin");

        /// <summary>Copies <paramref name="updater"/> and the <see cref="Manifest"/> beside it into <paramref name="folder"/>; returns the copy's path.</summary>
        public static string Make(string updater, string folder)
        {
            Directory.CreateDirectory(folder);
            string to = Path.Combine(folder, Path.GetFileName(updater));
            File.Copy(updater, to, true);
            File.Copy(Path.Combine(Path.GetDirectoryName(updater), Manifest), Path.Combine(folder, Manifest), true);
            return to;
        }
    }
}
