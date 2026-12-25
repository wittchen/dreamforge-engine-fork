// SPDX-License-Identifier: GPL-3.0-only
// The inventory screen (revenloft-re src/game/ui/inventory.c): four member columns with paper doll and pack grid or
// character sheet, drawn into the whole-screen layer, its clicks taken while the world stands. A sequence: it waits
// for clicks in the middle of its functions (docs/architecture.md, "Control flow"). Places come from the game's
// InventoryLayout as the original gives them, a row and a column; the canvas takes them as (column, row).
using System;
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Formats;

namespace DreamForge.Simulation
{
    public static class InventoryScreen
    {
        /// <summary>The click's button bits (CLICK_LEFT, CLICK_RIGHT).</summary>
        public const int ClickLeft = 1, ClickRight = 2;
        /// <summary>Status bits (include/chars.h MEMBER_*) the inventory reads beyond the item rules' ones.</summary>
        public const int StatusState40 = 0x40, StatusPossessed = 0x100, StatusParalysed = 0x1000;

        static InventoryLayout L(GameState g) => g.InventoryLayout;
        static readonly InventoryLayout NoLayout = new InventoryLayout();      // the defaults, for a state without a layout
        static IndexedCanvas Page(GameState g) => g.Screen.Full;
        static ItemType Type(GameState g, int item) => g.ItemTypes?[item];

        // =====================================================================================================
        // The loop and the clicks
        // =====================================================================================================

        /// <summary>The inventory screen's loop: shows it, takes its clicks and keys until the player leaves it.</summary>
        [PortedFrom("revenloft-re", "src/game/ui/inventory.c", "inventory_loop")]
        [PortedFrom("menzo-code2", "0x00025aa8")]
        [NotOriginal(NotOriginalKind.Addition, "the original's loop spins; here each pass that leaves the screen open waits one frame")]
        [OriginalBug("DF-E57", "found by the review of 18.12.2026 (N16), not in revenloft-re's list: after the drop key laid the held item on the floor the description bar kept naming it",
                     "Thomas, 18.12.2026: fixed - the bar describes the cursor again (empty) after the drop", "src/game/ui/inventory.c:1451-1452")]
        public static IEnumerable<Request> Run(GameState g)
        {
            var l = L(g);
            if (l == null) yield break;
            g.DescMessageUntil = 0;
            g.DescMessage = 0;
            Ticks.Push(g, 0);
            int group = g.Music.Group;
            bool quieter = QuieterSong(g, l);
            Enter(g);
            while (g.UiScreen == WorldClicks.ScreenInventory)
            {
                if (Keyboard.NextEvent(g, false) == l.DropKey && g.HeldItem != -1)
                {
                    if (!FloorItems.Refuses(g, g.HeldItem)) yield return Request.Call(FloorItems.DropChecked(g, l.DropColumn, g.HeldItem, g.HeldFlag, g.PartyX, g.PartyY, true, true));
                    Describe(g, g.HeldItem, g.HeldFlag);     // DF-E57
                    g.Screen.Version++;
                }
                if (g.DescMessage != 0 && g.Clock.Ticks > g.DescMessageUntil)
                {
                    g.DescMessageUntil = 0;
                    g.DescMessage = 0;
                    Describe(g, g.HeldItem, g.HeldFlag);
                    g.Screen.Version++;
                }
                yield return Request.Call(WorldClicks.Dispatch(g));
                if (g.UiScreen != WorldClicks.ScreenInventory) break;
                yield return Pass(g);
                if (Keyboard.Back(g)) yield return Request.Call(Leave(g));
            }
            Ticks.Pop(g);
            if (quieter && g.Music.Group == group && g.Music.Song == l.SongOver) MusicPlayer.SendVolume(g);     // left before the fade was over: at its volume again
        }

        // One frame of the screen or of a view in it that waits: the screen's own song starts once the one it takes the place of is silent.
        static Request Pass(GameState g)
        {
            var l = L(g);
            if (l.Song != -1 && g.Music.Song == l.SongOver && !MusicPlayer.FadingOut(g)) MusicPlayer.Start(g, l.Song);
            return Request.Frame(1);
        }

        // The song the screen takes the place of fades out, if it plays; the screen's own starts when it is silent (Pass). The
        // play screen drawn again as the screen closes chooses the song that follows.
        [PortedFrom("menzo-code2", "0x00025aa8")]
        [OriginalBug("DF-E582", "the game stood until the song had faded out, up to 2.5 s as the inventory opened in a fight and again as it closed, where the fight's song started, faded out and started again",
                     "the game goes on while the song fades, and as the inventory closes the fight's song plays at once (Thomas, 23 December 2026)", "0x00025aa8")]
        static bool QuieterSong(GameState g, InventoryLayout l)
        {
            if (l.Song == -1 || g.Music.Song != l.SongOver) return false;
            MusicPlayer.FadeOut(g, g.Music.FadeTime);
            if (g.Music.Song == MusicState.None) MusicPlayer.Start(g, l.Song);      // it had ended by itself: nothing to fade
            return true;
        }

        /// <summary>Draws the four member columns, keeps the description bar's rows, describes the held item and takes the screen.</summary>
        [PortedFrom("revenloft-re", "src/game/ui/inventory.c", "inventory_enter")]
        [PortedFrom("menzo-code2", "0x0002377c")]
        static void Enter(GameState g)
        {
            var l = L(g);
            g.Screen.OpenFull();
            if (l.BarOverColumn) g.Screen.GetBlock(l.BarRow, l.BarRows);        // not the rows kept the last time
            for (int member = 0; member < GameState.PartySize; member++)
            {
                g.PanelY = member * l.MemberWidth;
                RedrawMember(g, member);
            }
            g.Screen.GetBlock(l.BarRow, l.BarRows);
            Describe(g, g.HeldItem, g.HeldFlag);
            ShowCursor(g, g.HeldItem, g.HeldFlag);
            WorldClicks.Flush(g);
            g.UiScreen = WorldClicks.ScreenInventory;
        }

        /// <summary>
        /// A click with buttons <paramref name="mode"/> at row <paramref name="x"/>, column <paramref name="y"/> on the
        /// inventory screen: the member by the column, then in order the open container window, the name (which another game
        /// lets the player change, <see cref="Rename"/>), the swap strip, the portrait, the sheet / pack button, the pack grid, the doll, the encumbrance, ailments and effects icons. A click
        /// that falls through with the right button (or on an empty column) leaves the screen.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/ui/inventory.c", "inventory_panel_click")]
        [PortedFrom("prophet-code2", "0x00029e34")]
        public static IEnumerable<Request> Click(GameState g, int x, int y, int mode)
        {
            var l = L(g);
            if (l == null) yield break;
            int member = Math.Max(0, Math.Min(GameState.PartySize - 1, y / l.MemberWidth));
            g.PanelY = member * l.MemberWidth;
            y -= g.PanelY;
            var c = g.Party[member];
            bool done = c == null || (c.Status & ItemRules.StatusGone) != 0;
            if (!done)
            {
                if (g.OpenContainers[member].Kind != -1 && l.WindowBox.Contains(x, y))
                    if (ClickContainer(g, member, x, y, mode)) yield break;
                if (l.RenameBox.Contains(x, y) && (mode & ClickLeft) != 0)
                {
                    if ((c.Status & Companions.Guest) == 0) yield return Request.Call(Rename(g, member));
                }
                else if (x < l.SwapCol || l.SwapBox.Contains(x, y) && (mode & ClickLeft) != 0)
                {
                    yield return Request.Call(SwapMembers(g, member));
                    mode = 0;
                    g.PanelY = member * l.MemberWidth;
                }
                if (l.PortraitBox.Contains(x, y) && (mode & ClickLeft) != 0)
                {
                    if ((mode & ClickRight) == 0) yield break;
                }
                else if (l.ButtonBox.Contains(x, y))
                {
                    ToggleSheet(g, member, mode);
                    yield break;
                }
                else if (l.PackBox.Contains(x, y) && (mode & ClickLeft) != 0)
                {
                    if (ClickPackGrid(g, member, x, y, mode)) yield break;
                }
                else if (l.DollBox.Contains(x, y) && (mode & ClickLeft) != 0)
                {
                    bool taken = false;
                    yield return Request.Call(ClickDoll(g, member, x, y, mode, r => taken = r));
                    if (taken) yield break;
                }
                else if (l.LoadBox.Contains(x, y) && (mode & ClickLeft) != 0) yield return Request.Call(ShowLoad(g, member));
                else if (l.AilmentsBox.Contains(x, y) && (mode & ClickLeft) != 0) yield return Request.Call(ShowAilments(g, member));
                else if (l.EffectsBox.Contains(x, y) && (mode & ClickLeft) != 0) yield return Request.Call(ShowEffects(g, member));
            }
            if ((mode & ClickRight) != 0) yield return Request.Call(Leave(g));
        }

