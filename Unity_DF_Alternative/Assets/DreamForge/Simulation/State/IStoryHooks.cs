// SPDX-License-Identifier: GPL-3.0-only
// Where ported mechanics call a game's own story rules (docs/architecture.md, "Games"). The member names are general;
// the original function each one stands for is named in its comment. A game that runs on the simulation implements
// it in DreamForge.Games. Members that can show a picture or wait are sequences (docs/architecture.md, "Control flow").
using System.Collections.Generic;

namespace DreamForge.Simulation
{
    public interface IStoryHooks
    {
        /// <summary>
        /// The party walks into a solid wall of wall type <paramref name="slot"/> (story_mirror_touch, revenloft-re
        /// src/game/party/move.c:265): <paramref name="result"/> gets 0 when the wall blocks, 1 when the game moved the
        /// party elsewhere (the move counts as free), 2 when the game handled the touch and put the party back (the move
        /// ends there, blocked; B109), <see cref="PartyMotion.WallLetsThrough"/> when the party goes through this wall: its cell
        /// does not block, the others are tested on.
        /// </summary>
        IEnumerable<Request> TouchWall(int slot, Out<int> result);

        /// <summary>A field pushes the party just now: it walks against it at the engine's pace or faster (<see cref="PartyDrive.Pace"/>).</summary>
        bool PartyPushed { get; }

        /// <summary>
        /// The party's box touches fixture <paramref name="fixture"/> of the current level (the special cases of
        /// move_fixture_blocks, src/game/party/move.c:164): <paramref name="result"/> gets -1 when the general rule holds
        /// (a solid fixture blocks), 0 when the party passes it, 1 when it blocks, 2 when the game moved the party
        /// elsewhere. It starts at -1.
        /// </summary>
        IEnumerable<Request> FixtureTouched(int fixture, Out<int> result);

        /// <summary>The running game is collected into <paramref name="save"/>: the game puts in what only it has.</summary>
        void Saving(DreamForge.Formats.SaveGame save);

        /// <summary><paramref name="save"/>'s common parts are taken over, its level is entered next: the game takes what only it has.</summary>
        void Loading(DreamForge.Formats.SaveGame save);

        /// <summary><paramref name="save"/>'s level is entered: the game sets what the entry had changed.</summary>
        void Loaded(DreamForge.Formats.SaveGame save);

        /// <summary>The party is about to go from level <paramref name="level"/> to <paramref name="newLevel"/>, which is not read yet.</summary>
        void Leaving(int level, int newLevel);

        /// <summary>The quest flags entering level <paramref name="level"/> sets, also when it is the current one (level_entry_flags, src/game/level/load.c:311).</summary>
        void LevelEntryFlags(int level);

        /// <summary>
        /// Which figures of the level just read or taken back are present, after the game's own rules for the party on
        /// entering (level_set_monster_presence, src/game/level/load.c:175).
        /// </summary>
        IEnumerable<Request> SetPresence();

        /// <summary>What is still shown in the colours of the level left, when the new one is read.</summary>
        IEnumerable<Request> BeforeColours();

        /// <summary>
        /// What arriving in level <paramref name="level"/> from <paramref name="oldLevel"/> starts: the pending story
        /// event and the game's rules on arriving (level_arrival_events, the story part of level_enter,
        /// level_arrival_quests, src/game/level/load.c:264-541).
        /// </summary>
        IEnumerable<Request> Arrive(int level, int oldLevel);

        /// <summary>
        /// The party was teleported from level <paramref name="oldLevel"/> to the current one: companions who leave there
        /// leave (the end of party_teleport, src/game/party/move.c:383).
        /// </summary>
        IEnumerable<Request> Teleported(int oldLevel);

        /// <summary>
        /// The state part of trigger operation 11 with <paramref name="argument"/> (script_trigger_op,
        /// src/game/script/trigops.c): false when it has none (the rest is <see cref="TriggerStory"/>'s); else it is
        /// done, and <paramref name="closeObject"/> says whether the cell object of the operation closes.
        /// </summary>
        bool StoryState(int argument, out bool closeObject);

        /// <summary>
        /// The rest of trigger operation 11 with <paramref name="argument"/> (script_run_trigger,
        /// src/game/script/trigger.c): <paramref name="endsScript"/> gets 1 when the script ends after it (a film).
        /// </summary>
        IEnumerable<Request> TriggerStory(int argument, Out<int> endsScript);

