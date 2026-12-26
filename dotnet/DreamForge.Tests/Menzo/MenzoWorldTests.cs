// SPDX-License-Identifier: GPL-3.0-only
// Menzoberranzan's world on the simulation with the game's files: the save read into the state, an exit and the world map
// that lead into other levels, and the boat's way.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;
using DreamForge.Tests.World;
using NUnit.Framework;

namespace DreamForge.Tests.Menzo
{
    public class MenzoWorldTests
    {
        static readonly GameProfile Menzo = Menzoberranzan.Profile;

        static byte[] Read(string name) => File.ReadAllBytes(GameData.Require(Menzo.Key, name));

        static GameState Start()
        {
            var g = GameWorld.Create(Menzo, LevelsFile.Open(GameData.Require(Menzo.Key, "LEVELS.DAT")), Read);
            TestWorld.RunClicking(g, GameWorld.Start(g, SaveGame.Open(GameData.RequireSave(Menzo.Key), Menzo.Saves)));
            return g;
        }

        static (int, int, int, int) Place(GameState g) => (g.Level, g.PartyX, g.PartyY, g.Facing);

        static int Middle(int cell) => cell << 16 | 0x8000;

        /// <summary>
        /// DF-E744: the passage of level 0xd past the one thing at (45, 7) and the pairs before and behind it is walked in both
        /// directions, with a run-up and from right before them, wherever the party stands across it.
        /// </summary>
        [TestCase(180, 9.5, 6.2)]
        [TestCase(180, 8.36, 6.2)]
        [TestCase(0, 5.6, 8.4)]
        [TestCase(0, 6.55, 8.4)]
        public void ThePassageOfLevel13IsWalkedInBothDirections(int facing, double from, double to)
        {
            foreach (int pace in new[] { 50, 100, 120 })
                for (int across = -0x2000; across <= 0x2000; across += 0x800)
                {
                    var g = Start();
                    TestWorld.RunClicking(g, LevelEntry.Enter(g, 0xd));
                    g.UseRules(pace, EnemyPace.Normal, false, false);
                    (g.PartyX, g.PartyY, g.Facing) = (Middle(45) + across, (int)(from * 0x10000), facing);
                    PartyMotion.ForgetCell(g);
                    for (int frame = 0; frame < 24; frame++)
                    {
                        g.Motion.Forward = -PartyDrive.FullForward * pace / 100;
                        TestWorld.Run(PartyMotion.MotionUpdate(g));
                    }
                    Assert.That(facing == 0 ? g.PartyY / 65536.0 - to : to - g.PartyY / 65536.0, Is.Positive, $"{pace} %, {across:x} across, stands at {g.PartyY / 65536.0:0.000}");
                }
        }

        /// <summary>The pictures on floors and ceilings: every one is a 64 x 64 texture of RES4, one alone hangs from a ceiling.</summary>
        [Test]
        public void FloorPicturesAreTextures()
        {
            var levels = LevelsFile.Open(GameData.Require(Menzo.Key, "LEVELS.DAT"));
            var res = ResFile.Open(GameData.Require(Menzo.Key, "RES4"));
            int first = Decals.TextureBase(Read("INIT"), Menzo.Levels.Decals.TextureBaseInitEntry);
            var all = Enumerable.Range(0, Menzo.LevelCount).SelectMany(n => Decals.Find(new CellObjects(levels.ReadLevel(n, Menzo.Levels)), Menzo.Levels.Decals, first)).ToList();
            Assert.That(all.Where(d => !Menzo.Textures.IsTile(res.Entries[d.Entry])), Is.Empty);
            Assert.That(all.Select(d => d.Entry - first).Distinct().Count(), Is.GreaterThan(1), "the number is the record's, not always the first");
            Assert.That((all.Count, all.Count(d => d.Ceiling)), Is.EqualTo((343, 1)));
        }

        [Test]
        public void TheSaveBecomesTheState()
        {
            var g = Start();
            Assert.That(Place(g), Is.EqualTo((1, Middle(6), Middle(4), 180)));
            Assert.That(g.Clock.TimeOfDay >> 16, Is.EqualTo(21));
            Assert.That(g.Here.Number, Is.EqualTo(1));
            Assert.That(g.PartyHeight, Is.EqualTo(0xD4));
        }

