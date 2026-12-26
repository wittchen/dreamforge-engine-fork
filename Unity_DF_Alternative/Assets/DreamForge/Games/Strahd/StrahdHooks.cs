// SPDX-License-Identifier: GPL-3.0-only
// Strahd's Possession's own rules where the ported mechanics ask the game (IStoryHooks): the quest flags of entering
// a level, the fixtures that move the party, which figure types are hostile; the figures' presence, arriving and
// leaving (StrahdWorld), the story events and films (StrahdStory), the mirrors (StrahdMirrors) and combat (StrahdCombat).
using System;
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public sealed class StrahdHooks : IStoryHooks
    {
        readonly GameState g;

        public StrahdHooks(GameState state)
        {
            g = state ?? throw new ArgumentNullException(nameof(state));
            g.OwnMenu = _ => g.Style == PlayStyle.Original ? Array.Empty<Request>() : MenuOverlay.Run(g, null);     // the original's strip opens at the edge without a click (StrahdMainLoop)
        }

        /// <summary>Hostile figure types: below 0x22, and 0x50.</summary>
        [PortedFrom("revenloft-re", "src/game/monster/kinds.c", "mon_type_is_hostile")]
        public static bool IsHostileType(int type) => type < 0x22 || type == 0x50;

        public bool PartyPushed => false;
        public void Leaving(int level, int newLevel) { }     // the original asks nothing before a level is read
        public void Saving(DreamForge.Formats.SaveGame save) { }     // the common state is all this game saves
        public void Loading(DreamForge.Formats.SaveGame save) { }
        public void Loaded(DreamForge.Formats.SaveGame save) { }

        /// <summary>Entering level 0x1a sets quest flag 0x1d, entering level 0xb quest flag 0x1e.</summary>
        [PortedFrom("revenloft-re", "src/game/level/load.c", "level_entry_flags")]
        public void LevelEntryFlags(int level)
        {
            if (level == 0x1a) g.SetQuestFlag(0x1d);
            if (level == 0xb) g.SetQuestFlag(0x1e);
        }

        /// <summary>
        /// The party touches fixture <paramref name="fixture"/>: type 0x54 in frame 1 on level 0x17 takes it to level 0x13
        /// (cell 3, 10), on level 0xa to level 6 (cell 6, 0x3e), facing 180; otherwise it passes type 0x54. Type 0x7a
        /// starts the finale. Any other fixture follows the general rule.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/party/move.c", "move_fixture_blocks")]
        public IEnumerable<Request> FixtureTouched(int fixture, Out<int> result)
        {
            var f = g.Here.Fixtures[fixture];
            if (f.Type == 0x54)
            {
                result.Value = 0;
                if (f.Frame != 1) yield break;
                if (g.Level == 0x17) yield return Request.Call(MoveParty(3, 0xa, 0x13));
                else if (g.Level == 0xa) yield return Request.Call(MoveParty(6, 0x3e, 6));
                else yield break;
                result.Value = 2;
                yield break;
            }
            if (f.Type != 0x7a)
            {
                result.Value = -1;
                yield break;
            }
            yield return Request.Call(StrahdWorld.EnterFinale(g));
            result.Value = 2;
        }

        IEnumerable<Request> MoveParty(int col, int row, int level)
        {
            g.PartyX = col << 16 | PartyMotion.CellCentre;
            g.PartyY = row << 16 | PartyMotion.CellCentre;
            g.SetFacing(180);
            yield return Request.Call(LevelEntry.Enter(g, level));
        }

        public IEnumerable<Request> TouchWall(int slot, Out<int> result) => StrahdMirrors.Touch(g, slot, result);

        public IEnumerable<Request> SetPresence() => StrahdWorld.SetPresence(g);

        public IEnumerable<Request> BeforeColours() { yield break; }

        public IEnumerable<Request> Arrive(int level, int oldLevel) => StrahdWorld.Arrive(g, level, oldLevel);

        public IEnumerable<Request> Teleported(int oldLevel) => StrahdWorld.Teleported(g, oldLevel);

        /// <summary>Operation 11 with argument 13 is Irmgarde breaking the wall; when she does, the operation's object closes.</summary>
        [PortedFrom("revenloft-re", "src/game/script/trigops.c", "script_trigger_op")]
        public bool StoryState(int argument, out bool closeObject)
        {
            closeObject = false;
            if (argument != 13) return false;
            closeObject = StrahdStory.IrmgardeBreaksWall(g);
            return true;
        }

        /// <summary>Operation 11: 11 Strahd returns, 12 the possession, any other number a film, which ends the script.</summary>
        [PortedFrom("revenloft-re", "src/game/script/trigger.c", "script_run_trigger")]
        public IEnumerable<Request> TriggerStory(int argument, Out<int> endsScript)
        {
            endsScript.Value = 0;
            if (argument == 11) yield return Request.Call(StrahdStory.StrahdReturns(g));
            else if (argument == 12) yield return Request.Call(StrahdStory.PossessMember(g));
            else
            {
                yield return Request.Call(StrahdStory.PlayScene(g, argument));
                endsScript.Value = 1;
            }
        }

        public IEnumerable<Request> DispatchEvent() => StrahdStory.Dispatch(g);

        public int PointerTarget(int kind, int index) => StrahdSprites.PointerTarget(g, kind, index);

        public IEnumerable<Request> SpriteClicked(int kind, int index, int fl, Out<int> handled) => StrahdSprites.SpriteClicked(g, kind, index, fl, handled);

        public IEnumerable<Request> ItemPickedUp(int type) => StrahdSprites.ItemPickedUp(g, type);

        /// <summary>
        /// The story events of the items taken to the cursor: the pieces 0x61 to 0x64 while the party holds 0x35 (0xf), 0x49
        /// (0x25), 0x9e (0x36), 0x5f (0x37), 0x8b (0x38), another elven chain (0x39), 0xa7 to 0xc9 (0x3a), 0x77 (0x3c), 0x75
        /// (0x29), 0x74 with quest flag 0x51 (0x2f); a later one in this order wins.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/world/interact.c", "floor_item_take")]
        public void ItemTaken(int type)
        {
            if (type >= 0x61 && type <= 0x64 && StrahdParty.HasItem(g, 0x35)) g.PendingStoryEvent = 0xf;
            if (type == 0x49) g.PendingStoryEvent = 0x25;
            if (type == 0x9e) g.PendingStoryEvent = 0x36;
            if (type == 0x5f) g.PendingStoryEvent = 0x37;
            if (type == 0x8b) g.PendingStoryEvent = 0x38;
            if (ItemRules.IsElvenChain(g, type) && type != 0x5f) g.PendingStoryEvent = 0x39;
            if (type >= 0xa7 && type <= 0xc9) g.PendingStoryEvent = 0x3a;
            if (type == 0x77) g.PendingStoryEvent = 0x3c;
            if (type == 0x75) g.PendingStoryEvent = 0x29;
            if (type == 0x74 && g.TestQuestFlag(0x51) != 0) g.PendingStoryEvent = 0x2f;
        }

        /// <summary>The game's own item numbers of a hand's use (<see cref="StrahdItemUse.Use"/>).</summary>
        public IEnumerable<Request> UseItem(int member, int hand, int target, Out<int> handled) => StrahdItemUse.Use(g, member, hand, target, handled);

        // Stage "items and inventory": this game has no items of these kinds.
        public void SlotChanged(int member, int slot, int oldItem, int newItem) { }
        public int JoinItems(int inSlot, int held) => -1;
        public void EffectEnded(int member, int effect) { }
        public IEnumerable<Request> HalfHourPassed() { yield break; }

        /// <summary>The marker item (ITEM_PUZZLE_MARKER): dropping one checks the seed puzzle.</summary>
        public const int PuzzleMarker = 0x89;

        /// <summary>The seed puzzle after a marker was put on the floor.</summary>
        [PortedFrom("revenloft-re", "src/game/world/interact.c", "floor_item_drop")]
        public IEnumerable<Request> ItemDropped(int type)
        {
            if (type == PuzzleMarker) yield return Request.Call(StrahdStoryItems.CheckSeedPuzzle(g));
        }

        // Combat: StrahdCombat.
        public bool SpecialStrike(PlacedObject monster, out MonsterStrike strike, out int angle) => StrahdCombat.SpecialStrike(monster, out strike, out angle);

        public bool SparedSpecialAttacks(int member) => StrahdCombat.Spared(g, member);

        public bool DrainsStrengthNow(PlacedObject monster) => StrahdCombat.DrainsStrengthNow(monster);

        public bool ResistsParalysis(PlacedObject monster, int member) => StrahdCombat.ResistsParalysis(g, monster, member);

        public int HitPointsAfter(PlacedObject monster, int damage) => StrahdCombat.HitPointsAfter(monster, damage);

        public MonsterDamage MonsterDied(PlacedObject monster) => StrahdCombat.Died(g, monster);

        public int SpellItemDamage(int member, int item, PlacedObject monster, out int sound) => StrahdCombat.SpellItemDamage(g, member, item, monster, out sound);

        public bool WeaponHit(int member, int weapon, PlacedObject monster, int roll, ref int damage) => StrahdCombat.WeaponHit(g, weapon, monster, roll, ref damage);

        public IEnumerable<Request> BlowLanded(PlacedObject figure, int member) { yield break; }
        public IEnumerable<Request> MemberDies(int member) { yield break; }
        public IEnumerable<Request> CellEntered() { yield break; }

        public void MemberDied(int member) => StrahdCombat.MemberDied(g, member);

        public IEnumerable<Request> WorldStepAndRender()
        {
            yield return Request.Call(StrahdMainLoop.WorldStepAndRender(g));
        }

        public void UpdateAmbient() => StrahdAmbient.Update(g);     // stage "sound", area "effects and voices in the simulation"

        // Combat sequences: StrahdCombat.
        public IEnumerable<Request> Revived(PlacedObject monster) => StrahdCombat.Revived(g, monster);

        public IEnumerable<Request> DeathScripts(PlacedObject monster) => StrahdCombat.DeathScripts(g, monster);

        // (end of the combat sequences' members)

        // Figures and missiles: StrahdCombat.
        public FigureRole FigureRole(int type) => StrahdCombat.Role(type);

        public int FigureWakeSound(int type) => StrahdCombat.WakeSound(type);

        public bool MissileSpares(int member) => StrahdCombat.Spared(g, member);

        // Rules this game does not have.
        public int SaveBonus(int member, bool spell) => 0;
        public int FigureRollChange(int member) => 0;
        public bool HiddenFrom(int member, PlacedObject figure) => false;
        public int FigureHits(PlacedObject figure, int member, int flags, int damage) => damage;
        public IEnumerable<Request> FigureFell(int index) { yield break; }

        public bool MissileWarded(int member, int missileType) => StrahdCombat.MissileWarded(g, member, missileType);

        // (end of the figures' and missiles' members)

        // Conversations: StrahdConversations, StrahdParty.
        public bool HasScriptItem(int word, out bool has)
        {
            has = word == DialogueScript.NoTarget && StrahdParty.HasAllItemPieces(g);
            return word == DialogueScript.NoTarget;
        }

        public bool RemoveScriptItem(int word) => false;
        public void LineSaid(int conversation, ref int voice, ref int text) { }
        public int AnswerSpeaker(int conversation, int text) => -1;
        public void CompanionJoined(int slot, int template) { }
        public IEnumerable<Request> CompanionStored(int slot, int template) { yield break; }

        public void HideFigures(int word) => StrahdConversations.HideFigures(g, word);

        public void GiveItem(int type) => StrahdParty.GiveItem(g, type);

        public bool ScriptSoundPlays(int sound) => StrahdConversations.ScriptSoundPlays(sound);

        public int ReplyVoice(int conversation, int voice) => StrahdConversations.ReplyVoice(conversation, voice);     // stage "sound", area "effects and voices in the simulation"

        public IEnumerable<Request> CompanionFarewell(int slot) => StrahdConversations.Farewell(g, slot);

        public bool ConversationKeepsMusic(int conversation) => conversation == StrahdConversations.KeepsMusic;

        public bool ConversationSkipsMusic(int conversation) => conversation == StrahdConversations.SkipsMusic;

        public IEnumerable<Request> CompanionAsked(int slot, Out<int> stays) { yield break; }
        public IEnumerable<Request> ScriptOp(int op, Out<int> handled) { yield break; }
        public bool ScriptFlag(int flag, out bool set) => set = false;
        public int NextConversation(int conversation) => -1;
        public IEnumerable<Request> WallSpoken(int picture) { yield break; }
        public (int File, int Entry, int Turns)? SpeakerPicture(int speaker) => null;
        public bool StaysInConversation(int conversation, int member) => StrahdConversations.Stays(g, conversation, member);

        public IEnumerable<Request> ConversationPlayed(int conversation) => StrahdConversations.Played(g, conversation);

        public IEnumerable<Request> ConversationEnded(int conversation, uint[] flagsAtStart, Out<int> musicBack) =>
            StrahdConversations.Ended(g, conversation, flagsAtStart, musicBack);

        public IEnumerable<Request> PlayScene(int scene, Out<FilmResult> result = null) => StrahdStory.PlayScene(g, scene, result);

        // (end of the conversations' members)
    }
}
