// SPDX-License-Identifier: GPL-3.0-only
// The rules of the target choice and of the spells on members (revenloft-re src/game/spells/target.c, memtgt.c, boost.c):
// pure functions on the state, which the sequences in SpellCast and SpellTargets call.
using DreamForge.Core;

namespace DreamForge.Simulation
{
    public static class SpellRules
    {
        /// <summary>What an item without a caster (M's stone) adds to the blows Stoneskin stops.</summary>
        const int NobodysBlows = 3;
        /// <summary>The effect number of Armour, whose end clears its timer and sets the armour pool (effect 0, CombatRules.EffectArmour's bit).</summary>
        public const int ArmourEffect = 0;
        /// <summary>The armour pool Armour gives on top of the caster's mage level.</summary>
        const int ArmourPoolBase = 8;
        /// <summary>The effect timers of the strength and the dexterity spell (bits 12 and 13) and of the party-wide effect (bit 21).</summary>
        const int StrengthTimer = MemberEffects.EffectStrength, DexterityTimer = MemberEffects.EffectDexterity, PartyWideTimer = MemberEffects.EffectPartyWide;
        // The strength and dexterity caps of the spells (spell_strength_boost_apply, spell_dexterity_boost_apply): rolled
        // strength 17 for halflings, else 18; current dexterity 19 for halflings and elves, else 18. The ability indexes.
        const int StrengthCapHalfling = 0x11, StrengthCap = 0x12, DexterityCapSmall = 0x13, DexterityCap = 0x12;
        const int AbilityStrength = 0, AbilityDexterity = 1;
        // The view's bearing: 3 columns per degree (spell_direction_of_click).
        const int ColumnsPerDegree = 3;

        // ------------------------------------------------------------------ the direction and the figure (target.c)

        /// <summary>
        /// The direction a click at screen row <paramref name="row"/>, column <paramref name="col"/> gives: -1 outside the 3D
        /// view (the picker waits for the next click); <paramref name="mode"/> 1 a bearing 0 to 359, the party's facing minus
        /// the column's offset from the view's middle at 3 columns per degree; mode 0 the view column (from the view's left
        /// edge). The view is the game's click area of the 3D view (<see cref="PlayScreenControls"/>).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/spells/target.c", "spell_direction_of_click")]
        [PortedFrom("menzo-code2", "0x0001a100")]
        [NotOriginal(NotOriginalKind.Addition, "a game without the view's click area (no controls) has no direction: -1")]
        public static int DirectionOfClick(GameState g, int mode, int row, int col)
        {
            if (!ViewArea(g, out var view) || !view.Contains(col, row)) return -1;
            int bearing;
            if (mode != 0)
            {
                bearing = g.Clicks.ByRecord && g.View.ColumnAngles.Length > 0          // M: along the column's ray
                    ? (g.Facing * 10 + g.View.ColumnAngles[System.Math.Min(col - view.X, g.View.ColumnAngles.Length - 1)]) / 10
                    : g.Facing - (col - (view.X + view.W / 2)) / ColumnsPerDegree;
                if (bearing < 0) bearing += 360;
                if (bearing >= 360) bearing -= 360;
            }
            else bearing = col - view.X;
            return bearing;
        }

        /// <summary>The direction when step movement is on and nothing is asked: the party's facing (mode 1) or the view's middle column (mode 0).</summary>
        [PortedFrom("revenloft-re", "src/game/spells/target.c", "spell_direction_default")]
        public static int DirectionDefault(GameState g, int mode)
        {
            ViewArea(g, out var view);
            return mode != 0 ? g.Facing : view.W / 2;
        }

