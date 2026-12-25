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
        /// before start again from their beginning. A game whose documents differ gives the caption's <paramref name="width"/>
        /// (0: from the picture) and <paramref name="font"/> (-1: the layout's); with a <paramref name="secondFont"/> the first
        /// click only changes the writing to that font, and one that a <paramref name="voice"/> reads out (-1: none) closes on a
        /// mouse button alone.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/items/use.c", "item_read_document")]
        [PortedFrom("menzo-code2", "0x0003a478")]
        public static IEnumerable<Request> Show(GameState g, int picture, int caption, int textDx, int textDy, int music, int width = 0, int font = -1, int secondFont = -1, int voice = -1)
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
                if (font == -1) font = System.Array.IndexOf(l.WideCaptions, caption) >= 0 ? l.WideCaptionFont : l.CaptionFont;
                DrawCaption(g, page, at, caption, textDx, textDy, font, width);
            }
            if (picture == l.MapDocument)
                for (int k = 0; k < l.MapMarkFlags.Length; k++)
                    if (g.TestQuestFlag(l.MapMarkFlags[k]) != 0) DrawWhole(page, g.Art?.Sheet(l.DocumentGroup, l.MapMarkEntries[k]), l.DocumentGroup, l.MapMarkEntries[k], l.MapMarkRows[k], l.MapMarkCols[k]);
            g.Screen.Version++;
            yield return Request.Call(voice == -1 ? PicturePage.Clicked(g) : ReadOut(g, voice));
            if (secondFont != -1)
            {
                var second = new IndexedCanvas(page.Width, page.Height);
                second.CopyFrom(page);
                DrawPicture(g, second, picture);
                DrawCaption(g, second, at, caption, textDx, textDy, secondFont, width);
                yield return Request.Call(RunOver(g, page, second));
                yield return Request.Call(PicturePage.Clicked(g));
            }
            g.Screen.ClosePage();
            WorldClicks.Flush(g);
            yield return Request.Call(BringBack(g, savedGroup, savedSong));
        }

        /// <summary>The columns a row of the second writing goes on by; the passes over all rows in a tick.</summary>
        const int RunStep = 4, RunPasses = 12;

        /// <summary>
        /// <paramref name="next"/> runs over <paramref name="page"/>: every row of the screen for itself from the left to the
        /// right, four columns at a time, after a wait of 10 to 24 passes at first and up to 4 before each further step.
        /// </summary>
        [PortedFrom("menzo-code2", "0x0001f2b4")]
        [NotOriginal(NotOriginalKind.Addition, "twelve passes a tick, about a second in all (Thomas, 23.12.2026); the original ran them as fast as the machine could")]
        public static IEnumerable<Request> RunOver(GameState g, IndexedCanvas page, IndexedCanvas next)
        {
            var reached = new int[page.Height];
            var wait = new int[page.Height];
            for (int row = 0; row < wait.Length; row++) wait[row] = (g.Random.Next() * 15 >> 15) + 10;
            for (int running = page.Height; running > 0;)
            {
                for (int pass = 0; pass < RunPasses; pass++)
                    for (int row = 0; row < page.Height; row++)
                    {
                        if (reached[row] >= page.Width || wait[row]-- > 0) continue;
                        wait[row] = g.Random.Next() * 5 >> 15;
                        int from = row * page.Width + reached[row];
                        System.Array.Copy(next.Px, from, page.Px, from, System.Math.Min(RunStep, page.Width - reached[row]));     // the pixels alone; the calls follow at the end
                        reached[row] += RunStep;
                        if (reached[row] >= page.Width) running--;
                    }
                g.Screen.Version++;
                yield return Request.Frame(1);
            }
            page.CopyFrom(next);
            g.Screen.Version++;
        }

        /// <summary>The columns of the writing in a document with colours of its own: from the picture's left edge, and how wide.</summary>
        public const int WritingColumn = 0x20, WritingWidth = 0x100;
        /// <summary>The rows such a picture keeps free below its writing, by eye, and the closest its lines may stand (the closest of the original's documents).</summary>
        public const int WritingBorder = 0x14, ClosestStep = 0x10;

        /// <summary>
        /// Shows a document of Stone Prophet: picture <paramref name="picture"/> centred, alone on the screen in the colours of
        /// COLORS entry <paramref name="palette"/>, with string <paramref name="text"/> in <paramref name="font"/> from
        /// <paramref name="row"/> rows below the picture's corner, a line every <paramref name="step"/> rows. The music goes on.
        /// It closes as the others do; one that a <paramref name="voice"/> reads out (-1: none) closes on a mouse button alone,
        /// and the voice stops with it.
        /// </summary>
        [PortedFrom("prophet-code2", "0x00045dc4")]
        [NotOriginal(NotOriginalKind.Addition, "a German text too long for the picture has its lines closer together; the original's own always fit")]
        public static IEnumerable<Request> ShowInPalette(GameState g, int picture, int palette, int text, int font, int row, int step, int voice = -1)
        {
            yield return Request.Call(PicturePage.FadeTo(g, palette, page =>
            {
                var (top, left) = PicturePage.DrawCentred(g, page, picture);
                string writing = g.Art?.Text(text) ?? "";
                if (g.Art?.InGerman(text) == true && g.Art.Sheet(PicturePage.Group, picture) is { } sheet)
                {
                    int lines = TextWrap.Draw(null, g.Art.Font(font), false, 0, 0, 1, WritingWidth, writing), room = sheet.Count * sheet.Height - row - WritingBorder;
                    if (lines * step > room) step = System.Math.Max(ClosestStep, room / lines);
                }
                TextWrap.Draw(page, g.Art?.Font(font), false, top + row, left + WritingColumn, step, WritingWidth, writing);
            }));
            yield return Request.Call(voice == -1 ? PicturePage.Clicked(g) : ReadOut(g, voice));
            yield return Request.Call(PicturePage.FadeBack(g));
        }

        // The voice reads until a mouse button is pressed and released; it stops with the document.
        [PortedFrom("prophet-code2", "0x00045dc4")]
        [PortedFrom("menzo-code2", "0x0003a478")]
        [OriginalBug("DF-E584", "in Menzoberranzan the voice went on over the play screen after the document had closed",
                     "it stops with the document, as in Stone Prophet (Thomas, 23 December 2026)", "0x0003a478")]
        static IEnumerable<Request> ReadOut(GameState g, int voice)
        {
            SoundQueue.PlayVoice(g, voice);
            while (Mouse.PollButtons(g) != 0) yield return Request.Frame(1);
            while (Mouse.PollButtons(g) == 0 && !Keyboard.Back(g)) yield return Request.Frame(1);
            while (Mouse.PollButtons(g) != 0) yield return Request.Frame(1);
            SoundQueue.Stop(g);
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

        // The caption word-wrapped from (dx, dy) off the picture's corner, width columns wide, for 0 as wide as the picture less dy on both sides.
        static void DrawCaption(GameState g, IndexedCanvas page, Placed at, int caption, int dx, int dy, int font, int width = 0)
        {
            var l = g.InventoryLayout;
            TextWrap.Draw(page, g.Art?.Font(font), false, at.Row + dx, at.Col + dy, l.CaptionStep, width != 0 ? width : at.Cols - dy * 2, g.Art?.Text(caption + l.CaptionStrings) ?? "");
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
