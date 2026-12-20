// SPDX-License-Identifier: GPL-3.0-only
// The screens the simulation draws itself (Simulation/Screens): the word wrap against the original's cases (revenloft-re
// tests/game/script/t_dlg1.c, tests/expected/code2/dlg1.txt, its made-up font), the message line, the stone frame against
// the original's draws (tests/game/ui/t_hud2.c, tests/expected/code2/hud2.txt), a member's spoken sentence, the
// alternatives of a line, the placard and the bases read from INIT.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;
using NUnit.Framework;
using static DreamForge.Tests.World.TestWorld;

namespace DreamForge.Tests.World
{
    public class ScreenTests
    {
        static readonly GameProfile Strahd = StrahdsPossession.Profile;

        // ---- the word wrap (gfx_draw_text_wrapped)

        static readonly string[] WrapTexts = { "", "hello", "one two three four five six seven eight nine ten", "a   b   c d", "abc ", "ab\u0001cd ef",
                                               "The quick brown fox jumps over the lazy dog and runs", "x" };
        static readonly int[] WrapWidths = { 60, 75, 90, 130, 400 };

        /// <summary>The made-up font of the original's test (f_dlg.c text_char_width): a space 4, any other character 6 + (c &amp; 3) + font.</summary>
        static GameFont FakeFont(int font)
        {
            const int count = GameFont.Characters, height = 2;
            var e = new List<byte> { (byte)'E', (byte)'H', SpriteSheet.TableType };
            int headerLength = count + SpriteSheet.HeaderSize;
            e.Add((byte)headerLength); e.Add((byte)(headerLength >> 8));
            for (int c = 0; c < count; c++) e.Add((byte)(c == ' ' ? 4 : 6 + (c & 3) + font));
            e.AddRange(new byte[] { count, 0, height, 0, 1, 0xFF, ResCompression.None, 0 });
            e.AddRange(Enumerable.Repeat((byte)1, count * 8 * height));
            return GameFont.Decode(e.ToArray());
        }

        // The lines a canvas got in font entry <paramref name="font"/> (-1: the made-up font), in drawing order: (row, first
        // column, text), from the glyphs' frames.
        static List<(int row, int col, string text)> Lines(IndexedCanvas c, int font = -1) =>
            c.Ops.Where(o => o.What == IndexedCanvas.Op.Kind.Draw && o.Picture.Entry == font).GroupBy(o => o.Y)
             .Select(l => (l.Key, l.First().X, new string(l.Select(o => (char)o.Picture.Frame).ToArray()))).ToList();

        [TestCase(0, new[] { 0, 0, 0, 0, 0 }, Description = "the empty text: no line")]
        [TestCase(1, new[] { 1, 1, 1, 1, 1 })]
        [TestCase(2, new[] { 7, 6, 5, 3, 1 })]
        [TestCase(3, new[] { 2, 1, 1, 1, 1 }, Description = "the spaces at a line's start are skipped")]
        [TestCase(4, new[] { 1, 1, 1, 1, 1 })]
        [TestCase(5, new[] { 2, 2, 2, 2, 2 }, Description = "byte 1 ends a line (B067)")]
        [TestCase(6, new[] { 8, 6, 5, 3, 1 })]
        [TestCase(7, new[] { 1, 1, 1, 1, 1 })]
        public void TheWrapBreaksLikeTheOriginal(int text, int[] lines)
        {
            var font = FakeFont(text & 1);
            for (int centred = 0; centred < 2; centred++)
                for (int w = 0; w < WrapWidths.Length; w++)
                {
                    var c = new IndexedCanvas(320, 400);
                    int n = TextWrap.Draw(c, font, centred == 1, 10 + w, 20, 11, WrapWidths[w], WrapTexts[text]);
                    Assert.That((n, Lines(c).Count), Is.EqualTo((lines[w], lines[w])), $"wrap.s{text}.c{centred}.w{WrapWidths[w]}");
                }
        }

        [Test]
        public void TheWrappedLinesAndWhereTheyStand()
        {
            var c = new IndexedCanvas(320, 400);
            TextWrap.Draw(c, FakeFont(0), false, 11, 20, 11, 75, WrapTexts[2]);
            Assert.That(Lines(c), Is.EqualTo(new[] { (11, 20, "one two"), (22, 20, "three four"), (33, 20, "five six"), (44, 20, "seven"),
                                                     (55, 20, "eight nine"), (66, 20, "ten") }), "wrap.s2.c0.w75");
            c = new IndexedCanvas(320, 400);
            TextWrap.Draw(c, FakeFont(1), false, 11, 20, 11, 75, WrapTexts[5]);
            Assert.That(Lines(c), Is.EqualTo(new[] { (11, 20, "ab"), (22, 20, "cd ef") }), "wrap.s5.c0.w75");
            c = new IndexedCanvas(320, 400);
            TextWrap.Draw(c, FakeFont(1), true, 11, 20, 11, 75, WrapTexts[1]);
            Assert.That(Lines(c), Is.EqualTo(new[] { (11, (320 - 39) >> 1, "hello") }), "wrap.s1.c1.w75: centred on the screen, the column ignored");
        }

