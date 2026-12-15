// SPDX-License-Identifier: GPL-3.0-only
// Clicks while playing (revenloft-re src/game/world/interact.c): the click ring goes to the screen on show; on the play
// screen the box under a click says what it is (the 3D view, a member's hand, spell panel or portrait, the two spell
// panels, the step mode button, the movement panel). In the view a click uses the wall object under it, a door, a switch,
// a lock or a picture, found through the column records of the last cast (RayCast). Figures, fixtures and floor items
// are picked by the presentation's hit until the original's draw list is ported. Coordinates are the original's: x the
// screen row, y the screen column.
using System;
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Formats;

namespace DreamForge.Simulation
{
    public static class WorldClicks
    {
        /// <summary>The click cases of the play screen, the index of the box in the game's click areas (g_click_boxes).</summary>
        public const int CaseView = 0, CaseSpellPanel0 = 17, CaseSpellPanel1 = 18, CaseStepMode = 19, CaseMovePanel = 20;
        /// <summary>The screen that takes clicks here (UI_SCREEN_VIEW).</summary>
        public const int ScreenView = 0;
        /// <summary>The presentation's hit kinds (<see cref="InputState.SightKind"/>).</summary>
        public const int SightFigure = 1, SightFixture = 2, SightFloorItem = 3;
        /// <summary>A click in the view below this screen row drops the held item.</summary>
        public const int DropRow = 0xbc;
        /// <summary>The view's first screen column: the column records count from here.</summary>
        public const int ViewColumn0 = 0x20;
        /// <summary>Walls drawn smaller than this (the column's height / 8) are too far to use.</summary>
        public const int NearWall = 0x2d;
        /// <summary>A 16.16 position's fraction at the middle of its cell (CELL_CENTRE).</summary>
        const int CellCentre = 0x8000;

        /// <summary>
        /// The engine's use key: the nearest floor item in front of the party is taken (<see cref="FloorItems.PickUp"/>);
        /// else the left button goes down and up at <see cref="UsePoint"/> (on the switch or lock of the wall in front, else
        /// the middle of the view), and the pointer goes back where it was.
        /// </summary>
        [NotOriginal(NotOriginalKind.Addition, "the engine's use key E: the walker's reach rule first, then a click on the switch or lock area of the wall " +
                                               "in front, else in the middle of the view; the original uses with the mouse only")]
        public static void Use(GameState g)
        {
            if (FloorItems.PickUp(g) || g.Controls == null) return;
            var s = g.Input;
            var (useRow, useCol) = UsePoint(g, g.Controls.Areas[CaseView].Box);
            int buttons = s.Buttons, row = s.DriverRow, col = s.DriverCol;
            Mouse.OnPointer(g, Mouse.ButtonLeft, useCol, useRow);
            Mouse.OnPointer(g, 0, useCol, useRow);
            Mouse.OnPointer(g, buttons, col, row);
        }

        /// <summary>Whether a click waits in the ring (ui_click_dispatch has something to do besides sys_poll_quit).</summary>
        public static bool Pending(GameState g) => g.Input.ClickTail != g.Input.ClickHead;

        /// <summary>Drops the queued clicks and a requested switch of the mouse mode.</summary>
        [PortedFrom("revenloft-re", "src/game/world/interact.c", "ui_click_flush")]
        [NotOriginal(NotOriginalKind.Placeholder, "the cursor's busy flag (g_cursor_busy) is the presentation's")]
        public static void Flush(GameState g)
        {
            g.Input.MouseToggleRequest = 0;
            g.Input.ClickTail = g.Input.ClickHead;
        }

        /// <summary>
        /// Hands every click in the ring, oldest first, to the screen on show: the play screen's to <see cref="Click"/>.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/world/interact.c", "ui_click_dispatch")]
        [NotOriginal(NotOriginalKind.Placeholder, "the inventory (inventory_panel_click) and the automap (automap_click) take no clicks yet; " +
                                                  "the cursor's saved rectangle is the presentation's")]
        public static IEnumerable<Request> Dispatch(GameState g)
        {
            var s = g.Input;
            bool more;
            do
            {
                Keyboard.Drain(g);      // sys_poll_quit
                more = false;
                if (s.ClickTail != s.ClickHead)
                {
                    var e = s.ClickRing[s.ClickTail];
                    s.ClickTail = (s.ClickTail + 1) % InputState.ClickRingSize;
                    more = true;
                    if (g.UiScreen == ScreenView) yield return Request.Call(Click(g, e.X, e.Y, e.Flags, e.SightKind, e.SightIndex));
                }
            } while (more);
        }

