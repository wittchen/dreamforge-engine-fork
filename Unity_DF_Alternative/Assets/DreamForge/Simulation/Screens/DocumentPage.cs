// SPDX-License-Identifier: GPL-3.0-only
// A document read from the hand (revenloft-re src/game/items/use.c item_read_document): the picture with its caption
// on the page over the play screen until a click; the map gets a mark for each quest flag it names. Read through the
// magnifying glass (item_read_with_glass) the page is black behind the picture, and the lens shows a second, tinted page
// with the caption in another font. The numbers are the game's (InventoryLayout, documents).
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Formats;

namespace DreamForge.Simulation
{
    public static class DocumentPage
    {
        /// <summary>
        /// Shows document <paramref name="picture"/> centred on the page with caption <paramref name="caption"/> (1-based,
        /// 0: none) at (<paramref name="textDx"/>, <paramref name="textDy"/>) from the picture's corner, music group
        /// <paramref name="music"/>'s song 1 meanwhile (the music before it faded out and the fade waited for); waits until the
        /// buttons are released, then a button or key, then all released and no key held; then the play screen shows again,
        /// the queued clicks are dropped, and the music fades out, the fade is waited for, and the group and song that played
        /// before start again from their beginning.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/items/use.c", "item_read_document")]
        public static IEnumerable<Request> Show(GameState g, int picture, int caption, int textDx, int textDy, int music)
        {
            var l = g.InventoryLayout;
            if (l == null || l.DocumentGroup < 0) yield break;
            int savedGroup = g.Music.Group, savedSong = g.Music.Song;
            MusicPlayer.FadeOut(g, g.Music.FadeTime);
            yield return Request.Call(MusicPlayer.WaitFade(g));
            MusicPlayer.Play(g, music, MusicPlayer.LevelSong);
            var page = g.Screen.OpenPage();
            var at = DrawPicture(g, page, picture);
            caption--;
            if (caption != -1)
            {
                int font = System.Array.IndexOf(l.WideCaptions, caption) >= 0 ? l.WideCaptionFont : l.CaptionFont;
                DrawCaption(g, page, at, caption, textDx, textDy, font);
            }
            if (picture == l.MapDocument)
                for (int k = 0; k < l.MapMarkFlags.Length; k++)
                    if (g.TestQuestFlag(l.MapMarkFlags[k]) != 0) DrawWhole(page, g.Art?.Sheet(l.DocumentGroup, l.MapMarkEntries[k]), l.DocumentGroup, l.MapMarkEntries[k], l.MapMarkRows[k], l.MapMarkCols[k]);
            g.Screen.Version++;
            while (Mouse.PollButtons(g) != 0) yield return Request.Frame(1);
            while (Mouse.PollButtons(g) == 0 && Keyboard.NextEvent(g, false) == 0) yield return Request.Frame(1);
            while (Mouse.PollButtons(g) != 0 || Keyboard.NextEvent(g, false) != 0) yield return Request.Frame(1);
            g.Screen.ClosePage();
            WorldClicks.Flush(g);
            yield return Request.Call(BringBack(g, savedGroup, savedSong));
        }

        // The music before the document: faded out, waited for, then the group and song that played before from their start
        // (snd_music_fade_out(0x9c4) unless the glass did it, snd_music_wait_fade, snd_music_play(saved group, saved song)).
        static IEnumerable<Request> BringBack(GameState g, int savedGroup, int savedSong, bool fadeOut = true)
        {
            if (fadeOut) MusicPlayer.FadeOut(g, g.Music.FadeTime);
            yield return Request.Call(MusicPlayer.WaitFade(g));
            if (savedGroup != MusicState.None) MusicPlayer.Play(g, savedGroup, savedSong);
        }

