// SPDX-License-Identifier: GPL-3.0-only
// The sky of S's 3D view (view_draw_sky, sky_hourly_update, the sky colour in view_render_scene) and the original's
// random generator, on made-up pictures with values worked out by hand from revenloft-re (commit 10017b3), then on
// Strahd's INIT.
using System;
using System.IO;
using System.Linq;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;
using NUnit.Framework;

namespace DreamForge.Tests
{
    public class ViewSkyTests
    {
        static readonly ViewLayout View = StrahdsPossession.Profile.View;

        /// <summary>A saved hour 0xFFFF is a time the save has (23:00, sky_hourly_update), not "no save" (14:00).</summary>
        [Test]
        public void ANegativeSavedTimeIsTheSavesHour()
        {
            var layout = StrahdsPossession.Profile.Saves;
            var b = new byte[layout.PartyOffset + (SaveGame.PartySize + layout.BuiltIns) * layout.RecordSize + layout.Tail];
            BitConverter.GetBytes(unchecked((int)0xFFFF8000)).CopyTo(b, layout.TimeOfDayAt);
            var save = SaveGame.Parse(b, layout);
            Assert.That(RowShade.HourOf(RowShade.TimeOfDay(View, save)), Is.EqualTo(23), "hour 0xFFFF from the save");
            Assert.That(RowShade.TimeOfDay(View, null), Is.EqualTo(View.TimeWithoutSave), "no save");
            var withoutTime = new SaveLayout { RecordSize = layout.RecordSize, PartyOffset = layout.PartyOffset, BuiltIns = layout.BuiltIns, Tail = layout.Tail };
            Assert.That(RowShade.TimeOfDay(View, SaveGame.Parse(b, withoutTime)), Is.EqualTo(View.TimeWithoutSave), "a layout without the time of day");
        }

        /// <summary>The C library's rand from seed 1 gives 16838, 5758, 10113 (Watcom as every ANSI example generator).</summary>
        [Test]
        public void RandomFollowsTheLibrary()
        {
            var r = new OriginalRandom();
            Assert.That(new[] { r.Next(), r.Next(), r.Next() }, Is.EqualTo(new[] { 16838, 5758, 10113 }));
            r.Seed(1);
            Assert.That(r.Next(), Is.EqualTo(16838), "reseeding starts again");
        }

        /// <summary>
        /// 128 pixels per 36 degrees from column 0xA0, divided as C divides (towards zero): one degree to the right of the
        /// facing is (-128 + 18) / 36 = -3 (not -4), so column 163.
        /// </summary>
        [Test]
        public void ObjectsStandByTheirAngle()
        {
            Assert.That(ViewSky.Column(0, 0, 32), Is.EqualTo(144), "straight ahead, half its width to the left");
            Assert.That(ViewSky.Column(0, 1, 0), Is.EqualTo(163), "the division rounds towards zero");
            Assert.That(ViewSky.Column(10, 0, 8), Is.EqualTo(120), "10 degrees to the left: (1280 + 18) / 36 = 36");
        }

        /// <summary>By day object 0 is the sun at the hour's angle and row, by night the night picture.</summary>
        [Test]
        public void TheHourPlacesSunAndMoon()
        {
            var set = new SkySet { TileBase = 8, Objects = new[] { new SkyObject(0x18, 0, 32, 4), new SkyObject(29, 320, 128, 77) } };
            var day = ViewSky.ObjectsAt(set, View, 14, nightPicture: 2);
            Assert.That((day[0].Picture, day[0].Angle, day[0].Width, day[0].Row), Is.EqualTo(((short)0x18, (short)0, (short)32, (short)-70)));
            var night = ViewSky.ObjectsAt(set, View, 0, nightPicture: 2);
            Assert.That((night[0].Picture, night[0].Angle, night[0].Row), Is.EqualTo(((short)2, (short)0x2D, (short)0x19)));
            Assert.That(night[1].Picture, Is.EqualTo((short)29), "the other objects stay");
            Assert.That(set.Objects[0].Row, Is.EqualTo((short)4), "the set itself is not changed");
        }

        /// <summary>A picture <paramref name="w"/> x <paramref name="h"/> of one colour, as an EH type-1 entry with h one-row sprites.</summary>
        internal static Picture Plain(int w, int h, byte colour, byte transparent = 0xFF)
        {
            var e = new byte[5 + 8 + w * h];
            e[0] = (byte)'E'; e[1] = (byte)'H'; e[2] = 1; e[3] = 8;
            e[5] = (byte)h; e[6] = (byte)(h >> 8); e[7] = 1; e[9] = (byte)(w / 8); e[10] = transparent; e[11] = 0;
            for (int i = 0; i < w * h; i++) e[13 + i] = colour;
            return Picture.Of(SpriteSheet.Decode(e));
        }

