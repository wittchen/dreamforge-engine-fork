// SPDX-License-Identifier: GPL-3.0-only
// The game menu's options screen (revenloft-re src/game/ui/menu.c, options_screen and its helpers): a whole screen of
// stone tiles with ten lines, one per option, each with its label and a control: a slider for the double-click speed,
// the distancing and the palette's intensity, a check box for the others. A click on a check box switches its option, a
// slider follows the pointer while the button is held, the right button leaves. The game brings the places, pictures
// and words (OptionsLayout, in GameMenuLayout.Options); another game may add a volume slider to the sound's and the music's lines.
using System;
using System.Collections.Generic;
using DreamForge.Core;

namespace DreamForge.Simulation
{
    /// <summary>The options screen's pictures, places and words (menu.c, menu_data.c); the game brings them (GameMenuLayout.Options).</summary>
    public sealed class OptionsLayout
    {
        /// <summary>The RES0 entries past the HUD base: the stone tiles (the same as the two-button question's), the controls (OptionsScreen.Handle .. On).</summary>
        public int Tiles, Controls;
        /// <summary>The first line's row (its control's top), the rows from line to line, the rows of a line that take clicks.</summary>
        public int FirstRow, RowStep = 1, ClickRows;
        /// <summary>The first line's label: its row and column.</summary>
        public int LabelRow, LabelCol;
        /// <summary>The controls' column (clicks left of it do nothing); a check box takes clicks left of <see cref="CheckBoxCols"/> only.</summary>
        public int ControlCol, CheckBoxCols;
        /// <summary>The column a slider's value counts from, the columns per value of the double-click speed and the palette's intensity (the distancing takes one per value).</summary>
        public int SliderZeroCol, SliderStep = 1;
        /// <summary>The sliders' largest values: the double-click speed, the distancing, the palette's intensity.</summary>
        public int ClickSpeedMax, DistancingMax, PaletteMax;
        /// <summary>The strip behind a slider that is drawn again while its handle moves: rows and columns from the line's control.</summary>
        public int StripRows, StripCols;
        /// <summary>The frame round each slider's track: its rows, its colour, its columns per slider (double-click speed, distancing, palette).</summary>
        public int FrameRows;
        public byte FrameColour;
        public int[] FrameCols = Array.Empty<int>();
        /// <summary>The words at a slider's ends: the low word's column, the high word's right edge per slider; both on the slider's label row. Of <see cref="EndPictures"/> the columns of both.</summary>
        public int MinCol;
        public int[] MaxRightCols = Array.Empty<int>();
        /// <summary>The low and high words (g_min, g_max), the ten labels (g_option_labels), the font, the message when the options cannot be written (g_options_save_failed).</summary>
        public string Min = "", Max = "", SaveFailed = "";
        /// <summary>The options file's name (g_game_opt_name); the starter keeps it in the user's folder.</summary>
        public string FileName = "";
        public string[] Labels = Array.Empty<string>();
        public int Font;
        /// <summary>A game's own stone tiles over the whole screen; null: <see cref="Tiles"/>, laid as Strahd's.</summary>
        public StoneTiles Stones;
        /// <summary>The entry past the HUD base whose two pictures stand at a slider's ends in place of the words, on its control's row; -1: the words.</summary>
        public int EndPictures = -1;
        /// <summary>The sound's and the music's lines have a slider for the volume beside the check box, and the options file holds both volumes; null: neither.</summary>
        public VolumeSliders Volumes;
    }

    /// <summary>The volume sliders of the options screen (Menzoberranzan): one column per value, 0 to 100.</summary>
    public sealed class VolumeSliders
    {
        /// <summary>The handle's column at 0, the pointer's column that means 0, the frame's columns, the columns of the pictures at its ends.</summary>
        public int Col, ZeroCol, FrameCols, MinCol, MaxCol;
        /// <summary>The sample each new sound volume plays.</summary>
        public int Sample;
    }