        /// <summary>Runs the pending story event (story_event_dispatch, src/game/story/events.c:95).</summary>
        IEnumerable<Request> DispatchEvent();

        /// <summary>
        /// What the pointer is over in the 3D view: figure (<paramref name="kind"/> 1) or fixture (2) number
        /// <paramref name="index"/> of the current level. 2 = something to click or talk to, 1 = a hostile figure,
        /// 0 = nothing (the rules after the hit of view_target_at_cursor, src/game/monster/kinds.c:79), 3 = something to take.
        /// </summary>
        int PointerTarget(int kind, int index);

        /// <summary>
        /// A click with buttons <paramref name="fl"/> on figure (<paramref name="kind"/> 1) or fixture (2) number
        /// <paramref name="index"/>: <paramref name="handled"/> gets 1 when the game took the click (the rules after the
        /// hit of interact_click_sprites for figures and fixtures, src/game/world/interact.c:865).
        /// </summary>
        IEnumerable<Request> SpriteClicked(int kind, int index, int fl, Out<int> handled);

        /// <summary>Picture <paramref name="picture"/> on a wall was clicked, one of those that are said instead of shown (<see cref="ClickTables.SpokenFrom"/>).</summary>
        IEnumerable<Request> WallSpoken(int picture);

        /// <summary>
        /// The picture over a line of <see cref="PartySay"/> for a speaker's number that is no member of the party: its RES file
        /// and entry, and how many entries from there on take turns by chance (1: it stands); null: the general one.
        /// </summary>
        (int File, int Entry, int Turns)? SpeakerPicture(int speaker);

        /// <summary>
        /// Item type <paramref name="type"/> was picked up from the floor with a click: what the game starts with it (the
        /// end of the floor item case of interact_click_sprites, src/game/world/interact.c:891-895).
        /// </summary>
        IEnumerable<Request> ItemPickedUp(int type);

        /// <summary>
        /// Floor item type <paramref name="type"/> was taken to the cursor: the story event the game raises for it, if any
        /// (the pending story events at the end of floor_item_take, src/game/world/interact.c:513-522).
        /// </summary>
        void ItemTaken(int type);

        /// <summary>
        /// Member <paramref name="member"/> uses the item in hand <paramref name="hand"/> (the third argument of
        /// item_use_hand is <paramref name="target"/>): <paramref name="handled"/> gets 1 when the game's own item numbers
        /// took the use (the story items, documents and the game's special cases of item_use_hand,
        /// src/game/items/use.c:777), 0 when the general rules go on. Hand -1: the item on the cursor
        /// (<see cref="GameState.HeldItem"/>), used on the member's doll (<see cref="ItemTables.DrunkAtHead"/>); no hand is
        /// busy then, and an item used up empties the cursor.
        /// </summary>
        IEnumerable<Request> UseItem(int member, int hand, int target, Out<int> handled);

        /// <summary>
        /// Item type <paramref name="type"/> was put on the floor of the current level: what the game checks then (the seed
        /// puzzle at the end of floor_item_drop, src/game/world/interact.c:609).
        /// </summary>
        IEnumerable<Request> ItemDropped(int type);

        // ==== Stage "items and inventory" (begin) ====

        /// <summary>
        /// Item slot <paramref name="slot"/> of member <paramref name="member"/> holds <paramref name="newItem"/> now, where
        /// <paramref name="oldItem"/> was (-1: empty): called after the change on every way an item takes, for what an item
        /// does while it is worn (M: the helms). The general effects (gloves, rings) are the mechanics' own.
        /// </summary>
        void SlotChanged(int member, int slot, int oldItem, int newItem);

        /// <summary>
        /// The item that <paramref name="held"/>, put on <paramref name="inSlot"/>, becomes with it
        /// (<see cref="ItemTables.Joins"/>), with what the story starts then; -1 when the two do not go together. The caller
        /// puts the new item into the slot and empties the cursor.
        /// </summary>
        int JoinItems(int inSlot, int held);

