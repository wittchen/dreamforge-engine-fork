// SPDX-License-Identifier: GPL-3.0-only
// The spell panels over the party strip (revenloft-re src/game/ui/spellpanel.c, hud.c): one per pair of members, in M one per member
// (SpellPanelLayout.PerMember), a list of the shown member's casts left at one spell level, six lines at a time, with level tabs and a scroll strip. A
// click on the caster icon opens or closes it, a click on a line casts the spell (SpellCast.Spell), after which the
// panel is greyed for a while. The state is GameState.SpellPanel*; the play screen draws it (PlayScreen.Compose).
using System;
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Formats;

namespace DreamForge.Simulation
{
    /// <summary>One line of a spell panel (struct spellpanel_line): the spell's name, its level (from 0), its index in the level, the member, mage (0) or priest (1).</summary>
    public sealed class SpellPanelLine
    {
        public string Name;
        public int Level, Slot, Member, Kind;
    }

    public static class SpellPanels
    {
        /// <summary>The panels' states (pnl->spellpanel_open): closed, open and drawn, open and to be drawn again.</summary>
        public const int Closed = 0, Drawn = 1, Redraw = 2;

        /// <summary>The panel of member <paramref name="member"/>: the pair's, or the member's own (<see cref="SpellPanelLayout.PerMember"/>).</summary>
        public static int Of(GameState g, int member) => g.Spells.Panel?.PerMember == true ? member : member / 2;

        /// <summary>Member <paramref name="member"/>'s panel is open and shows this member.</summary>
        public static bool Shows(GameState g, int member) => g.SpellPanelOpen[Of(g, member)] != Closed && g.SpellPanelMember[Of(g, member)] == member;

        /// <summary>Open panel <paramref name="panel"/> gets its list anew, at the level its member last viewed.</summary>
        public static void Rebuild(GameState g, int panel)
        {
            if (g.SpellPanelOpen[panel] == Closed) return;
            g.SpellPanelOpen[panel] = Redraw;
            int member = g.SpellPanelMember[panel];
            BuildList(g, member, LevelShown(g, g.Party[member]));
        }

        // The level a member last viewed: the byte read unsigned; the tab before the first level (M's -1) shows the row of what is cast without a book.
        static int LevelShown(GameState g, Character m)
        {
            int unread = g.Spells.Panel?.UnreadLevel ?? -1;
            return unread >= 0 && m.SpellLevelShown == -1 ? unread : (byte)m.SpellLevelShown;
        }

        /// <summary>
        /// The list of member <paramref name="member"/>'s panel (<see cref="Of"/>) for spell level <paramref name="level"/> (from
        /// 0): per spell of the level first the mage cell, then the priest cell, one line per cast left of a known spell.
        /// A member in body armour gets no mage lines, unless an elf wears elven chain; in M not either for the people armour never
        /// hinders and for what is cast without a book, and the lines stand in the order of their names.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/ui/spellpanel.c", "spellpanel_build_list")]
        [PortedFrom("menzo-code2", "0x00037bf4")]
        public static void BuildList(GameState g, int member, int level)
        {
            var m = g.Party[member];
            var t = g.Spells;
            var lines = g.SpellPanelLines[Of(g, member)];
            lines.Clear();
            bool mageAllowed = true;
            if (PartyInventory.WearsBodyArmour(g, member) && m.Race != t.ArmourFreeRace && level != (t.Panel?.UnreadLevel ?? -1))
                if (m.Race != PartyMotion.RaceElf || !ItemRules.IsElvenChain(g, m.Items[PartyInventory.SlotBody])) mageAllowed = false;
            for (int k = 0; k < m.SpellsPerLevel; k++)
            {
                int i = SpellBooks.At(m, level, k);
                if (mageAllowed && SpellBooks.Memorised(m.MageSpells[i]) != SpellBooks.NotKnown)
                    for (int copies = SpellBooks.Left(m.MageSpells[i]); copies != 0; copies--)
                        lines.Add(new SpellPanelLine { Name = SpellBooks.PanelName(g, level * m.SpellsPerLevel + k), Kind = 0, Level = level, Slot = k, Member = member });
                if (SpellBooks.Memorised(m.PriestSpells[i]) != SpellBooks.NotKnown)
                    for (int copies = SpellBooks.Left(m.PriestSpells[i]); copies != 0; copies--)
                        lines.Add(new SpellPanelLine { Name = SpellBooks.PanelName(g, t.PriestBase + level * m.SpellsPerLevel + k), Kind = 1, Level = level, Slot = k, Member = member });
            }
            if (t.Panel?.Sorted == true) lines.Sort((a, b) => a.Name != b.Name ? string.CompareOrdinal(GameFont.SortKey(a.Name), GameFont.SortKey(b.Name)) : a.Kind != b.Kind ? a.Kind - b.Kind : a.Slot - b.Slot);
        }