        /// <summary>Around the party of the save stand a figure and fixtures, and an item of another level is put before it (its own has none): what the list shows of each kind is a picture of RES3.</summary>
        [Test]
        public void WhatTheSavesPartySeesHasPictures()
        {
            var g = Start();
            var res = ResFile.Open(GameData.Require(Menzo.Key, "RES3"));
            var seen = new HashSet<(SpriteKind Kind, int Index)>();
            var levels = LevelsFile.Open(GameData.Require(Menzo.Key, "LEVELS.DAT"));
            var item = Enumerable.Range(0, levels.Count).SelectMany(n => levels.ReadLevel(n, Menzo.Levels).ItemSpawns).First();
            item.X = (short)(g.PartyX >> 16);
            item.Y = (short)((g.PartyY >> 16) + 1);
            g.Here.FloorItems.Add(LevelEntry.PlaceFloorItem(g, g.Here.Data, item));
            for (g.Facing = 0; g.Facing < 360; g.Facing += 45)
            {
                MenzoView.Update(g);
                SightCast.Cast(g);
                g.DrawList.Build(DrawScene.Of(g, g.DrawTables));
                for (int i = 0; i < g.DrawList.Count; i++)
                {
                    var e = g.DrawList[i];
                    string what = $"{e.Kind} {e.Index}, facing {g.Facing}";
                    Assert.That(e.Image, Is.LessThan(res.Entries.Count), what);
                    Assert.That(Menzo.Textures.IsShape(res.Entries[e.Image]), what);
                    if (e.UpperImage >= 0) Assert.That(Menzo.Textures.IsShape(res.Entries[e.UpperImage]), what);
                    var (first, pictures) = PicturesOf(g, e);
                    Assert.That(e.Image, Is.InRange(first, first + pictures - 1), $"{what}: one of its type's");
                    seen.Add((e.Kind, e.Index));
                }
            }
            Assert.That(seen.Select(s => s.Kind), Is.SupersetOf(new[] { SpriteKind.Monster, SpriteKind.Fixture, SpriteKind.FloorItem }));
        }

        /// <summary>The first RES3 picture of what a draw list entry shows, and how many its type has (a figure's attacks and death after its steps).</summary>
        static (int First, int Count) PicturesOf(GameState g, DrawEntry e)
        {
            int kind = g.DrawTables.SpriteBase[(int)e.Kind];
            if (e.Kind == SpriteKind.Monster)
            {
                var figure = g.TypeNumbered(g.Here.Monsters[e.Index].Type);
                return (kind + figure.ImageBase, figure.Views * figure.Frames + 9);
            }
            var type = e.Kind == SpriteKind.Fixture ? g.DrawTables.FixtureTypes[g.Here.Fixtures[e.Index].Type] : g.DrawTables.ItemTypes[g.Here.FloorItems[e.Index].Type];
            return (kind + type.ShapeBase, Math.Max(1, type.Views) * Math.Max(1, type.Frames));
        }

        /// <summary>An exit of the start level, touched by the party's step, leads into the middle of its record's cell, turned by its turn.</summary>
        [Test]
        public void AnExitLeadsIntoItsCell()
        {
            var g = Start();
            var exit = g.Here.Data.Records.First(r => r.Kind == CellObjects.KindTeleporter && r.Arg6 != g.Level);
            var to = ExitDestination.Of(exit, g.Here.Data.Layout.ExitTarget);
            g.PartyX = Middle(exit.X);
            g.PartyY = Middle(exit.Y);
            PartyMotion.ForgetCell(g);
            TestWorld.RunClicking(g, PartyMotion.Move(g, 0, 0));
            Assert.That(Place(g), Is.EqualTo((to.Level, Middle(to.X), Middle(to.Y), (180 + 45 * to.Turn) % 360)));
        }

        /// <summary>After an exit on open ground (level 50) the old level's cell is forgotten, so the first step leaves no cell of the new level (DF-E211).</summary>
        [Test]
        public void AnExitOnOpenGroundLeavesNoPreviousCell()
        {
            var g = Start();
            TestWorld.RunClicking(g, LevelEntry.Enter(g, 50));
            var exit = g.Here.Data.Records.First(r => r.Kind == CellObjects.KindTeleporter && r.Arg6 != g.Level && g.Here.Data.At(r.X, r.Y).IsOpen);
            g.PartyX = Middle(exit.X);
            g.PartyY = Middle(exit.Y);
            PartyMotion.ForgetCell(g);
            TestWorld.RunClicking(g, PartyMotion.Move(g, 0, 0));
            Assert.That((g.Level, g.Motion.LastCol, g.Motion.LastRow), Is.EqualTo(((int)exit.Arg6, -1, -1)));
        }