        /// <summary>
        /// Timed effect <paramref name="effect"/> (its number, over both words) of member <paramref name="member"/> has ended,
        /// its bit and end time cleared: what the game undoes besides the general effects (MemberEffects.EffectExpire). What
        /// takes frames, as a fall, is the game's main loop's, after MemberEffects.ExpireEffects.
        /// </summary>
        void EffectEnded(int member, int effect);

        /// <summary>Half an hour of game time has passed, after the poison and disease step (<see cref="GameClock.AdvanceTime"/>).</summary>
        IEnumerable<Request> HalfHourPassed();

        // ==== Stage "items and inventory" (end) ====

        // Combat: the game's rules for its own figure types and people (revenloft-re src/game/combat/combrule.c, damage.c).
        // None of them shows a picture or waits.

        /// <summary>
        /// A figure's attack that is not a blow (the first tests of combat_monster_strike, combrule.c:85-90): true with
        /// <paramref name="strike"/> <see cref="MonsterStrike.Slay"/> (a gaze) or <see cref="MonsterStrike.Shoot"/> and the
        /// missile's <paramref name="angle"/>; false for a blow.
        /// </summary>
        bool SpecialStrike(PlacedObject monster, out MonsterStrike strike, out int angle);

        /// <summary>
        /// Member <paramref name="member"/> takes no special attacks (level and strength drain, paralysis, poison, disease)
        /// and a blow never brings it to <see cref="CombatTables.SparedMinHp"/> hit points or below (the game's spared
        /// companion, combrule.c:114 and :173).
        /// </summary>
        bool SparedSpecialAttacks(int member);

        /// <summary>The strength drain of a figure whose type drains strength works now (combat_monster_afflict, combrule.c:155-158).</summary>
        bool DrainsStrengthNow(PlacedObject monster);

        /// <summary>Member <paramref name="member"/> is not paralysed by the figure, before any saving throw (combrule.c:159-161: the race, an item in hand, a ring).</summary>
        bool ResistsParalysis(PlacedObject monster, int member);

        /// <summary>The figure's hit points after <paramref name="damage"/> (combat_monster_take_damage, combrule.c:202-207); the general rule is fewer by the damage.</summary>
        int HitPointsAfter(PlacedObject monster, int damage);

        /// <summary>
        /// What the death of figure <paramref name="monster"/> does, its hit points at 0 or below (the switch of
        /// combat_monster_take_damage, combrule.c:210-239): the game's quest flags, drops, story events and walls.
        /// </summary>
        MonsterDamage MonsterDied(PlacedObject monster);

        /// <summary>
        /// The damage of hand item <paramref name="item"/>, a spell in hand, on <paramref name="monster"/> and its
        /// <paramref name="sound"/> from the combat sounds, -1 none (spell_item_damage, combrule.c:267-287).
        /// </summary>
        int SpellItemDamage(int member, int item, PlacedObject monster, out int sound);

        /// <summary>
        /// A weapon's own rule on a hit (party_attack_resolve, combrule.c:322-333): true when it set
        /// <paramref name="damage"/> itself; false when the figure's immunities apply. <paramref name="roll"/> is the d20 shown.
        /// </summary>
        bool WeaponHit(int member, int weapon, PlacedObject monster, int roll, ref int damage);

        /// <summary>What the game's own things take off the number member <paramref name="member"/> must reach in a saving throw, against spells (<paramref name="spell"/>) or death.</summary>
        int SaveBonus(int member, bool spell);

        /// <summary>What the game's own effects of the party add to a figure's attack roll against member <paramref name="member"/>.</summary>
        int FigureRollChange(int member);

        /// <summary><paramref name="figure"/> cannot see member <paramref name="member"/>, by a rule of the game's own.</summary>
        bool HiddenFrom(int member, PlacedObject figure);

        /// <summary>
        /// The blow of <paramref name="figure"/>, with the flags of its attack (<see cref="Formats.NpcAttack"/>), has hit
        /// member <paramref name="member"/>: what it does beside the damage happens here; returns the damage.
        /// </summary>
        int FigureHits(PlacedObject figure, int member, int flags, int damage);

        /// <summary>Figure <paramref name="index"/> of the level, dead, has fallen: what follows in the story.</summary>
        IEnumerable<Request> FigureFell(int index);

        /// <summary>The blow of <paramref name="figure"/> has hurt member <paramref name="member"/>: what follows in the story.</summary>
        IEnumerable<Request> BlowLanded(PlacedObject figure, int member);