        /// <summary>
        /// A click on member <paramref name="member"/>'s caster icon: only for a living member who casts. When the panel of
        /// its pair shows this member it closes; otherwise it opens for the member, not busy, with the list of the level the
        /// member last viewed. A panel of a member's own stays busy when it opens (M).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/ui/spellpanel.c", "spellpanel_toggle")]
        [PortedFrom("menzo-code2", "0x00037e88")]
        [NotOriginal(NotOriginalKind.Placeholder, "the portraits marked for redrawing (pnl->portrait_dirty) are the presentation's: it draws the party strip from the state")]
        [NotOriginal(NotOriginalKind.Addition, "a party slot without a member (no save read) and a game without the panels' layout open nothing")]
        [NotOriginal(NotOriginalKind.Inferred, "a saved level shown inside the books assumed (the clicks reach levels 1 to 6 only); one past them throws where the original read the bytes behind the book")]
        public static void Toggle(GameState g, int member)
        {
            int panel = Of(g, member);
            var m = g.Party[member];
            if (m == null || g.Spells.Panel == null) return;
            bool shut = g.SpellPanelOpen[panel] == Closed || member != g.SpellPanelMember[panel];
            if (m.Status < CombatRules.StatusDead && m.Caster != 0 && !(shut && (m.Status & g.Combat.CannotCast) != 0))
            {
                if (g.SpellPanelOpen[panel] != Closed && member == g.SpellPanelMember[panel])
                {
                    g.SpellPanelOpen[panel] = Closed;
                    return;
                }
                g.SpellPanelMember[panel] = member;
                if (!g.Spells.Panel.PerMember) g.SpellPanelBusyUntil[panel] = 0;
                BuildList(g, member, LevelShown(g, m));
                g.SpellPanelOpen[panel] = Redraw;
            }
        }