        [Test]
        public void AnExitToTheWorldMapAsksForTheMap()
        {
            var g = Start();
            TestWorld.RunClicking(g, LevelEntry.Enter(g, 40));
            var exit = g.Here.Data.Records.First(r => r.Kind == CellObjects.KindTeleporter && r.Arg6 == g.Numbers.WorldMapLevel);
            g.PartyX = Middle(exit.X);
            g.PartyY = Middle(exit.Y);
            PartyMotion.ForgetCell(g);
            TestWorld.Run(PartyMotion.Move(g, 0, 0));
            Assert.That((g.WorldMapPending, g.Level), Is.EqualTo((true, 40)));
        }

        /// <summary>A sidestep that leaves for the world map ends the frame's motion: no step forward from the old place.</summary>
        [Test]
        public void NoStepForwardAfterASidestepToTheWorldMap()
        {
            (int, int) After(int forward)
            {
                var g = Start();
                TestWorld.RunClicking(g, LevelEntry.Enter(g, 40));
                var exit = g.Here.Data.Records.First(r => r.Kind == CellObjects.KindTeleporter && r.Arg6 == g.Numbers.WorldMapLevel);
                g.PartyX = Middle(exit.X);
                g.PartyY = Middle(exit.Y);
                PartyMotion.ForgetCell(g);
                g.Motion.Strafe = 1;
                g.Motion.Forward = forward;
                TestWorld.Run(PartyMotion.MotionUpdate(g));
                Assert.That(g.WorldMapPending, Is.True);
                return (g.PartyX, g.PartyY);
            }
            Assert.That(After(-8), Is.EqualTo(After(0)));
        }

        /// <summary>The wall set picks the palette of the view and the screen (COLORS from 9 on), the level's number in INIT the pictures of the screen's frame; the last level has none there and takes its neighbour's.</summary>
        [TestCase(1, 9, 3)]
        [TestCase(16, 19, 4)]
        [TestCase(55, -1, 1)]
        public void ALevelHasItsWallsPaletteAndItsOwnFrame(int level, int palette, int pictures)
        {
            var g = Start();
            g.SetHeldItem(0x0f, 0);     // a light: without one the party sees other colours (MenzoHeightTests)
            TestWorld.RunClicking(g, g.Story.WorldStepAndRender());
            if (level != g.Level) TestWorld.RunClicking(g, LevelEntry.Enter(g, level));
            Assert.That(g.PictureSet, Is.EqualTo(pictures));
            if (palette >= 0) Assert.That(g.PaletteSet, Is.EqualTo(palette));
        }

        /// <summary>The item that belongs to level 9 is put there when its flag says so, and the flag holds for one arrival only.</summary>
        [Test]
        public void TheItemOfALevelLiesThereOnArrival()
        {
            var g = Start();
            g.SetQuestFlag(0x3c);
            TestWorld.RunClicking(g, LevelEntry.Enter(g, 9));
            Assert.That(g.Here.FloorItems.Count, Is.EqualTo(g.Here.Data.ItemSpawns.Length + 1));
            var item = g.Here.FloorItems[^1];
            Assert.That((item.Type, item.Col >> 16, item.Row >> 16), Is.EqualTo((0x147, 21, 4)));
            Assert.That(g.TestQuestFlag(0x3c), Is.Zero);
        }

        /// <summary>
        /// DF-E742: of the two jump potions of level 9 every one the party carries as it comes back lies at its place again,
        /// one it has drunk does not, also after a save and coming back once more; in the original's style they are gone.
        /// </summary>
        [TestCase(PlayStyle.Modern, 1, 1, 2)]
        [TestCase(PlayStyle.Modern, 2, 2, 2)]
        [TestCase(PlayStyle.Modern, 2, 1, 1)]
        [TestCase(PlayStyle.Modern, 2, 0, 0)]
        [TestCase(PlayStyle.Original, 1, 1, 1)]
        [TestCase(PlayStyle.Original, 2, 2, 0)]
        public void TheJumpPotionsCarriedOutLieAtTheirPlacesAgain(PlayStyle style, int taken, int carried, int after)
        {
            const int potion = 0x147, away = 8;
            var g = Start();
            g.UseStyle(style);
            TestWorld.RunClicking(g, LevelEntry.Enter(g, 9));
            var places = g.Here.Data.ItemSpawns.Where(s => s.Type == potion).Select(s => (s.X << 16 | s.XFraction, s.Y << 16 | s.YFraction)).ToArray();
            Assert.That(places.Length, Is.EqualTo(2));
            for (int k = 0; k < taken; k++) g.Here.FloorItems.RemoveAt(g.Here.FloorItems.FindIndex(i => i.Type == potion));
            if (carried > 0) g.SetHeldItem(potion, 0);
            if (carried > 1) g.Party[1].Items[PartyInventory.SlotKey] = potion;
            TestWorld.RunClicking(g, LevelEntry.Enter(g, away));
            var store = new MemorySaveStore();
            Assert.That(SaveGames.Save(g, store, 1, "potion"), Is.True);
            var loaded = new Out<bool>();
            TestWorld.RunClicking(g, SaveGames.Load(g, store, 1, loaded));
            Assert.That((loaded.Value, PartyInventory.CountItem(g, potion)), Is.EqualTo((true, carried)));
            for (int k = 0; k < 2; k++)
            {
                TestWorld.RunClicking(g, LevelEntry.Enter(g, 9));
                var lie = g.Here.FloorItems.Where(i => i.Type == potion).Select(i => (i.Col, i.Row)).ToArray();
                Assert.That((lie.Length, lie.Distinct().Count(), PartyInventory.CountItem(g, potion)), Is.EqualTo((after, after, 0)));
                Assert.That(lie, Is.SubsetOf(places));
                TestWorld.RunClicking(g, LevelEntry.Enter(g, away));
            }
        }

