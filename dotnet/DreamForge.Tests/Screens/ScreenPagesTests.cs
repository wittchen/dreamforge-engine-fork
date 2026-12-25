// SPDX-License-Identifier: GPL-3.0-only
// The canvas's copies between the original's two video pages (Simulation/Screens/IndexedCanvas.cs CopyFrom, CopyRegion;
// ScreenPages): the recorded calls must draw the same picture again as the copied pixels, because the presentation
// replays them with HD art (Runtime/World/HdComposer), repeated copies of one part must not pile up calls, and where the
// calls changed must be told exactly, since only that is composed again.
using System.Collections.Generic;
using System.Linq;
using DreamForge.Formats;
using DreamForge.Simulation;
using NUnit.Framework;

namespace DreamForge.Tests.Screens
{
    public class ScreenPagesTests
    {
        // An 8 x rows picture whose pixels are 1 + (x + y + seed) % 5, with every pixel of value 3 see-through.
        internal static Picture MadeUpPicture(int rows, int seed)
        {
            var e = new List<byte> { (byte)'E', (byte)'H', SpriteSheet.Type, SpriteSheet.HeaderSize, 0 };
            e.AddRange(new byte[] { 1, 0, (byte)rows, 0, 1, 3, ResCompression.None, 0 });
            for (int y = 0; y < rows; y++)
                for (int x = 0; x < 8; x++) e.Add((byte)(1 + (x + y + seed) % 5));
            return Picture.Of(SpriteSheet.Decode(e.ToArray()));
        }

        // The canvas drawn again from its recorded calls alone, as a replay does.
        internal static IndexedCanvas Replay(IndexedCanvas c)
        {
            var r = new IndexedCanvas(c.Width, c.Height);
            foreach (var o in c.Ops)
                switch (o.What)
                {
                    case IndexedCanvas.Op.Kind.Fill: r.Fill(o.Colour); break;
                    case IndexedCanvas.Op.Kind.Rect:
                        if (o.Colour == IndexedCanvas.Clear) r.Erase(o.X, o.Y, o.W, o.H);
                        else r.Rect(o.X, o.Y, o.W, o.H, (byte)o.Colour);
                        break;
                    default:
                        if (o.Shade != 0) r.DrawShaded(o.Picture, o.X, o.Y, o.Shade, o.Clip);
                        else r.Draw(o.Picture, o.X, o.Y, o.Mirror, o.Rows, o.Recolour, o.Remap, o.Clip);
                        break;
                }
            return r;
        }

        [Test]
        public void ACopiedPartDrawsTheSameFromItsCallsAndTheCallsStayFew()
        {
            var a = MadeUpPicture(12, 0);
            var b = MadeUpPicture(20, 2);
            var remap = Enumerable.Range(0, 256).Select(k => (byte)(k == 2 ? 0x45 : k)).ToArray();
            var shown = new IndexedCanvas(320, 400);
            var hidden = new IndexedCanvas(320, 400);
            shown.Draw(a, 5, 5);
            shown.Rect(100, 100, 30, 30, 7);
            shown.Draw(b, 14, 30, mirror: true);
            hidden.Rect(0, 0, 320, 400, 9);
            hidden.Draw(b, 12, 8, remap: remap);
            hidden.Draw(a, 30, 20, clip: new ScreenBox(32, 22, 4, 6));
            hidden.Draw(b, 46, 30);                                          // over the part's right and bottom edges
            var box = new ScreenBox(10, 8, 40, 30);
            int after = 0;
            for (int frame = 0; frame < 30; frame++)
            {
                hidden.Draw(frame % 2 == 0 ? a : b, 16 + frame % 3, 12);    // an animation in the part
                shown.CopyRegion(hidden, box);
                if (frame == 0) after = shown.Ops.Count;
            }
            for (int y = 0; y < 400; y++)
                for (int x = 0; x < 320; x++)
                    if (box.Contains(x, y)) Assert.That(shown.Px[y * 320 + x], Is.EqualTo(hidden.Px[y * 320 + x]), $"the part's pixel ({x}, {y}) is the hidden page's");
            Assert.That(Replay(shown).Px, Is.EqualTo(shown.Px), "the shown page's calls draw its pixels again, the copied part included");
            Assert.That(shown.Px[120 * 320 + 110], Is.EqualTo(7), "outside the part the shown page keeps what it had");
            Assert.That(shown.Ops.Count, Is.LessThanOrEqualTo(after + 30), "each copy takes out the calls it covers: one more call per frame of the animation, not the whole list again");
            int resets = shown.Resets;
            shown.CopyRegion(hidden, box);
            Assert.That(shown.Resets, Is.GreaterThan(resets), "a copy that takes calls out counts it, so a replay that only adds starts again");
            resets = shown.Resets;
            shown.CopyFrom(hidden);
            Assert.That(shown.Resets, Is.GreaterThan(resets), "and so does a copy of the whole page");
        }