        /// <summary>
        /// Leaves the inventory: the play screen drawn again with a world step (<see cref="ViewRedraw.Redraw"/>, whose
        /// <see cref="IStoryHooks.WorldStepAndRender"/> also picks the colours that depend on what the members carry), the
        /// move panel reads the pointer.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/ui/inventory.c", "inventory_panel_click")]
        [NotOriginal(NotOriginalKind.Addition, "the simulation closes the whole-screen layer before the redraw, so its frame shows the play screen")]
        [OriginalBug("DF-E723", "Strahd's Possession did not build an open spell panel again: a mage who had put armour on still cast from the old list, one who had taken it off found it empty (the fork's find)",
                     "Thomas, 23.12.2026: fixed - the open panels get their lists anew, as in Menzoberranzan", "src/game/ui/spellpanel.c:184, :225, :237, :245, :247")]
        static IEnumerable<Request> Leave(GameState g)
        {
            g.Screen.CloseFull();
            for (int member = 0; member < GameState.PartySize; member++) SpellPanels.Changed(g, member);     // M: 0x000257d8, armour or a ring may have changed what stands in them; DF-E723
            yield return Request.Call(ViewRedraw.Redraw(g));
            MovePanel.PollMoveInput(g);
        }

        /// <summary>A click in the open container window: exchanges the held item with the slot under it. True when the click belonged to the window.</summary>
        [PortedFrom("revenloft-re", "src/game/ui/inventory.c", "inventory_click_container")]
        [PortedFrom("menzo-code2", "0x000242b0")]
        [OriginalBug("DF-E4", "the window's weight check got the container item as a signed byte", "the open container's full item number (OpenContainer.StoredItem)",
                     "src/game/ui/inventory.c:1050")]
        [OriginalBug("DF-E58", "found by the review of 18.12.2026 (N17), not in revenloft-re's list: an exchange in the container window changed the member's load, but its load badge kept the old band",
                     "Thomas, 18.12.2026: fixed - the badge is drawn again after the doll", "src/game/ui/inventory.c:1050-1057")]
        [PortedFrom("prophet-code2", "0x000285cc")]
        static bool ClickContainer(GameState g, int member, int x, int y, int mode)
        {
            var l = L(g);
            if ((mode & ClickRight) != 0 || g.SheetMode[member] != 0) return false;
            var open = g.OpenContainers[member];
            int type = open.Type;
            var ct = g.Items.Containers[type];
            if (y >= ct.SlotY0 && y <= ct.SlotY0 + ct.SlotsPerColumn * l.WindowSlotColStep)
            {
                int held = g.HeldItem, heldId = g.HeldFlag, heldBonus = g.HeldBonus;
                if (Containers.WindowAccepts(g, ct.Kind, held))
                {
                    int row = (y - ct.SlotY0) / l.WindowSlotColStep;
                    if (row < ct.SlotsPerColumn)
                    {
                        int slot = (x - l.WindowSlotRow) / l.WindowSlotRowStep * ct.SlotsPerColumn + row;
                        if (slot < ct.Capacity)
                        {
                            int old = g.Containers[type].Slots[slot], oldId = Containers.SlotIdentified(g, type, slot), oldBonus = Containers.SlotBonus(g, type, slot);
                            int joined = l.WindowJoins && held != -1 && old != -1 && g.Story != null ? g.Story.JoinItems(old, held) : -1;
                            if (joined != -1)
                            {
                                held = joined;          // the new item goes in as if the slot had been empty, and is weighed so
                                old = -1;
                                oldId = oldBonus = 0;
                            }
                            if (held == -1 && old == -1 || l.ContainerOpens != null && !l.ContainerOpens(g, open.Item)) return true;
                            Sound(g, l.SwapSound);
                            if (Containers.ExchangeFits(g, type, open.Item, old, held))
                            {
                                Containers.StoreSlot(g, type, slot, held, heldId, heldBonus);
                                DollChanged(g, member);
                                DrawBadge(g, member);       // DF-E58
                                Describe(g, old, oldId);
                                ShowCursor(g, old, old != -1 ? oldId : 0);
                                g.HeldBonus = oldBonus;
                            }
                        }
                    }
                }
            }
            return true;
        }

        /// <summary>A click on the pack grid: exchanges the slot under it with the hand. False with the right button or the sheet shown, or on a slot the member's pack does not have.</summary>
        [PortedFrom("revenloft-re", "src/game/ui/inventory.c", "inventory_click_pack_grid")]
        [PortedFrom("menzo-code2", "0x00024624")]
        static bool ClickPackGrid(GameState g, int member, int x, int y, int mode)
        {
            var l = L(g);
            if ((mode & ClickRight) != 0 || g.SheetMode[member] != 0) return false;
            int slot = (x - l.SlotRow) / l.SlotRowStep % 0x20 * l.SlotsPerColumn;
            slot += (y - l.SlotCol) / l.SlotColStep % 0x10;
            if (!PartyItems.HasPackSlot(g, member, slot)) return false;
            SwapHandSlot(g, member, slot, 1);
            return true;
        }

        /// <summary>
        /// A click on the paper doll: the slot the held item goes to, or with an empty hand the slot under the click; the
        /// off hand opens or closes its container window. A drink on the head is drunk at once
        /// (<see cref="ItemTables.DrunkAtHead"/>). <paramref name="taken"/> hears whether the click belonged to the doll.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/ui/inventory.c", "inventory_click_doll")]
        [PortedFrom("menzo-code2", "0x00024ac0, 0x00024918")]
        [PortedFrom("prophet-code2", "0x00028c28")]
        [OriginalBug("B061", "with an empty hand the container test after a swap read the item table at -1, and so did the test of an empty off hand before it",
                     "-1 is no item: no container (PartyInventory.IsContainer)", "src/game/ui/inventory.c:1172-1175")]
        [OriginalBug("DF-E4", "the open container kept the container item as a signed byte", "the full item number (OpenContainer.StoredItem)", "src/game/ui/inventory.c:1175")]
        static IEnumerable<Request> ClickDoll(GameState g, int member, int x, int y, int click, Action<bool> taken)
        {
            taken(false);
            if ((click & ClickRight) != 0 || g.SheetMode[member] != 0) yield break;
            var c = g.Party[member];
            int held = g.HeldItem, slot = -1;
            var spots = PartyInventory.RaceIsMedium(g, member) ? g.Items.DollMedium : g.Items.DollSmall;
            if (held != -1)
            {
                if (Array.IndexOf(g.Items.DrunkAtHead, held) >= 0 && Array.IndexOf(g.Items.NotDrunkBy, (held, c.Race)) < 0 && (c.Status & (CombatRules.StatusCannotAct | g.Items.StatusUsesNothing)) == 0
                    && Array.Exists(spots, s => s.Slot == PartyInventory.SlotHead && Under(s, x, y)))
                {
                    yield return Request.Call(g.Story.UseItem(member, -1, -1, new Out<int>()));
                    if (L(g).DrinkRedrawsAll) RedrawAll(g);
                    else RedrawMember(g, member);
                    Describe(g, g.HeldItem, g.HeldFlag);        // a drink that would have done nothing is still there
                    ShowCursor(g, g.HeldItem, g.HeldFlag);
                    yield break;
                }
                slot = ItemRules.DollSlotForItem(g, member, held, y);
                if (slot == PartyInventory.SlotKey && y < L(g).KeySlotFirstCol) slot = PartyInventory.SlotHand0;
            }
            else
            {
                for (int k = 0; k < spots.Length; k++)
                {
                    var s = spots[k];
                    if (Under(s, x, y) && (click & s.Mask) != 0 && c.Items[s.Slot] != -1)
                    {
                        slot = s.Slot;
                        break;
                    }
                }
            }
            if (slot == -1) yield break;
            int slotItem = c.Items[slot];
            if (HandUse.StaysInHand(g, slotItem)) yield break;
            if (slot == PartyInventory.SlotHand1 || slot == PartyInventory.SlotHand0)
            {
                if (c.Race == L(g).NoHandsRace) yield break;
                if (slot == PartyInventory.SlotHand1 && PartyInventory.IsContainer(g, slotItem)) yield return Request.Call(CloseWindow(g, member));
                SwapHandSlot(g, member, slot, 0);
                if (slot == PartyInventory.SlotHand1 && PartyInventory.IsContainer(g, held))
                {
                    int type = Type(g, held).Sub;
                    yield return Request.Call(OpenWindow(g, member, g.Items.Containers[type].Kind, type, Simulation.OpenContainer.StoredItem(held)));
                }
            }
            else
            {
                if (slot == PartyInventory.SlotGloves) PartyInventory.GloveItemEffects(g, member, slotItem, held);
                SwapHandSlot(g, member, slot, 1);
            }
            taken(true);
        }

        static bool Under(DollHotspot s, int x, int y) => x >= s.X0 && x <= s.X1 && y >= s.Y0 && y <= s.Y1;

