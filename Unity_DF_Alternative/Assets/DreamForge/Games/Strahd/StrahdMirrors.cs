// SPDX-License-Identifier: GPL-3.0-only
// Strahd's mirrors (revenloft-re src/game/party/mirror.c, move.c): a wall of a mirror texture hurts the party and turns
// it round until quest flag 0x3e is set; after that the mirrors of some levels carry the party in a flight to the castle
// gate, those of levels 0x10 and 0x11 lead to level 0x1f, and the others are walls.
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Simulation;
using static DreamForge.Games.StrahdParty;

namespace DreamForge.Games
{
    public static class StrahdMirrors
    {
        public const int None = 0, Flight = 1, Gate = 2, Hurt = 3;
        /// <summary>The flight's pictures, from the base of the view pictures.</summary>
        const int FlightPictures = 0x47, FlightArrival = 0xe;
        const int EscapeKey = 0x1b;

        /// <summary>
        /// What touching wall type <paramref name="slot"/> does: a wall of a mirror texture (0x242-0x247 on the faces
        /// towards y) is <see cref="Hurt"/> without quest flag 0x3e; with it a <see cref="Flight"/> in levels 8, 0x12,
        /// 0x17-0x1a and 0x1f, a <see cref="Gate"/> in levels 0x10 and 0x11, else <see cref="None"/>.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/party/mirror.c", "story_mirror_kind")]
        [NotOriginal(NotOriginalKind.Addition, "a level without texture tables has no mirrors; every Strahd level has them")]
        public static int Kind(GameState g, int slot)
        {
            var tables = g.Here.Data.Header.TextureTables;
            bool mirror = tables.Length > 0 && tables[0][slot] >= 0x242 && tables[0][slot] <= 0x247;
            if (g.TestQuestFlag(0x3e) == 0) return mirror ? Hurt : None;
            if (!mirror) return None;
            int l = g.Level;
            if (l == 8 || l == 0x12 || l == 0x17 || l == 0x18 || l == 0x19 || l == 0x1a || l == 0x1f) return Flight;
            if (l == 0x10 || l == 0x11) return Gate;
            return None;
        }

        /// <summary>
        /// The party touched wall type <paramref name="slot"/>: a flight or the gate move it elsewhere (1); a hurting
        /// mirror puts it back where it was, hurts every living member (1d2) with the mirror's flash, turns it round and
        /// sets story event 0x2e (2: blocked, B109); any other wall blocks (0).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/party/move.c", "story_mirror_touch")]
        [OriginalBug("B109", "a hurting mirror put the party back and still counted as free", "it answers 2: blocked, the move ends where the party was put",
                     "src/game/party/move.c:441")]
        [NotOriginal(NotOriginalKind.Placeholder, "the flash picture is the scene's overlay, drawn with the screens")]
        [NotOriginal(NotOriginalKind.Addition, "the three frames of a hurting mirror stand one frame of the main loop each (StrahdMainLoop.FrameTicks), " +
                                               "so the presentation shows them; the original went on as fast as the machine drew")]
        public static IEnumerable<Request> Touch(GameState g, int slot, Out<int> result)
        {
            switch (Kind(g, slot))
            {
                case Flight:
                    yield return Request.Call(FlyToGate(g));
                    result.Value = 1;
                    break;
                case Gate:
                    g.PartyX = 0x21 << 16 | PartyMotion.CellCentre;
                    g.PartyY = 2 << 16 | PartyMotion.CellCentre;
                    g.Facing = 0;
                    yield return Request.Call(LevelEntry.Enter(g, 0x1f));
                    result.Value = 1;
                    break;
                case Hurt:
                    g.PartyX = g.Motion.PreviousX;
                    g.PartyY = g.Motion.PreviousY;
                    yield return Request.Call(StrahdMainLoop.WorldStepAndRender(g));
                    yield return Request.Frame(StrahdMainLoop.FrameTicks);     // gfx_present_page
                    for (int i = 0; i < 4; i++)
                    {
                        if ((Status(g, i) & 0xFFFF) >= Dead) continue;
                        yield return Request.Call(CombatFlow.DamageMember(g, i, Dice.Roll(g.Random, 1, 2, 0, 0)));
                    }
                    g.ViewOverlay = 0;
                    yield return Request.Call(StrahdMainLoop.WorldStepAndRender(g));
                    yield return Request.Frame(StrahdMainLoop.FrameTicks);     // gfx_present_page
                    g.Facing = (g.Facing + 180) % 360;
                    yield return Request.Call(StrahdMainLoop.WorldStepAndRender(g));
                    yield return Request.Frame(StrahdMainLoop.FrameTicks);     // gfx_present_page
                    g.ViewOverlay = -1;
                    g.PendingStoryEvent = 0x2e;
                    result.Value = 2;
                    break;
                default:
                    result.Value = 0;
                    break;
            }
        }

        /// <summary>
        /// The mirror's flight: from where the party was, the 0x47 pictures of the flight over the view, 6 ticks each (the
        /// view drawn under the first 0xb and the last two); Esc ends it. At picture 0xe, or after an earlier end, the
        /// party is at the castle gate (cell 0xd, 0x23 of level 0x11, facing 180).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/party/move.c", "story_mirror_flight")]
        public static IEnumerable<Request> FlyToGate(GameState g)
        {
            g.RedrawOverlayGroup = ViewPicture.Group;          // g_view_overlay_mode 2: a screen redraw puts view picture 0x14 over the view
            g.RedrawOverlayPicture = RedrawPicture;
            g.PartyX = g.Motion.PreviousX;
            g.PartyY = g.Motion.PreviousY;
            int i;
            for (i = 0; i < FlightPictures; i++)
            {
                g.ViewOverlay = i;
                if (i < 0xb || i > 0x44) yield return Request.Call(StrahdMainLoop.WorldStepAndRender(g));
                else g.Scene.Capture(g);
                yield return Request.Frame(6);
                if (Keyboard.Peek(g) == EscapeKey) break;
                if (i == FlightArrival) yield return Request.Call(ToCastleGate(g));
            }
            g.ViewOverlay = -1;
            g.RedrawOverlayGroup = -1;                         // g_view_overlay_mode 0
            if (i <= FlightArrival) yield return Request.Call(ToCastleGate(g));
        }

        /// <summary>The view picture a screen redraw puts over the view during the flight (g_view_overlay_mode 2).</summary>
        public const int RedrawPicture = 0x14;

        static IEnumerable<Request> ToCastleGate(GameState g)
        {
            g.PartyX = 0xd << 16 | PartyMotion.CellCentre;
            g.PartyY = 0x23 << 16 | PartyMotion.CellCentre;
            g.Facing = 180;
            yield return Request.Call(LevelEntry.Enter(g, 0x11));
        }
    }
}
