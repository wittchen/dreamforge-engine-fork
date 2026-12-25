// SPDX-License-Identifier: GPL-3.0-only
// Clicks while playing (revenloft-re src/game/world/interact.c): the click ring goes to the screen on show; on the play
// screen the box under a click says what it is (the 3D view, a member's hand, spell panel or portrait, the two spell
// panels, the step mode button, the movement panel). In the view a click uses the wall object under it, a door, a switch,
// a lock or a picture, found through the column records of the last cast (RayCast). Which figure, fixture or floor item
// is under a click or the pointer the presentation's hit says (Thomas, 17.12.2026: Unity as today); whether it is near
// enough to click, and a hostile figure to attack, the last frame's draw list (GameState.DrawList). Coordinates are the
// original's: x the screen row, y the screen column.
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
        /// <summary>The screens that take clicks (g_ui_screen): the play screen (UI_SCREEN_VIEW), the inventory, the automap and spell screens.</summary>
        public const int ScreenView = 0, ScreenInventory = 1, ScreenAutomap = 4;
        /// <summary>The presentation's hit kinds (<see cref="InputState.SightKind"/>).</summary>
        public const int SightFigure = 1, SightFixture = 2, SightFloorItem = 3;
        /// <summary>A click in the view below this screen row drops the held item (S; a game's own: <see cref="ClickTables.DropRow"/>).</summary>
        public const int DropRow = 0xbc;
        /// <summary>The view's first screen column: the column records count from here.</summary>
        public const int ViewColumn0 = 0x20;
        /// <summary>Walls drawn smaller than this (the column's height / 8) are too far to use.</summary>
        public const int NearWall = 0x2d;
        /// <summary>A 16.16 position's fraction at the middle of its cell (CELL_CENTRE).</summary>
        const int CellCentre = 0x8000;
        /// <summary>
        /// The pointer finds a sprite only in the screen box the sprite pass gave it, and the pass gives boxes from this
        /// scale level (size / 8) on; below it the box stays empty. A click computes its own boxes from
        /// <see cref="DrawList.ClickMinScale"/> on.
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/view/sprites.c", "view_collect_monsters, view_collect_fixtures, view_collect_floor_items")]
        public const int PointerMinScale = 0x28;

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
        /// Hands every click in the ring, oldest first, to the screen on show: the play screen's to <see cref="Click"/>, the
        /// inventory's to <see cref="InventoryScreen.Click"/>, the automap's to <see cref="AutomapScreen.Click"/>.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/world/interact.c", "ui_click_dispatch")]
        [NotOriginal(NotOriginalKind.Placeholder, "the cursor's saved rectangle is the presentation's")]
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
                    else if (g.UiScreen == ScreenInventory) yield return Request.Call(InventoryScreen.Click(g, e.X, e.Y, e.Flags));
                    else if (g.UiScreen == ScreenAutomap) yield return Request.Call(AutomapScreen.Click(g, e.X, e.Y, e.Flags));
                }
            } while (more);
        }

        /// <summary>
        /// A click at screen row <paramref name="x"/>, column <paramref name="y"/> with button bits <paramref name="fl"/> on
        /// the play screen. In the view: the other button selects the next hand; with an item held a click below
        /// <see cref="DropRow"/> drops it 1.5 cells away towards the click's column; otherwise a figure, fixture or floor
        /// item under the click takes it, then the wall object under it: a door opens or closes, a switch, a lock, a
        /// picture. A click that hits nothing with an item held throws the item; a click that was not used walks the party
        /// towards it. A hand button goes to <see cref="HandUse.ClickHand"/>, a portrait to <see cref="HandUse.ClickMember"/>,
        /// a caster icon opens or closes its member's spell panel (<see cref="SpellPanels.Toggle"/>) or opens the game's own window (<see cref="SpellTables.Window"/>), and the strip between a
        /// pair's portraits goes to their spell panel when it is open (<see cref="SpellPanels.Click"/>). With mouse look on
        /// the view's buttons are the same in every game: the left one takes and uses, the right one puts the item held down
        /// or throws it (<see cref="PutDown"/>), a key selects the next hand (<see cref="Mouse.ClickNextHand"/>), and a click
        /// while looking around never walks.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/world/interact.c", "interact_click")]
        [OriginalBug("B143", "the other button and the drop still walked the party, to the click's row and column unchanged; a picture walked after it; " +
                             "a far wall without a texture row left the row uninitialised; after the sprite / wall path the walk's first tick took " +
                             "the click's column less 0x20 (the next ticks read the pointer unshifted)",
                     "no walk after the other button, a drop or a picture; a far wall without a row gives row -1 as a near wall does; " +
                     "the walk's first tick takes the click's own column",
                     "src/game/world/interact.c:974-1004")]
        [NotOriginal(NotOriginalKind.Addition, "the owner, 24.12.2026: with mouse look on left takes and uses, right puts down, in all three games; the original's S takes and throws " +
                                               "with the left button, M and P take with the right one")]
        public static IEnumerable<Request> Click(GameState g, int x, int y, int fl, int sightKind = 0, int sightIndex = -1)
        {
            if (fl == Mouse.ClickNextHand)
            {
                HandUse.SelectNextHand(g);
                yield break;
            }
            int i = CaseAt(g.Controls, x, y);
            if (i < 0) yield break;
            var area = g.Controls.Areas[i];
            bool look = g.Input.MouseLook;
            if (area.Action == ScreenAction.View && look && (fl & Mouse.ButtonRight) != 0)
            {
                if (g.HeldItem != -1) yield return Request.Call(PutDown(g, x, y));
            }
            else if (area.Action == ScreenAction.View && g.Clicks.ByRecord) yield return Request.Call(ClickViewByRecord(g, x, y, fl, sightKind, sightIndex));
            else if (area.Action == ScreenAction.View)
            {
                bool walk = true, miss = false;
                if ((fl & 2) != 0)
                {
                    HandUse.SelectNextHand(g);
                    walk = false;
                }
                else if (!look && g.HeldItem != -1 && x > g.Clicks.DropRow)
                {
                    yield return Request.Call(FloorItems.DropChecked(g, y, g.HeldItem, g.HeldFlag, g.PartyX, g.PartyY, true, true));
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
                                    case var _ when g.Here.Objects.IsPicture(obj):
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
                if (miss && !look && g.HeldItem != -1)
                {
                    yield return Request.Call(ThrownItems.Throw(g, g.HeldItem, g.HeldFlag, y, -1));
                    g.SetHeldItem(-1, 0);
                    walk = false;
                }
                if (walk && !g.Input.Looking)
                {
                    MovePanel.BeginViewClick(g);
                    MovePanel.ClickMove(g, x, y + ViewColumn0);   // y was moved into the view for the sprites and walls (B143)
                }
                yield break;
            }
            else if (area.Action == ScreenAction.Hand) yield return Request.Call(HandUse.ClickHand(g, area.Member, area.Index, fl));
            else if (area.Action == ScreenAction.Caster && g.Spells.Window != null) yield return Request.Call(g.Spells.Window(g, area.Member));
            else if (area.Action == ScreenAction.Caster) SpellPanels.Toggle(g, area.Member);
            else if (area.Action == ScreenAction.Portrait) yield return Request.Call(HandUse.ClickMember(g, area.Member, x, y, fl));
            else if (area.Action == ScreenAction.SpellBar)
            {
                if (g.SpellPanelOpen[area.Index] != SpellPanels.Closed) yield return Request.Call(SpellPanels.Click(g, area.Index, x, y));
            }
            else if (area.Action == ScreenAction.StepToggle)
            {
                ToggleStepMode(g);
                if (g.OwnOptions != null) OptionsFile.Save(g);      // M: 0x35718, 0x164a0
            }
            else if (area.Action == ScreenAction.MovePanel) MovePanel.ClickMove(g, x, y);
            else if (area.Action == ScreenAction.QuickSave) yield return Request.Call(SaveScreens.QuickSave(g));
            else if (area.Action == ScreenAction.QuickLoad) yield return Request.Call(SaveScreens.QuickLoadClicked(g));
            else if (area.Action == ScreenAction.Automap) yield return Request.Call(AutomapScreen.Screen(g));
            else if (area.Action == ScreenAction.GameMenu && g.OwnMenu != null) yield return Request.Call(g.OwnMenu(g));
            else if (area.Action == ScreenAction.Options && g.OwnOptions != null) yield return Request.Call(g.OwnOptions(g));
        }

        /// <summary>
        /// A click in the view by M's rules. The right button takes the floor item under it; with an item on the pointer it
        /// puts the item down below <see cref="ClickTables.DropRow"/> and throws it above, but an item that cannot be put
        /// down (<see cref="ClickTables.Undroppable"/>) only raises its story event. The left button uses what is under it,
        /// a figure, then the door, switch, lock or picture on the wall (<see cref="RecordClicks.PointAt"/>), and else
        /// walks the party towards it.
        /// </summary>
        [PortedFrom("menzo-code2", "0x00037328")]
        [OriginalBug("DF-E241", "as B143: a right click that took nothing, an item that cannot be put down and a picture looked at walked the party; the walk's first tick took the column less the view's first",
                     "only an unused left click walks, to its own column", "0x00037328")]
        static IEnumerable<Request> ClickViewByRecord(GameState g, int x, int y, int fl, int sightKind, int sightIndex)
        {
            var used = new Out<int>();
            if ((fl & Mouse.ButtonRight) != 0)
            {
                yield return Request.Call(g.HeldItem == -1 ? Sprites(g, fl, sightKind, sightIndex, used) : PutDown(g, x, y));
                yield break;
            }
            if ((fl & Mouse.ButtonLeft) == 0) yield break;
            yield return Request.Call(Sprites(g, fl, sightKind, sightIndex, used));
            if (used.Value == 0 && RecordClicks.PointAt(g, x, y - ViewColumn0, out var p))
            {
                var obj = g.Here.Objects.Find(p.CellX, p.CellY);
                if (obj?.Kind == CellObjects.KindDoor) used.Value = ToggleDoor(g, p.CellX, p.CellY, obj) ? 1 : 0;
                else if (obj?.Kind == CellObjects.KindSwitch) yield return Request.Call(ClickSwitch(g, p.Row, p.Position, p.Texture, obj, used));
                else if (obj?.Kind == CellObjects.KindLock) yield return Request.Call(ClickLock(g, p.Row, p.Position, p.Texture, obj, used));
                else if (g.Here.Objects.IsPicture(obj))
                {
                    used.Value = 1;
                    int picture = obj.Overlay >> 8 & 0xff;
                    if (picture == g.Clicks.StoryPicture) yield return Request.Call(Conversation.Start(g, g.Clicks.StoryConversation));
                    else if (g.Clicks.SpokenFrom < 0 || picture < g.Clicks.SpokenFrom) yield return Request.Call(PicturePage.Show(g, picture));
                    else yield return Request.Call(g.Story.WallSpoken(picture));
                }
            }
            if (used.Value != 0 || g.Input.Looking) yield break;
            MovePanel.BeginViewClick(g);
            MovePanel.ClickMove(g, x, y);
        }

        /// <summary>
        /// The item held goes out of the hand at screen row <paramref name="x"/>, column <paramref name="y"/>: below
        /// <see cref="ClickTables.DropRow"/> it is put down, above it is thrown; one that cannot be put down only raises its story event.
        /// </summary>
        [PortedFrom("menzo-code2", "0x00037328")]
        static IEnumerable<Request> PutDown(GameState g, int x, int y)
        {
            int item = g.HeldItem;
            if (FloorItems.Refuses(g, item)) yield break;
            if (x > g.Clicks.DropRow) yield return Request.Call(FloorItems.DropChecked(g, y, item, g.HeldFlag, g.PartyX, g.PartyY, true, true));
            else
            {
                yield return Request.Call(ThrownItems.Throw(g, item, g.HeldFlag, y - ViewColumn0, -1));
                g.SetHeldItem(-1, 0);
            }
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
        /// item clicked with the main button goes to the cursor, "You pick up", its name and, when it is identified, its
        /// +N go to the message line and the game hears of it; with an item already on the cursor the click does nothing
        /// (DF-E2). A sprite the last frame's draw list does not show at <see cref="DrawList.ClickMinScale"/> or more (too far,
        /// or not drawn) does not take the click, whatever it is. A hostile figure that is there and near enough to attack
        /// (<see cref="DrawList.InAttackReach"/>) takes the click: with the main button the active hand attacks it when it is usable and can attack
        /// (<see cref="HandUse.UseHand"/>), then the next hand becomes active (<see cref="HandUse.SelectNextHand"/>); one
        /// that is absent or too far is passed over. Other figures and fixtures go to the game's rules.
        /// <paramref name="taken"/> gets 1 when the click was used.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/world/interact.c", "interact_click_sprites")]
        [NotOriginal(NotOriginalKind.Addition, "Thomas, 17.12.2026 (Unity as today): the presentation's hit says which sprite is under the click, not the draw list's " +
                                               "click boxes (view_sprite_screen_box); so a sprite the game passes over (a hostile figure absent or too far, a floor item " +
                                               "clicked with the other button) does not give the click to one behind it, the boxes' errors (B141 a and b) do not arise, " +
                                               "and the click's box (from CLICK_MIN_SCALE on) is Unity's hit; the scale level is the draw list's")]
        [OriginalBug("DF-E2", "a click on a floor item with an item on the cursor put the floor item on the cursor; the item held before was lost",
                     "the click is not taken while the cursor holds an item: the floor item stays, nothing is lost, the party does not walk",
                     "src/game/world/interact.c:881-882, 507-509")]
        public static IEnumerable<Request> Sprites(GameState g, int fl, int kind, int index, Out<int> taken)
        {
            taken.Value = 0;
            if (kind < SightFigure || kind > SightFloorItem || !InReach(g, kind, index, g.Clicks.ClickMinScale)) yield break;   // view_sprite_screen_box
            if (kind == SightFloorItem)
            {
                if ((fl & (g.Clicks.ByRecord && !g.Input.MouseLook ? Mouse.ButtonRight : Mouse.ButtonLeft)) == 0 || index < 0 || index >= g.Here.FloorItems.Count) yield break;
                if (g.HeldItem != -1)
                {
                    taken.Value = 1;
                    yield break;
                }
                int type = g.Here.FloorItems[index].Type;
                if (g.Numbers.ItemTrap != null) yield return Request.Call(g.Numbers.ItemTrap(g, g.Here.FloorItems[index]));
                FloorItems.Take(g, index);
                var info = g.ItemTypes?[type];
                string text = g.Phrase(g.Clicks.PickUpMessage) + (g.ItemTypes != null ? g.ItemTypes.Name(type) : "");
                if (g.HeldFlag != 0 && info != null && info.Enchantment != 0) text += " +" + info.Enchantment;
                g.PostMessage(text);    // hud_msg_post
                if (g.Story != null) yield return Request.Call(g.Story.ItemPickedUp(type));
                taken.Value = 1;
            }
            else if (kind == SightFigure && index >= 0 && index < g.Here.Monsters.Count && g.TypeOf(index).Hostile)
            {
                // The game's figures to talk to or greet are no hostile types, so the original's order (talk, greet, then
                // the attack) holds when the attack comes first here.
                if (!g.Numbers.FiguresFight || !FigureCombat.Strikeable(g, g.Here.Monsters[index]) || !g.DrawList.InAttackReach(index)) yield break;
                int member = g.ActiveHand / 2, hand = g.ActiveHand % 2;
                if ((fl & 1) != 0 && g.Party[member] != null && HandRules.Usable(g, member, hand) && HandRules.CanAttack(g, member, hand))
                    yield return Request.Call(HandUse.UseHand(g, member, hand, index));
                HandUse.SelectNextHand(g);
                taken.Value = 1;
            }
            else if ((kind == SightFigure || kind == SightFixture) && g.Story != null)
                yield return Request.Call(g.Story.SpriteClicked(kind, index, fl, taken));
        }

        /// <summary>
        /// What the pointer is over in the 3D view, for its picture: the presentation's hit (<paramref name="kind"/>,
        /// <paramref name="index"/>) after the game's rules: 3 something to take or use, 2 someone to talk to, 1 a hostile figure, 0 nothing
        /// (also while a screen other than the view is up, such as a picture; a spoken sentence or a placard is no screen).
        /// A figure or fixture the last frame's draw list does not show at <see cref="PointerMinScale"/> or more (too far, or
        /// not drawn) counts as nothing, and so does a hostile figure not near enough to attack (<see cref="DrawList.InAttackReach"/>).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/monster/kinds.c", "view_target_at_cursor")]
        [PortedFrom("menzo-code2", "0x0004a110")]
        [NotOriginal(NotOriginalKind.Addition, "Thomas, 17.12.2026 (Unity as today): the presentation's hit says which sprite is under the pointer, not the draw list's " +
                                               "click boxes; a hostile figure the original skips does not show one behind it. " +
                                               "The box the sprite pass gives from PointerMinScale on is Unity's hit; the boxes a click writes from CLICK_MIN_SCALE on, " +
                                               "which the original's pointer reads until the next frame, are not ported")]
        [OriginalBugKept("B101", "the lead, 17.12.2026, by the rule Provenance (inventory B.2: keep, mark). revenloft-re records as likely: the skip of hostile figures " +
                                 "is a one-sided distance window, a lower bound of scale only ((distance - 0x7d00) >> 3 < 0x39, no upper bound), so every hostile figure " +
                                 "smaller than scale 0x39 is passed over by the pointer. Kept: such a figure shows no attack pointer, the same one-sided bound as the " +
                                 "click's ATTACK_MIN_SCALE (interact.c:905); only the pointer's picture", "src/game/monster/kinds.c:85-87")]
        [NotOriginal(NotOriginalKind.Addition, "the owner, 24.12.2026: with mouse look on the cursor shows what a click would take and nothing more; 25.12.2026: S shows a floor item without mouse look too")]
        public static int PointerTarget(GameState g, int kind, int index)
        {
            if (g.UiScreen != ScreenView || g.Story == null) return 0;
            bool look = g.Input.MouseLook;
            int reach = look ? g.Clicks.ClickMinScale : g.Clicks.PointerMinScale;
            if (kind == SightFloorItem && g.Style == PlayStyle.Original) return g.Clicks.ByRecord && InReach(g, kind, index, reach) ? 3 : 0;
            if (kind == SightFloorItem) return (g.HeldItem == -1 || !look && g.Clicks.ByRecord) && InReach(g, kind, index, g.Clicks.ClickMinScale) ? 3 : 0;
            if ((kind == SightFigure || kind == SightFixture) && !InReach(g, kind, index, reach)) return 0;   // the box the sprite pass gave
            if (kind == SightFigure && index >= 0 && index < g.Here.Monsters.Count && g.TypeOf(index).Hostile
                && (!g.Numbers.FiguresFight || !FigureCombat.Strikeable(g, g.Here.Monsters[index]) || !g.DrawList.InAttackReach(index))) return 0;   // B101
            return kind == SightFigure || kind == SightFixture ? g.Story.PointerTarget(kind, index) : 0;
        }

        /// <summary>
        /// What mouse look's pointer can take there (<see cref="PointerTarget"/>); while the game asks for a hostile figure
        /// (<see cref="PointerQuestion.Figure"/>) 1 for one in the view at any distance and 0 for all else.
        /// </summary>
        [NotOriginal(NotOriginalKind.Addition, "the owner, 24.12.2026: mouse look's pointer forgives a near miss, so the presentation asks what beside it is worth a click")]
        public static int LookTarget(GameState g, int kind, int index) =>
            g.Input.Asked == PointerQuestion.Figure ? (SpellTargets.MonsterAtPoint(g, 0, 0, kind, index) >= 0 ? 1 : 0) : PointerTarget(g, kind, index);

        /// <summary>
        /// Whether a door, switch, lock or picture lies under screen row <paramref name="x"/>, column <paramref name="y"/>
        /// near enough to use, by the rules of <see cref="Click"/>: what the pointer is on exactly goes before a
        /// sprite beside it. Changes nothing.
        /// </summary>
        [NotOriginal(NotOriginalKind.Addition, "the owner, 24.12.2026: mouse look's pointer forgives a near miss, but an exact hit goes first")]
        public static bool WallUsableAt(GameState g, int x, int y)
        {
            if (g.Here == null || y < ViewColumn0) return false;
            var t = g.Clicks;
            if (!(t.ByRecord ? RecordClicks.PointAt(g, x, y - ViewColumn0, out var p) : WallPointAt(g, x, y - ViewColumn0, out p) && p.Position >= 0)) return false;
            var obj = g.Here.Objects.Find(p.CellX, p.CellY);
            if (obj == null) return false;
            switch (obj.Kind)
            {
                case CellObjects.KindDoor: return true;
                case CellObjects.KindSwitch: return obj.Enabled && (t.ByRecord ? RecordClicks.Hit(g, obj, p.Texture, p.Row, p.Position) : t.InSwitchArea(p.Texture, p.Row, p.Position));
                case CellObjects.KindLock: return obj.Enabled && (t.ByRecord ? RecordClicks.Hit(g, obj, p.Texture, p.Row, p.Position) : t.InKeyhole(p.Texture, p.Row, p.Position));
                default: return g.Here.Objects.IsPicture(obj);
            }
        }

        /// <summary>
        /// The last frame's draw list shows the sprite of the presentation's hit (<paramref name="kind"/> 1 to 3,
        /// <paramref name="index"/>) at scale level <paramref name="minScale"/> or more; one it does not hold (not drawn) is not.
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/view/sprbox.c", "view_sprite_screen_box")]
        static bool InReach(GameState g, int kind, int index, int minScale)
        {
            var drawKind = kind == SightFigure ? SpriteKind.Monster : kind == SightFixture ? SpriteKind.Fixture : SpriteKind.FloorItem;
            return g.DrawList.ScaleOf(drawKind, index) >= minScale;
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
            if (size < g.Clicks.NearWall)
            {
                p = default;
                return false;
            }
            p = size >= g.View.TileCount ? WallHitFar(g, size, row, column) : RayCast.PickWallPoint(g, size, row, column);
            return true;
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
        [PortedFrom("menzo-code2", "0x00035d34")]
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
            if (!(t.ByRecord ? RecordClicks.Hit(g, sw, texture, row, col) : t.InSwitchArea(texture, row, col))) yield break;
            int sound = t.SwitchSound(WallTypeAt(g, sw.X, sw.Y));
            Flip(t, sw);
            g.WallsChanged++;
            SoundQueue.Queue(g, g.WorldSoundBase + sound, SoundQueue.FullVolume, 1, 2);
            hit.Value = 1;
            yield return Request.Call(TriggerScripts.Run(g, sw.Trigger));
        }

        /// <summary>
        /// A switch goes to its other position. Where records hold the picture on the wall (<see cref="ClickTables.ByRecord"/>)
        /// that changes too: the next one while one of the two position bits is set, else the one before.
        /// </summary>
        public static void Flip(ClickTables t, CellRecord sw)
        {
            sw.Flags ^= 0x01;
            if (t.ByRecord && sw.Overlay != 0) sw.Overlay += (short)((sw.Flags & 0x03) != 0 ? 1 : -1);
        }

        /// <summary>
        /// A click at (<paramref name="row"/>, <paramref name="col"/>) of lock texture <paramref name="texture"/> of lock
        /// <paramref name="lk"/>: when the lock is enabled and the click is in the keyhole of its texture
        /// (<see cref="ClickTables.InKeyhole"/>) the click is used (<paramref name="hit"/> 1). With the thieves' tools on
        /// the cursor a lock they can pick (<see cref="ClickTables.Pickable"/>) is picked by the party's first thief: a d20
        /// of at most the thief's level + 3 that is not 20 opens it; a failure, or no thief, breaks the tools on a second
        /// d20 of 2 or less. Any other item on the cursor opens the lock when it is the key or holds it
        /// (<see cref="Containers.Holds"/>), else it raises the wrong-key story event. Opening: the unlock sound, the lock's
        /// trigger script, and the lock stays open (enabled flag cleared).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/world/interact.c", "interact_click_lock")]
        [PortedFrom("menzo-code2", "0x00035b5c, 0x00035ae4")]
        [OriginalBug("DF-E240", "Menzoberranzan has B081 too: the pick opened on a roll of at least the thief's level + 3",
                     "it opens on a roll of at most level + 3, a 20 always fails", "0x00035b5c")]
        [OriginalBug("B081", "the pick opened on a roll of at least the thief's level + 3, so a higher level picked worse (level 1: 80 %, from level 17 never)",
                     "it opens on a roll of at most level + 3, a 20 always fails (level 1, 5, 10, 15: 20, 40, 65, 90 %)", "src/game/world/interact.c:298-300")]
        public static IEnumerable<Request> ClickLock(GameState g, int row, int col, int texture, CellRecord lk, Out<int> hit)
        {
            hit.Value = 0;
            if (!lk.Enabled) yield break;
            var t = g.Clicks;
            if (!(t.ByRecord ? RecordClicks.Hit(g, lk, texture, row, col) : t.InKeyhole(texture, row, col))) yield break;
            hit.Value = 1;
            if (t.LockUsed != null)
            {
                yield return Request.Call(t.LockUsed(g, lk));
                yield break;
            }
            if (g.HeldItem != -1 && g.HeldItem == t.ThievesTools)
            {
                if (!t.Pickable(g.Level, lk))
                {
                    g.PendingStoryEvent = t.NotPickableEvent;
                    yield break;
                }
                FindThief(g, out int thief, out int skill);
                bool opened = false;
                if (thief != -1)
                {
                    int roll = Dice.Roll(g.Random, 1, 20, 0, 0);
                    skill += 3;
                    opened = roll != 20 && roll <= skill;
                }
                if (opened) yield return Request.Call(Unlock(g, lk));
                else if (Dice.Roll(g.Random, 1, 20, 0, 0) <= 2)
                {
                    g.SetHeldItem(-1, 0);
                    g.PendingStoryEvent = t.ToolsBrokenEvent;
                }
                else g.PendingStoryEvent = t.PickFailedEvent;
                yield break;
            }
            if (g.HeldItem == -1) yield break;
            if (g.HeldItem == lk.Arg6 || HandUse.HasContents(g, g.HeldItem) && Containers.Holds(g, g.HeldItem, lk.Arg6)) yield return Request.Call(Unlock(g, lk));
            else g.PendingStoryEvent = t.WrongKeyEvent;
        }

        // The lock opens: the unlock sound, its trigger script, the enabled flag cleared. M's lock stays enabled: the key locks again.
        static IEnumerable<Request> Unlock(GameState g, CellRecord lk)
        {
            SoundQueue.Queue(g, g.WorldSoundBase + g.Clicks.UnlockSound, SoundQueue.FullVolume, 1, 2);
            yield return Request.Call(TriggerScripts.Run(g, lk.Trigger));
            if (!g.Clicks.ByRecord) lk.Flags = (byte)(lk.Flags & ~0x04);
        }

        /// <summary>
        /// The first member who can act and has the thief class in one of the three class slots (<paramref name="member"/>)
        /// and that class's level (<paramref name="level"/>); both -1 when there is none.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/world/interact.c", "party_find_thief")]
        public static void FindThief(GameState g, out int member, out int level)
        {
            for (int k = 0; k < GameState.PartySize; k++)
            {
                var c = g.Party[k];
                if (c == null || (c.Status & PartyMotion.CannotAct) != 0) continue;
                for (int slot = 0; slot < 3; slot++)
                    if (c.ClassIds[slot] == ItemRules.ClassThief)
                    {
                        member = k;
                        level = c.Levels[slot];
                        return;
                    }
            }
            member = -1;
            level = -1;
        }

        /// <summary>
        /// Step mode on or off; switching it on turns the party to the nearest quarter (<see cref="Facing.SnapToQuarter"/>),
        /// centres it on its cell and the hostile figures on theirs (<see cref="Monsters.SnapToGrid"/>). Posts the message
        /// of the new mode.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/world/interact.c", "interact_toggle_step_mode")]
        public static void ToggleStepMode(GameState g)
        {
            g.StepMovement = !g.StepMovement;
            if (g.StepMovement)
            {
                g.Facing = Facing.SnapToQuarter(g.Facing);
                g.PartyX = (g.PartyX & ~0xFFFF) | CellCentre;
                g.PartyY = (g.PartyY & ~0xFFFF) | CellCentre;
                Monsters.SnapToGrid(g);
            }
            var t = g.Clicks;
            g.PostMessage(g.Phrase(g.StepMovement ? t?.SteppingOn ?? "" : t?.SteppingOff ?? ""));
        }

        /// <summary>
        /// Door <paramref name="door"/> on cell (<paramref name="x"/>, <paramref name="y"/>) starts to move when nothing
        /// stands in its doorway (<see cref="LevelDoors.TryToggle"/>) and sounds (<see cref="DoorSound"/>). True when it moves.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/world/interact.c", "door_try_toggle")]
        public static bool ToggleDoor(GameState g, int x, int y, CellRecord door)
        {
            g.Clicks?.DoorTouched?.Invoke(g, door);
            if (!g.Here.Doors.TryToggle(door, PartyMotion.DoorwayClear(g, x, y))) return false;
            DoorSound(g, door);
            return true;
        }

        /// <summary>
        /// The sound of door <paramref name="door"/> starting to move: by the wall type of its cell
        /// (<see cref="ClickTables.DoorSound"/>), its volume falling by 8 of 64 per cell of distance to the party (the larger
        /// of rows and columns), none from 8 cells on; queued in slot 0 with the distance as its priority, so a nearer door
        /// wins. A door that is not at an end phase with a step pending makes none (the original's pan call there is empty).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/world/interact.c", "door_play_sound")]
        [OriginalBugKept("B087", "the second half of B087: a door between its phases went to the empty snd_sfx_queue_pan_stub and stayed silent; kept as the original (the lead's decision, 20.12.2026: in the listening session the case could not be brought about at an open door, which takes no click, and the owner accepted the doors' sound; his own decision was that a door is quieter with distance)",
                         "src/game/world/interact.c:149")]
        public static void DoorSound(GameState g, CellRecord door)
        {
            int rows = Math.Abs(door.Y - (g.PartyY >> 16)), cols = Math.Abs(door.X - (g.PartyX >> 16));
            int dist = cols > rows ? cols : rows;
            int falloff = 0x40 - dist * 8;
            if (falloff <= 0) return;
            int volume = (falloff * 0xff + 0x20) / 0x40;
            if ((door.Arg6 == DoorLeaves.Open || door.Arg6 == DoorLeaves.Closed) && door.Arg7 != 0)
                SoundQueue.Queue(g, g.WorldSoundBase + (g.Clicks?.DoorSound(WallTypeAt(g, door.X, door.Y)) ?? 0), volume, 0, dist);
        }

        /// <summary>The wall type of cell (<paramref name="x"/>, <paramref name="y"/>): the first texture table's entry for the cell's wall bits (wall_tex0).</summary>
        static int WallTypeAt(GameState g, int x, int y)
        {
            var lv = g.Here.Data;
            var tables = lv.Header.TextureTables;
            int k = lv.WordAt(x + lv.Width * y) & 0x3f;
            if (g.Clicks.ByRecord) return k;       // M's table names wall types, not textures
            return tables.Length > 0 && tables[0] != null && k < tables[0].Length ? tables[0][k] : -1;   // a level without tables: no type
        }
    }
}