        /// <summary>
        /// Exchanges the held item with slot <paramref name="slot"/> of member <paramref name="member"/>, or with
        /// <paramref name="mode"/> puts it into the container in that slot. The items that stay in a hand never leave their slot;
        /// two that go together become one in the slot (<see cref="IStoryHooks.JoinItems"/>); the
        /// spell book takes a mage scroll (<see cref="ScribeScroll"/>: a scribed scroll leaves the cursor) and never leaves its
        /// slot; a quest item takes its pieces. The game hears of the change (<see cref="IStoryHooks.SlotChanged"/>) before the
        /// slot or the doll, the badge and the bar are drawn again.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/ui/inventory.c", "inventory_swap_hand_slot")]
        [PortedFrom("menzo-code2", "0x00023d30")]
        [PortedFrom("prophet-code2", "0x00027ebc")]
        static void SwapHandSlot(GameState g, int member, int slot, int mode)
        {
            var l = L(g);
            var c = g.Party[member];
            int slotItem = c.Items[slot], slotId = PartyInventory.SlotIdentified(g, member, slot), slotBonus = c.SlotBonus[slot];
            int held = g.HeldItem, heldId = g.HeldFlag, heldBonus = g.HeldBonus;
            if (HandUse.StaysInHand(g, slotItem)) return;
            int hadRing = WearsRing(g, member, g.Items.SpellSlotRing) ? 1 : 0;
            int before = slotItem, joined = slotItem != -1 && held != -1 && g.Story != null ? g.Story.JoinItems(slotItem, held) : -1;
            if (joined != -1)
            {
                held = joined;          // the new item goes into the slot as if it had been empty
                slotItem = -1;
            }
            if (slotItem != -1 && slotItem == l.SpellBookItem)
            {
                if (held != -1 && Array.IndexOf(g.Items.UnscribableScrolls, held) >= 0) BarMessage(g, g.Phrase(g.Items.Texts.NotScribable));
                else if (held >= g.Spells.MageScrollFirst && held <= g.Spells.MageScrollLast && held != -1 && ScribeScroll(g, member, held))
                {
                    g.SetHeldItem(-1, 0);
                    Describe(g, -1, 0);
                }
                g.Screen.Version++;
                return;
            }
            if (ItemRules.InsertQuestPiece(g, slotItem, held))
            {
                g.SetHeldItem(-1, 0);
                Describe(g, -1, 0);
                g.Screen.Version++;
                return;
            }
            if (held != -1 || slotItem != -1)
            {
                Sound(g, l.SwapSound);
                if (held != -1 && slotItem != -1 && PartyInventory.IsContainer(g, slotItem) && mode != 0
                    && (l.ContainerOpens == null || l.ContainerOpens(g, slotItem)) && Containers.PutItem(g, member, slot, held, heldId, heldBonus))
                {
                    DrawBadge(g, member);
                    Describe(g, -1, 0);
                    ShowCursor(g, -1, 0);
                    return;
                }
                PartyInventory.SlotStore(g, member, slot, held, heldId, heldBonus);
                g.Story?.SlotChanged(member, slot, before, held);
                if (slot < PartyInventory.PackSlots)
                {
                    int row = slot / l.SlotsPerColumn * l.SlotRowStep + l.SlotRow;
                    int col = g.PanelY + l.SlotCol + slot % l.SlotsPerColumn * l.SlotColStep;
                    Page(g).Rect(col, row, l.SlotCols, l.SlotRows, l.SlotColour);
                    if (held != -1) DrawItemIcon(g, row, col, Type(g, held).Icon, c.Items[slot]);
                }
                else DollChanged(g, member);
                DrawBadge(g, member);
                Describe(g, slotItem, slotId);
                if (slotItem != -1) ShowCursor(g, slotItem, slotId);
                else ShowCursor(g, -1, 0);
                g.HeldBonus = slotItem != -1 ? slotBonus : 0;
            }
            PartyInventory.EquipmentChanged(g, member, hadRing);
            if (l.NoIconEntry != -1) DrawIcons(g, member);
        }

        // A sound of the screen (InventoryLayout.SwapSound), at once: the world, whose frame plays the queued ones, stands.
        static void Sound(GameState g, int sound)
        {
            if (sound == -1) return;
            SoundQueue.Queue(g, g.WorldSoundBase + sound, SoundQueue.FullVolume, 0, 1);
            SoundQueue.Flush(g);
        }

        // party_wears_ring: whether either ring slot holds item.
        [PortedFrom("revenloft-re", "src/game/ui/inventory.c", "party_wears_ring")]
        [PortedFrom("menzo-code2", "0x00038ed8")]
        static bool WearsRing(GameState g, int member, int item)
        {
            var c = g.Party[member];
            return c.Items[PartyInventory.SlotRing0] == item || c.Items[PartyInventory.SlotRing1] == item;
        }

        /// <summary>Switches a column between the pack grid and the character sheet; with the right button all four to the other of this column's.</summary>
        [PortedFrom("revenloft-re", "src/game/ui/inventory.c", "inventory_toggle_sheet")]
        [PortedFrom("menzo-code2", "0x00024164")]
        static void ToggleSheet(GameState g, int member, int mode)
        {
            var l = L(g);
            if ((mode & ClickRight) != 0)
            {
                int newMode = g.SheetMode[member] ^ 1;
                for (int k = 0; k < GameState.PartySize; k++)
                {
                    g.PanelY = k * l.MemberWidth;
                    g.SheetMode[k] = newMode;
                    RedrawMember(g, k);
                }
            }
            else
            {
                g.SheetMode[member] ^= 1;
                RedrawMember(g, member);
            }
            Describe(g, g.HeldItem, g.HeldFlag);
            ShowCursor(g, g.HeldItem, g.HeldFlag);
        }

        /// <summary>
        /// Member <paramref name="member"/> reads mage scroll <paramref name="scroll"/> on the spell book: the scribe quest
        /// flag, if the game has one, is set; when the spell can be learned (<see cref="SpellBooks.ScribeCheck"/>) its name and " SPELL SCRIBED."
        /// stay in the description bar for the scribe message's ticks and the spell is learned (true); otherwise the bar says
        /// that the spell is not understood or already in the book (false). Only a mage scribes (DF-E26).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/ui/inventory.c", "member_scribe_scroll")]
        [PortedFrom("menzo-code2", "0x00023b34")]
        [OriginalBug("DF-E26", "found in the fork's port, not in revenloft-re's list: every member carrying the spell book could scribe a mage scroll; the scroll was used up, " +
                               "and a member without a mage class can never cast the spell",
                     "Thomas, 18.12.2026: only a mage scribes; any other member gets the not-understood message and keeps the scroll (the quest flag is set as in the original)",
                     "src/game/ui/inventory.c:953-958, src/game/spells/scribe.c:18-35")]
        static bool ScribeScroll(GameState g, int member, int scroll)
        {
            var t = g.Spells;
            g.SetQuestFlag(t.ScribeQuestFlag);
            int level = 0, index = 0;
            int outcome = SpellBooks.IsMage(g, member) ? SpellBooks.ScribeCheck(g, member, scroll, out level, out index) : SpellBooks.ScribeNotUnderstood;
            if (outcome == SpellBooks.ScribeNew)
            {
                BarMessage(g, SpellBooks.Name(g, level * g.Party[member].SpellsPerLevel + index) + g.Phrase(t.Scribed));
                SpellBooks.LearnSpell(g, member, level, index);
                return true;
            }
            BarMessage(g, g.Phrase(outcome == SpellBooks.ScribeNotUnderstood ? t.NotUnderstood : t.AlreadyKnown));
            return false;
        }

        // A message in the description bar for the scribe message's ticks.
        static void BarMessage(GameState g, string text)
        {
            g.DescMessageText = text;
            g.DescMessage = 1;
            g.DescMessageUntil = g.Clock.Ticks + (uint)g.Spells.ScribeMessageTicks;
            Describe(g, g.HeldItem, g.HeldFlag);
        }

        /// <summary>
        /// Picks member <paramref name="member"/> for a swap: its column is framed until the next click, whose column is
        /// the other member; both spell panels close and the two change places with their column modes and container
        /// windows. The same column cancels.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/ui/inventory.c", "party_swap_members")]
        [PortedFrom("menzo-code2", "0x00024f00")]
        static IEnumerable<Request> SwapMembers(GameState g, int member)
        {
            var l = L(g);
            g.PanelSelected = member;
            RedrawMember(g, member);
            if (l.BarOverColumn) Describe(g, g.HeldItem, g.HeldFlag);
            g.Screen.Version++;
            while (Mouse.PollButtons(g) != 0) yield return Pass(g);
            bool back = false;
            while (Mouse.PollButtons(g) == 0 && !(back = Keyboard.Back(g))) yield return Pass(g);
            int other = back ? member : Math.Max(0, Math.Min(GameState.PartySize - 1, g.Input.PointerCol / l.MemberWidth));
            g.PanelSelected = -1;
            if (other == member) RedrawMember(g, member);
            else
            {
                Array.Clear(g.SpellPanelOpen, 0, g.SpellPanelOpen.Length);
                PartyInventory.SwapMembers(g, member, other);
                (g.SheetMode[member], g.SheetMode[other]) = (g.SheetMode[other], g.SheetMode[member]);
                (g.OpenContainers[member], g.OpenContainers[other]) = (g.OpenContainers[other], g.OpenContainers[member]);
                g.PanelY = member * l.MemberWidth;
                RedrawMember(g, member);
                g.PanelY = other * l.MemberWidth;
                RedrawMember(g, other);
            }
            if (l.BarOverColumn) Describe(g, g.HeldItem, g.HeldFlag);
            g.Screen.Version++;
            WorldClicks.Flush(g);
        }

