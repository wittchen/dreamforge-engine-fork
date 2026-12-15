// SPDX-License-Identifier: GPL-3.0-only
// Strahd's Possession's own rules where the ported mechanics ask the game (IStoryHooks): the quest flags of entering
// a level, the fixtures that move the party, which figure types are hostile; the figures' presence, arriving and
// leaving (StrahdWorld), the story events and films (StrahdStory) and the mirrors (StrahdMirrors).
using System;
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public sealed class StrahdHooks : IStoryHooks
    {
        readonly GameState g;

        public StrahdHooks(GameState state) { g = state ?? throw new ArgumentNullException(nameof(state)); }

        /// <summary>Hostile figure types: below 0x22, and 0x50.</summary>
        [PortedFrom("revenloft-re", "src/game/monster/kinds.c", "mon_type_is_hostile")]
        public static bool IsHostileType(int type) => type < 0x22 || type == 0x50;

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

        /// <summary>The story events of the items taken to the cursor.</summary>
        [PortedFrom("revenloft-re", "src/game/world/interact.c", "floor_item_take")]
        [NotOriginal(NotOriginalKind.Placeholder, "the story events per item number come with the cursor and the floor items: none is raised")]
        public void ItemTaken(int type) { }

        /// <summary>The game's own item numbers of a hand's use.</summary>
        [PortedFrom("revenloft-re", "src/game/items/use.c", "item_use_hand")]
        [NotOriginal(NotOriginalKind.Placeholder, "the story items, documents and special cases come with the hands: the game takes no use")]
        public IEnumerable<Request> UseItem(int member, int hand, int target, Out<int> handled)
        {
            handled.Value = 0;
            yield break;
        }

        /// <summary>The seed puzzle after an item was put on the floor.</summary>
        [PortedFrom("revenloft-re", "src/game/world/interact.c", "floor_item_drop")]
        [NotOriginal(NotOriginalKind.Placeholder, "the seed puzzle check comes with the story items: nothing is checked")]
        public IEnumerable<Request> ItemDropped(int type) { yield break; }
    }
}
