// SPDX-License-Identifier: GPL-3.0-only
// What the screens of the simulation draw from (docs/architecture.md, "Screens"): the pictures of the RES files, the
// fonts, the game's strings and the RES entries the original reads from INIT at start-up (revenloft-re src/res/gamedata.c,
// gd->res_base_hud, gd->res_base_portraits, gd->res_base_view_pics). The files are read when first needed.
using System;
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Formats;

namespace DreamForge.Simulation
{
    public sealed class ScreenArt
    {
        readonly Func<string, byte[]> read;
        readonly Dictionary<int, ResFile> groups = new Dictionary<int, ResFile>();
        readonly Dictionary<(int, int), SpriteSheet> sheets = new Dictionary<(int, int), SpriteSheet>();
        readonly Dictionary<int, GameFont> fonts = new Dictionary<int, GameFont>();
        TextFile strings;

        /// <summary>The RES0 entry the play screen's pictures count from (gd->res_base_hud).</summary>
        public int HudBase = -1;
        /// <summary>The RES1 entry of the first portrait (gd->res_base_portraits).</summary>
        public int PortraitBase = -1;
        /// <summary>The RES9 entry of the first picture shown over the 3D view (gd->res_base_view_pics).</summary>
        public int ViewPictureBase = -1;
        /// <summary>The RES1 entry the paper doll's large item pictures count from (gd->res_base_item_icons); -1: the game has none.</summary>
        public int ItemPictureBase = -1;
        /// <summary>The first of the films' captions and of the credits' lines among the game's strings; -1: the game has none.</summary>
        public int FilmTextBase = -1, CreditsTextBase = -1;
        /// <summary>The first of the captions of the character creation's voices among the game's strings; -1: the game has none.</summary>
        public int CreationTextBase = -1;
        /// <summary>How a member's portrait is picked: entries per sex and the possessed portraits' offset.</summary>
        public CharacterTextLayout Portraits = new CharacterTextLayout();
        /// <summary>The play screen: the pieces drawn over the 3D view's edges (hud_draw_view_frame).</summary>
        public PlayScreenLayout Layout;

        /// <summary><paramref name="read"/> gives a file's bytes by name (RES0 ... RES10, T); it may throw when a file is missing.</summary>
        public ScreenArt(Func<string, byte[]> read) { this.read = read; }

        /// <summary>
        /// The INIT entries of <paramref name="init"/> the screens count from: <paramref name="hud"/>,
        /// <paramref name="portraits"/>, <paramref name="viewPictures"/> (res_init_read_entry).
        /// </summary>
        [PortedFrom("revenloft-re", "src/res/gamedata.c", "res_load_game_data")]
        public void ReadBases(byte[] init, int hud, int portraits, int viewPictures)
        {
            HudBase = Decals.TextureBase(init, hud);
            PortraitBase = Decals.TextureBase(init, portraits);
            ViewPictureBase = Decals.TextureBase(init, viewPictures);
        }

        /// <summary>Entry <paramref name="entry"/> of RES file <paramref name="group"/> as a sprite sheet; null when it is missing or no picture.</summary>
        public SpriteSheet Sheet(int group, int entry)
        {
            if (sheets.TryGetValue((group, entry), out var s)) return s;
            var res = Group(group);
            if (res != null && entry >= 0 && entry < res.Entries.Count)
            {
                try { s = SpriteSheet.Decode(res.ReadEntry(res.Entries[entry])); }
                catch (Exception) { s = null; }
            }
            sheets[(group, entry)] = s;
            return s;
        }

        /// <summary>Sprite <paramref name="index"/> of RES <paramref name="group"/> entry <paramref name="entry"/>, empty when missing.</summary>
        public Picture Sprite(int group, int entry, int index) => Picture.Of(Sheet(group, entry), index, "RES" + group, entry);

        /// <summary>Font <paramref name="number"/> (RES0 entry <paramref name="number"/>, res_get(font, 0)); null when missing.</summary>
        public GameFont Font(int number)
        {
            if (fonts.TryGetValue(number, out var f)) return f;
            var res = Group(0);
            if (res != null && number >= 0 && number < res.Entries.Count)
            {
                try { f = GameFont.Decode(res.ReadEntry(res.Entries[number])); f.Res = "RES0"; f.Entry = number; }
                catch (Exception) { f = null; }
            }
            fonts[number] = f;
            return f;
        }

        /// <summary>The game's fonts have the German letters (<see cref="GameFont.Glyph"/>): the German files are played.</summary>
        public bool HasUmlauts => Font(0)?.Advance('\u008e') > 0;

        /// <summary>The sentences of the program of an edition in another language, by the English ones (S: StrahdGerman); null: the English edition.</summary>
        public IReadOnlyDictionary<string, string> Phrases;

        /// <summary>A sentence the engine's tables hold in English (<paramref name="english"/>), in the language of the files played; as it is when the edition has no other.</summary>
        public string Phrase(string english) => english != null && Phrases != null && Phrases.TryGetValue(english, out string s) ? s : english;

        /// <summary>String <paramref name="number"/> of the game's strings (res_string_get); empty when missing.</summary>
        public string Text(int number)
        {
            if (strings == null)
            {
                try { strings = TextFile.Parse(read("T")); }
                catch (Exception) { strings = TextFile.Parse(new byte[4]); }
            }
            return strings[number] ?? "";
        }

        // ==== Stage "title, menus and character creation", area 4: a palette's 6-bit values (begin) ====
        ColorsFile colours;

        /// <summary>
        /// COLORS entry <paramref name="entry"/> as the file holds it, 768 components of 6 bits (pal_load_colours into
        /// g_palette): the character creation builds its colour tables from them. Null when COLORS or the entry is missing.
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/gfx/palette.c", "pal_load_colours")]
        public byte[] PaletteSix(int entry)
        {
            try
            {
                colours ??= ColorsFile.Parse(read("COLORS"));
                return entry >= 0 && entry < colours.Count ? colours.Six(entry) : null;
            }
            catch (Exception) { return null; }
        }
        // ==== Stage "title, menus and character creation", area 4: a palette's 6-bit values (end) ====

        ResFile Group(int group)
        {
            if (groups.TryGetValue(group, out var res)) return res;
            try { res = ResFile.Parse(read("RES" + group), "RES" + group); }
            catch (Exception) { res = null; }
            groups[group] = res;
            return res;
        }
    }
}
