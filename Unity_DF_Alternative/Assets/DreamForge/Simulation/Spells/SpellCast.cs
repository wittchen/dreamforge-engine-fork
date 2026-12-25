// SPDX-License-Identifier: GPL-3.0-only
// Casting a spell (revenloft-re src/game/spells/cast.c, spell_cast): the one entry the spell panels, the scrolls and the
// wands call. The original switches over the spell numbers; which branch a number takes, and the numbers the branch passes
// (sounds, effect bits, durations, items, rays), are the game's (SpellTables.Branches), so the switch here goes over the
// forms of the branches. Clock and world stand while a spell is cast, also while the player picks its target.
using System.Collections.Generic;
using DreamForge.Core;

namespace DreamForge.Simulation
{
    public static class SpellCast
    {
        /// <summary>spell_cast's results: cast (the copy is used up), failed (used up too), aborted (nothing used), cast without using a copy (Turn Undead without a target).</summary>
        public const int Cast = 1, Failed = 0, Aborted = -1, CastNotUsed = -2;
        /// <summary>P's own: failed without using a copy, tried (a skill whose outcome is not told, nothing used), refused (used up, and the refusal has already been told), declined (told already too, but nothing used).</summary>
        public const int FailedNotUsed = -3, Attempted = -4, Refused = 2, Declined = -5;