        /// <summary>
        /// Facing 0 seeds the generator with 0: the first tiles are variants 0, 4, 2 (rand x 7 >> 15), each pixel the
        /// tile's colour minus the light level (3). Object 0, the sun at 7:00 (angle 0, screen row 120), is shaded by half
        /// the level; object 1 (picture 3, angle 10) by the level; object 2 (picture 9 = tile base + 9, angle 350) is
        /// placed after wrapping by -360; the list ends at picture 0.
        /// </summary>
        [Test]
        public void CloudsAndObjectsAreDrawnAsTheOriginal()
        {
            const int Base = 100;
            var set = new SkySet
            {
                TileBase = Base,
                Objects = new[]
                {
                    new SkyObject(0x18, 0, 16, 4), new SkyObject(3, 10, 8, 10), new SkyObject(9, 350, 8, 20),
                    new SkyObject(0, 0, 0, 0), new SkyObject(5, 0, 8, 30),
                },
            };
            Picture Res(int e) =>
                e == Base + 9 ? Plain(8, 4, 60) : e >= Base && e < Base + 0x18 ? Plain(8, 128, (byte)e)
                : e == Base + 0x18 ? Plain(16, 8, 50) : e == 3 ? Plain(8, 4, 30) : e == 5 ? Plain(8, 4, 70) : default;
            var c = new IndexedCanvas(256, 256);
            ViewSky.Draw(c, set, ViewSky.ObjectsAt(set, View, 7, 0), Res, lightLevel: 3, facing: 0, View.SunPicture);
            int Px(int x, int y) => c.Px[y * 256 + x];
            Assert.That((Px(0, 0), Px(8, 50), Px(16, 127)), Is.EqualTo((Base + 0 - 3, Base + 4 - 3, Base + 2 - 3)), "tiles 0, 4, 2");
            Assert.That(Px(0, 128), Is.EqualTo(IndexedCanvas.Clear), "tiles end at the horizon");
            Assert.That((Px(120, 116), Px(135, 123)), Is.EqualTo((50 - 1, 50 - 1)), "the sun at column 152 - 32, row 120 - 4");
            Assert.That((Px(88, 6), Px(95, 9)), Is.EqualTo((30 - 3, 30 - 3)), "picture 3 at column 120 - 32, row 10 - 4");
            Assert.That(Px(159, 16), Is.EqualTo(60 - 3), "picture 9 + base at 191 - 32 after wrapping, row 20 - 4");
            Assert.That(Px(124, 26), Is.Not.EqualTo(70 - 3), "no object after picture 0 (it would stand at 156 - 32)");

            c = new IndexedCanvas(256, 256);
            ViewSky.Draw(c, set, Array.Empty<SkyObject>(), Res, lightLevel: 9, facing: 0, View.SunPicture);
            Assert.That(Px(0, 0), Is.EqualTo(Base + 8 - 8), "light 9: the darker tiles (base + 8), shaded by 8");

            c = new IndexedCanvas(256, 256);
            ViewSky.Draw(c, set, Array.Empty<SkyObject>(), Res, lightLevel: 3, facing: 270, View.SunPicture);
            Assert.That((Px(0, 0), Px(8, 0)), Is.EqualTo((Base + 5 - 3, Base + 1 - 3)), "facing 270 seeds 270: variants 5, 1");
        }

        /// <summary>The 9 levels whose ceiling byte is 0x2C show only the sky colour of their light level.</summary>
        [Test]
        public void SkyColourFillsTheUpperHalf()
        {
            var c = new IndexedCanvas(256, 256);
            ViewSky.Fill(c, View, 4);
            Assert.That((c.Px[0], c.Px[127 * 256 + 255], c.Px[128 * 256]), Is.EqualTo((0x28, 0x28, IndexedCanvas.Clear)));
        }

        /// <summary>
        /// S's INIT holds two sky sets after its 0x24 fixture and missile tables: tile bases 8 and 45, each starting with
        /// the sun (0x18, 32 wide) and ended by picture 0; level 22 (the quick start) and level 11 use them, the other 9
        /// levels with a sky show the sky colour.
        /// </summary>
        [Test]
        public void StrahdHasTwoSkySets()
        {
            var p = StrahdsPossession.Profile;
            var init = GameInit.Open(GameData.Require(p.Key, "INIT"), p.Init);
            Assert.That(init.Warnings, Is.Empty);
            Assert.That(init.SkySets.Select(s => s.TileBase), Is.EqualTo(new[] { 8, 45 }));
            foreach (var s in init.SkySets)
            {
                Assert.That((s.Objects[0].Picture, s.Objects[0].Width), Is.EqualTo(((short)0x18, (short)32)), "the sun first");
                Assert.That(s.Objects[s.Objects.Length - 1].Picture, Is.EqualTo((short)0), "ended by picture 0");
            }
            var file = LevelsFile.Open(GameData.Require(p.Key, "LEVELS.DAT"));
            var sets = Enumerable.Range(0, file.Count).Select(i => (i, h: file.ReadLevel(i, p.Levels).Header))
                                 .Where(l => l.h.Sky != ViewLayout.NoSky && l.h.CeilingColour != View.SkyColourCeiling)
                                 .Select(l => (l.i, (int)l.h.Sky)).ToArray();
            Assert.That(sets.Select(l => l.i), Is.EquivalentTo(new[] { 11, 22 }), "levels drawing a sky set");
            Assert.That(sets.All(l => l.Item2 < init.SkySets.Length), Is.True, "their sets exist");
        }
    }
}
