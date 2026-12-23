// SPDX-License-Identifier: GPL-3.0-only
// The effects of the spells that are no target choice (revenloft-re src/game/spells/cast.c): items conjured into the
// hands, the party's and the caster's boosts with their animation, the door spells, Wizard Eye, Death Spell, the ray fans,
// Flame Strike and Turn Undead. The rules of the rays, of Flame Strike's hit and of Death Spell are SpellStrikes', of the
// boosts SpellRules'; here the sounds, the frames and the damage between them, in the original's order. Sounds come from
// the combat sounds (GameState.CombatSoundBase) unless said otherwise.
using System;
using System.Collections.Generic;
using DreamForge.Core;

namespace DreamForge.Simulation
{
    public static class SpellEffects
    {
        /// <summary>Ten cells, 16.16 (TEN_CELLS): Turn Undead reaches figures nearer than this on both axes.</summary>
        public const int TenCells = 0xa0000;
        /// <summary>Wizard Eye's step, 16.16 (WIZARD_EYE_STEP).</summary>
        public const int WizardEyeStep = 0x5000;
        /// <summary>The figure flag spell_mark_undead sets.</summary>
        public const int MarkedBit = 0x200;
        /// <summary>The type bit (the dword at +0x31) that makes Turn Undead's roll 4 lower.</summary>
        public const int TurnHarder = 4;

        /// <summary>
        /// Moves one of two items into the first free pack slot of <paramref name="member"/>: <paramref name="itemA"/> when
        /// <paramref name="takeA"/> (returns 0), else <paramref name="itemB"/> (returns 1); with the pack full it is dropped
        /// at the party's place with its identified flag.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/spells/cast.c", "party_give_item_or_drop")]
        [OriginalBug("DF-E445", "Menzoberranzan: only the item's number went into the pack, so a weapon driven out of the hand by a conjured one lost its identified mark and what a spell had added to it",
                     "Thomas, 22.12.2026: both go with it (SpellTables.DrivenOutKeepsMarks)", "0x0001a434")]
        public static int GiveItemOrDrop(GameState g, int itemA, int itemB, int identA, int identB, bool takeA, int member)
        {
            var c = g.Party[member];
            int slot, result = 0;
            for (slot = 0; slot < PartyInventory.PackSlots; slot++)
            {
                if (c.Items[slot] == -1)
                {
                    if (takeA) { result = 0; c.Items[slot] = itemA; }
                    else { result = 1; c.Items[slot] = itemB; }
                    if (g.Spells.DrivenOutKeepsMarks)
                    {
                        PartyInventory.SetSlotIdentified(g, member, slot, takeA ? identA : identB);
                        c.SlotBonus[slot] = c.SlotBonus[PartyInventory.SlotHand0 + result];
                    }
                    break;
                }
            }
            if (slot == PartyInventory.PackSlots)
            {
                if (takeA) { FloorItems.Drop(g, g.Numbers.AheadColumn, itemA, identA, g.PartyX, g.PartyY, true, false); result = 0; }
                else { FloorItems.Drop(g, g.Numbers.AheadColumn, itemB, identB, g.PartyX, g.PartyY, true, false); result = 1; }
                FloorItems.DroppedAtOnce(g, takeA ? itemA : itemB);
            }
            return result;
        }