        /// <summary>
        /// The player gives member <paramref name="member"/> another name: letters and spaces, Backspace takes the last one off,
        /// Enter after at least one or the last letter that fits ends it with a beep, Escape brings the old name back.
        /// </summary>
        [PortedFrom("prophet-code2", "0x00029c64")]
        [NotOriginal(NotOriginalKind.Addition, "a letter taken off is gone from the screen at once; in the original it stands until the next one is typed over it")]
        [OriginalBug("DF-E351", "the name was cleared one byte too far, into the member's status: whoever was renamed was cured of a slow poison, a weakness and the like, even with Escape",
                     "Thomas, 22.12.2026: fixed - only the name changes", "0x00029c64")]
        [OriginalBug("DF-E362", "of a key only the lower byte was looked at, so the arrow and function keys wrote letters",
                     "session, 22 December 2026: only letters and the space write", "0x00029c64")]
        static IEnumerable<Request> Rename(GameState g, int member)
        {
            var c = g.Party[member];
            string old = c.Name;
            var line = new TextLine();
            var key = new Out<int>();
            void Show()
            {
                c.Name = line.Text;
                RedrawMember(g, member);
                Describe(g, g.HeldItem, g.HeldFlag);
                g.Screen.Version++;
            }
            Show();
            TextEntry.Begin(g);
            while (line.Length < L(g).NameLength)
            {
                yield return Request.Call(TextEntry.WaitKey(key));
                var result = TextEntry.Step(line, key.Value, IsNameLetter, L(g).NameLength);
                if (result == TextEntryResult.Escape) break;
                if (result == TextEntryResult.Enter && line.Length > 0) break;
                if (result == TextEntryResult.Changed) Show();
            }
            TextEntry.End(g);
            if (key.Value == TextEntry.Escape) line = new TextLine(old);
            else g.Events.Post(GameEventKind.Beep);
            Show();
            WorldClicks.Flush(g);
        }

        static bool IsNameLetter(int code) => code == ' ' || code >= 'A' && code <= 'Z' || code >= 'a' && code <= 'z' || TextEntry.IsUmlaut(code);

        // =====================================================================================================
        // The overlays: effects, load, ailments
        // =====================================================================================================

        /// <summary>The spell effects on a member: an icon and a name per effect, until a click.</summary>
        [PortedFrom("revenloft-re", "src/game/ui/inventory.c", "inventory_show_effects")]
        [PortedFrom("menzo-code2", "0x0002510c")]
        static IEnumerable<Request> ShowEffects(GameState g, int member)
        {
            var l = L(g);
            g.DescMessage = 0;
            var c = g.Party[member];
            if (c.Effects == 0 && c.Effects2 == 0) yield break;
            OverlayBase(g, member);
            int x = l.LineRow, shown = 0;
            for (int k = 0; k < l.EffectBits && shown < l.LinesShown; k++)
            {
                if (!c.HasEffect(k)) continue;
                OverlayLine(g, x, l.EffectFrame + k, g.Art.Text(l.EffectNames + k));
                shown++;
                x += l.LineStep;
            }
            yield return Request.Call(OverlayWait(g, member));
        }

        /// <summary>The load of a member: the heaviest load, the weight carried and the encumbrance band, each under its label, until a click.</summary>
        [PortedFrom("revenloft-re", "src/game/ui/inventory.c", "inventory_show_load")]
        [PortedFrom("menzo-code2", "0x00025310")]
        [OriginalBug("B064", "the heaviest load showed the limit of the rolled strength while the band reads the current one", "it shows the current limit (PartyInventory.CurrentMaxCarry)",
                     "src/game/ui/inventory.c:1294")]
        [OriginalBug("DF-E264", "for the race whose band counts half the weight the line showed the whole one, so the numbers and the band did not go together",
                     "the line shows the weight the band counts (owner, 22 December 2026: fix)", "0x00025310")]
        static IEnumerable<Request> ShowLoad(GameState g, int member)
        {
            var l = L(g);
            g.DescMessage = 0;
            OverlayBase(g, member);
            int carried = PartyInventory.CountedWeight(g, member), band = PartyInventory.EncumbranceLevel(g, member);
            int maxCarry = PartyInventory.CurrentMaxCarry(g, member);
            var font = g.Art.Font(l.SheetFont);
            TextAt(g, font, l.MaxRow, g.PanelY + l.LineIconCol, g.Art.Text(l.MaxString));
            TextRight(g, font, l.MaxRow, g.PanelY + l.LoadValueCol, maxCarry.ToString());
            TextAt(g, font, l.CurrentRow, g.PanelY + l.LineIconCol, g.Art.Text(l.CurrentString));
            TextRight(g, font, l.CurrentRow, g.PanelY + l.LoadValueCol, carried.ToString());
            TextCentred(g, font, l.BandRow, g.PanelY + l.BandCol, l.BandSpan, g.Art.Text(l.BandNames + band));
            yield return Request.Call(OverlayWait(g, member));
        }

        /// <summary>The ailments of a member: an icon and a name per ailment bit, until a click.</summary>
        [PortedFrom("revenloft-re", "src/game/ui/inventory.c", "inventory_show_ailments")]
        [PortedFrom("menzo-code2", "0x00025550")]
        static IEnumerable<Request> ShowAilments(GameState g, int member)
        {
            var l = L(g);
            g.DescMessage = 0;
            var c = g.Party[member];
            if (!HasAilment(l, c)) yield break;
            OverlayBase(g, member);
            int x = l.LineRow;
            for (int k = 0; k < l.AilmentBits.Length; k++)
            {
                if ((c.Status & l.AilmentBits[k]) == 0) continue;
                OverlayLine(g, x, l.AilmentFrame + k, g.Art.Text(l.AilmentNames + k));
                x += l.LineStep;
            }
            yield return Request.Call(OverlayWait(g, member));
        }

        static bool HasAilment(InventoryLayout l, Character c)
        {
            foreach (int bit in l.AilmentBits) if ((c.Status & bit) != 0) return true;
            return false;
        }

        // The overlays' common start: the portrait box, the overlay picture, the pack button on the side the layout says.
        static void OverlayBase(GameState g, int member)
        {
            var l = L(g);
            if (l.BarOverColumn) g.Screen.PutBlock();
            DrawPortraitBox(g, member);
            DrawWhole(g, l.Group, l.OverlayEntry, l.OverlayRow, g.PanelY);
            if (l.BarOverColumn) g.Screen.GetBlock(l.BarRow, l.BarRows);
            if (g.SheetMode[member] != 0 == l.OverlayButtonOnSheet) DrawFrame(g, l.Group, l.PackButtonEntry, 0, l.ButtonRow, g.PanelY + l.ButtonCol);
        }

        // One overlay line: the icon and the text beside it.
        static void OverlayLine(GameState g, int row, int frame, string text)
        {
            var l = L(g);
            int group = l.LineIconGroup, entry = l.LineIconEntry;
            if (group == -1) { group = ViewPicture.HudGroup; entry += g.Art.HudBase; }
            DrawFrame(g, group, entry, frame, row, g.PanelY + l.LineIconCol);
            TextAt(g, g.Art.Font(l.SheetFont), row + l.LineTextRow, g.PanelY + l.LineTextCol, text);
        }

        // The overlays' common end: the bar, then until a click; the column again.
        static IEnumerable<Request> OverlayWait(GameState g, int member)
        {
            Describe(g, g.HeldItem, g.HeldFlag);
            ShowCursor(g, g.HeldItem, g.HeldFlag);
            while (Mouse.PollButtons(g) != 0) yield return Pass(g);
            while (Mouse.PollButtons(g) == 0 && !Keyboard.Back(g)) yield return Pass(g);
            RedrawMember(g, member);
            Describe(g, g.HeldItem, g.HeldFlag);
            ShowCursor(g, g.HeldItem, g.HeldFlag);
            while (Mouse.PollButtons(g) != 0) yield return Pass(g);
            WorldClicks.Flush(g);
        }

        // =====================================================================================================
        // The container window
        // =====================================================================================================

        /// <summary>Opens the container window of the member's off hand: the lid's four states, the window shown after each.</summary>
        [PortedFrom("revenloft-re", "src/game/ui/inventory.c", "inventory_open_container_anim")]
        [PortedFrom("menzo-code2", "0x000234d8")]
        [PortedFrom("prophet-code2", "0x00027374")]
        [NotOriginal(NotOriginalKind.Addition, "one frame per lid state, so that each is shown")]
        static IEnumerable<Request> OpenWindow(GameState g, int member, int kind, int type, int item)
        {
            var open = g.OpenContainers[member];
            open.Kind = kind;
            open.Type = type;
            open.Item = item;
            if (Array.IndexOf(L(g).WindowSoundItems, item) >= 0) SoundQueue.Play(g, g.WorldSoundBase + L(g).WindowSound);
            for (int state = 0; state <= 3; state++)
            {
                open.State = state;
                g.OpenContainers[member] = open;
                WindowChanged(g, member);
                ShowCursor(g, g.HeldItem, g.HeldFlag);
                yield return Pass(g);
            }
        }

