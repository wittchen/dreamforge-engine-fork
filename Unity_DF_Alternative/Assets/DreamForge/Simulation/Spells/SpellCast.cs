// SPDX-License-Identifier: GPL-3.0-only
// Casting a spell (revenloft-re src/game/spells/cast.c, spell_cast): the one entry the spell panels, the scrolls and the
// wands call. Until its port lands this is a placeholder that casts nothing.
using System.Collections.Generic;
using DreamForge.Core;

namespace DreamForge.Simulation
{
    public static class SpellCast
    {
        /// <summary>spell_cast's results: cast (the copy is used up), failed (used up too), aborted (nothing used), cast without using a copy (Turn Undead without a target).</summary>
        public const int Cast = 1, Failed = 0, Aborted = -1, CastNotUsed = -2;

        /// <summary>
        /// Member <paramref name="member"/> casts spell <paramref name="spell"/> (a mage's number, or a priest's from
        /// <see cref="SpellTables.PriestBase"/>); <paramref name="result"/> gets <see cref="Cast"/>, <see cref="Failed"/>,
        /// <see cref="CastNotUsed"/> or anything else for aborted (the callers treat every other value as
        /// <see cref="Aborted"/>). A sequence: the cast waits for the target's click and draws its pictures.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/spells/cast.c", "spell_cast")]
        [NotOriginal(NotOriginalKind.Placeholder, "casting comes with its port: a placard says it is not built yet and the cast is aborted, so nothing is used up")]
        public static IEnumerable<Request> Spell(GameState g, int spell, int member, Out<int> result)
        {
            result.Value = Aborted;
            yield return Request.Call(Placard.Show(g, SpellBooks.Name(g, spell)));
        }
    }
}
