// SPDX-License-Identifier: GPL-3.0-only
// What one game sets; the layers below take these values as parameters (docs/architecture.md, "Layers").
using System;
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public sealed class GameProfile
    {
        /// <summary>The game's key in data-path.txt: strahd, menzo or prophet.</summary>
        public string Key;
        /// <summary>Sizes of the parts of one level in LEVELS.DAT.</summary>
        public LevelLayout Levels;
        /// <summary>How RES4 stores walls, tiles and column shapes.</summary>
        public TextureLayout Textures;
        /// <summary>Where the fields of an NPCS.DAT record sit; all three games set it.</summary>
        public NpcTypeLayout NpcTypes;
        /// <summary>Where INIT keeps sprite bases, object types and wall sets; all three games set it.</summary>
        public GameInitLayout Init;
        /// <summary>How sprites are drawn (canvas, scale, placement, views, animation); null = the engine's own drawing.</summary>
        public SpriteLayout Sprites;
        /// <summary>Where SAVE.DAT keeps its parts and a character record its fields; all three games set it.</summary>
        public SaveLayout Saves;
        /// <summary>Where T keeps the names of character fields, and which RES1 entry is a portrait; all three games set it.</summary>
        public CharacterTextLayout Text;
        /// <summary>The play screen: frame pictures, palette sets, portrait boxes, party strip, cursors; null = the engine's default layout.</summary>
        public PlayScreenLayout Screen;
        /// <summary>
        /// Which way the game counts its facing angle (saves, exits, compass, step mode; <see cref="Facing"/>).
        /// True: clockwise seen from above, the engine's yaw (M; inferred from its two saves, which both hold 180).
        /// False: counterclockwise, yaw = 360 - angle (S).
        /// </summary>
        public bool AnglesClockwise = true;
        /// <summary>
        /// The Steam app the original is sold as, shown by the Steam module (docs/data-setup.md, "Steam presence");
        /// null = no Steam presence for this game.
        /// </summary>
        [NotOriginal(NotOriginalKind.Addition, "app id from the Steam store; the original knows no Steam")]
        public uint? SteamAppId;
        /// <summary>How the 3D view is projected and drawn; null = the engine's own view (<see cref="ViewLayout"/>). All three games set it.</summary>
        public ViewLayout View;
        /// <summary>The game's name in the game list.</summary>
        public string Title;
        /// <summary>
        /// The number of levels in LEVELS.DAT of the known release (docs/data-setup.md, section 3). Another count is a
        /// warning in the game list, not a reason to stop; 0 = not checked.
        /// </summary>
        public int LevelCount;
        /// <summary>
        /// The file of the original's own program in the game's installed folder (the one with CODE.2): it tells the games
        /// apart in a folder the player chooses in the first-time setup (docs/first-time-setup.md); null = any folder with
        /// CODE.2 counts.
        /// </summary>
        [NotOriginal(NotOriginalKind.Addition, "how the first-time setup tells the games' folders apart; the original knows only its own folder")]
        public string ProgramFile;
        /// <summary>
        /// The game's package of ready-made HD pictures on the fork's GitHub (docs/hd-textures.md, "Ready-made pictures"),
        /// offered on its tile in the game list; null = none.
        /// </summary>
        [NotOriginal(NotOriginalKind.Addition, "HD pictures the player can load; the original has only its own art")]
        public HdPackageInfo HdPictures;
        /// <summary>
        /// The game's package of German texts on the fork's GitHub (docs/translation.md, "The package"), offered on its tile
        /// while the program speaks German; null = none, or an edition of its own (<see cref="Edition"/>).
        /// </summary>
        [NotOriginal(NotOriginalKind.Addition, "German texts the player can load; the original has them in English only")]
        public PackageInfo GermanTexts;
        /// <summary>The game's edition in another language that the engine plays too, for the first-time setup and the game list; null = none.</summary>
        public GameEdition Edition;
        /// <summary>The key of the game from whose slots, as its own load screen shows them, a new game takes over a party (<see cref="ProgramConfig.PartySaves"/>); null = none.</summary>
        public string PartyFrom;
        /// <summary>The picture on the game's tile in the game list, read from its own files; null = a grey tile.</summary>
        public ScreenPicture TitlePicture;
        /// <summary>
        /// Makes the app icon of a macOS player build (Editor/PlayerBuild.cs) as an ICNS file from the game's own files on
        /// the building machine, so no picture of the game is kept in the repository; null = no icon. The first game of
        /// <see cref="All"/> that has one gives the app its icon.
        /// </summary>
        [NotOriginal(NotOriginalKind.Addition, "the app icon of a player build; the original is a DOS program without one")]
        public IconMaker AppIcon;
        /// <summary>The icon as an ICNS file; null and an <paramref name="error"/> when the game's files can't give it. Never throws.</summary>
        public delegate byte[] IconMaker(out string error);
        /// <summary>The tables a click in the view reads (switch areas, keyholes, sounds, messages); null = no game state yet.</summary>
        public ClickTables Clicks;
        /// <summary>The world runs on the simulation: its main loop and the game's own rules (<see cref="GameWorld"/>); all three games set it.</summary>
        public WorldRules World;

        static GameProfile[] all;

        /// <summary>Every game the engine knows, in the order of the game list. <see cref="ForKey"/> looks here.</summary>
        [NotOriginal(NotOriginalKind.Addition, "one engine program with a game list; the original starts each game with its own program")]
        public static IReadOnlyList<GameProfile> All =>
            all ??= new[] { StrahdsPossession.Profile, Menzoberranzan.Profile, StoneProphet.Profile };

        /// <summary>
        /// The game a new scene component starts with and the example on the game list's help line: Strahd, the first in the list.
        /// </summary>
        [NotOriginal(NotOriginalKind.Addition, "one engine program with a game list; the original starts each game with its own program")]
        public static GameProfile Default => StrahdsPossession.Profile;

        /// <summary>The command-line option that picks the game in a player build: <c>-game strahd</c>.</summary>
        public const string GameOption = "-game";

        /// <summary>The command-line options of a start somewhere else than the save: <c>-level 9 -cell 22,66</c> (level number, cell column and row).</summary>
        public const string LevelOption = "-level", CellOption = "-cell";

        /// <summary>The command-line option of the facing for a start given with <see cref="LevelOption"/>: <c>-facing 270</c> (the game's angle in degrees).</summary>
        public const string FacingOption = "-facing";

        /// <summary>
        /// The start given with <see cref="LevelOption"/> and <see cref="CellOption"/> on the command line: level
        /// <paramref name="level"/>, cell (<paramref name="x"/>, <paramref name="y"/>); without <see cref="CellOption"/>
        /// the cell is (-1, -1), and the engine picks one (LevelLoader: the open cell with the most open neighbours). False without <see cref="LevelOption"/>, and also with an
        /// <paramref name="error"/> when a value is missing or no number; a negative number is no value. The first
        /// occurrence counts.
        /// </summary>
        [NotOriginal(NotOriginalKind.Addition, "a start of the player build at a level and cell for the owner's checks (Thomas, 17.12.2026: Startangabe für die App); the original starts from a save")]
        public static bool StartFromArguments(string[] args, out int level, out int x, out int y, out string error)
        {
            level = -1; x = -1; y = -1; error = null;
            if (args == null) return false;
            int at = Array.FindIndex(args, a => string.Equals(a, LevelOption, StringComparison.OrdinalIgnoreCase));
            if (at < 0) return false;
            string value = at + 1 < args.Length ? args[at + 1]?.Trim() : null;
            if (!int.TryParse(value, out level) || level < 0)
            {
                level = -1;
                error = $"{LevelOption} needs a level number (0 or more)";
                return false;
            }
            int cell = Array.FindIndex(args, a => string.Equals(a, CellOption, StringComparison.OrdinalIgnoreCase));
            if (cell < 0) return true;
            var parts = (cell + 1 < args.Length ? args[cell + 1] ?? "" : "").Split(',');
            if (parts.Length != 2 || !int.TryParse(parts[0].Trim(), out x) || !int.TryParse(parts[1].Trim(), out y) || x < 0 || y < 0)
            {
                level = -1; x = -1; y = -1;
                error = $"{CellOption} needs a cell as column,row (for example 22,66)";
                return false;
            }
            return true;
        }

        /// <summary>
        /// The facing given with <see cref="FacingOption"/> on the command line: the game's angle <paramref name="facing"/>
        /// in degrees, 0 to 359 (GameState.Facing; the log's "facing" after a start). False and 0 without the option, as a
        /// start given with <see cref="LevelOption"/> faces without it; false and an <paramref name="error"/> when the value
        /// is missing or no number from 0 to 359. The first occurrence counts. A save's start keeps the save's facing.
        /// </summary>
        [NotOriginal(NotOriginalKind.Addition, "the facing of the player build's start at a level and cell, for the owner's checks (the lead, 18.12.2026: Thomas had to turn to face the figure); the original starts from a save")]
        public static bool FacingFromArguments(string[] args, out int facing, out string error)
        {
            facing = 0; error = null;
            if (args == null) return false;
            int at = Array.FindIndex(args, a => string.Equals(a, FacingOption, StringComparison.OrdinalIgnoreCase));
            if (at < 0) return false;
            string value = at + 1 < args.Length ? args[at + 1]?.Trim() : null;
            if (!int.TryParse(value, out facing) || facing < 0 || facing > 359)
            {
                facing = 0;
                error = $"{FacingOption} needs the game's angle in degrees (0 to 359)";
                return false;
            }
            return true;
        }

        /// <summary>
        /// The command-line options of the four paces nobody has seen in the running original, each in ticks of the game
        /// clock (18.2 a second): a rest's 10-minute step (<c>-rest-step 2</c>, <see cref="SpellTables.RestStepTicks"/>),
        /// the stand of each spell relearned (<c>-rest-learned 18</c>, <see cref="SpellTables.RestLearnedTicks"/>), a picture
        /// of a spell effect animation (<c>-spell-fx 3</c>, <see cref="SpellTables.FxFrameTicks"/>) and the grey spell panel
        /// after a cast (<c>-spell-busy 64</c>, <see cref="SpellPanelLayout.BusyTicks"/>).
        /// </summary>
        public const string RestStepOption = "-rest-step", RestLearnedOption = "-rest-learned", SpellFxOption = "-spell-fx", SpellBusyOption = "-spell-busy";

        /// <summary>
        /// The ticks given with <paramref name="option"/> on the command line: <paramref name="ticks"/>, 0 or more. False
        /// and 0 without the option; false and an <paramref name="error"/> when the value is missing or no number of 0 or
        /// more. The first occurrence counts.
        /// </summary>
        [NotOriginal(NotOriginalKind.Addition, "the paces of the player build given on the command line (Thomas, 18.12.2026: start again with another number at the acceptance instead of building anew); the original's are fixed")]
        public static bool TicksFromArguments(string[] args, string option, out int ticks, out string error)
        {
            ticks = 0; error = null;
            if (args == null) return false;
            int at = Array.FindIndex(args, a => string.Equals(a, option, StringComparison.OrdinalIgnoreCase));
            if (at < 0) return false;
            string value = at + 1 < args.Length ? args[at + 1]?.Trim() : null;
            if (!int.TryParse(value, out ticks) || ticks < 0)
            {
                ticks = 0;
                error = $"{option} needs ticks of the game clock (0 or more, 18.2 a second)";
                return false;
            }
            return true;
        }

        /// <summary>
        /// Sets in the game's spell tables <paramref name="tables"/> each pace given on the command line
        /// (<see cref="RestStepOption"/>, <see cref="RestLearnedOption"/>, <see cref="SpellFxOption"/>,
        /// <see cref="SpellBusyOption"/>) and returns a line for each value set. <paramref name="errors"/> gets a line for
        /// each bad value and for each pace the game has no table for; that pace keeps the game's own value. Without the
        /// options nothing changes.
        /// </summary>
        [NotOriginal(NotOriginalKind.Addition, "the paces of the player build given on the command line (Thomas, 18.12.2026: start again with another number at the acceptance instead of building anew); the original's are fixed")]
        public static List<string> SpellPaceFromArguments(string[] args, SpellTables tables, out List<string> errors)
        {
            var set = new List<string>();
            var bad = new List<string>();
            void Take(string option, string what, string field, bool has, Action<int> write)
            {
                if (!TicksFromArguments(args, option, out int ticks, out string error))
                {
                    if (error != null) bad.Add(error + "; the game's own value holds");
                    return;
                }
                if (!has)
                {
                    bad.Add($"{option}: the game has no {(tables == null ? "spell tables" : "spell panels")}");
                    return;
                }
                write(ticks);
                set.Add($"{option} {ticks}: {what} stands {ticks} ticks ({field})");
            }
            Take(RestStepOption, "each 10-minute step of a rest", "SpellTables.RestStepTicks", tables != null, v => tables.RestStepTicks = v);
            Take(RestLearnedOption, "each spell relearned in a rest", "SpellTables.RestLearnedTicks", tables != null, v => tables.RestLearnedTicks = v);
            Take(SpellFxOption, "each picture of a spell effect animation", "SpellTables.FxFrameTicks", tables != null, v => tables.FxFrameTicks = v);
            Take(SpellBusyOption, "the grey spell panel after a cast", "SpellPanelLayout.BusyTicks", tables?.Panel != null, v => tables.Panel.BusyTicks = v);
            errors = bad;
            return set;
        }

        // ==== Stage "title, menus and character creation", area 4: the cards' pace (begin) ====

        /// <summary>
        /// The command-line option of the character creation's card pace, in ticks of the game clock (18.2 a second): the
        /// stand of each picture of the cards' animations, dealing, turning, fading and sliding (<c>-card-pace 2</c>,
        /// <see cref="CreationLayout.FrameTicks"/>).
        /// </summary>
        public const string CardPaceOption = "-card-pace";

        /// <summary>
        /// Sets in the game's creation screens <paramref name="layout"/> the card pace given on the command line
        /// (<see cref="CardPaceOption"/>) and returns a line for the value set. <paramref name="errors"/> gets a line for a
        /// bad value and for a game without creation screens; the game's own pace holds then. Without the option nothing
        /// changes.
        /// </summary>
        [NotOriginal(NotOriginalKind.Addition, "the card pace of the player build given on the command line (the stage's decision, 19.12.2026, as the spell paces: start again with another number at the acceptance instead of building anew); the original showed its pictures as fast as it drew them")]
        public static List<string> CreationPaceFromArguments(string[] args, CreationLayout layout, out List<string> errors)
        {
            var set = new List<string>();
            errors = new List<string>();
            if (!TicksFromArguments(args, CardPaceOption, out int ticks, out string error))
            {
                if (error != null) errors.Add(error + "; the game's own value holds");
                return set;
            }
            if (layout == null)
            {
                errors.Add($"{CardPaceOption}: the game has no character creation screens");
                return set;
            }
            layout.FrameTicks = ticks;
            set.Add($"{CardPaceOption} {ticks}: each picture of the cards' animations stands {ticks} ticks (CreationLayout.FrameTicks)");
            return set;
        }

        // ==== Stage "title, menus and character creation", area 4: the cards' pace (end) ====

        /// <summary>The start option of the films shown instead of the intro (ProgramConfig.Films), and its word for the credits.</summary>
        public const string FilmOption = "-film", FilmCredits = "credits";

        /// <summary>
        /// The films given on the command line (<see cref="FilmOption"/>, their numbers and "credits" with commas between
        /// them); null without the option, for a bad value and for a game whose films have no names of their own
        /// (<see cref="WorldRules.FilmNames"/>), with a line in <paramref name="error"/> for the last two.
        /// </summary>
        [NotOriginal(NotOriginalKind.Addition, "any film and the credits by a start option (Thomas, 22 December 2026)")]
        public static int[] FilmsFromArguments(string[] args, WorldRules world, out string error)
        {
            error = null;
            int at = args == null ? -1 : Array.FindIndex(args, a => string.Equals(a, FilmOption, StringComparison.OrdinalIgnoreCase));
            if (at < 0) return null;
            var names = world?.FilmNames;
            int choose = names == null ? 0 : Math.Min(names.Length, world.FilmsToChoose);
            if (names == null)
            {
                error = $"{FilmOption}: this game has no films to choose";
                return null;
            }
            var films = new List<int>();
            foreach (string part in (at + 1 < args.Length ? args[at + 1] : "").Split(','))
            {
                string word = part.Trim();
                if (string.Equals(word, FilmCredits, StringComparison.OrdinalIgnoreCase)) films.Add(ProgramConfig.Credits);
                else if (int.TryParse(word, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int n) && n < choose && names[n] != null) films.Add(n);
                else
                {
                    error = $"{FilmOption} needs film numbers (0 to {choose - 1}, those the game has) or \"{FilmCredits}\", with commas between them; the intro plays";
                    return null;
                }
            }
            return films.ToArray();
        }

        // ==== Stage "sound", area "music in the simulation": the fades' time (begin) ====

        /// <summary>The start option of the music fades' time in milliseconds (WorldRules.MusicFade).</summary>
        public const string MusicFadeOption = "-music-fade";
        /// <summary>The longest fade time the option takes, in milliseconds.</summary>
        public const int LongestMusicFade = 60000;

        /// <summary>
        /// Sets in the game's world rules <paramref name="world"/> the music fades' time given on the command line
        /// (<see cref="MusicFadeOption"/>, milliseconds 0 to <see cref="LongestMusicFade"/>) and returns a line for the value
        /// set. <paramref name="errors"/> gets a line for a bad value and for a game without a world; the original's 2500 ms
        /// hold then. Without the option nothing changes.
        /// </summary>
        [NotOriginal(NotOriginalKind.Addition, "the fades' time given on the command line (Thomas, 20.12.2026: the waits for the fades as the original's, their time settable); the original's is fixed")]
        public static List<string> MusicFadeFromArguments(string[] args, WorldRules world, out List<string> errors)
        {
            var set = new List<string>();
            errors = new List<string>();
            if (args == null) return set;
            int at = Array.FindIndex(args, a => string.Equals(a, MusicFadeOption, StringComparison.OrdinalIgnoreCase));
            if (at < 0) return set;
            string value = at + 1 < args.Length ? args[at + 1]?.Trim() : null;
            if (!int.TryParse(value, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int ms) || ms > LongestMusicFade)
            {
                errors.Add($"{MusicFadeOption} needs milliseconds (0 to {LongestMusicFade}); the original's 2500 hold");
                return set;
            }
            if (world == null)
            {
                errors.Add($"{MusicFadeOption}: the game has no world of its own");
                return set;
            }
            world.MusicFade = ms;
            set.Add($"{MusicFadeOption} {ms}: every music fade takes {ms} ms, and the game waits for it (WorldRules.MusicFade)");
            return set;
        }

        // ==== Stage "sound", area "music in the simulation": the fades' time (end) ====

        /// <summary>
        /// The game key given with <see cref="GameOption"/> on the command line, normalised as <see cref="ForKey"/>
        /// takes it. Null without the option. Null and an <paramref name="error"/> when the option has no value or
        /// names no game. The first occurrence counts; every other argument is ignored, including what Steam appends
        /// after <c>%command%</c> on Linux.
        /// </summary>
        [NotOriginal(NotOriginalKind.Addition, "one engine program for all games; the original starts each game with its own program")]
        public static string KeyFromArguments(string[] args, out BothLanguages error)
        {
            error = null;
            if (args == null) return null;
            for (int i = 0; i < args.Length; i++)
            {
                if (!string.Equals(args[i], GameOption, StringComparison.OrdinalIgnoreCase)) continue;
                string value = i + 1 < args.Length ? args[i + 1]?.Trim() : null;
                if (string.IsNullOrEmpty(value) || value.StartsWith("-", StringComparison.Ordinal))
                {
                    error = new BothLanguages($"{GameOption} needs a game key (strahd, menzo or prophet)", $"{GameOption} braucht den Schlüssel eines Spiels (strahd, menzo oder prophet)");
                    return null;
                }
                try
                {
                    return ForKey(value).Key;
                }
                catch (ArgumentException e)
                {
                    error = new BothLanguages($"{GameOption}: {e.Message}", $"{GameOption}: unbekanntes Spiel '{value}'");
                    return null;
                }
            }
            return null;
        }

        public static GameProfile ForKey(string key)
        {
            string wanted = key?.Trim().ToLowerInvariant();
            foreach (var profile in All)
                if (profile.Key == wanted) return profile;
            throw new ArgumentException($"unknown game '{key}'");
        }
    }
}
