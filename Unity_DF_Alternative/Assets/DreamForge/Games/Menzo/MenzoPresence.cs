// SPDX-License-Identifier: GPL-3.0-only
// Menzoberranzan: which figures of a level are there when the party enters it, by the hour and the quest flags the story
// sets.
using DreamForge.Core;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public static class MenzoPresence
    {
        /// <summary>The figure types below this one are hostile.</summary>
        internal const int FirstPeacefulType = 0x20;
        /// <summary>The type that is under the open sky only at night: gone at the hours 4 to 14.</summary>
        const int NightType = 0x19;
        /// <summary>The hour at which the night's figures vanish under the open sky, and the last one <see cref="NightType"/> stays away.</summary>
        const int Dawn = 4, LastDayHour = 14;

        /// <summary>
        /// Every figure of the current level is present unless a rule keeps it away: a hostile one without hit points, the
        /// night's type by day under the open sky (it also loses its hit points), and the types whose quest flags say so.
        /// </summary>
        [PortedFrom("menzo-code2", "0x0002c424, 0x0002d6ec")]
        public static void Set(GameState g)
        {
            int hour = g.Clock.TimeOfDay >> 16;
            foreach (var m in g.Here.Monsters)
            {
                // A dead figure is no enemy here (0x00038c74): it comes back into sight as a body.
                bool away = m.Type < FirstPeacefulType && !m.Dead && m.Hp < 1 || KeptAway(g, m.Type);
                if (m.Type == NightType && UnderSky(g) && hour >= Dawn && hour <= LastDayHour)
                {
                    m.Hp = 0;
                    away = true;
                }
                m.Absent = away;
            }
            if (hour == Dawn) NightEnds(g);     // arriving counts as a new hour
        }

        static bool KeptAway(GameState g, int type)
        {
            bool Flag(int i) => g.TestQuestFlag(i) != 0;
            switch (type)
            {
                case 0x20: return Flag(0x34) || !Flag(0x45);
                case 0x21:
                case 0x39: return Flag(5) || Flag(0xf);
                case 0x22: return !Flag(0x1c) || Flag(0x2d);
                case 0x28: return true;
                case 0x32: return Flag(0x34) || Flag(0x45);
                case 0x33: return Flag(0) || Flag(0xa);
                case 0x36: return Flag(2) || Flag(0xc);
                case 0x37: return Flag(3) || Flag(0xd);
                case 0x38: return Flag(4) || Flag(0xe);
                case 0x3b: return Flag(0x3a);
                case 0x3c: return Flag(6) || Flag(0x10);
                case 0x3d: return Flag(0x53);
                case 0x3f: return Flag(0x5b);
                case 0x44: return Flag(0x4c) && Flag(0x4a);
                case 0x45: return Flag(0x4b);
                case 0x47: return Flag(7) || Flag(0x11);
                case 0x49: return Flag(8) || Flag(0x12);
                default: return false;
            }
        }

        /// <summary>The clock went from hour <paramref name="before"/> to the present one: figures kept on the floor may rise again, and at the fourth hour the night's figures vanish under the open sky.</summary>
        [PortedFrom("menzo-code2", "0x00032c78, 0x00038c9c, 0x0002f730")]
        public static void HourPassed(GameState g, int before)
        {
            int hour = g.Clock.TimeOfDay >> 16;
            if (hour == before || g.Here == null) return;
            foreach (var m in g.Here.Monsters) m.Flags &= ~FigureWalk.KeptDownBit;
            if (hour == Dawn) NightEnds(g);
        }

        static void NightEnds(GameState g)
        {
            if (!UnderSky(g)) return;
            foreach (var m in g.Here.Monsters)
            {
                if (m.Absent || m.Dead || m.Type != NightType && (m.Type < 0x1b || m.Type > 0x1e)) continue;
                m.Hp = 0;
                m.Absent = true;
            }
        }

        static bool UnderSky(GameState g) => g.Here.Data.Header.Sky != ViewLayout.NoSky;
    }
}
