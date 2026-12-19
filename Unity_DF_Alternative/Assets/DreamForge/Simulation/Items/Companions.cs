// SPDX-License-Identifier: GPL-3.0-only
// The companions who join and leave the party in conversations (revenloft-re src/game/script/dialogue.c, the rule part
// of party_npc_join): the templates of the built-in characters (GameState.NpcTemplates), loading one into a party slot,
// storing a member back into its template, the free slot, replacing a member and handing its items to the newcomer.
// The template number is the next script word, read only when the slot is known. Choosing whom to drop and the
// farewell are the screen's and the game's.
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Formats;

namespace DreamForge.Simulation
{
    public static class Companions
    {
        // Status bits, class and caster codes (revenloft-re include/codes.h MEMBER_*, CLASS_*, CASTER_*).
        public const int Guest = 0x80, Dead = 0x4000, Gone = 0x8000;
        const int ClassPaladin = 1, ClassCleric = 3, ClassMage = 4;
        const int CasterPriest = 1, CasterMage = 2, CasterPaladin = 4;

        /// <summary>
        /// The template named by the next script word becomes party slot <paramref name="who"/>: the whole record copied,
        /// its run-time part (hand times on, from +0x10b: identified bits, caster bits, effects and their timers, the
        /// extra hit points) cleared, THAC0 computed again, the caster bits set (a paladin in the first class slot, a mage
        /// in any, a cleric in any) with a paladin's and each cleric class's priest book opened for its level, a mage given <see cref="ItemTables.MageItem"/> in pack slot 0, and the slot marked a
        /// companion. A template number outside the templates leaves the slot as it was (false).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/script/dialogue.c", "party_load_npc_template")]
        [OriginalBug("DF-E19", "found in the fork's port, not in revenloft-re's list: the template number was not checked and could copy what lies behind the ten templates",
                     "a number outside the templates changes nothing", "src/game/script/dialogue.c:256-257")]
        public static bool LoadTemplate(GameState g, int who) => Load(g, who, DialogueRules.Next(g));

        // Whether the script's template number names one of the templates (DF-E19).
        static bool IsTemplate(GameState g, int template) => template >= 0 && template < g.NpcTemplates.Length && g.NpcTemplates[template] != null;

        // party_load_npc_template after its script word: template <paramref name="template"/> into slot <paramref name="who"/>.
        static bool Load(GameState g, int who, int template)
        {
            if (!IsTemplate(g, template)) return false;
            var m = g.NpcTemplates[template].Copy();
            ClearRunTime(m, g.SaveLayout);
            g.Party[who] = m;
            m.Thac0 = Advancement.Thac0(g, who);
            m.Caster = 0;
            if (m.ClassIds[0] == ClassPaladin)
            {
                m.Caster |= CasterPaladin;
                SpellBooks.InitPaladin(g, who, m.Levels[0]);
            }
            if (m.ClassIds[0] == ClassMage || m.ClassIds[1] == ClassMage || m.ClassIds[2] == ClassMage)
            {
                if (g.Items.MageItem != -1) m.Items[0] = g.Items.MageItem;
                m.Caster |= CasterMage;
            }
            for (int k = 0; k < Character.Classes; k++)
                if (m.ClassIds[k] == ClassCleric)
                {
                    m.Caster |= CasterPriest;
                    SpellBooks.InitCleric(g, who, m.Levels[k]);
                }
            m.Status |= Guest;
            return true;
        }

        // memset(m->hand_cooldown, 0, ...): every field from +0x10b to the record's end (the spell books lie before it and stay),
        // the raw bytes no field names (+0x11b, +0x1f6 on) included, so a saved companion carries nothing of its template's run;
        // also a new party's members 0 and 1 (NewParty.Init).
        internal static void ClearRunTime(Character m, SaveLayout layout)
        {
            if (m.Record != null && layout != null && layout.HandCooldownAt >= 0 && layout.HandCooldownAt < m.Record.Length)
                System.Array.Clear(m.Record, layout.HandCooldownAt, m.Record.Length - layout.HandCooldownAt);
            System.Array.Clear(m.HandCooldown, 0, m.HandCooldown.Length);
            m.TempHitPoints = 0;
            m.ArmourAbsorb = m.StrengthBoost = m.DexBoost = 0;
            m.Identified = 0;
            m.Caster = 0;
            m.Effects = 0;
            System.Array.Clear(m.EffectTimer, 0, m.EffectTimer.Length);
            System.Array.Clear(m.HandReady, 0, m.HandReady.Length);
            System.Array.Clear(m.LastDamage, 0, m.LastDamage.Length);
            System.Array.Clear(m.ItemStrengthSaved, 0, m.ItemStrengthSaved.Length);
            m.GiantStrengthSaved = 0;
            m.ItemEffects = 0;
            System.Array.Clear(m.ItemTimer, 0, m.ItemTimer.Length);
            m.AbsorbExtra = 0;
            m.StrengthDrainTick = 0;
            m.SpellLevelShown = m.SpellFirstShown = 0;
            m.StoneskinCount = 0;
        }