        /// <summary>
        /// Member <paramref name="member"/> casts spell <paramref name="spell"/> (a mage's number, or a priest's from
        /// <see cref="SpellTables.PriestBase"/>); <paramref name="result"/> gets <see cref="Cast"/>, <see cref="Failed"/>
        /// (also Flame Strike's figure given up), <see cref="Aborted"/> (the choice of a figure or, since B045 c, of a member
        /// given up) or <see cref="CastNotUsed"/> (Turn Undead). A sequence: the cast
        /// waits for the target's click and draws its pictures, with the clock stopped and the world standing.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/spells/cast.c", "spell_cast")]
        [NotOriginal(NotOriginalKind.Addition, "the branch of each spell number and the numbers it passes come from the game's table (SpellTables.Branches): " +
                                               "the original's switch over the spell numbers is a switch over the forms of its branches; a number the table does not hold casts and does nothing, as in the original")]
        [OriginalBug("DF-E55", "found by the review of the fork's code, not in revenloft-re's list: each use of the wand of enemy detection raised the party's counter, its end lowered it once, " +
                               "so a second use before the end left the counter raised for good; Detect Undead's spell raises its counter the same way, and its labels over the figures stayed",
                     "the counter rises only when the member's effect was not on yet, as See Illusions and Detect Magic do (Thomas, 18.12.2026: fix; for the spell Detect Undead too, Thomas, 18.12.2026: as built)", "src/game/spells/cast.c:1005-1009")]
        public static IEnumerable<Request> Spell(GameState g, int spell, int member, Out<int> result)
        {
            int caster = member;
            var t = g.Spells;
            result.Value = Cast;
            Ticks.Push(g, 0);
            g.WorldActive = 0;
            t.Branches.TryGetValue(spell, out var f);
            var picked = new Out<int>();
            var sub = new Out<int>();
            switch (f?.Form ?? SpellForm.None)
            {
                case SpellForm.RayFan:
                    CombatRules.BreakInvisibility(g, caster);
                    yield return Request.Call(SpellEffects.RayFan(g, f.AngleFirst, f.AngleLast, f.RayRange, f.Damage.Of(g, caster), f.ImmunityMask, f.MarkCells, f.RayKind,
                                                                  f.Sound, g.PartyX, g.PartyY));
                    break;
                case SpellForm.RayAhead:
                    yield return Request.Call(SpellTargets.PickDirection(g, 1, picked));
                    CombatRules.BreakInvisibility(g, caster);
                    yield return Request.Call(SpellEffects.RayFan(g, picked.Value - g.Facing, picked.Value - g.Facing, f.RayRange, f.Damage.Of(g, caster), f.ImmunityMask,
                                                                  f.MarkCells, f.RayKind, f.Sound, g.PartyX, g.PartyY));
                    break;
                case SpellForm.FlameStrike:
                    yield return Request.Call(SpellTargets.PickMonster(g, picked));
                    if (picked.Value != -1) yield return Request.Call(SpellEffects.FlameStrike(g, picked.Value, f.Sound, f.Sound2));
                    else result.Value = f.GivenUpAborts ? Aborted : Failed;
                    break;
                case SpellForm.RaysAroundMonster:
                    yield return Request.Call(SpellTargets.PickMonster(g, picked));
                    if (picked.Value != -1)
                    {
                        CombatRules.BreakInvisibility(g, caster);
                        var m = g.Here.Monsters[picked.Value];
                        yield return Request.Call(SpellEffects.RayFan(g, f.AngleFirst, f.AngleLast, f.RayRange, f.Damage.Of(g, caster), f.ImmunityMask, f.MarkCells, f.RayKind,
                                                                      f.Sound, m.Col, m.Row));
                    }
                    else result.Value = f.GivenUpAborts ? Aborted : Failed;
                    break;
                case SpellForm.OnMember:
                    Sound(g, f.FirstSound);
                    yield return Request.Call(SpellTargets.CastOnMember(g, f.EffectMask, f.EffectIndex, f.Anim, f.Duration.Of(g, caster), f.Sound, caster, f.Cure, f.TickUnit, sub));
                    result.Value = f.NotUsedUp && sub.Value == Cast ? CastNotUsed : sub.Value;
                    break;
                case SpellForm.SelfEffect:
                {
                    var c = g.Party[caster];
                    bool second = f.EffectIndex >= Formats.Character.FirstWordEffects;
                    if (f.Anim >= 0 && !f.Light)
                    {
                        Sound(g, f.Sound);
                        yield return Request.Call(SpellFx.PlayFx(g, caster, f.Anim, false));
                    }
                    if (!(second ? c.HasEffect(f.EffectIndex) : (c.Effects & f.EffectMask) != 0)) MemberEffects.Count(g, f.EffectIndex, 1);     // DF-E55: Detect Undead counted each cast
                    if (second) MemberEffects.Set(c, f.EffectIndex);
                    else c.Effects |= f.EffectMask;
                    if (f.TickUnit != 0) c.EffectTimer[f.EffectIndex] = g.Clock.GameClock + f.Duration.Of(g, caster) * f.TickUnit;
                    if (f.Anim < 0 || f.Light) Sound(g, f.Sound);
                    if (f.Anim >= 0 && f.Light) yield return Request.Call(SpellFx.PlayFx(g, caster, f.Anim, false));
                    if (f.Light) SkyClock.SetBoost(g, g.LightBoost);  // shade_set_boost(g_light_boost)
                    if (f.NotUsedUp) result.Value = CastNotUsed;
                    break;
                }
                case SpellForm.Identify:
                {
                    Sound(g, f.Sound);
                    int[] panels = SpellTargets.HidePanels(g);
                    yield return Request.Call(SpellFx.PlayFx(g, caster, f.Anim, false));
                    SpellTargets.RestorePanels(g, panels);
                    for (int k = 0; k < Formats.Character.ItemSlots; k++) PartyInventory.SetSlotIdentified(g, caster, k, 1);
                    result.Value = Cast;
                    break;
                }
                case SpellForm.Conjure:
                    if (f.Anim >= 0) yield return Request.Call(SpellFx.PlayFx(g, caster, f.Anim, false));
                    result.Value = SpellEffects.ConjureHandItem(g, f.Item, caster, f.Sound, f.ItemEffectBit, f.ItemTimerSlot, f.Duration.Of(g, caster), f.TickUnit);
                    break;
                case SpellForm.Slow:
                    yield return Request.Call(SpellTargets.PickMonster(g, picked));
                    if (picked.Value != -1)
                    {
                        Sound(g, f.Sound);
                        if (!CombatRules.Proof(g, g.TypeOf(picked.Value), f.MonsterImmunity)) g.Here.Monsters[picked.Value].Flags |= f.MonsterFlag;
                    }
                    else result.Value = Aborted;
                    break;
                case SpellForm.Hold:
                    yield return Request.Call(SpellTargets.PickMonster(g, picked));
                    if (picked.Value != -1)
                    {
                        Sound(g, f.Sound);
                        if (!CombatRules.Proof(g, g.TypeOf(picked.Value), f.MonsterImmunity))
                        {
                            var m = g.Here.Monsters[picked.Value];
                            m.Flags |= f.MonsterFlag;
                            m.Timer = f.Duration.Of(g, caster) * f.TickUnit;
                        }
                    }
                    else result.Value = Aborted;
                    break;
                case SpellForm.PartyBuff:
                    yield return Request.Call(SpellEffects.PartyBuff(g, caster, f.Sound, f.Anim));
                    break;
                case SpellForm.Invisibility:
                    yield return Request.Call(SpellEffects.Invisibility(g, caster, f.Sound, f.Anim));
                    break;
                case SpellForm.Missile:
                    yield return Request.Call(SpellTargets.PickDirection(g, 1, picked));
                    yield return Request.Call(Missiles.Launch(g, f.MissileType, picked.Value, caster, g.PartyY, g.PartyX));
                    break;
                case SpellForm.WizardLock:
                    yield return Request.Call(SpellTargets.PickDirection(g, 0, picked));
                    SpellEffects.LockDoor(g, picked.Value, f.Sound);
                    break;
                case SpellForm.Knock:
                    yield return Request.Call(SpellTargets.PickDirection(g, 0, picked));
                    yield return Request.Call(SpellEffects.Knock(g, picked.Value, f.Sound));
                    break;
                case SpellForm.DispelMagic:
                    Sound(g, f.Sound);
                    MemberEffects.DispelMagic(g, -1);
                    break;
                case SpellForm.WizardEye:
                    yield return Request.Call(SpellEffects.WizardEye(g, f.Sound));
                    break;
                case SpellForm.DeathSpell:
                    yield return Request.Call(SpellEffects.DeathSpell(g, f.Damage.Of(g, caster), f.Sound));
                    break;
                case SpellForm.Remark:
                    Sound(g, f.Sound);
                    if (f.Anim >= 0) yield return Request.Call(SpellFx.PlayFx(g, caster, f.Anim, false));
                    yield return Request.Call(PartySay.Say(g, caster, f.Line));
                    break;
                case SpellForm.TurnUndead:
                    yield return Request.Call(SpellEffects.TurnUndead(g, caster, g.Party[caster].ClassIds[0] == ItemRules.ClassPaladin));
                    result.Value = CastNotUsed;
                    break;
                case SpellForm.OnFigure:
                    yield return Request.Call(SpellTargets.PickMonster(g, picked));
                    if (picked.Value != -1)
                    {
                        Sound(g, f.Sound);
                        if (!CombatRules.Proof(g, g.TypeOf(picked.Value), f.MonsterImmunity)) yield return Request.Call(f.Strikes(g, caster, picked.Value));
                    }
                    else result.Value = Aborted;
                    break;
                case SpellForm.Own:
                    result.Value = f.NotUsedUp ? CastNotUsed : Cast;
                    yield return Request.Call(f.Casts(g, caster, result));
                    break;
                case SpellForm.Strength:
                    yield return Request.Call(SpellEffects.StrengthBoost(g, caster, f.EffectMask, f.Sound, f.Anim, sub));
                    result.Value = sub.Value;
                    break;
                case SpellForm.Dexterity:
                    yield return Request.Call(SpellEffects.DexterityBoost(g, caster, f.EffectMask, f.Sound, f.Anim, sub));
                    result.Value = sub.Value;
                    break;
            }
            Ticks.Pop(g);
            g.WorldActive = 1;
        }

