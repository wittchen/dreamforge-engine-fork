// SPDX-License-Identifier: GPL-3.0-only
using DreamForge.Core;
using UnityEngine;

namespace DreamForge.World
{
    /// <summary>
    /// The hand for a game whose cursors have none (S): 16 x 32 pixels as the game's cursors, white and grey with a dark
    /// edge as they are. Drawn for the engine, no picture of a game.
    /// </summary>
    [NotOriginal(NotOriginalKind.Addition, "the owner, 25.12.2026: what is taken or used shows a hand, the speech bubble only who can be talked to; the original's S shows the bubble for both and nothing over a floor item")]
    static class HandPicture
    {
        static readonly string[] Rows =
        {
            "................",
            "......####......",
            "......#wl#......",
            "......#wl####...",
            "...####wl#wl#...",
            "...#wl#wl#wl#...",
            "...#wl#wl#wl#...",
            "...#wl#wl#wl####",
            "...#wl#wl#wl#wl#",
            "...#wl#wl#wl#wl#",
            "...#wl#wl#wl#wl#",
            "...#wl#wl#wl#wl#",
            "...#wl#wl#wl#wl#",
            "####wl#wl#wl#wl#",
            "#w##wl#wl#wl#wl#",
            "#ww#wl#wl#wl#wl#",
            "#ww#wl#wl#wl#wl#",
            "#ww#wwmwlmllmmm#",
            "##wwwwwwlllllmm#",
            ".#wwwwwlllllmmm#",
            ".#wwwwwlllllmmm#",
            ".##wwwlmmmmmmmm#",
            "..#wwwlllllmmmm#",
            "..#wwlllllmmmmm#",
            "..##wlllllmmmm##",
            "...##llllmmmmm#.",
            "....#llllmmmmm#.",
            "....##llllmmm##.",
            ".....#llllmmm#..",
            ".....#llllmmm#..",
            ".....#llllmmm#..",
            ".....#########..",
        };

        public static Texture2D Make()
        {
            int w = Rows[0].Length, h = Rows.Length;
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                px[(h - 1 - y) * w + x] = Rows[y][x] switch   // the texture's rows run bottom up
                {
                    '#' => new Color32(41, 41, 41, 255),
                    'w' => new Color32(235, 235, 235, 255),
                    'l' => new Color32(190, 190, 190, 255),
                    'm' => new Color32(135, 135, 135, 255),
                    _ => new Color32(0, 0, 0, 0),
                };
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                name = "Hand cursor", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave,
            };
            t.SetPixels32(px);
            t.Apply(false, true);
            return t;
        }
    }
}