    /// <summary>The view's fog limit from the level's fog range and the Distancing option (view_fog_limit_for).</summary>
    public static class ViewFog
    {
        /// <summary>
        /// The depth-shading limit for fog range <paramref name="fogRange"/> and distancing <paramref name="distancing"/>
        /// (0 .. 0x80): 0x80 - ((0x80 - fogRange) x distancing + 0x40) / 128, the division truncating toward zero as in C,
        /// kept to a byte as the original's g_view_fog_limit (a distancing above 0x80 from the options file wraps round).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/level/fog.c", "view_fog_limit_for")]
        public static int LimitFor(int fogRange, int distancing) => (0x80 - ((0x80 - fogRange) * distancing + 0x40) / 0x80) & 0xff;
    }

    public static class OptionsScreen
    {
        /// <summary>The lines (OPT_CLICK_SPEED .. OPT_STEP_MOVEMENT).</summary>
        public const int ClickSpeed = 0, Floors = 1, Ceiling = 2, Sky = 3, SpriteDither = 4, Distancing = 5, Sound = 6, Music = 7, Palette = 8, StepMovement = 9;
        /// <summary>How many lines there are.</summary>
        public const int Lines = 10;
        /// <summary>The two volumes, which stand on the sound's and the music's lines, for <see cref="ValueOf"/> and <see cref="Set"/>.</summary>
        public const int SoundVolume = 10, MusicVolume = 11;
        /// <summary>The controls' pictures: the slider's handle at rest and dragged, the check box off and on.</summary>
        public const int Handle = 0, HandleDragged = 1, Off = 2, On = 3;
        /// <summary>The stone tiles' size: rows and columns.</summary>
        public const int TileRows = 0x10, TileCols = 8;
        /// <summary>The tile grid over the whole screen: its rows and columns of tiles.</summary>
        public const int GridRows = ScreenLayers.Height / TileRows, GridCols = ScreenLayers.Width / TileCols;

        // The lines that are sliders, in the order of OptionsLayout.FrameCols and MaxRightCols.
        static readonly int[] SliderLines = { ClickSpeed, Distancing, Palette };

        /// <summary>
        /// The options screen: drawn as a whole screen (<see cref="DrawBackground"/>), then each click on a line's control
        /// handled and the lines drawn again, until the right button is pressed. Clicks left of the controls' column, or in
        /// the rows between two lines, do nothing (the line is (row - first row) / step, truncating as in C, so the rows
        /// above the first line count as the first). A slider follows the pointer while the button stays held; a check box
        /// switches only for a click left of its last column; sound switches the effects (SoundQueue.SetEnabled; off stops
        /// the sample that plays); music switches the music (MusicPlayer.SetEnabled; off stops the song that plays, on fades the
        /// level's music in again); step
        /// movement switches through the play screen's own way (WorldClicks.ToggleStepMode).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/ui/menu.c", "options_screen")]
        [NotOriginal(NotOriginalKind.Addition, "the screen is the whole-screen layer (ScreenLayers.OpenFull), opened with the page over the play screen (the menu's strip) closed, and closed again on leaving; " +
                                               "the original drew on its two video pages and left the screen standing until the view was drawn again")]
        [NotOriginal(NotOriginalKind.Addition, "the original polls the buttons without pause; here once a tick")]
        [NotOriginal(NotOriginalKind.Addition, "a level's music fades in only when there is a level")]
        [PortedFrom("menzo-code2", "0x00016ed0")]
        [OriginalBug("B034", "only nine of the ten saved strips were freed on leaving", "no strips are grabbed (a slider's strip is drawn again from the background), so none is left", "src/game/ui/menu.c:317")]
        public static IEnumerable<Request> Run(GameState g, OptionsLayout l)
        {
            g.Screen.ClosePage();
            var page = g.Screen.OpenFull();
            var kept = l.Stones == null ? null : StoneBackground(g, l, page);
            var tiles = kept == null ? DrawBackground(g, l, page) : null;
            for (;;)
            {
                while (Mouse.PollButtons(g) != 0) yield return Request.Frame(1);
                int buttons;
                while ((buttons = Mouse.PollButtons(g)) == 0) yield return Request.Frame(1);
                if ((buttons & Mouse.ButtonRight) != 0) break;
                int row = g.Input.PointerRow, col = g.Input.PointerCol;
                if (col < l.ControlCol) continue;
                row -= l.FirstRow;
                if (row % l.RowStep >= l.ClickRows) continue;
                bool box = col < l.CheckBoxCols;
                switch (row / l.RowStep)
                {
                    case ClickSpeed: yield return Request.Call(DragClickSpeed(g, l, tiles, kept)); break;
                    case Floors:
                    case Ceiling:
                    case Sky:
                    case SpriteDither:
                    case StepMovement:
                        if (box) Set(g, l, row / l.RowStep, ValueOf(g, row / l.RowStep) ^ 1);
                        break;
                    case Distancing: yield return Request.Call(DragDistancing(g, l, tiles, kept)); break;
                    case Sound:
                        if (l.Volumes != null && col >= l.Volumes.Col) yield return Request.Call(DragVolume(g, l, kept, Sound));
                        else if (box || l.Volumes != null) Set(g, l, Sound, g.Options.Sound ^ 1);
                        break;
                    case Music:
                        if (l.Volumes != null && col >= l.Volumes.Col) yield return Request.Call(DragVolume(g, l, kept, Music));
                        else if (box || l.Volumes != null) Set(g, l, Music, g.Options.Music ^ 1);
                        break;
                    case Palette: yield return Request.Call(DragPalette(g, l, tiles, kept)); break;
                }
                Draw(g, l, page);
            }
            g.Screen.CloseFull();
        }