        /// <summary>Member <paramref name="member"/> dies of its wounds, its magic is gone: what it still says, before <see cref="MemberDied"/>.</summary>
        IEnumerable<Request> MemberDies(int member);

        /// <summary>The party has come into another cell of its level.</summary>
        IEnumerable<Request> CellEntered();

        /// <summary>Member <paramref name="member"/> has died of its wounds (combat_member_died, damage.c:47-57: the game's story of a death).</summary>
        void MemberDied(int member);

        /// <summary>
        /// One frame of the world in the game's own order (world_step_and_render: walls, view, the cells seen, the world
        /// step, the scene captured), where combat and missiles draw one in the middle of a rule (missile_launch,
        /// game_over_sequence, a figure that rises again). A sequence, since the world step can start a fight.
        /// </summary>
        IEnumerable<Request> WorldStepAndRender();

        /// <summary>
        /// The game's ambient sound and music after a frame (snd_update_ambient), when the play screen is drawn again
        /// (view_redraw_screen); the game's own main loop calls its ambience after each frame itself. Stage "sound", area
        /// "effects and voices in the simulation".
        /// </summary>
        void UpdateAmbient();

        // Combat sequences: the game's parts of the party's and the figures' attacks, the deaths and the defeat
        // (revenloft-re src/game/combat/combat.c, src/game/party/party.c, src/game/spells/cast.c).

        /// <summary>
        /// Figure <paramref name="monster"/> has risen again (<see cref="MonsterDamage.Revived"/>) and its frame was drawn:
        /// what the game starts then (the encounter of combat_damage_monster, combat.c:536).
        /// </summary>
        IEnumerable<Request> Revived(PlacedObject monster);

        /// <summary>
        /// Figure <paramref name="monster"/> died with the game's scripts (<see cref="MonsterDamage.DeadWithScripts"/>): the
        /// scripts and music changes of its death, before the death sound and the experience (combat_damage_monster, combat.c:538-543).
        /// </summary>
        IEnumerable<Request> DeathScripts(PlacedObject monster);

        // (end of the combat sequences' members)

        // Figures and missiles: the game's own figure types' behaviour and the items and types the missiles name
        // (revenloft-re src/game/monster/monster.c, src/game/combat/missile.c).

        /// <summary>
        /// How figure type <paramref name="type"/> thinks and walks where the original names the type (mon_think, mon_move,
        /// mon_move_ambient): the game's stalker, gazer, walker, wall and perched flutterer; all others are plain.
        /// </summary>
        FigureRole FigureRole(int type);

        /// <summary>The sound a fluttering figure of type <paramref name="type"/> makes as it wakes (mon_move_ambient, monster.c:199-200); -1 none.</summary>
        int FigureWakeSound(int type);

        /// <summary>Member <paramref name="member"/> is never hurt by a missile (missile_hit_party, missile.c:216: the game's spared companion).</summary>
        bool MissileSpares(int member);

        /// <summary>
        /// Member <paramref name="member"/> is warded against missile type <paramref name="missileType"/> (missile_hit_party,
        /// missile.c:221-231: a ring or an effect against fire, an item in hand against the other): a weaker die and +2 on the save.
        /// </summary>
        bool MissileWarded(int member, int missileType);

        // (end of the figures' and missiles' members)

        // Conversations: the game's own numbers around the conversation interpreter and the companions
        // (revenloft-re src/game/script/dialogue.c).

        /// <summary>
        /// Script op 8 with <paramref name="word"/> when it means something of the game's own (all pieces of an item, an
        /// item with two numbers): <paramref name="has"/> says whether the party has it. False: an item's number like any other.
        /// </summary>
        bool HasScriptItem(int word, out bool has);

        /// <summary>Script op 40 with <paramref name="word"/> when the game takes something else than that one item; false: that item.</summary>
        bool RemoveScriptItem(int word);

        /// <summary>
        /// Script op 22 with <paramref name="word"/>: the figures of that type leave the level, with the game's own words
        /// for other groups of figures (dialogue_hide_monsters).
        /// </summary>
        void HideFigures(int word);

        /// <summary>Script op 6: the party gets item type <paramref name="type"/>, with the game's own items given once or changed (party_give_item).</summary>
        void GiveItem(int type);