        /// <summary>
        /// A click at screen row <paramref name="x"/>, column <paramref name="y"/> with button bits <paramref name="fl"/> on
        /// the play screen. In the view: the other button selects the next hand; with an item held a click below
        /// <see cref="DropRow"/> drops it; otherwise a figure, fixture or floor item under the click takes it, then the wall
        /// object under it: a door opens or closes, a switch, a lock, a picture. A click that hits nothing with an item held
        /// gets rid of the item; a click that was not used walks the party towards it. The members' hands, spell panels
        /// and portraits and the spell panels go to the presentation as <see cref="GameEventKind.Click"/>.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/world/interact.c", "interact_click")]
        [OriginalBug("B143", "the other button and the drop still walked the party, to the click's row and column unchanged; a picture walked after it; " +
                             "a far wall without a texture row left the row uninitialised; after the sprite / wall path the walk's first tick took " +
                             "the click's column less 0x20 (the next ticks read the pointer unshifted)",
                     "no walk after the other button, a drop or a picture; a far wall without a row gives row -1 as a near wall does; " +
                     "the walk's first tick takes the click's own column",
                     "src/game/world/interact.c:974-1004")]
        [NotOriginal(NotOriginalKind.Placeholder, "party_select_next_hand comes with items; the members' hands, spell panels and portraits and the " +
                                                  "spell panels are the presentation's (click cases 1 to 18 as events)")]
        public static IEnumerable<Request> Click(GameState g, int x, int y, int fl, int sightKind = 0, int sightIndex = -1)
        {
            int i = CaseAt(g.Controls, x, y);
            if (i == CaseView)
            {
                bool walk = true, miss = false;
                if ((fl & 2) != 0) walk = false;                        // party_select_next_hand
                else if (g.HeldItem != -1 && x > DropRow)
                {
                    FloorItems.DropHeld(g);
                    walk = false;
                }
                else
                {
                    y -= ViewColumn0;
                    var taken = new Out<int>();
                    yield return Request.Call(Sprites(g, fl, sightKind, sightIndex, taken));
                    if (taken.Value == 0)
                    {
                        if (WallPointAt(g, x, y, out var p))
                        {
                            var obj = g.Here.Objects.Find(p.CellX, p.CellY);
                            if (obj != null && p.Position >= 0)
                            {
                                var used = new Out<int>();
                                switch (obj.Kind)
                                {
                                    case CellObjects.KindDoor:
                                        if (ToggleDoor(g, p.CellX, p.CellY, obj)) walk = false;
                                        break;
                                    case CellObjects.KindSwitch:
                                        yield return Request.Call(ClickSwitch(g, p.Row, p.Position, p.Texture, obj, used));
                                        if (used.Value != 0) walk = false;
                                        break;
                                    case CellObjects.KindLock:
                                        yield return Request.Call(ClickLock(g, p.Row, p.Position, p.Texture, obj, used));
                                        if (used.Value != 0) walk = false;
                                        break;
                                    case CellObjects.KindPicture:
                                        yield return Request.Call(PicturePage.Show(g, obj.ExtraArg1));
                                        walk = false;
                                        break;
                                    default:
                                        miss = true;
                                        break;
                                }
                            }
                            else miss = true;
                        }
                        else miss = true;
                    }
                    else walk = false;
                }
                if (miss && g.HeldItem != -1)
                {
                    FloorItems.DropHeld(g);                             // thrown_item_throw, cursor_set_held_item(-1, 0)
                    walk = false;
                }
                if (walk)
                {
                    MovePanel.BeginViewClick(g);
                    MovePanel.ClickMove(g, x, y + ViewColumn0);   // y was moved into the view for the sprites and walls (B143)
                }
                yield break;
            }
            if (i >= 1 && i <= 16) g.Events.Post(GameEventKind.Click, i, (i - 1) / 4);
            else if (i == CaseSpellPanel0 || i == CaseSpellPanel1) g.Events.Post(GameEventKind.Click, i);
            else if (i == CaseStepMode) ToggleStepMode(g);
            else if (i == CaseMovePanel) MovePanel.ClickMove(g, x, y);
        }

        /// <summary>The click case under screen row <paramref name="x"/>, column <paramref name="y"/>: the index of the first click area holding it, -1 for none.</summary>
        [PortedFrom("revenloft-re", "src/game/world/interact.c", "interact_click")]
        public static int CaseAt(PlayScreenControls controls, int x, int y)
        {
            if (controls == null) return -1;
            var areas = controls.Areas;
            for (int i = 0; i < areas.Length; i++)
                if (areas[i].Box.Contains(y, x)) return i;
            return -1;
        }