        /// <summary>The value of option <paramref name="option"/>: a line's (a switch is 0 or 1) or a volume's.</summary>
        public static int ValueOf(GameState g, int option)
        {
            switch (option)
            {
                case ClickSpeed: return g.Input.DoubleClickSpeed;
                case Floors: return g.Options.Floors;
                case Ceiling: return g.Options.Ceiling;
                case Sky: return g.SkyOption ? 1 : 0;
                case SpriteDither: return g.Options.SpriteDither;
                case Distancing: return g.Distancing;
                case Sound: return g.Options.Sound;
                case Music: return g.Options.Music;
                case Palette: return g.Options.PaletteIntensity;
                case StepMovement: return g.StepMovement ? 1 : 0;
                case SoundVolume: return g.Sound.PlayerVolume;
                case MusicVolume: return g.Music.PlayerVolume;
                default: throw new ArgumentOutOfRangeException(nameof(option));
            }
        }

        /// <summary>
        /// Option <paramref name="option"/> becomes <paramref name="value"/> (a slider's held to 0 .. its largest), with all that
        /// follows from it: the presentation takes what the view shows anew, the effects or the music go on or off, the level's
        /// music fades in again, the view's fog limit, a sample for the new sound volume, the party in its cell's middle.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/ui/menu.c", "options_screen")]
        [NotOriginal(NotOriginalKind.Addition, "a level's music fades in and the fog limit follows only when there is a level")]
        public static void Set(GameState g, OptionsLayout l, int option, int value)
        {
            var o = g.Options;
            switch (option)
            {
                case ClickSpeed: g.Input.DoubleClickSpeed = Clamp(value, l.ClickSpeedMax); break;
                case Floors: o.Floors = value; o.Version++; break;
                case Ceiling: o.Ceiling = value; o.Version++; break;
                case Sky: g.SkyOption = value != 0; o.Version++; break;
                case SpriteDither: o.SpriteDither = value; o.Version++; break;
                case Distancing:
                    g.Distancing = Clamp(value, l.DistancingMax);
                    if (g.Here != null) g.FogLimit = ViewFog.LimitFor(g.Here.Data.Header.FogRange, g.Distancing);
                    break;
                case Sound:
                    o.Sound = value;
                    SoundQueue.SetEnabled(g, value != 0);
                    break;
                case Music:
                    o.Music = value;
                    MusicPlayer.SetEnabled(g, value != 0);
                    if (value == 0 || g.Here == null) break;
                    var (group, song) = LevelEntry.PlaceMusic(g);
                    MusicPlayer.PlayFade(g, group, song, g.Music.FadeTime);
                    break;
                case Palette: o.PaletteIntensity = Clamp(value, l.PaletteMax); o.Version++; break;
                case StepMovement: if (g.StepMovement != (value != 0)) WorldClicks.ToggleStepMode(g); break;
                case SoundVolume:
                    SoundQueue.SetPlayerVolume(g, Clamp(value, 100));
                    SoundQueue.Play(g, l.Volumes.Sample);
                    break;
                case MusicVolume: MusicPlayer.SetPlayerVolume(g, Clamp(value, 100)); break;
                default: throw new ArgumentOutOfRangeException(nameof(option));
            }
        }

