// SPDX-License-Identifier: GPL-3.0-only
// After loading, nothing of the game that ran is left (GameState.ReadSave, the games' Loading and Loaded).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;
using DreamForge.Tests.World;
using NUnit.Framework;

namespace DreamForge.Tests.State
{
    public class LoadedStateTests
    {
        // ------------------------------------------------------------------ the games

        // Another start of the game with the data of the player's copy.
        static GameState Shipped(GameProfile game) => GameWorld.Create(game, LevelsFile.Open(GameData.Require(game.Key, "LEVELS.DAT")), name => File.ReadAllBytes(GameData.Require(game.Key, name)));

        const int Level = 3, Types = 0x100;

        // Another start of the game without its data: its own rules, tables and layouts, and a small level made up here.
        static GameState MadeUp(GameProfile game)
        {
            var w = game.World;
            var g = new GameState
            {
                SaveLayout = game.Saves, LevelLayout = game.Levels, SaveScreen = w.SaveScreen, Numbers = w.Numbers ?? new WorldNumbers(), Clicks = game.Clicks ?? new ClickTables(),
                Controls = game.Screen?.Controls, InventoryLayout = w.Inventory, DialogueLayout = w.Dialogue, TitleLayout = w.Title, Spells = w.Spells ?? new SpellTables(),
                Combat = w.Combat ?? new CombatTables(), ViewLayout = game.View, FrameTicks = w.FrameTicks, View = ViewTables.Parse(TestWorld.Sintab()),
                MonsterTypes = Enumerable.Range(0, Types).Select(_ => new MonsterType { AttackSides = 1 }).ToArray(),
                FixtureRadius = new int[Types], FixtureHeight = new int[Types], FixtureFrames = new int[Types],
                LevelSource = n => MadeUpLevel(game, n == Level ? 0 : 1), DrawTables = new DrawTables(),
                SkyObjects = Enumerable.Range(0, 8).Select(_ => new[] { new SkyObject((short)(game.View?.SunPicture ?? 0), 0, 40, 40) }).ToArray(),
            };
            g.SetItemTables(w.Items);
            g.Automap.Layout = w.Automap;
            g.Story = w.Story(g);
            return g;
        }

        static Level MadeUpLevel(GameProfile game, int sky)
        {
            var lv = TestWorld.NewLevel();
            lv.Layout = game.Levels;
            lv.Header.Sky = (byte)sky;
            lv.HeaderBytes = new byte[game.Levels.HeaderSize];
            lv.HeaderBytes[1] = (byte)lv.Header.Width;
            lv.HeaderBytes[3] = (byte)lv.Header.Height;
            lv.Header.WallTypes = Enumerable.Range(0, 64).Select(_ => new WallType()).ToArray();
            lv.NpcSpawns = new[] { new Spawn { Type = 1, X = 4, Y = 3 } };
            return lv;
        }

        // The shipped start save.
        static SaveGame StartSave(GameProfile game)
        {
            var saves = DataPaths.SaveFiles(GameData.Require(game.Key, "INIT"), DataPaths.Folders(game.Key, null));
            if (saves.Count == 0) Assert.Ignore($"no start save of '{game.Key}'");
            return SaveGame.Open(saves[0], game.Saves);
        }

        // ------------------------------------------------------------------ what may differ

        // What the walk leaves out: read from the game's files or set by its rules when it starts, and the player's options,
        // which no save holds. Neither is changed: a load works by them.
        static readonly string[] LeftOut =
        {
            "View", "FixtureRadius", "FixtureHeight", "FixtureFrames", "MissileTypes", "PaletteSetByLevel", "PictureSetByLevel", "ItemTypes", "DrawTables", "Items", "Numbers", "Combat", "Spells",
            "Clicks", "Controls", "LevelLayout", "SaveLayout", "ViewLayout", "RegionData", "FrameTicks", "FigurePace", "HandPace", "WorldSoundBase", "UiSoundBase", "MonsterSoundBase",
            "CombatSoundBase", "MissileShapeBase", "OptionsLayout", "InventoryLayout", "DialogueLayout", "TitleLayout", "SaveScreen", "SaveStore", "Art", "Automap.Layout", "Automap.FileFolder",
            "Dialogue.Rules", "Dialogue.ResBase", "Dialogue.ScriptBase", "Dialogue.VoiceSoundBase", "Dialogue.ScriptSoundBase", "Dialogue.MusicBase",
            "Motion.Accel", "Motion.Decel", "Motion.Limit", "Style", "prophet: Story.plainTypes",
            "Options", "StepMovement", "SkyOption", "Distancing", "Input.DoubleClickSpeed", "Sound.Enabled", "Sound.PlayerVolume", "Music.Enabled", "Music.PlayerVolume", "Music.FadeTime",
        };