        /// <summary>
        /// Puts a conjured item into the hands of <paramref name="member"/>; 0 (nothing changed) when its item effect
        /// <paramref name="effectBit"/> (-1 none) is on already or neither hand can take it; a hand holding a spell item is
        /// never replaced. The game's two-handed spell item takes both hands (what they held to the pack or the floor), its
        /// ammunition spell item goes only into hands that hold other ammunition; any other item into the first empty hand,
        /// else it replaces one. The item is not identified; <paramref name="sound"/> plays (-1 none); with an effect bit the
        /// item effect runs <paramref name="durUnits"/> x <paramref name="unitTicks"/> game ticks in timer
        /// <paramref name="timerSlot"/>.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/spells/cast.c", "spell_conjure_hand_item")]
        [OriginalBug("DF-E436", "found in the fork's reading of Menzoberranzan, Strahd's Possession has the same: a conjured item that is gone after its blow left its effect running for hours, and until then " +
                                "every new cast failed and was used up", "Thomas, 22.12.2026: fixed in both games - only the item still in a hand keeps the spell from being cast again", "0x0001a4f0, src/game/spells/cast.c")]
        [OriginalBugKept("B046", "Thomas, 18.12.2026: kept: the ammunition spell item goes only into a hand with ammunition, an empty hand does not take it and the cast fails",
                         "src/game/spells/cast.c:294-296")]
        [NotOriginal(NotOriginalKind.Placeholder, "the hand buttons drawn and copied to the shown page are the presentation's: it draws the party strip from the state")]
        public static int ConjureHandItem(GameState g, int item, int member, int sound, int effectBit, int timerSlot, int durUnits, int unitTicks)
        {
            var t = g.Spells;
            var c = g.Party[member];
            int hand0 = c.Items[PartyInventory.SlotHand0], hand1 = c.Items[PartyInventory.SlotHand1];
            int ident0 = PartyInventory.SlotIdentified(g, member, PartyInventory.SlotHand0);
            int ident1 = PartyInventory.SlotIdentified(g, member, PartyInventory.SlotHand1);
            if (effectBit != -1 && (c.ItemEffects & effectBit) != 0 && (hand0 == item || hand1 == item)) return 0;
            int result = 1;
            bool hand1Ok = true, hand0Ok = true;
            int hand = 0;
            if (IsSpellItem(t, hand0)) hand0Ok = false;
            if (IsSpellItem(t, hand1)) hand1Ok = false;
            if (!hand0Ok && !hand1Ok) return 0;
            if (item == t.AmmunitionSpellItem)
            {
                if (!hand0Ok || hand0 == -1 || !IsAmmunition(g, hand0) || hand0 == item) hand0Ok = false;
                if (!hand1Ok || hand1 == -1 || !IsAmmunition(g, hand1) || hand1 == item) hand1Ok = false;
            }
            else if (item == t.BothHandsSpellItem)
            {
                if (!hand0Ok || !hand1Ok) return 0;
                if (hand0Ok && hand0 != -1) GiveItemOrDrop(g, hand0, hand1, ident0, ident1, true, member);
                if (hand1Ok && hand1 != -1) GiveItemOrDrop(g, hand0, hand1, ident0, ident1, false, member);
                hand = 1;
            }
            else if (hand0 == -1) hand = 0;
            else if (hand1 == -1) hand = 1;
            else hand = GiveItemOrDrop(g, hand0, hand1, ident0, ident1, hand0Ok, member);
            if (hand == 1) g.OpenContainers[member] = OpenContainer.Closed;
            int before0 = c.Items[PartyInventory.SlotHand0], before1 = c.Items[PartyInventory.SlotHand1];
            if (item == t.BothHandsSpellItem)
            {
                c.Items[PartyInventory.SlotHand0] = item;
                c.Items[PartyInventory.SlotHand1] = item;
                PartyInventory.SetSlotIdentified(g, member, PartyInventory.SlotHand0, 0);
                PartyInventory.SetSlotIdentified(g, member, PartyInventory.SlotHand1, 0);
            }
            else if (item == t.AmmunitionSpellItem)
            {
                if (!hand0Ok && !hand1Ok) result = 0;
                else
                {
                    if (hand0Ok)
                    {
                        c.Items[PartyInventory.SlotHand0] = item;
                        PartyInventory.SetSlotIdentified(g, member, PartyInventory.SlotHand0, 0);
                    }
                    if (hand1Ok)
                    {
                        c.Items[PartyInventory.SlotHand1] = item;
                        PartyInventory.SetSlotIdentified(g, member, PartyInventory.SlotHand1, 0);
                    }
                }
            }
            else
            {
                c.Items[PartyInventory.SlotHand0 + hand] = item;
                PartyInventory.SetSlotIdentified(g, member, PartyInventory.SlotHand0 + hand, 0);
                result = 1;
            }
            if (c.Items[PartyInventory.SlotHand0] != before0) c.SlotBonus[PartyInventory.SlotHand0] = 0;    // what a spell had added to the weapon that was there
            if (c.Items[PartyInventory.SlotHand1] != before1) c.SlotBonus[PartyInventory.SlotHand1] = 0;
            if (sound >= 0)
            {
                SoundQueue.Queue(g, g.CombatSoundBase + sound, SoundQueue.FullVolume, 0, 1);
                SoundQueue.Flush(g);
            }
            if (effectBit != -1)
            {
                c.ItemEffects |= effectBit;
                c.ItemTimer[timerSlot] = durUnits * unitTicks + g.Clock.GameClock;
            }
            return result;
        }

