// SPDX-License-Identifier: GPL-3.0-only
// The members' ailments and timed effects as time passes (revenloft-re src/game/party/party.c, src/game/spells/cast.c):
// poison and disease every half hour, the effects of spells and of spells in hand that run out, drained strength coming
// back, and Dispel Magic, which a member's death runs. The spells start the effects (Simulation/Spells).
using System;
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Formats;

namespace DreamForge.Simulation
{
    public static class MemberEffects
    {
        /// <summary>The effects whose end undoes something (revenloft-re include/codes.h, cast.c:61-117): the mage's and the priest's light, Stoneskin, the second absorption pool, strength, dexterity, the detections, the party-wide effect, giant strength.</summary>
        public const int EffectLight = 1, EffectStoneskin = 6, EffectPriestLight = 10, EffectAbsorb = 11, EffectStrength = 12, EffectDexterity = 13,
                         EffectSeeIllusions = 17, EffectDetectUndead = 18, EffectDetectMagic = 20, EffectPartyWide = 21, EffectGiantStrength = 23,
                         EffectDetectEnemies = 25;
        /// <summary>Effect bit 16: poison works only every fourth step (EFFECT_SLOW_POISON).</summary>
        public const int EffectSlowPoison = 0x00010000;
        /// <summary>The bit effect 21's end clears on all four members.</summary>
        public const int PartyWideBit = 0x00200000;
        /// <summary>The damage of poison and of disease per step.</summary>
        public const int PoisonDamage = 1, DiseaseDamage = 3;
        const int StatusGone = 0x8000;

        /// <summary>
        /// The half-hourly step of the ailments at phase <paramref name="tick"/> (0 to 3): every member neither dead nor gone
        /// takes 1 point when poisoned and 3 when diseased, each with its line; a member with Slow Poison takes nothing at all
        /// unless the phase is 0, neither poison nor disease (<see cref="CombatTables.SlowPoisonSlowsDisease"/>; in M and P only the poison
        /// waits, and in M some effects stop it, <see cref="CombatTables.PoisonWards"/>)
        /// (<see cref="CombatTables.PoisonFeels"/>, <see cref="CombatTables.DiseaseFeels"/>). A sequence: the damage can end
        /// the game (<see cref="CombatFlow.DamageMember"/>).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/party/party.c", "party_poison_disease_tick")]
        [PortedFrom("menzo-code2", "0x00030cf4")]
        [OriginalBug("B079", "a slow-poisoned member off its phase ended the whole step (return), so the members after it took nothing",
                     "the step goes on with the next member (continue); that member's poison and disease wait for the phase", "src/game/party/party.c:131")]
        [NotOriginal(NotOriginalKind.Addition, "a party slot without a member (no save read) is skipped, as in GameClock.AdvanceTime; the original always has its four records")]
        public static IEnumerable<Request> PoisonDiseaseTick(GameState g, int tick)
        {
            for (int i = 0; i < GameState.PartySize; i++)
            {
                var p = g.Party[i];
                if (p == null) continue;
                if ((p.Status & (StatusGone | CombatRules.StatusDead)) != 0) continue;
                bool slowed = (p.Effects & EffectSlowPoison) != 0 && tick % 4 != 0;
                if ((p.Status & CombatRules.StatusPoisoned) != 0 && slowed && g.Combat.SlowPoisonSlowsDisease) continue;   // B079: the original returned
                if ((p.Status & CombatRules.StatusPoisoned) != 0 && !slowed && !System.Array.Exists(g.Combat.PoisonWards, p.HasEffect))
                {
                    yield return Request.Call(CombatFlow.DamageMember(g, i, PoisonDamage));
                    g.PostMessage(string.Format(g.Combat.PoisonFeels, p.Name));
                }
                if ((p.Status & CombatRules.StatusDiseased) != 0)
                {
                    yield return Request.Call(CombatFlow.DamageMember(g, i, DiseaseDamage));
                    g.PostMessage(string.Format(g.Combat.DiseaseFeels, p.Name));
                }
            }
        }

