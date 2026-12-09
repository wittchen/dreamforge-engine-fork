// SPDX-License-Identifier: GPL-3.0-only
// Test form of the Unity-free part of Runtime/Diagnostics/FacePixelCheck, Menzoberranzan only: for the named
// wall faces, the texture numbers and overlay counts the logger expects, and a hash of the expected face image
// it builds (decoded wall textures or masked shapes, overlays composited, clear colour where cut out); for the
// named floor cells a hash of the decoded floor tile. Left out: the Unity camera render and its comparison.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DreamForge.Formats;
using DreamForge.Games;
using NUnit.Framework;

namespace DreamForge.Tests
{
    public class FacePixelTests
    {
        // Same faces and expectations as FacePixelCheck's defaults: level, name, wall cell, open cell it is seen
        // from, texture numbers lower left|right and upper left|right (-1 = not checked), overlays.
        static readonly (int level, string name, int wx, int wy, int fx, int fy, int l, int r, int ul, int ur, int overlays)[] Faces =
        {
            (1, "door, from inside",       6, 6,   6, 5,  10, 11, -1, -1, 0),
            (1, "door, from outside",      6, 6,   6, 7,  10, 11, -1, -1, 0),
            (1, "fireplace",               1, 4,   2, 4,  32, 33, -1, -1, 0),
            (1, "shelves left",            4, 0,   4, 1,  30, 31, -1, -1, 0),
            (1, "shelves right",           5, 0,   5, 1,  30, 31, -1, -1, 0),
            (1, "cell (5,6) from inside",  5, 6,   5, 5,  19, 15, -1, -1, 0),
            (1, "cell (5,6) from outside", 5, 6,   5, 7,  16, 19, -1, -1, 0),
            (1, "dart board (11,5)",      11, 5,  10, 5,  16, 15, -1, -1, 1),
            (1, "banner (2,2)",            2, 2,   3, 2,  15, 19, -1, -1, 1),
            (1, "banner (6,1)",            6, 1,   6, 2,  15, 16, -1, -1, 1),
            (18, "switch (0,15)",          0, 15,  1, 15,  0,  3, -1, -1, 1),
            (18, "switch (35,4)",         35, 4,  34, 4,   1,  4, -1, -1, 1),
            (0, "two-row walls (1,0)",     1, 0,   1, 1,  74, 75, 73, 76, 0),
            (0, "masked two-row (2,2)",    2, 2,   1, 2,  55, 54, 61, 60, 0),
            (0, "heavily masked (65,62)", 65, 62, 64, 62, 63, 64, 60, 61, 0),
        };

        static readonly (int level, int x, int y)[] Floors = { (1, 6, 3), (0, 1, 1) };

        const int FaceWidth = 128;
        static readonly TextureLayout Layout = Menzoberranzan.Profile.Textures;
        static readonly int RowTexels = Layout.WallHeight;
        static readonly byte[] Clear = { 255, 0, 255, 255 };

        // Copied from Runtime/World/WallOverlays and LevelPlay.RecordKind (Unity assembly, not reachable here):
        // wall switch (2) and lock (4) records draw an overlay; position 0-1 upper row, 2-3 lower; even = left half.
        static bool IsOverlayKind(byte kind) => kind == 2 || kind == 4;
        static int OverlayRow(byte position) => position < 2 ? 1 : 0;
        static int OverlayHalf(byte position) => (position & 1) == 0 ? 0 : 1;

