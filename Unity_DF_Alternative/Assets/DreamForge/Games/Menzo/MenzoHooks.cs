// SPDX-License-Identifier: GPL-3.0-only
// Menzoberranzan: its own rules where the mechanics ask the game.
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public sealed class MenzoHooks : PlainStoryHooks, ITriggerHooks
    {
        readonly GameState g;

        /// <summary>The ride over the water.</summary>
        public readonly MenzoBoat Boat = new MenzoBoat();

        /// <summary>The party comes from the world map: the rules on arriving do not run.</summary>
        public bool FromWorldMap;

        /// <summary>A save is being loaded: the rules on arriving do not run, the save holds what they did.</summary>
        bool loading;
        readonly MenzoSaves.Kept kept = new MenzoSaves.Kept();

        /// <summary>The hours until the helm's lightning and its gust are free again, the end of the two effects that were put away with it, the hour last seen (-1: none yet), and whether the item that shoots once a day has shot.</summary>
        public readonly int[] HelmWait = new int[2], HelmKept = new int[2];
        public int Hour = -1;
        public bool DayShotUsed;

        /// <summary>The automap's memory switch and areas.</summary>
        public readonly MenzoMap Map = new MenzoMap();

        public override void Saving(SaveGame save)
        {
            MenzoAutomap.Remember(g, g.Here);
            MenzoSaves.Put(g, save, kept, Boat, FigurineSleepsAt, Map.Areas);
            MenzoSaves.PutHelm(g, save, this);
        }

        [PortedFrom("menzo-code2", "0x00017664")]
        public override void Loading(SaveGame save)
        {
            loading = true;
            HeightBarHeld = false;      // a drag on the running game's ends
            MenzoSaves.Take(g, save, kept, Boat, out FigurineSleepsAt, out Map.Areas);
            MenzoSaves.TakeHelm(g, save, this);
        }

        public override void Loaded(SaveGame save)
        {
            loading = false;
            MenzoSaves.TakeHeight(g, save);
            for (int member = 0; member < g.Party.Length; member++)      // saved while the figurine's beast was out; a hand that flies still comes back
            {
                var c = g.Party[member];
                bool flies = g.Missiles.Exists(m => m.Type == g.Combat.ReturningMissile && m.Owner == member);
                for (int hand = 0; hand < c.HandCooldown.Length; hand++)
                    if (c.HandCooldown[hand] == int.MaxValue && !(flies && c.Items[PartyInventory.SlotHand0 + hand] == g.Combat.ReturningMissileItem)) c.HandCooldown[hand] = 0;
            }
            FigurineStep = 0;
            g.TypeNumbered(EnteringType).ImageBase = EntryPicture + EntryPictures;
            HandUse.SettleHand(g);
            MenzoHelm.Refresh(g);
        }

        [PortedFrom("menzo-code2", "0x0001951c")]
        public override void EffectEnded(int member, int effect)
        {
            var c = g.Party[member];
            if (effect == MenzoSpellCasts.FreeAction && c.ParalysedUntil > g.Clock.GameClock)      // the paralysis it held off goes on
            {
                c.Status |= CombatRules.StatusParalysed;
                SpellPanels.CloseFor(g, member);
            }
            MenzoSaves.CounterEnded(g, kept);
            MenzoHelm.Refresh(g);
        }

        public MenzoHooks(GameState state)
        {
            g = state;
            g.PartyHeight = g.Numbers.HeightOnFloor;
            g.BuildAutomapCells = MenzoAutomap.ForWork;
            g.OwnMenu = _ => g.Style == PlayStyle.Original ? MenzoMenu.Run(g) : MenuOverlay.Run(g, MenzoEvents.Rest);
            g.OwnOptions = MenzoMenu.RunOptions;
            g.Dialogue.Rules = MenzoConversations.Rules();
        }

        /// <summary>A fixture that starts a film, and the film.</summary>
        const int FilmFixture = 0xd3, FixtureFilm = 6;

        /// <summary>The game time the figurine sleeps again at (<see cref="MenzoStory.FigurineTires"/>); 0: it is not awake.</summary>
        public int FigurineSleepsAt;

        /// <summary>Operation 11 of a cell's script: a film or a scene. It ends the script when the party is in another level or on its way to the world map after it.</summary>
        [PortedFrom("menzo-code2", "0x00010200, 0x00027ac8")]
        public override IEnumerable<Request> TriggerStory(int argument, Out<int> endsScript)
        {
            int level = g.Level;
            yield return Request.Call(MenzoStory.Play(g, argument));
            endsScript.Value = g.Level != level || g.WorldMapPending ? 1 : 0;
        }

        public override IEnumerable<Request> PlayScene(int scene, Out<FilmResult> result = null) => MenzoStory.Play(g, scene, result);

        [PortedFrom("menzo-code2", "0x0004332c")]
        public override IEnumerable<Request> FixtureTouched(int fixture, Out<int> result)
        {
            int type = g.Here.Fixtures[fixture].Type;
            if (type == MenzoBoat.Fixture && !Boat.Rides) Boat.Start();
            if (type == FilmFixture)
            {
                yield return Request.Call(MenzoStory.Play(g, FixtureFilm));
                g.PartyTeleported = true;
            }
            if (type == MenzoBoat.Fixture || type == FilmFixture) result.Value = 1;
        }

        public override IEnumerable<Request> SetPresence()
        {
            MenzoPresence.Set(g);
            yield break;
        }

        // ==== The fight: MenzoCombat ====

        /// <summary>The step of the figurine's beast over the view (<see cref="MenzoCombat.FigurineStep"/>); 0 none.</summary>
        public int FigurineStep;

        public override int SaveBonus(int member, bool spell) => MenzoCombat.SaveBonus(g, member, spell);
        public override int FigureRollChange(int member) => MenzoCombat.FigureRollChange(g, member);
        public override bool HiddenFrom(int member, PlacedObject figure) => MenzoCombat.HiddenFrom(g, member, figure.Type);
        public override int FigureHits(PlacedObject figure, int member, int flags, int damage) => MenzoCombat.FigureHits(g, figure.Type, member, flags, damage);
        public override bool MissileWarded(int member, int missileType) => MenzoCombat.MissileWarded(g, member, missileType);
        public override int SpellItemDamage(int member, int item, PlacedObject monster, out int sound) => MenzoCombat.SpellItemDamage(g, member, item, monster, out sound);
        public override void MemberDied(int member) => MenzoCombat.MemberDied(g, member);
        public override IEnumerable<Request> MemberDies(int member) => MenzoCombat.MemberDies(g, member);

        /// <summary>After a blow of one type, whomever it hit, the rule of companion 7 runs.</summary>
        [PortedFrom("menzo-code2", "0x0001f8b4")]
        public override IEnumerable<Request> BlowLanded(PlacedObject figure, int member) => figure.Type == EnteringType ? MenzoConversations.Companion7Leaves(g) : base.BlowLanded(figure, member);
        public override IEnumerable<Request> FigureFell(int index) => MenzoCombat.FigureFell(g, this, g.Here.Monsters[index].Type);

        public override MonsterDamage MonsterDied(PlacedObject monster)
        {
            MenzoCombat.FigureDied(g, monster.Type);
            return MonsterDamage.Dead;
        }

        // ==== Stage "items and inventory", area "items": what taking, dropping, wearing and joining items starts (begin) ====

        /// <summary>An item of the story that stays in one level, and the flags that say how the party got there.</summary>
        internal const int LevelItem = 0x147;
        const int ItemLevel = 9, ItemStaysFlag = 0x3c, ItemTakenFlag = 0x3d;

        /// <summary>What an item does while it is worn: only the helm on a head, whatever way it took there or away.</summary>
        [PortedFrom("menzo-code2", "0x00024918")]
        public override void SlotChanged(int member, int slot, int oldItem, int newItem)
        {
            if (slot != PartyInventory.SlotHead) return;
            if (MenzoHelm.Level(g, oldItem) > 0) MenzoHelm.Off(g, member, oldItem);
            if (MenzoHelm.Level(g, newItem) > 0) MenzoHelm.On(g, member, newItem);
        }

        /// <summary>The two items make a third, whichever of them is in the slot.</summary>
        [PortedFrom("menzo-code2", "0x00023cbc")]
        public override int JoinItems(int inSlot, int held)
        {
            foreach (var j in g.Items.Joins)
                if (inSlot == j.A && held == j.B || inSlot == j.B && held == j.A)
                {
                    if (j.Result == g.Items.Helms[1]) g.PendingStoryEvent = MenzoEvents.HelmJoined;
                    return j.Result;
                }
            return -1;
        }

        /// <summary>
        /// The party leaves a level: thrown weapons still on their way go back to their throwers; the first way from level 0
        /// to 4 sets the flag that moves a figure there; an item stays in its level.
        /// </summary>
        [PortedFrom("menzo-code2", "0x0002d440")]
        public override void Leaving(int level, int newLevel)
        {
            ThrownItems.ReturnToThrowers(g);
            if (level == 0 && newLevel == 4 && g.TestQuestFlag(0x34) == 0) g.SetQuestFlag(0x45);
            if (level == 2 && g.TestQuestFlag(0x34) == 0) g.PendingStoryEvent = 5;
            if (level == ItemLevel && g.TestQuestFlag(ItemTakenFlag) != 0) MenzoSpells.JumpEnds(g);
            else if (level == ItemLevel && g.TestQuestFlag(ItemStaysFlag) != 0) PartyInventory.RemoveItem(g, LevelItem);
        }

        /// <summary>The party has arrived in a level: the story's item there, a level that has changed, and the flags that hold for one way only.</summary>
        [PortedFrom("menzo-code2", "0x0002d4c8, 0x0002d3a4")]
        [OriginalBug("DF-E742", "the fork's find, from players' reports: a jump potion (item 0x147) carried out of its cave (level 9) was taken from the party as it came back, but it did not lie there again, " +
                                "for nothing sets the flag that asks for it (0x3c); with both carried out none was left",
                     "Thomas, 26.12.2026: fixed, but not in PlayStyle.Original: each one taken from the party lies at one of the two places again", "0x0002d3a4")]
        public override IEnumerable<Request> Arrive(int level, int oldLevel)
        {
            if (loading) yield break;
            MenzoAutomap.Visit(Map, level);
            if (FromWorldMap) yield break;
            if (level == 4) g.PendingStoryEvent = 6;
            if (level == ItemLevel)
            {
                for (int k = 0; k < 2; k++)     // twice, as the original: each takes the first one found
                {
                    bool had = PartyInventory.HasItem(g, LevelItem);
                    PartyInventory.RemoveItem(g, LevelItem);
                    if (had && g.Style != PlayStyle.Original) PutBack();
                }
                if (g.TestQuestFlag(ItemTakenFlag) != 0)
                {
                    MenzoSpells.JumpEnds(g);
                    g.PendingStoryEvent = 0x14;
                }
                else if (g.TestQuestFlag(ItemStaysFlag) != 0) g.PendingStoryEvent = 0x13;
                if (g.TestQuestFlag(ItemStaysFlag) != 0)
                {
                    if (g.Here.FloorItems.Count >= FloorItems.Max) g.Here.FloorItems.RemoveAt(0);
                    g.Here.FloorItems.Add(new PlacedObject { Col = 0x158000, Row = 0x48000, Type = LevelItem, Cell = 4 * g.Here.Data.Width + 0x15 });
                }
            }
            else if (level == FixturesLevel && g.TestQuestFlag(0x53) != 0)
                foreach (var f in g.Here.Fixtures) f.Type = LaterFixture(f.Type);
            g.ClearQuestFlag(ItemTakenFlag);
            g.ClearQuestFlag(ItemStaysFlag);
            g.ClearQuestFlag(0x3e);
        }

        // DF-E742: a potion taken from the party lies at the first of its places in the level that has none.
        void PutBack()
        {
            var floor = g.Here.FloorItems;
            foreach (var s in g.LevelSource(g.Level).ItemSpawns)
            {
                if (s.Type != LevelItem || floor.Exists(i => i.Type == LevelItem && i.Col >> 16 == s.X && i.Row >> 16 == s.Y)) continue;
                if (floor.Count >= FloorItems.Max) floor.RemoveAt(0);
                floor.Add(LevelEntry.PlaceFloorItem(g, g.Here.Data, s));
                return;
            }
        }

        /// <summary>The items whose taking the story notes, each with its quest flag.</summary>
        static readonly (int Item, int Flag)[] TakenFlags = { (LevelItem, ItemTakenFlag), (0x5a, 0x4a), (0x141, 0x51), (0x179, 0x4b) };
        /// <summary>The items whose taking someone remarks on, each with its story event.</summary>
        static readonly (int Item, int Event)[] TakenEvents = { (0x72, 0xe), (0x73, 0xe), (0x18, 0x1e), (0x7a, 0x26), (0x156, 0x28), (0x132, 0x29) };

        [PortedFrom("menzo-code2", "0x00036388")]
        public override void ItemTaken(int item)
        {
            foreach (var (taken, flag) in TakenFlags)
                if (taken == item) g.SetQuestFlag(flag);
            foreach (var (taken, story) in TakenEvents)
                if (taken == item) g.PendingStoryEvent = story;
        }

        /// <summary>One item starts a conversation when it is taken for the first time.</summary>
        [PortedFrom("menzo-code2", "0x00036388")]
        public override IEnumerable<Request> ItemPickedUp(int type)
        {
            const int talks = 0x8f, talkedFlag = 0x33;
            if (type != talks || g.TestQuestFlag(talkedFlag) != 0) yield break;
            yield return Request.Call(Conversation.Start(g, MenzoConversations.OfItem));
            if (g.Dialogue.Script.Length > 0) g.SetQuestFlag(talkedFlag);      // a conversation that could not be read was not held
        }

        /// <summary>An item put down or thrown: two of the story's flags go.</summary>
        [PortedFrom("menzo-code2", "0x000365e4, 0x000340f8")]
        public override IEnumerable<Request> ItemDropped(int item)
        {
            if (item == LevelItem) g.ClearQuestFlag(ItemStaysFlag);
            else if (item == 0x5a) g.ClearQuestFlag(0x4a);
            yield break;
        }

        // ==== Stage "items and inventory", area "items" (end) ====

        // ==== Stage "items and inventory", area "use": using items, the end of effects, the half hour (begin) ====

        [PortedFrom("menzo-code2", "0x0003b72c")]
        public override IEnumerable<Request> UseItem(int member, int hand, int target, Out<int> handled) => MenzoItemUse.Use(g, member, hand, target, handled);

        /// <summary>The deep levels harm whoever is not guarded, and what is switched on burns down.</summary>
        [PortedFrom("menzo-code2", "0x00030fc4, 0x00030e30")]
        [NotOriginal(NotOriginalKind.Addition, "the wording of the message is the engine's own")]
        public override IEnumerable<Request> HalfHourPassed()
        {
            for (int member = 0; member < GameState.PartySize; member++)
            {
                int harm = MenzoSpells.DeepHarm(g, member);
                if (harm == 0) continue;
                g.PostMessage(string.Format(g.Phrase("The depths burn {0}."), g.Party[member].Name));
                yield return Request.Call(CombatFlow.DamageMember(g, member, harm));
            }
            SwitchedItems.HalfHour(g);
        }

        // ==== Stage "items and inventory", area "use" (end) ====

        // ==== Stage "items and inventory", area "height and sight": what a height or a change of colours starts (begin) ====

        /// <summary>A button pressed on the height bar is still held (<see cref="MenzoHeight.TakeBar"/>).</summary>
        public bool HeightBarHeld;

        /// <summary>Every way into another level puts the party on its floor; an exit may lift it again (<see cref="PartyMotion.Teleport"/>). What it saw of the level it leaves goes into the automap's memory.</summary>
        [PortedFrom("menzo-code2", "0x0002d6ec")]
        public override void LevelEntryFlags(int level)
        {
            if (level == g.Level) return;
            g.PartyHeight = MenzoHeight.Floor;
            if (!loading) MenzoAutomap.Remember(g, g.Here);
        }

        /// <summary>Through an exit: a party that arrives above the floor falls.</summary>
        [PortedFrom("menzo-code2", "0x00043458")]
        public override IEnumerable<Request> Teleported(int oldLevel) => MenzoHeight.Land(g);

        /// <summary>The webs and the like an effect leads through, with the sound of it each time one is tested.</summary>
        [PortedFrom("menzo-code2", "0x00043664")]
        public override IEnumerable<Request> TouchWall(int slot, Out<int> result)
        {
            if (!MenzoHeight.GoesThrough(g, slot)) yield break;
            result.Value = PartyMotion.WallLetsThrough;
            SoundQueue.Queue(g, g.CombatSoundBase + 0x5d, SoundQueue.FullVolume, 1, 4);
        }

        // ==== Stage "items and inventory", area "height and sight" (end) ====

        /// <summary>The figures that walk by a rule of their own.</summary>
        [PortedFrom("menzo-code2", "0x0002fb00, 0x00035558")]
        public override FigureRole FigureRole(int type) => type switch
        {
            0x0b => DreamForge.Simulation.FigureRole.Grumbler,
            0x0e or 0x0f => DreamForge.Simulation.FigureRole.Poised,
            0x1c => DreamForge.Simulation.FigureRole.Rooted,
            _ => DreamForge.Simulation.FigureRole.Plain,
        };

        // ==== The story: MenzoEvents, MenzoConversations ====

        public override IEnumerable<Request> DispatchEvent() => MenzoEvents.Dispatch(g) ?? System.Array.Empty<Request>();
        public override IEnumerable<Request> CellEntered() => MenzoEvents.StoneNear(g);

        /// <summary>The figures to talk to, also those who then fight.</summary>
        [PortedFrom("menzo-code2", "0x00036d34, 0x0003685c")]
        public override int PointerTarget(int kind, int index)
        {
            if (kind != WorldClicks.SightFigure || index < 0 || index >= g.Here.Monsters.Count) return 0;
            int type = g.Here.Monsters[index].Type;
            return MenzoConversations.Talks(type) || MenzoEvents.TalksOrFights(type) ? 2 : 0;
        }

        /// <summary>A click on a figure to talk to, standing at the party's height; the right button goes on to the next hand.</summary>
        [PortedFrom("menzo-code2", "0x00036d34")]
        public override IEnumerable<Request> SpriteClicked(int kind, int index, int fl, Out<int> handled)
        {
            if (PointerTarget(kind, index) == 0) yield break;
            var figure = g.Here.Monsters[index];
            if (figure.Absent || figure.Dead || !PartyMotion.SharesHeight(g, figure.Raise, g.TypeNumbered(figure.Type).Height)) yield break;
            handled.Value = 1;
            if ((fl & Mouse.ButtonLeft) == 0) HandUse.SelectNextHand(g);
            else yield return Request.Call(MenzoEvents.TalksOrFights(figure.Type) ? MenzoEvents.TalkOrFight(g, figure.Type) : MenzoConversations.With(g, figure.Type));
        }

        public override bool HasScriptItem(int word, out bool has) => MenzoConversations.HasScriptItem(g, word, out has);
        public override bool RemoveScriptItem(int word) => MenzoConversations.RemoveScriptItem(g, word);
        public override void HideFigures(int word) => MenzoConversations.HideFigures(g, word);
        public override void GiveItem(int type) => MenzoConversations.GiveItem(g, type);
        public override int ReplyVoice(int conversation, int voice) => MenzoConversations.ReplyVoice(g, voice);
        public override void LineSaid(int conversation, ref int voice, ref int text) => MenzoConversations.LineSaid(g, conversation, ref voice, ref text);
        public override IEnumerable<Request> CompanionFarewell(int slot) => MenzoConversations.Leaves(g, slot);
        public override void CompanionJoined(int slot, int template) => MenzoConversations.Joined(g, slot, template);
        public override IEnumerable<Request> CompanionStored(int slot, int template) => MenzoConversations.Stored(g, slot, template);

        /// <summary>In one conversation the figurine's owner says one answer, whoever could say it too.</summary>
        [PortedFrom("menzo-code2", "0x00028574")]
        public override int AnswerSpeaker(int conversation, int text) => conversation == 0x18 && text == 0 ? MenzoStory.FigurineOwnerIn(g) : -1;

        [PortedFrom("menzo-code2", "0x0002ab28")]
        public override bool ConversationKeepsMusic(int conversation) => conversation == MenzoConversations.Descent;
        [PortedFrom("menzo-code2", "0x0002ab28")]
        public override bool ConversationSkipsMusic(int conversation) => conversation == MenzoConversations.OnTheMap;

        /// <summary>Who can be left behind: the companions and the dead, and nobody in the two states that hold a member.</summary>
        [PortedFrom("menzo-code2", "0x00028e80")]
        public override bool StaysInConversation(int conversation, int member)
        {
            int status = g.Party[member]?.Status ?? ItemRules.StatusGone;
            return (status & 0x140) != 0 || (status & (MenzoSight.StatusCompanion | ItemRules.StatusDead)) == 0;
        }

        public override IEnumerable<Request> ConversationEnded(int conversation, uint[] flagsAtStart, Out<int> musicBack)
        {
            MenzoConversations.Ended(g, conversation, flagsAtStart);
            yield break;
        }

        public override IEnumerable<Request> WorldStepAndRender() => MenzoMainLoop.WorldStepAndRender(g);

        /// <summary>The music after the play screen is drawn again (<see cref="MenzoMusic.Follow"/>).</summary>
        [PortedFrom("menzo-code2", "0x00032a30")]
        public override void UpdateAmbient() => MenzoMusic.Follow(g);

        /// <summary>Types 0 to 2 and 3 to 5 stand for the missiles 0, 1 and 6; a missile above 2 flies at the party instead of the way the trap faces.</summary>
        [PortedFrom("menzo-code2", "0x00010200, 0x00010690")]
        public void AimTrap(TriggerAction op, ref int type, ref int angle)
        {
            if (type < 6) type = type % 3 == 2 ? 6 : type % 3;
            if (type > 2) angle = ToParty(op.X << 16 | PartyMotion.CellCentre, op.Y << 16 | PartyMotion.CellCentre);
        }

        int ToParty(int col, int row) => FigureWalk.Bearing(row, col, g.PartyY, g.PartyX) % 360;

        /// <summary>The figures a level holds at most.</summary>
        const int MaxFigures = 100;
        /// <summary>The level whose fixtures the story changes, and what one of type <paramref name="type"/> is then.</summary>
        const int FixturesLevel = 0x2a;
        static int LaterFixture(int type) => type == 0xb1 ? 0xda : type == 0x60 ? 0xd9 : type;

        /// <summary>What the story's figures and fixtures turn into (<see cref="WorldRules.Becomes"/>).</summary>
        public static IEnumerable<StoryShape> Becomes(GameState g, SpriteKind kind, int type)
        {
            if (kind == SpriteKind.Fixture)
            {
                if (type == MenzoStoryItems.Shut) yield return new StoryShape(kind, MenzoStoryItems.Open);
                if (g.Level == FixturesLevel && LaterFixture(type) != type) yield return new StoryShape(kind, LaterFixture(type));
            }
            if (kind != SpriteKind.Monster) yield break;
            if (type == EnteringType)
            {
                for (int i = 0; i < EntryPictures; i++) yield return new StoryShape(kind, type, EntryPicture + i);
                yield return new StoryShape(kind, type);
            }
            if (type == MenzoConversations.Changes) yield return new StoryShape(kind, MenzoConversations.Changed);
            if (type == MenzoConversations.Turns) yield return new StoryShape(kind, MenzoConversations.Turned);
            foreach (int after in MenzoEvents.AfterTalkOrFight(type)) if (after >= 0) yield return new StoryShape(kind, after);
            foreach (var shape in MenzoScenes.Becomes(g, type)) yield return shape;
        }

        /// <summary>The figure whose coming the party turns to and sees: the first picture of that, and how many there are; its own pictures follow them.</summary>
        const int EnteringType = 0xd, EntryPicture = 0x187, EntryPictures = 4;

        /// <summary>
        /// A figure of type <paramref name="type"/> appears in the middle of cell (<paramref name="col"/>,
        /// <paramref name="row"/>), facing the party: in a new place of the level's list, in a full one in the place of a
        /// figure that is dead or away, else not at all. Its hit points are the type's hit dice, not doubled as those the
        /// level places; three types have fixed ones. Nothing tests whether the cell is free.
        /// </summary>
        [PortedFrom("menzo-code2", "0x00010010")]
        [OriginalBug("DF-E687", "the type whose coming is seen kept the pictures its last coming or death had given it: a game loaded after a new start showed one still coming, and the death of one gave the others another type's",
                     "Thomas, 23.12.2026: whoever stands there has the type's own pictures, after loading too", "0x00010010, 0x00030120, 0x0002af50")]
        public IEnumerable<Request> CreateFigure(int type, int col, int row)
        {
            var figures = g.Here.Monsters;
            int at = figures.Count < MaxFigures ? figures.Count : figures.FindIndex(f => f.Dead || f.Absent);
            if (at < 0) yield break;
            var kind = g.TypeNumbered(type);
            var m = new PlacedObject
            {
                Col = col << 16 | PartyMotion.CellCentre, Row = row << 16 | PartyMotion.CellCentre,
                Cell = row * g.Here.Data.Width + col, Type = type, Flags = kind.Flags,
                Hp = type == 0x1e ? 92 : type == 4 ? 60 : type == EnteringType ? kind.HitDice * 8 : Dice.Roll(g.Random, kind.HitDice, 8, 0, 0),
            };
            m.Walk = new FigureWalkState { Angle = ToParty(m.Col, m.Row) };
            if (at == figures.Count) figures.Add(m);
            else figures[at] = m;
            g.FiguresChanged++;
            if (type != EnteringType) yield break;
            g.Facing = 90;
            kind.ImageBase = EntryPicture;
            for (int i = 0; i < EntryPictures; i++)
            {
                yield return Request.Call(WorldStepAndRender());
                yield return Request.Frame(g.FrameTicks);
                kind.ImageBase++;
            }
        }
    }
}