        /// <summary>
        /// A click at screen row <paramref name="row"/>, column <paramref name="col"/> in spell panel
        /// <paramref name="panel"/>; nothing for a dead member or while the panel is busy. The scroll strip at the panel's
        /// left edge scrolls up (to the strip's upper rows) or down a page; the tab row shows the level under the click; a
        /// spell line casts its spell for the panel's member (<see cref="GameState.CastSpell"/>, <see cref="SpellCast.Spell"/>): cast, its copy used up, the list
        /// built again and "&lt;name&gt; CASTS &lt;spell&gt;" posted; failed, the copy used up, "THE INCANTATION FAILS"; cast
        /// without using a copy, the list built again and the cast posted; else "THE SPELL IS ABORTED". After a cast the
        /// panel is busy for the layout's ticks of the game clock and drawn again. A sequence: the cast waits for its target.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/ui/spellpanel.c", "spellpanel_click")]
        [PortedFrom("menzo-code2", "0x00037ef8")]
        [OriginalBug("DF-E438", "found in the fork's reading of Menzoberranzan, Strahd's Possession has the same: a paralysed or petrified member, who can neither strike nor read a scroll, still cast every spell from the panel",
                     "Thomas, 22.12.2026: fixed in both games - the panel of a member who cannot act does not open and takes no click", "0x00037e88, 0x00037ef8, src/game/ui/spellpanel.c")]
        [OriginalBug("B500", "a click above the first line outside the tabs read the line before the list and cast and used up a copy through its fields",
                     "such a click does nothing (it cannot come from the play screen's click areas)", "src/game/ui/spellpanel.c:229")]
        [OriginalBug("DF-E31", "found in the fork's port, not in revenloft-re's list: the tab under a click is not bounded, so a click left of the first tab or far right of the last " +
                               "showed a level outside the books and built its list from the bytes around them",
                     "such a click does nothing (the play screen's click areas reach the tabs of levels 1 to 6 only)", "src/game/ui/spellpanel.c:220-224")]
        [OriginalBug("DF-E452", "found in the fork's reading: a line whose last copy was gone, by a ring taken off while the panel stood open, still cast, and the count went from none to fifteen",
                     "session, confirmed by Thomas, 23.12.2026: such a click builds the list again and casts nothing", "0x00037ef8, src/game/ui/spellpanel.c")]
        [NotOriginal(NotOriginalKind.Addition, "a game without the panels' layout and a party slot without a member take no click")]
        public static IEnumerable<Request> Click(GameState g, int panel, int row, int col)
        {
            var l = g.Spells.Panel;
            if (l == null) yield break;
            int col0 = l.Columns[panel];
            var m = g.Party[g.SpellPanelMember[panel]];
            if (m == null || (m.Status & g.Combat.CannotCast) != 0) yield break;
            var lines = g.SpellPanelLines[panel];
            int first = m.SpellFirstShown;
            if (l.PerMember && TurnPage(g, l, panel, m, row - l.RowOf(panel), col - col0)) yield break;
            if (g.SpellPanelBusyUntil[panel] != 0) yield break;
            if (l.PerMember) { }
            else if (col0 <= col && col0 + l.ScrollCols >= col)
            {
                if (row <= l.ScrollUpLast)
                {
                    if (first > 0)
                    {
                        g.SpellPanelOpen[panel] = Redraw;
                        m.SpellFirstShown = (m.SpellFirstShown - l.Visible) & 0xff;
                    }
                }
                else if (first + l.Visible < lines.Count)
                {
                    g.SpellPanelOpen[panel] = Redraw;
                    m.SpellFirstShown = (m.SpellFirstShown + l.Visible) & 0xff;
                }
                yield break;
            }
            else if (row >= l.Row && row <= l.TabsLast)
            {
                int tab = (col - (col0 + l.TabsCol)) / l.TabStep;
                if (tab < 0 || tab >= Character.SpellLevels) yield break;     // DF-E31
                m.SpellFirstShown = 0;
                m.SpellLevelShown = (sbyte)tab;
                BuildList(g, g.SpellPanelMember[panel], tab);
                g.SpellPanelOpen[panel] = Redraw;
                yield break;
            }
            int above = row - (l.PerMember ? l.RowOf(panel) + l.LinesRow : l.FirstLine), line = above / l.LineStep + first;
            if (l.PerMember && above < 0) yield break;
            if (line >= lines.Count || line < 0) yield break;        // B500: the lower bound
            var entry = lines[line];
            var t = g.Spells;
            var who = g.Party[entry.Member];
            int spell = entry.Level * who.SpellsPerLevel + entry.Slot + entry.Kind * t.PriestBase;
            var book = SpellBooks.Book(who, entry.Kind == 0 ? SpellBooks.Mage : SpellBooks.Priest);
            int cell = SpellBooks.At(who, entry.Level, entry.Slot);
            if (SpellBooks.Left(book[cell]) == 0)      // DF-E452
            {
                Rebuild(g, panel);
                yield break;
            }
            var result = new Out<int>();
            yield return Request.Call(g.CastSpell(g, spell, g.SpellPanelMember[panel], result));
            Told(g, entry, result.Value);
            g.SpellPanelBusyUntil[panel] = unchecked((uint)g.Clock.GameClock + (uint)l.BusyTicks);
            g.SpellPanelOpen[panel] = Redraw;
        }