        /// <summary>
        /// The background on <paramref name="page"/>: stone tiles over the whole screen, each a fill picture drawn from the
        /// game's random numbers, then the top and bottom edges, the left and right edges (each from the random numbers)
        /// and the four corners; the sliders' frames and their low and high words; then the lines (<see cref="Draw"/>).
        /// The random numbers go as the original's (a fill tile each, then two edge tiles per step). Returns the tiles drawn
        /// in each place (row after row): first the fill tiles, then the edge or corner tile drawn over them (-1 where
        /// none), from which a slider's strip is drawn again.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/ui/menu.c", "options_draw_background")]
        [NotOriginal(NotOriginalKind.Addition, "the strips behind the sliders are not grabbed (gfx_grab_sprite): the tiles drawn in each place are kept to draw a strip again; the page is not flipped")]
        public static int[] DrawBackground(GameState g, OptionsLayout l, IndexedCanvas page)
        {
            var art = g.Art;
            var random = g.Random;
            var tiles = new int[2 * GridRows * GridCols];
            for (int k = GridRows * GridCols; k < tiles.Length; k++) tiles[k] = -1;
            const int bottom = ScreenLayers.Height - TileRows, right = ScreenLayers.Width - TileCols;
            for (int row = 0; row < ScreenLayers.Height; row += TileRows)
                for (int col = 0; col < ScreenLayers.Width; col += TileCols) Tile(page, art, l, tiles, Four(random), row, col);
            for (int col = TileCols; col < right; col += TileCols)
            {
                Tile(page, art, l, tiles, Two(random) + 9, 0, col, true);
                Tile(page, art, l, tiles, Two(random) + 5, bottom, col, true);
            }
            for (int row = TileRows; row < bottom; row += TileRows)
            {
                Tile(page, art, l, tiles, Two(random) + 0xc, row, 0, true);
                Tile(page, art, l, tiles, Two(random) + 0xe, row, right, true);
            }
            Tile(page, art, l, tiles, 8, 0, 0, true);
            Tile(page, art, l, tiles, 0xb, 0, right, true);
            Tile(page, art, l, tiles, 4, bottom, 0, true);
            Tile(page, art, l, tiles, 7, bottom, right, true);
            for (int k = 0; k < SliderLines.Length; k++) SliderFrame(g, l, page, k);
            Draw(g, l, page);
            return tiles;
        }

