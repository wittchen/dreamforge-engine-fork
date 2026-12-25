// SPDX-License-Identifier: GPL-3.0-only
// Stone Prophet: the window of a member's spells, which lies over the view while the world stands.
using System;
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public static class ProphetSpellWindow
    {
        // ==== The places ====

        /// <summary>The screen's number while the window is open.</summary>
        const int Screen = PicturePage.ScreenPicture;
        /// <summary>The window's pictures, the first ones of a picture set in RES2: the ground, the tabs (dull, then lit), a line and the two scroll buttons (each raised, then pressed).</summary>
        const int Group = 2, Ground = ProphetScreen.Set, Tab = Ground + 1, Line = Ground + 2, Scroll = Ground + 3;
        const int GroundRow = 4, GroundCol = 0x20;
        /// <summary>The tabs: what is cast without a book, then the six spell levels.</summary>
        const int Tabs = 7, TabRow = 0x1a, TabRows = 0x1d, TabCol = 0x34, TabCols = 0x18, TabStep = 0x20;
        const int Lines = 8, LineRow = 0x3d, LineStep = 0x12, LineCol = 0x2c, LineCols = 0xe8;
        const int NameRow = 3, NameCol = 3, NameWidth = 0xe0, NameFont = 0;
        const int ScrollRow = 0xd2, ScrollRows = 0x1e, ScrollCol = 0x7c, ScrollCols = 0x20, ScrollStep = 0x28;
        /// <summary>The state of a hand, a portrait or a caster icon in whose tint the names stand while the member may not cast again yet.</summary>
        const int BusyTint = 0;
        /// <summary>The ticks a pressed button is seen.</summary>
        const int PressedTicks = 2;

        // ==== The window's part of the tables ====

        /// <summary>The window, and what the shared list and messages need. The panel over the portrait (<see cref="SpellPanels"/>) never shows.</summary>
        [PortedFrom("prophet-code2", "0x000415ac, 0x000417b8, 0x0003b9a4")]
        internal static void Fill(SpellTables t)
        {
            t.Window = Run;
            t.Panel = new SpellPanelLayout { PerMember = true, Sorted = true, UnreadLevel = ProphetSpells.UnreadLevel, OwnerTint = 4, BusyTicks = 0x40 };
        }

        // ==== Open, choose, cast ====

        /// <summary>
        /// The window of member <paramref name="member"/>'s spells, over the view while figures and missiles stand: until it is
        /// closed or a spell is chosen. For the cast it goes, so that the view and the portraits can be clicked, and it stays
        /// closed after it; the member casts nothing more for <see cref="SpellPanelLayout.BusyTicks"/>.
        /// </summary>
        [PortedFrom("prophet-code2", "0x000420e8, 0x000417b8")]
        [OriginalBug("DF-E438", "a paralysed or petrified member, who can neither strike nor read a scroll, still cast every spell from the window",
                     "Thomas, 22.12.2026: fixed in every game - the window of a member who cannot act does not open", "0x000420e8")]
        [NotOriginal(NotOriginalKind.Addition, "the window counts as an open menu for the presentation (GameState.MenuOpen): the pointer is free and falls on nothing in the view")]
        public static IEnumerable<Request> Run(GameState g, int member)
        {
            if (!MayCast(g, member) || g.Party[member].Caster == 0) yield break;
            int oldScreen = g.UiScreen;
            bool oldMenu = g.MenuOpen;
            var chosen = new Out<SpellPanelLine>();
            g.UiScreen = Screen;
            g.MenuOpen = true;
            yield return Request.Call(Choose(g, member, chosen));
            g.Screen.ClosePage();
            g.UiScreen = oldScreen;
            g.MenuOpen = oldMenu;
            var line = chosen.Value;
            if (line == null) yield break;
            var who = g.Party[line.Member];
            var result = new Out<int>();
            yield return Request.Call(g.CastSpell(g, line.Level * who.SpellsPerLevel + line.Slot + line.Kind * g.Spells.PriestBase, line.Member, result));
            SpellPanels.Told(g, line, result.Value);
            g.SpellPanelBusyUntil[line.Member] = (uint)g.Clock.GameClock + (uint)g.Spells.Panel.BusyTicks;
        }

        static bool MayCast(GameState g, int member) => g.Party[member] != null && (g.Party[member].Status & g.Combat.CannotCast) == 0;

        /// <summary>
        /// The clicks in the open window: a tab, the scroll buttons, a line, which gives <paramref name="chosen"/>. The right
        /// button and the caster icon of the member shown close it (null), another caster's icon shows that one's spells.
        /// The rest does nothing, nor does a line while the member may not cast again yet.
        /// </summary>
        [PortedFrom("prophet-code2", "0x000417b8")]
        [OriginalBug("DF-E700", "the time a member may not cast again ran out only while the window was closed: opened too soon, it kept every line dull and dead until it was opened anew",
                     "it runs out in the open window too, and the lines light up (owner, 23 December 2026)", "0x000417b8, 0x0003a3b0")]
        [NotOriginal(NotOriginalKind.Inferred, "a pressed button is seen for two ticks; the original shows it as long as the next picture takes to draw")]
        static IEnumerable<Request> Choose(GameState g, int member, Out<SpellPanelLine> chosen)
        {
            chosen.Value = null;
            Open(g, member);
            for (;;)
            {
                int buttons;
                bool back = false;
                while (Mouse.PollButtons(g) != 0) yield return Request.Frame(1);
                while ((buttons = Mouse.PollButtons(g)) == 0 && !(back = Keyboard.Back(g)))
                {
                    yield return Request.Frame(1);
                    EndBusy(g, member);
                }
                if (back || (buttons & Mouse.ButtonRight) != 0) break;
                int row = g.Input.PointerRow, col = g.Input.PointerCol;
                var who = g.Party[member];
                var lines = g.SpellPanelLines[member];
                int button = At(row, col, ScrollRow, ScrollRows, ScrollCol, ScrollCols, ScrollStep, 2);
                int tab = At(row, col, TabRow, TabRows, TabCol, TabCols, TabStep, Tabs);
                if (button >= 0)
                {
                    Draw(g, member, pressedButton: button);
                    yield return Request.Frame(PressedTicks);
                    if (button == 0 && who.SpellFirstShown > 0) who.SpellFirstShown = Math.Max(0, who.SpellFirstShown - Lines);
                    if (button == 1 && who.SpellFirstShown + Lines < lines.Count) who.SpellFirstShown += Lines;
                    Draw(g, member);
                }
                else if (tab >= 0)
                {
                    if (who.SpellLevelShown == tab - 1) continue;
                    who.SpellLevelShown = tab - 1;
                    who.SpellFirstShown = 0;
                    Open(g, member);
                }
                else if (row >= LineRow && row < LineRow + Lines * LineStep)
                {
                    if (col < LineCol || col >= LineCol + LineCols || g.SpellPanelBusyUntil[member] != 0) continue;
                    int line = (row - LineRow) / LineStep;
                    if (who.SpellFirstShown + line >= lines.Count) continue;
                    Draw(g, member, pressedLine: line);
                    yield return Request.Frame(PressedTicks);
                    chosen.Value = lines[who.SpellFirstShown + line];
                    break;
                }
                else
                {
                    int icon = CasterAt(g, row, col);
                    if (icon == member) break;
                    if (icon < 0 || !MayCast(g, icon) || g.Party[icon].Caster == 0) continue;
                    g.SpellPanelOpen[member] = SpellPanels.Closed;
                    member = icon;
                    Open(g, member);
                }
            }
            g.SpellPanelOpen[member] = SpellPanels.Closed;
        }

        // The lines light up again when the member's time is over.
        static void EndBusy(GameState g, int member)
        {
            if (g.SpellPanelBusyUntil[member] == 0) return;
            SpellPanels.ExpireBusy(g);
            if (g.SpellPanelBusyUntil[member] != 0) return;
            g.SpellPanelOpen[member] = SpellPanels.Drawn;
            Draw(g, member);
        }

        // Which of `count` boxes side by side holds the point, or -1.
        static int At(int row, int col, int top, int rows, int left, int cols, int step, int count)
        {
            int k = (col - left) / step;
            return row >= top && row < top + rows && col >= left && k < count && (col - left) % step < cols ? k : -1;
        }

        static int CasterAt(GameState g, int row, int col)
        {
            int area = WorldClicks.CaseAt(g.Controls, row, col);
            return area >= 0 && g.Controls.Areas[area].Action == ScreenAction.Caster ? g.Controls.Areas[area].Member : -1;
        }

        // The list anew at the level the member last looked at, and the picture; the member's caster icon is lit (PlayScreen).
        [PortedFrom("prophet-code2", "0x000420e8")]
        static void Open(GameState g, int member)
        {
            g.SpellPanelMember[member] = member;
            g.SpellPanelOpen[member] = SpellPanels.Drawn;
            SpellPanels.Rebuild(g, member);
            Draw(g, member);
        }

        // ==== The picture ====

        /// <summary>The window on the page over the play screen, with the button or the line under the click pressed.</summary>
        [PortedFrom("prophet-code2", "0x00041138, 0x000417b8")]
        static void Draw(GameState g, int member, int pressedButton = -1, int pressedLine = -1)
        {
            var page = g.Screen.OpenPage();
            if (g.Art == null) return;
            var who = g.Party[member];
            var lines = g.SpellPanelLines[member];
            var font = g.Art.Font(NameFont);
            int set = g.PictureSet * ProphetScreen.SetSize;
            void Put(int entry, int frame, int row, int col) => page.Draw(g.Art.Sprite(Group, entry + set, frame), col, row);
            Put(Ground, 0, GroundRow, GroundCol);
            for (int k = 0; k < Tabs; k++) Put(Tab, k == who.SpellLevelShown + 1 ? k + Tabs : k, TabRow, TabCol + k * TabStep);
            for (int k = 0; k < 2; k++) Put(Scroll, k == pressedButton ? k + 2 : k, ScrollRow, ScrollCol + k * ScrollStep);
            for (int k = 0; k < Lines; k++)
            {
                int row = LineRow + k * LineStep;
                Put(Line, k == pressedLine ? 1 : 0, row, LineCol);
                if (font == null || who.SpellFirstShown + k >= lines.Count) continue;
                var line = lines[who.SpellFirstShown + k];
                // The name of a pressed line stands in the letters' own colour.
                var colours = k == pressedLine ? null : g.SpellPanelBusyUntil[member] != 0 ? g.Art.Layout?.Strip?.HandTint(BusyTint) : Inked(NameColour(who, line));
                page.Text(font, TextWrap.Clip(font, line.Name, NameWidth), LineCol + NameCol, row + NameRow, colours);
            }
        }

        /// <summary>The letters' colour, which gives way to a spell's own.</summary>
        const int Ink = 0x0f;

        static byte[] Inked(byte colour)
        {
            var map = new byte[256];
            for (int i = 0; i < map.Length; i++) map[i] = (byte)i;
            map[Ink] = colour;
            return map;
        }

        /// <summary>The colour of a spell's name: what a people or a class casts without a book has one of its own, the first that fits counts; then the priest's and the mage's.</summary>
        [PortedFrom("prophet-code2", "0x00041138, 0x00041098, 0x00044740, 0x00044774")]
        public static byte NameColour(Character c, SpellPanelLine line)
        {
            const int halfElf = 1, halfling = 2, gnome = 3, elf = 5, seventh = 7, eighth = 8;
            const int fromAbove = 0xc;
            const byte priest = 0xea;
            bool Has(int cls) => c.ClassIds[0] == cls || c.ClassIds[1] == cls || c.ClassIds[2] == cls;
            if (line.Kind == 1) return priest;
            if (line.Level == ProphetSpells.UnreadLevel)
            {
                switch ((line.Slot, c.Race))
                {
                    case (1, eighth): return 0xb8;
                    case (9, gnome): return 0xec;
                    case (9, halfling): return 0xef;
                    case (4, elf): return 0xe6;
                    case (4, halfElf): return 0xe4;
                    case (7, seventh): return 0xaa;
                }
                if (line.Slot is 0 or 5 or 6 or 0xa && Has(ItemRules.ClassThief)) return 0x6a;
                if (line.Slot is 2 or 3 or 8 or fromAbove && c.ClassIds[0] == ItemRules.ClassPaladin) return Ink;
                if (line.Slot is 0xb or 6 && Has(ItemRules.ClassRanger)) return 0x78;
                if (line.Slot == fromAbove) return priest;
            }
            return 0xe0;
        }
    }
}
