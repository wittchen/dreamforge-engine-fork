// SPDX-License-Identifier: GPL-3.0-only
// The colours the pictures of the screens (RES0, RES1, RES2, RES7) are exported in (docs/hd-textures.md): an HD file is
// drawn with its own colours, so its original must have those of the screen that shows it.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    /// <summary>
    /// Pictures of a screen that brings its own colours: <see cref="Count"/> entries of RES file <see cref="Group"/> from
    /// <see cref="First"/> on, counted from the screens' first picture (ScreenArt.HudBase) if <see cref="PastHudBase"/>, in
    /// COLORS entry <see cref="Palette"/>, or in the colours of the film <see cref="Film"/> (a DFA file) when it names one.
    /// </summary>
    public sealed class ScreenPictures
    {
        public int Group, First, Count = 1, Palette;
        public bool PastHudBase;
        public string Film;
    }

    public sealed class HdScreenArt
    {
        readonly GameProfile profile;
        readonly ColorsFile colors;
        readonly Func<string, byte[]> read;
        readonly int hudBase;
        readonly List<ScreenPictures> screens;
        readonly Dictionary<string, Palette> films = new Dictionary<string, Palette>();

        /// <summary><paramref name="read"/> gives a file of the game by its name (INIT, a film).</summary>
        public HdScreenArt(GameProfile profile, ColorsFile colors, Func<string, byte[]> read)
        {
            this.profile = profile;
            this.colors = colors;
            this.read = read;
            hudBase = profile.World != null ? Decals.TextureBase(read("INIT"), profile.World.HudEntry) : -1;
            screens = Screens(profile.World).Where(s => !s.PastHudBase || hudBase >= 0).ToList();
        }

        /// <summary>The colours of entry <paramref name="entry"/> of RES file <paramref name="group"/>.</summary>
        public Palette Colours(int group, int entry)
        {
            string film = Screen(group, entry)?.Film;
            return film != null && Film(film) is Palette own ? own : colors.Get(PaletteSet(group, entry));
        }

        /// <summary>
        /// The COLORS entry the game shows a picture in: the screen's that brings its own; else the play screen's
        /// (<see cref="HdFrameArt.PaletteSet"/>), in which M and P also have whatever lies over it (menu, options, save games,
        /// automap, pointer). A picture shown in several has one file, for a screen's HD picture is found by its entry alone
        /// (Runtime HdArt.Get), in the colours it is shown in most.
        /// </summary>
        public int PaletteSet(int group, int entry)
        {
            if (Screen(group, entry) is ScreenPictures s) return s.Palette;
            var world = profile.World;
            int play = HdFrameArt.PaletteSet(profile.Screen, world?.Numbers, world?.Spells, hudBase, group, entry);
            return play >= 0 ? play : Math.Max(0, world?.Numbers?.WallSetPalette ?? 0);
        }

        ScreenPictures Screen(int group, int entry) => screens.FirstOrDefault(s =>
        {
            int at = entry - s.First - (s.PastHudBase ? hudBase : 0);
            return group == s.Group && at >= 0 && at < s.Count;
        });

        // The screens by their own layouts, then what the game adds (WorldRules.ScreenPictures).
        static IEnumerable<ScreenPictures> Screens(WorldRules world)
        {
            if (world == null) yield break;
            ScreenPictures Hud(int first, int count, int palette) => new ScreenPictures { First = first, Count = count, Palette = palette, PastHudBase = true };

            var t = world.Title;
            if (t != null)
            {
                for (int k = 0, palette = t.FilmPalette; k < t.CardAt.Length; k++)
                {
                    if (t.CardPalette[k] >= 0) palette = t.CardPalette[k];      // TitleScreen.PlayIntro
                    yield return Hud(t.Card + k, 1, palette);
                }
                yield return Hud(t.Background, 1, t.TitlePalette);
                if (t.LogoStart.Length > 0)
                {
                    yield return Hud(t.Logo, t.LogoStart.Length, t.TitlePalette);
                    yield return Hud(t.Highlight, t.Items.Length, t.TitlePalette);
                }
            }
            var book = world.Spells?.Book;
            if (book != null)
            {
                const int halves = 2;
                yield return Hud(book.PriestPicture, halves, book.PriestPalette);
                yield return Hud(book.MagePicture, halves, book.MagePalette);
                yield return Hud(book.Buttons + SpellBooks.Priest, 1, book.PriestPalette);
                yield return Hud(book.MageButtons != -1 ? book.MageButtons : book.Buttons + SpellBooks.Mage, 1, book.MagePalette);
            }
            var creation = world.Creation;
            if (creation != null) yield return new ScreenPictures { Group = creation.Group, Count = int.MaxValue, Palette = creation.Palette };
            foreach (var own in world.ScreenPictures ?? Array.Empty<ScreenPictures>()) yield return own;
        }

        // The colours the first pictures of a film bring; null: the game copy has no such film, or it brings none.
        Palette Film(string name)
        {
            if (films.TryGetValue(name, out var known)) return known;
            Palette own = null;
            try
            {
                using (var film = DfaFile.Open(new MemoryStream(read(name), false), name))
                {
                    while (film.PaletteVersion == 0 && film.Next()) { }
                    if (film.PaletteVersion > 0) own = new Palette(Array.ConvertAll(film.Palette, ColorsFile.Scale6To8));
                }
            }
            catch (IOException) { }
            catch (InvalidDataException) { }
            return films[name] = own;
        }
    }
}
