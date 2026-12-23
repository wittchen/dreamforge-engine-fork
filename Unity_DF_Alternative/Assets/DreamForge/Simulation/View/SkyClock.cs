// SPDX-License-Identifier: GPL-3.0-only
// The light of the 3D view and the sky through the hours (revenloft-re src/engine/view/sky.c, src/game/level/load.c):
// a level without a sky takes its own ambient light and boost when it is entered; on a level with a sky every new hour
// sets the darkness of the hour and moves the sun or moon of the level's sky set. The state holds what the original's
// globals hold; the presentation rebuilds its shading from the scene frame (shade_build_table).
using System;
using DreamForge.Core;
using DreamForge.Formats;

namespace DreamForge.Simulation
{
    public static class SkyClock
    {
        /// <summary>The night pictures the moon goes through, one a night (g_sky_next_night_picture modulo 8).</summary>
        public const int NightPictures = 8;

        /// <summary>Sets the ambient light, kept to 0..10.</summary>
        [PortedFrom("revenloft-re", "src/engine/view/sky.c", "shade_set_ambient")]
        public static void SetAmbient(GameState g, int level) => g.Ambient = Math.Max(0, Math.Min(10, level));

        /// <summary>Sets the scripted light boost, kept to 0..8.</summary>
        [PortedFrom("revenloft-re", "src/engine/view/sky.c", "shade_set_boost")]
        public static void SetBoost(GameState g, int boost) => g.LightBoost = Math.Max(0, Math.Min(8, boost));

        /// <summary>
        /// The light part of entering level <paramref name="level"/>, after the level is read: a level without a sky takes
        /// its ambient light and boost from the game's level table; then the sky is updated as for a new hour.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/level/load.c", "level_enter")]
        public static void EnterLevel(GameState g, int level)
        {
            var v = g.ViewLayout;
            if (g.Here != null && v != null && g.Here.Data.Header.Sky == ViewLayout.NoSky)
            {
                SetAmbient(g, At(v.AmbientByLevel, level));
                SetBoost(g, At(v.BoostByLevel, level));
            }
            g.SkyLastHour = -1;
            HourlyUpdate(g);
        }

        /// <summary>
        /// Keeps the time of day's hour to 0..23 (0xFFFF counts as 23). At a new hour on a level with a sky: object 0 of
        /// the level's sky set becomes the sun by day (the hour's darkness below 10, or the layout's hours), else the night picture, chosen once a
        /// night from the next of the eight (the random numbers are seeded from the raw ticks then); it goes to the hour's
        /// compass angle and row, and the ambient light becomes the hour's darkness.
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/view/sky.c", "sky_hourly_update")]
        [PortedFrom("menzo-code2", "0x00047ea4")]
        [NotOriginal(NotOriginalKind.Addition, "without a current level, a view layout or the level's sky set (a game without one) only the hour is kept; the original always has them")]
        [NotOriginal(NotOriginalKind.Addition, "the shading table (shade_build_table) is not rebuilt here: the presentation builds it from the scene frame's light")]
        [OriginalBugKept("DF-E56", "found by the review of the fork's code, not in revenloft-re's list: the night picture is written into the sky object only when it is chosen, once a night, " +
                                   "so a level of another sky set entered later the same night keeps the sun standing at the night's place (Thomas, 18.12.2026: as the original, marked)",
                         "src/engine/view/sky.c:256-263")]
        public static void HourlyUpdate(GameState g)
        {
            var c = g.Clock;
            int hour = RowShade.HourOf(c.TimeOfDay);
            c.TimeOfDay = (hour << 16) + (c.TimeOfDay & 0xFFFF);
            if (hour == g.SkyLastHour) return;
            var v = g.ViewLayout;
            int set = g.Here != null ? g.Here.Data.Header.Sky : ViewLayout.NoSky;
            if (set != ViewLayout.NoSky && v != null && set < g.SkyObjects.Length && g.SkyObjects[set].Length > 0)
            {
                var o = g.SkyObjects[set];
                short picture = o[0].Picture;
                if (v.NightFrom < 0 ? v.HourDarkness[hour] < 10 : hour < v.NightFrom && hour >= v.NightUntil)
                {
                    picture = (short)v.SunPicture;
                    g.SkyNightPicture = -1;
                }
                else if (g.SkyNightPicture == -1)
                {
                    g.Random.Seed(c.Ticks);
                    g.SkyNightPicture = g.SkyNextNightPicture;
                    picture = (short)g.SkyNightPicture;
                    g.SkyNextNightPicture = (g.SkyNextNightPicture + 1) % NightPictures;
                }
                o[0] = new SkyObject(picture, (short)v.HourSunAngle[hour], o[0].Width, (short)v.HourSunRow[hour]);
                g.Ambient = v.HourDarkness[hour];
            }
            g.SkyLastHour = hour;
        }

