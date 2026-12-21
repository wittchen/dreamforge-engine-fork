// SPDX-License-Identifier: GPL-3.0-only
// Strahd played through on the simulation with the game's data (roadmap item 48): from the quick start, section by
// section, each doing what the player does there (a conversation, an item, a place, a fight) through the game's rules,
// with the quest flags and their readers checked on the way. The sections are the story's (Sections), run one after
// another in one world.
using System;
using DreamForge.Games;
using DreamForge.Simulation;
using NUnit.Framework;

namespace DreamForge.Tests.Playthrough
{
    public class StrahdPlaythroughTests
    {
        /// <summary>
        /// The whole story in one world: every section finds what it needs from the ones before it (StrahdPlayer.Needs only
        /// checks here), and every flag, conversation, item and film comes from the game's rules. Places are set, no way is
        /// walked: the party is put next to what it clicks or steps onto, so nothing here shows that a place can be reached.
        /// Also set on the state are the hour, the enemies' hit points (the fights are the combat tests'), the party's health,
        /// what is in the hands and the order of the packs, the fog limit for a look without it, and before the ending
        /// without the living the members' deaths.
        /// </summary>
        [Test]
        public void FromTheQuickStartToTheEnding([Values(true, false)] bool living)
        {
            var p = StrahdPlayer.QuickStart();
            foreach (var section in Sections.UpToTheEnding) section(p);
            if (living) Sections.Ending(p);
            else Sections.EndingWithoutTheLiving(p);
        }
    }

    /// <summary>
    /// The story's sections, each starting where the last ended; a section's file holds the ones of a part of the world.
    /// Each section says first what it needs from the ones before it (<see cref="StrahdPlayer.Needs"/>).
    /// </summary>
    public static partial class Sections
    {
        /// <summary>The story in the order played, all but the ending.</summary>
        public static readonly Action<StrahdPlayer>[] UpToTheEnding =
        {
            Opening, FirstVillage, IrmgardeJoins, SecondVillage, House14Asks,
            IrmgardeLeavesForLevelB, Level5AndVladislav, IrmgardeAgain, IrmgardesWall,
            Mansion, FilmSevenOpensLevelB,
            Level9Relic, CompanionsFoundAgain, TownCompanions, TownTalk, TownRelic,
            TheWallOpens, FifteenPieces, GlassAndLetter, PiecesPaid, Mirrors,
            Level1AAndRyszard, GhostsAndDust, Level4And3, TomeOfEvil, RodOfRebirth,
            Possession, DocumentOfLevel1, SpecialScrolls, SeedPuzzle,
            CompanionsOfTheFinale, ThroughTheIllusion, Finale,
            TheFogHidesWhatIsFar, StrahdReturnsAndFalls,
        };

        /// <summary>
        /// The quick start: the assassin struck down where his walk ends, his four pieces picked up, the closing scene,
        /// and the party in level 0x17.
        /// </summary>
        public static void Opening(StrahdPlayer p)
        {
            var g = p.G;
            p.Section = "opening";
            p.Go(22, 25, 7, 90);
            int a = p.Figure(9);
            var assassin = g.Here.Monsters[a];
            p.FramesUntil(() => assassin.Col >> 16 == 24, 200, "the assassin comes to the end of his way");
            assassin.Hp = 1;
            for (int i = 0; i < 40 && !assassin.Absent; i++)
            {
                p.Click(StrahdPlayer.ViewCol, StrahdPlayer.ViewRow, WorldClicks.SightFigure, a);
                p.Frames(6);
            }
            Assert.That(assassin.Absent, Is.True, "opening: the assassin is struck down");
            p.Settle();
            foreach (int piece in new[] { 0x88, 0x87, 0xe9 }) p.Take(piece);
            p.TakeLast(0x74);
            p.PlayUntil(() => g.Level == 0x17, 3000, "the closing scene brings the party to level 0x17");
            p.Settle();
            Assert.That((g.Level, g.PartyX >> 16, g.PartyY >> 16), Is.EqualTo((0x17, 9, 58)), "opening: where the scene leaves the party");
        }

        /// <summary>
        /// Level 0x17: the cell (9, 45) that marks the way (quest flag 0x52), the letter lying at (8, 41) read (0x53), the
        /// figure of type 0x22, whose conversation reads both and moves it on (0x1d), and Fhalken (type 0x27), who joins
        /// (0xd). Their presence follows the flags.
        /// </summary>
        public static void FirstVillage(StrahdPlayer p)
        {
            var g = p.G;
            p.Section = "first village";
            p.Step(9, 45);
            p.AssertFlags("the marked cell", 0x52);
            p.TakeTo(0x38, 0, 1);
            p.Use(0, 1);
            p.AssertFlags("the letter read", 0x53);
            p.Talk(0x22, new[] { -1 });
            p.AssertFlags("the first conversation", 0x1d);
            p.Talk(0x27, new[] { 0, 0, 0 });
            p.AssertFlags("Fhalken joins", 0xd);
            Assert.That(g.Party[2].Name, Is.EqualTo("FHALKEN"), "first village: Fhalken in the third place");
            p.SetHour(14);
            Assert.That((p.Figure(0x22), p.Figure(0x27)), Is.EqualTo((-1, -1)), "first village: both have moved on");
        }
    }
}