        /// <summary>
        /// The ten lines on <paramref name="page"/>: each label, then its control: a slider's handle at rest at its value
        /// (the double-click speed and the palette's intensity a step of columns per value, the distancing one column),
        /// a check box off or on.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/ui/menu.c", "options_draw")]
        public static void Draw(GameState g, OptionsLayout l, IndexedCanvas page)
        {
            var art = g.Art;
            var font = art?.Font(l.Font);
            var o = g.Options;
            for (int line = 0; line < Lines; line++)
            {
                if (font != null && line < l.Labels.Length) page.Text(font, g.Phrase(l.Labels[line]), l.LabelCol, l.LabelRow + line * l.RowStep);
                int row = l.FirstRow + line * l.RowStep;
                switch (line)
                {
                    case ClickSpeed: Control(page, art, l, Handle, row, l.ControlCol + g.Input.DoubleClickSpeed * l.SliderStep); break;
                    case Floors: Control(page, art, l, o.Floors + Off, row, l.ControlCol); break;
                    case Ceiling: Control(page, art, l, o.Ceiling + Off, row, l.ControlCol); break;
                    case Sky: Control(page, art, l, (g.SkyOption ? 1 : 0) + Off, row, l.ControlCol); break;
                    case SpriteDither: Control(page, art, l, o.SpriteDither + Off, row, l.ControlCol); break;
                    case Distancing: Control(page, art, l, Handle, row, l.ControlCol + g.Distancing); break;
                    case Sound:
                        Control(page, art, l, o.Sound + Off, row, l.ControlCol);
                        if (l.Volumes != null) Control(page, art, l, Handle, row, l.Volumes.Col + g.Sound.PlayerVolume);
                        break;
                    case Music:
                        Control(page, art, l, o.Music + Off, row, l.ControlCol);
                        if (l.Volumes != null) Control(page, art, l, Handle, row, l.Volumes.Col + g.Music.PlayerVolume);
                        break;
                    case Palette: Control(page, art, l, Handle, row, l.ControlCol + o.PaletteIntensity * l.SliderStep); break;
                    case StepMovement: Control(page, art, l, (g.StepMovement ? 1 : 0) + Off, row, l.ControlCol); break;
                }
            }
            g.Screen.Version++;
        }

        /// <summary>
        /// Drags the double-click speed's slider while a button is held: the value is (pointer column - zero column) / step,
        /// held to 0 .. its largest; each change is the new speed, and its strip is drawn again with the dragged handle.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/ui/menu.c", "options_drag_click_speed")]
        [NotOriginal(NotOriginalKind.Addition, "the strip is drawn again from the background's tiles, frame and words instead of the grabbed strip being put back")]
        public static IEnumerable<Request> DragClickSpeed(GameState g, OptionsLayout l, int[] tiles, IndexedCanvas kept = null)
        {
            while (Mouse.PollButtons(g) != 0)
            {
                int value = Clamp((g.Input.PointerCol - l.SliderZeroCol) / l.SliderStep, l.ClickSpeedMax);
                if (value != g.Input.DoubleClickSpeed)
                {
                    g.Input.DoubleClickSpeed = value;
                    Dragged(g, l, tiles, kept, ClickSpeed, value * l.SliderStep);
                }
                yield return Request.Frame(1);
            }
        }

        /// <summary>
        /// Drags the palette intensity's slider while a button is held, as the double-click speed's: each change is the new
        /// intensity, which the presentation takes at once (<see cref="GameOptions.Version"/>).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/ui/menu.c", "options_drag_palette")]
        [NotOriginal(NotOriginalKind.Addition, "the strip is drawn again from the background's tiles, frame and words instead of the grabbed strip being put back; " +
                                               "the palette loaded and set (pal_load, gfx_set_palette) is the presentation's, which takes the intensity per change of GameOptions.Version")]
        public static IEnumerable<Request> DragPalette(GameState g, OptionsLayout l, int[] tiles, IndexedCanvas kept = null)
        {
            while (Mouse.PollButtons(g) != 0)
            {
                int value = Clamp((g.Input.PointerCol - l.SliderZeroCol) / l.SliderStep, l.PaletteMax);
                if (value != g.Options.PaletteIntensity)
                {
                    Set(g, l, Palette, value);
                    Dragged(g, l, tiles, kept, Palette, value * l.SliderStep);
                }
                yield return Request.Frame(1);
            }
        }

        /// <summary>
        /// Drags the distancing's slider while a button is held (one column per value, held to 0 .. its largest); when the
        /// button is let go, the view's fog limit follows from the level's fog range and the new distancing
        /// (<see cref="ViewFog.LimitFor"/>).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/ui/menu.c", "options_drag_distancing")]
        [NotOriginal(NotOriginalKind.Addition, "the strip is drawn again from the background's tiles, frame and words instead of the grabbed strip being put back")]
        [NotOriginal(NotOriginalKind.Addition, "without a level the fog limit stays; the original always has one")]
        public static IEnumerable<Request> DragDistancing(GameState g, OptionsLayout l, int[] tiles, IndexedCanvas kept = null)
        {
            while (Mouse.PollButtons(g) != 0)
            {
                int value = Clamp(g.Input.PointerCol - l.SliderZeroCol, l.DistancingMax);
                if (value != g.Distancing)
                {
                    g.Distancing = value;
                    Dragged(g, l, tiles, kept, Distancing, value);
                }
                yield return Request.Frame(1);
            }
            Set(g, l, Distancing, g.Distancing);
        }

