// SPDX-License-Identifier: GPL-3.0-only
// The cards of character creation (Simulation/Creation/CreationCards, ColourMatch and the scaled blit of CreationScreen)
// against revenloft-re's templates, commit 10017b3: tests/game/chargen/p_kd.c (chgen1: one.), p_palmap.c
// (fade., grey.k), p_chgn.c (step.), t_chgen4.c (flip.s0.2-4, the start of its
// call log). The cases are rebuilt with the drivers' generator; a family's lines are compared by their number and the
// CRC-32 of the whole text (tests/expected/code1/*.txt), the lines written to the work folder for a diff. Then the title animation's frames and sounds (chargen.c), the scaled blit over the
// picture's own pixels (DF-E97 fixed), and the smoke test with the game's files.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;
using DreamForge.Tests.Items;
using DreamForge.Tests.Spells;
using NUnit.Framework;

namespace DreamForge.Tests.Creation
{
    public class CreationCardsTests
    {
        static CreationLayout L => StrahdCreation.Layout;

        // A screen over a fresh state; `art` the made-up or the game's pictures, the pages' calls kept whole.
        static CreationScreen NewScreen(ScreenArt art = null)
        {
            var g = new GameState { Art = art };
            var c = new CreationScreen(g, L, new CreationState(StrahdCreation.Tables, StrahdsPossession.Profile.Saves));
            c.Pages.Page[0].PruneCovered = c.Pages.Page[1].PruneCovered = false;
            return c;
        }

        // Made-up art: RES7 with `count` entries of one 8-column picture of 8 rows each, the portraits from `faceBase`.
        static ScreenArt MadeUpArt(int count = 0x40, int faceBase = 0x60)
        {
            var entries = Enumerable.Range(0, count).Select(_ => InventoryScreenTests.Sprites(1, 8)).ToArray();
            var res7 = InventoryScreenTests.Res(entries);
            return new ScreenArt(name => name == "RES7" ? res7 : throw new FileNotFoundException(name)) { PortraitBase = faceBase };
        }

        // The family's lines against the expected file: the count and the CRC-32 of the lines, each ended by '\n'.
        static void AssertLines(string family, List<string> lines, int count, uint crc)
        {
            File.WriteAllLines(Path.Combine(TestContext.CurrentContext.WorkDirectory, $"cards-{family}.txt"), lines);
            uint got = Template.Crc(0, Encoding.Latin1.GetBytes(string.Concat(lines.Select(l => l + "\n"))));
            Assert.That(lines.Count, Is.EqualTo(count), $"{family}: lines");
            Assert.That(got, Is.EqualTo(crc), $"{family}: CRC of the lines (first: {lines.FirstOrDefault()})");
        }

        // ---- chgen1 grey., search., one.: the colour search (p_kd.c) ----------------------------------------------------

        // ---- chgen1 fade., grey.k: the colour tables (p_palmap.c) -------------------------------------------------------

        static byte[] PalmapPalette(int kind, int seed)
        {
            var rand = new Template.Rand((uint)seed);
            var pal = new byte[768];
            for (int k = 0; k < 768; k++)
                pal[k] = kind switch
                {
                    0 => (byte)rand.Below(64),
                    1 => (byte)(k / 3 / 4),
                    2 => (byte)(63 - k / 3 / 4),
                    3 => (byte)(k / 3 < 0x1c ? k / 3 * 2 : rand.Below(64)),
                    4 => 63,
                    5 => 0,
                    _ => (byte)(rand.Below(8) * 9),
                };
            return pal;
        }

