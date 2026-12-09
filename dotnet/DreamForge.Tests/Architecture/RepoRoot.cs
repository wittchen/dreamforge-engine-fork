using System.IO;
using System.Runtime.CompilerServices;

namespace DreamForge.Tests.Architecture
{
    static class RepoRoot
    {
        /// <summary>
        /// The repository's top folder: the first folder above this source file that holds .git.
        /// Starts at the source file, not the test assembly, so builds with an artifacts path outside the repo work too.
        /// </summary>
        public static string Find([CallerFilePath] string sourceFile = "")
        {
            var dir = new DirectoryInfo(Path.GetDirectoryName(sourceFile)!);
            while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, ".git")) && !File.Exists(Path.Combine(dir.FullName, ".git")))
                dir = dir.Parent;
            return dir?.FullName ?? throw new DirectoryNotFoundException("repository root not found above " + sourceFile);
        }
    }
}
