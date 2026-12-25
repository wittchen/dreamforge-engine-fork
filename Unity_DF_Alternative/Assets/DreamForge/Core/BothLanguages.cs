// SPDX-License-Identifier: GPL-3.0-only
// A sentence of the program in both its languages, for messages that are made in one place and shown in another.
namespace DreamForge.Core
{
    /// <summary>
    /// A message in English and German. The screen picks one when it draws (ProgramText.In), so a message that stands there
    /// changes with the language; put into a log line it is the English one.
    /// </summary>
    [NotOriginal(NotOriginalKind.Addition, "the program's own texts in two languages; the original's are in the language of its edition")]
    public sealed class BothLanguages
    {
        public readonly string English, German;

        public BothLanguages(string english, string german)
        {
            English = english;
            German = german;
        }

        /// <summary>A text that is the same in both: a technical one, or one only the log gets.</summary>
        public static BothLanguages Same(string text) => new BothLanguages(text, text);

        /// <summary>The English text, for the log.</summary>
        public override string ToString() => English;
    }
}