        /// <summary>Closes the container window: the lid's states backwards, then the window is marked closed.</summary>
        [PortedFrom("revenloft-re", "src/game/ui/inventory.c", "inventory_close_container_anim")]
        [PortedFrom("menzo-code2", "0x00023584")]
        [PortedFrom("prophet-code2", "0x00027498")]
        [NotOriginal(NotOriginalKind.Addition, "one frame per lid state, so that each is shown")]
        [OriginalBug("DF-E360", "Stone Prophet asked the item on the cursor, not the container, whether its window sounds as it closes, so it mostly closed without a sound",
                     "session, 22 December 2026: the container's own sound, as when it opens", "0x00027498")]
        static IEnumerable<Request> CloseWindow(GameState g, int member)
        {
            if (Array.IndexOf(L(g).WindowSoundItems, g.OpenContainers[member].Item) >= 0) SoundQueue.Play(g, g.WorldSoundBase + L(g).WindowSound);
            for (int state = 3; state >= 0; state--)
            {
                var open = g.OpenContainers[member];
                open.State = state;
                g.OpenContainers[member] = open;
                WindowChanged(g, member);
                ShowCursor(g, g.HeldItem, g.HeldFlag);
                yield return Pass(g);
            }
            var closed = g.OpenContainers[member];
            closed.Kind = -1;
            closed.Type = -1;
            closed.Item = -1;
            g.OpenContainers[member] = closed;
        }

        // The column with the window's new state; the bar over it again.
        static void WindowChanged(GameState g, int member)
        {
            DollChanged(g, member);
            if (L(g).BarOverColumn) Describe(g, g.HeldItem, g.HeldFlag);
        }

        /// <summary>Part <paramref name="part"/> of the open container window: 1 and 2 the lid's frames, 3 the open box with its slots.</summary>
        [PortedFrom("revenloft-re", "src/game/ui/inventory.c", "inventory_draw_open_container")]
        [PortedFrom("menzo-code2", "0x00022d38")]
        [PortedFrom("prophet-code2", "0x00026b24")]
        static void DrawOpenContainer(GameState g, int member, int part)
        {
            var l = L(g);
            var open = g.OpenContainers[member];
            int kind = open.Kind;
            switch (part)
            {
                case 1:
                case 2:
                    DrawWhole(g, l.Group, kind * l.LidStep + l.LidEntry + part - 1, l.LidRow, g.PanelY);
                    break;
                case 3:
                    DrawWhole(g, l.Group, kind * l.BoxStep + l.BoxEntry, l.BoxRow, g.PanelY);
                    var ct = g.Items.Containers[open.Type];
                    var slots = g.Containers[open.Type].Slots;
                    for (int k = 0; k < ct.Capacity; k++)
                    {
                        int x = k / ct.SlotsPerColumn * l.WindowSlotRowStep + l.WindowSlotRow;
                        int y = member * l.MemberWidth + ct.SlotY0 + k % ct.SlotsPerColumn * l.WindowSlotColStep;
                        Page(g).Rect(y, x, l.SlotCols, l.SlotRows, l.SlotColour);
                        if (slots[k] != -1) DrawItemIcon(g, x, y, Type(g, slots[k]).Icon, slots[k]);
                    }
                    break;
            }
        }

        // =====================================================================================================
        // Drawing a member's column
        // =====================================================================================================

        /// <summary>A member's whole column: the empty column's picture, or the portrait box and the sheet or the pack grid; the frame of a member picked for a swap.</summary>
        [PortedFrom("revenloft-re", "src/game/ui/inventory.c", "inventory_redraw_member")]
        [PortedFrom("menzo-code2", "0x00023700")]
        [PortedFrom("prophet-code2", "0x0002765c")]
        static void RedrawMember(GameState g, int member)
        {
            var l = L(g);
            var c = g.Party[member];
            if (l.BarOverColumn) g.Screen.PutBlock();       // without the bar, so that the rows kept afterwards hold the columns alone
            if (c == null || (c.Status & ItemRules.StatusGone) != 0) DrawWhole(g, l.Group, l.EmptyColumnEntry, 0, g.PanelY);
            else
            {
                DrawPortraitBox(g, member);
                if (g.SheetMode[member] != 0) DrawSheet(g, member);
                else DrawPackGrid(g, member);
            }
            if (member == g.PanelSelected) DrawFrameBox(g, 0, member * l.MemberWidth, l.ScreenRows, l.MemberWidth, l.SelectedColour);
            if (l.BarOverColumn) g.Screen.GetBlock(l.BarRow, l.BarRows);
        }

        static void RedrawAll(GameState g)
        {
            int panel = g.PanelY;
            for (int k = 0; k < GameState.PartySize; k++)
            {
                g.PanelY = k * L(g).MemberWidth;
                RedrawMember(g, k);
            }
            g.PanelY = panel;
        }

        /// <summary>The four members' columns, each as <see cref="GameState.SheetMode"/> says, with <paramref name="text"/> in the bar: for a party looked at outside the game.</summary>
        [PortedFrom("prophet-code2", "0x000304d4, 0x00027718")]
        public static void DrawSheets(GameState g, string text)
        {
            int selected = g.PanelSelected;
            g.PanelSelected = -1;
            RedrawAll(g);
            g.PanelSelected = selected;
            DrawTitleBar(g, text);
        }

        // The doll with what has changed on it: the whole column where the bar lies over the doll. The caller describes the cursor's item again.
        static void DollChanged(GameState g, int member)
        {
            if (L(g).BarOverColumn) RedrawMember(g, member);
            else DrawDoll(g, member);
        }

        /// <summary>The status tint of a member's portrait (party_status_icon), by the layout's order (<see cref="InventoryLayout.StatusTints"/>).</summary>
        [PortedFrom("revenloft-re", "src/game/party/party.c", "party_status_icon")]
        [PortedFrom("menzo-code2", "0x0003218c")]
        [PortedFrom("prophet-code2", "0x0003b85c")]
        public static int StatusTint(GameState g, Character c)
        {
            var l = g?.InventoryLayout ?? NoLayout;
            foreach (var (status, tint) in l.StatusTints)
            {
                if (l.BlindTint != -1 && status == l.BlindBefore && c.BlindHours != 0 && (c.Status & l.BlindStatus) != 0) return l.BlindTint;
                if ((c.Status & status) != 0) return tint;
            }
            if (l.TintEffect != -1 && c.HasEffect(l.TintEffect)) return l.EffectTint;
            foreach (int effect in l.MoreTintEffects) if (c.HasEffect(effect)) return l.EffectTint;
            return l.PlainTint;
        }

        /// <summary>The portrait box: frame, name, tinted portrait, the bars of health and water (alive only), badge, effect and ailment icons.</summary>
        [PortedFrom("revenloft-re", "src/game/ui/inventory.c", "inventory_draw_portrait_box")]
        [PortedFrom("menzo-code2", "0x00022134")]
        [PortedFrom("prophet-code2", "0x00025e94")]
        [NotOriginal(NotOriginalKind.Addition, "an empty bar of water is empty, as on the play screen, where Stone Prophet's inventory leaves one dot of it")]
        [NotOriginal(NotOriginalKind.Addition, "a member without maximum hit points gets no health bar, where the original divided by 0")]
        static void DrawPortraitBox(GameState g, int member)
        {
            var l = L(g);
            var c = g.Party[member];
            DrawWhole(g, l.Group, g.SheetMode[member] != 0 && l.SheetPortraitBoxEntry != -1 ? l.SheetPortraitBoxEntry : l.PortraitBoxEntry, 0, g.PanelY);
            TextCentred(g, g.Art.Font(l.NameFont), l.NameRow, g.PanelY, l.MemberWidth, c.Name ?? "");
            int portrait = CharacterText.PortraitResEntry(c, g.Art.Portraits);
            if (portrait >= 0) DrawFrame(g, l.ItemGroup, portrait, 0, l.PortraitRow, g.PanelY + l.PortraitCol, Tint(g, StatusTint(g, c)));
            if ((c.Status & ItemRules.StatusDead) == 0 && c.MaxHitPoints > 0)
            {
                int hp = c.HitPoints + c.AbsorbExtra + c.TempHitPoints;
                int bar = (hp * l.HealthLength + (c.MaxHitPoints >> 1)) / c.MaxHitPoints;
                int col = g.PanelY + l.HealthCol;
                if (bar > l.HealthLength) Page(g).Rect(col, l.HealthTop, l.HealthWidth, l.HealthLength, l.HealthOverColour);
                else if (bar > l.HealthLow) Page(g).Rect(col, l.HealthLength - bar + l.HealthTop, l.HealthWidth, bar, l.HealthColour);
                else Page(g).Rect(col, l.HealthLength - bar + l.HealthTop, l.HealthWidth, bar, l.HealthLowColour);
            }
            if (l.WaterCol != -1 && (c.Status & ItemRules.StatusDead) == 0)
            {
                int bar = Math.Max(0, Math.Min(l.HealthLength, (c.Water * l.HealthLength + l.WaterFull / 2) / l.WaterFull));
                if (bar > 0) Page(g).Rect(g.PanelY + l.WaterCol, l.HealthLength - bar + l.HealthTop, l.WaterWidth, bar, l.WaterColour);
            }
            DrawBadge(g, member);
            DrawIcons(g, member);
        }