        /// <summary>
        /// Drags the volume of <paramref name="line"/> (<see cref="Sound"/> or <see cref="Music"/>) while a button is held, one
        /// column per value: each new value counts at once, and the sound's plays a sample.
        /// </summary>
        [PortedFrom("menzo-code2", "0x00016bcc, 0x00016cc8")]
        static IEnumerable<Request> DragVolume(GameState g, OptionsLayout l, IndexedCanvas kept, int line)
        {
            bool sound = line == Sound;
            while (Mouse.PollButtons(g) != 0)
            {
                int value = Clamp(g.Input.PointerCol - l.Volumes.ZeroCol, 100);
                if (value != (sound ? g.Sound.PlayerVolume : g.Music.PlayerVolume))
                {
                    Dragged(g, l, null, kept, line, l.Volumes.Col - l.ControlCol + value);
                    Set(g, l, sound ? SoundVolume : MusicVolume, value);
                }
                yield return Request.Frame(1);
            }
        }

        static int Clamp(int value, int max) => value < 0 ? 0 : value > max ? max : value;

        // A slider's strip drawn again and its dragged handle at `offset` columns past the controls' column.
        static void Dragged(GameState g, OptionsLayout l, int[] tiles, IndexedCanvas kept, int line, int offset)
        {
            if (!g.Screen.FullOpen) return;
            var page = g.Screen.Full;
            if (kept == null) Strip(g, l, page, tiles, line);
            else page.CopyRegion(kept, new ScreenBox(l.ControlCol, l.FirstRow + line * l.RowStep, l.StripCols, l.StripRows));
            if (line == Sound || line == Music) Control(page, g.Art, l, (line == Sound ? g.Options.Sound : g.Options.Music) + Off, l.FirstRow + line * l.RowStep, l.ControlCol);
            Control(page, g.Art, l, HandleDragged, l.FirstRow + line * l.RowStep, l.ControlCol + offset);
            g.Screen.Version++;
        }

        // The strip behind line `line`'s slider drawn again as the background left it (gfx_image_blit of the grabbed strip):
        // the tiles kept by DrawBackground clipped to the strip (in each place the fill tile, then the edge or corner tile
        // over it), then the slider's frame and words.
        static void Strip(GameState g, OptionsLayout l, IndexedCanvas page, int[] tiles, int line)
        {
            int row = l.FirstRow + line * l.RowStep, col = l.ControlCol;
            page.Erase(col, row, l.StripCols, l.StripRows);
            var art = g.Art;
            if (tiles != null && art != null && art.HudBase >= 0)
            {
                var clip = new ScreenBox(col, row, l.StripCols, l.StripRows);
                int lastRow = Math.Min(GridRows - 1, (row + l.StripRows - 1) / TileRows), lastCol = Math.Min(GridCols - 1, (col + l.StripCols - 1) / TileCols);
                for (int r = Math.Max(0, row / TileRows); r <= lastRow; r++)
                    for (int c = Math.Max(0, col / TileCols); c <= lastCol; c++)
                        for (int layer = 0; layer < 2; layer++)
                        {
                            int sprite = tiles[layer * GridRows * GridCols + r * GridCols + c];
                            if (sprite >= 0) page.Draw(art.Sprite(0, art.HudBase + l.Tiles, sprite), c * TileCols, r * TileRows, clip: clip);
                        }
            }
            int slider = Array.IndexOf(SliderLines, line);
            if (slider >= 0) SliderFrame(g, l, page, slider);
        }