        /// <summary>A click on a place whose flag is not set does nothing; one on a place that is always open takes the party there.</summary>
        [Test]
        public void TheWorldMapTakesThePartyToAnOpenPlace()
        {
            var g = Start();
            g.ClearQuestFlag(0x46);
            g.WorldMapPending = true;
            var before = Place(g);
            var map = new SequenceRunner(MenzoWorldMap.Run(g), g);

            Click(g, map, row: 60, col: 270);
            Assert.That((g.WorldMapPending, Place(g)), Is.EqualTo((true, before)), "the place is closed");

            Click(g, map, row: 150, col: 30);
            Assert.That((g.WorldMapPending, Place(g)), Is.EqualTo((false, (45, Middle(12), Middle(2), 90))));
            Assert.That(g.UiScreen, Is.EqualTo(WorldClicks.ScreenView));
        }

        /// <summary>Back from the map into the level the party left it from, the level is entered anew: what flew there is gone.</summary>
        [Test]
        public void TheWorldMapEntersTheSameLevelAnew()
        {
            var g = Start();
            TestWorld.RunClicking(g, LevelEntry.Enter(g, 45));
            g.Missiles.Add(new PlacedObject());
            g.MissileCount = 1;
            g.WorldMapPending = true;
            Click(g, new SequenceRunner(MenzoWorldMap.Run(g), g), row: 150, col: 30);
            Assert.That((g.WorldMapPending, g.Level, g.MissileCount), Is.EqualTo((false, 45, 0)));
        }

        static void Click(GameState g, SequenceRunner map, int row, int col)
        {
            foreach (int buttons in new[] { 0, Mouse.ButtonLeft, 0 })
                for (int i = 0; i < 20 && map.Advance(10, null).Kind != RequestKind.Done; i++)
                {
                    g.Input.PointerRow = row;
                    g.Input.PointerCol = col;
                    g.Input.Buttons = buttons;
                }
        }

        /// <summary>The boat's way from its first place to its end, at places the program's table has as well.</summary>
        [TestCase(0, 10.875, 5.125)]
        [TestCase(250, 4.625, 67.625)]
        public void TheBoatFollowsItsWay(int frame, double col, double row)
        {
            Assert.That(MenzoBoat.PlaceAt(frame, out int x, out int y));
            Assert.That((x / 65536.0, y / 65536.0), Is.EqualTo((col, row)));
        }

        /// <summary>The boat's ends move over the view with the party's facing, 128 columns for 36 degrees.</summary>
        [TestCase(0, 18, 151)]
        [TestCase(180, 162, 24)]
        [TestCase(0, 90, null)]
        public void TheBoatsEndsStandWhereTheyLie(int direction, int facing, int? col) =>
            Assert.That(MenzoBoat.ColumnOf(direction, facing, 0x90, out int at) ? at : (int?)null, Is.EqualTo(col));

        [Test]
        public void TheBoatLetsThePartyOffAtTheEnd()
        {
            var g = new GameState();
            var boat = new MenzoBoat();
            boat.Start();
            int frames = 0;
            for (; boat.Rides && frames < 1000; frames++) boat.Step(g);
            Assert.That((frames, g.PartyX >> 16, g.PartyY >> 16), Is.EqualTo((429, 4, 112)));
        }
    }
}