        static bool IsSpellItem(SpellTables t, int item) => item >= t.SpellItemFirst && item <= t.SpellItemLast;

        static bool IsAmmunition(GameState g, int item) => g.ItemTypes?[item]?.Kind == ItemClass.Bullet;

        /// <summary>The party-wide effect cast by <paramref name="caster"/>: its sound, animation <paramref name="anim"/> over every member with the panels hidden, then the effect (<see cref="SpellRules.PartyBuffApply"/>).</summary>
        [PortedFrom("revenloft-re", "src/game/spells/cast.c", "spell_party_buff")]
        [NotOriginal(NotOriginalKind.Placeholder, "the portraits marked for redrawing and hud_draw_party_panels are the presentation's: it draws the party strip from the state")]
        public static IEnumerable<Request> PartyBuff(GameState g, int caster, int sound, int anim)
        {
            Sound(g, sound);
            int[] panels = SpellTargets.HidePanels(g);          // the original writes ui_hide_side_panels' lines in place
            yield return Request.Call(SpellFx.PlayFx(g, caster, anim, true));
            SpellTargets.RestorePanels(g, panels);
            SpellRules.PartyBuffApply(g, caster);
        }

        /// <summary>Invisibility cast by <paramref name="caster"/>: as <see cref="PartyBuff"/>, then the caster's effect (<see cref="SpellRules.InvisibilityApply"/>).</summary>
        [PortedFrom("revenloft-re", "src/game/spells/cast.c", "spell_invisibility")]
        [NotOriginal(NotOriginalKind.Placeholder, "the portraits marked for redrawing and hud_draw_party_panels are the presentation's: it draws the party strip from the state")]
        public static IEnumerable<Request> Invisibility(GameState g, int caster, int sound, int anim)
        {
            Sound(g, sound);
            int[] panels = SpellTargets.HidePanels(g);
            yield return Request.Call(SpellFx.PlayFx(g, caster, anim, true));
            SpellTargets.RestorePanels(g, panels);
            SpellRules.InvisibilityApply(g, caster);
        }

        /// <summary>
        /// The strength boost <paramref name="member"/> casts on itself: <paramref name="result"/> 0 when the effect
        /// (<paramref name="effectMask"/>) is on already; else its sound and animation over the member, the boost
        /// (<see cref="SpellRules.StrengthBoostApply"/>), 1.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/spells/cast.c", "spell_strength_boost")]
        [NotOriginal(NotOriginalKind.Placeholder, "the portraits marked for redrawing and hud_draw_party_panels are the presentation's: it draws the party strip from the state")]
        public static IEnumerable<Request> StrengthBoost(GameState g, int member, int effectMask, int sound, int anim, Out<int> result)
        {
            if ((g.Party[member].Effects & effectMask) != 0)
            {
                result.Value = 0;
                yield break;
            }
            Sound(g, sound);
            int[] panels = SpellTargets.HidePanels(g);
            yield return Request.Call(SpellFx.PlayFx(g, member, anim, false));
            SpellTargets.RestorePanels(g, panels);
            SpellRules.StrengthBoostApply(g, member);
            result.Value = 1;
        }

