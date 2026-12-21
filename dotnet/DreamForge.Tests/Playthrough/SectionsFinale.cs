// SPDX-License-Identifier: GPL-3.0-only
// The story's last sections on the simulation (roadmap item 48): Strahd brought back and struck down in level 0x1d,
// the finale that the fixture of type 0x7a in level 5 starts, and the two endings, each followed by the credits and the
// end of the program.
using System.Linq;
using DreamForge.Games;
using DreamForge.Simulation;
using NUnit.Framework;

namespace DreamForge.Tests.Playthrough
{
    public static partial class Sections
    {
        /// <summary>The five items the ending needs with the party (StrahdItems.EndingRelics) and the one used.</summary>
        public static readonly int[] EndingRelics = { 0x74, 0x5c, 0x76, 0x8b, 0x77 };
        public const int EndingItem = 0x79;
        /// <summary>The item whose ray alone takes Strahd's last hit points (from the seed puzzle's section).</summary>
        public const int Rays = 0x73;

        /// <summary>
        /// Level 0x1d: absent before (quest flag 0x3a, read by the level's presence), Strahd (figure type 8) comes back when
        /// the party steps onto the cell (68, 52) (trigger operation 11, argument 11: conversation 0x1c, 0x3a, every figure
        /// of type 8 present). Above 10 hit points a weapon takes its damage, at 10 and below a hit takes none (one that would
        /// kill leaves 10, which is not played here); the ray of item 0x73 takes the rest. His end sets 0x51 and drops item
        /// 0x74, and picking it up with 0x51 set raises story event 0x2f: two remarks, the second for all five relics with the
        /// party (in the playthrough) or not.
        /// </summary>
        public static void StrahdReturnsAndFalls(StrahdPlayer p)
        {
            var g = p.G;
            p.Section = "Strahd's return";
            p.Needs(items: new[] { Rays });
            p.MakeRoom(8, atTheEnd: true);
            p.Unharmed = true;
            p.Go(0x1d, 70, 52, 90);
            Assert.That(p.Figure(8), Is.EqualTo(-1), "Strahd's return: away before (quest flag 0x3a clear)");
            int mark = p.Mark;
            p.Step(68, 52, Leave);            // its one answer comes back each time
            p.AssertFlags("the cell (68, 52)", 0x3a);
            Assert.That(p.Since(mark, GameEventKind.Conversation), Is.EqualTo(new[] { 0x1c }), "Strahd's return: conversation 0x1c");
            Assert.That(p.Figure(8), Is.Not.EqualTo(-1), "Strahd's return: present (quest flag 0x3a)");
            p.SetHour(14);
            Assert.That(p.Figure(8), Is.Not.EqualTo(-1), "Strahd's return: present after the level's presence ran again");

            p.Section = "Strahd's fall";
            var strahd = g.Here.Monsters[p.Figure(8)];
            strahd.Hp = 11;                   // the long fight is the combat tests'
            p.Strike(8, () => strahd.Hp <= 10);
            strahd.Hp = 10;
            strahd.State = 0;
            p.Strike(8, () => strahd.State == 3 && strahd.Top != 3);     // hit, and not in the mode that no blow harms
            Assert.That((strahd.Hp, p.Flag(0x51)), Is.EqualTo((10, false)), "Strahd's fall: a hit takes nothing of the last 10 hit points");
            int who = p.Able();
            p.Hold(Rays, who, 1);
            int shots = 0;
            for (; shots < 20 && !p.Flag(0x51); shots++) p.Shoot(who, 1, 8);
            p.Settle();
            p.Unharmed = false;
            Assert.That(p.Flag(0x51), Is.True, $"Strahd's fall: the rays of item 0x73 take his last hit points (quest flag 0x51): {strahd.Hp} left after {shots}");
            Assert.That(g.Here.FloorItems.Exists(f => f.Type == 0x74), Is.True, "Strahd's fall: item 0x74 lies where he fell");
            mark = p.Mark;
            p.Take(0x74);
            p.AssertSaid(mark, "the pick-up with quest flag 0x51 raises story event 0x2f", 78, p.Alone ? 80 : 79);
        }