        /// <summary>chgen1 fade. and grey.k: the five tables of each (B800: the fifth fade table is CreationScreen's own), the blits' colour map set to the first grey table.</summary>
        [Test]
        public void TheColourTablesAreChgen1s()
        {
            var fade = new List<string>();
            var grey = new List<string>();
            for (int kind = 0; kind < 7; kind++)
                for (int seed = 1; seed <= (kind == 0 ? 4 : 1); seed++)
                {
                    var pal = PalmapPalette(kind, seed * 313 + kind);
                    var c = NewScreen();
                    CreationCards.BuildFadeTables(c, pal);
                    var f = c.Fade.SelectMany(t => t).ToArray();
                    fade.Add($"fade.k{kind}.s{seed} crc={Template.Crc(0, f):x8} lv0={f[0]:x2}{f[1]:x2}{f[2]:x2} lv4={f[1024 + 7]:x2}{f[1024 + 100]:x2}{f[1279]:x2}");
                    CreationCards.BuildGreyTables(c, pal);
                    var t = c.Grey.SelectMany(x => x).ToArray();
                    uint crc = Template.Crc(0, t);
                    bool mapSet = c.ScaleColourMap.SequenceEqual(c.Grey[0]);
                    grey.Add($"grey.k{kind}.s{seed} crc={crc:x8} t0={t[0]},{t[1]},{t[2]},{t[3]},{t[100]},{t[200]},{t[255]},{t[256 + 7]} calls={(mapSet ? 1 : 0)} arg_is_table={(mapSet ? 1 : 0)} crc_at_call={crc:x8}");
                }
            AssertLines("fade", fade, 10, 0xd16da8b4);
            AssertLines("greyk", grey, 10, 0x59e0be0a);
        }

        // ---- chgen1 step.: the title sign's swing (p_chgn.c) ------------------------------------------------------------

        // ---- chgen6 sign.: the title sign's pictures ----------------------------------------------------------------------

        // ---- chgen2 label.: a card's caption -------------------------------------------------------------------------------

        // ---- chgen4 flip.: the turning cards --------------------------------------------------------------------------------

        /// <summary>
        /// chgen4 flip.s0.2-4 (member screen, card 2 from the frame to another card, card 3 from the empty card to a member
        /// card): the start of the original's call log, the first picture: the background's lower half, card 2's empty
        /// place and its picture squeezed to five tenths and moved to the middle (row 91, column 113), card 3 still empty;
        /// the sheet copied to the page shown; the second picture begins the same way. 11 pages are shown (frames 2 to 11
        /// and the cards whole).
        /// </summary>
        [Test]
        public void TheFlipIsChgen4s()
        {
            var c = NewScreen(MadeUpArt());
            c.Step = 0;
            c.DrawPage = 0;
            c.Pages.Page[0].Fill(IndexedCanvas.Clear);
            int[] codes = { -1, 1, 0x14, 0x15, 0x2f, 0x60, 0x71, 0x72, 0x3a, 0x0c };
            for (int k = 0; k < 9; k++) c.Cards[k] = new CardSlot { Old = codes[k % 10], Next = codes[(k * 3 + 2) % 10] };
            var page = c.Pages.Page[0];
            var runner = new SequenceRunner(CreationCards.FlipCards(c, 2, 4), c.G);
            var r = runner.Advance(0, null);
            var ops = page.Ops.Skip(1).Take(6).Select(o => (o.Y, o.X, o.Picture.Res == null ? -1 : o.Picture.Entry)).ToArray();
            Assert.That(ops, Is.EqualTo(new[] { (200, 0, 25), (91, 109, 32), (91, 113, -1), (91, 162, 21), (200, 0, 25), (91, 109, 32) }),
                        "res_get(20,7) gfx_draw_resource_picture(200,0,25,7) gfx_draw_res(0,91,109,32,7) gfx_draw_sprite_scaled(0,5,10,1,1,P,91,113) gfx_draw_res(0,91,162,21,7) cursor_copy_rect(0,236,0,164,320) … gfx_draw_resource_picture(200,0,25,7) gfx_draw_res(0,91,109,32,7)");
            int shown = 0;
            for (; r.Kind != RequestKind.Done; r = runner.Advance(Math.Max(1, r.WaitTicks), null)) shown++;
            Assert.That(shown, Is.EqualTo(11), "pages shown");
            Assert.That(c.DrawPage, Is.EqualTo(1), "flip.s0.2-4: state page=1");
        }

        // ---- the scaled blit over the picture's own pixels (DF-E97 fixed) -----------------------------------------------------