        /// <summary>The dexterity boost, as <see cref="StrengthBoost"/> (<see cref="SpellRules.DexterityBoostApply"/>).</summary>
        [PortedFrom("revenloft-re", "src/game/spells/cast.c", "spell_dexterity_boost")]
        [NotOriginal(NotOriginalKind.Placeholder, "the portraits marked for redrawing and hud_draw_party_panels are the presentation's: it draws the party strip from the state")]
        public static IEnumerable<Request> DexterityBoost(GameState g, int member, int effectMask, int sound, int anim, Out<int> result)
        {
            if ((g.Party[member].Effects & effectMask) != 0)
            {
                result.Value = 0;
                yield break;
            }
            Sound(g, sound);
            int[] panels = SpellTargets.HidePanels(g);
            yield return Request.Call(SpellFx.PlayFx(g, member, anim, false));
            SpellTargets.RestorePanels(g, panels);
            SpellRules.DexterityBoostApply(g, member);
            result.Value = 1;
        }

        /// <summary>
        /// The map cell (column <paramref name="x"/>, row <paramref name="y"/>) the last ray cast met in view column
        /// <paramref name="column"/>: the row is the cell index divided by the map's width (B048, B049); false outside the columns.
        /// </summary>
        [NotOriginal(NotOriginalKind.Addition, "a view column without a record of the last cast meets no cell")]
        public static bool CellInColumn(GameState g, int column, out int x, out int y)
        {
            var columns = g.Rays.Columns;
            x = y = 0;
            if (column < 0 || column >= columns.Length || g.Here == null) return false;
            int cell = columns[column].Cell;
            int width = g.Here.Data.Width;
            x = cell % width;
            y = cell / width;                                     // B048, B049: the original took cell % height
            return true;
        }

        /// <summary>Wizard Lock: its sound, then the door of the cell seen in view column <paramref name="column"/> is locked.</summary>
        [PortedFrom("revenloft-re", "src/game/spells/cast.c", "spell_lock_door")]
        [OriginalBug("B049", "Wizard Lock took the cell's row as the cell index modulo the map's height, so it locked another cell's door or nothing",
                     "the row is the cell index divided by the map's width (Thomas, 18.12.2026: fix)", "src/game/spells/cast.c:721-722")]
        public static void LockDoor(GameState g, int column, int sound)
        {
            bool seen = CellInColumn(g, column, out int x, out int y);
            Sound(g, sound);
            if (!seen) return;
            var obj = g.Here.Objects.Find(x, y);
            if (obj != null && obj.Kind == CellObjects.KindDoor) obj.Flags |= DoorLocked;
        }

        /// <summary>The door's lock bit (DOOR_LOCKED) and a record's enabled bit.</summary>
        public const byte DoorLocked = 0x40, Enabled = 0x04;