        [TestCase(49, 1, Description = "as wide as the room: it fits")]
        [TestCase(48, 2, Description = "one point wider: the word goes to the next line")]
        public void ALineExactlyAsWideAsTheRoomFits(int maxWidth, int lines)
        {
            // font 0: 'a' 7, 'b' 8, ' ' 4: "aaa bbb" = 21 + 4 + 24 = 49
            Assert.That(TextWrap.Draw(null, FakeFont(0), false, 0, 0, 10, maxWidth, "aaa bbb"), Is.EqualTo(lines));
        }

        [Test]
        public void AWordWiderThanTheLineEndsTheWrap()
        {
            var c = new IndexedCanvas(320, 400);
            Assert.That(TextWrap.Draw(c, FakeFont(0), false, 0, 0, 10, 20, "ab abcdefghij klm"), Is.EqualTo(2), "the original never ends");
            Assert.That(Lines(c).Select(l => l.text), Is.EqualTo(new[] { "ab", "abcdefghij klm" }));
        }

        // ---- the message line (hud_msg_draw, hud_msg_expire)

        static GameState WithArt()
        {
            var g = New();
            g.Art = new ScreenArt(name => File.ReadAllBytes(GameData.Require(Strahd.Key, name))) { Portraits = Strahd.Text, Layout = Strahd.Screen };
            g.Art.ReadBases(File.ReadAllBytes(GameData.Require(Strahd.Key, "INIT")), Strahd.World.HudEntry, Strahd.World.PortraitEntry, Strahd.World.ViewPictureEntry);
            return g;
        }

        [Test]
        public void TheMessageIsDrawnOnceAndCutToTheCopiedStrip()
        {
            var g = WithArt();
            var font = g.Art.Font(MessageLine.Font);
            g.Clock.Ticks = 50;
            g.PostMessage("It is");
            int version = g.Screen.Version;
            MessageLine.Draw(g);
            var glyphs = g.Screen.Message.Ops.Where(o => o.What == IndexedCanvas.Op.Kind.Draw).ToList();
            Assert.That(glyphs.Select(o => (o.X, o.Y)), Is.EqualTo(new[] { (0x22, 0x107), (0x22 + font.Advance('I'), 0x107),
                (0x22 + font.Measure("It"), 0x107), (0x22 + font.Measure("It "), 0x107), (0x22 + font.Measure("It i"), 0x107) }));
            Assert.That(glyphs.All(o => o.Clip.Equals(new ScreenBox(0x20, 0x106, 0x100, 0xc))), "only the 12 x 256 strip the original copies");
            Assert.That((g.MessagePending, g.Screen.Version), Is.EqualTo((0, version + 1)));
            MessageLine.Draw(g);
            Assert.That(g.Screen.Version, Is.EqualTo(version + 1), "drawn once");
        }

        [Test]
        public void TheMessageGoesAfterItsLastTick()
        {
            var g = WithArt();
            g.Clock.Ticks = 50;
            g.PostMessage("It is");
            MessageLine.Draw(g);
            uint expires = g.MessageExpires;
            g.Clock.Ticks = expires;
            MessageLine.Expire(g);
            Assert.That(g.MessageExpires, Is.EqualTo(expires), "shown on its last tick");
            g.Clock.Ticks = expires + 1;
            MessageLine.Expire(g);
            Assert.That(g.MessageExpires, Is.EqualTo(uint.MaxValue), "gone: the deadline is never");
            var c = g.Screen.Message;
            Assert.That(Enumerable.Range(0x106, 0xb).All(row => Enumerable.Range(0x20, 0x100).All(col => c.Px[row * c.Width + col] == IndexedCanvas.Clear)),
                        "the play screen shows again");
        }

        // ---- the stone frame (ui_draw_stone_frame)

