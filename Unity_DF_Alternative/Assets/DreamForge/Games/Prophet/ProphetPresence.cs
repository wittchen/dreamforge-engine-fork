// SPDX-License-Identifier: GPL-3.0-only
// Stone Prophet: which figures of a level are there when the party enters it, by the quest flags the story sets.
using DreamForge.Core;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public static class ProphetPresence
    {
        const int WispBearer = 0, ShapeChanger = 0x11;

        /// <summary>
        /// Every figure of the current level is present unless a rule keeps it away: a hostile one without hit points, one
        /// that has taken a fixture's shape, and the types whose quest flags say so.
        /// </summary>
        [PortedFrom("prophet-code2", "0x00032608, 0x00033e24")]
        public static void Set(GameState g, bool loading)
        {
            var figures = g.Here.Monsters;
            for (int i = 0; i < figures.Count; i++)
            {
                var m = figures[i];
                m.Absent = false;
                bool away = ProphetFigures.Hostile(g, m) && m.Hp < 1 || KeptAway(g, m);
                if (m.Type == ShapeChanger && !away)
                {
                    if (g.Here.Fixtures.Exists(f => f.Row == m.Row && f.Col == m.Col)) away = true;
                    else if (!loading)
                    {
                        ProphetFigures.BecomeFixture(g, m);
                        away = true;
                    }
                }
                m.Absent = away;
                if (m.Type == 0x32) Leave(g, m, 0x70, 0xc, 7, 0x41);
                else if (m.Type == 0x4e) Leave(g, m, 0x71, 0x1c, 0x2a, 0x4c);
            }
        }

        // With the flag on and the party within four cells by four from there on, a fixture stands in the figure's place, once.
        [PortedFrom("prophet-code2", "0x00032608, 0x00032440")]
        static void Leave(GameState g, PlacedObject m, int flag, int firstCol, int firstRow, int story)
        {
            const int left = 0x50, face = 2, cells = 4;
            int col = (g.PartyX >> 16) - firstCol, row = (g.PartyY >> 16) - firstRow;
            if (g.TestQuestFlag(flag) == 0 || col < 0 || col >= cells || row < 0 || row >= cells) return;
            g.Here.Fixtures.Add(new PlacedObject { Row = m.Row, Col = m.Col, Cell = m.Cell, Type = left, Face = face });
            g.FiguresChanged++;
            g.ClearQuestFlag(flag);
            g.PendingStoryEvent = story;
        }

        [NotOriginal(NotOriginalKind.Placeholder, "flag 0x57 comes on with the first harm done to a figure of type 0x15 (0x00023880), with the fight")]
        static bool KeptAway(GameState g, PlacedObject m)
        {
            bool Flag(int i) => g.TestQuestFlag(i) != 0;
            switch (m.Type)
            {
                case WispBearer: return true;       // its light is there instead
                case 0x32: return Flag(0) || Flag(0xa);
                case 0x33: return Flag(1) || Flag(0xb);
                case 0x36: return Flag(0x6b);
                case 0x37: return Flag(2) || Flag(0xc);
                case 0x3b:
                    bool changed = Flag(0x57);
                    if (g.Level != 0xe && g.Level != 0x13) return false;
                    if (changed == (g.Level == 0xe))
                    {
                        if (changed) g.ClearQuestFlag(0x56);
                        else g.SetQuestFlag(0x56);
                        return true;
                    }
                    if (changed) g.ClearQuestFlag(0x56);
                    else g.SetQuestFlag(0x56);
                    return false;
                case 0x3c: return Flag(3) || Flag(0xd);
                case 0x3d: return Flag(4) || Flag(0xe);
                case 0x3e: return Flag(5) || Flag(0xf) || Flag(0x2b);
                case 0x3f:
                case 0x6d: return AtTheMeeting(g, m);
                case 0x44: return Flag(0x5a);
                case 0x46: return Flag(6) || Flag(0x10);
                case 0x47: return Flag(7) || Flag(0x11) || g.Level == 0x28 && !Flag(0x67) || g.Level == 0 && Flag(0x67) || AtTheMeeting(g, m);
                case 0x4c: return Flag(0x6a);
                case 0x4d: return Flag(0x29);
                case 0x4e: return Flag(0x31) || AtTheMeeting(g, m);
                case 0x50: return Flag(8) || Flag(0x12) || (g.Level == 0xc ? !Flag(0x3f) : Flag(0x3f) || Flag(0x30));
                default: return false;
            }
        }

        // The figures of one gathering, which is only held while two flags are on. The original asks for the place, not for the level.
        [PortedFrom("prophet-code2", "0x000324f0")]
        static bool AtTheMeeting(GameState g, PlacedObject m)
        {
            int col = m.Col >> 16, row = m.Row >> 16;
            return col >= 0x19 && col <= 0x1c && row >= 0x1c && row <= 0x1f && (g.TestQuestFlag(0x37) == 0 || g.TestQuestFlag(0x2e) == 0);
        }
    }
}