        /// <summary>
        /// Reads document <paramref name="picture"/> through the magnifying glass: the picture and caption
        /// <paramref name="caption"/> on a black page, a second page with both tinted and the caption in the glass's other
        /// font behind it; the lens (<see cref="Magnifier.Run"/>) shows the second page until a click. Music group
        /// <paramref name="music"/>'s song 1 fades in meanwhile (the music before it faded out and the fade waited for). Then
        /// the music fades out, the play screen shows again, the queued clicks are dropped, the fade is waited for, and the
        /// group and song that played before start again from their beginning.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/items/use.c", "item_read_with_glass")]
        [NotOriginal(NotOriginalKind.Placeholder, "the palette fades out and in come with the presentation")]
        [NotOriginal(NotOriginalKind.Addition, "the lens starts once the buttons are released, as after the original's music wait and palette fade; else the click that used the item ends it at once")]
        public static IEnumerable<Request> ReadWithGlass(GameState g, int picture, int caption, int textDx, int textDy, int music)
        {
            var l = g.InventoryLayout;
            if (l == null || l.DocumentGroup < 0) yield break;
            int savedGroup = g.Music.Group, savedSong = g.Music.Song;
            MusicPlayer.FadeOut(g, g.Music.FadeTime);
            yield return Request.Call(MusicPlayer.WaitFade(g));
            MusicPlayer.PlayFade(g, music, MusicPlayer.LevelSong, g.Music.FadeTime);
            caption--;
            var page = g.Screen.OpenPage();
            page.Fill((short)l.GlassBackground);
            var at = DrawPicture(g, page, picture);
            DrawCaption(g, page, at, caption, textDx, textDy, l.GlassFont);
            var back = new IndexedCanvas(page.Width, page.Height);
            DrawPicture(g, back, picture);
            DrawCaption(g, back, at, caption, textDx, textDy, l.GlassTintedFont);
            Tint(back, g.Art?.Layout?.Strip?.HandTint(l.GlassTint), (short)l.GlassBackground);
            g.Screen.Version++;
            while (Mouse.PollButtons(g) != 0) yield return Request.Frame(1);
            yield return Request.Call(Magnifier.Run(g, back));
            MusicPlayer.FadeOut(g, g.Music.FadeTime);
            g.Screen.ClosePage();
            yield return Request.Call(ViewRedraw.Redraw(g));      // the play screen drawn again with a world step (use.c:431)
            WorldClicks.Flush(g);
            yield return Request.Call(BringBack(g, savedGroup, savedSong, fadeOut: false));
        }

        /// <summary>Where a document's picture lies: its top row and left column, its width in columns.</summary>
        readonly struct Placed
        {
            public readonly int Row, Col, Cols;
            public Placed(int row, int col, int cols) { Row = row; Col = col; Cols = cols; }
        }

        // The document centred on the layout's point, never above or left of the screen's corner (as ui_show_picture).
        static Placed DrawPicture(GameState g, IndexedCanvas page, int picture)
        {
            var l = g.InventoryLayout;
            int entry = picture + l.DocumentEntry;
            var sheet = g.Art?.Sheet(l.DocumentGroup, entry);
            int rows = sheet == null ? 0 : sheet.Count * sheet.Height, cols = sheet?.Width ?? 0;
            int row = l.DocumentCentreRow - rows / 2, col = l.DocumentCentreCol - cols / 2;
            if (row < 0) row = 0;
            if (col < 0) col = 0;
            DrawWhole(page, sheet, l.DocumentGroup, entry, row, col);
            return new Placed(row, col, cols);
        }

        // The caption word-wrapped from (dx, dy) off the picture's corner, as wide as the picture less dy on both sides.
        static void DrawCaption(GameState g, IndexedCanvas page, Placed at, int caption, int dx, int dy, int font)
        {
            var l = g.InventoryLayout;
            TextWrap.Draw(page, g.Art?.Font(font), false, at.Row + dx, at.Col + dy, l.CaptionStep, at.Cols - dy * 2, g.Art?.Text(caption + l.CaptionStrings) ?? "");
        }

        // All strips of an entry, one under the other (gfx_draw_resource_picture).
        static void DrawWhole(IndexedCanvas page, SpriteSheet sheet, int group, int entry, int row, int col)
        {
            if (sheet == null) return;
            if (sheet.Height == 1 && sheet.Count > 1) page.Draw(Picture.Of(sheet, 0, "RES" + group, entry), col, row);
            else
                for (int k = 0; k < sheet.Count; k++) page.Draw(Picture.Of(sheet, k, "RES" + group, entry), col, row + k * sheet.Height);
        }

        // The tinted page: every drawn pixel through the tint (the original remaps the picture and the text colours),
        // the rest the page's colour.
        static void Tint(IndexedCanvas back, byte[] remap, short background)
        {
            for (int i = 0; i < back.Px.Length; i++)
                back.Px[i] = back.Px[i] < 0 ? background : remap != null ? remap[back.Px[i]] : back.Px[i];
        }
    }
}
