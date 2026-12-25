// SPDX-License-Identifier: GPL-3.0-only
// The cures (revenloft-re src/game/spells/cast.c, spell_apply_cure): healing, raising the dead, the ailments cleared. The
// spells cast on a member, the rest's healing and the ointment end here. The spell numbers are the game's (GameState.Spells).
using DreamForge.Core;

namespace DreamForge.Simulation
{
    public static class SpellCures
    {
        /// <summary>The cure of a healing potion and of the ointment (spell_apply_cure's -1).</summary>
        public const int Potion = -1;
        /// <summary>The effect bit after which the next cure of wounds heals its maximum (EFFECT_MAX_CURE, bit 15).</summary>
        public const int MaxCureEffect = 0x8000;
        /// <summary>The status bits Heal keeps: 0x40, 0x80 (a companion), 0x100 (possessed).</summary>
        const int HealKeeps = 0x1c0;
        // The ability index of constitution (revenloft-re include/codes.h ABIL_CON).
        const int AbilityCon = 2;

        /// <summary>
        /// Spell <paramref name="spell"/> cast by member <paramref name="caster"/> cures member <paramref name="target"/>.
        /// <see cref="Potion"/>: 1d4 + 8 hit points, poison and disease cleared (<see cref="ItemTables.OintmentCures"/>). Raise dead: only a dead member who is not
        /// gone and not an elf, refused when a level slot is 0, then while the current constitution is not 0 and less than
        /// 5 above the rolled one: 1 hit point, alive, one point of constitution less; a message each way. The cures of
        /// wounds: 1d8, 2d8 + 1, 3d8 + 3 hit points, or 8, 16, 27 when the caster has <see cref="MaxCureEffect"/> (used
        /// up). Heal: every ailment cleared, full hit points. The ailment cures clear theirs; lay on hands gives twice the
        /// caster's paladin level. Hit points never pass the maximum. Returns 0 when a raising was refused, else 1.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/spells/cast.c", "spell_apply_cure")]
        [OriginalBugKept("B044", "(a) as the original, the stage's plan of 18.12.2026: raising is refused when one of the three level slots is 0; an empty class slot holds -1, so only a member a level drain killed (its level set to 0) cannot be raised", "src/game/spells/cast.c:422")]
        [OriginalBugKept("B044", "(b) Thomas, 18.12.2026: kept - the test 'current constitution minus rolled constitution below 5' holds while the current one sinks, so a member can be raised until the constitution reaches 0", "src/game/spells/cast.c:426")]
        [OriginalBugKept("B044", "(c) Thomas, 18.12.2026: kept - Cure Serious Wounds' maximum is 16 although 2d8 + 1 can roll 17", "src/game/spells/cast.c:455-456")]
        [NotOriginal(NotOriginalKind.Placeholder, "the portraits marked for redrawing (pnl->portrait_dirty) are the presentation's: it draws the party strip from the state")]
        public static int ApplyCure(GameState g, int spell, int target, int caster)
        {
            var t = g.Spells;
            var pm = g.Party[target];
            int result = 1;
            if (t.Cures?.Invoke(g, spell, target, caster) is int own) return own;
            if (spell == Potion)
            {
                pm.Status &= ~g.Items.OintmentCures(pm);
                pm.HitPoints += Dice.Roll(g.Random, 1, 4, 0, 8);
                Cap(pm);
            }
            else if (spell == t.RaiseDead)
            {
                if ((pm.Status & CombatRules.StatusDead) == 0)
                {
                    result = 0;
                    g.PostMessage(string.Format(g.Phrase(t.StillAlive), pm.Name));
                }
                else if ((pm.Status & ItemRules.StatusGone) != 0) { }
                else if (pm.Race != PartyMotion.RaceElf)
                {
                    if (pm.Levels[0] == 0 || pm.Levels[1] == 0 || pm.Levels[2] == 0)
                    {
                        g.PostMessage(string.Format(g.Phrase(t.NotResurrectable), pm.Name));
                        result = 0;
                    }
                    else if (pm.Ability[AbilityCon] != 0 && pm.Ability[AbilityCon] - pm.BaseAbility[AbilityCon] < 5)
                    {
                        pm.HitPoints = 1;
                        pm.Status &= ~CombatRules.StatusDead;
                        pm.Ability[AbilityCon] = (pm.Ability[AbilityCon] - 1) & 0xff;
                        result = 1;
                        g.PostMessage(string.Format(g.Phrase(t.Resurrected), pm.Name));
                    }
                    else
                    {
                        result = 0;
                        g.PostMessage(string.Format(g.Phrase(t.NotResurrectable), pm.Name));
                    }
                }
                else
                {
                    g.PostMessage(g.Phrase(t.NoResurrectElf));
                    result = 0;
                }
            }
            else if (spell == t.CureLight) Wounds(g, pm, g.Party[caster], Dice.Roll(g.Random, 1, 8, 0, 0), 8);
            else if (spell == t.CureSerious) Wounds(g, pm, g.Party[caster], Dice.Roll(g.Random, 2, 8, 0, 1), t.CureSeriousMost);
            else if (spell == t.CureCritical) Wounds(g, pm, g.Party[caster], Dice.Roll(g.Random, 3, 8, 0, 3), 0x1b);
            else if (spell == t.Heal)
            {
                pm.Status &= HealKeeps;
                pm.HitPoints = pm.MaxHitPoints;
            }
            else if (spell == t.NeutralizePoison) pm.Status &= ~CombatRules.StatusPoisoned;
            else if (spell == t.CureDisease) pm.Status &= ~CombatRules.StatusDiseased;
            else if (spell == t.RemoveParalysis)
            {
                pm.Status &= ~CombatRules.StatusParalysed;
                pm.ParalysedUntil = 0;
            }
            else if (spell == t.LayOnHands)
            {
                pm.HitPoints += CombatRules.ClassLevel(g, ItemRules.ClassPaladin, caster) * 2;
                Cap(pm);
            }
            return result;
        }

        // A cure of wounds: the rolled amount, or the maximum when the caster has the bonus (which is used up); never past the maximum.
        static void Wounds(GameState g, Formats.Character pm, Formats.Character pc, int amount, int max)
        {
            if ((pc.Effects & MaxCureEffect) != 0)
            {
                pc.Effects &= ~MaxCureEffect;
                amount = max;
            }
            pm.HitPoints += amount;
            Cap(pm);
        }

        static void Cap(Formats.Character pm)
        {
            if (pm.HitPoints > pm.MaxHitPoints) pm.HitPoints = pm.MaxHitPoints;
        }
    }
}