        /// <summary>
        /// As game time passes, for every member neither dead nor gone: a paralysis that has an end (M) ends; the effects of spells in hand whose timers have run
        /// out end (the item leaves the hand, <see cref="SpellItemExpire"/>); a point of drained strength comes back when
        /// its time has come, and while the strength is still below the rolled one the next comes 2d4 times ten hours later;
        /// every timed effect whose end has passed ends (<see cref="EffectExpire"/>).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/spells/cast.c", "party_expire_effects")]
        [PortedFrom("menzo-code2", "0x00019798")]
        [PortedFrom("prophet-code2", "0x0001a2b4")]
        [OriginalBug("DF-E358", "drained strength came back until it equalled the rolled one: above it, by a potion or a spell, it grew on to 20 and stayed there",
                     "Thomas, 22.12.2026, for all three games: it returns up to the member's own strength, what a potion or spell adds not counted", "src/game/spells/cast.c, party_expire_effects")]
        [NotOriginal(NotOriginalKind.Placeholder, "the portraits marked for redrawing (pnl->portrait_dirty) are the presentation's: the presentation draws the party strip from the state (PlayScreen.Compose with the game state) and decides when")]
        [NotOriginal(NotOriginalKind.Addition, "a party slot without a member (no save read) is skipped, as in GameClock.AdvanceTime; the original always has its four records")]
        public static void ExpireEffects(GameState g)
        {
            int now = g.Clock.GameClock;
            for (int member = 0; member < GameState.PartySize; member++)
            {
                var c = g.Party[member];
                if (c == null) continue;
                if (c.Status >= CombatRules.StatusDead) continue;
                if (c.ParalysedUntil != 0 && c.ParalysedUntil <= now)
                {
                    c.ParalysedUntil = 0;
                    c.Status &= ~CombatRules.StatusParalysed;
                }
                if (c.CurseReturns != 0 && c.CurseReturns <= now)
                {
                    c.CurseReturns = 0;
                    c.Status |= CombatRules.StatusCursed;
                }
                if (c.ItemEffects != 0)
                    for (int effect = 0; effect < c.ItemTimer.Length; effect++)
                        if (c.ItemTimer[effect] != 0 && c.ItemTimer[effect] <= now)
                        {
                            c.ItemEffects ^= 1 << effect;
                            c.ItemTimer[effect] = 0;
                            SpellItemExpire(g, member, effect);
                        }
                if (c.StrengthDrainTick != 0 && c.StrengthDrainTick <= now && g.Items.StrengthStaysAway?.Invoke(c) != true)
                {
                    if (OwnStrength(g, member) < c.BaseAbility[PartyInventory.Strength]) StrengthReturns(g, member);
                    c.StrengthDrainTick = 0;
                    if (OwnStrength(g, member) < c.BaseAbility[PartyInventory.Strength])
                    {
                        int delay = Dice.Roll(g.Random, 2, 4, 0, 0) * CombatRules.TicksPerTenHours;
                        c.StrengthDrainTick = g.Clock.GameClock + delay;
                    }
                }
                if (c.Effects != 0 || c.Effects2 != 0)
                    for (int effect = 0; effect < c.EffectTimer.Length; effect++)
                        if (c.EffectTimer[effect] > 0 && c.EffectTimer[effect] <= now) EffectExpire(g, member, effect);
            }
        }

        /// <summary>Whether an effect works on anyone in the party; an empty place may hold what was left of a record.</summary>
        [NotOriginal(NotOriginalKind.Addition, "the original keeps a count for each such effect instead")]
        public static bool Works(GameState g, int effect) => Array.Exists(g.Party, c => c != null && (c.Status & StatusGone) == 0 && c.HasEffect(effect));

