// SPDX-License-Identifier: GPL-3.0-only
// The two spell panels over the party strip (revenloft-re src/game/ui/spellpanel.c, hud.c): one per pair of members, a
// list of the shown member's casts left at one spell level, six lines at a time, with level tabs and a scroll strip. A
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

        /// <summary>
        /// The list of member <paramref name="member"/>'s panel (member / 2) for spell level <paramref name="level"/> (from
        /// 0): per spell of the level first the mage cell, then the priest cell, one line per cast left of a known spell.
        /// A member in body armour gets no mage lines, unless an elf wears elven chain.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/ui/spellpanel.c", "spellpanel_build_list")]
        public static void BuildList(GameState g, int member, int level)
        {
            var m = g.Party[member];
            var t = g.Spells;
            var lines = g.SpellPanelLines[member / 2];
            lines.Clear();
            bool mageAllowed = true;
            if (PartyInventory.WearsBodyArmour(g, member))
                if (m.Race != PartyMotion.RaceElf || !ItemRules.IsElvenChain(g, m.Items[PartyInventory.SlotBody])) mageAllowed = false;
            for (int k = 0; k < m.SpellsPerLevel; k++)
            {
                int i = SpellBooks.At(m, level, k);
                if (mageAllowed && SpellBooks.Memorised(m.MageSpells[i]) != SpellBooks.NotKnown)
                    for (int copies = SpellBooks.Left(m.MageSpells[i]); copies != 0; copies--)
                        lines.Add(new SpellPanelLine { Name = SpellBooks.Name(g, level * m.SpellsPerLevel + k), Kind = 0, Level = level, Slot = k, Member = member });
                if (SpellBooks.Memorised(m.PriestSpells[i]) != SpellBooks.NotKnown)
                    for (int copies = SpellBooks.Left(m.PriestSpells[i]); copies != 0; copies--)
                        lines.Add(new SpellPanelLine { Name = SpellBooks.Name(g, t.PriestBase + level * m.SpellsPerLevel + k), Kind = 1, Level = level, Slot = k, Member = member });
            }
        }

        /// <summary>
        /// A click on member <paramref name="member"/>'s caster icon: only for a living member who casts. When the panel of
        /// its pair shows this member it closes; otherwise it opens for the member, not busy, with the list of the level the
        /// member last viewed.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/ui/spellpanel.c", "spellpanel_toggle")]
        [NotOriginal(NotOriginalKind.Placeholder, "the portraits marked for redrawing (pnl->portrait_dirty) are the presentation's: it draws the party strip from the state")]
        [NotOriginal(NotOriginalKind.Addition, "a party slot without a member (no save read) and a game without the panels' layout open nothing")]
        [NotOriginal(NotOriginalKind.Inferred, "a saved level shown inside the books assumed (the clicks reach levels 1 to 6 only); one past them throws where the original read the bytes behind the book")]
        public static void Toggle(GameState g, int member)
        {
            int panel = member / 2;
            var m = g.Party[member];
            if (m == null || g.Spells.Panel == null) return;
            if (m.Status < CombatRules.StatusDead && m.Caster != 0)
            {
                if (g.SpellPanelOpen[panel] != Closed && member == g.SpellPanelMember[panel])
                {
                    g.SpellPanelOpen[panel] = Closed;
                    return;
                }
                g.SpellPanelMember[panel] = member;
                g.SpellPanelBusyUntil[panel] = 0;
                BuildList(g, member, (byte)m.SpellLevelShown);     // the byte read unsigned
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
        [OriginalBug("B500", "a click above the first line outside the tabs read the line before the list and cast and used up a copy through its fields",
                     "such a click does nothing (it cannot come from the play screen's click areas)", "src/game/ui/spellpanel.c:229")]
        [OriginalBug("DF-E31", "found in the fork's port, not in revenloft-re's list: the tab under a click is not bounded, so a click left of the first tab or far right of the last " +
                               "showed a level outside the books and built its list from the bytes around them",
                     "such a click does nothing (the play screen's click areas reach the tabs of levels 1 to 6 only)", "src/game/ui/spellpanel.c:220-224")]
        [NotOriginal(NotOriginalKind.Addition, "a game without the panels' layout and a party slot without a member take no click")]
        public static IEnumerable<Request> Click(GameState g, int panel, int row, int col)
        {
            var l = g.Spells.Panel;
            if (l == null) yield break;
            int col0 = l.Columns[panel];
            var m = g.Party[g.SpellPanelMember[panel]];
            if (m == null || m.Status >= CombatRules.StatusDead) yield break;
            if (g.SpellPanelBusyUntil[panel] != 0) yield break;
            var lines = g.SpellPanelLines[panel];
            int first = m.SpellFirstShown;
            if (col0 <= col && col0 + l.ScrollCols >= col)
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
            if (row >= l.Row && row <= l.TabsLast)
            {
                int tab = (col - (col0 + l.TabsCol)) / l.TabStep;
                if (tab < 0 || tab >= Character.SpellLevels) yield break;     // DF-E31
                m.SpellFirstShown = 0;
                m.SpellLevelShown = (sbyte)tab;
                BuildList(g, g.SpellPanelMember[panel], tab);
                g.SpellPanelOpen[panel] = Redraw;
                yield break;
            }
            int line = (row - l.FirstLine) / l.LineStep + first;
            if (line >= lines.Count || line < 0) yield break;        // B500: the lower bound
            var entry = lines[line];
            var t = g.Spells;
            var who = g.Party[entry.Member];
            int spell = entry.Level * who.SpellsPerLevel + entry.Slot + entry.Kind * t.PriestBase;
            var result = new Out<int>();
            yield return Request.Call(g.CastSpell(g, spell, g.SpellPanelMember[panel], result));
            var book = SpellBooks.Book(who, entry.Kind == 0 ? SpellBooks.Mage : SpellBooks.Priest);
            int cell = SpellBooks.At(who, entry.Level, entry.Slot);
            if (result.Value == SpellCast.Cast)
            {
                SpellBooks.SetLeft(book, cell, SpellBooks.Left(book[cell]) - 1);
                BuildList(g, entry.Member, entry.Level);
                g.PostMessage(string.Format(t.Casts, who.Name) + SpellBooks.Name(g, spell));
            }
            else if (result.Value == SpellCast.Failed)
            {
                g.PostMessage(t.Fails);
                SpellBooks.SetLeft(book, cell, SpellBooks.Left(book[cell]) - 1);
                BuildList(g, entry.Member, entry.Level);
            }
            else if (result.Value == SpellCast.CastNotUsed)
            {
                BuildList(g, entry.Member, entry.Level);
                g.PostMessage(string.Format(t.Casts, who.Name) + SpellBooks.Name(g, spell));
            }
            else g.PostMessage(t.Aborted);
            g.SpellPanelBusyUntil[panel] = unchecked((uint)g.Clock.GameClock + (uint)l.BusyTicks);
            g.SpellPanelOpen[panel] = Redraw;
        }

        /// <summary>Each busy panel whose time has passed is no longer busy and, when open, drawn again.</summary>
        [PortedFrom("revenloft-re", "src/game/ui/hud.c", "hud_expire_spell_panels")]
        public static void ExpireBusy(GameState g)
        {
            uint now = (uint)g.Clock.GameClock;
            for (int panel = 0; panel < 2; panel++)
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
            int panel = member / 2;
            if (g.SpellPanelOpen[panel] != Closed && member == g.SpellPanelMember[panel]) g.SpellPanelOpen[panel] = Closed;
        }

        /// <summary>The panel over member <paramref name="member"/> is open (its portraits are hidden, a click on them goes to the panel).</summary>
        public static bool OpenOver(GameState g, int member) => g.SpellPanelOpen[member / 2] != Closed;

        /// <summary>
        /// Draws open panel <paramref name="panel"/> into the play screen: the panel's picture, the tab marker of the level
        /// shown, and up to six names from the first line shown, mage spells in the mage tint, every name in the busy tint
        /// while the panel is busy. <paramref name="tint"/> gives the status tints' colours by row. The caster icons are
        /// drawn with the party strip (<see cref="PlayScreen"/>).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/ui/spellpanel.c", "spellpanel_draw")]
        [NotOriginal(NotOriginalKind.Placeholder, "the panel's state drawn (open 1) is set by the main loop where the original draws; the presentation composes the party strip from the state; " +
                                                  "the copy to the shown page is the presentation's")]
        [OriginalBug("DF-E30", "found in the fork's port, not in revenloft-re's list: the first line shown is not set back when the list is built again shorter (after a lost level the panel opens " +
                               "with the old scroll place), so the panel drew the stale lines behind the list's end until the next tab or scroll click",
                     "nothing behind the list's end is drawn", "src/game/ui/spellpanel.c:115-116")]
        [NotOriginal(NotOriginalKind.Addition, "a game without the panels' layout draws none")]
        public static void Draw(IndexedCanvas canvas, GameState g, int panel, int set, Func<int, int, SpriteSheet> sheet, Func<int, byte[]> tint)
        {
            var l = g.Spells.Panel;
            if (l == null) return;
            int row = l.Row, col = l.Columns[panel];
            var m = g.Party[g.SpellPanelMember[panel]];
            int levelShown = (byte)m.SpellLevelShown, first = m.SpellFirstShown;
            canvas.Draw(Picture.Of(sheet(0, l.PanelEntry + set), 0, "RES0", l.PanelEntry + set), col, row);
            canvas.Draw(Picture.Of(sheet(0, l.TabEntry + set), levelShown, "RES0", l.TabEntry + set), levelShown * l.TabStep + col + l.TabCol, row + l.TabRow);
            row += l.LinesRow;
            var font = g.Art?.Font(l.Font);
            var lines = g.SpellPanelLines[panel];
            for (int k = 0; k < l.Visible; k++)
            {
                if (first + k >= lines.Count) break;       // DF-E30: the original stops only at the count itself
                byte[] colour = null;
                if (g.SpellPanelBusyUntil[panel] != 0) colour = tint(l.BusyTint);
                else if (lines[first + k].Kind == 0) colour = tint(l.MageTint);
                if (font != null) canvas.Text(font, lines[first + k].Name, col + l.NameCol, row, colour);
                row += l.LineStep;
            }
        }
    }
}
