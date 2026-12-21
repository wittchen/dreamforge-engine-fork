// SPDX-License-Identifier: GPL-3.0-only
// The wall textures that change every frame (revenloft-re src/game/level/rules.c level_animate_wall_textures,
// src/app/code2/main_data.c g_wall_tex_swap): the swap table's groups and the two animated groups of three, with their
// second layer.
using System.Linq;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Tests.World;
using NUnit.Framework;

namespace DreamForge.Tests.View
{
    public class WallAnimationTests
    {
        static short[][] Tables() => Enumerable.Range(0, 4).Select(_ => new short[64]).ToArray();

        /// <summary>
        /// One frame: tables 0 and 2 go through the swap table once (0x15C to 0x15D, not on to 0x15E), table 1 keeps its
        /// texture; an animated texture steps within its group of three and its second layer follows 6 on. Three frames
        /// bring every group of three back; wall type 63 is never touched.
        /// </summary>
        [Test]
        public void TheWallTexturesGoRound()
        {
            var h = new LevelHeader { TextureTables = Tables() };
            var t = h.TextureTables;
            t[0][1] = 0x15c; t[1][1] = 0x15c; t[2][1] = 0xab;
            t[0][2] = 0x242; t[1][2] = 0x248; t[2][2] = 0x244; t[3][2] = 0x24a;
            t[0][3] = 0x247; t[2][3] = 0x245;
            t[0][4] = 0x241; t[2][4] = 0x248;
            t[0][63] = 0x242;

            StrahdMainLoop.AnimateWallTextures(h);
            Assert.That((t[0][1], t[1][1], t[2][1]), Is.EqualTo(((short)0x15d, (short)0x15c, (short)0xaa)), "swapped once, table 1 kept");
            Assert.That((t[0][2], t[1][2], t[2][2], t[3][2]), Is.EqualTo(((short)0x243, (short)0x249, (short)0x242, (short)0x248)), "the first group, its layer 6 on");
            Assert.That((t[0][3], t[1][3], t[2][3], t[3][3]), Is.EqualTo(((short)0x245, (short)0x24b, (short)0x246, (short)0x24c)), "the second group");
            Assert.That((t[0][4], t[2][4], t[0][63]), Is.EqualTo(((short)0x241, (short)0x248, (short)0x242)), "outside the groups, and wall type 63");

            StrahdMainLoop.AnimateWallTextures(h);
            StrahdMainLoop.AnimateWallTextures(h);
            Assert.That((t[0][1], t[0][2], t[2][2], t[0][3], t[2][3]), Is.EqualTo(((short)0x15c, (short)0x242, (short)0x244, (short)0x247, (short)0x245)), "three frames: round");
        }

        /// <summary>
        /// What the presentation's built faces show: a built texture the frame changed shows its new texture, also when the
        /// same texture is kept in another entry (0x248 in table 0 before table 1, 0x15C in table 1 after table 0); after a full round every built texture shows itself.
        /// </summary>
        [Test]
        public void TheBuiltTexturesShowTheFrame()
        {
            var h = new LevelHeader { TextureTables = Tables() };
            var t = h.TextureTables;
            t[0][0] = 0x248; t[0][1] = 0x15c; t[1][1] = 0x15c; t[0][2] = 0x242; t[1][2] = 0x248;
            var built = DreamForge.Simulation.WallTextureFrames.Copy(t);
            var shown = new System.Collections.Generic.Dictionary<int, int>();
            StrahdMainLoop.AnimateWallTextures(h);
            DreamForge.Simulation.WallTextureFrames.Shown(built, t, shown);
            Assert.That((shown[0x15c], shown[0x242], shown[0x248], shown[0]), Is.EqualTo((0x15d, 0x243, 0x249, 0)));
            StrahdMainLoop.AnimateWallTextures(h);
            StrahdMainLoop.AnimateWallTextures(h);
            DreamForge.Simulation.WallTextureFrames.Shown(built, t, shown);
            Assert.That(shown.All(kv => kv.Key == kv.Value), Is.True, "round");
        }

        /// <summary>A frame of the world, as the game's sequences run it, steps the level's wall textures (world_step_and_render).</summary>
        [Test]
        public void AFrameAnimatesTheWalls()
        {
            var g = TestWorld.New(lv => { lv.Header.TextureTables = Tables(); lv.Header.TextureTables[0][1] = 0x242; });
            TestWorld.Run(g.Story.WorldStepAndRender());
            Assert.That(g.Here.Data.Header.TextureTables[0][1], Is.EqualTo((short)0x243));
            g.Here.Data.Header.TextureTables[0][1] = 0x244;
            Assert.That(g.Scene.WallTextures[0][1], Is.EqualTo((short)0x243), "the scene frame keeps what it drew");
        }
    }
}