        /// <summary>
        /// Knock on the cell seen in view column <paramref name="column"/>, after its sound: a locked door is unlocked; an
        /// unlocked door with a key number is toggled (<see cref="WorldClicks.ToggleDoor"/>, enabled for the call); a lock
        /// whose key can be picked runs its script and is disabled, else a member says the game's line.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/spells/cast.c", "spell_knock")]
        [OriginalBug("B048", "Knock took the cell's row as the cell index modulo the map's height, so it met another cell, mostly no door",
                     "the row is the cell index divided by the map's width (Thomas, 18.12.2026: fix)", "src/game/spells/cast.c:738-739")]
        public static IEnumerable<Request> Knock(GameState g, int column, int sound)
        {
            bool seen = CellInColumn(g, column, out int x, out int y);
            Sound(g, sound);
            if (!seen) yield break;
            var obj = g.Here.Objects.Find(x, y);
            if (obj == null || g.Spells.KnockExempt?.Invoke(g, x, y) == true) yield break;
            if (obj.Kind == CellObjects.KindDoor)
            {
                if ((obj.Flags & DoorLocked) != 0) obj.Flags = (byte)(obj.Flags & ~DoorLocked);
                else if (obj.Arg6 != 0)
                {
                    byte saved = (byte)(obj.Flags & Enabled);
                    obj.Flags |= Enabled;
                    WorldClicks.ToggleDoor(g, x, y, obj);
                    obj.Flags = (byte)((obj.Flags & ~Enabled) | saved);
                }
            }
            else if (obj.Kind == CellObjects.KindLock)
            {
                if (g.Clicks.Pickable(g.Level, obj))
                {
                    yield return Request.Call(TriggerScripts.Run(g, obj.Trigger));
                    obj.Flags = (byte)(obj.Flags & ~Enabled);
                    yield break;
                }
                var t = g.Spells;
                int member = t.RemarkingMember(g);
                if (member >= 0 && t.KnockRemark >= 0) yield return Request.Call(PartySay.Say(g, member, t.KnockRemark));   // B080: nobody says nothing
            }
        }

        /// <summary>
        /// Wizard Eye: its sound, then the party's place moves ahead along the facing in steps of <see cref="WizardEyeStep"/>,
        /// a frame of the world each, until it could not stand there; then the place is put back and the world drawn again.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/spells/cast.c", "spell_wizard_eye")]
        [OriginalBugKept("B053", "decision of the session (docs/architecture.md, Provenance): kept: the party's real place moves for the frames and comes back; the world stands " +
                                 "(spell_cast stops it) and the probe triggers nothing; with frames drawn in between the camera glides with the steps and, when the eye went more than two cells, stands at once on the way back",
                         "src/game/spells/cast.c:794-808")]
        [NotOriginal(NotOriginalKind.Addition, "each frame of the world stands one frame of the game's main loop (GameState.FrameTicks), so the presentation shows it; the original went on as fast as the machine drew")]
        public static IEnumerable<Request> WizardEye(GameState g, int sound)
        {
            int savedX = g.PartyX, savedY = g.PartyY;
            Sound(g, sound);
            var stands = new Out<int>();
            while (true)
            {
                PartyMotion.StepVector(g, WizardEyeStep, g.Facing, out int colStep, out int rowStep);
                g.PartyX += colStep;
                g.PartyY += rowStep;
                yield return Request.Call(PartyMotion.CanStandAt(g, g.PartyY, g.PartyX, PartyMotion.MoverProbe, stands));
                if (stands.Value == 0) break;
                yield return Request.Call(Render(g));
            }
            g.PartyX = savedX;
            g.PartyY = savedY;
            yield return Request.Call(Render(g));
        }

        /// <summary>
        /// Death Spell: <paramref name="kills"/> figures it may slay, its sound, then each figure the rule strikes
        /// (<see cref="SpellStrikes.DeathSpellNext"/>) takes its damage. The caster is not used.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/spells/cast.c", "spell_death_spell")]
        public static IEnumerable<Request> DeathSpell(GameState g, int kills, int sound)
        {
            var ds = new DeathSpellState();
            var hit = new SpellHit();
            Sound(g, sound);
            SpellStrikes.DeathSpellBegin(g, ds, kills);
            while (SpellStrikes.DeathSpellNext(g, ds, hit))
            {
                g.Spells.DeathStrikes?.Invoke(g, hit.Monster);
                yield return Request.Call(CombatFlow.DamageMonster(g, hit.Monster, hit.Damage, 0));
            }
        }

