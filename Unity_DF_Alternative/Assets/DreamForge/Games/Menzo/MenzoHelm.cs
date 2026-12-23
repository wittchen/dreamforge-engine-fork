// SPDX-License-Identifier: GPL-3.0-only
// Menzoberranzan: the helm that is put together from parts (ItemTables.Helms, ItemTables.Joins) and what it gives while it is
// on a head. Only the head slot counts; MenzoHooks.SlotChanged calls On and Off whenever that slot changes.
using System;
using DreamForge.Core;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public static class MenzoHelm
    {
        /// <summary>The level from which the helm gives strength, and the one from which it gives dexterity too; how much of each.</summary>
        const int StrengthLevel = 2, DexterityLevel = 3, StrengthGiven = 1, DexterityGiven = 2;
        /// <summary>Where the strength really given is kept: the second of the two strengths in the member's record, which this game does not use otherwise. The original's saves have 0 there and one point given, so none given is kept as -1.</summary>
        const int Given = 1, NoneGiven = -1;

        /// <summary>The level of helm <paramref name="item"/>, 1 to 3; 0 for any other item.</summary>
        [PortedFrom("menzo-code2", "0x00038d8c")]
        public static int Level(GameState g, int item) => Array.IndexOf(g.Items.Helms, item) + 1;

        /// <summary>Helm <paramref name="item"/> is on the head of member <paramref name="member"/> now: strength from level 2 on, up to the highest there is, dexterity at level 3.</summary>
        [PortedFrom("menzo-code2", "0x00024870")]
        [OriginalBug("DF-E274", "Menzoberranzan took a point of strength away with the helm even when a strength of 20 had let it give none, so each putting on and taking off cost a point for good",
                     "owner, 22 December 2026: fixed - what was really given is kept in the member's record, and exactly that goes with the helm", "0x00024870, 0x000247b8")]
        public static void On(GameState g, int member, int item)
        {
            var c = g.Party[member];
            int level = Level(g, item);
            if (level >= StrengthLevel)
            {
                int given = PartyInventory.AddStrength(g, member, StrengthGiven);
                c.ItemStrengthSaved[Given] = given == 0 ? NoneGiven : given;
            }
            if (level >= DexterityLevel) c.Ability[PartyInventory.Dexterity] = (c.Ability[PartyInventory.Dexterity] + DexterityGiven) & 0xFF;
            if (!(g.Story is MenzoHooks h)) return;
            for (int k = 0; k < PutAway.Length; k++)
            {
                if (h.HelmKept[k] - g.Clock.GameClock > 0)
                {
                    MemberEffects.Set(c, PutAway[k]);
                    c.EffectTimer[PutAway[k]] = h.HelmKept[k];
                }
                h.HelmKept[k] = 0;
            }
            Refresh(g);
        }

        /// <summary>Helm <paramref name="item"/> has left the head of member <paramref name="member"/>: exactly what it gave goes.</summary>
        [PortedFrom("menzo-code2", "0x000247b8")]
        public static void Off(GameState g, int member, int item)
        {
            var c = g.Party[member];
            int level = Level(g, item);
            if (level >= StrengthLevel)
            {
                int given = c.ItemStrengthSaved[Given];
                PartyInventory.AddStrength(g, member, given == 0 ? -StrengthGiven : given == NoneGiven ? 0 : -given);
            }
            c.ItemStrengthSaved[Given] = 0;
            if (level >= DexterityLevel) c.Ability[PartyInventory.Dexterity] = (c.Ability[PartyInventory.Dexterity] - DexterityGiven) & 0xFF;
            if (!(g.Story is MenzoHooks h)) return;
            for (int k = 0; k < PutAway.Length; k++)
                if (c.HasEffect(PutAway[k]))
                {
                    h.HelmKept[k] = c.EffectTimer[PutAway[k]];
                    MemberEffects.Clear(c, PutAway[k]);
                    c.EffectTimer[PutAway[k]] = 0;
                }
            for (int k = 0; k < NeededLevel.Length; k++) c.MageSpells[FirstSpell + k] = Unknown;
            if (!Array.Exists(c.MageSpells[(FirstSpell + NeededLevel.Length)..(FirstSpell + c.SpellsPerLevel - 1)], cell => cell != Unknown)) c.Caster &= ~CastsUnread;
            SpellPanels.Changed(g, member);
        }

        // ---- the four powers: cells of the mage book's seventh level, cast from the spell panel

        /// <summary>The first of the four, and the level of the helm each needs.</summary>
        const int FirstSpell = MenzoSpellCasts.HelmPoison;
        static readonly int[] NeededLevel = { 1, 2, 3, 3 };
        /// <summary>The two effects that come and go with the helm: the ward against poison and the one some figures shun.</summary>
        static readonly int[] PutAway = { Ward, Shunned };
        const int Ward = 0x2e, Shunned = 0x32;
        const byte Ready = 0x11, Unknown = 0xff;
        const int CastsUnread = 8, LightningHours = 24, GustHours = 8;

        /// <summary>The powers that are free again are ready for whoever wears the helm: the ward and the shunning while nobody has their effect, the two others after their hours.</summary>
        [PortedFrom("menzo-code2", "0x00014c1c, 0x00038d8c")]
        [OriginalBug("DF-E439", "nobody marked the wearer as one who casts, so a member without spells of their own had no icon and could not use the helm's powers",
                     "Thomas, 22.12.2026: the wearer has the icon while the helm is on", "0x00024870, 0x00014c1c")]
        [OriginalBug("DF-E440", "the first look after the program's start filled every power whatever its hours, and the marks that the ward and the shunning still work were never set, as they were compared with the spells' numbers instead of the effects'",
                     "Thomas, 22.12.2026: the hours hold after loading too, the ward comes back once it has ended, and the figures that shun it keep away", "0x00014c1c, 0x0001b08e, 0x0002fb00")]
        public static void Refresh(GameState g)
        {
            if (!(g.Story is MenzoHooks h)) return;
            foreach (var c in g.Party)
            {
                if (c == null || (c.Status & ItemRules.StatusGone) != 0) continue;
                int level = Level(g, c.Items[PartyInventory.SlotHead]);
                if (level == 0) continue;
                for (int k = 0; k < NeededLevel.Length; k++)
                    if (level >= NeededLevel[k] && Free(g, h, k)) c.MageSpells[FirstSpell + k] = Ready;
                c.Caster |= CastsUnread;
            }
        }

        static bool Free(GameState g, MenzoHooks h, int power) => power switch
        {
            0 => !Works(g, Ward),
            1 => h.HelmWait[0] == 0,
            2 => h.HelmWait[1] == 0,
            _ => !Works(g, Shunned),
        };

        // Whether a member has the effect; an empty place's record is all set.
        internal static bool Works(GameState g, int effect) => Array.Exists(g.Party, c => c != null && (c.Status & ItemRules.StatusGone) == 0 && c.HasEffect(effect));

        /// <summary>One of the two powers with hours of their own has been used.</summary>
        [PortedFrom("menzo-code2", "0x0001ce80")]
        public static void Spent(GameState g, int spell)
        {
            if (!(g.Story is MenzoHooks h)) return;
            if (spell == MenzoSpellCasts.HelmLightning) h.HelmWait[0] = LightningHours;
            else h.HelmWait[1] = GustHours;
        }

        /// <summary>The clock has gone on, in play or in a rest: with each full hour the figures' rules run (<see cref="MenzoPresence.HourPassed"/>) and the powers' hours go down, at midnight the item that shoots once a day may shoot again.</summary>
        [PortedFrom("menzo-code2", "0x00047ea4, 0x0003102c, 0x00014df8")]
        public static void ClockWentOn(GameState g)
        {
            if (!(g.Story is MenzoHooks h)) return;
            int hour = g.Clock.TimeOfDay >> 16, before = h.Hour;
            h.Hour = hour;
            if (before < 0 || before == hour) return;
            MenzoPresence.HourPassed(g, before);
            for (int k = 0; k < h.HelmWait.Length; k++) if (h.HelmWait[k] > 0) h.HelmWait[k]--;
            if (hour == 0) h.DayShotUsed = false;
            Refresh(g);
        }
    }
}
