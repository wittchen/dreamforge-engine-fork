// SPDX-License-Identifier: GPL-3.0-only
// The German edition of Strahd's Possession: the same levels, figures, music, scripts and rules as the English one, with
// texts, voices, pictures with writing, five films and two programs of its own. What the engine takes from the English
// program and the German one has otherwise stands here: where its sentences are in the player's own files (the
// sentences themselves are not in this repository), and the places on two screens and in the credits.
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public static class StrahdGerman
    {
        /// <summary>The German edition, known by its program files.</summary>
        public static readonly LanguageEdition Edition = new LanguageEdition { Programs = new[] { Game(), Creation() }, Inventory = Inventory(StrahdInventoryLayout.Layout), Dialogue = Dialogue(), Pictures = Pictures(),
                                                                               OwnWords = new Dictionary<string, string> { [StrahdAutomap.MapSaved] = "KARTE GESPEICHERT" },
                                                                               CutFilm = "CINE11.ANM", CutFilmLength = 14778367 };

        /// <summary>Compared entry by entry, RES0 to RES9: the fonts and the pictures with writing; every other entry is the same byte for byte.</summary>
        static Dictionary<string, int[]> Pictures() => new Dictionary<string, int[]>
        {
            ["RES0"] = new[]
            {
                0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 34, 36, 37, 38, 39, 40, 41, 42, 43, 44, 45, 59, 71, 72, 79, 80, 95, 96, 98, 100, 102,
                103, 104, 105, 114, 115, 117,
            },
            ["RES7"] = new[] { 0, 1, 2, 3, 4, 6, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 22, 42, 43, 46, 47, 48 },
            ["RES9"] = new[] { 0, 1, 2, 3, 5, 6, 7, 8, 9, 10, 11, 27, 28, 29, 30, 255, 256, 257, 258, 259, 260, 261 },
        };

        /// <summary>
        /// The character sheet: the third class has a row of its own, and all below stands lower (0x0001feb8). The
        /// conversation screen: the answers and the spoken answer stand higher and closer.
        /// </summary>
        [PortedFrom("strahd-de-code2", "0x0001feb8")]
        internal static InventoryLayout Inventory(InventoryLayout english)
        {
            var l = english.Copy();
            l.ClassRow = 0x71; l.ThirdClassRow = 0x7e; l.LevelRow = 0x8b; l.AlignmentRow = 0x98; l.RaceRow = 0xa5; l.AbilityRow = 0xbb;
            return l;
        }

        static DialogueLayout Dialogue()
        {
            var l = StrahdDialogueLayout.Layout.Copy();
            l.AnswerTopRow = 0xdb; l.AnswerStep = 0x14; l.AnswerBottomRow = 0x121; l.NameRow = 0xe5; l.SpokenRow = 0xf4;
            return l;
        }

        /// <summary>The credits' lines and the lines underlined (the headings); the scroll position they start at and the one they wrap at.</summary>
        public const int CreditsLines = 0xdd, CreditsStart = 0xcc0, CreditsWrap = 0xdd0;
        [PortedFrom("strahd-de-code2", "0x00056d6c")]
        public static readonly int[] CreditsUnderlined =
        {
            0, 35, 67, 72, 75, 78, 81, 84, 87, 91, 101, 104, 107, 110, 113, 128, 132, 135, 138, 141, 144, 147, 150, 153, 158, 162, 167, 176, 179, 182,
            186, 193, 200, 204,
        };

        static ProgramPhrases Game() => new ProgramPhrases
        {
            File = "CODE.2", Sha256 = "28b354cceea3001b68fae8d31bd239a80aeb7ee73854ba08b3f29a73bdc1ae9d",
            Phrases = new[]
            {
                new ProgramPhrase("{0} LEARNED ", 0x75c80),
                new ProgramPhrase("RESTED {0} HOURS {1} MINUTES", 0x75c90),
                new ProgramPhrase("RESTED {0} MINUTES", 0x75cb0),
                new ProgramPhrase("LEVEL {0}", 0x75cc4),
                new ProgramPhrase("You cannot rest here...too many monsters about", 0x75cdc),
                new ProgramPhrase("Could not quick save", 0x75d38),
                new ProgramPhrase("Could not quick restore", 0x75d9c),
                new ProgramPhrase("Could not restore game.", 0x75dec),
                new ProgramPhrase("Game not saved ... check to make sure you have enough disk space.", 0x75e0c),
                new ProgramPhrase("do you wish to quit?", 0x75e54),
                new ProgramPhrase("Do you want spell casters to heal the party?", 0x75e64),
                new ProgramPhrase("party members are poisoned...continue resting?", 0x75e90),
                new ProgramPhrase("party members are diseased...continue resting?", 0x75ec4),
                new ProgramPhrase("cannot save game options", 0x75ef8),
                new ProgramPhrase("done", 0x75f1c),
                new ProgramPhrase("EMPTY", 0x75f2c),
                new ProgramPhrase("rest", 0x75f34),
                new ProgramPhrase("pray", 0x75f3c),
                new ProgramPhrase("memorize", 0x75f44),
                new ProgramPhrase("automap", 0x75f4c),
                new ProgramPhrase("load", 0x75f54),
                new ProgramPhrase("save", 0x75f5c),
                new ProgramPhrase("quit", 0x75f68),
                new ProgramPhrase("options", 0x75f70),
                new ProgramPhrase("Double Click Speed", 0x75f7c),
                new ProgramPhrase("Floors", 0x75f94),
                new ProgramPhrase("Ceiling", 0x75f9c),
                new ProgramPhrase("Sky", 0x75fa4),
                new ProgramPhrase("Sprite Dithering", 0x75fac),
                new ProgramPhrase("Distancing", 0x75fc0),
                new ProgramPhrase("Sound", 0x75fcc),
                new ProgramPhrase("Music", 0x75fd8),
                new ProgramPhrase("Palette Intensity", 0x75fe0),
                new ProgramPhrase("Step Movement", 0x75fec),
                new ProgramPhrase("{0}'s {1} wears off.", 0x76058, 0x76060),
                new ProgramPhrase("where do you wish to cast the spell?", 0x76088),
                new ProgramPhrase("no visible creatures upon which to cast this spell.", 0x760a8),
                new ProgramPhrase("upon which creature is the spell to be cast? (esc aborts)", 0x760e0),
                new ProgramPhrase("{0} is resurrected.", 0x76114),
                new ProgramPhrase("{0} cannot be resurrected.", 0x7612c),
                new ProgramPhrase("you cannot resurrect an elf.", 0x76150),
                new ProgramPhrase("cast spell on which character?", 0x76178),
                new ProgramPhrase("{0} is still alive.", 0x761a0),
                new ProgramPhrase("{0} loses a level.", 0x761bc),
                new ProgramPhrase("{0} swings and misses.", 0x761d4),
                new ProgramPhrase("{0} gains a level.", 0x761f8),
                new ProgramPhrase("{0} swings at {1} and misses.", 0x76214),
                new ProgramPhrase("; CHARGES: ", 0x7625c),
                new ProgramPhrase("you do not understand this spell to scribe it.", 0x7626c),
                new ProgramPhrase(" SPELL SCRIBED.", 0x76290),
                new ProgramPhrase("that spell is already in your spell book.", 0x762a4),
                new ProgramPhrase("You need to drop one of your party members.  Who will it be?", 0x76338),
                new ProgramPhrase("{0} FEELS THE EFFECT OF POISON.", 0x769e4),
                new ProgramPhrase("{0} FEELS THE EFFECT OF DISEASE.", 0x769fc),
                new ProgramPhrase("Game is paused...Press 'P' to continue", 0x76a10),
                new ProgramPhrase("It is currently between {0}:00 and {1}:00 R.S.T.", 0x76a40),
                new ProgramPhrase("Stepping Mode On", 0x76e7c),
                new ProgramPhrase("Stepping Mode Off", 0x76e8c),
                new ProgramPhrase("NOT ENOUGH SPACE IN INVENTORY.", 0x76ea0),
                new ProgramPhrase("You pick up ", 0x76ebc),
                new ProgramPhrase("{0} CASTS ", 0x76ed0),
                new ProgramPhrase("THE INCANTATION FAILS", 0x76ee8),
                new ProgramPhrase("THE SPELL IS ABORTED", 0x76f04),
                new ProgramPhrase("YOU DO NOT HAVE A QUIVER EQUIPPED", 0x76f24),
                new ProgramPhrase("YOU DO NOT HAVE ANY ARROWS IN YOUR QUIVER", 0x76f44),
                new ProgramPhrase("YOU HAVE NO STONES IN YOUR POUCH", 0x76f68),
                new ProgramPhrase("YOU MUST HOLD A SLING STONE OR SLING POUCH IN THE OTHER HAND.", 0x76f8c),
                new ProgramPhrase("{0} does not need healing.", 0x76fcc),
                new ProgramPhrase("{0} feels better.", 0x76ff0),
                new ProgramPhrase("{0} does not need keoghtom's ointment", 0x7700c),
                new ProgramPhrase("Ver 1.2a", 0x7dfc8),
            },
        };

        static ProgramPhrases Creation() => new ProgramPhrases
        {
            File = "CODE.1", Sha256 = "8cef7c7ab5361e9287fb22f920b016ad6d88d64348edac2cfcbb1adfeb045aa7",
            Phrases = new[]
            {
                new ProgramPhrase("\"CLICK ON ATTRIBUTE CARD TO ACCEPT\"", 0x43258),
            },
        };
    }
}
