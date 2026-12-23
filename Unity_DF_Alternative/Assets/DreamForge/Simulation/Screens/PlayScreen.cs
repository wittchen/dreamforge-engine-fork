// SPDX-License-Identifier: GPL-3.0-only
// The play screen around the 3D view, composed in palette indices from the game's pictures (docs/formats/images.md,
// "The play screen (S)"). No Unity: the presentation turns the canvas into a texture.
using System;
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Formats;

namespace DreamForge.Simulation
{
    public static class PlayScreen
    {
        /// <summary>The palette set of level <paramref name="level"/>: the layout's table entry, 0 without a table or entry.</summary>
        [PortedFrom("revenloft-re", "src/game/level/levelenv.c", "g_level_env.palette_set")]
        public static int PaletteSet(PlayScreenLayout l, int level)
        {
            var table = l?.PaletteSetByLevel;
            return table != null && level >= 0 && level < table.Length ? table[level] : 0;
        }

        /// <summary>
        /// The screen for picture set <paramref name="set"/>: the frame (one picture, or a top and a bottom half),
        /// the pieces over the view's edges, then, with a <see cref="PlayScreenLayout.Strip"/>, each member of
        /// <paramref name="party"/> in its column. <paramref name="sheet"/>(group, entry) gives a RES entry
        /// (null when missing), <paramref name="itemIcon"/>(item type) the item's RES1 picture entry (-1: none).
        /// The see-through parts keep the frame's colours; the presentation decides what shows through. With the game
        /// state <paramref name="g"/> (whose party <paramref name="party"/> is) the hand buttons show their state.
        /// </summary>
        [PortedFrom("revenloft-re", "src/app/code2/main.c", "view_redraw_screen")]
        public static IndexedCanvas Compose(PlayScreenLayout l, int set, Func<int, int, SpriteSheet> sheet,
                                            IReadOnlyList<Character> party, Func<int, int> itemIcon, CharacterTextLayout text = null, GameState g = null)
        {
            var canvas = new IndexedCanvas(PlayScreenLayout.Width, PlayScreenLayout.Height);
            int step = set * l.SetStride;
            canvas.Draw(Whole(sheet, l.Group, l.Entry + step), 0, 0);
            if (l.SecondHalfEntry >= 0) canvas.Draw(Whole(sheet, l.Group, l.SecondHalfEntry + step), 0, l.SecondHalfY);
            DrawViewPieces(canvas, l, set, sheet);
            if (g != null) l.Own?.Invoke(canvas, set, sheet, g);
            if (l.Strip != null && party != null)
            {
                for (int k = 0; k < party.Count && k < l.Strip.Columns.Length; k++)
                    DrawMember(canvas, l.Strip, set, k, party[k], sheet, itemIcon, text, g);
                if (g != null)
                    for (int panel = 0; panel < g.SpellPanelOpen.Length; panel++)
                        if (g.SpellPanelOpen[panel] != SpellPanels.Closed) SpellPanels.Draw(canvas, g, panel, set, sheet, l.Strip.HandTint);
                if (g != null) DrawSpellFx(canvas, l.Strip, g, sheet);
            }
            return canvas;
        }

        /// <summary>
        /// The frame of a spell effect animation over the portraits of the members it plays over (<see cref="ScreenLayers.Fx"/>):
        /// its picture at the animation's row and column from each member's column, and the second copy when it has one.
        /// Nothing without the play screen's pictures (<see cref="ScreenArt.HudBase"/>).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/spells/cast.c", "spell_play_fx")]
        static void DrawSpellFx(IndexedCanvas canvas, PartyStripLayout s, GameState g, Func<int, int, SpriteSheet> sheet)
        {
            var fx = g.Screen.Fx;
            if (fx.Members == 0 || fx.Picture == PortraitFx.None || g.Art == null || g.Art.HudBase < 0) return;
            int entry = g.Art.HudBase + fx.Picture;
            var pictures = sheet(0, entry);
            if (pictures == null) return;
            var picture = Picture.Of(pictures, fx.Frame, "RES0", entry);
            for (int k = 0; k < s.Columns.Length && k < GameState.PartySize; k++)
            {
                if ((fx.Members & 1 << k) == 0) continue;
                int row = fx.FromMember ? s.TopOf(k) + 1 + fx.Row : fx.Row;
                canvas.Draw(picture, s.Columns[k] + fx.Column, row);                             // gfx_draw_res(frame, x, panel_y + y)
                if (fx.SecondColumn != PortraitFx.None) canvas.Draw(picture, s.Columns[k] + fx.SecondColumn, row);
            }
        }

