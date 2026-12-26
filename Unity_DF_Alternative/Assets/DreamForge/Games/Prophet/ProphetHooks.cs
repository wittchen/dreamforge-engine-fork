// SPDX-License-Identifier: GPL-3.0-only
// Stone Prophet: its own rules where the mechanics ask the game. The addresses are the original program's (prophet-code2).
using System;
using System.Collections.Generic;
using System.Linq;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public sealed class ProphetHooks : PlainStoryHooks, ITriggerHooks
    {
        readonly GameState g;

        /// <summary>A button pressed on the height bar is still held (<see cref="ProphetHeight.TakeBar"/>).</summary>
        public bool HeightBarHeld;
        /// <summary>The cells the party is still pushed on, and the way (<see cref="ProphetCells.Push"/>).</summary>
        public int PushLeft, PushAngle;
        public override bool PartyPushed => PushLeft > 0;
        /// <summary>The party is in the desert's edge, and where it harms, since when (<see cref="ProphetDesert"/>); it stands in foul air.</summary>
        public bool OnEdge, EdgeHarms, OnHazard;
        public int EdgeMark;
        /// <summary>The lightning in the sky: the frames it still has, which one it is, and when the next may come (<see cref="ProphetView"/>).</summary>
        public int FlashFrames, FlashPicture, FlashAngle, NextFlash;
        /// <summary>The food the party has taken from the one supply.</summary>
        public int RationsTaken;
        /// <summary>A stone or a spell moves the party just now (<see cref="ProphetItemUse"/>, <see cref="ProphetSpellCasts"/>): neither the sound of the crossing nor a line about the way.</summary>
        public bool MovedByStone;
        /// <summary>A spell asks for a cell on the map (<see cref="ProphetAutomapScreen"/>), and the one picked; the party found no room above it to leap.</summary>
        public bool PicksCell, NoRoomToLeap;
        public (int Level, int Row, int Col) PickedCell;
        /// <summary>The draughts against foul air drunk, and the walls changed by the item that changes them.</summary>
        public int CleanAirDrunk, ChangedWalls;
        /// <summary>The scroll against the figures of type 0x15 has been read (0x000951f4).</summary>
        public bool WardingRead;
        /// <summary>The state of <see cref="ProphetFilmsEnd"/>: its number, the game time it began at, the hours counted since, the last part of film 0x0b shown.</summary>
        public int EndState, EndBegan, EndHours, Film0BPart;
        /// <summary>Film 0x0b has begun: its music goes on through everything (<see cref="ProphetMusic"/>).</summary>
        internal bool EndHasBegun => EndState == ProphetFilmsEnd.State2;
        /// <summary>Item 0x94 was taken from the floor, and what follows has not come yet.</summary>
        internal bool Item94Taken;
        /// <summary>The great deeds of the party, which the story counts (0x0008a4c0).</summary>
        public int Deeds;
        /// <summary>The cell of the figure the party speaks with, for scene 0x15 (0x000a0c8c, 0x000a0c88).</summary>
        public int SpeakerCol, SpeakerRow;
        /// <summary>The second at which an enemy the party does not see came near (0x00094ecc); 0: none is (<see cref="ProphetMusic"/>).</summary>
        internal uint UnseenSince;
        /// <summary>The clock tick until which the box's song counts as heard (0x000951fc); 0: it does not. Never saved.</summary>
        internal uint MusicBoxUntil;
        public bool MusicBoxPlays => MusicBoxUntil != 0;
        /// <summary>The clock tick that ends the rule of figure type 0x36 (0x0008a4f4), and the game time at which companion 5's rule is due (0x0008a4fc); 0: neither.</summary>
        public uint Type36Until;
        public int Companion5Due;
        /// <summary>How often the item with a place in level 0x12 was used there (0x0008a4cc).</summary>
        public int UsedAtPlace;
        /// <summary>Counts the midnights up to the seventh, and those of all days.</summary>
        public int WeekDay, Days;

        /// <summary>The song the desert had last; the two come by turns (<see cref="LevelMusic"/>).</summary>
        int desertSong = SecondDesertSong;
        /// <summary>The song group of the level the party is in.</summary>
        public int LevelGroup => g.Here == null ? MusicState.None : g.Here.Data.Header.Music;

        /// <summary>The party falls through a pit into another level or place (0x0008f62c): it cries out there (<see cref="ProphetCells.Fallen"/>).</summary>
        internal bool Falls;

        bool loading, settled;
        int cameFrom = -1;

        public ProphetHooks(GameState state)
        {
            g = state;
            g.PartyHeight = g.Numbers.HeightOnFloor;
            g.BuildAutomapCells = ProphetAutomap.ForWork;
            g.OwnMenu = _ => g.Style == PlayStyle.Original ? ProphetSaveScreens.Menu(g) : MenuOverlay.Run(g, ProphetRest.Refuses);
            g.OwnOptions = ProphetSaveScreens.RunOptions;
            g.Dialogue.Rules = ProphetConversations.Rules();
            g.Dialogue.ScriptSoundBase = 0;
        }

        // ------------------------------------------------------------------ saves

        readonly ProphetSaves.Kept kept = new ProphetSaves.Kept();

        public override void Saving(SaveGame save)
        {
            MenzoAutomap.Remember(g, g.Here);
            ProphetSaves.Put(g, save, kept, this);
        }

        /// <summary>A save is taken over: nothing of the running game stays, and how strong the party was found is the save's.</summary>
        [PortedFrom("prophet-code2", "0x00017ff4")]
        [OriginalBug("DF-E503", "the figure types' values by how strong the party is were set only when a level was read for the first time and stood in no save: after a new start the figures of the levels known already were the weaker ones, " +
                                "and another game loaded in play had those of the game before",
                     "every load sets them by what the save holds (owner, 22 December 2026)", "0x0003a444, 0x0003a3f8, 0x000338d4")]
        [NotOriginal(NotOriginalKind.Addition, "a save without any level is the game's start: the party is looked at on its first level, as in a new game")]
        public override void Loading(SaveGame save)
        {
            loading = true;
            newLevel = !g.Levels.ContainsKey(save.Level);
            HeightBarHeld = MovedByStone = PicksCell = NoRoomToLeap = Item94Taken = Falls = false;
            HeldFastUntil = 0;
            poisonMark = 0;
            FlashFrames = NextFlash = 0;
            MusicBoxUntil = UnseenSince = 0;
            g.PendingStoryEvent = 0;
            FailedLocks.Clear();
            ProphetSaves.Take(g, save, kept, this);
            MusicPlayer.SetVolume(g, EndHasBegun ? ProphetFilms.FilmVolume : MusicState.StartVolume);
            settled = false;
            if (g.Levels.Count > 0) Settle(ProphetSaves.Difficulty(save));
        }

        /// <summary>The loaded party stands where it harms already, and its thieves know the lock they tried last, also from a save without the others (<see cref="ProphetSaves.Take"/>).</summary>
        public override void Loaded(SaveGame save)
        {
            loading = false;
            ProphetSaves.TakePlace(g, save, this);
            if (newLevel && g.Here != null) LightFigures(true);
            if (EndHasBegun) ProphetMusic.StartEnd(g);
            HandUse.SettleHand(g);
            if (g.Here != null)
            {
                ProphetDesert.StandIn(g, this);
                EdgeMark = g.Clock.GameClock;
                OnHazard = ProphetCells.IsHazard(g, g.PartyX >> 16, g.PartyY >> 16);
            }
            foreach (var c in g.Party)
                if (c != null && c.TriedLockCell > 0 && ThiefLevel(c) > 0) Remember(c, ThiefLevel(c), c.TriedLockLevel, c.TriedLockCell);
        }

        // ------------------------------------------------------------------ how strong the party is

        /// <summary>0 to 3 by the party's average level, once and for all when it comes to its first level.</summary>
        public int Difficulty { get; private set; }

        [PortedFrom("prophet-code2", "0x00043660")]
        int PartyStrength()
        {
            int levels = 0, classes = 0;
            foreach (var c in g.Party)
                for (int k = 0; c != null && !c.IsEmpty && k < Character.Classes; k++)
                    if (c.Levels[k] > 0 && c.ClassIds[k] >= 0 && c.ClassIds[k] < 6) { levels += c.Levels[k]; classes++; }
            int average = classes == 0 ? 0 : levels / classes;
            return average < 7 ? 0 : average < 9 ? 1 : average == 9 ? 2 : 3;
        }

        // The types' values as the game's files have them, which each game starts from.
        (int Dice, int Xp, int ToHit, int Sides)[] plainTypes;

        [PortedFrom("prophet-code2", "0x0003a444, 0x0003a3f8")]
        [OriginalBug("DF-E346", "a figure type grew harder to escape with every one of its figures a level read", "once for the type (owner, 22 December 2026)", "0x0003a3f8")]
        void Settle(int difficulty)
        {
            settled = true;
            plainTypes ??= Array.ConvertAll(g.MonsterTypes, t => (t.HitDice, t.Xp, t.ToHit, t.AttackSides));
            for (int i = 0; i < plainTypes.Length; i++) Set(i, plainTypes[i].Dice, plainTypes[i].Xp, plainTypes[i].ToHit, plainTypes[i].Sides);
            Difficulty = difficulty;
            if (Difficulty == 0)
            {
                Set(8, 6, 500, 15);
                Set(0xd, 8, 3000, 13, 8);
                Set(0x13, 8, 3000, 13);
            }
            else if (Difficulty == 3)
            {
                Set(8, 10, 2500, 11);
                Set(0xd, 16, 11000, 5, 0xc);
                Set(0x13, 16, 11000, 5);
            }
            if (Difficulty > 1) Set(0x10, 10, 6000, 11);
            foreach (var t in g.MonsterTypes) t.ToHit -= Math.Min(Difficulty, 2);
        }

        void Set(int type, int dice, int xp, int toHit, int sides = 0)
        {
            if (type >= g.MonsterTypes.Length) return;
            var t = g.MonsterTypes[type];
            t.HitDice = dice;
            t.Xp = xp;
            t.ToHit = toHit;
            if (sides != 0) t.AttackSides = sides;
        }

        // ------------------------------------------------------------------ levels

        [OriginalBug("DF-E699", "a party that a cell kept turning went on turning when a stone or a spell took it away, until it walked off another such cell",
                     "it ends with the way there, as a push does (owner, 23 December 2026)", "0x0004f644, 0x0004ec3c")]
        public override void LevelEntryFlags(int level)
        {
            if (!settled) Settle(PartyStrength());
            cameFrom = g.Level;
            PushLeft = 0;                   // DF-E343
            g.ViewSpin = 0;
        }

        /// <summary>The party keeps its height from level to level; one row of walls puts it on the floor, and a few ways lead out high above it.</summary>
        [PortedFrom("prophet-code2", "0x00034304")]
        public override IEnumerable<Request> SetPresence()
        {
            if (!loading)
            {
                if (g.Here.Data.Header.TwoRowsFlag != 0) g.PartyHeight = MenzoHeight.Floor;
                else if (cameFrom == 9 && (g.Level == ProphetDesert.Level || g.Level == 0x25 || g.Level == 0x26)) g.PartyHeight = MenzoHeight.Highest;
            }
            if (g.Level == ProphetDesert.Level && g.TestQuestFlag(0) != 0)
                foreach (var f in g.Here.Fixtures) if (f.Type == ProphetFilmsScenes.Desert) f.Type = ProphetFilmsScenes.DesertLater;
            ProphetPresence.Set(g, loading);
            yield break;
        }

        /// <summary>The level is left: the sound of it (a stone has had its own), and what was queued to sound is dropped.</summary>
        [PortedFrom("prophet-code2", "0x0004ec3c, 0x00034304, 0x0004b830")]
        public override void Leaving(int level, int newLevel)
        {
            if (!MovedByStone) SoundQueue.Play(g, g.WorldSoundBase + OtherLevelSound);
            SoundQueue.Clear(g);
            MenzoAutomap.Remember(g, g.Here);
            ThrownItems.ReturnToThrowers(g);
        }

        // The loaded save has no file of its level, which was read from the game's levels.
        bool newLevel;

        /// <summary>
        /// The lights of figure type 0. In a level a load reads for the first time they take the places of the save's first
        /// missiles (<paramref name="overSaved"/>), as the original writes them over those before it takes the save's count.
        /// </summary>
        [PortedFrom("prophet-code2", "0x000338d4, 0x00017ff4")]
        void LightFigures(bool overSaved)
        {
            var dark = g.Here.Monsters.FindAll(m => m.Type == 0 && !g.Missiles.Exists(x => x.Type == ProphetMissiles.Wisp && x.Row == m.Row && x.Col == m.Col));
            if (overSaved) g.Missiles.RemoveRange(0, Math.Min(dark.Count, g.Missiles.Count));
            foreach (var m in dark) ProphetMissiles.Place(g, ProphetMissiles.Wisp, 0, 0, m.Row, m.Col);
        }

        public override IEnumerable<Request> BeforeColours() => ProphetCells.Fallen(g, this);

        /// <summary>The lights of figure type 0 stand in the level from its first visit on; the way between the desert and level 0 is a rope.</summary>
        [PortedFrom("prophet-code2", "0x000338d4, 0x00033e24, 0x00034304")]
        [NotOriginal(NotOriginalKind.Addition, "the wording of the two lines is the engine's own")]
        [OriginalBug("DF-E504", "the rules on arriving ran after a quick load but not after a load from the menu", "after no load: the save holds what they did (owner, 22 December 2026)", "0x00034304, 0x00033e24")]
        public override IEnumerable<Request> Arrive(int level, int oldLevel)
        {
            if (loading) yield break;
            LightFigures(false);
            yield return Request.Call(ProphetStory.Arrived(g, this));
            yield return Request.Call(ProphetFilmsEnd.Arrived(g, this, oldLevel));
            if (level >= 0x12 && level <= 0x14) yield return Request.Call(ProphetCompanions.Says(g, 3, 0x2b7, 0xd4, 0xf));
            if (MovedByStone) yield break;
            if (oldLevel == ProphetDesert.Level && level == 0) g.PostMessage(g.Phrase("Hand under hand, down the rope."));
            else if (oldLevel == 0 && level == ProphetDesert.Level) g.PostMessage(g.Phrase("Back up the rope, into the sun."));
            yield break;
        }

        const int SameLevelSound = 0x3e, OtherLevelSound = 0x4f;

        /// <summary>Through an exit or by magic: the sound of it within a level, what the place does, and a party in the air without a hold falls.</summary>
        [PortedFrom("prophet-code2", "0x0004ec3c")]
        [OriginalBug("DF-E703", "a figure of type 0x36 that had gone from the party for a time stayed away until the level was entered anew when the party was moved within the level meanwhile",
                     "it comes back in its time; only another level ends the wait, as all its figures are there anew (owner, 23 December 2026)", "0x0004ec3c, 0x00034304")]
        public override IEnumerable<Request> Teleported(int oldLevel)
        {
            int col = g.PartyX >> 16, row = g.PartyY >> 16;
            if (oldLevel != g.Level) Type36Until = 0;
            if (!MovedByStone && oldLevel == g.Level)
            {
                SoundQueue.Queue(g, g.WorldSoundBase + SameLevelSound, SoundQueue.FullVolume, 0, 1);
                SoundQueue.Flush(g);
            }
            yield return Request.Call(ProphetDesert.Edge(g, this));
            OnHazard = ProphetCells.IsHazard(g, col, row);
            yield return Request.Call(ProphetHeight.Land(g));
        }

        /// <summary>The music after the play screen is drawn again.</summary>
        public override void UpdateAmbient() => ProphetMusic.Follow(g, this);

        const int FirstDesertSong = 11, SecondDesertSong = 12;

        /// <summary>
        /// The desert has two songs by turns, and its header, with it the save, keeps the one it has; the music of the end goes
        /// on through every level (DF-E641); level 0x28 goes on with the song before.
        /// </summary>
        [PortedFrom("prophet-code2", "0x00034304")]
        [NotOriginal(NotOriginalKind.Addition, "level 0x28 has its header's music when there is none to go on with, as after a load in a new start of the game, or only that of an end the save does not know")]
        public static int LevelMusic(GameState g, LevelState here)
        {
            var hooks = (ProphetHooks)g.Story;
            var header = here.Data.Header;
            if (hooks.EndHasBegun || here.Number == 0x28 && g.Music.Group != MusicState.None && g.Music.Group != ProphetMusic.EndGroup) return -1;
            int song = header.Music;
            if (here.Number != ProphetDesert.Level) return song;
            if (g.Music.Group != song || g.Music.Song != MusicPlayer.LevelSong)
                song = hooks.desertSong = FirstDesertSong + SecondDesertSong - hooks.desertSong;
            header.Music = (byte)song;
            return song;
        }

        // ------------------------------------------------------------------ films

        /// <summary>Operation 11 of a cell's script: a film or a scene. It ends the script when the party is in another level after it.</summary>
        [PortedFrom("prophet-code2", "0x0002b474")]
        public override IEnumerable<Request> TriggerStory(int argument, Out<int> endsScript)
        {
            int level = g.Level;
            yield return Request.Call(ProphetFilmsRun.Play(g, argument));
            endsScript.Value = g.Level != level ? 1 : 0;
        }

        /// <summary>A film or a scene from a conversation, which goes on after it on its own screen (operation 0x24).</summary>
        public override IEnumerable<Request> PlayScene(int scene, Out<FilmResult> result = null) => ProphetFilmsRun.Play(g, scene, result);

        /// <summary>The conversation that a scene is.</summary>
        internal IEnumerable<Request> Speak(int conversation) => ProphetConversations.Start(g, this, conversation);

        // ------------------------------------------------------------------ companions

        public override void CompanionJoined(int slot, int template) => ProphetCompanions.Joined(g, slot, template);
        public override IEnumerable<Request> CompanionFarewell(int slot) => ProphetCompanions.Farewell(g, this, slot);
        public override IEnumerable<Request> CompanionAsked(int slot, Out<int> stays) => ProphetCompanions.Asked(g, slot, stays);

        // ------------------------------------------------------------------ conversations (ProphetConversations)

        public override IEnumerable<Request> ScriptOp(int op, Out<int> handled) => ProphetConversations.ScriptOp(g, this, op, handled);
        public override bool ScriptFlag(int flag, out bool set) => ProphetConversations.ScriptFlag(g, flag, out set);
        public override int NextConversation(int conversation) => ProphetConversations.Next(g, conversation);
        public override void HideFigures(int word) => ProphetConversations.HideFigures(g, word);
        public override void GiveItem(int type) => PartyInventory.Give(g, type);
        public override bool ConversationSkipsMusic(int conversation) => ProphetConversations.SkipsMusic(g);
        public override bool ConversationKeepsMusic(int conversation) => g.Music.Group == ProphetMusic.EndGroup;
        public override IEnumerable<Request> ConversationEnded(int conversation, uint[] flagsAtStart, Out<int> musicBack)
        {
            ProphetConversations.Ended(g, conversation, musicBack);
            yield break;
        }

        /// <summary>An item was taken from the floor; the rule of item 0x94 goes on in the main loop (<see cref="ProphetFilmsEnd.Step"/>).</summary>
        [PortedFrom("prophet-code2", "0x0003f450")]
        public override void ItemTaken(int type)
        {
            if (type != ProphetFilmsEnd.Item94) return;
            Item94Taken = true;
            g.PendingStoryEvent = 0x55;
        }

        const int DefeatLineTicks = 0x36;

        /// <summary>The defeat (<see cref="CombatTables.OwnDefeat"/>): its line, <see cref="DefeatLineTicks"/> ticks, its film; then the save the player chooses (<see cref="SaveAfterDefeat"/>), or the program starts anew.</summary>
        [PortedFrom("prophet-code2", "0x0002182c, 0x000218b8")]
        [OriginalBug("DF-E505", "the quick save was loaded in the middle of what had defeated the party, which then went on in the loaded game (its blow, its scene, the way through an exit); " +
                                "and only its folder was looked for, so that yes without a save in it went on with the dead party",
                     "asked only with a quick save that reads, which then starts the game anew from it (owner, 22 December 2026)", "0x0002182c, 0x00018d08")]
        [NotOriginal(NotOriginalKind.Addition, "the wording of the line and the question is the engine's own; without a quick save a click starts the game anew")]
        public static IEnumerable<Request> Defeat(GameState g)
        {
            if (Array.Exists(g.Party, c => c != null && (c.Status & g.Combat.DownStatus) == 0 && c.Race == g.Combat.CompanionPeople)) yield return Request.Call(ProphetCompanions.Says(g, 6, 0x363, 0x125, 0x28));
            g.PostMessage(g.Phrase("Your party has fallen."));
            MessageLine.Draw(g);
            yield return Request.Frame(DefeatLineTicks);
            yield return Request.Call(ProphetFilmsRun.Play(g, ProphetFilms.Defeat));
            var slot = new Out<int>();
            yield return Request.Call(SaveAfterDefeat(g, slot));
            if (slot.Value < 0) g.Events.Post(GameEventKind.Defeat);
            else g.Events.Post(GameEventKind.DefeatUndone, slot.Value);
            for (;;) yield return Request.Frame(CombatFlow.DefeatStepTicks);
        }

        // The save to go on from, -1 for none: any one on the menu's page for loading, in PlayStyle.Original the quick save when the player wants it.
        [NotOriginal(NotOriginalKind.Addition, "Thomas, 25.12.2026: the menu's page for loading with every save; the original asked for the quick save alone")]
        static IEnumerable<Request> SaveAfterDefeat(GameState g, Out<int> slot)
        {
            slot.Value = -1;
            bool page = g.Style != PlayStyle.Original && g.SaveStore != null && Enumerable.Range(0, SaveGames.LastAuto + 1).Any(g.SaveStore.Exists);
            if (!page && (g.SaveStore == null || !SaveGames.Readable(g, g.SaveStore, SaveGames.QuickSlot)))
            {
                while (Mouse.PollButtons(g) != 0) yield return Request.Frame(1);
                while (Mouse.PollButtons(g) == 0) yield return Request.Frame(1);
                yield break;
            }
            if (g.Input.PointerMode == 0) Mouse.ToggleCapture(g);       // the captured mouse has no pointer to answer with, and the main loop that frees it runs no more
            if (!page)
            {
                var quickSave = new Out<bool>();
                yield return Request.Call(SaveScreens.AskStanding(g, "Go on from the quick save?", quickSave));
                if (quickSave.Value) slot.Value = SaveGames.QuickSlot;
                yield break;
            }
            for (;;)
            {
                yield return Request.Call(MenuOverlay.PickSave(g, slot));
                if (slot.Value < 0 || SaveGames.Readable(g, g.SaveStore, slot.Value)) yield break;
                yield return Request.Call(MessagePanel.Show(g, g.Phrase(g.SaveScreen.RestoreFailed)));
            }
        }

        // ------------------------------------------------------------------ fixtures and figures

        const int DesertGate = 0x53, Mirage = 0xeb, Portal = 0x87;

        /// <summary>The fixtures that lead elsewhere, and a chest, which is in the way only while it is shut.</summary>
        [PortedFrom("prophet-code2", "0x0004e8f8")]
        [OriginalBug("DF-E347", "through fixture 0xeb the party faced 2 degrees, not a quarter", "it faces 90 (owner, 22 December 2026)", "0x0004e8f8")]
        public override IEnumerable<Request> FixtureTouched(int fixture, Out<int> result)
        {
            var f = g.Here.Fixtures[fixture];
            int col = g.PartyX >> 16, row = g.PartyY >> 16;
            if (f.Type == ProphetClicks.Chest)
            {
                result.Value = f.Frame == 0 ? 1 : 0;
                yield break;
            }
            if (f.Type != DesertGate && f.Type != Mirage && f.Type != Portal) yield break;
            result.Value = 2;
            if (f.Type == Portal)
            {
                yield return Request.Call(PartyMotion.Teleport(g, col, row, 1, 0x21, 0, 0));
                yield break;
            }
            g.Facing = f.Type == DesertGate ? 0 : 90;
            if (f.Type == DesertGate) yield return Request.Call(PartyMotion.Teleport(g, col, row, 0x22, 0x20, 0, 4));
            else yield return Request.Call(PartyMotion.Teleport(g, col, row, 0x17, 0x18, 0, 0x1e));
        }

        [PortedFrom("prophet-code2", "0x00036f74")]
        public override FigureRole FigureRole(int type) => type == 1 ? DreamForge.Simulation.FigureRole.Rooted : DreamForge.Simulation.FigureRole.Plain;

        /// <summary>The figures a level holds at most.</summary>
        internal const int MaxFigures = 250;

        public IEnumerable<Request> CreateFigure(int type, int col, int row)
        {
            Create(g, type, col << 16 | PartyMotion.CellCentre, row << 16 | PartyMotion.CellCentre);
            yield break;
        }

        /// <summary>A new figure facing the party: at the end of the list, in a full one in the place of the first dead or absent one.</summary>
        [PortedFrom("prophet-code2", "0x00010010")]
        public static PlacedObject Create(GameState g, int type, int col, int row)
        {
            var figures = g.Here.Monsters;
            int at = figures.Count < MaxFigures ? figures.Count : figures.FindIndex(f => f.Dead || f.Absent);
            if (at < 0) return null;
            var m = new PlacedObject
            {
                Col = col, Row = row, Cell = (row >> 16) * g.Here.Data.Width + (col >> 16), Type = type, Flags = g.TypeNumbered(type).Flags, Hp = ProphetRecords.HitPoints(g, type),
                Walk = new FigureWalkState { Angle = FigureWalk.Bearing(row, col, g.PartyY, g.PartyX) % 360 },
            };
            if (type == 0x11) m.Flags |= ProphetFigures.GrowledBit;
            if (at == figures.Count) figures.Add(m);
            else figures[at] = m;
            g.FiguresChanged++;
            return m;
        }

        /// <summary>Arguments 0 to 2 fly the way the trap faces, the others at the party; they stand for the missiles 0, 1 and 6.</summary>
        [PortedFrom("prophet-code2", "0x0001029c, 0x00010730")]
        public void AimTrap(TriggerAction op, ref int type, ref int angle)
        {
            if (type > 2) angle = FigureWalk.Bearing(op.Y << 16 | PartyMotion.CellCentre, op.X << 16 | PartyMotion.CellCentre, g.PartyY, g.PartyX) % 360;
            if (type < 6) type = type % 3 == 2 ? 6 : type % 3;
        }

        // ------------------------------------------------------------------ clicks

        [PortedFrom("prophet-code2", "0x00040bb4, 0x00043734, 0x00056a80")]
        [NotOriginal(NotOriginalKind.Addition, "session, 22 December 2026: the keyhole shows the hand as well; the original leaves the pointer as it is there")]
        public override int PointerTarget(int kind, int index)
        {
            if (kind == WorldClicks.SightFigure && index < g.Here.Monsters.Count)
            {
                var m = g.Here.Monsters[index];
                return ProphetFigures.Hostile(g, m) ? 1 : IsThere(m) && ProphetConversations.WouldAnswer(g, m.Type) ? 2 : 0;
            }
            return kind == WorldClicks.SightFixture && index < g.Here.Fixtures.Count && g.HeldItem == -1 && ProphetClicks.Clickable(g.Here.Fixtures[index]) ? 3 : 0;
        }

        // Neither dead nor away, and at the party's height.
        [PortedFrom("prophet-code2", "0x000442f8")]
        bool IsThere(PlacedObject m) => !m.Dead && !m.Absent && PartyMotion.SharesHeight(g, m.Raise, g.TypeNumbered(m.Type).Height);

        /// <summary>A left click on one who can speak starts the conversation, a right click there takes the next hand; both are used up, also when nothing comes of it.</summary>
        [PortedFrom("prophet-code2", "0x0003fcb4")]
        public override IEnumerable<Request> SpriteClicked(int kind, int index, int fl, Out<int> handled)
        {
            if (kind == WorldClicks.SightFigure && index >= 0 && index < g.Here.Monsters.Count && g.Here.Monsters[index] is var m && IsThere(m) && ProphetConversations.Speaks(m.Type))
            {
                handled.Value = 1;
                if ((fl & Mouse.ButtonRight) != 0) HandUse.SelectNextHand(g);
                else yield return Request.Call(ProphetConversations.With(g, this, m));
                yield break;
            }
            bool takes = g.Input.MouseLook ? (fl & Mouse.ButtonLeft) != 0 && g.HeldItem == -1 : (fl & Mouse.ButtonRight) != 0;
            if (kind == WorldClicks.SightFixture && takes && index >= 0 && index < g.Here.Fixtures.Count)
                yield return Request.Call(ProphetClicks.Fixture(g, this, index, handled));
        }

        // ------------------------------------------------------------------ what is said, and who falls

        public override IEnumerable<Request> WallSpoken(int picture) => ProphetStory.WallSpoken(g, picture);
        public override (int File, int Entry, int Turns)? SpeakerPicture(int speaker) => ProphetStory.SpeakerPicture(g, speaker);
        public override IEnumerable<Request> FigureFell(int index) => ProphetStory.Fell(g, this, g.Here.Monsters[index]);
        public override int SaveBonus(int member, bool spell) => ProphetCombat.SaveBonus(g, member, spell);
        public override bool WeaponHit(int member, int weapon, PlacedObject monster, int roll, ref int damage)
        {
            ProphetCombat.WeaponHit(g, member, weapon, monster, ref damage);
            return false;
        }

        /// <summary>Until this tick of the game's clock the party cannot walk; a blow of one figure type holds it (the original has it in no save either).</summary>
        internal int HeldFastUntil;
        // The tick of the game's clock at which the poisoned figures suffered last.
        int poisonMark;

        /// <summary>The game ticks until companion 5's rule is due: thirty days.</summary>
        const int Companion5Ticks = 0xbdd80;

        [PortedFrom("prophet-code2", "0x000219b0")]
        public override void MemberDied(int member)
        {
            ProphetCombat.MemberDied(g, member);
            if (g.Party[member].Race == ProphetItems.DeadRace) Companion5Due = g.Clock.GameClock + Companion5Ticks;
        }

        /// <summary>Companion 5's rule, once it is due (<see cref="Companion5Due"/>) and as long as it is with the party.</summary>
        [PortedFrom("prophet-code2", "0x0001a2b4")]
        void Companion5Rule()
        {
            const int with = 5;
            if (Companion5Due == 0 || g.Clock.GameClock < Companion5Due || g.TestQuestFlag(with) == 0) return;
            var c = Array.Find(g.Party, p => p != null && p.Race == ProphetItems.DeadRace && (p.Status & (Companions.Gone | Companions.Dead)) == Companions.Dead);
            if (c == null) return;
            c.HitPoints = 1;
            c.Status &= ~Companions.Dead;
            Companion5Due = 0;
        }

        // ------------------------------------------------------------------ items

        public override IEnumerable<Request> UseItem(int member, int hand, int target, Out<int> handled) => ProphetItemUse.Use(g, this, member, hand, target, handled);

        public override void EffectEnded(int member, int effect)
        {
            ProphetItemUse.EffectEnded(g, member, effect);
            ProphetSaves.CounterEnded(g, kept);
        }

        /// <summary>A ranger hides only in light armour, whatever way it came to the body or away.</summary>
        [PortedFrom("prophet-code2", "0x00027ebc")]
        public override void SlotChanged(int member, int slot, int oldItem, int newItem)
        {
            if (slot == PartyInventory.SlotBody) ProphetSpells.RangerHides(g, g.Party[member], newItem);
        }

        /// <summary>Two pieces make a third, whichever of them is in the slot.</summary>
        [PortedFrom("prophet-code2", "0x00027d24")]
        public override int JoinItems(int inSlot, int held)
        {
            foreach (var j in g.Items.Joins)
                if (inSlot == j.A && held == j.B || inSlot == j.B && held == j.A) return j.Result;
            return -1;
        }

        /// <summary>The locks each thief has failed at, at the level he had then, the latest at the end.</summary>
        internal readonly List<(Character Thief, int ThiefLevel, int Level, int Cell)> FailedLocks = new List<(Character, int, int, int)>();

        /// <summary>The level of <paramref name="c"/> as a thief, 0 for one who is none.</summary>
        internal static int ThiefLevel(Character c)
        {
            int slot = Array.IndexOf(c.ClassIds, ItemRules.ClassThief);
            return slot < 0 ? 0 : c.Levels[slot];
        }

        internal bool HasFailed(Character c, int thiefLevel, int level, int cell) => FailedLocks.Contains((c, thiefLevel, level, cell));

        internal void Remember(Character c, int thiefLevel, int level, int cell)
        {
            if (!HasFailed(c, thiefLevel, level, cell)) FailedLocks.Add((c, thiefLevel, level, cell));
        }

        internal void Failed(Character c, int thiefLevel, int level, int cell)
        {
            c.TriedLockLevel = level;
            c.TriedLockCell = cell;
            Remember(c, thiefLevel, level, cell);
        }

        // ------------------------------------------------------------------ time

        const int HealingEffect = 0x23, SpoilingItem = 0xd2;
        /// <summary>The item whose bearer heals faster by the day.</summary>
        internal const int HealingItem = 0xb4;

        /// <summary>Whether member <paramref name="c"/> has the item, or a bag of theirs or the pointer holds it.</summary>
        [PortedFrom("prophet-code2", "0x00025200")]
        internal static bool Has(GameState g, Character c, int item) =>
            g.HeldItem != -1 && Containers.Holds(g, g.HeldItem, item)
            || (c.Status & ItemRules.StatusGone) == 0 && Array.Exists(c.Items, i => i != -1 && Containers.Holds(g, i, item));

        /// <summary>
        /// Every frame, after the clock went on to the present hour from <paramref name="before"/>: who comes back, the end of a
        /// daze, the poisoned figures, and each hour gone by (<see cref="Hour"/>). A rest runs its own hours
        /// (<see cref="RestHour"/>) and leaves none of them to this.
        /// </summary>
        [PortedFrom("prophet-code2", "0x0003a6d4")]
        public IEnumerable<Request> HourPassed(int before)
        {
            Companion5Rule();
            EndDaze();
            Suffering();
            int hour = g.Clock.TimeOfDay >> 16;
            for (int h = before; h != hour; h = (h + 1) % 24)
            {
                yield return Request.Call(Hour(h));
                if (h != 23) continue;
                foreach (var c in g.Party)
                    if (c != null && c.Status < CombatRules.StatusDead && c.HitPoints < c.MaxHitPoints && Has(g, c, HealingItem)) c.HitPoints++;
            }
        }

        /// <summary>A minute of a rest that went on from the hour <paramref name="before"/> (<see cref="SpellTables.RestHour"/>); at midnight it brings no point back, the rest has its own by the day.</summary>
        [PortedFrom("prophet-code2", "0x000154dc, 0x0001a2b4")]
        [OriginalBug("DF-E669", "a dead member of the ninth people whom a priest had healed for good was counted as hurt in a rest, but recovered by the hour only outside it, so the rest did not end and the member stayed dead",
                     "Thomas, 23.12.2026: it recovers in a rest as outside", "0x00015713, 0x0003a6d4")]
        internal IEnumerable<Request> RestHour(int before)
        {
            Companion5Rule();
            EndDaze();
            if (g.Clock.TimeOfDay >> 16 != before) yield return Request.Call(Hour(before));
        }

        /// <summary>Whether the rest goes on for the dead member: the ninth people with the healing effect, and companion 5's once its rule waits (<see cref="Companion5Rule"/>).</summary>
        [PortedFrom("prophet-code2", "0x000154dc")]
        internal bool Recovers(int member) => g.Party[member].Race == ProphetItems.DeadRace && Companion5Due != 0
                                              || g.Party[member].Race == ProphetItems.WrappedRace && g.Party[member].HasEffect(HealingEffect);

        /// <summary>The hour <paramref name="h"/> of the day is over: water, what spoils, the paladins' cure of the week, and those who heal.</summary>
        [PortedFrom("prophet-code2", "0x0003a6d4, 0x00055c44, 0x00033fb8")]
        [OriginalBug("DF-E348", "the day was counted once for each member, water ran out with every change of level, and an undead's healing went past its hit points",
                     "once a day, by the clock alone, up to the hit points (owner, 22 December 2026)", "0x00055c44")]
        [OriginalBugKept("DF-E676", "Thomas, 23.12.2026: kept - the days a member has been dead are never counted, because the count stands behind the test that leaves the dead out, so the dead can be raised after any time", "0x00055cac")]
        IEnumerable<Request> Hour(int h)
        {
            bool midnight = h == 23;
            if (midnight) Days++;
            for (int i = 0; i < GameState.PartySize; i++)
            {
                var c = g.Party[i];
                if (c == null || c.IsEmpty || (c.Status & ItemRules.StatusGone) != 0) continue;
                if (c.Race == ProphetItems.WrappedRace && c.HasEffect(HealingEffect) && c.HitPoints < c.MaxHitPoints && !GameClock.WearsRing(c, g.Numbers.RegenerationRing))
                {
                    c.HitPoints = Math.Min(c.MaxHitPoints, c.HitPoints + 3);
                    if (c.HitPoints >= 0) c.Status &= ~CombatRules.StatusDead;     // it comes back from the dead
                }
                if (c.Status >= CombatRules.StatusDead) continue;
                if (midnight && Days % 7 == 0 && ItemRules.HasClass(g, i, ItemRules.ClassPaladin)) ProphetSpells.CureDiseaseAgain(c);
                if (c.BlindHours > 0 && --c.BlindHours == 0 && !ProphetItems.BlindForGood(c)) c.Status &= ~ProphetCombat.StatusBlinded;
                if (!ProphetItems.Drinks(c)) continue;
                if (c.Water > 0) c.Water--;
                else yield return Request.Call(ProphetItems.Thirst(g, i, h));
            }
            if (!midnight || ++WeekDay <= 6) yield break;
            WeekDay = 0;
            Spoil(g);
        }

        [PortedFrom("prophet-code2", "0x0001a2b4")]
        void EndDaze()
        {
            foreach (var c in g.Party)
                if (c != null && c.DazedUntil != 0 && c.DazedUntil <= g.Clock.GameClock)
                {
                    c.DazedUntil = 0;
                    c.Status &= ~ProphetCombat.StatusDazed;
                }
        }

        // The poison of a weapon in the figures.
        [PortedFrom("prophet-code2", "0x0003c534")]
        void Suffering()
        {
            int now = g.Clock.GameClock;
            if (now >= poisonMark && now - poisonMark <= ProphetCombat.PoisonStep || g.Here == null) return;
            poisonMark = now;
            ProphetCombat.PoisonedSuffer(g);
        }

        // What spoils is gone from the party with its bags, and from the floor of the level.
        [PortedFrom("prophet-code2", "0x00033fb8")]
        static void Spoil(GameState g)
        {
            for (int left = PartyInventory.CountItem(g, SpoilingItem); left > 0; left--) PartyInventory.RemoveItem(g, SpoilingItem);
            if (g.Here != null && g.Here.FloorItems.RemoveAll(f => f.Type == SpoilingItem) > 0) g.FiguresChanged++;
        }

        public override int SpellItemDamage(int member, int item, PlacedObject monster, out int sound) => ProphetCombat.SpellItemDamage(g, member, item, monster, out sound);

        public override IEnumerable<Request> MemberDies(int member) => ProphetChange.Dies(g, member);

        public override IEnumerable<Request> DispatchEvent() => ProphetEvents.Dispatch(g);

        public override IEnumerable<Request> WorldStepAndRender() => ProphetMainLoop.WorldStepAndRender(g);
    }
}