        /// <summary>
        /// Is there a figure to pick: whether the last frame's draw list holds a figure (an entry of kind
        /// <see cref="SpriteKind.Monster"/>); if not, the picker says that no creature is visible.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/spells/target.c", "spell_view_has_monster")]
        [OriginalBug("B050", "the scan ran one entry past the end of the draw list, so a list without a figure whose stale entry behind the end was no figure either counted as having one (the picker asked and waited)",
                     "only the list's entries are read: without a figure the picker says at once that no creature is visible", "src/game/spells/target.c:49")]
        public static bool ViewHasMonster(GameState g)
        {
            var list = g.DrawList;
            int entry;
            for (entry = 0; entry < list.Count; entry++)    // B050: the original ran to the count inclusive
            {
                if (list[entry].Kind == SpriteKind.Monster) break;
            }
            return entry != list.Count;
        }

        // The game's click area of the 3D view; false (and an empty box) without one.
        internal static bool ViewArea(GameState g, out ScreenBox view)
        {
            view = default;
            if (g.Controls == null) return false;
            foreach (var a in g.Controls.Areas)
            {
                if (a.Action == ScreenAction.View)
                {
                    view = a.Box;
                    return true;
                }
            }
            return false;
        }

        // ------------------------------------------------------------------ the member (memtgt.c)

        /// <summary>
        /// The member whose portrait (the game's portrait click areas, members 0 to 3 in turn, edges included) holds the
        /// click at screen row <paramref name="row"/>, column <paramref name="col"/>; the first that holds it counts; -1 for none.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/spells/memtgt.c", "spell_member_at_click")]
        [NotOriginal(NotOriginalKind.Addition, "a game without controls has no portraits to click: -1")]
        public static int MemberAtClick(GameState g, int row, int col)
        {
            if (g.Controls == null) return -1;
            for (int member = 0; member < GameState.PartySize; member++)
            {
                foreach (var a in g.Controls.Areas)
                {
                    if (a.Action != ScreenAction.Portrait || a.Member != member) continue;
                    if (a.Box.Contains(col, row)) return member;
                    break;                                      // one portrait box per member (g_click_boxes 4, 8, 12, 16)
                }
            }
            return -1;
        }

        /// <summary>A spell may pick or slay the figure: it is of a hostile type, or as the game has it (<see cref="SpellTables.HostileFigure"/>).</summary>
        [PortedFrom("prophet-code2", "0x00043734")]
        public static bool HostileFigure(GameState g, PlacedObject m) => g.Spells.HostileFigure?.Invoke(g, m) ?? g.TypeNumbered(m.Type).Hostile;

        /// <summary>
        /// May member <paramref name="target"/> receive <paramref name="spellOrEffect"/> (a cure's spell number or a timed
        /// effect's number)? Raise dead: any member not gone; remove paralysis: a paralysed one; neutralize and slow poison:
        /// a poisoned one, Slow Poison also by its effect number, which its cast passes; cure disease: a diseased one;
        /// anything else: a living one. The numbers are the game's (<see cref="SpellTables"/>).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/spells/memtgt.c", "spell_member_targetable")]
        [OriginalBug("B045", "(b) Slow Poison's cast passes its effect number, not its spell number, so the test for a poisoned member never matched: it could be cast on any living member and was used up",
                     "Thomas, 18.12.2026: fixed - the effect number counts as Slow Poison too, so only a poisoned member can receive it", "src/game/spells/memtgt.c:33")]
        public static bool MemberTargetable(GameState g, int spellOrEffect, int target)
        {
            var t = g.Spells;
            int st = g.Party[target].Status & 0xffff;
            if (t.Targetable?.Invoke(g, spellOrEffect, target) is bool own) return own;
            if (spellOrEffect == t.RaiseDead) return (st & ItemRules.StatusGone) == 0;
            if (spellOrEffect == t.RemoveParalysis) return (st & CombatRules.StatusParalysed) != 0;
            if (spellOrEffect == t.NeutralizePoison || spellOrEffect == t.SlowPoison
                || spellOrEffect == t.SlowPoisonEffect) return (st & CombatRules.StatusPoisoned) != 0;   // B045 (b): the effect number too
            if (spellOrEffect == t.CureDisease) return (st & CombatRules.StatusDiseased) != 0;
            return st < CombatRules.StatusDead;
        }

