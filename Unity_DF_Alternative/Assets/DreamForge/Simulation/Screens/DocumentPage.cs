// SPDX-License-Identifier: GPL-3.0-only
// A document read from the hand (revenloft-re src/game/items/use.c item_read_document): the picture over the whole
// screen with its caption, until a click.
using System.Collections.Generic;
using DreamForge.Core;

namespace DreamForge.Simulation
{
    public static class DocumentPage
    {
        /// <summary>
        /// Shows picture <paramref name="picture"/> with caption <paramref name="caption"/> placed by
        /// (<paramref name="textDx"/>, <paramref name="textDy"/>), music <paramref name="music"/> while it is read.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/items/use.c", "item_read_document")]
        [NotOriginal(NotOriginalKind.Placeholder, "the document page is not ported yet: nothing is shown")]
        public static IEnumerable<Request> Show(GameState g, int picture, int caption, int textDx, int textDy, int music) { yield break; }
    }
}