        // Another game's background: its stone tiles over the whole screen, the sliders' frames, the pictures at their ends; the
        // page as it is before the lines come, from which a slider's strip is put back (the original grabs the strips).
        [PortedFrom("menzo-code2", "0x00016800")]
        static IndexedCanvas StoneBackground(GameState g, OptionsLayout l, IndexedCanvas page)
        {
            l.Stones.Cover(page, g.Art, g.Random, 0, 0, ScreenLayers.Height - TileRows, ScreenLayers.Width - TileCols, TileCols);
            for (int k = 0; k < SliderLines.Length; k++) SliderFrame(g, l, page, k);
            if (l.Volumes != null)
                foreach (int line in new[] { Sound, Music })
                {
                    Frame(page, l, l.FirstRow + line * l.RowStep, l.Volumes.Col, l.Volumes.FrameCols);
                    Ends(g, l, page, line, l.Volumes.MinCol, l.Volumes.MaxCol);
                }
            var kept = new IndexedCanvas(page.Width, page.Height);
            kept.CopyFrom(page);
            Draw(g, l, page);
            return kept;
        }

        // The pictures at the ends of `line`'s slider.
        static void Ends(GameState g, OptionsLayout l, IndexedCanvas page, int line, int minCol, int maxCol)
        {
            const int down = 5;
            if (g.Art == null || g.Art.HudBase < 0) return;
            int row = l.FirstRow + line * l.RowStep + down;
            page.Draw(g.Art.Sprite(0, g.Art.HudBase + l.EndPictures, 0), minCol, row);
            page.Draw(g.Art.Sprite(0, g.Art.HudBase + l.EndPictures, 1), maxCol, row);
        }

        static void Frame(IndexedCanvas page, OptionsLayout l, int row, int col, int cols)
        {
            int rows = l.FrameRows;
            if (cols <= 0 || rows <= 0) return;
            page.Rect(col, row, cols, 1, l.FrameColour);
            page.Rect(col, row + rows - 1, cols, 1, l.FrameColour);
            page.Rect(col, row, 1, rows, l.FrameColour);
            page.Rect(col + cols - 1, row, 1, rows, l.FrameColour);
        }

        // Slider `slider`'s frame round its track (gfx_draw_frame: two rows and two columns of the colour) and its low and
        // high words on its label row (text_draw_at, text_draw_right).
        static void SliderFrame(GameState g, OptionsLayout l, IndexedCanvas page, int slider)
        {
            int line = SliderLines[slider];
            Frame(page, l, l.FirstRow + line * l.RowStep, l.ControlCol, slider < l.FrameCols.Length ? l.FrameCols[slider] : 0);
            if (l.EndPictures >= 0)
            {
                Ends(g, l, page, line, l.MinCol, l.MaxRightCols[slider]);
                return;
            }
            var font = g.Art?.Font(l.Font);
            if (font == null) return;
            int wordRow = l.LabelRow + line * l.RowStep;
            page.Text(font, l.Min, l.MinCol, wordRow);
            if (slider < l.MaxRightCols.Length) page.Text(font, l.Max, l.MaxRightCols[slider] - TextWrap.Measure(font, l.Max), wordRow);
        }

        static int Two(OriginalRandom random) => (int)((uint)random.Next() * 2 >> 15);

        static int Four(OriginalRandom random) => (int)((uint)random.Next() * 4 >> 15);

        // gfx_draw_res(sprite, row, col, HUD base + Tiles, 0), the tile kept for its place: a fill tile, or an edge or corner tile over it.
        static void Tile(IndexedCanvas page, ScreenArt art, OptionsLayout l, int[] tiles, int sprite, int row, int col, bool edge = false)
        {
            tiles[(edge ? GridRows * GridCols : 0) + row / TileRows * GridCols + col / TileCols] = sprite;
            if (art == null || art.HudBase < 0) return;
            page.Draw(art.Sprite(0, art.HudBase + l.Tiles, sprite), col, row);
        }

        // gfx_draw_res(picture, row, col, HUD base + Controls, 0)
        static void Control(IndexedCanvas page, ScreenArt art, OptionsLayout l, int picture, int row, int col)
        {
            if (art == null || art.HudBase < 0) return;
            page.Draw(art.Sprite(0, art.HudBase + l.Controls, picture), col, row);
        }
    }
}
