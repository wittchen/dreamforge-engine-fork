// SPDX-License-Identifier: GPL-3.0-only
// The sentences an original keeps in its program, read from the player's own copy of an edition in another language:
// the engine's tables hold the English ones, a list per program says where each stands in the other edition's file.
using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace DreamForge.Formats
{
    /// <summary>One sentence: the English one as the engine's tables hold it, and where the other edition's stands in its program file; a sentence round a name in two parts has a second place.</summary>
    public readonly struct ProgramPhrase
    {
        public readonly string English;
        public readonly int At, SecondPart;
        public ProgramPhrase(string english, int at, int secondPart = 0) => (English, At, SecondPart) = (english, at, secondPart);
    }

    /// <summary>The sentences of one program file of an edition; the places hold for the file with <see cref="Sha256"/> only.</summary>
    public sealed class ProgramPhrases
    {
        public string File, Sha256;
        public ProgramPhrase[] Phrases;

        /// <summary>
        /// Adds the edition's sentences to <paramref name="into"/> by the English ones, as the engine formats them: the
        /// program's %s and %d as {0}, {1} in their order, a name the program writes before the sentence as {0}. False, and
        /// nothing added, when <paramref name="program"/> is another file.
        /// </summary>
        public bool Read(byte[] program, Dictionary<string, string> into)
        {
            if (program == null) return false;
            using (var sha = System.Security.Cryptography.SHA256.Create())
                if (BitConverter.ToString(sha.ComputeHash(program)).Replace("-", "").ToLowerInvariant() != Sha256) return false;
            foreach (var p in Phrases)
            {
                int n = 0;
                string Part(int at) => Regex.Replace(Text(program, at), "%[sd]", _ => "{" + n++ + "}");
                string s = Part(p.At);
                if (p.SecondPart != 0) s += "{" + n++ + "}" + Part(p.SecondPart);
                if (n == 0 && p.English.StartsWith("{0}", StringComparison.Ordinal)) s = "{0}" + s;
                into[p.English] = s;
            }
            return true;
        }

        // The zero-ended string at an offset, each byte the character of its number, as TextFile reads the game's strings.
        static string Text(byte[] d, int at)
        {
            int end = Array.IndexOf(d, (byte)0, at);
            return Encoding.GetEncoding(28591).GetString(d, at, end - at);
        }
    }
}
