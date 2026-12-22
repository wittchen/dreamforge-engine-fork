// SPDX-License-Identifier: GPL-3.0-only
// Menzoberranzan: the world map, which nine levels lead to.
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public static class MenzoWorldMap
    {
        /// <summary>The screen on show while the map is.</summary>
        public const int ScreenWorldMap = 5;
        /// <summary>The map's picture: this entry of RES0 (INIT entry 2 names it), in this palette of COLORS.</summary>
        public const int PictureEntry = 174, Palette = 0x19;

        /// <summary>A place on the map: its rectangle (ends excluded), where a click on it leads, and what it takes to go there.</summary>
        readonly struct Place
        {
            public readonly ScreenBox Box;
            public readonly int Level, Col, Row, Angle, Flag, Item, Items;

            /// <summary>Open once quest flag <paramref name="flag"/> is set (-1: always) and while the party has <paramref name="items"/> of <paramref name="item"/>.</summary>
            public Place(ScreenBox box, int level, int col, int row, int angle, int flag = -1, int item = -1, int items = 0)
            {
                Box = box;
                Level = level;
                Col = col;
                Row = row;
                Angle = angle;
                Flag = flag;
                Item = item;
                Items = items;
            }

            public bool Open(GameState g) => (Flag < 0 || g.TestQuestFlag(Flag) != 0) && (Items == 0 || PartyInventory.CountItem(g, Item) >= Items);
        }

        /// <summary>The item that opens the eighth place, which starts a film instead of a journey, and the film.</summary>
        const int StoryItem = 0x13e, StoryFilm = 8;

        // In the order they are tried.
        [PortedFrom("menzo-code2", "0x00067044, 0x0001e780, 0x00029970")]
        static readonly Place[] Places =
        {
            new Place(new ScreenBox(131, 0, 26, 70), 44, 21, 23, 90),
            new Place(new ScreenBox(244, 31, 55, 60), 53, 1, 28, 270, flag: 0x46),
            new Place(new ScreenBox(20, 52, 53, 44), 54, 1, 1, 270, flag: 0x46),
            new Place(new ScreenBox(16, 136, 33, 47), 45, 12, 2, 90),
            new Place(new ScreenBox(0, 198, 29, 86), 49, 20, 50, 180, item: 0x5a, items: 4),
            new Place(new ScreenBox(161, 138, 56, 62), 43, 22, 6, 90),
            new Place(new ScreenBox(95, 263, 41, 68), 46, 3, 10, 270),
            new Place(new ScreenBox(232, 210, 59, 85), 47, 2, 1, 270, item: StoryItem, items: 1),
            new Place(new ScreenBox(278, 355, 41, 44), 40, 13, 1, 270),
            new Place(new ScreenBox(162, 229, 41, 87), 47, 2, 1, 270),
        };

        static bool PlaceAt(GameState g, int screenCol, int screenRow, out Place place)
        {
            foreach (var p in Places)
                if (p.Box.Contains(screenCol, screenRow) && p.Open(g)) { place = p; return true; }
            place = default;
            return false;
        }

        /// <summary>Shows the map until the player clicks a place that is open, then takes the party there. There is no other way out, as in the original.</summary>
        [PortedFrom("menzo-code2", "0x0001eb90, 0x0001e7dc")]
        [NotOriginal(NotOriginalKind.Addition, "the fades are the presentation's (GameState.PaletteFadesOut, PaletteFadesIn), each waiting SpellBookScreen.FadeTicks; " +
                                               "a click counts as the button goes down, as on the other whole screens")]
        [NotOriginal(NotOriginalKind.Placeholder, "the name of the place under the pointer is not shown")]
        public static IEnumerable<Request> Run(GameState g)
        {
            WorldClicks.Flush(g);
            g.UiScreen = ScreenWorldMap;
            g.PaletteFadesOut++;
            yield return Request.Frame(SpellBookScreen.FadeTicks);
            g.ScreenPalette = Palette;
            g.ScreenPaletteDimmed = false;
            Draw(g);
            g.PaletteFadesIn++;
            yield return Request.Frame(SpellBookScreen.FadeTicks);
            for (;;)
            {
                while (Mouse.PollButtons(g) != 0) yield return Request.Frame(1);
                while ((Mouse.PollButtons(g) & Mouse.ButtonLeft) == 0) yield return Request.Frame(1);
                if (!PlaceAt(g, g.Input.PointerCol, g.Input.PointerRow, out var place)) continue;
                if (place.Item != StoryItem)
                {
                    yield return Request.Call(Travel(g, place));
                    yield break;
                }
                yield return Request.Call(StoryPlace(g));
            }
        }

        static void Draw(GameState g)
        {
            var sheet = g.Art?.Sheet(0, PictureEntry);
            var page = g.Screen.OpenFull();
            if (sheet != null) page.Draw(Picture.Of(sheet, 0, "RES0", PictureEntry), 0, 0);
            g.Screen.Version++;
        }

        /// <summary>The place with the film: the item that opens it is gone after it, and the map shows again with the music of before.</summary>
        [PortedFrom("menzo-code2", "0x0001e974")]
        static IEnumerable<Request> StoryPlace(GameState g)
        {
            int group = g.Music.Group, song = g.Music.Song;
            yield return Request.Call(MenzoStory.Play(g, StoryFilm));
            PartyInventory.RemoveItem(g, StoryItem);
            yield return Request.Call(Conversation.Start(g, MenzoConversations.OnTheMap));
            if (g.PaletteFadesOut == g.PaletteFadesIn) yield return Request.Call(MenzoStory.FadeOut(g));
            g.UiScreen = ScreenWorldMap;
            g.ScreenPalette = Palette;
            g.ScreenPaletteDimmed = false;
            Draw(g);
            yield return Request.Call(MenzoStory.MusicBack(g, group, song));
            g.PaletteFadesIn = g.PaletteFadesOut;
            yield return Request.Frame(SpellBookScreen.FadeTicks);
        }

        /// <summary>The party stands in the middle of the place's cell in its level; neither the rules on leaving nor those on arriving run.</summary>
        [PortedFrom("menzo-code2", "0x0001e974")]
        static IEnumerable<Request> Travel(GameState g, Place place)
        {
            g.PaletteFadesOut++;
            yield return Request.Frame(SpellBookScreen.FadeTicks);
            g.PartyX = place.Col << 16 | PartyMotion.CellCentre;
            g.PartyY = place.Row << 16 | PartyMotion.CellCentre;
            g.SetFacing(place.Angle);
            var hooks = g.Story as MenzoHooks;
            if (hooks != null) hooks.FromWorldMap = true;
            g.Level = g.Numbers.WorldMapLevel;      // so a way back into the level the party came from enters it anew
            yield return Request.Call(LevelEntry.Enter(g, place.Level));
            if (hooks != null) hooks.FromWorldMap = false;
            PartyMotion.ForgetCell(g);
            g.WorldMapPending = false;
            g.Screen.CloseFull();
            g.ScreenPalette = SpellBookScreen.NoPalette;
            WorldClicks.Flush(g);
            g.UiScreen = WorldClicks.ScreenView;
            g.PaletteFadesIn++;
        }
    }
}