        // The icons of the effects and the ailments, or the empty place's picture.
        [PortedFrom("prophet-code2", "0x00025e0c, 0x00025e50")]
        static void DrawIcons(GameState g, int member)
        {
            var l = L(g);
            var c = g.Party[member];
            DrawFrame(g, l.Group, c.Effects != 0 || c.Effects2 != 0 ? l.EffectsIconEntry : l.NoIconEntry, 0, l.IconRow, g.PanelY + l.EffectsIconCol);
            DrawFrame(g, l.Group, HasAilment(l, c) ? l.AilmentsIconEntry : l.NoIconEntry, 0, l.IconRow, g.PanelY + l.AilmentsIconCol);
        }

        /// <summary>The armour class badge: the encumbrance picture (frame = level), the badge, the class.</summary>
        [PortedFrom("revenloft-re", "src/game/ui/inventory.c", "inventory_draw_ac_badge")]
        [PortedFrom("menzo-code2", "0x000220c4")]
        [PortedFrom("prophet-code2", "0x00025d9c")]
        static void DrawBadge(GameState g, int member)
        {
            var l = L(g);
            DrawFrame(g, l.Group, l.LoadEntry, PartyInventory.EncumbranceLevel(g, member), l.BadgeRow, g.PanelY + l.LoadCol);
            DrawFrame(g, l.Group, l.BadgeEntry, 0, l.BadgeRow, g.PanelY + l.BadgeCol);
            TextCentred(g, g.Art.Font(l.BadgeFont), l.BadgeTextRow, g.PanelY + (l.BadgeTextCol != -1 ? l.BadgeTextCol : l.BadgeCol), l.BadgeTextSpan, PartyInventory.ArmourClass(g, member).ToString());
        }

        /// <summary>The pack side: the button, the grid with the first twelve slots (the spell book as its large picture), the doll.</summary>
        [PortedFrom("revenloft-re", "src/game/ui/inventory.c", "inventory_draw_pack_grid")]
        [PortedFrom("menzo-code2", "0x0002361c")]
        [PortedFrom("prophet-code2", "0x00027598")]
        static void DrawPackGrid(GameState g, int member)
        {
            var l = L(g);
            DrawFrame(g, l.Group, l.PackButtonEntry, 0, l.ButtonRow, g.PanelY + l.ButtonCol);
            DrawWhole(g, l.Group, l.PackEntry, l.PackRow, g.PanelY);
            if (!l.DollBeforePack) DrawPackItems(g, member);
            DrawDoll(g, member);
            if (l.DollBeforePack) DrawPackItems(g, member);
        }

        // The pack's items in the grid, the spell book as its large picture.
        static void DrawPackItems(GameState g, int member, int bookRow = -1)
        {
            var l = L(g);
            if (bookRow == -1) bookRow = l.SpellBookRow;
            var items = g.Party[member].Items;
            for (int k = 0; k < PartyInventory.PackSlots; k++)
            {
                int item = items[k];
                if (item == -1) continue;
                if (item == l.SpellBookItem && l.SpellBookEntry != -1) DrawFrame(g, l.Group, l.SpellBookEntry, 0, bookRow, g.PanelY);
                else if (item == l.SpellBookItem) DrawFrame(g, l.ItemGroup, Type(g, item).Icon, 0, bookRow, g.PanelY);
                else DrawItemIcon(g, k / l.SlotsPerColumn * l.SlotRowStep + l.SlotRow, g.PanelY + l.SlotCol + k % l.SlotsPerColumn * l.SlotColStep, Type(g, item).Icon, item);
            }
        }

        /// <summary>
        /// The character sheet: titles, classes, levels, alignment, race and sex, the six scores current and rolled (the
        /// percentile score with its percentile), armour class, hit points coloured like the health bar, the experience per class and
        /// what the next level needs.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/ui/inventory.c", "inventory_draw_character_sheet")]
        [PortedFrom("menzo-code2", "0x00022364")]
        [PortedFrom("prophet-code2", "0x000260ac")]
        [NotOriginal(NotOriginalKind.Addition, "without maximum hit points the hit points take the normal colour, where the original divided by 0")]
        [OriginalBug("B1083", "256 bytes were written into the 177-byte text buffer to build the colour tables", "the colour tables are their own arrays",
                     "src/game/ui/inventory.c:597, 606, 627")]
        [NotOriginal(NotOriginalKind.Inferred, "the original changes font 1 in memory for the current scores and back for the rolled ones; here the colour change goes with each drawing, which is the same while the font's glyphs hold no pixel of the current scores' colour")]
        [OriginalBug("DF-E263", "the current scores' colour was given to font 1 in place of a colour neither font has, but they are written with font 0, so current and rolled scores looked the same",
                     "the current scores have their own colour (owner, 22 December 2026: fix)", "0x00022364")]
        [NotOriginal(NotOriginalKind.Addition, "the second and third level are shown only for a class the member has: older saves can hold levels of classes given up in the creation (DF-E732)")]
        static void DrawSheet(GameState g, int member)
        {
            var l = L(g);
            var c = g.Party[member];
            var font = g.Art.Font(l.SheetFont);
            int panel = g.PanelY, w = l.MemberWidth;
            DrawFrame(g, l.Group, l.SheetButtonEntry, 0, l.ButtonRow, panel + l.ButtonCol);
            g.DescMessage = 0;
            TextCentred(g, font, l.SheetTitle1Row, panel, w, g.Art.Text(l.SheetTitle1));
            TextCentred(g, font, l.SheetTitle2Row, panel, w, g.Art.Text(l.SheetTitle2));
            bool ownSheet = c.Race == l.OwnSheetRace;
            string classes = g.Art.Text(ownSheet ? c.Race + l.RaceNames : c.ClassIds[0] + l.ClassNames);
            if (c.ClassIds[1] >= 0) classes += "/" + g.Art.Text(c.ClassIds[1] + l.ClassNames);
            if (c.ClassIds[2] >= 0)
            {
                string third = g.Art.Text(c.ClassIds[2] + l.ClassNames);
                classes += "/";
                if (l.ThirdClassRow < 0) classes += third;
                else TextCentred(g, font, l.ThirdClassRow, panel, w, third);
            }
            TextCentred(g, font, l.ClassRow, panel, w, classes);
            string levels = g.Art.Text(l.LevelString) + "  " + (ownSheet ? 0 : c.Levels[0]);
            if (c.ClassIds[1] >= 0 && c.Levels[1] > 0) levels += "/" + c.Levels[1];
            if (c.ClassIds[2] >= 0 && c.Levels[2] > 0) levels += "/" + c.Levels[2];
            TextCentred(g, font, l.LevelRow, panel, w, levels);
            TextCentred(g, font, l.AlignmentRow, panel, w, g.Art.Text(c.Alignment + l.AlignmentNames));
            TextCentred(g, font, l.RaceRow, panel, w, g.Art.Text((ownSheet ? l.OwnSheetName : c.Race) + l.RaceNames) + " " + g.Art.Text(c.Sex + l.SexNames));
            for (int k = 0, pos = l.AbilityRow; k < Character.Abilities; k++, pos += l.AbilityRowStep)
                TextAt(g, font, pos, panel + l.AbilityCol, g.Art.Text(l.AbilityLabels + k));
            var current = Identity();
            current[l.ScoreColour] = l.CurrentScoreColour;
            for (int k = 0, pos = l.AbilityRow; k < Character.Abilities; k++, pos += l.AbilityRowStep)
            {
                string s = k == PartyInventory.Strength && c.Ability[k] == l.PercentileScore && c.ExceptionalStrength != 0
                    ? $"{c.Ability[k]:00}/{c.ExceptionalStrength % 100:00}" : $"{c.Ability[k]:00}";
                TextRight(g, font, pos, panel + l.CurrentCol, s, current);
            }
            var rolled = Identity();
            rolled[l.CurrentScoreColour] = l.ScoreColour;
            for (int k = 0, pos = l.AbilityRow; k < Character.Abilities; k++, pos += l.AbilityRowStep)
            {
                string s = k == PartyInventory.Strength && c.BaseExceptionalStrength != 0
                    ? $"{c.BaseAbility[k]:00}/{c.BaseExceptionalStrength % 100:00}" : $"{c.BaseAbility[k]:00}";
                TextRight(g, font, pos, panel + l.RolledCol, s, rolled);
            }
            TextCentred(g, font, l.SheetAcRow, panel, w, g.Art.Text(l.SheetAcString) + " " + PartyInventory.ArmourClass(g, member));
            string hpLabel = g.Art.Text(l.HpString) + " ";
            int hpCol = panel + l.HpCentre - Width(font, hpLabel + c.HitPoints + "/" + c.MaxHitPoints) / 2;
            hpCol = TextAt(g, font, l.HpRow, hpCol, hpLabel);
            var hpColour = Identity();
            int bar = c.MaxHitPoints > 0 ? ((c.HitPoints + c.AbsorbExtra + c.TempHitPoints) * l.HealthLength + (c.MaxHitPoints >> 1)) / c.MaxHitPoints : 0;
            hpColour[l.SheetHpFontColour != -1 ? l.SheetHpFontColour : l.ScoreColour] = bar <= l.HealthLength ? l.SheetHpNormalColour != -1 ? (byte)l.SheetHpNormalColour : l.HealthColour : l.SheetHpOverColour != -1 ? (byte)l.SheetHpOverColour : l.HealthOverColour;
            int hp = l.SheetHpEffective ? PartyInventory.EffectiveHitPoints(g, member) : c.HitPoints;       // the line is centred for the plain ones all the same
            hpCol = TextAt(g, font, l.HpRow, hpCol, hp.ToString(), hpColour);
            hpCol = TextAt(g, font, l.HpRow, hpCol, "/");
            TextAt(g, font, l.HpRow, hpCol, c.MaxHitPoints.ToString());
            int classCount = 0;
            for (int k = 0; k < Character.Classes; k++) if (c.ClassIds[k] >= 0) classCount++;
            int row = l.XpRowMiddle - classCount * l.XpRowStep / 2;
            for (int k = 0; k < classCount; k++, row += l.XpRowStep)
            {
                if (c.Experience[k] == l.XpNone)
                {
                    TextCentred(g, font, row, panel, w, l.XpNoneText);
                    TextCentred(g, font, row + l.XpSecondRow, panel, w, l.XpNoneText);
                    continue;
                }
                string name = g.Art.Text(c.ClassIds[k] + l.ClassNames);
                TextRight(g, font, row, panel + l.XpNameCol, name);
                TextRight(g, font, row + l.XpSecondRow, panel + l.XpNameCol, name);
                TextRight(g, font, row, panel + l.XpValueCol, c.Experience[k].ToString());
                long next = (long)XpNeeded(g, c.ClassIds[k], c.Levels[k]) * 1000 - c.Experience[k];
                TextRight(g, font, row + l.XpSecondRow, panel + l.XpValueCol, c.Race == l.NoNextLevelRace ? l.XpNoneText : next.ToString());
            }
        }

