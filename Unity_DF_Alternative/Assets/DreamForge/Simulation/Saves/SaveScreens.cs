// SPDX-License-Identifier: GPL-3.0-only
// The save and load screens (revenloft-re src/game/save/save.c: save_list_slots, save_draw_slot_screen,
// save_edit_slot_name, save_screen_save, save_screen_load): a whole screen of random stone tiles with ten slot buttons
// and the slots' names; a click on a button saves into the slot after its name is edited, or loads the slot. The
// screen stays open when they end, as the original leaves it on the page; the caller says a failure over it
// (MessagePanel) and closes it.
using System;
using System.Collections.Generic;
using DreamForge.Core;

namespace DreamForge.Simulation
{
    /// <summary>The save and load screens' pictures, places and words (save.c, menu_data.c); the game brings them.</summary>
    public sealed class SaveScreenLayout
    {
        /// <summary>The RES0 entries past the HUD base: the stone tiles, the save screen's and the load screen's buttons (picture slot x 2 up, + 1 pressed).</summary>
        public int Tiles, SaveButtons, LoadButtons;
        /// <summary>The buttons' column, the first button's row, the rows from one slot to the next, a button's rows and columns.</summary>
        public int ButtonCol, FirstRow, SlotRows, ButtonRows, ButtonCols;
        /// <summary>The names' column, the first name's row (the next ones <see cref="SlotRows"/> apart), the rows and columns kept under a name, the font.</summary>
        public int NameCol, NameRow, StripRows, StripCols, Font;
        /// <summary>The name editor: the most characters, the width a name must stay under before a key is taken, the cursor character.</summary>
        public int MaxChars, MaxWidth, Cursor;
        /// <summary>An empty slot's name (g_save_slot_empty) and the quick save's (g_save_slot_names' entry 0).</summary>
        public string Empty = "", QuickName = "";
        /// <summary>The failures: the menu's load and save (message panel), the quick save and quick load (message line).</summary>
        public string RestoreFailed = "", SaveFailed = "", QuickSaveFailed = "", QuickRestoreFailed = "";
    }

    /// <summary>The ten slots as the screens show them: the names, and the picture kept under each name.</summary>
    public sealed class SlotList
    {
        /// <summary>Entry 0 the quick save's name, 1 to 10 the slots' names or the empty slot's word.</summary>
        public readonly string[] Names = new string[SaveGames.LastSlot + 1];
        /// <summary>The picture under slot n's name (n from 0), put back before the name editor writes.</summary>
        public readonly Picture[] Strips = new Picture[SaveGames.LastSlot];
    }

    /// <summary>
    /// The name editor of save_edit_slot_name without its drawing, on the line editors' shared step
    /// (<see cref="TextEntry.Step"/>): Backspace takes the last character; another key is taken while the name is shorter
    /// than the most characters and narrower than the width, the first such key clearing the old name before; letters,
    /// digits, spaces and punctuation are appended. Enter and Escape end it.
    /// </summary>
    public sealed class NameEditor
    {
        /// <summary>What a key did: the editing goes on, Enter took the name, Escape left the old one.</summary>
        public const int Going = 0, Entered = 1, Escaped = 2;

        readonly int maxChars, maxWidth;
        readonly Func<string, int> width;
        readonly TextLine line;
        bool firstKey = true;

        /// <summary>The name as edited so far (g_save_name_edit).</summary>
        public string Text => line.Text;
        /// <summary>Whether the last key changed what is shown: the name is drawn again.</summary>
        public bool Redraw { get; private set; } = true;

        public NameEditor(string text, int maxChars, int maxWidth, Func<string, int> width)
        {
            line = new TextLine(text);
            this.maxChars = maxChars;
            this.maxWidth = maxWidth;
            this.width = width ?? (s => 0);
        }