        /// <summary>
        /// What the cast of line <paramref name="entry"/> came to (<paramref name="result"/>, <see cref="SpellCast"/>'s): its copy used
        /// up unless it was given up, tried or cast for nothing, the list built again, and the message.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/ui/spellpanel.c", "spellpanel_click")]
        [PortedFrom("prophet-code2", "0x000417b8")]
        public static void Told(GameState g, SpellPanelLine entry, int result)
        {
            var t = g.Spells;
            var who = g.Party[entry.Member];
            if (result != SpellCast.Cast && result != SpellCast.Failed && result != SpellCast.CastNotUsed && result != SpellCast.FailedNotUsed
                && result != SpellCast.Attempted && result != SpellCast.Refused)
            {
                if (result != SpellCast.Declined) g.PostMessage(g.Phrase(t.Aborted));
                return;
            }
            if (result == SpellCast.Cast || result == SpellCast.Failed || result == SpellCast.Refused)
            {
                var book = SpellBooks.Book(who, entry.Kind == 0 ? SpellBooks.Mage : SpellBooks.Priest);
                int cell = SpellBooks.At(who, entry.Level, entry.Slot);
                SpellBooks.SetLeft(book, cell, SpellBooks.Left(book[cell]) - 1);
            }
            BuildList(g, entry.Member, entry.Level);
            int spell = entry.Level * who.SpellsPerLevel + entry.Slot + entry.Kind * t.PriestBase;
            if (result == SpellCast.Failed || result == SpellCast.FailedNotUsed) g.PostMessage(g.Phrase(t.Fails));
            else if (result != SpellCast.Refused)
                g.PostMessage(string.Format(g.Phrase(result == SpellCast.Attempted ? t.Attempts : t.Casts), who.Name) + SpellBooks.Name(g, spell) + t.CastAdds?.Invoke(g));
        }

        // A click in the scroll strip under a member's own panel (its left part turns on, the right one back) or on a tab; both work while the panel is busy.
        [PortedFrom("menzo-code2", "0x00037ef8")]
        static bool TurnPage(GameState g, SpellPanelLayout l, int panel, Character m, int row, int col)
        {
            if (row >= l.ScrollRow && row <= l.ScrollRow + l.ScrollRows - 1)
            {
                if (col <= l.ScrollCols)
                {
                    if (m.SpellFirstShown + l.Visible < g.SpellPanelLines[panel].Count) m.SpellFirstShown += l.Visible;
                }
                else if (m.SpellFirstShown > 0) m.SpellFirstShown = Math.Max(0, m.SpellFirstShown - l.Visible);
            }
            else if (row >= 0 && row <= l.TabsLast)
            {
                m.SpellLevelShown = Math.Min(Math.Max(col / l.TabStep, 0), l.UnreadLevel) - 1;
                m.SpellFirstShown = 0;
                BuildList(g, g.SpellPanelMember[panel], LevelShown(g, m));
            }
            else return false;
            g.SpellPanelOpen[panel] = Redraw;
            return true;
        }

        /// <summary>Each busy panel whose time has passed is no longer busy and, when open, drawn again.</summary>
        [PortedFrom("revenloft-re", "src/game/ui/hud.c", "hud_expire_spell_panels")]
        public static void ExpireBusy(GameState g)
        {
            uint now = (uint)g.Clock.GameClock;
            for (int panel = 0; panel < g.SpellPanelBusyUntil.Length; panel++)
            {
                if (g.SpellPanelBusyUntil[panel] == 0 || now < g.SpellPanelBusyUntil[panel]) continue;
                g.SpellPanelBusyUntil[panel] = 0;
                if (g.SpellPanelOpen[panel] != Closed) g.SpellPanelOpen[panel] = Redraw;
            }
        }