        /// <summary>
        /// Timed effect <paramref name="effect"/> (its bit number) of member <paramref name="member"/> ends: its bit is
        /// cleared, the game's line of an ended effect (<see cref="CombatTables.EffectWearsOff"/>, with the member's
        /// name and the effect's) is posted, its timer cleared, and what it did is
        /// undone: the light boost set again (effects 1, 10), the Stoneskin counter one lower (6), the second absorption pool emptied (11), the strength and
        /// dexterity boosts taken back (12, 13), the party's counters of see illusions, detect undead, detect magic and
        /// detect enemies lowered (17, 18, 20, 25), the party-wide bit cleared on all four (21), giant strength taken
        /// back (23). Strength never goes below <see cref="CombatRules.MinStrength"/> when a boost is taken back.
        /// Last the game hears of it (<see cref="IStoryHooks.EffectEnded"/>).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/spells/cast.c", "spell_effect_expire")]
        [PortedFrom("menzo-code2", "0x0001951c")]
        [OriginalBug("B1104", "taking back a strength boost or giant strength had no floor: a member drained meanwhile went below 0, and the unsigned byte became 255",
                     "the strength taken back stops at 1", "src/game/spells/cast.c:82, :111")]
        [OriginalBug("DF-E12", "the bit is toggled, not cleared, and party_expire_effects tests only the timer, so an effect whose bit was cleared early with its timer " +
                               "left running (Invisibility broken by any member's attack: party_break_invisibility clears the bit on all four and the timers run on) came back for good when the timer ran out",
                     "the bit is cleared: an effect ended early stays ended when its timer runs out (Thomas, 17.12.2026: fix)",
                     "src/game/spells/cast.c:63, :151")]
        [NotOriginal(NotOriginalKind.Placeholder, "the portraits marked for redrawing (pnl->portrait_dirty) are the presentation's: the presentation draws the party strip from the state (PlayScreen.Compose with the game state) and decides when")]
        public static void EffectExpire(GameState g, int member, int effect)
        {
            var c = g.Party[member];
            var t = g.Combat;
            if (t.KeepsEffect != null && t.KeepsEffect(c, effect)) return;
            Clear(c, effect);   // DF-E12: the original toggles
            string name = t.EffectNames >= 0 && g.Art != null ? g.Art.Text(t.EffectNames + effect) : "";
            g.PostMessage(string.Format(t.EffectWearsOff, c.Name, name));
            c.EffectTimer[effect] = 0;
            Count(g, effect, -1);
            switch (effect)
            {
                case EffectLight:
                case EffectPriestLight:
                    SkyClock.SetBoost(g, g.LightBoost);                  // shade_set_boost(g_light_boost)
                    break;
                case EffectStoneskin:
                    c.StoneskinCount = 0;          // DF-E22: every end clears the counter (the original took one off)
                    break;
                case EffectAbsorb:
                    c.AbsorbExtra = 0;
                    break;
                case EffectStrength:
                    TakeBackStrength(g, member, c.StrengthBoost);
                    break;
                case EffectDexterity:
                    c.Ability[PartyInventory.Dexterity] = (c.Ability[PartyInventory.Dexterity] - c.DexBoost) & 0xFF;   // an unsigned byte, as stored
                    break;
                case EffectPartyWide:
                    for (int k = 0; k < GameState.PartySize; k++) g.Party[k].Effects &= ~PartyWideBit;
                    break;
                case EffectGiantStrength:
                    TakeBackStrength(g, member, c.GiantStrengthSaved);
                    break;
            }
            g.Story?.EffectEnded(member, effect);
        }

        /// <summary>Effect <paramref name="effect"/> (its number, in either of the two words) is on for <paramref name="c"/>.</summary>
        public static void Set(Character c, int effect)
        {
            if (effect < Character.FirstWordEffects) c.Effects |= 1 << effect;
            else c.Effects2 |= 1 << effect - Character.FirstWordEffects;
        }

        /// <summary>Effect <paramref name="effect"/> is off for <paramref name="c"/>; its timer stays.</summary>
        public static void Clear(Character c, int effect)
        {
            if (effect < Character.FirstWordEffects) c.Effects &= ~(1 << effect);
            else c.Effects2 &= ~(1 << effect - Character.FirstWordEffects);
        }

        /// <summary>One more or less of the members under <paramref name="effect"/>, when the party's counters count it (<see cref="CombatTables.CountedEffects"/>).</summary>
        public static void Count(GameState g, int effect, int by)
        {
            foreach (var (counted, counter) in g.Combat.CountedEffects)
                if (counted == effect)
                    switch (counter)
                    {
                        case SpellCounter.SeeIllusions: g.SeeIllusions += by; break;
                        case SpellCounter.DetectUndead: g.DetectUndead += by; break;
                        case SpellCounter.DetectMagic: g.DetectMagic += by; break;
                        case SpellCounter.DetectEnemies: g.DetectEnemies += by; break;
                    }
        }

        /// <summary>
        /// Member <paramref name="member"/>'s Stoneskin takes a figure's blow: one blow fewer is left of the counter the cast
        /// rolled (<see cref="Character.StoneskinCount"/>); the last one ends the effect (<see cref="EffectExpire"/>, which
        /// sets the counter to 0, as every end of the effect does).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/combat/combat.c", "combat_monster_attack (Stoneskin's part)")]
        [OriginalBug("DF-E22", "found in the fork's reading, not in revenloft-re's list: the first blow on Stoneskin ended the effect (spell_effect_expire), although the cast rolls the blows it " +
                               "takes (1d4 + half the mage level, +0x1f2) and nothing read them",
                     "each blow takes one off the counter, the effect ends with the last (Thomas, 18.12.2026: fix); every end of the effect (the last blow, its time, Dispel Magic) " +
                     "sets the counter to 0, where the original took one off and left the rest for the next cast (Thomas, 18.12.2026: set to 0)", "src/game/combat/combat.c:318, src/game/spells/cast.c:76")]
        public static void StoneskinBlow(GameState g, int member)
        {
            var c = g.Party[member];
            if (c.StoneskinCount > 1) c.StoneskinCount--;
            else EffectExpire(g, member, EffectStoneskin);
        }

