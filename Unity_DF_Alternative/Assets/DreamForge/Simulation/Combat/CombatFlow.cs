// SPDX-License-Identifier: GPL-3.0-only
// The sequences of combat, the UI halves of the rules in CombatRules (revenloft-re src/game/combat/combat.c): damage to a
// member and to a figure with their sounds, messages and consequences, the whole party down and the defeat. They are
// sequences because a death can draw frames and wait (the defeat, a figure that rises again, Strahd's death scripts);
// call them with yield return Request.Call(...) (docs/architecture.md, "Control flow").
using System;
using System.Collections.Generic;

namespace DreamForge.Simulation
{
    public static class CombatFlow
    {
        /// <summary>
        /// Member <paramref name="member"/> takes <paramref name="damage"/> points (combat_damage_member): absorbed at the
        /// game clock's time; a member who dies has its magic dispelled and the game's story of the death; when the whole
        /// party is down the defeat follows.
        /// </summary>
        public static IEnumerable<Request> DamageMember(GameState g, int member, int damage) => throw new NotImplementedException("scaffold: combat sequences");

        /// <summary>
        /// Figure <paramref name="index"/> of the level takes <paramref name="damage"/> (combat_damage_monster);
        /// <paramref name="mode"/> 1 for a thrown item or an arrow, 0 otherwise (the figure's hit reaction:
        /// <see cref="CombatRules.TakeDamage"/> with fromParty = mode 0).
        /// </summary>
        public static IEnumerable<Request> DamageMonster(GameState g, int index, int damage, int mode) => throw new NotImplementedException("scaffold: combat sequences");
    }
}
