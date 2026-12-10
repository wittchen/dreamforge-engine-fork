// SPDX-License-Identifier: GPL-3.0-only
// Strahd's Possession's own rules where the ported mechanics ask the game (IStoryHooks): the quest flags of entering
// a level, the fixtures that move the party, which figure types are hostile. The story events, the mirrors, the
// possession and the finale stand at their places as marked placeholders until the story rules are ported.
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
        [NotOriginal(NotOriginalKind.Placeholder, "the finale (story_finale_enter, type 0x7a) is not ported: the fixture blocks the party")]
        public IEnumerable<Request> FixtureTouched(int fixture, Out<int> result)
        {
            var f = g.Here.Fixtures[fixture];
            if (f.Type == 0x54)
            {
                result.Value = 0;
                if (f.Frame != 1) yield break;
                if (g.Level == 0x17) MoveParty(3, 0xa, 0x13);
                else if (g.Level == 0xa) MoveParty(6, 0x3e, 6);
                else yield break;
                result.Value = 2;
                yield break;
            }
            result.Value = f.Type == 0x7a ? 1 : -1;
        }

        void MoveParty(int col, int row, int level)
        {
            g.PartyX = col << 16 | PartyMotion.CellCentre;
            g.PartyY = row << 16 | PartyMotion.CellCentre;
            g.SetFacing(180);
            LevelEntry.Enter(g, level);
        }

        [NotOriginal(NotOriginalKind.Placeholder, "story_mirror_touch: the mirrors are not ported; every solid wall blocks")]
        public IEnumerable<Request> TouchWall(int slot, Out<int> result)
        {
            result.Value = 0;
            yield break;
        }

        [NotOriginal(NotOriginalKind.Placeholder, "story_finale_enter: not ported")]
        public IEnumerable<Request> EnterFinale() { yield break; }

        [NotOriginal(NotOriginalKind.Placeholder, "level_set_monster_presence: not ported")]
        public IEnumerable<Request> SetPresence() { yield break; }

        [NotOriginal(NotOriginalKind.Placeholder, "story_possess_member: not ported")]
        public IEnumerable<Request> Arrive() { yield break; }

        [NotOriginal(NotOriginalKind.Placeholder, "story_possessed_speaks: not ported")]
        public IEnumerable<Request> PossessedSpeaks() { yield break; }

        [NotOriginal(NotOriginalKind.Placeholder, "trigger operation 11: not ported")]
        public IEnumerable<Request> TriggerStory(int argument) { yield break; }

        [NotOriginal(NotOriginalKind.Placeholder, "story_event_dispatch: not ported")]
        public IEnumerable<Request> DispatchEvent() { yield break; }
    }
}