        // What play writes only a few fields of: compared, but changed by hand (UseTypes), or not at all.
        static readonly string[] LeftAlone = { "MonsterTypes", "SkyObjects", "Rays.Level" };     // Rays.Level: as in a load in the same level, where nothing else starts the view anew

        // What a load leaves as the running game had it, and why nothing of the old game is seen by it. "game: path" is for one
        // game alone, a path stands for all that hangs on it, "a[]" for every element. A new field that stays is named here or is
        // reset by GameState.ReadSave or the game's Loading and Loaded.
        static readonly (string Paths, string Why)[] Stays =
        {
            ("Clock.BootTicksAtZero, Clock.FrameMark, Clock.Running, Clock.Stack, Clock.Depth, WorldActive",
             "the computer's clock, and what holds the game's clock and the world, which each holder lets go itself"),
            ("Input.Held, Input.HeldCount, Input.Key, Input.LastMoveKey, Input.Shift, Input.SystemFlags, Input.EscapePressed, Input.EscapeInWait, Input.TextEntry, Input.KeyBetweenPolls, Input.BetweenPolls, " +
             "Input.PolledSinceWait, Input.PeekedSinceWait, Input.KeepsKey, PauseRequested, MenuRequest",
             "the keyboard as it is: keys held down stay held (DF-E726)"),
            ("Input.PointerMode, Input.PointerShown, Input.PointerRow, Input.PointerCol, Input.PointerButtons, Input.SavedRow, Input.SavedCol, Input.CallbackRow, Input.CallbackCol, Input.CallbackButtons, " +
             "Input.MotionRow, Input.MotionCol, Input.DriverRow, Input.DriverCol, Input.PressRow, Input.PressCol, Input.PressedBetweenPolls, Input.MovePanelActive, Input.ViewZoneActive, Input.SightKind, Input.SightIndex, Input.MouseLook, Input.Looking",
             "the mouse as it is"),
            ("Input.KeyPresses, Input.ButtonPresses", "counts that go on: a wait compares them with their own value at its begin"),
            ("Input.ClickRing, Input.ClickHead, Input.ClickTail, Input.ClickDeferRow, Input.ClickDeferCol, Input.ClickDeferDeadline",
             "places in the click ring and of the waiting click; both are empty after a load"),
            ("Motion.Forward, Motion.Turn, Motion.Strafe, Motion.IntentA, Motion.IntentB, Motion.PreviousX, Motion.PreviousY", "set each frame before they are read"),
            ("Screen, Scene, DrawList, Rays.Frames, WallSwaps, FiguresChanged, HeldChanged, WallsChanged, EngineMenuRequests, ScreenPalette, ScreenPaletteDimmed, PaletteFadesIn, PaletteFadesOut, " +
             "FilmPalette, FilmPaletteVersion, FilmHidesPointer, Events",
             "what is on the screen or on its way there, drawn anew with the next frame, and the counts that tell the presentation of a change"),
            ("Music, Sound.Playing, Sound.PlaysOut, Sound.LengthUnknown, Sound.SampleStart, Sound.SampleLength, Sound.Slots[].Priority, Sound.Slots[].Volume", "what sounds, which the level's music and the next sample follow"),
            ("MenuOpen, Overlay, ViewOverlay, RedrawOverlayGroup, RedrawOverlayPicture, ViewSlide, PartyTeleported, menzo: Story.FromWorldMap", "on only while a sequence runs that nothing can be loaded in, and that switches it off itself"),
            ("Dialogue.Id, Dialogue.Script, Dialogue.Pc, Dialogue.Done, Dialogue.Abort, Dialogue.MenuActive, Dialogue.InCall, Dialogue.FrameMark, Dialogue.LocalFlags, Dialogue.ChainPlace, Dialogue.LeftOut, " +
             "Dialogue.LastVariant, Dialogue.PictureBase, Dialogue.VoiceBase, Dialogue.Field, Dialogue.Timers, Dialogue.Answers, Dialogue.AnswerTexts, Dialogue.TextRemap, Dialogue.Greyed, Dialogue.StepsInTick, " +
             "Dialogue.StepsTick, Dialogue.HandoverItems, Dialogue.HandoverIdentified, Dialogue.HandoverBonus, prophet: Story.SpeakerCol, prophet: Story.SpeakerRow",
             "set when a conversation begins, or by it before it is read"),
            ("Dialogue.Speaker, Dialogue.AnswerCount, Dialogue.TextBase", "no conversation resets them, kept as in the original (DF-E17, DF-E18)"),
            ("Automap.Level, Automap.Live, Automap.Width, Automap.Height, Automap.Cells, Automap.OriginX, Automap.OriginY, Automap.Title, Automap.Notice, Automap.NoticeSince, Automap.ScrollCommand, " +
             "Automap.ShowMemory, Automap.FloorSeed, Automap.BorderSeed, menzo: Story.Map.Lit, prophet: Story.PickedCell",
             "set when the map opens"),
            ("Automap.ShowNotes, menzo: Story.Map.AreaView", "how the player last looked at the map, from one opening to the next (DF-E483)"),
            ("DescMessage, DescMessageText, DescMessageUntil, PanelSelected, PanelY, SpellSlots, SpellBook, SpellPanelLines, SpellPanelMember", "set when the inventory, the book or the panel opens"),
            ("MessageText", "read only while a message is pending, and none is"),
            ("ProgramGerman", "the program's language, which the presentation sets with each frame's input"),
            ("PauseKey", "the player's key for the pause, which the presentation sets with each frame's input"),
            ("WalkingPace, Enemies, PauseOnSight, Autosaves", "the player's settings of the rules, which no save holds and the presentation sets (ALoadLeavesThePlayersSettings)"),
            ("ActiveHand", "the hand last used, which no save holds, moved on where it can do nothing"),
            ("Random, FigurePaceRest, prophet: Story.desertSong", "counts that go on: the random numbers, the part of a figures' step, the desert's two songs in turn"),
            ("prophet: Story.FlashPicture, prophet: Story.FlashAngle", "set when the next lightning begins"),
            ("ShadeZone, strahd: Flash, menzo: Flash, strahd: PartyHeight, strahd: FaceLight, strahd: WorldMapPending, prophet: WorldMapPending, strahd: Rays.Near, menzo: Rays.Cells, prophet: Rays.Cells", "this game has no such thing, or sets it each frame"),
        };