        // ---- compass ----

        /// <summary>Band columns per full turn (1.875 degrees each); the band repeats after this many.</summary>
        public const int CompassPeriod = 192;
        /// <summary>The band column at the window's centre for angle 0 (0x8C), and the screen column the band is
        /// drawn from, minus the offset (0xA0).</summary>
        public const int CompassAtZero = 0x8C, CompassBandAt = 0xA0;
        /// <summary>Offsets are folded into FoldLow + 1 .. FoldHigh, so the band covers the window.</summary>
        const int CompassFoldLow = 0x13, CompassFoldHigh = 0xD3;
        /// <summary>The edge shading per window column (src/engine/gfx/x86/misc.asm s_compass_edge_shade), and the
        /// colours set at the corners of the columns with 8 and 6.</summary>
        static readonly byte[] CompassEdgeShade =
        {
            8, 6, 5, 4, 3, 2, 2, 1, 1, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
            0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1, 1, 1, 2, 2, 3, 4, 5, 6, 8,
        };
        const byte CompassOuterCorner = 0x0D, CompassInnerCorner = 0x50;

        /// <summary>How much window column <paramref name="column"/> is shaded: the palette index minus this (0: not shaded).</summary>
        public static int CompassShade(int column) => column >= 0 && column < CompassEdgeShade.Length ? CompassEdgeShade[column] : 0;

        /// <summary>
        /// The band column shown at the window's centre for facing <paramref name="angle"/> (the game's whole
        /// degrees): 0x8C - (192 x angle + 180) / 360, folded into 20-211. 192 different values over 0-359.
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/gfx/misc.c", "view_draw_compass")]
        public static int CompassOffset(int angle)
        {
            int f = (angle % 360 + 360) % 360;
            int q = 8 * (f / 15) + (16 * (f % 15) + 15) / 30;
            int off = CompassAtZero - q;
            if (off <= CompassFoldLow) off += CompassPeriod;
            if (off > CompassFoldHigh) off -= CompassPeriod;
            return off;
        }

        /// <summary>
        /// The compass window for facing <paramref name="angle"/>: the band (<paramref name="band"/>, one picture) drawn
        /// twice, <see cref="CompassPeriod"/> apart, so its column <see cref="CompassOffset"/> is at the window's
        /// centre, then the edges shaded: per column the palette index minus the table's value, and fixed colours at
        /// the corners of the outer two columns on each side. The band covers every pixel, so the result doesn't depend
        /// on the frame under it; it is drawn over the frame as a picture of its own.
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/gfx/misc.c", "view_draw_compass")]
        [PortedFrom("revenloft-re", "src/engine/gfx/misc.c", "compass_shade")]
        [PortedFrom("menzo-code2", "0x0003cd4c")]
        public static IndexedCanvas Compass(CompassLayout c, SpriteSheet band, int angle, int set = 0)
        {
            var w = c.Window;
            int entry = c.Entry + set * c.SetStride;
            var canvas = new IndexedCanvas(w.W, w.H);
            var picture = Picture.Of(band, 0, "RES" + c.Group, entry);
            int x = CompassBandAt - CompassOffset(angle) - w.X;
            canvas.Draw(picture, x, 0);
            canvas.Draw(picture, x + CompassPeriod, 0);
            int last = w.H - 1;
            for (int col = 0; col < w.W && col < CompassEdgeShade.Length; col++)
            {
                int v = c.ShadedEdges ? CompassEdgeShade[col] : 0;
                if (v == 0) continue;
                for (int row = 0; row <= last; row++)
                {
                    int i = row * w.W + col;
                    if (c.FixedCorners && v == 8 && (row == 0 || row == last)) canvas.Px[i] = CompassOuterCorner;
                    else if (c.FixedCorners && ((v == 8 && (row == 1 || row == last - 1)) || (v == 6 && (row == 0 || row == last)))) canvas.Px[i] = CompassInnerCorner;
                    else if (canvas.Px[i] >= 0) canvas.Px[i] = (byte)(canvas.Px[i] - v);
                }
            }
            return canvas;
        }

