// SPDX-License-Identifier: GPL-3.0-only
// The licence texts a player build carries: LICENSE, NOTICE and the folder LICENSES from the repository root, put where a
// player finds them in the built app (the GPL asks for its text with every copy passed on, BSD-3-Clause of ymfm and the
// MIT licence of revenloft-re for their notices with a program in binary form). No Unity in here.
using System.Collections.Generic;
using System.IO;

namespace DreamForge.Build
{
    /// <summary>Copies LICENSE, NOTICE and LICENSES into a player build (PlayerBuild.Build).</summary>
    public static class BuildLicences
    {
        /// <summary>The files and the folder copied, as named at the repository root.</summary>
        public const string LicenceFile = "LICENSE";
        public const string NoticeFile = "NOTICE";
        public const string LicencesFolder = "LICENSES";

        /// <summary>
        /// Where the notices go in a build: in a macOS app bundle (<paramref name="output"/> ending in .app) its
        /// Contents/Resources folder; otherwise the folder of the executable <paramref name="output"/> names.
        /// </summary>
        public static string Destination(string output)
        {
            string full = Path.GetFullPath(output);
            if (full.EndsWith(".app"))
                return Path.Combine(full, "Contents", "Resources");
            return Path.GetDirectoryName(full);
        }

        /// <summary>
        /// Copies LICENSE, NOTICE and every file of LICENSES from <paramref name="repositoryRoot"/> into
        /// <paramref name="destination"/> (LICENSES as a folder there), overwriting older copies. Returns the
        /// copied paths relative to the destination; throws when one of the three is missing, so a build never goes out
        /// without them unnoticed.
        /// </summary>
        public static List<string> Copy(string repositoryRoot, string destination)
        {
            string licences = Path.Combine(repositoryRoot, LicencesFolder);
            foreach (string name in new[] { LicenceFile, NoticeFile })
                if (!File.Exists(Path.Combine(repositoryRoot, name)))
                    throw new FileNotFoundException("a licence text is missing", Path.Combine(repositoryRoot, name));
            if (!Directory.Exists(licences))
                throw new DirectoryNotFoundException($"the licence folder is missing: {licences}");

            var copied = new List<string>();
            Directory.CreateDirectory(destination);
            foreach (string name in new[] { LicenceFile, NoticeFile })
            {
                File.Copy(Path.Combine(repositoryRoot, name), Path.Combine(destination, name), true);
                copied.Add(name);
            }

            string target = Path.Combine(destination, LicencesFolder);
            Directory.CreateDirectory(target);
            var files = Directory.GetFiles(licences);
            System.Array.Sort(files, System.StringComparer.Ordinal);
            foreach (string file in files)
            {
                string name = Path.GetFileName(file);
                File.Copy(file, Path.Combine(target, name), true);
                copied.Add(LicencesFolder + "/" + name);
            }
            return copied;
        }
    }
}