        [TestCase(0, 0, 0, 62)]
        [TestCase(1, 0x40, 0x50, 62)]
        [TestCase(2, 0x41, 0x51, 102)]
        [TestCase(3, 0x3f, 0x4f, 62)]
        [TestCase(4, 100, 100, 150)]
        [TestCase(5, 300, 200, 606)]
        [TestCase(6, -5, -5, 62)]
        [TestCase(7, 0x60, 0x90, 150)]
        [TestCase(8, 0x80, 0x50, 110)]
        [TestCase(9, 0x40, 0xa0, 122)]
        public void TheStoneFrameDrawsAsManyTilesAsTheOriginal(int i, int rows, int cols, int calls)
        {
            var g = WithArt();
            var c = new IndexedCanvas(320, 400);
            var random = new OriginalRandom((uint)(100 + i));
            StoneFrame.Draw(c, g.Art, random, 20 + i, 30 + i, rows, cols);
            int draws = calls - 5;                                              // without the three loads, the push and the pop
            Assert.That(c.Ops.Count(o => o.What == IndexedCanvas.Op.Kind.Draw), Is.EqualTo(draws));
            var used = new OriginalRandom((uint)(100 + i));
            for (int k = 0; k < draws - 7; k++) used.Next();                   // a choice for every tile but the seven fixed ones
            Assert.That(random.Next(), Is.EqualTo(used.Next()), "as many random draws as tiles chosen");
        }

        [TestCase(0, 0, 0, new[] { 8, 4, 22, 4, 84, 22, 7, 84, 110, 11, 4, 110, 0, 20, -2, 1, 20, 110, 0, 84, 30 })]
        [TestCase(2, 0x41, 0x51, new[] { 8, 6, 24, 4, 118, 24, 7, 118, 128, 11, 6, 128, 0, 38, 0, 1, 38, 128, 0, 118, 40 })]
        public void TheStoneFramesFixedTilesStandWhereTheOriginalsDo(int i, int rows, int cols, int[] head)
        {
            var g = WithArt();
            var c = new IndexedCanvas(320, 400);
            StoneFrame.Draw(c, g.Art, new OriginalRandom((uint)(100 + i)), 20 + i, 30 + i, rows, cols);
            var first = c.Ops.Where(o => o.What == IndexedCanvas.Op.Kind.Draw).Take(7)
                         .SelectMany(o => new[] { o.Picture.Frame < 0 ? 0 : o.Picture.Frame, o.Y, o.X }).ToArray();
            Assert.That(first, Is.EqualTo(head), "clip(sprite, row, column) of hud2.txt");
        }

        // ---- a member's sentence (hud_party_say)

        /// <summary>
        /// hud_party_say with g_speech_voice: the member's voice plays from RES10 (the voice sound base plus it) while the
        /// page shows, the click alone ends the wait, and the voice stops then; without a voice nothing plays.
        /// </summary>
        [TestCase(0x43, "PlaySample(sample 1067 of RES10 at volume 255) StopSample(the sample stops)")]
        [TestCase(0, "")]
        public void AMemberSpeaksWithItsVoiceUntilTheClick(int voice, string sounds)
        {
            var g = WithArt();
            g.Party[1] = new Character { Name = "GLORIANNA", Sex = 1, Portrait = 3 };
            g.Dialogue.VoiceSoundBase = 1000;
            g.Sound.SampleTicks = (file, n) => 1;
            var runner = new SequenceRunner(PartySay.Say(g, 1, 0x181, voice), g);
            var r = runner.Advance(0, null);
            for (int t = 0; t < 30; t++) r = runner.Advance(1, null);
            Assert.That(r.Kind, Is.Not.EqualTo(RequestKind.Done), "the voice's end does not end the wait");
            g.Input.Buttons = 1;
            r = runner.Advance(1, null);
            g.Input.Buttons = 0;
            for (int t = 0; t < 3 && r.Kind != RequestKind.Done; t++) r = runner.Advance(1, null);
            Assert.That(r.Kind, Is.EqualTo(RequestKind.Done), "pressed and let go");
            var taken = new List<string>();
            while (g.Events.TryTake(out var e)) if (e.IsSoundCommand) taken.Add(e.ToString());
            Assert.That(string.Join(" ", taken), Is.EqualTo(sounds));
        }

        [Test]
        public void AMemberSpeaksWithPortraitAndWaitsForAClick()
        {
            var g = WithArt();
            g.Party[1] = new Character { Name = "IRMGARDE", Sex = 1, Portrait = 3 };
            g.Input.MovePanelActive = g.Input.ViewZoneActive = 1;
            Mouse.ClickPush(g, 10, 10, 1);
            var runner = new SequenceRunner(PartySay.Say(g, 1, 0x2e6));
            var wait = runner.Advance(0, null);
            Assert.That((wait.Kind, wait.Mask, wait.WaitTicks), Is.EqualTo((RequestKind.WaitInput, InputMask.None, 9)), "9 ticks first");
            var page = g.Screen.Page;
            Assert.That(g.Screen.PageOpen, Is.True);
            Assert.That(page.Ops.Any(o => o.What == IndexedCanvas.Op.Kind.Draw && o.Picture.Res == "RES1"
                                       && o.Picture.Entry == 1 * 23 + 336 + 3 && (o.X, o.Y) == (PartySay.PortraitCol, PartySay.PortraitRow)),
                        "the portrait: entry sex * 23 + the portraits' base + the face");
            Assert.That((g.Input.MovePanelActive, g.Input.ViewZoneActive), Is.EqualTo((0, 0)));
            Assert.That(g.Events.TryTake(out var said) && said.Kind == GameEventKind.PartySays && said.Value == 0x2e6 && said.Member == 1);
            Assert.That(runner.Advance(9, null).Kind, Is.EqualTo(RequestKind.Frame), "after the 9 ticks it waits for a click");
            g.Input.Buttons = 1;
            runner.Advance(1, null);
            Assert.That(g.Screen.PageOpen, Is.True, "pressed, not let go");
            g.Input.Buttons = 0;
            Assert.That(runner.Advance(1, null), Is.SameAs(Request.Done));
            Assert.That((g.Screen.PageOpen, g.Input.ClickTail), Is.EqualTo((false, g.Input.ClickHead)), "the page goes, the queued clicks too");
        }