        /// <summary>The pieces of palette set <paramref name="set"/>'s frame drawn over the 3D view's edges (none without <see cref="PlayScreenLayout.ViewPiecesEntry"/>).</summary>
        [PortedFrom("revenloft-re", "src/game/ui/hud.c", "hud_draw_view_frame")]
        public static void DrawViewPieces(IndexedCanvas canvas, PlayScreenLayout l, int set, Func<int, int, SpriteSheet> sheet)
        {
            if (l == null || l.ViewPiecesEntry < 0) return;
            int entry = l.ViewPiecesEntry + set * l.SetStride;
            var pieces = sheet(0, entry);
            for (int k = 0; k < l.ViewPieces.Length; k++)
                canvas.Draw(Picture.Of(pieces, k, "RES0", entry), l.ViewPieces[k].X, l.ViewPieces[k].Y);
        }

        static Picture Whole(Func<int, int, SpriteSheet> sheet, int group, int entry) =>
            Picture.Of(sheet(group, entry), 0, "RES" + group, entry);

        /// <summary>
        /// One member's column: an empty slot's picture, or the portrait background, the portrait in the tint of the
        /// member's status (<see cref="InventoryScreen.StatusTint"/>), the health bar (alive only), a frame around the
        /// portrait while an effect lasts and one inside it with a condition, the caster icon and both hand buttons. With
        /// the game state the hand buttons show their state, and a member who has just been hurt has the hurt picture
        /// with the damage over the portrait.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/ui/hud.c", "hud_draw_party_panels")]
        [PortedFrom("menzo-code2", "0x000321f4")]
        [NotOriginal(NotOriginalKind.Placeholder, "party strip: without game state neither the hand buttons' state, the hurt picture over the portrait nor the spell panels")]
        static void DrawMember(IndexedCanvas canvas, PartyStripLayout s, int set, int k, Character c,
                               Func<int, int, SpriteSheet> sheet, Func<int, int> itemIcon, CharacterTextLayout text, GameState g)
        {
            int col = s.Columns[k], top = s.TopOf(k);
            bool visible = g == null || !SpellPanels.OpenOver(g, k);     // an open spell panel hides its pair's portraits
            if ((c.Status & s.EmptyBit) != 0)
            {
                canvas.Draw(Whole(sheet, s.Group, s.EmptyEntry + set * s.SetStride), col + s.EmptyAt.X, top + s.EmptyAt.Y,
                            rows: visible ? int.MaxValue : g.Spells.Panel?.EmptyRowsShown ?? 0);
                if (s.EmptyHandsBlack) foreach (int x in s.HandX) canvas.Rect(col + x, top + s.HandY, s.HandWidth, s.HandHeight, 0);
                return;
            }
            if (visible) DrawPortrait(canvas, s, set, k, c, sheet, text, g);
            int tint = g != null && SpellPanels.Shows(g, k)
                ? g.Spells.Panel?.OwnerTint ?? -1 : g != null ? InventoryScreen.StatusTint(g, c) : -1;
            DrawCasterIcon(canvas, s, set, col, top, c, sheet, tint);
            for (int h = 0; h < s.HandX.Length; h++) DrawHand(canvas, s, col, k, h, c, sheet, itemIcon, g);
        }