        /// <summary>One key: <see cref="Going"/>, <see cref="Entered"/> or <see cref="Escaped"/>.</summary>
        [PortedFrom("revenloft-re", "src/game/save/save.c", "save_edit_slot_name")]
        [OriginalBugKept("B037", "plan of the stage saves, 19.12.2026 (group 2, after provenance): kept as the original - the first key clears the old name also when it appends nothing (typing replaces the suggested name)", "src/game/save/save.c:314-315")]
        public int Key(int key)
        {
            Redraw = false;
            if (key == TextEntry.Escape) return Escaped;
            if (key == TextEntry.Enter) return Entered;
            if (key != TextEntry.Backspace)
            {
                if (firstKey && line.Length < maxChars && width(line.Text) < maxWidth) line.Clear();
                // A code above 0xFF (cursor and function keys) counts by its low byte, as the original's table lookup and
                // char buffer take it. The original tests Escape, Enter and Backspace on the whole code, Step on the low
                // byte: the same here, since no code above 0xFF in the code table has 8, 0x0d or 0x1b as its low byte.
                key &= 0xff;
            }
            firstKey = false;
            Redraw = TextEntry.Step(line, key, Takes, maxChars, (t, c) => width(t) < maxWidth) == TextEntryResult.Changed;
            return Going;
        }

        // isalnum, isspace, ispunct of the C locale.
        static bool Takes(int c) => TextEntry.IsAlnum(c) || TextEntry.IsSpace(c) || TextEntry.IsPunct(c);
    }

    public static class SaveScreens
    {
        /// <summary>The screens' results, as the original's: saved or loaded (or the name editing left), failed, the right button.</summary>
        public const int Done = 0, Failed = 1, RightButton = 2;
        /// <summary>The random draws of the screen's tiles: 1000 fill, 76 top and bottom edge, 46 side edge tiles.</summary>
        public const int TileDraws = 1122;

        /// <summary>
        /// The ten slots' names from <paramref name="store"/> (slot n's name, or the empty slot's word when it holds no
        /// SAVE.DAT; entry 0 the quick save's name); on the whole screen, the picture under each name kept, the slots' up
        /// buttons (picture slot x 2 of <paramref name="buttons"/> past the HUD base) and the names drawn.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/save/save.c", "save_list_slots")]
        public static SlotList ListSlots(GameState g, SaveScreenLayout l, ISaveStore store, int buttons)
        {
            var list = new SlotList();
            list.Names[SaveGames.QuickSlot] = l.QuickName;
            var page = g.Screen.Full;
            var art = g.Art;
            var font = art?.Font(l.Font);
            for (int slot = 0; slot < SaveGames.LastSlot; slot++)
            {
                int n = slot + 1;
                list.Names[n] = store != null && store.Exists(n) ? SaveGames.SlotName(store, n) : l.Empty;
                int row = l.NameRow + slot * l.SlotRows;
                list.Strips[slot] = Grab(page, l.NameCol, row, l.StripCols, l.StripRows);
                Button(g, l, buttons, slot, slot * 2);
                if (font != null) page.Text(font, list.Names[n], l.NameCol, row);
            }
            g.Screen.Version++;
            return list;
        }

        /// <summary>
        /// Opens the whole screen and draws it: random stone tiles over it all (the game's random numbers, in the original's
        /// order: <see cref="TileDraws"/>), the edges and corners, then the slots (<see cref="ListSlots"/>).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/save/save.c", "save_draw_slot_screen")]
        [NotOriginal(NotOriginalKind.Addition, "the screen is the whole-screen layer (ScreenLayers.OpenFull); the original drew it on its back page and flipped")]
        public static SlotList DrawSlotScreen(GameState g, SaveScreenLayout l, ISaveStore store, int buttons)
        {
            var page = g.Screen.OpenFull();
            var art = g.Art;
            var random = g.Random;
            for (int row = 0; row < ScreenLayers.Height; row += 0x10)
                for (int col = 0; col < ScreenLayers.Width; col += 8) Tile(page, art, l, (int)((uint)random.Next() * 4 >> 15), row, col);
            for (int col = 8; col < 0x138; col += 8)
            {
                Tile(page, art, l, (int)((uint)random.Next() * 2 >> 15) + 9, 0, col);
                Tile(page, art, l, (int)((uint)random.Next() * 2 >> 15) + 5, 0x180, col);
            }
            for (int row = 0x10; row < 0x180; row += 0x10)
            {
                Tile(page, art, l, (int)((uint)random.Next() * 2 >> 15) + 0xc, row, 0);
                Tile(page, art, l, (int)((uint)random.Next() * 2 >> 15) + 0xe, row, 0x138);
            }
            Tile(page, art, l, 8, 0, 0);
            Tile(page, art, l, 0xb, 0, 0x138);
            Tile(page, art, l, 4, 0x180, 0);
            Tile(page, art, l, 7, 0x180, 0x138);
            return ListSlots(g, l, store, buttons);
        }

