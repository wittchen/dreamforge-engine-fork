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
            s = ReadSheet(group, entry);
            if (s != null) PaintWords(group, entry, s);
            sheets[(group, entry)] = s;
            return s;
        }

        SpriteSheet ReadSheet(int group, int entry)
        {
            var res = Group(group);
            if (res == null || entry < 0 || entry >= res.Entries.Count) return null;
            try { return SpriteSheet.Decode(res.ReadEntry(res.Entries[entry])); }
            catch (Exception) { return null; }
        }

        /// <summary>Sprite <paramref name="index"/> of RES <paramref name="group"/> entry <paramref name="entry"/>, empty when missing.</summary>
        public Picture Sprite(int group, int entry, int index)
        {
            var sheet = Sheet(group, entry);
            return Picture.Of(sheet, index, HasPaintedWord(group, entry, index) ? null : "RES" + group, entry);
        }

        /// <summary>The words in the game's pictures that are painted anew in German (M and P: GermanText.Painted); null: none.</summary>
        public IReadOnlyList<PaintedWord> PaintedWords;
        // The pictures with such a word. They go without their name (Picture.Res), as the HD picture of that name has the English word.
        readonly HashSet<(int Group, int Entry, int Frame)> painted = new HashSet<(int, int, int)>();

        /// <summary>Whether a German word was painted into this picture; no HD picture may stand for it then.</summary>
        public bool HasPaintedWord(int group, int entry, int index = 0) => Sheet(group, entry) != null && painted.Contains((group, entry, index));

        void PaintWords(int group, int entry, SpriteSheet sheet)
        {
            if (PaintedWords == null) return;
            int first = group == 0 ? HudBase : 0;
            foreach (var word in PaintedWords)
            {
                if (word.Group != group || first + word.Entry != entry) continue;
                var ground = ReadSheet(group, word.CleanEntry < 0 ? entry : first + word.CleanEntry);       // as the game has it, without the words painted so far
                if (ground == null || Font(word.Letters.Font) is not { } font) continue;
                word.Paint(sheet, ground, font);
                painted.Add((group, entry, word.Frame));
            }
        }

        /// <summary>Font <paramref name="number"/> (RES0 entry <paramref name="number"/>, res_get(font, 0)); null when missing.</summary>
        public GameFont Font(int number)
        {
            if (fonts.TryGetValue(number, out var f)) return f;
            var res = Group(0);
            if (res != null && number >= 0 && number < res.Entries.Count)
            {
                try
                {
                    f = GameFont.Decode(res.ReadEntry(res.Entries[number]));
                    if (MakesUmlauts) UmlautGlyphs.AddTo(f);
                    f.Res = "RES0";
                    f.Entry = number;
                }
                catch (Exception) { f = null; }
            }
            fonts[number] = f;
            return f;
        }

        /// <summary>The German letters are put into the game's fonts as they are read (<see cref="UmlautGlyphs"/>): Menzoberranzan and Stone Prophet, in either language, as a name can hold one.</summary>
        public bool MakesUmlauts;

        /// <summary>The game's fonts have the German letters (<see cref="GameFont.Glyph"/>): the German files of Strahd's Possession are played, or they were put in (<see cref="MakesUmlauts"/>).</summary>
        public bool HasUmlauts => Font(0)?.Advance('\u008e') > 0;

        /// <summary>The program's sentences in another language, by the English ones (S: its German edition's, StrahdGerman; M and P: the engine's own, GermanText); null: English is played.</summary>
        public IReadOnlyDictionary<string, string> Phrases;

        /// <summary>Single words that stand for the game's strings of these numbers (M and P in German: GermanText.Words); null: none.</summary>
        public IReadOnlyDictionary<int, string> Words;

        /// <summary>A game that came out in English only is played in German (M and P: GermanText); its own texts are German where the player has them (<see cref="InGerman"/>).</summary>
        public bool PlaysGerman => Words != null;

        /// <summary>Whether <see cref="Text(int)"/> gives string <paramref name="number"/> in German where the voice that speaks it is English: nobody can read along by ear.</summary>
        [NotOriginal(NotOriginalKind.Addition, "the game's own texts in German; the original has them in English only")]
        public bool InGerman(int number)
        {
            Text(number);       // the strings are translated as they are read
            return Words?.ContainsKey(number) == true || Translation?.Gave(number) == true;
        }

        /// <summary>A sentence the engine's tables hold in English (<paramref name="english"/>), in the language played; as it is when there is no other.</summary>
        public string Phrase(string english) => english != null && Phrases != null && Phrases.TryGetValue(english, out string s) ? s : english;

        /// <summary>The player's German texts, for the game's strings (<see cref="Text"/>); null: they are as the file T has them.</summary>
        [NotOriginal(NotOriginalKind.Addition, "the game's own texts in German; the original has them in English only")]
        public GameTranslation Translation;

        /// <summary>String <paramref name="number"/> for a place of <paramref name="room"/> columns that cuts it off: the translation's short form where it is wider and there is one.</summary>
        [NotOriginal(NotOriginalKind.Addition, "short forms of the German spell names; the original cuts a long name off")]
        public string Text(int number, GameFont font, int room)
        {
            string text = Text(number);
            return Translation != null && font != null && font.Measure(text) > room ? Translation.ShortOf(number) ?? text : text;
        }

        /// <summary>String <paramref name="number"/> of the game's strings (res_string_get), or the word that stands for it (<see cref="Words"/>); empty when missing.</summary>
        public string Text(int number)
        {
            if (Words != null && Words.TryGetValue(number, out string word)) return word;
            if (strings == null)
            {
                try { strings = TextFile.Parse(read("T")); }
                catch (Exception) { strings = TextFile.Parse(new byte[4]); }
                if (Translation != null) strings = strings.With((n, text) => Translation.Of(GameTranslation.Strings, n, text));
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