        // g_xp_table[class][level], in thousands; 0 outside the table.
        [NotOriginal(NotOriginalKind.Addition, "a class or level outside the experience table gives 0, where the original read past the table")]
        static int XpNeeded(GameState g, int cls, int level)
        {
            var t = g.Items.XpTable;
            return cls >= 0 && cls < t.GetLength(0) && level >= 0 && level < t.GetLength(1) ? t[cls, level] : 0;
        }

        /// <summary>
        /// The paper doll: the body picture (by sex, small races their own, some races one of <see cref="InventoryLayout.DollByRace"/>), then the large picture of each worn item at its
        /// place: key slot, body, amulet, head, gloves (twice, the second mirrored), the rings in their boxes, the main hand,
        /// and the off hand mirrored, or the container window open there; for some races the pack's items once more over it.
        /// Stone Prophet draws the rings after the hands (<see cref="InventoryLayout.RingsOverHands"/>).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/ui/inventory.c", "inventory_draw_paper_doll")]
        [PortedFrom("menzo-code2", "0x00022eac")]
        [PortedFrom("prophet-code2", "0x00026c9c")]
        [NotOriginal(NotOriginalKind.Addition, "a game without the large item pictures (base -1) gets only the body, the rings and an open container window")]
        static void DrawDoll(GameState g, int member)
        {
            var l = L(g);
            var c = g.Party[member];
            int small = PartyInventory.RaceIsMedium(g, member) ? 0 : 1, panel = g.PanelY, row = l.DollRow;
            int baseEntry = ItemPictureBase(g);
            bool pictures = baseEntry >= 0;
            var items = c.Items;
            int own = Array.FindIndex(l.DollByRace, d => d.Race == c.Race && (d.HandItem == -1 || items[PartyInventory.SlotHand0] == d.HandItem || items[PartyInventory.SlotHand1] == d.HandItem));
            DrawWhole(g, l.Group, own >= 0 ? l.DollByRace[own].Entry : c.Sex * l.DollSexStep + small * l.DollSmallStep + l.DollEntry, row, panel);
            int bodyEntry = own >= 0 ? l.DollByRace[own].BodyEntry : -1, ownKey = own >= 0 ? l.DollByRace[own].KeyItem : -1;
            if (l.WornRow != -1) row = l.WornRow;
            if (own >= 0 && l.DollByRace[own].WornRow != -1) row = l.DollByRace[own].WornRow;
            int keyPicture = Type(g, l.KeyPictureItem)?.Icon + baseEntry ?? -1;
            if (pictures && items[PartyInventory.SlotKey] >= 0)
            {
                if (ownKey != -1) DrawItemIcon(g, l.DollByRace[own].KeyRow, l.DollByRace[own].KeyCol + panel, Type(g, ownKey).Icon + baseEntry, l.KeyPictureItem);
                else DrawItemIcon(g, small * l.SmallKey + row, panel, keyPicture, l.KeyPictureItem);
            }
            int item = items[PartyInventory.SlotBody];
            if (item >= 0 && bodyEntry != -1) DrawWhole(g, l.Group, bodyEntry, l.DollRow, panel);
            else if (pictures && item >= 0)
            {
                if (item == l.UnshiftedBody) DrawItemIcon(g, small * l.SmallKey + row, panel, Type(g, item).Icon + baseEntry, item);
                else DrawItemIcon(g, row, panel, Type(g, item).Icon + baseEntry + small, item);
            }
            item = items[PartyInventory.SlotAmulet];
            if (pictures && item >= 0) DrawItemIcon(g, small * l.SmallAmulet + row, panel, Type(g, item).Icon + baseEntry, item);
            item = items[PartyInventory.SlotHead];
            if (pictures && item >= 0) DrawItemIcon(g, small * l.SmallHead + row, panel, Type(g, item).Icon + baseEntry, item);
            item = items[PartyInventory.SlotGloves];
            if (pictures && item >= 0)
            {
                int sprite = Type(g, item).Icon + baseEntry, x = small * l.SmallHands + row;
                DrawItemIcon(g, x, panel, sprite, item);
                DrawItemIcon(g, x, l.MirrorRight - PictureWidth(g, sprite) + panel, sprite, item, true);
            }
            if (!l.RingsOverHands) DrawRings(g, member);
            int real = items[PartyInventory.SlotHand0];
            item = ShownInHand(l, real);
            if (pictures && item >= 0)
            {
                int x = small * l.SmallHands + row;
                if (ItemRules.IsKeySlotItem(g, item)) DrawItemIcon(g, x, panel, keyPicture + l.KeyHandFrame, l.KeyPictureItem);
                else DrawItemIcon(g, x, panel, Type(g, item).Icon + baseEntry, l.HandTintByItem ? real : item);
            }
            real = items[PartyInventory.SlotHand1];
            bool window = real >= 0 && g.OpenContainers[member].Kind != -1;
            if (real >= 0 && !window && pictures && (item = ShownInHand(l, real)) >= 0)
            {
                int sprite, tinted = l.HandTintByItem ? real : item;
                if (ItemRules.IsKeySlotItem(g, item))
                {
                    tinted = l.KeyPictureItem;
                    sprite = keyPicture + l.KeyHandFrame;
                }
                else sprite = Type(g, item).Icon + baseEntry;
                DrawItemIcon(g, small * l.SmallHands + row, l.OffHandRight - PictureWidth(g, sprite) + panel, sprite, tinted, true);
            }
            if (l.RingsOverHands) DrawRings(g, member);
            if (window) DrawOpenContainer(g, member, g.OpenContainers[member].State);
            if (Array.IndexOf(l.PackOverDollRaces, c.Race) >= 0) DrawPackItems(g, member, l.SpellBookRowOverDoll);
        }

        // The rings in their boxes, for some games on two small hands.
        static void DrawRings(GameState g, int member)
        {
            var l = L(g);
            var items = g.Party[member].Items;
            int panel = g.PanelY;
            if (g.Party[member].Race != l.NoRingHandsRace)
            {
                DrawFrame(g, l.Group, l.RingHandsEntry, 0, l.RingHandsRow, panel + l.RingHand0Col);
                DrawFrame(g, l.Group, l.RingHandsEntry, 0, l.RingHandsRow, panel + l.RingHand1Col, mirror: true);
            }
            int item = items[PartyInventory.SlotRing0];
            if (item >= 0)
            {
                Page(g).Rect(panel + l.Ring0Col, l.RingRow, l.SlotCols, l.SlotRows, l.SlotColour);
                DrawItemIcon(g, l.RingRow, panel + l.Ring0Col, Type(g, item).Icon, item);
            }
            item = items[PartyInventory.SlotRing1];
            if (item >= 0)
            {
                Page(g).Rect(panel + l.Ring1Col, l.RingRow, l.SlotCols, l.SlotRows, l.SlotColour);
                DrawItemIcon(g, l.RingRow, panel + l.Ring1Col, Type(g, item).Icon, item);
            }
        }

        // The item whose picture an item in a hand shows, -1 for none (InventoryLayout.HandPictures).
        static int ShownInHand(InventoryLayout l, int item)
        {
            foreach (var (from, shown) in l.HandPictures) if (from == item) return shown;
            return item;
        }

        /// <summary>The RES1 entry the doll's large item pictures count from (gd->res_base_item_icons); -1: none.</summary>
        static int ItemPictureBase(GameState g) => g.Art?.ItemPictureBase ?? -1;

        // =====================================================================================================
        // The description bar
        // =====================================================================================================