        /// <summary>
        /// The effect of a spell that is not a cure on member <paramref name="target"/>: the bits <paramref name="effectMask"/>;
        /// with a <paramref name="duration"/>, effect timer <paramref name="spellOrEffect"/> runs until the game clock +
        /// duration × <paramref name="tickUnit"/>; Stoneskin adds 1d4 + the caster's mage level / 2 to the blows it stops
        /// (<see cref="Formats.Character.StoneskinCount"/>), the second absorption pool's bit 1d8 to that pool.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/spells/memtgt.c", "spell_member_effect_apply")]
        public static void MemberEffectApply(GameState g, int effectMask, int spellOrEffect, int duration, int caster, int tickUnit, int target)
        {
            var p = g.Party[target];
            if (effectMask != 0) p.Effects |= effectMask;
            else MemberEffects.Set(p, spellOrEffect);   // without a mask the number is an effect's, in either word
            if (duration != 0) p.EffectTimer[spellOrEffect] = unchecked(g.Clock.GameClock + duration * tickUnit);
            g.Spells.EffectGiven?.Invoke(g, spellOrEffect, target, caster);
            if (effectMask == CombatRules.EffectStoneskin) p.StoneskinCount += Dice.Roll(g.Random, 1, 4, 0, caster < 0 ? NobodysBlows : CombatRules.ClassLevel(g, ItemRules.ClassMage, caster) / 2);
            if (effectMask == 1 << MemberEffects.EffectAbsorb) p.AbsorbExtra += Dice.Roll(g.Random, 1, 8, 0, 0);
        }

        /// <summary>
        /// After the cast on member <paramref name="target"/>: Armour (<see cref="ArmourEffect"/>) clears its timer (it lasts
        /// until its pool is used up) and gives the caster's mage level + 8 points of armour absorption.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/spells/memtgt.c", "spell_member_cast_end")]
        [OriginalBug("B045", "(a) the Armour pool came from the target's mage level, so a fighter got 9 points whoever cast it",
                     "Thomas, 18.12.2026: fixed - the caster's mage level + 8", "src/game/spells/memtgt.c:56")]
        public static void MemberCastEnd(GameState g, int spellOrEffect, int target, int caster)
        {
            if (spellOrEffect != ArmourEffect) return;
            g.Party[target].EffectTimer[ArmourEffect] = 0;
            g.Party[target].ArmourAbsorb = CombatRules.ClassLevel(g, ItemRules.ClassMage, caster) + ArmourPoolBase;   // B045 (a): the target's in the original
        }

        // ------------------------------------------------------------------ the boosts (boost.c)

        /// <summary>
        /// The strength spell (effect bit 12) on <paramref name="member"/>: it runs for the member's cleric level in hours of
        /// the game clock; the bonus is 1 + cleric level / 3, cut so that the rolled strength reaches at most 17 for a
        /// halfling and 18 for the others (a rolled strength above the cap gives a negative bonus); it is added through
        /// <see cref="PartyInventory.AddStrength"/>, whose change is kept to be taken back when the effect ends.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/spells/boost.c", "spell_strength_boost_apply")]
        public static void StrengthBoostApply(GameState g, int member)
        {
            var p = g.Party[member];
            p.Effects |= 1 << MemberEffects.EffectStrength;
            int duration = CombatRules.ClassLevel(g, ItemRules.ClassCleric, member) * ClockState.TicksPerHour;
            p.EffectTimer[StrengthTimer] = unchecked(g.Clock.GameClock + duration);
            int bonus = CombatRules.ClassLevel(g, ItemRules.ClassCleric, member) / 3 + 1;
            if (p.Race == PartyInventory.RaceHalfling) { if (p.BaseAbility[AbilityStrength] + bonus > StrengthCapHalfling) bonus = StrengthCapHalfling - p.BaseAbility[AbilityStrength]; }
            else if (p.BaseAbility[AbilityStrength] + bonus > StrengthCap) bonus = StrengthCap - p.BaseAbility[AbilityStrength];
            p.StrengthBoost = PartyInventory.AddStrength(g, member, bonus);
        }