        /// <summary>
        /// The rays of a damage spell from <paramref name="angleFirst"/> to <paramref name="angleLast"/> against the facing
        /// (the rule: <see cref="SpellStrikes.RayFanNext"/>), each figure struck taking its damage; then the sound (the
        /// world's for the game's <see cref="SpellTables.RayWorldSoundKinds"/>, else <paramref name="sound"/>), four frames of
        /// the world, and the rays' records of <paramref name="kind"/> taken away. Step movement is off meanwhile.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/spells/cast.c", "spell_ray_fan")]
        [OriginalBug("B051", "a ray starting outside the map ended the spell at once and left the rays' records in the missiles, where they would stay as standing missiles",
                     "the records of the kind are taken away then too (no sound, no frames)", "src/game/spells/cast.c:850-865")]
        [NotOriginal(NotOriginalKind.Addition, "each frame of the world stands one frame of the game's main loop (GameState.FrameTicks), so the presentation shows it; the original went on as fast as the machine drew")]
        public static IEnumerable<Request> RayFan(GameState g, int angleFirst, int angleLast, int range, int damage, int immunityMask, int markCells, int kind, int sound,
                                                  int originX, int originY)
        {
            var rf = new RayFan();
            var hit = new SpellHit();
            var lit = new HashSet<PlacedObject>();
            bool savedStepMode = g.StepMovement;
            g.StepMovement = false;
            int fired;
            if (g.Spells.RaysStrikeOnce)
            {
                var struck = SpellStrikes.RaysOnce(g, angleFirst, angleLast, range, immunityMask, markCells != 0, kind, originX, originY, lit);
                fired = struck == null ? SpellStrikes.RaysOffMap : SpellStrikes.RaysDone;
                if (struck != null)
                    foreach (int i in struck)
                    {
                        g.Spells.RayStrikes?.Invoke(g, i, kind);
                        yield return Request.Call(CombatFlow.DamageMonster(g, i, damage, 0));
                    }
            }
            else
            {
                SpellStrikes.RayFanBegin(g, rf, angleFirst, angleLast, range, damage, immunityMask, markCells, kind, originX, originY);
                while ((fired = SpellStrikes.RayFanNext(g, rf, hit)) == SpellStrikes.RaysHit)
                    yield return Request.Call(CombatFlow.DamageMonster(g, hit.Monster, hit.Damage, 0));
            }
            if (fired == SpellStrikes.RaysDone)
            {
                var t = g.Spells;
                if (Array.IndexOf(t.RayWorldSoundKinds, kind) >= 0) SoundQueue.Queue(g, g.WorldSoundBase + t.RayWorldSound, SoundQueue.FullVolume, 0, 1);
                else Sound(g, sound);
                yield return Request.Call(Render(g, () => SoundQueue.Flush(g)));       // the first frame shown, snd_sfx_flush_queue
                yield return Request.Call(Render(g));
                yield return Request.Call(Render(g));
                int end = t.RayEndSound?.Invoke(sound) ?? -1;
                yield return Request.Call(end == -1 ? Render(g) : Render(g, () =>
                {
                    Sound(g, end);
                    SoundQueue.Flush(g);
                }));
                SpellStrikes.MissilesRemoveKind(g, kind, lit);
            }
            else SpellStrikes.MissilesRemoveKind(g, kind);         // B051: the original left them
            g.StepMovement = savedStepMode;
        }

        /// <summary>
        /// Flame Strike on figure <paramref name="monster"/>: the rule's explosion record and damage
        /// (<see cref="SpellStrikes.FlameStrikeHit"/>), dealt unless the figure is immune; two sounds over the frames of the
        /// world; the last missile record taken away again.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/spells/cast.c", "spell_flame_strike")]
        [NotOriginal(NotOriginalKind.Addition, "each frame of the world stands one frame of the game's main loop (GameState.FrameTicks), so the presentation shows it; " +
                                               "with no missile left nothing is taken away, where the original stopped with its fatal error")]
        public static IEnumerable<Request> FlameStrike(GameState g, int monster, int sound, int sound2)
        {
            var hit = new SpellHit();
            if (SpellStrikes.FlameStrikeHit(g, monster, hit))
                yield return Request.Call(CombatFlow.DamageMonster(g, hit.Monster, hit.Damage, 0));
            Sound(g, sound);
            for (int frame = 0; frame < g.Spells.FlameStrikeFrames; frame++)
            {
                bool second = frame == g.Spells.FlameStrikeSoundFrame;
                yield return Request.Call(Render(g, () =>
                {
                    if (second) Sound(g, sound2);
                    SoundQueue.Flush(g);
                }));
            }
            if (g.MissileCount > 0) Missiles.Remove(g, g.MissileCount - 1);
        }