        /// <summary>
        /// Member <paramref name="member"/>'s panel closes when it is open and shows this member (a death, a paralysis, a
        /// companion who takes the member's place).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/combat/damage.c", "combat_member_died (the spell panel's part)")]
        [NotOriginal(NotOriginalKind.Placeholder, "the portraits marked for redrawing (pnl->portrait_dirty) are the presentation's: it draws the party strip from the state")]
        public static void CloseFor(GameState g, int member)
        {
            if (Shows(g, member)) g.SpellPanelOpen[Of(g, member)] = Closed;
        }

        /// <summary>What member <paramref name="member"/> can cast has changed: the open panel gets its list anew, or closes over one who casts nothing any more.</summary>
        [PortedFrom("menzo-code2", "0x0003b1c0, 0x000257d8")]
        public static void Changed(GameState g, int member)
        {
            if (!Shows(g, member)) return;
            if (g.Party[member].Caster == 0) CloseFor(g, member);
            else Rebuild(g, Of(g, member));
        }

        /// <summary>The panel over member <paramref name="member"/> is open (its portraits are hidden, a click on them goes to the panel); never where the game has a window of its own (<see cref="SpellTables.Window"/>).</summary>
        public static bool OpenOver(GameState g, int member) => g.Spells.Window == null && g.SpellPanelOpen[Of(g, member)] != Closed;

        /// <summary>
        /// Draws open panel <paramref name="panel"/> into the play screen: the panel's picture, the tab marker of the level
        /// shown, and up to six names from the first line shown, mage spells in the mage tint, every name in the busy tint
        /// while the panel is busy. <paramref name="tint"/> gives the status tints' colours by row. The caster icons are
        /// drawn with the party strip (<see cref="PlayScreen"/>).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/ui/spellpanel.c", "spellpanel_draw")]
        [PortedFrom("menzo-code2", "0x00037a6c")]
        [NotOriginal(NotOriginalKind.Placeholder, "the panel's state drawn (open 1) is set by the main loop where the original draws; the presentation composes the party strip from the state; " +
                                                  "the copy to the shown page is the presentation's")]
        [OriginalBug("DF-E30", "found in the fork's port, not in revenloft-re's list: the first line shown is not set back when the list is built again shorter (after a lost level the panel opens " +
                               "with the old scroll place), so the panel drew the stale lines behind the list's end until the next tab or scroll click",
                     "nothing behind the list's end is drawn", "src/game/ui/spellpanel.c:115-116")]
        [NotOriginal(NotOriginalKind.Addition, "a game without the panels' layout draws none")]
        public static void Draw(IndexedCanvas canvas, GameState g, int panel, int set, Func<int, int, SpriteSheet> sheet, Func<int, byte[]> tint)
        {
            var l = g.Spells.Panel;
            if (l == null || g.Spells.Window != null) return;
            int row = l.RowOf(panel), col = l.Columns[panel];
            var m = g.Party[g.SpellPanelMember[panel]];
            int levelShown = (byte)m.SpellLevelShown, first = m.SpellFirstShown;
            if (l.PerMember) levelShown = m.SpellLevelShown + 1;
            int back = l.PanelEntry + set * l.SetStride, tab = l.TabEntry + set * l.SetStride;
            canvas.Draw(Picture.Of(sheet(l.Group, back), 0, "RES" + l.Group, back), col, row);
            canvas.Draw(Picture.Of(sheet(l.Group, tab), levelShown, "RES" + l.Group, tab), levelShown * l.TabStep + col + l.TabCol, row + l.TabRow);
            row += l.LinesRow;
            var font = g.Art?.Font(l.Font);
            var lines = g.SpellPanelLines[panel];
            for (int k = 0; k < l.Visible; k++)
            {
                if (first + k >= lines.Count) break;       // DF-E30: the original stops only at the count itself
                byte[] colour = null;
                if (g.SpellPanelBusyUntil[panel] != 0) colour = tint(l.BusyTint);
                else if (lines[first + k].Kind == 0) colour = tint(l.MageTint);
                if (font != null) canvas.Text(font, l.NameWidth > 0 ? TextWrap.Clip(font, lines[first + k].Name, l.NameWidth) : lines[first + k].Name, col + l.NameCol, row, colour);
                row += l.LineStep;
            }
        }
    }
}