        /// <summary>
        /// The dexterity spell (effect bit 13) on <paramref name="member"/>: as the strength spell, for the current dexterity,
        /// cut at 19 for halflings and elves and 18 for the others; the bonus is added to the current dexterity and kept.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/spells/boost.c", "spell_dexterity_boost_apply")]
        public static void DexterityBoostApply(GameState g, int member)
        {
            var p = g.Party[member];
            p.Effects |= 1 << MemberEffects.EffectDexterity;
            int duration = CombatRules.ClassLevel(g, ItemRules.ClassCleric, member) * ClockState.TicksPerHour;
            p.EffectTimer[DexterityTimer] = unchecked(g.Clock.GameClock + duration);
            int bonus = CombatRules.ClassLevel(g, ItemRules.ClassCleric, member) / 3 + 1;
            if (p.Race == PartyInventory.RaceHalfling || p.Race == PartyMotion.RaceElf) { if (p.Ability[AbilityDexterity] + bonus > DexterityCapSmall) bonus = DexterityCapSmall - p.Ability[AbilityDexterity]; }
            else if (p.Ability[AbilityDexterity] + bonus > DexterityCap) bonus = DexterityCap - p.Ability[AbilityDexterity];
            p.DexBoost = bonus;
            p.Ability[AbilityDexterity] = (p.Ability[AbilityDexterity] + bonus) & 0xff;    // an unsigned byte, as stored
        }

        /// <summary>
        /// The party-wide effect (bit 21) cast by <paramref name="caster"/>: every member who is not gone gets it, for the
        /// caster's cleric level in hours of the game clock (level and clock read per member).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/spells/boost.c", "spell_party_buff_apply")]
        [NotOriginal(NotOriginalKind.Placeholder, "the portraits marked for redrawing (pnl->portrait_dirty) are the presentation's: it draws the party strip from the state")]
        public static void PartyBuffApply(GameState g, int caster)
        {
            for (int member = 0; member < GameState.PartySize; member++)
            {
                var p = g.Party[member];
                if ((p.Status & ItemRules.StatusGone) != 0) continue;
                p.Effects |= MemberEffects.PartyWideBit;
                int duration = CombatRules.ClassLevel(g, ItemRules.ClassCleric, caster) * ClockState.TicksPerHour;
                p.EffectTimer[PartyWideTimer] = unchecked(g.Clock.GameClock + duration);
            }
        }

        /// <summary>
        /// Invisibility cast by <paramref name="caster"/>: the caster becomes invisible (<see cref="CombatRules.EffectInvisible"/>),
        /// set once for each member who is not gone, so not at all when every member is gone.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/spells/boost.c", "spell_invisibility_apply")]
        [OriginalBugKept("B047", "decision of the session (rule Provenance, 18.12.2026): kept - the caster's bit is set inside the loop over the members, once per member not gone; the same as setting it once whenever the caster can cast, so the port keeps the original's shape",
                         "src/game/spells/boost.c:68-71")]
        [NotOriginal(NotOriginalKind.Placeholder, "the portraits marked for redrawing (pnl->portrait_dirty) are the presentation's: it draws the party strip from the state")]
        public static void InvisibilityApply(GameState g, int caster)
        {
            for (int member = 0; member < GameState.PartySize; member++)
            {
                if ((g.Party[member].Status & ItemRules.StatusGone) != 0) continue;
                g.Party[caster].Effects |= CombatRules.EffectInvisible;     // B047: inside the loop, as the original
            }
        }
    }
}
