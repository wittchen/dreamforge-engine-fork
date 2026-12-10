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
        /// The party walks into a special wall object of slot <paramref name="slot"/> (story_mirror_touch, revenloft-re
        /// src/game/party/move.c:265): <paramref name="result"/> gets non-zero when the move is taken over.
        /// </summary>
        IEnumerable<Request> TouchWall(int slot, Out<int> result);

        /// <summary>
        /// The game's own rule for a fixture in the way at (<paramref name="row"/>, <paramref name="col"/>) for
        /// <paramref name="who"/> (the special cases of move_fixture_blocks, src/game/party/move.c:164):
        /// <paramref name="blocked"/> gets non-zero when it blocks.
        /// </summary>
        IEnumerable<Request> FixtureBlocks(int row, int col, int who, Out<int> blocked);

        /// <summary>The game's end sequence starts (story_finale_enter, src/game/party/move.c:112).</summary>
        IEnumerable<Request> EnterFinale();

        /// <summary>Which figures of the level just entered are present (level_set_monster_presence, src/game/level/load.c:175).</summary>
        IEnumerable<Request> SetPresence();

        /// <summary>What happens on arriving in a level (story_possess_member, src/game/script/trigger.c:72).</summary>
        IEnumerable<Request> Arrive();

        /// <summary>A possessed member says a line (story_possessed_speaks, src/game/level/load.c:138).</summary>
        IEnumerable<Request> PossessedSpeaks();

        /// <summary>Trigger operation 11 with its argument (script_trigger_op, src/game/script/trigops.c).</summary>
        IEnumerable<Request> TriggerStory(int argument);

        /// <summary>Runs the pending story event (story_event_dispatch, src/game/story/events.c:95).</summary>
        IEnumerable<Request> DispatchEvent();
    }
}