        /// <summary>Script op 28 plays sound <paramref name="sound"/> of the script sounds; false for the game's sounds it skips (script_step).</summary>
        bool ScriptSoundPlays(int sound);

        /// <summary>
        /// The scripted reply voice that answers voice <paramref name="voice"/> of conversation
        /// <paramref name="conversation"/> (dialogue_say_line), or <see cref="DialogueState.VoiceNone"/>. Stage "sound",
        /// area "effects and voices in the simulation".
        /// </summary>
        int ReplyVoice(int conversation, int voice);

        /// <summary>
        /// Party slot <paramref name="slot"/> leaves the party in a conversation: if it is one of the game's named
        /// companions, a living one says its farewell, and the game's quest flags of the companion change (npc_leave_farewell).
        /// </summary>
        IEnumerable<Request> CompanionFarewell(int slot);

        /// <summary>Conversation <paramref name="conversation"/> leaves the music as it plays: it is neither faded out at the start nor brought back at the end (dialogue_start_encounter).</summary>
        bool ConversationKeepsMusic(int conversation);

        /// <summary>Script op 29 does nothing in conversation <paramref name="conversation"/> but skip its operand (script_step).</summary>
        bool ConversationSkipsMusic(int conversation);

        /// <summary>Script op 2 is about to say text <paramref name="text"/> with voice <paramref name="voice"/>: the game may say another.</summary>
        void LineSaid(int conversation, ref int voice, ref int text);

        /// <summary>The member who says an answer whatever its conditions, the answer's last text being <paramref name="text"/> (-1: not chosen yet); -1: the conditions choose.</summary>
        int AnswerSpeaker(int conversation, int text);

        /// <summary>The companion of template <paramref name="template"/> has joined in slot <paramref name="slot"/>.</summary>
        void CompanionJoined(int slot, int template);

        /// <summary>The companion of slot <paramref name="slot"/> has left and lies in template <paramref name="template"/> again, without its items.</summary>
        IEnumerable<Request> CompanionStored(int slot, int template);

        /// <summary>Member <paramref name="member"/> cannot be chosen to leave in conversation <paramref name="conversation"/>, besides the general rules (dialogue_choose_member_to_drop).</summary>
        bool StaysInConversation(int conversation, int member);

        /// <summary>The player has chosen the companion of slot <paramref name="slot"/> to leave; <paramref name="stays"/> 1: it says why not, and the choice goes on.</summary>
        IEnumerable<Request> CompanionAsked(int slot, Out<int> stays);

        /// <summary>Script op <paramref name="op"/> of the third set (<see cref="DreamForge.Formats.ScriptForm.StoryOps"/>) that is the game's own, its operands still to read; <paramref name="handled"/> 1 when it was.</summary>
        IEnumerable<Request> ScriptOp(int op, Out<int> handled);

        /// <summary>Quest flag <paramref name="flag"/> as a script's jumps ask for it, when it stands for something else there.</summary>
        bool ScriptFlag(int flag, out bool set);

        /// <summary>The conversation that follows <paramref name="conversation"/> on the same screen, -1 none.</summary>
        int NextConversation(int conversation);

        /// <summary>What conversation <paramref name="conversation"/> does when its script has run, before its consequences (the end of dialogue_play).</summary>
        IEnumerable<Request> ConversationPlayed(int conversation);

        /// <summary>
        /// The consequences of conversation <paramref name="conversation"/> after it was played, with the quest flags as
        /// they were when it started (<paramref name="flagsAtStart"/>): walls, level changes and story events (the end of
        /// dialogue_start_encounter). <paramref name="musicBack"/> gets 0 when the music must not come back (the party went
        /// to another level), else 1.
        /// </summary>
        IEnumerable<Request> ConversationEnded(int conversation, uint[] flagsAtStart, Out<int> musicBack);

        /// <summary>
        /// Film <paramref name="scene"/> plays (cine_play; from a conversation's script op 36 and the title): the game's film
        /// with its effect and the play screen drawn again. <paramref name="result"/>, when given, gets whether the film ran
        /// and whether Esc ended it.
        /// </summary>
        IEnumerable<Request> PlayScene(int scene, Out<FilmResult> result = null);

        // (end of the conversations' members)
    }
}