        /// <summary>
        /// Describes item <paramref name="item"/> in the bar: name (" +n" when identified and enchanted), the damage of a
        /// weapon or the class of an armour piece, the weight (a container with its contents), a container's limit or the
        /// charges of an identified charged item. The rows kept on entering come back first; a pending message (the scribe's,
        /// <see cref="GameState.DescMessageText"/>) shows instead; -1 leaves the bar empty.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/ui/inventory.c", "inventory_describe_item")]
        [PortedFrom("menzo-code2", "0x00021904")]
        [NotOriginal(NotOriginalKind.Addition, "the charges are shown only for a charge number inside the charges table, where the original showed a byte beside it")]
        [OriginalBug("B062", "a string was read into a local buffer that was never used", "not read", "src/game/ui/inventory.c:367")]
        static void Describe(GameState g, int item, int identified)
        {
            var l = L(g);
            g.Screen.PutBlock();
            if (g.DescMessage != 0)
            {
                DrawTitleBar(g, g.DescMessageText);
                return;
            }
            if (item == -1) return;
            var it = Type(g, item);
            if (it == null) return;
            var s = new System.Text.StringBuilder(it.Name ?? "");
            if (it.Enchantment != 0 && identified != 0) s.Append(" +").Append(it.Enchantment);
            s.Append("; ");
            switch (it.Kind)
            {
                case ItemClass.Blunt:
                case ItemClass.Edged:
                case ItemClass.Thrown:
                    s.Append(g.Art.Text(l.DamageString)).Append(' ')
                     .Append(it.DamageDice + it.DamageAdd).Append('-').Append(it.DamageAdd + it.DamageDice * it.DamageSides).Append('/')
                     .Append(it.LargeDice + it.LargeAdd).Append('-').Append(it.LargeAdd + it.LargeDice * it.LargeSides).Append("; ");
                    break;
                case ItemClass.Shield:
                case ItemClass.Helm:
                case ItemClass.Armour:
                    s.Append(g.Art.Text(l.AcString)).Append(' ').Append(-it.AcBonus).Append("; ");
                    break;
            }
            s.Append(g.Art.Text(l.WeightString));
            int weight = it.Weight;
            if (it.Kind == ItemClass.Container) weight += Containers.Weight(g, it.Sub);
            weight &= 0xFFFF;
            s.Append(weight / 2);
            if ((weight & 1) != 0) s.Append(".5");
            if (it.Kind == ItemClass.Container)
            {
                int max = g.Items.Containers[it.Sub].MaxWeight;
                if (max != l.NoWeightLimit) s.Append("; ").Append(g.Art.Text(l.MaxWeightString)).Append(' ').Append(max);
            }
            else if ((it.Sub != 0 || item == l.ChargesShownItem) && identified != 0 && it.Sub >= 0 && it.Sub < g.ItemCharges.Length)
                s.Append(g.Phrase(l.ChargesLabel)).Append(g.ItemCharges[it.Sub]);
            g.Random.Seed((uint)item);
            DrawTitleBar(g, s.ToString());
            g.Random.Seed(g.Clock.Ticks);
        }

        /// <summary>The bar under the text: a left end, pieces (the one over a column border plain, the others one of three at random), a right end; the text centred.</summary>
        [PortedFrom("revenloft-re", "src/game/ui/inventory.c", "inventory_draw_title_bar")]
        [PortedFrom("menzo-code2", "0x0002180c")]
        [PortedFrom("prophet-code2", "0x000254d0")]
        public static void DrawTitleBar(GameState g, string text)
        {
            var l = L(g);
            var font = g.Art.Font(l.BarFont);
            int ends = l.BarEndPieces * l.BarStep;
            int start = Width(font, text) + 2 * ends;
            start = start / 2 + 3;
            start &= 0xfffc;
            start = l.BarCentre - start;
            if (start % l.BarStep == 0) start -= l.BarStep / 2;
            if ((start + l.BarStep / 2) % l.MemberWidth == 0) start -= l.BarStep;
            int bodyEnd = l.BarEnd - ends - start, barEnd = l.BarEnd - start;
            for (int y = start; y < barEnd; y += l.BarStep)
            {
                int frame;
                if (y < start + ends) frame = l.BarLeftFrame + (y - start) / l.BarStep;
                else if (y < bodyEnd) frame = l.BarBorderFrame != -1 && (y + l.BarStep / 2) % l.MemberWidth == 0 ? l.BarBorderFrame : (int)((uint)(g.Random.Next() * l.BarPlainCount) >> 15) + l.BarPlainFrame;
                else frame = l.BarRightFrame + (y - bodyEnd) / l.BarStep;
                DrawFrame(g, l.Group, l.BarEntry, frame, l.BarRow, y);
            }
            TextCentred(g, font, l.BarTextRow, 0, l.BarEnd, text);
        }

        /// <summary>
        /// Shows the screen with item <paramref name="item"/> on the cursor (inventory_show_item_cursor and _rect, which
        /// refresh the whole page or part of it: here the whole layer counts as changed). A mage scroll raises its story event.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/ui/inventory.c", "inventory_show_item_cursor")]
        [PortedFrom("menzo-code2", "0x00022310")]
        static void ShowCursor(GameState g, int item, int identified)
        {
            if (item >= g.Items.MageScrollFirst && item <= g.Items.MageScrollLast && L(g).MageScrollEvent != 0) g.PendingStoryEvent = L(g).MageScrollEvent;
            if (item != g.HeldItem || identified != g.HeldFlag) g.SetHeldItem(item, identified);
            g.Screen.Version++;
        }

        // =====================================================================================================
        // Drawing primitives in the original's terms (row, column)
        // =====================================================================================================

        // inventory_draw_item_icon: frame 0 of RES1 entry sprite, tinted while magic is detected and the item has magic.
        [PortedFrom("revenloft-re", "src/game/ui/inventory.c", "inventory_draw_item_icon")]
        [PortedFrom("menzo-code2", "0x000213e4")]
        static void DrawItemIcon(GameState g, int row, int col, int sprite, int item, bool mirror = false)
        {
            var it = Type(g, item);
            byte[] remap = g.DetectMagic != 0 && it != null && (it.Enchantment != 0 || it.Magic != 0) ? Tint(g, L(g).MagicTint) : null;
            DrawFrame(g, L(g).ItemGroup, sprite, 0, row, col, remap, mirror);
        }

        static byte[] Tint(GameState g, int tint) => g.Art?.Layout?.Strip?.HandTint(tint);

        // gfx_draw_res: one picture of an entry.
        static void DrawFrame(GameState g, int group, int entry, int frame, int row, int col, byte[] remap = null, bool mirror = false)
        {
            if (entry < 0) return;
            Page(g).Draw(Picture.Of(g.Art.Sheet(group, entry), frame, "RES" + group, entry), col, row, mirror, remap: remap);
        }

        // gfx_draw_resource_picture: all pictures of an entry, one under the other.
        static void DrawWhole(GameState g, int group, int entry, int row, int col)
        {
            if (entry < 0) return;
            var sheet = g.Art.Sheet(group, entry);
            if (sheet == null) return;
            if (sheet.Height == 1 && sheet.Count > 1) Page(g).Draw(Picture.Of(sheet, 0, "RES" + group, entry), col, row);
            else for (int k = 0; k < sheet.Count; k++) Page(g).Draw(Picture.Of(sheet, k, "RES" + group, entry), col, row + k * sheet.Height);
        }

        // The width of the first picture of an entry (the sprite header's width).
        static int PictureWidth(GameState g, int entry) => g.Art.Sheet(L(g).ItemGroup, entry)?.Width ?? 0;

        // gfx_draw_frame: the outline of a box.
        static void DrawFrameBox(GameState g, int row, int col, int rows, int cols, byte colour)
        {
            var p = Page(g);
            p.Rect(col, row, cols, 1, colour);
            p.Rect(col, row + rows - 1, cols, 1, colour);
            p.Rect(col, row, 1, rows, colour);
            p.Rect(col + cols - 1, row, 1, rows, colour);
        }

        static byte[] Identity()
        {
            var t = new byte[256];
            for (int k = 0; k < 256; k++) t[k] = (byte)k;
            return t;
        }

        static int Width(GameFont font, string s) => font?.Measure(s) ?? 0;

        // text_draw_at: returns the column after the text.
        static int TextAt(GameState g, GameFont font, int row, int col, string s, byte[] remap = null)
        {
            if (font == null || s == null) return col;
            if (remap == null) return Page(g).Text(font, s, col, row);
            foreach (char ch in s)
            {
                Page(g).Draw(Picture.Of(font.Sheet, GameFont.Glyph(ch), font.Res, font.Entry), col, row, remap: remap);
                col += font.Advance(ch);
            }
            return col;
        }

        // text_draw_centred: centred in the span from left.
        static void TextCentred(GameState g, GameFont font, int row, int left, int span, string s) =>
            TextAt(g, font, row, left + ((span - Width(font, s)) >> 1), s);

        // text_draw_right: ending at the right column.
        static void TextRight(GameState g, GameFont font, int row, int right, string s, byte[] remap = null) =>
            TextAt(g, font, row, right - Width(font, s), s, remap);
    }
}