        static Character Zeroed(SaveLayout layout) => Character.Parse(new byte[layout.RecordSize], 0, layout);

        // ------------------------------------------------------------------ the test

        /// <summary>
        /// A save loaded into a game in which every field has another value leaves the same state as loaded into a new one:
        /// GameState and all that hangs on it, private fields and the games' own rules too, found by reflection. Not all of it
        /// can be the same (<see cref="Stays"/>). With the level in the save and with the level from
        /// LEVELS.DAT, in a world made up here and, where there is one, in that of the player's copy.
        /// </summary>
        [Test]
        public void NothingOfTheRunningGameIsLeft([Values("strahd", "menzo", "prophet")] string key, [Values] bool shipped, [Values] bool levelInTheSave)
        {
            var game = GameProfile.All.First(p => p.Key == key);
            GameState New() => shipped ? Shipped(game) : MadeUp(game);
            var slot = Slot(game, New, shipped, levelInTheSave);
            var used = New();
            var fresh = New();
            Load(used, slot);
            var another = new StateWalk(New());
            var shared = another.Met.Where(m => m.Key is not GameState).ToDictionary(m => m.Key, m => m.Value, another.Met.Comparer);
            var leftOut = LeftOut.SelectMany(p => PathsOf(p, key)).ToArray();
            StateWalk Walk(GameState g) => new StateWalk(g, path => leftOut.Any(p => Within(path, p)), path => LeftAlone.Any(p => Within(path, p)), shared);

            Walk(used).ChangeAll();
            UseTypes(used, key);
            used.Random.Seed(1);        // what a load rolls is no leftover
            fresh.Random.Seed(1);
            Load(used, slot);
            Load(fresh, slot);
            Assert.That(used.Input.ClickHead, Is.EqualTo(used.Input.ClickTail), "no click waits");
            var got = Walk(used).Values;
            var want = Walk(fresh).Values;

            var may = Stays.SelectMany(l => PathsOf(l.Paths, key)).ToArray();
            var left = got.Keys.Union(want.Keys).Where(p => got.GetValueOrDefault(p) != want.GetValueOrDefault(p) && !may.Any(m => Within(p, m))).OrderBy(p => p, StringComparer.Ordinal)
                          .Select(p => $"{p}: {Short(got.GetValueOrDefault(p))} instead of {Short(want.GetValueOrDefault(p))}").ToList();
            var gone = may.Where(m => !got.Keys.Any(p => Within(p, m))).Concat(leftOut.Concat(LeftAlone).Where(m => !another.Values.Keys.Any(p => Within(p, m)))).ToList();
            Assert.That(left, Is.Empty, "the running game is left in these fields (reset them in the load, or name them in Stays with the reason)");
            Assert.That(gone, Is.Empty, "listed, but no field of the state");
        }