        /// <summary>
        /// Level 5, on the way to the finale: the pause (P) holds the world and its clock until P is pressed again; the wall
        /// of cell (52, 9) is an illusion (map bit 0x800), and the party walks into it.
        /// </summary>
        public static void ThroughTheIllusion(StrahdPlayer p)
        {
            var g = p.G;
            p.Section = "illusion wall";
            p.Go(5, 52, 10, 180);
            p.Key(P);
            Assert.That(g.WorldActive, Is.EqualTo(0), "illusion wall: the pause stops the world");
            int clock = g.Clock.GameClock;
            p.Frames(30);
            Assert.That(g.Clock.GameClock, Is.EqualTo(clock), "illusion wall: the clock stands in the pause");
            p.Key(P);
            p.Frames(5);
            Assert.That((g.WorldActive, g.Clock.GameClock > clock), Is.EqualTo((1, true)), "illusion wall: P again goes on");
            int word = g.Here.Data.WordAt(9 * g.Here.Data.Width + 52);
            Assert.That((word & 0x3f) != 0 && (word & 0x800) != 0, Is.True, "illusion wall: cell (52, 9) holds a wall that is an illusion");
            p.Step(52, 9);
        }

        const int P = 0x19;       // the key's scan code

        /// <summary>
        /// Level 0x18 with its fog range of 50: from cell (57, 31) the figures of type 6 far ahead are in the fog and not in
        /// the frame's draw list; without the fog limit they are.
        /// </summary>
        public static void TheFogHidesWhatIsFar(StrahdPlayer p)
        {
            var g = p.G;
            p.Section = "view distance";
            p.Go(0x18, 57, 31, 90);
            p.SetHour(14);
            p.Frames(2);
            int Shown() => Enumerable.Range(0, g.Here.Monsters.Count).Count(i => g.DrawList.ScaleOf(SpriteKind.Monster, i) > 0);
            int limit = g.FogLimit, inFog = Shown();
            Assert.That(limit, Is.Positive, "view distance: the level's fog range gives a limit");
            g.FogLimit = 0;
            p.Frames(2);
            Assert.That(Shown(), Is.GreaterThan(inFog), "view distance: figures the fog hid");
            g.FogLimit = limit;
            p.Frames(2);
            Assert.That(Shown(), Is.EqualTo(inFog), "view distance: hidden again");
        }

        /// <summary>Irmgarde, who left for level 0xb, waits where she was met (figure 0x52 of level 0x18; quest flag 9 is clear again) and joins once more.</summary>
        public static void IrmgardeAgain(StrahdPlayer p)
        {
            p.Section = "Irmgarde again";
            p.Needs(flags: new[] { 0x45, 0x50 });
            p.AssertNotFlags("she had left", 9);
            p.Go(0x18, 25, 4, 180);
            p.Join(0x52, new[] { 1, 0 }, "IRMGARDE");
            p.AssertFlags("Irmgarde in the party", 9);
        }

        /// <summary>
        /// Tatian (figure 0x26 of level 0xa) and Vladislav (0x3d of level 5) taken into the party for the finale, each in the
        /// place of the companion who is with it, unless they are in it already.
        /// </summary>
        public static void CompanionsOfTheFinale(StrahdPlayer p)
        {
            p.Section = "companions of the finale";
            string[] Others() => p.G.Party.Where(m => m != null && (m.Status & Companions.Guest) != 0 && (m.Status & Companions.Gone) == 0 && m.Name != "TATIAN").Select(m => m.Name).ToArray();
            if (StrahdParty.FindNpc(p.G, "TATIAN") == -1)
            {
                p.Go(0xa, 91, 46, 0);
                p.Join(0x26, new[] { 0, 1 }, "TATIAN", Others());
            }
            p.Go(5, 21, 51, 0);
            p.Join(0x3d, new[] { 2 }, "VLADISLAV", Others());
        }

        /// <summary>
        /// Level 5: a step into the fixture of type 0x7a at (55, 9) starts the finale: the party at the gate of level 0x18
        /// (cell 0x26, 0x37, facing 90); Vladislav and Tatian leave with their quest flags (0x17 set and 0xc
        /// cleared, 0x13 set and 8 cleared, story event 0x11). Read back: their figures (types 0x3d in level 5, 0x26 in level
        /// 0xa) stay away. Not played: with quest flag 0x47 Vladislav's leaving moves Tatian's flags too; nothing sets 0x47.
        /// </summary>
        public static void Finale(StrahdPlayer p)
        {
            var g = p.G;
            p.Section = "finale";
            p.Needs(companions: new[] { "VLADISLAV", "TATIAN" });
            p.Go(5, 55, 11, 180);
            int mark = p.Mark;
            p.Step(55, 9);
            Assert.That((g.Level, g.PartyX >> 16, g.PartyY >> 16, g.Facing), Is.EqualTo((0x18, 0x26, 0x37, 90)), "finale: the party at the gate");
            p.AssertFlags("Vladislav and Tatian left", 0x17, 0x13);
            p.AssertNotFlags("their 'in the party' flags", 0xc, 8);
            Assert.That((StrahdParty.FindNpc(g, "VLADISLAV"), StrahdParty.FindNpc(g, "TATIAN")), Is.EqualTo((-1, -1)), "finale: both have left");
            p.AssertSaid(mark, "story event 0x11 at the gate", 37, 38);
            p.Go(5, 55, 11, 180);
            Assert.That(p.Figure(0x3d), Is.EqualTo(-1), "finale: Vladislav's figure stays away (quest flags 0xc, 0x17)");
            p.Go(0xa, 91, 46, 0);
            Assert.That(p.Figure(0x26), Is.EqualTo(-1), "finale: Tatian's figure stays away (quest flags 8, 0x13)");
        }