        /// <summary>The light the party brings: 8 while a living member has a light effect (0x2 or 0x400) or a member not gone carries one of the game's lights (<see cref="ItemTables.LightItems"/>) or one that is switched on, else 0.</summary>
        [PortedFrom("revenloft-re", "src/engine/view/sky.c", "light_party_boost")]
        [PortedFrom("menzo-code2", "0x00047c1c")]
        [PortedFrom("prophet-code2", "0x000558a0, 0x000445d0")]
        [OriginalBug("DF-E202", "Menzoberranzan counted the lights as they went into and out of a hand or the pack and missed some ways (a double click on the portrait), so it stayed bright without a light or dark with one",
                     "it is bright while a member not gone carries one (decision of the session)", "0x00036134, 0x00023d30, 0x00035e50")]
        [NotOriginal(NotOriginalKind.Addition, "a party slot without a member (no save read) brings no light; the original always has its four records")]
        public static int PartyLight(GameState g)
        {
            int boost = 0;
            for (int i = 0; i < GameState.PartySize; i++)
            {
                var c = g.Party[i];
                if (c == null) continue;
                if (c.Status < LivingBelow && (c.Effects & LightEffects) != 0
                    || c.Status != ItemRules.StatusGone && CarriesOneOf(c, g.Items.LightItems, g.Items.LightOnlyInHands)) boost = PartyLightBoost;
            }
            if (g.Items.LightHelm != -1 && PartyInventory.WearsHelm(g, g.Items.LightHelm)) boost = PartyLightBoost;
            return SwitchedItems.GroupOn(g, SwitchGroup.Light) ? PartyLightBoost : boost;
        }

        /// <summary>
        /// The darkness the party brings: 8 while it carries something switched on that darkens (<see cref="SwitchGroup.Darkness"/>) or a living member is under a spell that does (<see cref="SpellTables.DarkeningEffects"/>), else 0. It
        /// takes from the walls near the party as many shade steps as a light spell gives them, so the two cancel each other out.
        /// </summary>
        [PortedFrom("menzo-code2", "0x00047c1c")]
        public static int PartyDarkness(GameState g) =>
            SwitchedItems.GroupOn(g, SwitchGroup.Darkness) || Array.Exists(g.Party, c => c != null && c.Status < LivingBelow && Array.Exists(g.Spells.DarkeningEffects, c.HasEffect)) ? PartyLightBoost : 0;

        // Whether member c has one of items in a slot, or only in a hand (not looking into containers).
        static bool CarriesOneOf(Character c, int[] items, bool inHands)
        {
            foreach (int item in items)
                if (inHands ? c.Items[PartyInventory.SlotHand0] == item || c.Items[PartyInventory.SlotHand1] == item : Array.IndexOf(c.Items, item) >= 0) return true;
            return false;
        }

        /// <summary>A member below this status is alive (<see cref="CombatRules.StatusDead"/>); the effects that light (the mage's and the priest's Light); the light they bring.</summary>
        const int LivingBelow = CombatRules.StatusDead, LightEffects = 1 << MemberEffects.EffectLight | 1 << MemberEffects.EffectPriestLight, PartyLightBoost = 8;

        static int At(int[] table, int i) => i >= 0 && i < table.Length ? table[i] : 0;
    }
}