        /// <summary>
        /// The presentation's hit that came with the click (<paramref name="kind"/>, <paramref name="index"/>): a floor
        /// item clicked with the main button is taken, "You pick up" and its name go to the message line and the game
        /// hears of it; a figure or fixture goes to the game's rules. <paramref name="taken"/> gets 1 when the click was used.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/world/interact.c", "interact_click_sprites")]
        [NotOriginal(NotOriginalKind.Placeholder, "the original picks sprites from its draw list (view_collect_*, view_sprite_screen_box): the front one whose " +
                                                  "box holds the click, skipping missiles and fixtures that take no clicks, with its errors (B141); until items " +
                                                  "or combat port it, Unity's hit stands in, so a sprite the game passes over does not give the click to one behind it")]
        [NotOriginal(NotOriginalKind.Placeholder, "the item's +N (when it is identified, cursor_set_held_item) comes with items")]
        public static IEnumerable<Request> Sprites(GameState g, int fl, int kind, int index, Out<int> taken)
        {
            taken.Value = 0;
            if (kind == SightFloorItem)
            {
                if ((fl & 1) == 0 || index < 0 || index >= g.Here.FloorItems.Count) yield break;
                int type = g.Here.FloorItems[index].Type;
                if (!FloorItems.Take(g, index)) yield break;
                g.PostMessage(g.Clicks.PickUpMessage + (g.ItemTypes != null ? g.ItemTypes.Name(type) : ""));    // hud_msg_post
                if (g.Story != null) yield return Request.Call(g.Story.ItemPickedUp(type));
                taken.Value = 1;
            }
            else if ((kind == SightFigure || kind == SightFixture) && g.Story != null)
                yield return Request.Call(g.Story.SpriteClicked(kind, index, fl, taken));
        }

        /// <summary>
        /// What the pointer is over in the 3D view, for its picture: the presentation's hit (<paramref name="kind"/>,
        /// <paramref name="index"/>) after the game's rules: 2 something to click or talk to, 1 a hostile figure, 0 nothing
        /// (also while a screen other than the view is up, such as a picture; a spoken sentence or a placard is no screen).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/monster/kinds.c", "view_target_at_cursor")]
        [NotOriginal(NotOriginalKind.Placeholder, "the original looks through its draw list (skipping hostile figures by a one-sided distance test, B101); Unity's hit stands in")]
        public static int PointerTarget(GameState g, int kind, int index)
        {
            if (g.UiScreen != ScreenView || g.Story == null) return 0;
            return kind == SightFigure || kind == SightFixture ? g.Story.PointerTarget(kind, index) : 0;
        }

        /// <summary>
        /// The wall point a click at screen row <paramref name="row"/>, view column <paramref name="column"/> (counted from
        /// <see cref="ViewColumn0"/>) uses: false when the wall there is drawn smaller than <see cref="NearWall"/>, else from
        /// <see cref="WallHitFar"/> for a wall larger than the tiles and <see cref="RayCast.PickWallPoint"/> for the others.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/world/interact.c", "interact_click")]
        static bool WallPointAt(GameState g, int row, int column, out WallPoint p)
        {
            var columns = g.Rays.Columns;
            int size = column < columns.Length ? columns[column].Height / 8 : 0;
            if (size < NearWall)
            {
                p = default;
                return false;
            }
            p = size >= g.View.TileCount ? WallHitFar(g, size, row, column) : RayCast.PickWallPoint(g, size, row, column);
            return true;
        }

