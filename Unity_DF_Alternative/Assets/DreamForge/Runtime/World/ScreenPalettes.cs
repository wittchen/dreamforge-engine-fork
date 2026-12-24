// SPDX-License-Identifier: GPL-3.0-only
// The palette a whole screen of the simulation is shown in, a film's own palette among them, and the palette's fades between
// screens (GameState.ScreenPalette, ScreenPaletteDimmed, FilmPalette, PaletteFadesOut, PaletteFadesIn) and the option "Palette Intensity" on every palette the game is
// shown in (GameOptions.PaletteIntensity): the presentation's half that needs no Unity. ScreenOverlay draws with them, and
// LevelLoader, GameFrame, PartyPanel, PortraitEffects and MouseControls brighten with them; dotnet/DreamForge.Tests checks them.
using System;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Simulation;

namespace DreamForge.World
{
    public static class ScreenPalettes
    {
        /// <summary>
        /// The palette of the whole-screen layer: COLORS entry <paramref name="screenPalette"/> (of <paramref name="count"/>,
        /// read by <paramref name="get"/>) when a screen brings its own (a spell book screen), brightened by the palette's
        /// intensity <paramref name="intensity"/> (<see cref="Brightened"/>), then dimmed while <paramref name="dimmed"/>
        /// (<see cref="Dimmed"/>), the original's order (pal_load brightens, then the screen dims: menu.c
        /// spellbook_palette_dim, book.c); else <paramref name="paletteSet"/>, the level's palette set as the caller shows it.
        /// </summary>
        public static Palette ForFull(int count, Func<int, Palette> get, Palette paletteSet, int screenPalette, bool dimmed, int intensity = 0)
        {
            if (screenPalette < 0 || screenPalette >= count) return paletteSet;
            var p = Brightened(get(screenPalette), intensity);
            return dimmed ? Dimmed(p) : p;
        }

        /// <summary>
        /// The colours the HD files of the whole-screen layer are taken from to the palette it is shown in
        /// (<see cref="ForFull(int, Func{int, Palette}, Palette, int, bool, int)"/>): that palette neither brightened nor dimmed,
        /// <paramref name="paletteSet"/> being the level's palette set as COLORS holds it. Null when the screen is shown so
        /// anyway: the files keep their colours.
        /// </summary>
        public static Palette OfFiles(int count, Func<int, Palette> get, Palette paletteSet, int screenPalette, bool dimmed, int intensity) =>
            dimmed || intensity > 0 ? ForFull(count, get, paletteSet, screenPalette, false) : null;

        /// <summary>
        /// The palette of the whole-screen layer while a film runs: <paramref name="filmSix"/> (<see cref="AnmFile.PaletteBytes"/>
        /// bytes, 6 bits per component, GameState.FilmPalette) made 8 bits, without the palette's intensity and without
        /// dimming (Thomas, 21.12.2026: "Palette Intensity" in a film "Nein, wie im Original"); without one (null) the
        /// palette <see cref="ForFull(int, Func{int, Palette}, Palette, int, bool, int)"/> gives.
        /// </summary>
        public static Palette ForFull(int count, Func<int, Palette> get, Palette paletteSet, int screenPalette, bool dimmed, int intensity, byte[] filmSix)
        {
            // ==== Stage "films and credits", area 3: the film's palette (begin) ====
            if (filmSix != null)
            {
                if (filmSix.Length != AnmFile.PaletteBytes)
                    throw new ArgumentException($"a film's palette is {AnmFile.PaletteBytes} bytes, not {filmSix.Length}", nameof(filmSix));
                var rgb = new byte[Palette.Colours * 3];
                for (int i = 0; i < rgb.Length; i++) rgb[i] = ColorsFile.Scale6To8(filmSix[i]);   // v * 255 / 63, as COLORS' entries
                return new Palette(rgb);
            }
            // ==== Stage "films and credits", area 3: the film's palette (end) ====
            return ForFull(count, get, paletteSet, screenPalette, dimmed, intensity);
        }

