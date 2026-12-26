// SPDX-License-Identifier: GPL-3.0-only
// A game without story rules: every question the ported mechanics ask gets the answer that leaves the general rule as it
// is. A game whose rules are not all there yet starts from it and overrides what it has.
using System.Collections.Generic;

namespace DreamForge.Simulation
{
    /// <summary>The neutral answer to every member of <see cref="IStoryHooks"/>.</summary>
    public class PlainStoryHooks : IStoryHooks
    {
        public virtual IEnumerable<Request> TouchWall(int slot, Out<int> result) { yield break; }
        public virtual bool PartyPushed => false;
        public virtual void Leaving(int level, int newLevel) { }
        public virtual void Saving(DreamForge.Formats.SaveGame save) { }
        public virtual void Loading(DreamForge.Formats.SaveGame save) { }
        public virtual void Loaded(DreamForge.Formats.SaveGame save) { }
        public virtual IEnumerable<Request> FixtureTouched(int fixture, Out<int> result) { yield break; }
        public virtual void LevelEntryFlags(int level) { }
        public virtual IEnumerable<Request> SetPresence() { yield break; }
        public virtual IEnumerable<Request> BeforeColours() { yield break; }
        public virtual IEnumerable<Request> Arrive(int level, int oldLevel) { yield break; }
        public virtual IEnumerable<Request> Teleported(int oldLevel) { yield break; }
        public virtual bool StoryState(int argument, out bool closeObject) { closeObject = false; return false; }
        public virtual IEnumerable<Request> TriggerStory(int argument, Out<int> endsScript) { yield break; }
        public virtual IEnumerable<Request> DispatchEvent() { yield break; }
        public virtual int PointerTarget(int kind, int index) => 0;
        public virtual IEnumerable<Request> SpriteClicked(int kind, int index, int fl, Out<int> handled) { yield break; }
        public virtual IEnumerable<Request> WallSpoken(int picture) { yield break; }
        public virtual (int File, int Entry, int Turns)? SpeakerPicture(int speaker) => null;
        public virtual IEnumerable<Request> ItemPickedUp(int type) { yield break; }
        public virtual void ItemTaken(int type) { }
        public virtual IEnumerable<Request> UseItem(int member, int hand, int target, Out<int> handled) { yield break; }
        public virtual IEnumerable<Request> ItemDropped(int type) { yield break; }
        public virtual void SlotChanged(int member, int slot, int oldItem, int newItem) { }
        public virtual int JoinItems(int inSlot, int held) => -1;
        public virtual void EffectEnded(int member, int effect) { }
        public virtual IEnumerable<Request> HalfHourPassed() { yield break; }
        public virtual bool SpecialStrike(PlacedObject monster, out MonsterStrike strike, out int angle) { strike = MonsterStrike.None; angle = 0; return false; }
        public virtual bool SparedSpecialAttacks(int member) => false;
        public virtual bool DrainsStrengthNow(PlacedObject monster) => true;
        public virtual bool ResistsParalysis(PlacedObject monster, int member) => false;
        public virtual int HitPointsAfter(PlacedObject monster, int damage) => monster.Hp - damage;
        public virtual MonsterDamage MonsterDied(PlacedObject monster) => MonsterDamage.Dead;
        public virtual int SpellItemDamage(int member, int item, PlacedObject monster, out int sound) { sound = -1; return 0; }
        public virtual bool WeaponHit(int member, int weapon, PlacedObject monster, int roll, ref int damage) => false;
        public virtual IEnumerable<Request> BlowLanded(PlacedObject figure, int member) { yield break; }
        public virtual IEnumerable<Request> MemberDies(int member) { yield break; }
        public virtual IEnumerable<Request> CellEntered() { yield break; }
        public virtual void MemberDied(int member) { }
        public virtual int SaveBonus(int member, bool spell) => 0;
        public virtual int FigureRollChange(int member) => 0;
        public virtual bool HiddenFrom(int member, PlacedObject figure) => false;
        public virtual int FigureHits(PlacedObject figure, int member, int flags, int damage) => damage;
        public virtual IEnumerable<Request> FigureFell(int index) { yield break; }
        public virtual IEnumerable<Request> WorldStepAndRender() { yield break; }
        public virtual void UpdateAmbient() { }
        public virtual IEnumerable<Request> Revived(PlacedObject monster) { yield break; }
        public virtual IEnumerable<Request> DeathScripts(PlacedObject monster) { yield break; }
        public virtual FigureRole FigureRole(int type) => DreamForge.Simulation.FigureRole.Plain;
        public virtual int FigureWakeSound(int type) => -1;
        public virtual bool MissileSpares(int member) => false;
        public virtual bool MissileWarded(int member, int missileType) => false;
        public virtual bool HasScriptItem(int word, out bool has)
        {
            has = false;
            return false;
        }

        public virtual bool RemoveScriptItem(int word) => false;
        public virtual void LineSaid(int conversation, ref int voice, ref int text) { }
        public virtual int AnswerSpeaker(int conversation, int text) => -1;
        public virtual void CompanionJoined(int slot, int template) { }
        public virtual IEnumerable<Request> CompanionStored(int slot, int template) { yield break; }
        public virtual void HideFigures(int word) { }
        public virtual void GiveItem(int type) { }
        public virtual bool ScriptSoundPlays(int sound) => true;
        public virtual int ReplyVoice(int conversation, int voice) => DialogueState.VoiceNone;
        public virtual IEnumerable<Request> CompanionFarewell(int slot) { yield break; }
        public virtual bool ConversationKeepsMusic(int conversation) => false;
        public virtual bool ConversationSkipsMusic(int conversation) => false;
        public virtual IEnumerable<Request> CompanionAsked(int slot, Out<int> stays) { yield break; }
        public virtual IEnumerable<Request> ScriptOp(int op, Out<int> handled) { yield break; }
        public virtual bool ScriptFlag(int flag, out bool set) => set = false;
        public virtual int NextConversation(int conversation) => -1;
        public virtual bool StaysInConversation(int conversation, int member) => false;
        public virtual IEnumerable<Request> ConversationPlayed(int conversation) { yield break; }
        public virtual IEnumerable<Request> ConversationEnded(int conversation, uint[] flagsAtStart, Out<int> musicBack) { musicBack.Value = 1; yield break; }
        public virtual IEnumerable<Request> PlayScene(int scene, Out<FilmResult> result = null) { yield break; }
    }
}