        /// <summary>
        /// DF-E733: a load, from the load screen by a click on the slot's button or as the quick load, drops the effects that
        /// wait to be played. No button of a load queues one itself: what is heard of it, the beep after the quick load, comes
        /// all the same, and a sample played before goes on.
        /// </summary>
        [Test]
        public void WhatWaitsToBePlayedIsDropped([Values("strahd", "menzo", "prophet")] string key, [Values] bool quick)
        {
            const int playing = 7, first = 5, second = 6;
            var game = GameProfile.All.First(p => p.Key == key);
            var g = MadeUp(game);
            var store = Slot(game, () => MadeUp(game), false, true);
            store.ReplaceSlot(SaveGames.QuickSlot, store.ReadSlot(1).ToDictionary(f => f.Key, f => f.Value));
            g.SaveStore = store;
            (g.Input.PointerRow, g.Input.PointerCol) = (g.SaveScreen.FirstRow + 2, g.SaveScreen.ButtonCol + 4);
            SoundQueue.Play(g, playing);
            SoundQueue.Queue(g, first, SoundQueue.FullVolume, 0, 1);
            SoundQueue.Queue(g, second, SoundQueue.FullVolume, 1, 1);
            var result = new Out<int> { Value = SaveScreens.Failed };
            TestWorld.RunClicking(g, quick ? SaveScreens.QuickLoad(g) : SaveScreens.Load(g, g.SaveScreen, store, result));
            if (!quick) Assert.That(result.Value, Is.EqualTo(SaveScreens.Done));
            Assert.That(g.Level, Is.EqualTo(Level), "loaded");
            SoundQueue.Flush(g);
            var events = new List<GameEvent>();
            while (g.Events.TryTake(out var e)) events.Add(e);
            Assert.That(events.Where(e => e.Kind == GameEventKind.PlaySample).Select(e => e.Sound.Sample), Is.EqualTo(new[] { playing }));
            Assert.That(events.Any(e => e.Kind == GameEventKind.StopSample), Is.False, "what sounds goes on");
            Assert.That(events.Count(e => e.Kind == GameEventKind.Beep), Is.EqualTo(quick && g.SaveScreen.QuickBeep ? 1 : 0));
        }

        /// <summary>
        /// In a night of the running game: a change of level under another sky leaves the sun standing there (DF-E56, kept as in
        /// the original), a load shows the first night picture, whichever the running game was at, the same with every load
        /// (DF-E734).
        /// </summary>
        [Test]
        public void ALoadedNightHasItsPictureAnotherLevelsKeepsTheSun([Values("strahd", "menzo", "prophet")] string key)
        {
            var game = GameProfile.All.First(p => p.Key == key);
            var slot = Slot(game, () => MadeUp(game), false, false);
            var g = MadeUp(game);
            g.SkyNextNightPicture = 5;
            for (int m = 0; m < GameState.PartySize; m++) g.Party[m] = Zeroed(game.Saves);
            g.PartyX = g.PartyY = TestWorld.Fx(5, 0x8000);
            int Shown(int sky) => g.SkyObjects[sky][0].Picture;
            TestWorld.RunClicking(g, g.EnterLevel(Level + 1));
            Assert.That((Shown(1), Shown(0)), Is.EqualTo((5, game.View.SunPicture)), "a night picture where the night began");
            TestWorld.RunClicking(g, g.EnterLevel(Level));
            Assert.That(Shown(0), Is.EqualTo(game.View.SunPicture), "DF-E56: the sun, on the way into another level");
            for (int load = 1; load <= 2; load++)
            {
                Load(g, slot);
                Assert.That((Shown(0), g.SkyNightPicture, g.SkyNextNightPicture), Is.EqualTo((0, 0, 1)), $"load {load}");
            }
        }