        // The portrait part of a member's column: background, the portrait in its status tint, the health bar, the frames, the hurt picture.
        [PortedFrom("revenloft-re", "src/game/ui/hud.c", "hud_draw_party_panels")]
        static void DrawPortrait(IndexedCanvas canvas, PartyStripLayout s, int set, int k, Character c,
                                 Func<int, int, SpriteSheet> sheet, CharacterTextLayout text, GameState g)
        {
            int col = s.Columns[k], top = s.TopOf(k);
            if (s.BackgroundEntry >= 0) canvas.Draw(Whole(sheet, s.Group, s.BackgroundEntry + k * s.BackgroundStep + set * s.SetStride), col + s.BackgroundAt.X, top + s.BackgroundAt.Y);
            int portrait = CharacterText.PortraitResEntry(c, text);
            int px = col + s.PortraitAt.X, py = top + s.PortraitAt.Y;
            if (portrait >= 0) canvas.Draw(Picture.Of(sheet(1, portrait), 0, "RES1", portrait), px, py, remap: s.HandTint(InventoryScreen.StatusTint(g, c)));
            if (c.Status < s.AliveBelow && c.MaxHitPoints > 0)
            {
                int effective = c.HitPoints + c.TempHitPoints + c.AbsorbExtra;
                int rows = (effective * s.BarHeight + c.MaxHitPoints / 2) / c.MaxHitPoints;
                int x = col + s.BarAt.X, y = top + s.BarAt.Y;
                if (rows > s.BarHeight) canvas.Rect(x, y, s.BarWidth, s.BarHeight, s.BarFullColour);
                else canvas.Rect(x, y + s.BarHeight - rows, s.BarWidth, rows, rows > s.BarLowRows ? s.BarColour : s.BarLowColour);
            }
            if (s.WaterFull > 0 && c.Status < s.AliveBelow)
            {
                int full = System.Math.Min(s.BarHeight, (c.Water * s.BarHeight + s.WaterFull / 2) / s.WaterFull);
                canvas.Rect(col + s.WaterBarAt.X, top + s.WaterBarAt.Y + s.BarHeight - full, 1, full, s.WaterColour);
            }
            if ((c.Effects | c.Effects2) != 0 && s.EffectsFrameColour >= 0)
                Outline(canvas, px, py, s.PortraitWidth, s.PortraitHeight, (byte)s.EffectsFrameColour);
            if ((c.Status & s.ConditionBits) != 0 && s.ConditionFrameColour >= 0)
                Outline(canvas, px + 1, py + 1, s.PortraitWidth - 2, s.PortraitHeight - 2, (byte)s.ConditionFrameColour);
            // The original tests only that the time is set; party_expire_hand_timers clears it in the state (HandUse.ExpireTimers).
            if (g != null && c.HandReady[2] != 0 && s.HurtEntry >= 0)
            {
                int wounds = !s.HurtByWounds ? 0 : c.HitPoints < (c.MaxHitPoints + 1) / 3 ? 2 : c.HitPoints < (c.MaxHitPoints * 2 + 1) / 3 ? 1 : 0;
                canvas.Draw(Whole(sheet, 0, s.HurtEntry + wounds), px, py);
                TextCentred(canvas, g.Art?.Font(s.DamageFont), c.LastDamage[2].ToString(), px, s.PortraitWidth, py + s.HurtTextY);
            }
        }

        /// <summary>
        /// The caster icon of member <paramref name="c"/> (its caster kind's picture, none for a member without spells), in
        /// status tint row <paramref name="tint"/>: the member's status, or the highlight for the member whose spell panel is
        /// open; -1 (no game state) draws it untinted.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/ui/spellpanel.c", "hud_draw_caster_icon")]
        [PortedFrom("menzo-code2", "0x000378e0")]
        static void DrawCasterIcon(IndexedCanvas canvas, PartyStripLayout s, int set, int col, int top, Character c, Func<int, int, SpriteSheet> sheet, int tint)
        {
            int icon = c.Caster >= 0 && c.Caster < s.CasterIcons.Length ? s.CasterIcons[c.Caster] : -1;
            if (s.OwnCasterIcon != null && s.OwnCasterIcon(c) is int own && own >= 0) icon = own;
            if (icon < 0) return;
            int entry = s.CasterEntry + set * s.SetStride + (s.CasterIconEntries ? icon : 0);
            canvas.Draw(Picture.Of(sheet(s.Group, entry), s.CasterIconEntries ? 0 : icon, "RES" + s.Group, entry), col + s.CasterAt.X, top + s.CasterAt.Y,
                        remap: tint >= 0 ? s.HandTint(tint) : null);
        }