        /// <summary>
        /// Where the use key clicks (screen row, column): when the wall in the middle of the view carries an enabled switch
        /// or lock, the point of its area (<see cref="ClickTables.InSwitchArea"/>, <see cref="ClickTables.InKeyhole"/>) in
        /// the view column nearest the middle that shows that wall, topmost row first, as a click there finds it
        /// (<see cref="WallPointAt"/>); with an item held only rows a click does not drop it on (up to
        /// <see cref="DropRow"/>). Otherwise, or when no point of the area is in view, the middle of the view.
        /// </summary>
        static (int row, int col) UsePoint(GameState g, ScreenBox view)
        {
            int midRow = view.Y + view.H / 2, midCol = view.X + view.W / 2;
            var columns = g.Rays.Columns;
            int mid = midCol - ViewColumn0;
            if (g.Clicks == null || columns == null || mid < 0 || mid >= columns.Length || !WallPointAt(g, midRow, mid, out var front))
                return (midRow, midCol);
            var obj = g.Here.Objects.Find(front.CellX, front.CellY);
            if (obj == null || !obj.Enabled || obj.Kind != CellObjects.KindSwitch && obj.Kind != CellObjects.KindLock) return (midRow, midCol);
            int lastRow = view.Y + view.H - 1;
            if (g.HeldItem != -1 && lastRow > DropRow) lastRow = DropRow;
            int first = Math.Max(0, view.X - ViewColumn0), end = Math.Min(columns.Length, view.X + view.W - ViewColumn0);
            for (int d = 0; d < end - first; d++)
            for (int side = 0; side < (d == 0 ? 1 : 2); side++)
            {
                int c = side == 0 ? mid + d : mid - d;
                if (c < first || c >= end || columns[c].Cell != columns[mid].Cell) continue;
                for (int r = view.Y; r <= lastRow; r++)
                {
                    if (!WallPointAt(g, r, c, out var p) || p.CellX != front.CellX || p.CellY != front.CellY || p.Position < 0) continue;
                    bool inArea = obj.Kind == CellObjects.KindSwitch ? g.Clicks.InSwitchArea(p.Texture, p.Row, p.Position)
                                                                     : g.Clicks.InKeyhole(p.Texture, p.Row, p.Position);
                    if (inArea) return (r, c + ViewColumn0);
                }
            }
            return (midRow, midCol);
        }

        /// <summary>
        /// The wall in column <paramref name="column"/> of the last cast drawn larger than the tiles (size
        /// <paramref name="size"/>): its texture, texture column and cell, and the texture row (0 to 127) whose lower edge
        /// lies beyond screen row <paramref name="row"/> on a wall of height 4 x size; -1 when none does.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/world/interact.c", "interact_wall_hit_far")]
        public static WallPoint WallHitFar(GameState g, int size, int row, int column)
        {
            var r = g.Rays.Columns[column];
            int width = g.Here.Data.Width;
            var p = new WallPoint
            {
                Texture = r.Wall,
                Position = r.Position >> 6,
                CellX = r.Cell % width,
                CellY = r.Cell / width,
                Row = -1,
            };
            int span = size * 4;
            int top = 0x84 - span / 2 + span / 8;
            for (int k = 0; k < 0x80; k++)
                if (row < (span * k + 0x40) / 128 + top)
                {
                    p.Row = k;
                    break;
                }
            return p;
        }

        /// <summary>
        /// A click at (<paramref name="row"/>, <paramref name="col"/>) of switch texture <paramref name="texture"/> of
        /// switch <paramref name="sw"/>: when the switch is enabled and the click is in the area of its texture
        /// (<see cref="ClickTables.SwitchHits"/>, either position), the switch flips, sounds by the wall type of its cell
        /// and runs its trigger script; <paramref name="hit"/> is then 1.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/world/interact.c", "interact_click_switch")]
        [OriginalBug("B139", "the table scan ended only on a match (the end test compared a zero-extended word with -1), so a texture that is no switch " +
                             "scanned past the table: the end marker matched textures 0xfffe and 0xffff and the door sound table behind it others",
                     "the end of the table means no switch", "src/game/world/interact.c:339-348")]
        [OriginalBug("B900", "for a texture that matches nothing behind the table the scan of B139 ran through the whole address space",
                     "the end of the table means no switch", "src/game/world/interact.c:339-348")]
        public static IEnumerable<Request> ClickSwitch(GameState g, int row, int col, int texture, CellRecord sw, Out<int> hit)
        {
            hit.Value = 0;
            if (!sw.Enabled) yield break;
            var t = g.Clicks;
            if (!t.InSwitchArea(texture, row, col)) yield break;
            int sound = t.SwitchSound(WallTypeAt(g, sw.X, sw.Y));
            sw.Flags ^= 0x01;
            g.WallsChanged++;
            g.Events.Post(GameEventKind.Sound, g.WorldSoundBase + sound, 0xff);
            hit.Value = 1;
            yield return Request.Call(TriggerScripts.Run(g, sw.Trigger));
        }