        /// <summary>
        /// <paramref name="palette"/> (8 bits per component, made from COLORS' 6-bit values by ColorsFile.Scale6To8) with
        /// the palette's intensity <paramref name="level"/> (GameOptions.PaletteIntensity) on its 6-bit values
        /// (ColorsFile.ApplyBrightness, pal_apply_brightness), made 8 bits again; the same palette when the level leaves it
        /// alone. Every palette load of the original applies it (pal_load), so every palette the game is shown in goes
        /// through here; HD pictures follow it when they are drawn.
        /// </summary>
        public static Palette Brightened(Palette palette, int level)
        {
            if (palette == null || level <= 0) return palette;
            var rgb = new byte[palette.Rgb.Length];
            for (int i = 0; i < rgb.Length; i++) rgb[i] = (byte)((palette.Rgb[i] * 63 + 254) / 255);   // the 6-bit value again (see Dimmed)
            ColorsFile.ApplyBrightness(rgb, level);
            for (int i = 0; i < rgb.Length; i++) rgb[i] = ColorsFile.Scale6To8(rgb[i]);
            return new Palette(rgb);
        }

        /// <summary>
        /// <paramref name="palette"/> (8 bits per component, made from COLORS' 6-bit values by ColorsFile.Scale6To8) with
        /// entries 0 to <see cref="SpellBookScreen.DimmedEntries"/> - 1 moved 6/8 towards black as the original moves them,
        /// on the 6-bit values (v = (v * DimMul) >> DimShift), then made 8 bits again; the entries above, where the texts
        /// and the pointer stand, stay.
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/gfx/palette.c", "pal_blend_toward")]
        public static Palette Dimmed(Palette palette)
        {
            var rgb = (byte[])palette.Rgb.Clone();
            for (int i = 0; i < SpellBookScreen.DimmedEntries * 3; i++)
            {
                int six = (rgb[i] * 63 + 254) / 255;   // the 6-bit value again: Scale6To8 rounds down and never maps two values onto one
                rgb[i] = ColorsFile.Scale6To8((byte)((six * SpellBookScreen.DimMul) >> SpellBookScreen.DimShift));
            }
            return new Palette(rgb);
        }
    }

    /// <summary>
    /// The screen's brightness through the palette's fades (pal_fade_out, pal_fade_in), which the state counts: each new one
    /// plays in the original's <see cref="Steps"/> steps over <see cref="SpellBookScreen.FadeTicks"/> ticks of the game's
    /// clock, a fade out from 7/8 of the brightness it starts at down to black, a fade in from 1/8 up to full. After a fade
    /// out the screen stays black until the next fade in; a fade out while black stays black.
    /// </summary>
    [PortedFrom("revenloft-re", "src/engine/gfx/palette.c", "pal_fade_out")]
    [PortedFrom("revenloft-re", "src/engine/gfx/palette.c", "pal_fade_in")]
    public sealed class PaletteFade
    {
        /// <summary>The palette loads of a fade.</summary>
        public const int Steps = 8;

        int outSeen = -1, inSeen = -1;
        bool fadingIn = true;
        double from = 1, start = double.NegativeInfinity;

        /// <summary>A new game: its counts are taken as they stand, the screen bright.</summary>
        public void Reset()
        {
            outSeen = inSeen = -1;
            fadingIn = true;
            start = double.NegativeInfinity;
        }

        /// <summary>
        /// The share of the screen's brightness (1 bright, 0 black) at <paramref name="clock"/> (the game's ticks), with
        /// <paramref name="fadesOut"/> and <paramref name="fadesIn"/> fades counted so far; a count that changed starts its
        /// fade now. When both changed since the last call (a long pause), the fade in came last, as in every sequence of
        /// the original's screens.
        /// </summary>
        [NotOriginal(NotOriginalKind.Addition, "the fade is played from the state's counts on the game's clock; when both counts changed since the frame before, the fade in is taken as the last")]
        public double Level(int fadesOut, int fadesIn, double clock)
        {
            if (outSeen < 0 || fadesOut < outSeen || fadesIn < inSeen)
            {
                Reset();
                outSeen = fadesOut;
                inSeen = fadesIn;
            }
            if (fadesIn != inSeen)
            {
                fadingIn = true;
                start = clock;
            }
            else if (fadesOut != outSeen)
            {
                from = Now(clock);
                fadingIn = false;
                start = clock;
            }
            outSeen = fadesOut;
            inSeen = fadesIn;
            return Now(clock);
        }

        double Now(double clock)
        {
            if (double.IsNegativeInfinity(start)) return 1;
            int step = (int)Math.Min(Steps, Math.Max(1, Math.Floor((clock - start) * Steps / SpellBookScreen.FadeTicks) + 1));
            return fadingIn ? (double)step / Steps : from * (Steps - step) / Steps;
        }
    }
}