        /// <summary>Party slot <paramref name="slot"/> is written back into the template of the same name, its items all empty; nothing when no template has the name.</summary>
        [PortedFrom("revenloft-re", "src/game/script/dialogue.c", "npc_store_template")]
        public static void StoreTemplate(GameState g, int slot)
        {
            for (int k = 0; k < g.NpcTemplates.Length; k++)
            {
                if (g.NpcTemplates[k]?.Name != g.Party[slot].Name) continue;
                var t = g.Party[slot].Copy();
                for (int i = 0; i < t.Items.Length; i++) t.Items[i] = -1;
                g.NpcTemplates[k] = t;
                return;
            }
        }

        /// <summary>The template of the next script word joins in the first empty party slot; false (nothing read) when the party is full.</summary>
        [PortedFrom("revenloft-re", "src/game/script/dialogue.c", "party_npc_join_free_slot")]
        public static bool JoinFreeSlot(GameState g)
        {
            for (int slot = 0; slot < GameState.PartySize; slot++)
            {
                if (g.Party[slot] != null && (g.Party[slot].Status & Gone) == 0) continue;
                LoadTemplate(g, slot);
                return true;
            }
            return false;
        }

        /// <summary>
        /// Member <paramref name="chosen"/>'s 21 items and identified bits go into the hand-over buffer
        /// (<see cref="DialogueState.HandoverItems"/>), as when the player has chosen whom to drop.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/script/dialogue.c", "dialogue_choose_member_to_drop")]
        public static void TakeHandOver(GameState g, int chosen)
        {
            var d = g.Dialogue;
            System.Array.Copy(g.Party[chosen].Items, d.HandoverItems, Character.ItemSlots);
            d.HandoverIdentified = g.Party[chosen].Identified;
        }

        /// <summary>
        /// The template of the next script word takes party slot <paramref name="replaced"/>, which the player chose: the
        /// member's magic is dispelled, the template loaded, the hand-over buffer (filled before by
        /// <see cref="TakeHandOver"/>) given to the newcomer; the container window of the slot closes (DF-E54). A word that
        /// names no template changes nothing (DF-E19).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/script/dialogue.c", "party_npc_replace")]
        [OriginalBug("DF-E19", "found in the fork's port, not in revenloft-re's list: the template number was not checked and could copy what lies behind the ten templates",
                     "a number outside the templates changes nothing: it is read before the replaced member's magic is dispelled (review finding N11, 18.12.2026)", "src/game/script/dialogue.c:1079-1084")]
        [OriginalBug("DF-E54", "found by the review of 18.12.2026 (N10), not in revenloft-re's list: the replaced member's open container window stayed open, so the newcomer's inventory " +
                               "took items from and into the container that had gone to the floor",
                     "Thomas, 18.12.2026: fixed - the slot's container window closes when the newcomer takes it", "src/game/script/dialogue.c:1079-1084")]
        public static IEnumerable<Request> Replace(GameState g, int replaced)
        {
            int template = DialogueRules.Next(g);
            if (!IsTemplate(g, template)) yield break;          // DF-E19: no template, nothing dispelled, nothing handed over
            MemberEffects.DispelMagic(g, replaced);
            Load(g, replaced, template);
            g.OpenContainers[replaced] = OpenContainer.Closed;     // DF-E54
            yield return Request.Call(ReceiveHandedItems(g, replaced));
        }

        /// <summary>
        /// The hand-over buffer goes to member <paramref name="member"/>: the twelve pack items each into the first free
        /// pack slot with its identified bit, or dropped at the party when the pack is full; <see cref="ItemTables.MageItem"/>
        /// in the pack is neither handed over nor dropped; the nine equipment slots are always dropped.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/script/dialogue.c", "party_receive_handed_items")]
        public static IEnumerable<Request> ReceiveHandedItems(GameState g, int member)
        {
            var d = g.Dialogue;
            var inv = g.Party[member].Items;
            for (int k = 0; k < Character.BackpackSlots; k++)
            {
                int item = d.HandoverItems[k], identified = d.HandoverIdentified >> k & 1;
                if (item == -1 || item == g.Items.MageItem) continue;
                int j;
                for (j = 0; j < Character.BackpackSlots; j++)
                {
                    if (inv[j] != -1) continue;
                    inv[j] = item;
                    PartyInventory.SetSlotIdentified(g, member, j, identified);
                    break;
                }
                if (j == Character.BackpackSlots) yield return Request.Call(DropAtParty(g, item, identified));
            }
            for (int k = Character.BackpackSlots; k < Character.ItemSlots; k++)
                if (d.HandoverItems[k] != -1) yield return Request.Call(DropAtParty(g, d.HandoverItems[k], d.HandoverIdentified >> k & 1));
        }

        // floor_item_drop(0x80, item, identified, party_x, party_y, 1, 0), with the game's check of the item.
        static IEnumerable<Request> DropAtParty(GameState g, int item, int identified) =>
            FloorItems.DropChecked(g, FloorItems.PartyDropColumn, item, identified, g.PartyX, g.PartyY, true, false);
    }
}