        /// <summary>
        /// Hand button <paramref name="h"/> of member <paramref name="k"/>: cleared to colour 0, then the held item's
        /// picture (some mirrored in the first hand) or the bare hand's (mirrored in the second hand). With the game
        /// state both in the tint of the hand's state (<see cref="HandState"/>), a frame around the active hand, and over
        /// a hand that has just hit its picture with the damage.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/ui/hud.c", "hud_draw_hand_button")]
        [PortedFrom("menzo-code2", "0x000314f4")]
        static void DrawHand(IndexedCanvas canvas, PartyStripLayout s, int col, int k, int h, Character c,
                             Func<int, int, SpriteSheet> sheet, Func<int, int> itemIcon, GameState g)
        {
            int x = col + s.HandX[h], y = s.TopOf(k) + s.HandY;
            canvas.Rect(x, y, s.HandWidth, s.HandHeight, 0);
            byte[] tint = g != null ? s.HandTint(HandState(g, k, h)) : null;
            int item = c.Items[EquipRules.RightHand + h];
            if (item != -1)
            {
                int entry = itemIcon(item);
                if (entry >= 0)
                {
                    bool mirror = h == 0 && item >= s.MirroredFirst && item <= s.MirroredLast;
                    canvas.Draw(Picture.Of(sheet(1, entry), 0, "RES1", entry), x, y, mirror, remap: tint);
                }
            }
            else
            {
                int sex = c.Sex >= 0 && c.Sex < s.BareHandMask.Length ? c.Sex : 0;
                int glyph = c.Portrait >= 0 && c.Portrait < 64 && (c.Status & s.BareHandPlainBits) == 0 && ((c.Portrait < 32 ? s.BareHandMask : s.BareHandMaskHigh)[sex] & 1 << (c.Portrait & 31)) != 0 ? 1 : 0;
                int entry = s.BareHandEntry + (s.BareHandEntries ? glyph : 0), own = s.OwnBareHand?.Invoke(c) ?? -1;
                if (own >= 0) entry = own;
                canvas.Draw(Picture.Of(sheet(s.Group, entry), s.BareHandEntries ? 0 : glyph, "RES" + s.Group, entry), x, y, h == 1, remap: tint);
            }
            if (g == null) return;
            if (g.ActiveHand / 2 == k && g.ActiveHand % 2 == h) Outline(canvas, x, y, s.HandWidth, s.HandHeight, s.ActiveHandColour);
            // The original clears a passed ready time here; party_expire_hand_timers does it in the state (HandUse.ExpireTimers).
            if (c.HandReady[h] != 0 && (uint)g.Clock.GameClock <= (uint)c.HandReady[h] && s.ReadyEntry >= 0)
            {
                canvas.Draw(Picture.Of(sheet(0, s.ReadyEntry), 0, "RES0", s.ReadyEntry), x, y);
                TextCentred(canvas, g.Art?.Font(s.DamageFont), c.LastDamage[h].ToString(), x, s.HandWidth, y + s.ReadyTextY);
            }
        }

        /// <summary>A one-pixel frame of <paramref name="w"/> x <paramref name="h"/> with its top left at (x, y).</summary>
        [PortedFrom("revenloft-re", "src/engine/gfx/picture.c", "gfx_draw_frame")]
        static void Outline(IndexedCanvas canvas, int x, int y, int w, int h, byte colour)
        {
            canvas.Rect(x, y, 1, h, colour);
            canvas.Rect(x + w - 1, y, 1, h, colour);
            canvas.Rect(x + 1, y, w - 2, 1, colour);
            canvas.Rect(x + 1, y + h - 1, w - 2, 1, colour);
        }

        /// <summary><paramref name="text"/> in <paramref name="font"/> on row <paramref name="y"/>, centred over the <paramref name="span"/> columns from <paramref name="left"/>; nothing without the font.</summary>
        [PortedFrom("revenloft-re", "src/engine/gfx/text.c", "text_draw_centred")]
        static void TextCentred(IndexedCanvas canvas, GameFont font, string text, int left, int span, int y)
        {
            if (font == null) return;
            int width = 0;
            foreach (char ch in text) width += font.Advance(ch);
            canvas.Text(font, text, left + ((span - width) >> 1), y);
        }

        /// <summary>
        /// The state of hand <paramref name="h"/> of member <paramref name="k"/> for its tint: 0 when the hand is busy or
        /// the member cannot act (status 0xf240), else 1 for status <see cref="HandUse.StatusNoAction"/> (never: 0xf240
        /// holds that bit), else 2; 5 for a magic item (enchantment or magic) while detect magic lasts; 0 for a hand that is
        /// not usable.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/ui/hud.c", "hud_draw_hand_button")]
        public static int HandState(GameState g, int k, int h)
        {
            var c = g.Party[k];
            int st = 2;
            if (c.HandCooldown[h] != 0 || (c.Status & PartyMotion.CannotAct) != 0) st = 0;
            else if ((c.Status & HandUse.StatusNoAction) != 0) st = 1;
            int item = c.Items[PartyInventory.SlotHand0 + h];
            if (g.DetectMagic != 0 && item != -1)
            {
                var t = g.ItemTypes?[item];
                if (t != null && (t.Enchantment != 0 || t.Magic != 0)) st = 5;
            }
            if (!HandRules.Usable(g, k, h)) st = 0;
            return st;
        }
    }
}