        [Test]
        public void MenzoNamedFacesAndFloorsAsBefore()
        {
            var res = ResFile.Open(GameData.Require("menzo", "RES4"));
            var pal = ColorsFile.Open(GameData.Require("menzo", "COLORS")).Get(0);
            var init = GameInit.Open(GameData.Require("menzo", "INIT"));
            var levels = LevelsFile.Open(GameData.Require("menzo", "LEVELS.DAT"));

            var problems = new List<string>();
            var items = new Dictionary<string, string>();
            foreach (int index in Faces.Select(f => f.level).Concat(Floors.Select(f => f.level)).Distinct())
            {
                var lv = levels.ReadLevel(index, Menzoberranzan.Profile.Levels);
                var textures = new LevelTextures(res, lv.Header, init, Layout);
                int rows = LevelTextures.Rows(lv.Header);

                foreach (var f in Faces.Where(f => f.level == index))
                {
                    int dx = f.wx - f.fx, dy = f.wy - f.fy;
                    if (Math.Abs(dx) + Math.Abs(dy) != 1 || !lv.At(f.fx, f.fy).IsOpen || lv.At(f.wx, f.wy).IsOpen)
                    {
                        problems.Add($"level {index} {f.name}: ({f.fx},{f.fy}) -> ({f.wx},{f.wy}) is not open -> wall neighbours");
                        continue;
                    }
                    int type = lv.At(f.wx, f.wy).WallType;
                    int face = LevelTextures.FaceTowards(-dx, -dy);
                    var wf = lv.Header.WallTypes[type].Faces[face];
                    int nl = LevelTextures.Number(wf, 0, 0), nr = LevelTextures.Number(wf, 0, 1);
                    int ul = LevelTextures.Number(wf, 1, 0), ur = LevelTextures.Number(wf, 1, 1);
                    bool upperChecked = rows == 2 && f.ul >= 0;
                    if (nl != f.l || nr != f.r || (upperChecked && (ul != f.ul || ur != f.ur)))
                        problems.Add($"level {index} {f.name}: textures lower {nl}|{nr}" + (upperChecked ? $" upper {ul}|{ur}" : "") +
                                     $", expected {f.l}|{f.r}" + (upperChecked ? $" upper {f.ul}|{f.ur}" : ""));

                    // Expected image as FacePixelCheck builds it: upper row above lower, top row first.
                    int w = FaceWidth, h = RowTexels * rows;
                    var image = new byte[w * h * 4];
                    for (int i = 0; i < w * h; i++) Buffer.BlockCopy(Clear, 0, image, i * 4, 4);
                    for (int r = 0; r < rows; r++)
                    for (int half = 0; half < 2; half++)
                    {
                        int entry = textures.WallEntry(type, face, r, half);
                        if (entry < 0) { problems.Add($"level {index} {f.name}: row {r} half {half} not resolved"); continue; }
                        Paste(HalfImage(res, entry, pal), image, w, (rows - 1 - r) * RowTexels, half * 64);
                    }

                    int overlays = 0;
                    foreach (var rec in lv.Records)
                    {
                        if (!IsOverlayKind(rec.Kind) || rec.X != f.wx || rec.Y != f.wy || rec.Face != face) continue;
                        int oEntry = textures.ShapeEntry(rec.Overlay);
                        int oRow = OverlayRow(rec.Row);
                        if (oEntry < 0 || oRow >= rows) continue;
                        overlays++;
                        Paste(HalfImage(res, oEntry, pal), image, w, (rows - 1 - oRow) * RowTexels, OverlayHalf(rec.Row) * 64);
                    }
                    if (overlays != f.overlays)
                        problems.Add($"level {index} {f.name}: {overlays} overlay(s), expected {f.overlays}");

                    items[$"level {index:D2} face {f.name}"] = $"type {type} face {face} {w}x{h} {GameData.Hash(image)}";
                }

                foreach (var fl in Floors.Where(f => f.level == index))
                {
                    int entry = textures.TileEntry(lv.Header.FloorTile);
                    if (entry < 0) { problems.Add($"level {index} floor ({fl.x},{fl.y}): tile {lv.Header.FloorTile} not resolved"); continue; }
                    byte[] tile = WallTexture.Decode(res, res.Entries[entry], Layout).Image.ToRgba(pal);
                    items[$"level {index:D2} floor ({fl.x},{fl.y})"] = $"tile {lv.Header.FloorTile} entry {entry} {GameData.Hash(tile)}";
                }
            }

            Assert.That(problems, Is.Empty, "named faces differ from FacePixelCheck's expectations");
            GameData.MatchGoldens("menzo faces", items);
        }

        /// <summary>Copies the opaque pixels of a 64 x 192 half-row image into the face image.</summary>
        static void Paste(byte[] half, byte[] image, int w, int y0, int x0)
        {
            for (int y = 0; y < RowTexels; y++)
            for (int x = 0; x < 64; x++)
            {
                int s = (y * 64 + x) * 4;
                if (half[s + 3] == 0) continue;
                Buffer.BlockCopy(half, s, image, ((y0 + y) * w + x0 + x) * 4, 4);
            }
        }

        /// <summary>As FacePixelCheck.HalfImage: a wall texture, or a column shape from its canvas's top-left (alpha 0 = cut out).</summary>
        static byte[] HalfImage(ResFile res, int entry, Palette pal)
        {
            var e = res.Entries[entry];
            if (!Layout.IsShape(e)) return WallTexture.Decode(res, e, Layout).Image.ToRgba(pal);
            var r = ResCompression.Decode(res.ReadPayload(e), e.Compression, (int)e.DecodedSize, out byte[] data);
            if (!r.Ok) throw new InvalidDataException($"entry {entry}: {r.Message}");
            var o = new byte[64 * RowTexels * 4];
            if (ColumnShape.IsStub(data)) return o;
            var s = ColumnShape.Decode(data);
            byte[] src = s.ToRgba(pal);
            for (int y = 0; y < Math.Min(RowTexels, s.Height); y++)
                Buffer.BlockCopy(src, y * s.Width * 4, o, y * 64 * 4, Math.Min(64, s.Width) * 4);
            return o;
        }
    }
}