        // The strength without what a giant strength potion, a strength spell or the helm put together (from the second of
        // ItemTables.Helms on) adds for now. What the helm gave is in the record; 0, in the original's saves, stands for one point.
        static int OwnStrength(GameState g, int member)
        {
            var c = g.Party[member];
            int helm = Array.IndexOf(g.Items.Helms, c.Items[PartyInventory.SlotHead]) < 1 ? 0 : c.ItemStrengthSaved[1] == 0 ? 1 : Math.Max(0, c.ItemStrengthSaved[1]);
            return PartyInventory.BaseStrength(g, member) - helm - (c.HasEffect(EffectGiantStrength) ? c.GiantStrengthSaved : 0) - (c.HasEffect(EffectStrength) ? c.StrengthBoost : 0);
        }

        // A point of the member's own strength comes back; at the most there can be, less of it is the potion's or the spell's.
        static void StrengthReturns(GameState g, int member)
        {
            var c = g.Party[member];
            if (PartyInventory.AddStrength(g, member, 1) != 0) return;
            if (c.HasEffect(EffectGiantStrength) && c.GiantStrengthSaved > 0) c.GiantStrengthSaved--;
            else if (c.HasEffect(EffectStrength) && c.StrengthBoost > 0) c.StrengthBoost--;
        }

        // member_add_strength(member, -boost), stopping at the least strength (B1104); a strength already below it is left.
        static void TakeBackStrength(GameState g, int member, int boost)
        {
            int amount = -boost;
            int strength = PartyInventory.BaseStrength(g, member);
            if (amount < 0 && strength + amount < CombatRules.MinStrength) amount = System.Math.Min(0, CombatRules.MinStrength - strength);
            PartyInventory.AddStrength(g, member, amount);
        }

        /// <summary>
        /// The effect <paramref name="effect"/> (0 to 8) of a spell in hand of member <paramref name="member"/> has run out:
        /// its item (<see cref="CombatTables.SpellItems"/>) leaves whichever hand holds it. The item that flies and comes back
        /// (M, P) goes in flight too, and the hand that waited for it is free.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/spells/cast.c", "spell_item_expire")]
        [PortedFrom("menzo-code2", "0x0001938c, 0x00019340")]
        [PortedFrom("prophet-code2", "0x00019dfc, 0x00019dac")]
        public static void SpellItemExpire(GameState g, int member, int effect)
        {
            var items = g.Combat.SpellItems;
            if (effect >= items.Length) return;
            var c = g.Party[member];
            bool returning = items[effect] == g.Combat.ReturningMissileItem;
            if (returning)
                for (int i = g.MissileCount - 1; i >= 0; i--)
                    if (g.Missiles[i].Type == g.Combat.ReturningMissile && g.Missiles[i].Owner == member) Missiles.Remove(g, i);
            for (int hand = 0; hand < 2; hand++)
                if (c.Items[PartyInventory.SlotHand0 + hand] == items[effect])
                {
                    HandUse.ClearHand(g, member, hand);
                    if (returning) c.HandCooldown[hand] = 0;
                }
        }

        /// <summary>
        /// Dispel Magic on member <paramref name="who"/> (-1: all four), skipping members who are gone: every timed effect
        /// it has ends (<see cref="EffectExpire"/>: its line and what it undoes), then every effect of a spell in hand (its
        /// item leaves the hand); last the effects of the whole party whose time has come (<see cref="ExpireEffects"/>).
        /// A member's death runs it on that member.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/spells/cast.c", "spell_dispel_magic")]
        [NotOriginal(NotOriginalKind.Placeholder, "the portraits marked for redrawing (pnl->portrait_dirty) are the presentation's: the presentation draws the party strip from the state (PlayScreen.Compose with the game state) and decides when")]
        public static void DispelMagic(GameState g, int who)
        {
            int first = who == -1 ? 0 : who, end = who == -1 ? GameState.PartySize : who + 1;
            for (int member = first; member < end; member++)
            {
                if ((g.Party[member].Status & StatusGone) != 0) continue;
                for (int effect = 0; effect < g.Party[member].EffectTimer.Length; effect++)
                    if (g.Party[member].HasEffect(effect)) EffectExpire(g, member, effect);
            }
            for (int member = first; member < end; member++)
            {
                var c = g.Party[member];
                if ((c.Status & StatusGone) != 0) continue;
                if (g.Spells.DispelsBonus) System.Array.Clear(c.SlotBonus, 0, c.SlotBonus.Length);
                for (int effect = 0; effect < c.ItemTimer.Length; effect++)
                    if ((c.ItemEffects & (1 << effect)) != 0)
                    {
                        c.ItemEffects ^= 1 << effect;
                        c.ItemTimer[effect] = 0;
                        SpellItemExpire(g, member, effect);
                    }
            }
            ExpireEffects(g);
        }
    }
}