        // What a replay leaves in each pixel when pictures shine through each other (HD): every picture since the last rectangle, in order.
        static long[] Blended(IndexedCanvas c)
        {
            const short Untouched = 999;
            var left = new long[c.Px.Length];
            foreach (var o in c.Ops)
            {
                var one = new IndexedCanvas(c.Width, c.Height);
                one.Fill(Untouched);
                if (o.What == IndexedCanvas.Op.Kind.Fill) one.Fill(o.Colour);
                else if (o.What == IndexedCanvas.Op.Kind.Draw) one.Draw(o.Picture, o.X, o.Y, o.Mirror, o.Rows, o.Recolour, o.Remap, o.Clip);
                else if (o.Colour == IndexedCanvas.Clear) one.Erase(o.X, o.Y, o.W, o.H);
                else one.Rect(o.X, o.Y, o.W, o.H, (byte)o.Colour);
                for (int i = 0; i < left.Length; i++)
                    if (one.Px[i] != Untouched) left[i] = (o.What == IndexedCanvas.Op.Kind.Draw ? left[i] * 1000003 : 0) + one.Px[i] + 2;
            }
            return left;
        }

        /// <summary>
        /// The HD picture of the whole-screen layer is composed again only where <see cref="IndexedCanvas.Changed"/> says: a
        /// part it leaves out would keep an old picture on the screen.
        /// </summary>
        [Test]
        public void OutsideTheChangedPartsTheCallsDrawTheSame()
        {
            var chance = new System.Random(5);
            var pictures = Enumerable.Range(0, 4).Select(k => MadeUpPicture(5 + 3 * k, k)).ToArray();
            var pages = Enumerable.Range(0, 2).Select(k => new IndexedCanvas(70, 50) { PruneCovered = true }).ToArray();    // no whole squares
            var shown = new IndexedCanvas(70, 50);
            var before = shown.Ops.ToList();
            var blended = Blended(shown);
            int kept = 0;
            for (int step = 0; step < 600; step++)
            {
                var page = pages[chance.Next(2)];
                int x = chance.Next(-6, 70), y = chance.Next(-6, 50);
                var box = new ScreenBox(chance.Next(60), chance.Next(40), 4 + chance.Next(30), 4 + chance.Next(30));
                switch (chance.Next(8))
                {
                    case 0: page.Rect(x, y, 1 + chance.Next(20), 1 + chance.Next(20), (byte)chance.Next(9)); break;
                    case 1: page.Erase(x, y, 1 + chance.Next(20), 1 + chance.Next(20)); break;
                    case 2: page.Draw(pictures[chance.Next(4)], x, y, mirror: true, clip: box); break;
                    case 3: shown.CopyFrom(page); break;
                    case 4: case 5: shown.CopyRegion(page, box); break;
                    default: page.Draw(pictures[chance.Next(4)], x, y, rows: 1 + chance.Next(20)); break;
                }
                var parts = shown.Changed(before);
                var now = Blended(shown);
                for (int i = 0; i < now.Length; i++)
                    if (!parts.Any(p => p.Contains(i % 70, i / 70)))
                    {
                        Assert.That(now[i], Is.EqualTo(blended[i]), $"step {step}: pixel ({i % 70}, {i / 70}) changed, but is in no changed part");
                        if (before.Count != shown.Ops.Count) kept++;
                    }
                before = shown.Ops.ToList();
                blended = now;
            }
            Assert.That(kept, Is.GreaterThan(0), "a change leaves parts of the picture alone");
        }

        /// <summary>A mouth that moves in the picture field changes its own few squares, though the field's calls are all taken out and added again behind the text.</summary>
        [Test]
        public void AMouthThatMovesChangesOnlyItsOwnPart()
        {
            var layers = new ScreenLayers();
            var pages = new ScreenPages(layers);
            pages.Open();
            pages.Draw.Rect(0, 0, 160, 192, 3);
            pages.Draw.Draw(MadeUpPicture(120, 0), 60, 20);
            pages.Draw.Draw(MadeUpPicture(12, 1), 64, 100);
            pages.Draw.Rect(20, 220, 280, 80, 5);                // the text's box
            pages.ShowWithItem(pages.DrawPage);
            var before = layers.Full.Ops.ToList();
            pages.DrawPage = pages.ShowPage ^ 1;
            pages.Draw.Draw(MadeUpPicture(12, 2), 64, 100);      // the mouth
            pages.CopyRegion(pages.DrawPage, 0, 0, 192, 160);
            Assert.That(layers.Full.Ops[1].Y, Is.EqualTo(220), "the field's calls stand behind the text's now");
            Assert.That(layers.Full.Changed(before).Select(b => (b.X, b.Y, b.W, b.H)), Is.EqualTo(new[] { (64, 96, 16, 16) }));
        }

        [Test]
        public void APictureDrawnWithAClipWindowStaysInsideIt()
        {
            var c = new IndexedCanvas(320, 400);
            c.Draw(MadeUpPicture(12, 0), 30, 20, clip: new ScreenBox(32, 22, 4, 6));
            var drawn = Enumerable.Range(0, 320 * 400).Where(i => c.Px[i] != IndexedCanvas.Clear).ToList();
            Assert.That(drawn, Is.Not.Empty, "something is drawn");
            Assert.That(drawn.All(i => i % 320 >= 32 && i % 320 < 36 && i / 320 >= 22 && i / 320 < 28), "only inside the clip window");
        }
    }
}
