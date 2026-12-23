// SPDX-License-Identifier: GPL-3.0-only
// Stone Prophet's character creation: Strahd's Possession's card screens (Simulation's CharacterCreation) with a film
// before them, lines spoken at every choice, other portraits, numbers and colours, and another starting equipment.
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public static class ProphetCreation
    {
        /// <summary>The film before the cards, by the program's number.</summary>
        internal const int Film = 8;

        /// <summary>The rules of the creation: Strahd's tables, number for number, but for the starting equipment and two of the rules.</summary>
        [PortedFrom("prophet-code1", "0x000308c4, 0x00030968, 0x00030a58, 0x00030adc, 0x00030b1e, 0x00030b60, 0x00030cec, 0x00030d46, 0x00030d66, 0x00030d7a, 0x00030ebc")]
        public static readonly CreationTables Tables = MakeTables();

        static CreationTables MakeTables()
        {
            var t = StrahdCreation.Tables.With(Equipment(), StrahdCreation.Tables.RaceClass2Allowed);
            t.ExceptionalInAnyClass = true;
            t.ConstitutionLossCounts = true;
            return t;
        }

        /// <summary>The creation's pictures, texts and places: those of Strahd's cards but for the ones set here.</summary>
        [PortedFrom("prophet-code1", "0x00011c18, 0x00010a98, 0x00016134, 0x000161f8, 0x00014250, 0x000144f4, 0x00015c78")]
        [NotOriginal(NotOriginalKind.Addition, "each picture of the cards' animations stands as long as in Strahd's Possession (owner, 20 December 2026)")]
        public static readonly CreationLayout Layout = MakeLayout();

        static CreationLayout MakeLayout()
        {
            var l = StrahdCreation.Layout.Copy();
            l.Opening = PlayFilm;
            l.Voices = new CreationVoices
            {
                FirstMember = 0x28, NextMember = 0x45, Leave = 0x46, Sex = 0x29, AskRace = 0x2b, Race = 0x2c, AskClass = 0x32, Class = 0x33, SecondClass = 0x39, ThirdClass = 0x3a,
                AskAlignment = 0x3b, Alignments = new[] { 0x3c, 0x3d, 0x41, 0x3e, 0x3f, 0x40 }, AskPortrait = 0x42, Portrait = 0x43,
            };
            l.ClassBackDealsAnew = true;
            l.Palette = 2;
            l.CardFont = 1;
            l.MessageFont = 0;
            l.HighlightFrom = 0;
            l.Highlight = 0xb8;
            l.NameCursorOff = 0x1f;
            l.FadeKeeps = 5;
            l.FacesPerSex = 0x48;
            l.FaceCount = 0x90;
            l.FaceBlocked = -1;
            l.FacesOfSex = new[] { 0x35, 0x2b };
            l.MessageSex = 0x2b;
            l.MessageRace = 0x2c;
            l.MessageClass = 0x2d;
            l.MessageAlignment = 0x2e;
            l.MessagePortrait = 0x2f;
            l.MessageClickAccept = 0x30;
            l.MessageEdit = 0x31;
            l.MessageKeep = 0x32;
            l.MessageName = 0x33;
            l.TextStatLabel = 0x34;
            return l;
        }

        /// <summary>The film before the cards; Esc ends it, and without its file the cards come at once.</summary>
        [PortedFrom("prophet-code1", "0x000185d8, 0x00018440")]
        static IEnumerable<Request> PlayFilm(GameState g)
        {
            var pages = g.Screen.Pages;
            int page = pages.DrawPage, palette = g.ScreenPalette;
            TitleScreen.ShowPalette(g, palette);        // the title went dark: the film would run unseen behind the presentation's cover
            yield return Request.Call(ProphetFilms.Play(g, ProphetFilms.FileOf(Film), new Out<FilmResult>()));
            yield return Request.Call(MenzoStory.EscapeReleased(g));
            g.Input.EscapePressed = false;
            pages.Open();
            pages.DrawPage = page;
            g.Screen.FullOverPlay = false;
            TitleScreen.ShowPalette(g, palette);
        }

        /// <summary>The creation of the two figures; <paramref name="party"/> gets them, or stays null when it was left without.</summary>
        public static IEnumerable<Request> Run(GameState g, Out<Character[]> party) =>
            CharacterCreation.Run(g, Layout, Tables, StoneProphet.Profile.Saves, item => g.ItemTypes?[item]?.Kind ?? 0, party);

        // Head, body, the hands, then the pack, by class combination and people; null: a combination nobody can have.
        static StartEquipment[,] Equipment() => StrahdCreation.Rows(
            // fighter
            new StartEquipment(0x6f, 0x7f, 0x1d, 0x19b, 0xcd, 0xcd, 0xcd, 0x149), // human
            new StartEquipment(0x73, 0x7f, 0x21, 0x19b, 0x2e, 0xcd, 0xcd, 0xcd), // half-elf
            new StartEquipment(0x1b1, 0x7b, -1, 0x199, 0x2e, 0xcd, 0xcd, 0xcd, 0x140), // halfling
            new StartEquipment(0x6b, 0x1bc, 0x19, 0x13, 0x23, 0xcd, 0xcd, 0xcd, 0x15b), // gnome
            new StartEquipment(0x73, 0x7f, -1, 0x190, 0x2e, 0xcd, 0xcd, 0xcd, 0x14a), // dwarf
            new StartEquipment(0x70, 0x7f, 0x1d, 0x19b, 0x22, 0xcd, 0xcd, 0xcd, 0x177), // elf
            // paladin
            new StartEquipment(0x73, 0x7f, 0x19d, 0x14, 0xcd, 0xcd, 0xcd, 0x14b), // human
            null, // half-elf
            null, // halfling
            null, // gnome
            null, // dwarf
            null, // elf
            // ranger
            new StartEquipment(0x6b, 0x1bb, 0x19b, 0x13, 0x19, 0x22, 0xcd, 0xcd, 0xcd, 0x178), // human
            new StartEquipment(0x6b, 0x1bb, 0x19b, 0x13, 0x19, 0x21, 0x21, 0x21, 0xcd, 0xcd, 0xcd, 0x142), // half-elf
            null, // halfling
            null, // gnome
            null, // dwarf
            new StartEquipment(0x6b, 0x7b, 0x19b, 0x14, 0x1a1, 0x22, 0xcd, 0xcd, 0xcd, 0x179), // elf
            // cleric
            new StartEquipment(0x6f, 0x1c6, 0x17, 0x14, 0x12e, 0x131, 0xcd, 0xcd, 0xcd), // human
            new StartEquipment(0x6f, 0x1c6, -1, 0x192, 0x116, 0x116, 0xcd, 0xcd, 0xcd), // half-elf
            new StartEquipment(-1, 0x77, -1, 0x17, 0x42, 0x23, 0x12e, 0x12e, 0xcd, 0xcd, 0xcd, 0x164, 0x15c), // halfling
            new StartEquipment(-1, 0x1c8, 0x17, 0x14, 0x23, 0x11a, 0x12e, 0x122, 0xcd, 0xcd, 0xcd, 0x15d), // gnome
            new StartEquipment(0x6f, 0x7b, 0x19f, 0x13, 0x129, 0x2e, 0xcd, 0xcd, 0xcd), // dwarf
            new StartEquipment(0x70, 0x1c6, 0x195, 0x14, 0x129, 0x12e, 0xcd, 0xcd, 0xcd), // elf
            // mage
            new StartEquipment(-1, 0x78, -1, 0x1a1, 0x26, 0x38, 0x42, 0xdc, 0xe8, 0x2e, 0xcd, 0xcd, 0xcd), // human
            new StartEquipment(-1, 0x78, -1, 0x18, 0x26, 0x42, 0x38, 0x1d, 0xf5, 0x2e, 0xcd, 0xcd, 0xcd), // half-elf
            null, // halfling
            null, // gnome
            null, // dwarf
            new StartEquipment(-1, 0x78, -1, 0x1d, 0x26, 0x42, 0x195, 0xfb, 0x2e, 0xcd, 0xcd, 0xcd, 0x165), // elf
            // thief
            new StartEquipment(0x1b1, 0x1bb, 0x1a1, 0x19, 0x24, 0x32, 0xcd, 0xcd, 0xcd), // human
            new StartEquipment(0x6b, 0x7b, 0x199, 0x13, 0x21, 0x21, 0x24, 0x2e, 0xcd, 0xcd, 0xcd), // half-elf
            new StartEquipment(0x6b, 0x7b, -1, 0x198, 0x24, 0x2e, 0x30, 0xcd, 0xcd, 0xcd), // halfling
            new StartEquipment(0x6b, 0x7b, -1, 0x1a2, 0xa4, 0x24, 0x2e, 0xcd, 0xcd, 0xcd), // gnome
            new StartEquipment(0x1b1, 0x7b, -1, 0x1b, 0x38, 0x19, 0x1a1, 0x24, 0xcd, 0xcd, 0xcd), // dwarf
            new StartEquipment(-1, 0x7b, -1, 0x198, 0x42, 0x38, 0x1d, 0x22, 0x24, 0xcd, 0xcd, 0xcd, 0x17a), // elf
            // fighter / thief
            null, // human
            new StartEquipment(0x6b, 0x1bb, 0x19c, 0x13, 0x21, 0x31, 0x24, 0xcd, 0xcd, 0xcd), // half-elf
            new StartEquipment(0x1b1, 0x7b, -1, 0x199, 0x24, 0x2e, 0x32, 0xcd, 0xcd, 0xcd, 0x143), // halfling
            new StartEquipment(0x6b, 0x1bb, -1, 0x198, 0x23, 0x24, 0x2e, 0x2e, 0xcd, 0xcd, 0xcd, 0x15e), // gnome
            new StartEquipment(0x1b1, 0x7b, 0x1cf, 0x190, 0x1d, 0x24, 0xcd, 0xcd, 0xcd), // dwarf
            new StartEquipment(-1, 0x1bb, 0x1d, 0x19b, 0x22, 0x38, 0x24, 0xcd, 0xcd, 0xcd, 0x17b), // elf
            // fighter / cleric
            null, // human
            new StartEquipment(0x6f, 0x7f, -1, 0x192, 0x2e, 0x12e, 0xcd, 0xcd, 0xcd, 0x14c), // half-elf
            null, // halfling
            new StartEquipment(0x6b, 0x1bc, 0x192, 0x14, 0x23, 0x11a, 0x12e, 0xcd, 0xcd, 0xcd, 0x15f), // gnome
            new StartEquipment(0x73, 0x7f, -1, 0x1a0, 0x2e, 0x2e, 0xcd, 0xcd, 0xcd), // dwarf
            null, // elf
            // fighter / mage
            null, // human
            new StartEquipment(-1, 0x78, 0x21, 0x19b, 0x26, 0x42, 0x38, 0x2e, -1, 0xcd, 0xcd, 0xcd), // half-elf
            null, // halfling
            null, // gnome
            null, // dwarf
            new StartEquipment(-1, 0x78, 0x22, 0x19b, 0x26, 0x42, 0x38, 0x17d, 0xfb, 0x31, 0xcd, 0xcd, 0xcd, 0x166), // elf
            // cleric / thief
            null, // human
            new StartEquipment(0x6b, 0x7b, -1, 0x195, 0x22, 0x24, 0x12e, 0x12e, 0xcd, 0xcd, 0xcd, 0x17c), // half-elf
            null, // halfling
            new StartEquipment(0x73, 0x1bb, -1, 0x17, 0x23, 0x11a, 0x12e, 0x122, 0xa4, 0x24, 0xcd, 0xcd, 0xcd, 0x160), // gnome
            null, // dwarf
            null, // elf
            // ranger / cleric
            null, // human
            new StartEquipment(-1, 0x1bb, 0x192, 0x13, 0x12e, 0x12e, 0xcd, 0xcd, 0xcd, 0x144, 0x167), // half-elf
            null, // halfling
            null, // gnome
            null, // dwarf
            null, // elf
            // cleric / mage
            null, // human
            new StartEquipment(-1, 0x1c6, -1, 0x17, 0x26, 0x12e, 0x12e, 0x195, 0xe3, 0xcd, 0xcd, 0xcd), // half-elf
            null, // halfling
            null, // gnome
            null, // dwarf
            null, // elf
            // mage / thief
            null, // human
            new StartEquipment(0x6b, 0x7a, -1, 0x199, 0x26, 0x21, 0x21, 0x24, 0x2e, 0x2e, 0x18, 0xcd, 0xcd, 0xcd), // half-elf
            null, // halfling
            null, // gnome
            null, // dwarf
            new StartEquipment(-1, 0x7a, 0x198, 0x1d, 0x26, 0xfb, 0x2e, 0x169, 0x22, 0x24, 0xcd, 0xcd, 0xcd, 0x168), // elf
            // fighter / mage / thief
            null, // human
            new StartEquipment(-1, 0x79, 0x21, 0x199, 0x26, 0x2e, 0x2e, 0x18, 0x42, 0x24, 0xcd, 0xcd, 0xcd), // half-elf
            null, // halfling
            null, // gnome
            null, // dwarf
            new StartEquipment(-1, 0x1c9, 0x1d, 0x19b, 0x26, 0x42, 0x22, 0xfb, 0x2e, 0x24, 0xcd, 0xcd, 0xcd, 0x6), // elf
            // fighter / mage / cleric
            null, // human
            new StartEquipment(-1, 0x79, -1, 0x19f, 0x26, 0x42, 0x2e, 0x38, 0x18, 0xf5, 0x116, 0xcd, 0xcd, 0xcd), // half-elf
            null, // halfling
            null, // gnome
            null, // dwarf
            null); // elf
    }
}
