// SPDX-License-Identifier: GPL-3.0-only
// The licence notices a player build carries: NOTICE and the folder LICENSES from the repository root, put where a
// player finds them in the built app (BSD-3-Clause of ymfm and the MIT licence of revenloft-re ask for the notice with a
// program passed on in binary form). No Unity in here, so the tests run it.
using System.Collections.Generic;
using System.IO;

namespace DreamForge.Build
{
    /// <summary>Copies NOTICE and LICENSES into a player build (PlayerBuild.Build).</summary>
    public static class BuildLicences
    {
        /// <summary>The file and the folder copied, as named at the repository root.</summary>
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
        /// Copies NOTICE and every file of LICENSES from <paramref name="repositoryRoot"/> into <paramref name="destination"/>
        /// (LICENSES as a folder there), overwriting older copies. Returns the copied paths relative to the destination;
        /// throws when NOTICE or LICENSES is missing, so a build never goes out without them unnoticed.
        /// </summary>
        public static List<string> Copy(string repositoryRoot, string destination)
        {
            string notice = Path.Combine(repositoryRoot, NoticeFile);
            string licences = Path.Combine(repositoryRoot, LicencesFolder);
            if (!File.Exists(notice))
                throw new FileNotFoundException("the licence notice is missing", notice);
            if (!Directory.Exists(licences))
                throw new DirectoryNotFoundException($"the licence folder is missing: {licences}");

            var copied = new List<string>();
            Directory.CreateDirectory(destination);
            File.Copy(notice, Path.Combine(destination, NoticeFile), true);
            copied.Add(NoticeFile);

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