        /// <summary>
        /// Turn Undead cast by <paramref name="caster"/> (a paladin as a cleric two levels lower): nothing with the caster's
        /// Invisibility to Undead. 1d20 is the roll, 2d6 the figures it may affect. Each undead figure in a cell in view and
        /// less than ten cells away on both axes and not absent is looked up in the game's table by hit dice and level: a
        /// negative entry destroys it (the first -2 of a hit dice in the cast lets 2d4 more of that hit dice be affected beyond
        /// the 2d6), else it flees when the entry is not above the roll (a type with bit 4 lowers the roll by 4 for the rest of
        /// the cast). Each figure affected uses one of the 2d6, or when they are used up one of its hit dice's 2d4.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/spells/cast.c", "spell_turn_undead")]
        [OriginalBug("B052", "(a) party_class_level was called with its arguments swapped, so the level came from member 1 or 3 in the class numbered as the caster, mostly 1; " +
                             "(b) the 2d4 more of a hit dice were never counted down but rolled anew at each destruction of a -2 entry, so every figure of those hit dice went, " +
                             "and a figure affected through them took the 2d6 below 0, which then let every later figure through; " +
                             "(c) the table's index was not bounded",
                     "(a) the caster's cleric or paladin level; (b) each figure affected uses one of the 2d6 while any are left, else one of its hit dice's 2d4, " +
                     "which is rolled once per hit dice and cast (Thomas, 18.12.2026: roll once; the cast draws fewer random numbers than the original's); " +
                     "(c) an index below 0 reads entry 0, above the table its last entry (Thomas, 18.12.2026: fix all three)", "src/game/spells/cast.c:914-931")]
        [OriginalBug("DF-E37", "found in the fork's port, not in revenloft-re's list: a type of 0 hit dice read the counter before the five, and a -2 entry for 6 hit dice or more wrote " +
                               "behind them, over the cast's other locals",
                     "such hit dice have no counter; their 2d4 is still rolled, once per hit dice and cast as every 2d4 since B052 (b) (forced: C# cannot read or write behind the array)", "src/game/spells/cast.c:922, :926")]
        [OriginalBug("DF-E36", "found in the fork's port, not in revenloft-re's list: the loop took absent figures too (dead, or away at this hour), so an undead figure that died " +
                               "in a cell in view was destroyed again, with its death scripts and experience",
                     "Thomas, 18.12.2026: fixed - absent figures (dead ones are absent or back elsewhere alive) are passed over", "src/game/spells/cast.c:916-919")]
        [NotOriginal(NotOriginalKind.Addition, "a figure whose cell lies outside the map is not in view; a game without the table turns nothing")]
        public static IEnumerable<Request> TurnUndead(GameState g, int caster, bool isPaladin)
        {
            var table = g.Spells.TurnUndeadTable;
            if ((g.Party[caster].Effects & CombatRules.EffectInvisibleToUndead) != 0) yield break;
            var remainingByHd = new int[5];
            var rolled = new HashSet<int>();      // B052 (b): the hit dice whose 2d4 this cast has rolled
            int roll = Dice.Roll(g.Random, 1, 0x14, 0, 0);
            int turnLevel = isPaladin ? CombatRules.ClassLevel(g, ItemRules.ClassPaladin, caster) - 2    // B052 (a): the original swapped the arguments
                                      : CombatRules.ClassLevel(g, ItemRules.ClassCleric, caster);
            int turnBudget = Dice.Roll(g.Random, 2, 6, 0, 0);
            if (table.Length == 0) yield break;
            var cells = g.Here.Data.Cells;
            var monsters = g.Here.Monsters;
            for (int mon = 0; mon < monsters.Count; mon++)
            {
                var m = monsters[mon];
                var type = g.TypeOf(mon);
                if (m.Absent) continue;                                                                 // DF-E36
                if (m.Cell < 0 || m.Cell >= cells.Length || !cells[m.Cell].InView) continue;
                if (!type.IsUndead) continue;
                int dx = g.PartyX - m.Col, dy = g.PartyY - m.Row;
                if (Math.Abs(dy) >= TenCells || Math.Abs(dx) >= TenCells) continue;
                int hitDice = type.HitDice;
                int tableIndex = Math.Max(0, Math.Min(table.Length - 1, 12 - hitDice + turnLevel));     // B052 (c)
                bool counter = hitDice >= 1 && hitDice < 6 && remainingByHd[hitDice - 1] != 0;          // DF-E37: hit dice 0 has none
                if (turnBudget != 0 || counter)
                {
                    if (table[tableIndex] < 0)
                    {
                        Spend(ref turnBudget, remainingByHd, hitDice);
                        yield return Request.Call(CombatFlow.DamageMonster(g, mon, m.Hp, 0));
                        if (table[tableIndex] == -2 && rolled.Add(hitDice))                               // B052 (b): once per hit dice and cast
                        {
                            int more = Dice.Roll(g.Random, 2, 4, 0, 0);
                            if (hitDice >= 1 && hitDice <= remainingByHd.Length) remainingByHd[hitDice - 1] = more;     // DF-E37: kept for 1 to 5 only
                        }
                    }
                    else
                    {
                        if (CombatRules.Proof(g, type, TurnHarder)) roll -= 4;
                        if ((type.Immunity & g.Spells.TurnsNone) != 0) roll = 0;
                        if (table[tableIndex] <= roll)
                        {
                            Spend(ref turnBudget, remainingByHd, hitDice);
                            m.Flags |= PlacedObject.FleesBit;
                        }
                    }
                }
            }
        }

