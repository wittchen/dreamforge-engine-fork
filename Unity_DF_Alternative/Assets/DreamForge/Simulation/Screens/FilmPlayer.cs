// SPDX-License-Identifier: GPL-3.0-only
// A film played from its file (CINEnn.ANM, Formats/AnmFile.cs) on the whole-screen layer: the original's cine_play_frames
// with the opening and closing of cine_begin and cine_end that are the film's own (revenloft-re src/engine/cine/player.c).
// The music's frame around a film, the choice of the film and its story effect stay with the caller (StrahdStory.PlayScene).
using System.Collections.Generic;
using DreamForge.Core;

namespace DreamForge.Simulation
{
    /// <summary>How a film went, for its caller.</summary>
    public enum FilmResult
    {
        /// <summary>No film ran (no film source, no file): the caller shows its placard instead.</summary>
        None = 0,
        /// <summary>The film ran to its last frame.</summary>
        Played = 1,
        /// <summary>Esc ended the film (cine_play's 1).</summary>
        Aborted = 2,
    }

    public static class FilmPlayer
    {
        /// <summary>
        /// Plays film <paramref name="film"/> (the file's number, the caller's choice already made) from
        /// <see cref="GameState.FilmSource"/> and says in <paramref name="result"/> whether it ran and whether Esc ended it.
        /// </summary>
        [NotOriginal(NotOriginalKind.Placeholder, "the player of the films comes with the stage \"films and credits\", area 2; until then no film runs and the caller shows its placard")]
        public static IEnumerable<Request> Play(GameState g, int film, Out<FilmResult> result)
        {
            result.Value = FilmResult.None;
            yield break;
        }
    }
}