        // A picture of 2 rows by 16 columns whose pixel is its column + 1 (key colour 1, column 0's, or none), from a RES file or grabbed.
        static Picture Columns(bool fromRes, bool keyed)
        {
            var px = new byte[2 * 16];
            for (int r = 0; r < 2; r++) for (int col = 0; col < 16; col++) px[r * 16 + col] = (byte)(col + 1);
            if (!fromRes) return ScreenLayers.BlockPicture(px.Select(b => (short)b).ToArray(), 16, 2);
            var e = new List<byte> { (byte)'E', (byte)'H', SpriteSheet.Type, SpriteSheet.HeaderSize, 0, 1, 0, 2, 0, 2, (byte)(keyed ? 1 : 0xFF), ResCompression.None, 0 };
            e.AddRange(px);
            var res7 = InventoryScreenTests.Res(e.ToArray());
            return new ScreenArt(name => name == "RES7" ? res7 : throw new FileNotFoundException(name)).Sprite(7, 0, 0);
        }

        static short[] RowAt(CreationScreen c, int row, int cols) => Enumerable.Range(0, cols).Select(k => c.Draw.Px[row * ScreenLayers.Width + k]).ToArray();

        /// <summary>
        /// The scaled blit squeezes the picture's own columns (DF-E97, owner's decision of 19.12.2026): at four tenths the
        /// column accumulator (from 5, +4 per column, drawn when it reaches 10) draws columns 1, 3, 6, 8, 11 and 13 of a
        /// card with a key colour (the original showed its first four columns over and over). At ratio 1 the key colour is
        /// left out unless the blit maps, and a grabbed picture is drawn whole, column by column.
        /// </summary>
        [Test]
        public void TheScaledBlitSqueezesThePicturesOwnColumns()
        {
            var c = NewScreen();
            c.Draw.Fill(IndexedCanvas.Clear);
            c.DrawSpriteScaled(false, 4, 10, 1, 1, Columns(true, true), 0, 0);
            Assert.That(RowAt(c, 0, 7), Is.EqualTo(new short[] { 2, 4, 7, 9, 12, 14, IndexedCanvas.Clear }), "a card with a key colour squeezed to four tenths");

            c.Draw.Fill(IndexedCanvas.Clear);
            c.DrawSpriteScaled(false, 6, 6, 1, 1, Columns(true, true), 0, 0);
            Assert.That(RowAt(c, 0, 16), Is.EqualTo(new short[] { IndexedCanvas.Clear, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16 }), "the key colour left out");

            c.Draw.Fill(IndexedCanvas.Clear);
            c.DrawSpriteScaled(false, 6, 6, 1, 1, Columns(false, false), 0, 0);
            Assert.That(RowAt(c, 0, 16), Is.EqualTo(Enumerable.Range(1, 16).Select(v => (short)v).ToArray()), "a grabbed picture, whole");

            c.Draw.Fill(IndexedCanvas.Clear);
            for (int k = 0; k < 256; k++) c.ScaleColourMap[k] = (byte)(k + 100);
            c.DrawSpriteScaled(true, 6, 6, 1, 1, Columns(true, true), 1, 0);
            Assert.That(RowAt(c, 1, 4), Is.EqualTo(new short[] { 101, 102, 103, 104 }), "mapped through the colour map, the key colour too");
        }

        // ---- the title animation -------------------------------------------------------------------------------------------