        /// <summary>
        /// The finale with Irmgarde, run alone and not part of the playthrough: she leaves with her quest flags (0x14 set and
        /// 9 cleared), and without Tatian story event 0x12 comes, with one remark. Read back: her figure (type 0x52 of level
        /// 0x18) stays away.
        /// </summary>
        public static void FinaleWithIrmgarde(StrahdPlayer p)
        {
            p.Section = "finale with Irmgarde";
            p.Needs(companions: new[] { "IRMGARDE" });
            p.Go(5, 55, 11, 180);
            int mark = p.Mark;
            p.Step(55, 9);
            Assert.That(p.Said(mark), Is.EqualTo(new[] { 37 }), "finale with Irmgarde: story event 0x12 at the gate");
            p.AssertFlags("Irmgarde left", 0x14);
            p.AssertNotFlags("Irmgarde left", 9);
            Assert.That(StrahdParty.FindNpc(p.G, "IRMGARDE"), Is.EqualTo(-1), "finale with Irmgarde: she has left");
            p.SetHour(14);
            p.AssertGone("with 14", 0x52);
        }

        /// <summary>
        /// The ending: item 0x79 used from a hand. Without one of the five relics it only raises story event 0x35 (a
        /// remark); with all five the world stops, film 10 plays, the credits follow and the program ends (exit code 0).
        /// </summary>
        public static void Ending(StrahdPlayer p)
        {
            var g = p.G;
            p.Section = "ending";
            p.Needs(items: EndingRelics.Append(EndingItem).ToArray());
            int who = p.Able();
            p.Hold(EndingItem, who, 0);
            int missing = p.TakeAway(0x77);
            int mark = p.Mark;
            p.Use(who, 0);
            Assert.That(p.Since(mark, GameEventKind.Scene), Is.Empty, "ending: no film while a relic is missing");
            p.AssertSaid(mark, "story event 0x35 says what is missing", 86);
            p.GiveBack(0x77, missing);
            p.ClickHand(who, 0);
            p.WatchTheEnding();
            Assert.That(p.Events.Any(e => e.Kind == GameEventKind.Scene && e.Value == StrahdStory.EndingScene), Is.True, "ending: film 10");
            Assert.That(p.Events.Last(e => e.Kind == GameEventKind.Exit).Value, Is.EqualTo(0), "ending: the credits end the program with exit code 0");
        }

        /// <summary>
        /// The other ending: Anshelm joins where he waits (figure 0x44 of level 0x18) and uses item 0x79 while none of the
        /// party's own members lives: film 11 instead of 10, then the credits and the end of the program.
        /// </summary>
        public static void EndingWithoutTheLiving(StrahdPlayer p)
        {
            var g = p.G;
            p.Section = "ending without the living";
            p.Needs(flags: new[] { 0x23 }, items: EndingRelics.Append(EndingItem).ToArray());
            p.Go(0x18, 21, 57, 0);
            p.Join(0x44, new[] { 0, 0 }, "ANSHELM");
            int companion = StrahdParty.FindNpc(g, "ANSHELM");
            for (int k = 0; k < GameState.PartySize; k++)
                if (k != companion && g.Party[k] != null && (g.Party[k].Status & Companions.Gone) == 0)
                {
                    g.Party[k].Status |= Companions.Dead;
                    g.Party[k].HitPoints = 0;
                }
            p.Hold(EndingItem, companion, 0);
            p.ClickHand(companion, 0);
            p.WatchTheEnding();
            Assert.That(p.Events.Any(e => e.Kind == GameEventKind.Scene && e.Value == StrahdStory.EndingDeadScene), Is.True, "ending without the living: film 11");
            Assert.That(p.Events.Any(e => e.Kind == GameEventKind.Scene && e.Value == StrahdStory.EndingScene), Is.False, "ending without the living: not film 10");
            Assert.That(p.Events.Last(e => e.Kind == GameEventKind.Exit).Value, Is.EqualTo(0), "ending without the living: exit code 0");
        }
    }
}
