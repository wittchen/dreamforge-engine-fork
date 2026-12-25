// SPDX-License-Identifier: GPL-3.0-only
// The German of a game that never came out in German: the engine's own sentences and the single words of its screens.
using System.Collections.Generic;
using System.Linq;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    /// <summary>
    /// What a game says in German while the program does (ProgramText): <see cref="ScreenArt.Phrases"/> and
    /// <see cref="ScreenArt.Words"/>, as the fonts want them (<see cref="GameFont.Coded"/>).
    /// </summary>
    [NotOriginal(NotOriginalKind.Addition, "Thomas, 25.12.2026: Menzoberranzan and Stone Prophet in German; the originals are English only")]
    public sealed class GermanText
    {
        /// <summary>The engine's own sentences, by the English ones in its tables.</summary>
        public readonly IReadOnlyDictionary<string, string> Sentences;
        /// <summary>Words of the game's strings by their number (classes, scores, effects); a word that is not here stays as the game has it.</summary>
        public readonly IReadOnlyDictionary<int, string> Words;

        /// <summary>The words that are part of the game's pictures; a picture that is not here keeps its English one.</summary>
        public IReadOnlyList<PaintedWord> Painted;

        /// <param name="words">Rows of words, each with the number of its first.</param>
        public GermanText(IEnumerable<KeyValuePair<string, string>> sentences, params (int First, string[] Words)[] words)
        {
            Sentences = sentences.ToDictionary(p => p.Key, p => GameFont.Coded(p.Value));
            Words = words.SelectMany(row => row.Words.Select((word, k) => (Number: row.First + k, Word: word))).ToDictionary(w => w.Number, w => GameFont.Coded(w.Word));
        }
    }
}