        /// <summary>
        /// The slot (0 to 9) whose button holds screen row <paramref name="row"/>, column <paramref name="col"/>; -1 outside
        /// the buttons and in the gaps between them. As the original's, the row below a button's last counts to it, except
        /// below the last button.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/save/save.c", "save_screen_save")]
        [PortedFrom("revenloft-re", "src/game/save/save.c", "save_screen_load")]
        public static int SlotAt(SaveScreenLayout l, int row, int col)
        {
            int rowEnd = l.FirstRow + (SaveGames.LastSlot - 1) * l.SlotRows + l.ButtonRows;
            if (row < l.FirstRow || row >= rowEnd || col < l.ButtonCol || col >= l.ButtonCol + l.ButtonCols) return -1;
            row -= l.FirstRow;
            if (row % l.SlotRows > l.ButtonRows) return -1;
            return row / l.SlotRows;
        }

        /// <summary>
        /// Edits slot <paramref name="slot"/>'s name (0 to 9) in its strip with a cursor after it, key by key
        /// (<see cref="NameEditor"/>): <paramref name="entered"/> true and the list's name the edited one on Enter, false
        /// and the name as it was on Escape.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/save/save.c", "save_edit_slot_name")]
        [NotOriginal(NotOriginalKind.Addition, "text entry is on while the name is edited (TextEntry.Begin and End): the presentation sends typed keys and none of the game's or the engine's keys; the key wait is polled once a tick (TextEntry.WaitKey)")]
        public static IEnumerable<Request> EditName(GameState g, SaveScreenLayout l, SlotList list, int slot, Out<bool> entered)
        {
            var page = g.Screen.Full;
            var font = g.Art?.Font(l.Font);
            int row = l.NameRow + slot * l.SlotRows;
            var editor = new NameEditor(list.Names[slot + 1], l.MaxChars, l.MaxWidth, s => TextWrap.Measure(font, s));
            var key = new Out<int>();
            TextEntry.Begin(g);
            try
            {
                for (;;)
                {
                    if (editor.Redraw)
                    {
                        page.Erase(l.NameCol, row, l.StripCols, l.StripRows);
                        if (!list.Strips[slot].IsEmpty) page.Draw(list.Strips[slot], l.NameCol, row);
                        if (font != null) page.Text(font, ((char)l.Cursor).ToString(), page.Text(font, editor.Text, l.NameCol, row), row);
                        g.Screen.Version++;
                    }
                    yield return Request.Call(TextEntry.WaitKey(key));
                    int done = editor.Key(key.Value);
                    if (done == NameEditor.Escaped)
                    {
                        entered.Value = false;
                        yield break;
                    }
                    if (done == NameEditor.Entered)
                    {
                        list.Names[slot + 1] = editor.Text;
                        entered.Value = true;
                        yield break;
                    }
                }
            }
            finally
            {
                TextEntry.End(g);                       // on every way out, or the game's keys stay off
            }
        }

        /// <summary>
        /// The save screen: the slots with the save buttons; the right button ends it (<see cref="RightButton"/>), a click
        /// on a slot's button presses it and edits its name, and on Enter the game is saved into the slot
        /// (<see cref="SaveGames.Save"/>): <see cref="Done"/> when saved or when the editing was left with Escape,
        /// <see cref="Failed"/> when the slot could not be written. Clicks elsewhere are ignored. The screen stays open.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/save/save.c", "save_screen_save")]
        [OriginalBug("B041", "the right-click exit returned without freeing the ten saved strips", "the strips are the list's pictures, gone with it", "src/game/save/save.c:396")]
        [OriginalBug("DF-E64", "the slot's folder was emptied before the work folder was copied into it, so a failed copy lost the slot's save (the fork's find)",
                     "the slot is replaced whole or not at all (ISaveStore.ReplaceSlot)", "src/game/save/save.c:411")]
        public static IEnumerable<Request> Save(GameState g, SaveScreenLayout l, ISaveStore store, Out<int> result)
        {
            result.Value = Done;
            var list = DrawSlotScreen(g, l, store, l.SaveButtons);
            var slot = new Out<int>();
            yield return Request.Call(PickSlot(g, l, l.SaveButtons, slot));
            if (slot.Value < 0)
            {
                result.Value = RightButton;
                yield break;
            }
            var entered = new Out<bool>();
            yield return Request.Call(EditName(g, l, list, slot.Value, entered));
            if (!entered.Value) yield break;
            if (!SaveGames.Save(g, store, slot.Value + 1, list.Names[slot.Value + 1])) result.Value = Failed;
        }