        /// <summary>
        /// chargen_title_animation: 70 pictures of two ticks (10 logo and 25 band pictures per pass); after the first the
        /// music starts and the palette fades in, after each pass's second the logo's sound, after the first pass's 26th
        /// the band's sound; the sounds past the world sound base. Escape at a wait ends it at once and leaves the creation.
        /// </summary>
        [Test]
        public void TheTitleAnimationRunsAsTheOriginal()
        {
            var c = NewScreen();
            var g = c.G;
            g.WorldSoundBase = 100;
            var events = new List<(uint Tick, GameEventKind Kind, int Value)>();
            var runner = new SequenceRunner(CreationCards.TitleAnimation(c), g);
            uint start = g.Clock.Ticks;
            var r = runner.Advance(0, null);
            while (r.Kind != RequestKind.Done)
            {
                r = runner.Advance(1, null);
                while (g.Events.TryTake(out var e)) events.Add((g.Clock.Ticks - start, e.Kind, e.Kind == GameEventKind.PlaySample ? e.Sound.Sample : e.Kind == GameEventKind.PlayMusic ? e.Sound.Group : e.Value));
            }
            Assert.That(g.Clock.Ticks - start, Is.EqualTo(140u), "70 pictures of 2 ticks");
            Assert.That(events, Is.EqualTo(new[]
            {
                (2u, GameEventKind.PlayMusic, L.TitleMusic),
                (4u, GameEventKind.PlaySample, 100 + L.TitleSoundLogo),
                (52u, GameEventKind.PlaySample, 100 + L.TitleSoundBand),
                (74u, GameEventKind.PlaySample, 100 + L.TitleSoundLogo),
            }));
            Assert.That(g.ScreenPalette, Is.EqualTo(L.Palette));
            Assert.That(g.PaletteFadesIn, Is.EqualTo(1), "one fade in");

            var esc = NewScreen();
            var run = new SequenceRunner(CreationCards.TitleAnimation(esc), esc.G);
            r = run.Advance(0, null);
            for (int t = 1; r.Kind != RequestKind.Done && t < 200; t++) r = run.Advance(1, t == 5 ? new[] { InputEvent.KeyDown(1) } : null);
            Assert.That(esc.Left, Is.True, "Escape leaves");
            Assert.That(esc.G.Clock.Ticks, Is.LessThan(10u), "at once");
        }

        /// <summary>
        /// Escape tapped during an animation, pressed and let go within one tick, leaves the creation at the next page shown
        /// or wait: the press is kept as CODE.1's keyboard keeps its Esc bit (hwevent.c kbd_hot_key, queue.c), not only
        /// while the key is down.
        /// </summary>
        [Test]
        public void AnEscapeTappedDuringAnAnimationLeaves()
        {
            var tap = new[] { InputEvent.KeyDown(Keyboard.ScanEsc), InputEvent.KeyUp(Keyboard.ScanEsc) };
            foreach (var (name, animation) in new (string, Func<CreationScreen, IEnumerable<Request>>)[]
                     {
                         ("the cards dealt", c => CreationCards.DealCards(c, 0)),
                         ("the title animation", c => CreationCards.TitleAnimation(c)),
                     })
            {
                var c = NewScreen();
                var runner = new SequenceRunner(animation(c), c.G);
                var r = runner.Advance(0, null);
                for (int t = 1; r.Kind != RequestKind.Done && t < 200; t++) r = runner.Advance(1, t == 1 ? tap : null);
                Assert.That((c.Left, c.G.Input.EscapePressed), Is.EqualTo((true, false)), $"{name}: Escape tapped leaves, the press taken");
                Assert.That(c.G.Clock.Ticks, Is.LessThan(10u), $"{name}: at once");
            }
        }

        // ---- smoke test with the game's files --------------------------------------------------------------------------------