        /// <summary>The player's settings of the rules come in by their event, a load leaves them, and in the original's style they are as without them.</summary>
        [Test]
        public void ALoadLeavesThePlayersSettings()
        {
            var game = GameProfile.All.First();
            var g = MadeUp(game);
            (int, EnemyPace, bool, bool) Now() => (g.WalkingPaceNow, g.EnemiesNow, g.PauseOnSightNow, g.AutosaveNow);
            var without = (100, EnemyPace.Normal, false, false);
            Assert.That(Now(), Is.EqualTo(without));
            ((IRunnerHooks)g).Input(InputEvent.Rules(150, EnemyPace.VerySlow, false, true));
            Assert.That(Now(), Is.EqualTo((150, EnemyPace.VerySlow, false, true)));
            ((IRunnerHooks)g).Input(InputEvent.Rules(70, EnemyPace.Slow, true, true));
            Load(g, Slot(game, () => MadeUp(game), false, true));
            Assert.That(Now(), Is.EqualTo((70, EnemyPace.Slow, true, true)), "loaded");
            g.UseStyle(PlayStyle.Original);
            Assert.That(Now(), Is.EqualTo(without), "the original's style");
            g.UseStyle(PlayStyle.Modern);
            Assert.That(Now(), Is.EqualTo((70, EnemyPace.Slow, true, true)), "and back");
        }

        // The paths of a list entry that hold for a game: "a, b" for all, "menzo: a" for one.
        static IEnumerable<string> PathsOf(string paths, string game) =>
            paths.Split(", ").Select(p => p.Split(": ")).Where(p => p.Length == 1 || p[0] == game).Select(p => p[^1]);

        // A path is the given one or hangs on it; "a[]" in the given one is every element.
        static bool Within(string path, string of)
        {
            if (of.Contains("[]")) path = Regex.Replace(path, @"\[[^]]*\]", "[]");
            return path.StartsWith(of, StringComparison.Ordinal) && (path.Length == of.Length || path[of.Length] is '.' or '[');
        }

        // What the games write into their figure types: Stone Prophet by how strong the party is, Menzoberranzan the pictures of the one that comes in.
        static void UseTypes(GameState g, string game)
        {
            foreach (var t in g.MonsterTypes)
                if (game == "prophet") { t.HitDice++; t.Xp++; t.ToHit++; if (t.AttackSides != 0) t.AttackSides++; }
            if (game == "menzo") g.TypeNumbered(0xd).ImageBase++;
        }

        static string Short(string s) => s == null ? "nothing" : s.Length > 60 ? s.Substring(0, 60) + "..." : s;

        static MemorySaveStore Slot(GameProfile game, Func<GameState> New, bool shipped, bool levelInTheSave)
        {
            var g = New();
            if (shipped) TestWorld.RunClicking(g, GameWorld.Start(g, StartSave(game)));
            else
            {
                for (int m = 0; m < GameState.PartySize; m++) g.Party[m] = Zeroed(game.Saves);
                g.NpcTemplates = Enumerable.Range(0, game.Saves.BuiltIns).Select(_ => Zeroed(game.Saves)).ToArray();
                g.PartyX = g.PartyY = TestWorld.Fx(5, 0x8000);
                TestWorld.RunClicking(g, g.EnterLevel(Level));
            }
            var store = new MemorySaveStore();
            var files = SaveGames.Files(g, "SAVED").ToDictionary(f => f.Key, f => f.Value);
            if (!levelInTheSave) files = files.Where(f => f.Key == SaveGames.SaveFile).ToDictionary(f => f.Key, f => f.Value);
            store.ReplaceSlot(1, files);
            return store;
        }

        static void Load(GameState g, ISaveStore store)
        {
            var loaded = new Out<bool>();
            TestWorld.RunClicking(g, SaveGames.Load(g, store, 1, loaded));
            Assert.That(loaded.Value, Is.True, "loaded");
        }
    }
}