        /// <summary>
        /// The load screen: the slots with the load buttons; the right button ends it (<see cref="RightButton"/>), a click on
        /// a slot's button presses it and loads the slot into the running game (<see cref="SaveGames.Load"/>):
        /// <see cref="Done"/> when loaded, <see cref="Failed"/> when the slot holds no readable save, the game then as it was.
        /// Clicks elsewhere are ignored. The screen stays open.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/save/save.c", "save_screen_load")]
        [OriginalBug("B040", "the right-click exit returned without freeing the ten saved strips", "the strips are the list's pictures, gone with it", "src/game/save/save.c:444")]
        [OriginalBug("DF-E60", "a click on a slot emptied the work folder before it was known that the slot held a save, so after an empty slot's \"Could not restore game.\" every level visited came back fresh (the fork's find)",
                     "the slot is read whole first; the game stays as it was when it holds no readable save (SaveGames.Load)", "src/game/save/save.c:454-463")]
        public static IEnumerable<Request> Load(GameState g, SaveScreenLayout l, ISaveStore store, Out<int> result)
        {
            result.Value = Done;
            DrawSlotScreen(g, l, store, l.LoadButtons);
            var slot = new Out<int>();
            yield return Request.Call(PickSlot(g, l, l.LoadButtons, slot));
            if (slot.Value < 0)
            {
                result.Value = RightButton;
                yield break;
            }
            var loaded = new Out<bool>();
            if (store != null) yield return Request.Call(SaveGames.Load(g, store, slot.Value + 1, loaded));
            if (!loaded.Value) result.Value = Failed;
        }

        // The click of both screens: the buttons let go, then pressed; the right button gives -1, a press on a slot's
        // button shows it pressed and gives the slot, a press elsewhere is waited past.
        [PortedFrom("revenloft-re", "src/game/save/save.c", "save_screen_save")]
        [PortedFrom("revenloft-re", "src/game/save/save.c", "save_screen_load")]
        [NotOriginal(NotOriginalKind.Addition, "the original polls the buttons without pause; each pass waits a tick")]
        static IEnumerable<Request> PickSlot(GameState g, SaveScreenLayout l, int buttons, Out<int> slot)
        {
            for (;;)
            {
                while (Mouse.PollButtons(g) != 0) yield return Request.Frame(1);
                int pressed;
                while ((pressed = Mouse.PollButtons(g)) == 0) yield return Request.Frame(1);
                if ((pressed & Mouse.ButtonRight) != 0)
                {
                    slot.Value = -1;
                    yield break;
                }
                int s = SlotAt(l, g.Input.PointerRow, g.Input.PointerCol);
                if (s < 0) continue;
                Button(g, l, buttons, s, s * 2 + 1);
                g.Screen.Version++;
                slot.Value = s;
                yield break;
            }
        }

        // gfx_draw_res(picture, FirstRow + slot x SlotRows, ButtonCol, HUD base + buttons, 0)
        static void Button(GameState g, SaveScreenLayout l, int buttons, int slot, int picture)
        {
            var art = g.Art;
            if (art == null || art.HudBase < 0) return;
            g.Screen.Full.Draw(art.Sprite(0, art.HudBase + buttons, picture), l.ButtonCol, l.FirstRow + slot * l.SlotRows);
        }

        // gfx_draw_res(sprite, row, col, HUD base + Tiles, 0)
        static void Tile(IndexedCanvas page, ScreenArt art, SaveScreenLayout l, int sprite, int row, int col)
        {
            if (art == null || art.HudBase < 0) return;
            page.Draw(art.Sprite(0, art.HudBase + l.Tiles, sprite), col, row);
        }

        // gfx_grab_sprite(row, col, rows, cols, 0xff): the pixels under a name as a picture.
        static Picture Grab(IndexedCanvas page, int col, int row, int cols, int rows)
        {
            var block = new short[rows * cols];
            for (int r = 0; r < rows; r++)
                for (int c = 0; c < cols; c++)
                {
                    int y = row + r, x = col + c;
                    block[r * cols + c] = y < page.Height && x < page.Width ? page.Px[y * page.Width + x] : IndexedCanvas.Clear;
                }
            return ScreenLayers.BlockPicture(block, cols, rows);
        }
    }
}
