// SPDX-License-Identifier: GPL-3.0-only
// Named wall faces and floor cells of Menzoberranzan (the defaults of Runtime/Diagnostics/FacePixelCheck): the texture
// numbers the logger expects, each found in the resources, and for the floor cells a hash of the decoded tile.
using System;
using System.Collections.Generic;
using System.Linq;
using DreamForge.Formats;
using DreamForge.Games;
using NUnit.Framework;

namespace DreamForge.Tests
{
    public class FacePixelTests
    {
        // Same faces and expectations as FacePixelCheck's defaults: level, name, wall cell, open cell it is seen
        // from, texture numbers lower left|right and upper left|right (-1 = not checked).
        static readonly (int level, string name, int wx, int wy, int fx, int fy, int l, int r, int ul, int ur)[] Faces =
        {
            (1, "door, from inside",       6, 6,   6, 5,  10, 11, -1, -1),
            (1, "door, from outside",      6, 6,   6, 7,  10, 11, -1, -1),
            (1, "fireplace",               1, 4,   2, 4,  32, 33, -1, -1),
            (1, "shelves left",            4, 0,   4, 1,  30, 31, -1, -1),
            (1, "shelves right",           5, 0,   5, 1,  30, 31, -1, -1),
            (1, "cell (5,6) from inside",  5, 6,   5, 5,  19, 15, -1, -1),
            (1, "cell (5,6) from outside", 5, 6,   5, 7,  16, 19, -1, -1),
            (1, "dart board (11,5)",      11, 5,  10, 5,  16, 15, -1, -1),
            (1, "banner (2,2)",            2, 2,   3, 2,  15, 19, -1, -1),
            (1, "banner (6,1)",            6, 1,   6, 2,  15, 16, -1, -1),
            (18, "switch (0,15)",          0, 15,  1, 15,  0,  3, -1, -1),
            (18, "switch (35,4)",         35, 4,  34, 4,   1,  4, -1, -1),
            (0, "masked two-row (2,2)",    2, 2,   1, 2,  55, 54, 61, 60),
            (0, "heavily masked (65,62)", 65, 62, 64, 62, 63, 64, 60, 61),
        };

        static readonly (int level, int x, int y)[] Floors = { (1, 6, 3), (0, 1, 1) };

        static readonly TextureLayout Layout = Menzoberranzan.Profile.Textures;

        [Test]
        public void MenzoNamedFacesHaveTheirTexturesAndFloorsAreAsBefore()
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

                    for (int r = 0; r < rows; r++)
                    for (int half = 0; half < 2; half++)
                        if (textures.WallEntry(type, face, r, half) < 0) problems.Add($"level {index} {f.name}: row {r} half {half} not resolved");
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
            GameData.MatchGoldens("menzo floor tiles", items);
        }
    }
}