        /// <summary>
        /// A click at (<paramref name="row"/>, <paramref name="col"/>) of lock texture <paramref name="texture"/> of lock
        /// <paramref name="lk"/>: when the lock is enabled and the click is in the keyhole of its texture
        /// (<see cref="ClickTables.InKeyhole"/>) the click is used (<paramref name="hit"/> 1). The key opens it: the unlock
        /// sound, its trigger script, and the lock stays open (enabled flag cleared); a held item that does not fit sets
        /// the wrong-key story event.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/world/interact.c", "interact_click_lock")]
        [NotOriginal(NotOriginalKind.Placeholder, "the thieves' tools (the pick, with B081) come with items; the key: a held item fits when it is the key " +
                                                  "(the original also takes a container holding it, item_container_holds), and with nothing held a key in " +
                                                  "the shared inventory opens")]
        public static IEnumerable<Request> ClickLock(GameState g, int row, int col, int texture, CellRecord lk, Out<int> hit)
        {
            hit.Value = 0;
            if (!lk.Enabled) yield break;
            var t = g.Clicks;
            if (!t.InKeyhole(texture, row, col)) yield break;
            hit.Value = 1;
            if (g.HeldItem != -1 && g.HeldItem == t.ThievesTools) yield break;
            bool held = g.HeldItem != -1;
            if (held ? g.HeldItem == lk.Arg6 : g.SharedItems.Has(lk.Arg6))
            {
                g.Events.Post(GameEventKind.Sound, g.WorldSoundBase + t.UnlockSound, 0xff);
                yield return Request.Call(TriggerScripts.Run(g, lk.Trigger));
                lk.Flags = (byte)(lk.Flags & ~0x04);
            }
            else if (held) g.PendingStoryEvent = t.WrongKeyEvent;
        }

        /// <summary>
        /// Step mode on or off; switching it on turns the party to the nearest quarter (<see cref="Facing.SnapToQuarter"/>)
        /// and centres it on its cell. Posts the message of the new mode.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/world/interact.c", "interact_toggle_step_mode")]
        [NotOriginal(NotOriginalKind.Placeholder, "mon_snap_to_grid: the figures are not centred on their cells; it comes with the figures' movement")]
        public static void ToggleStepMode(GameState g)
        {
            g.StepMovement = !g.StepMovement;
            if (g.StepMovement)
            {
                g.Facing = Facing.SnapToQuarter(g.Facing);
                g.PartyX = (g.PartyX & ~0xFFFF) | CellCentre;
                g.PartyY = (g.PartyY & ~0xFFFF) | CellCentre;
            }
            var t = g.Clicks;
            g.PostMessage(g.StepMovement ? t?.SteppingOn ?? "" : t?.SteppingOff ?? "");
        }

        /// <summary>
        /// Door <paramref name="door"/> on cell (<paramref name="x"/>, <paramref name="y"/>) starts to move when nothing
        /// stands in its doorway (<see cref="LevelDoors.TryToggle"/>) and sounds (<see cref="DoorSound"/>). True when it moves.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/world/interact.c", "door_try_toggle")]
        public static bool ToggleDoor(GameState g, int x, int y, CellRecord door)
        {
            if (!g.Here.Doors.TryToggle(door, PartyMotion.DoorwayClear(g, x, y))) return false;
            DoorSound(g, door);
            return true;
        }

        /// <summary>
        /// The sound of door <paramref name="door"/> starting to move: by the wall type of its cell
        /// (<see cref="ClickTables.DoorSound"/>), its volume falling by 8 of 64 per cell of distance to the party (the larger
        /// of rows and columns), none from 8 cells on. A door that is not at an end phase with a step pending makes none
        /// (the original's pan call there is empty).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/world/interact.c", "door_play_sound")]
        public static void DoorSound(GameState g, CellRecord door)
        {
            int rows = Math.Abs(door.Y - (g.PartyY >> 16)), cols = Math.Abs(door.X - (g.PartyX >> 16));
            int dist = cols > rows ? cols : rows;
            int falloff = 0x40 - dist * 8;
            if (falloff <= 0) return;
            int volume = (falloff * 0xff + 0x20) / 0x40;
            if ((door.Arg6 == DoorLeaves.Open || door.Arg6 == DoorLeaves.Closed) && door.Arg7 != 0)
                g.Events.Post(GameEventKind.Sound, g.WorldSoundBase + (g.Clicks?.DoorSound(WallTypeAt(g, door.X, door.Y)) ?? 0), volume);
        }

        /// <summary>The wall type of cell (<paramref name="x"/>, <paramref name="y"/>): the first texture table's entry for the cell's wall bits (wall_tex0).</summary>
        static int WallTypeAt(GameState g, int x, int y)
        {
            var lv = g.Here.Data;
            var tables = lv.Header.TextureTables;
            int k = lv.WordAt(x + lv.Width * y) & 0x3f;
            return tables.Length > 0 && tables[0] != null && k < tables[0].Length ? tables[0][k] : -1;   // a level without tables: no type
        }
    }
}