        // B052 (b): a figure affected uses one of the 2d6 while any are left, else one of its hit dice's 2d4 (the original
        // always took one from the 2d6, below 0 too).
        static void Spend(ref int budget, int[] remainingByHd, int hitDice)
        {
            if (budget > 0) budget--;
            else if (hitDice >= 1 && hitDice <= remainingByHd.Length && remainingByHd[hitDice - 1] > 0) remainingByHd[hitDice - 1]--;
        }

        /// <summary>Every present figure of an undead type gets flag 0x200 (no test of sight). No code calls it in the original.</summary>
        [PortedFrom("revenloft-re", "src/game/spells/cast.c", "spell_mark_undead")]
        public static void MarkUndead(GameState g)
        {
            var monsters = g.Here.Monsters;
            for (int mon = 0; mon < monsters.Count; mon++)
                if (!monsters[mon].Absent && g.TypeOf(mon).IsUndead) monsters[mon].Flags |= MarkedBit;
        }

        /// <summary>
        /// A frame of the world while it stands (world_step_and_render, gfx_present_page): the game's world step and render,
        /// then the frame shown for one frame of the main loop.
        /// </summary>
        [NotOriginal(NotOriginalKind.Addition, "the frame stands one frame of the game's main loop (GameState.FrameTicks), so the presentation shows it; the original went on as fast as the machine drew")]
        public static IEnumerable<Request> Render(GameState g, Action shown = null)
        {
            if (g.Story != null) yield return Request.Call(g.Story.WorldStepAndRender());
            shown?.Invoke();        // what the original does right after gfx_present_page (the sound queue's flush): with the frame, before its wait
            yield return Request.Frame(g.FrameTicks);
        }

        // snd_sfx_queue(combat base + sound, 0xff, 0, 1); -1 none.
        public static void Sound(GameState g, int sound)
        {
            if (sound >= 0) SoundQueue.Queue(g, g.CombatSoundBase + sound, SoundQueue.FullVolume, 0, 1);
        }
    }
}