        [Test]
        public void APossessedMemberShowsThePossessedFace()
        {
            var g = WithArt();
            var c = new Character { Sex = 0, Portrait = 5, Status = Strahd.Text.PossessedBit };
            Assert.That(PartySay.Portrait(g.Art, c), Is.EqualTo(336 + 5 + 46));
        }

        [TestCase(1, "[We|I] found it[s|].", "I found it.")]
        [TestCase(2, "[We|I] found it[s|].", "We found its.")]
        [TestCase(1, "a [b|c", "a c", Description = "a group without its end: the rest of the text")]
        [TestCase(2, "a [b|c", "a b", Description = "a group without its end: the rest of the text")]
        public void TheAlternativesFollowTheMembersAlive(int alive, string text, string said)
        {
            var g = New();
            for (int i = 0; i < g.Party.Length; i++)
                g.Party[i] = new Character { Status = i < alive ? 0 : i == alive ? PartySay.Dead : PartySay.Gone };
            Assert.That(PartySay.ExpandAlternatives(g, text), Is.EqualTo(said));
        }

        // ---- the placard (not the original's)

        [Test]
        public void APlacardWaitsForAClickWithoutTheGamesRandomNumbers()
        {
            var g = WithArt();
            g.Random.Seed(1);
            var runner = new SequenceRunner(Placard.Show(g, "Scene 4"));
            Assert.That(runner.Advance(0, null).Kind, Is.EqualTo(RequestKind.Frame));
            var font = g.Art.Font(Placard.Font);
            Assert.That(Lines(g.Screen.Page, font.Entry), Is.EqualTo(new[] { (Placard.FirstLine, (320 - font.Measure("Scene 4")) >> 1, "Scene 4"),
                                                                       (Placard.SecondLine, (320 - font.Measure(Placard.NotBuilt)) >> 1, Placard.NotBuilt) }));
            Assert.That(g.Random.Next(), Is.EqualTo(new OriginalRandom(1).Next()), "the tiles come from the placard's own numbers");
            Assert.That(RunClicking(g, Placard.Show(g, "Defeat")), Is.Positive);
            Assert.That(g.Screen.PageOpen, Is.False);
        }

        // ---- what the screens draw from

        [Test]
        public void TheBasesAreReadFromInit()
        {
            var g = WithArt();
            Assert.That((g.Art.HudBase, g.Art.PortraitBase), Is.EqualTo((15, Strahd.Text.PortraitEntry)));
            Assert.That(g.Art.ViewPictureBase, Is.Positive);
            Assert.That(g.Art.Font(1), Is.Not.Null);
        }

        [Test]
        public void TheMirrorsPictureStandsOverTheViewFromTheSceneOn()
        {
            var g = WithArt();
            g.ViewOverlay = 5;
            g.Scene.Capture(g);
            var draws = g.Screen.View.Ops.Where(o => o.What == IndexedCanvas.Op.Kind.Draw).ToList();
            Assert.That((draws[0].Picture.Res, draws[0].Picture.Entry, draws[0].X, draws[0].Y), Is.EqualTo(("RES9", g.Art.ViewPictureBase + 5, 0x20, 4)));
            Assert.That(draws.Skip(1).Select(o => (o.Picture.Res, o.X, o.Y)),
                        Is.EqualTo(Strahd.Screen.ViewPieces.Select(v => ("RES0", v.X, v.Y))), "the view frame's pieces over it (hud_draw_view_frame)");
            int version = g.Screen.Version;
            g.Scene.Capture(g);
            Assert.That(g.Screen.Version, Is.EqualTo(version), "the same picture is not drawn again");
            g.ViewOverlay = -1;
            g.Scene.Capture(g);
            Assert.That(g.Screen.View.Ops.Any(o => o.What == IndexedCanvas.Op.Kind.Draw), Is.False);
            Assert.That(g.Screen.ShownViewPicture, Is.EqualTo(-1));
        }
    }
}
