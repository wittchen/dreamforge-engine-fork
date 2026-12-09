// SPDX-License-Identifier: GPL-3.0-only
// Test form of Runtime/Diagnostics/ShapeHashLogger: every column shape (EH type 6) in RES4 and RES3 of
// Menzoberranzan, decoded and hashed (RGBA with palette 0, and mask plus index), compared with local goldens.
using System;
using System.Collections.Generic;
using System.IO;
using DreamForge.Formats;
using NUnit.Framework;

namespace DreamForge.Tests
{
    public class ShapeHashTests
    {
        [TestCase("RES4")]
        [TestCase("RES3")]
        public void MenzoShapesDecodeAsBefore(string fileName)
        {
            var pal = ColorsFile.Open(GameData.Require("menzo", "COLORS")).Get(0);
            var res = ResFile.Open(GameData.Require("menzo", fileName));
            var items = new Dictionary<string, string>();
            foreach (var e in res.Entries)
            {
                if (e.Kind != ResEntryKind.Eh || e.Type != 6) continue;
                string value;
                try
                {
                    var r = ResCompression.Decode(res.ReadPayload(e), e.Compression, (int)e.DecodedSize, out byte[] data);
                    if (!r.Ok) throw new InvalidDataException(r.Message);
                    if (ColumnShape.IsStub(data)) value = "stub";
                    else
                    {
                        var s = ColumnShape.Decode(data);
                        value = s.DrawnPixels == 0
                            ? "empty"
                            : $"{s.Width}x{s.Height} {GameData.Hash(s.ToRgba(pal))} {GameData.Hash(s.MaskAndIndex())}";
                    }
                }
                catch (Exception ex) when (ex is InvalidDataException || ex is IOException)
                {
                    value = $"error {ex.GetType().Name}: {ex.Message}";
                }
                items[$"{e.Index:D5}"] = value;
            }
            Assert.That(items, Is.Not.Empty, $"{fileName} has no column shapes");
            GameData.MatchGoldens($"menzo shapes {fileName}", items);
        }
    }
}