        /// <summary>
        /// The game's pictures, texts and palette: the colour tables, the title animation, the member screen dealt and turned
        /// in, a made member's review cards and stat panel, the race screen with a card picked and slid to the sheet; nothing
        /// throws, every sequence ends, and the cards' places hold pictures.
        /// </summary>
        [Test]
        public void TheCardsRunWithTheGamesFiles()
        {
            string key = StrahdsPossession.Profile.Key;
            var init = File.ReadAllBytes(GameData.Require(key, "INIT"));
            GameData.Require(key, "RES7");
            var art = new ScreenArt(name => File.ReadAllBytes(GameData.Require(key, name)));
            var w = StrahdsPossession.Profile.World;
            art.ReadBases(init, w.HudEntry, w.PortraitEntry, w.ViewPictureEntry);
            var c = NewScreen(art);
            var six = art.PaletteSix(L.Palette);
            Assert.That(six, Is.Not.Null, "the palette");
            CreationCards.BuildGreyTables(c, six);
            CreationCards.InitTextMap(c);
            CreationCards.BuildFadeTables(c, six);

            void Run(IEnumerable<Request> sequence, string what)
            {
                var runner = new SequenceRunner(sequence, c.G);
                var r = runner.Advance(0, null);
                for (int n = 0; r.Kind != RequestKind.Done; n++)
                {
                    Assert.That(n, Is.LessThan(5000), what);
                    r = runner.Advance(Math.Max(1, r.WaitTicks), null);
                }
            }

            Run(CreationCards.TitleAnimation(c), "title");
            var s = c.S;
            CreationRules.Init(s);
            CreationRules.StartMember(s, 0);
            s.Current.Sex = 1;
            s.Current.Race = CreationRules.RaceHuman;
            s.Current.SetClass(0, CreationRules.ClassFighter);
            s.Current.Alignment = CreationRules.AlignLawfulGood;
            s.Current.Face = 2;
            s.Current.Name = "SMOKE";
            CreationRules.RollCharacter(s);
            s.Made[0] = true;

            c.Step = 0;
            CreationCards.BuildMemberCards(c);
            Run(CreationCards.SetupScreen(c, 0, new[] { -1, -1, CreationCards.MemberCard, CreationCards.MemberCard, -1, -1, -1, -1, -1 }, L.TextLeave, -1, -1), "member screen");
            Assert.That(c.CardSprites[CreationScreen.SpriteMember].IsEmpty, Is.False, "member card");
            Assert.That(Drawn(c, 2), Is.True, "card 2 drawn");
            Run(CreationCards.PickCardAnim(c, -1, -1, -1, -1), "fade");

            c.Step = CreationRules.StepReview;
            c.CardSprites[CreationScreen.SpriteStats] = CreationCards.GrabStatPanel(c);
            Run(CreationCards.SetupScreen(c, 5, new[] { -1, -1, -1, -1, -1, -1, L.Reroll, 2, L.Edit }, L.TextBackReview, -1, L.MessageClickAccept), "review");
            Assert.That(Drawn(c, CreationCards.StatsCard), Is.True, "stat card drawn");
            c.Cards[7].Old = c.Cards[7].Next;
            c.CardSprites[CreationScreen.SpriteOldStats] = c.CardSprites[CreationScreen.SpriteStats];
            c.CardSprites[CreationScreen.SpriteStats] = CreationCards.GrabStatPanel(c);
            c.Cards[7].Next ^= 1;
            Run(CreationCards.FlipCards(c, 7, 8), "reroll");

            c.Step = 2;
            var faceCards = Enumerable.Range(0, 6).Select(k => art.PortraitBase + k).ToArray();
            Run(CreationCards.SetupScreen(c, 1, new[] { 0, 1, 2, 3, 4, 5, -1, -1, -1 }, L.TextBackRace, -1, L.MessageRace), "race screen");
            Run(CreationCards.PickCardAnim(c, 0, L.SheetRow, L.SheetRaceCol, 2), "race picked");
            c.Step = 5;
            Run(CreationCards.SetupScreen(c, 4, faceCards.Concat(new[] { -1, -1, -1 }).ToArray(), L.TextBackPortrait, L.TextMore, L.MessagePortrait), "portraits");
            Run(CreationCards.SlideCard(c, 1, L.SheetRow, L.SheetPortraitCol), "slide");
            Assert.That(c.Left, Is.False);
        }

        // Whether the page shown holds a drawn pixel in the middle row of card `card`'s place.
        static bool Drawn(CreationScreen c, int card)
        {
            var page = c.Pages.Page[c.Pages.ShowPage];
            int row = c.CardRow(card) + c.CardRows / 2;
            return Enumerable.Range(c.CardCol(card), c.CardCols).Any(col => page.Px[row * ScreenLayers.Width + col] != IndexedCanvas.Clear);
        }
    }
}