        // snd_sfx_queue(combat base + sound, 0xff, 0, 1); -1 none.
        static void Sound(GameState g, int sound)
        {
            if (sound >= 0) SoundQueue.Queue(g, g.CombatSoundBase + sound, SoundQueue.FullVolume, 0, 1);
        }

        /// <summary>
        /// Casts the spell of the scroll in hand <paramref name="hand"/> of member <paramref name="member"/>: the scroll leaves
        /// the hand, the spell is cast (<see cref="GameState.CastSpell"/>); cast prints "&lt;member&gt; CASTS &lt;spell&gt;", failed the
        /// failed cast's line (the scroll stays used up), aborted the aborted cast's line and the scroll goes back into the hand.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/items/use.c", "spell_cast_from_scroll")]
        [OriginalBugKept("B085", "decision of the session (docs/architecture.md, Provenance): kept: a cast without a copy used (-2) is told like a cast; only Turn Undead returns it and no scroll casts it",
                         "src/game/items/use.c:686-694")]
        [NotOriginal(NotOriginalKind.Placeholder, "the member's portrait marked for redrawing (pnl->portrait_dirty) is the presentation's: it draws the party strip from the state")]
        public static IEnumerable<Request> FromScroll(GameState g, int spell, int member, int hand)
        {
            var c = g.Party[member];
            int slot = PartyInventory.SlotHand0 + hand;
            int savedItem = c.Items[slot];
            int savedIdentified = PartyInventory.SlotIdentified(g, member, slot);
            c.Items[slot] = -1;
            PartyInventory.SetSlotIdentified(g, member, slot, 0);
            var result = new Out<int>();
            yield return Request.Call(g.CastSpell(g, spell, member, result));
            var t = g.Spells;
            string name = SpellBooks.Name(g, spell) + (result.Value == Cast ? t.CastAdds?.Invoke(g) : null);
            if (result.Value == Refused) yield break;       // told already; used up as from the book
            if (result.Value == SpellCast.Cast) g.PostMessage(string.Format(g.Phrase(t.Casts), c.Name) + name);
            else if (result.Value == SpellCast.Failed) g.PostMessage(g.Phrase(t.Fails));
            else if (result.Value == SpellCast.CastNotUsed) g.PostMessage(string.Format(g.Phrase(t.Casts), c.Name) + name);   // B085: as a cast
            else
            {
                if (result.Value != Declined) g.PostMessage(g.Phrase(t.Aborted));
                c.Items[slot] = savedItem;
                PartyInventory.SetSlotIdentified(g, member, slot, savedIdentified);
            }
        }
    }
}
