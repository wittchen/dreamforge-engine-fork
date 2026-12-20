// SPDX-License-Identifier: GPL-3.0-only
// Strahd's Possession's closing scene of the relics (revenloft-re src/game/world/interact.c story_gather_relics_scene):
// when the last of the four relics is picked up the party walks to the exit, night falls, the closing pictures play over
// the view and the party stands in level 0x17.
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public static class StrahdRelics
    {
        /// <summary>The four relics: the last one picked up starts the scene.</summary>
        public static readonly int[] Relics = { 0x87, 0x88, 0x74, 0xe9 };
        /// <summary>The relics the scene takes away; 0xe9 stays with the party.</summary>
        public static readonly int[] Taken = { 0x87, 0x88, 0x74 };

        /// <summary>The exit the party walks to (column, row) and the facing it ends on, in degrees.</summary>
        public const int ExitCol = 0x17, ExitRow = 7, ExitFacing = 0xd5;
        /// <summary>The hour the scene runs the time of day to.</summary>
        public const int NightHour = 2;
        /// <summary>The closing pictures: HUD pictures 0x67 on (RES0), 0x16 of them, 9 ticks each; at picture 0x14 the party arrives.</summary>
        public const int FirstPicture = 0x67, Pictures = 0x16, PictureTicks = 9, ArrivalPicture = 0x14;
        /// <summary>Where the party arrives: level 0x17, cell (9, 0x3a), facing 180.</summary>
        public const int ArrivalLevel = 0x17, ArrivalCol = 9, ArrivalRow = 0x3a, ArrivalFacing = 0xb4;
        /// <summary>
        /// The view layer's "picture shown" for closing picture i is this plus i: at least 0, so the presentation shows the
        /// view layer, and no view picture's number, so the next scene captured clears it.
        /// </summary>
        public const int ClosingPictureMark = 0x10000;

        /// <summary>
        /// Is <paramref name="type"/> the last relic, picked up while the party holds the other three? The test of
        /// interact_click_sprites after a floor item is taken.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/world/interact.c", "interact_click_sprites")]
        public static bool CompletesRelics(GameState g, int type)
        {
            if (System.Array.IndexOf(Relics, type) < 0) return false;
            foreach (int r in Relics) if (r != type && !StrahdParty.HasItem(g, r)) return false;
            return true;
        }

        /// <summary>
        /// The closing scene. The clock stops. The party turns 10 degrees a frame to face along the row and walks cell by
        /// cell to column 0x17, turns along the column and walks to row 7, turns to 213 degrees; a member remarks on it
        /// (line 7 of condition 0x21, once with flag 2). The hours pass to 2 at night, one a frame. Then the 0x16 closing
        /// pictures stand over the view, 9 ticks each; at picture 0x14 the party is put into level 0x17, cell (9, 0x3a),
        /// facing 180. Relics 0x87, 0x88 and 0x74 are taken away and the clock runs as before.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/world/interact.c", "story_gather_relics_scene")]
        [OriginalBug("B082", "snd_sfx_is_playing was tested without a call (the function's address, never 0), so the closing pictures' sound (UI sound 5) was never queued and the scene stayed silent",
                     "before each closing picture the sound is queued when none plays (Thomas, 20.12.2026: 'Ton nachlegen, wenn keiner läuft'), and the queue is flushed with the picture as in the original",
                     "src/game/world/interact.c:827")]
        public static IEnumerable<Request> Scene(GameState g)
        {
            g.RedrawOverlayGroup = ViewPicture.HudGroup;      // g_view_overlay_mode 1: a screen redraw puts play screen picture 0x7b over the view
            g.RedrawOverlayPicture = RedrawPicture;
            Ticks.Push(g, 0);
            yield return Request.Call(Step(g));
            if (g.PartyX >> 16 > ExitCol)
            {
                for (;;)
                {
                    if (g.Facing == 0x5a) break;
                    if (g.Facing >= 0x55 && g.Facing <= 0x5f) g.Facing = 0x5a;
                    else if (g.Facing > 0x5a && g.Facing < 0x10e)
                    {
                        if (g.Facing < 0x5a) g.Facing = 0x5f;     // never: the original's test
                        else g.Facing -= 10;
                    }
                    else
                    {
                        if (g.Facing > 0x50) g.Facing = 0x5a;
                        else g.Facing += 10;
                        if (g.Facing >= 0x168) g.Facing -= 0x168;
                    }
                    yield return Request.Call(Step(g));
                }
                g.PartyX = Centred(g.PartyX);
                while (g.PartyX >> 16 != ExitCol)
                {
                    g.PartyX -= CellStep;
                    yield return Request.Call(Step(g));
                }
            }
            else
            {
                for (;;)
                {
                    if (g.Facing == 0x10e) break;
                    if (g.Facing >= 0x109 && g.Facing <= 0x113) g.Facing = 0x10e;
                    else if (g.Facing > 0x10e || g.Facing < 0x5a)
                    {
                        if (g.Facing < 0x10e) g.Facing = 0x113;
                        else g.Facing -= 10;
                        if (g.Facing < 0) g.Facing += 0x168;
                    }
                    else
                    {
                        if (g.Facing > 0x109) g.Facing = 0x113;
                        else g.Facing += 10;
                    }
                    yield return Request.Call(Step(g));
                }
                g.PartyX = Centred(g.PartyX);
                while (g.PartyX >> 16 != ExitCol)
                {
                    g.PartyX += CellStep;
                    yield return Request.Call(Step(g));
                }
            }
            if (g.PartyY >> 16 > ExitRow)
            {
                for (;;)
                {
                    if (g.Facing == 0xb4) break;
                    if (g.Facing >= 0xaf && g.Facing <= 0xb9) g.Facing = 0xb4;
                    else if (g.Facing > 0xb4)
                    {
                        if (g.Facing < 0xb4) g.Facing = 0xb9;     // never: the original's test
                        else g.Facing -= 10;
                    }
                    else if (g.Facing > 0xaa) g.Facing = 0xb4;
                    else g.Facing += 10;
                    yield return Request.Call(Step(g));
                }
                g.PartyY = Centred(g.PartyY);
                while (g.PartyY >> 16 != ExitRow)
                {
                    g.PartyY -= CellStep;
                    yield return Request.Call(Step(g));
                }
            }
            else
            {
                for (;;)
                {
                    if (g.Facing == 0) break;
                    if (g.Facing >= 5 && g.Facing <= 0x163)
                    {
                        if (g.Facing > 0)
                        {
                            if (g.Facing < 10) g.Facing = 0;
                            else g.Facing -= 10;
                        }
                        else
                        {
                            if (g.Facing > 0x159) g.Facing = 0;     // never: the facing is above 0 here
                            else g.Facing += 10;
                            if (g.Facing >= 0x168) g.Facing = 0;
                        }
                    }
                    else g.Facing = 0;
                    yield return Request.Call(Step(g));
                }
                g.PartyY = Centred(g.PartyY);
                while (g.PartyY >> 16 != ExitRow)
                {
                    g.PartyY += CellStep;
                    yield return Request.Call(Step(g));
                }
            }
            for (;;)
            {
                if (g.Facing == ExitFacing) break;
                bool snap = true;
                if (g.Facing < 0xd2 || g.Facing > 0xdc)
                {
                    if (g.Facing >= 0xb4 && g.Facing < ExitFacing)
                    {
                        g.Facing += 10;
                        if (g.Facing < 0xd2) snap = false;
                    }
                    else
                    {
                        g.Facing -= 10;
                        if (g.Facing < 0) g.Facing += 0x168;
                        if (g.Facing > 0xdc) snap = false;
                    }
                }
                if (snap) g.Facing = ExitFacing;
                yield return Request.Call(Step(g));
            }
            yield return Request.Call(StrahdStory.Remark(g, 2, 0x21, 7));
            while (g.Clock.TimeOfDay >> 16 != NightHour)
            {
                g.Clock.TimeOfDay += 0x10000;      // the next hour (the hour is the high word)
                SkyClock.HourlyUpdate(g);
                yield return Request.Call(Step(g));
            }
            for (int i = 0; i < Pictures; i++)
            {
                if (!SoundQueue.IsPlaying(g)) SoundQueue.Queue(g, g.UiSoundBase + ClosingSound, SoundQueue.FullVolume, 0, 1);    // B082
                Ticks.FrameMark(g);
                ShowClosingPicture(g, i);
                SoundQueue.Flush(g);                          // snd_sfx_flush_queue, after gfx_present_page
                yield return Request.Frame(PictureTicks);     // gfx_present_page, clock_wait_ticks(9)
                if (i == ArrivalPicture)
                {
                    g.Facing = ArrivalFacing;
                    g.PartyY = ArrivalRow << 16 | PartyMotion.CellCentre;
                    g.PartyX = ArrivalCol << 16 | PartyMotion.CellCentre;
                    yield return Request.Call(LevelEntry.Enter(g, ArrivalLevel));
                }
            }
            foreach (int r in Taken) PartyInventory.RemoveItem(g, r);
            Ticks.Pop(g);
            g.RedrawOverlayGroup = -1;                        // g_view_overlay_mode 0
        }

        /// <summary>The UI sound of the closing pictures (gd->snd_base_ui + 5), laid on again whenever none plays (B082).</summary>
        public const int ClosingSound = 5;

        /// <summary>The play screen picture a screen redraw puts over the view during the scene (g_view_overlay_mode 1).</summary>
        public const int RedrawPicture = 0x7b;

        const int CellStep = 0x10000;

        static int Centred(int pos) => (pos & ~0xffff) | PartyMotion.CellCentre;

        /// <summary>
        /// One frame of the scene: world_step_and_render and gfx_present_page; the frame stands one frame of the main loop
        /// (<see cref="StrahdMainLoop.FrameTicks"/>). The scene's only call of the world step (StrahdMainLoop.WorldStepAndRender).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/world/interact.c", "story_gather_relics_scene")]
        [NotOriginal(NotOriginalKind.Addition, "each frame of the walk, the turns and the hours stands one frame of the main loop (StrahdMainLoop.FrameTicks), " +
                                               "so the presentation shows it; the original went on as fast as the machine drew")]
        static IEnumerable<Request> Step(GameState g)
        {
            yield return Request.Call(StrahdMainLoop.WorldStepAndRender(g));
            yield return Request.Frame(StrahdMainLoop.FrameTicks);     // gfx_present_page
        }

        /// <summary>
        /// Closing picture <paramref name="i"/> (HUD picture 0x67 + i of RES0) at the view's corner with the view frame's
        /// pieces over it (gfx_draw_resource_picture(4, 0x20, hud + 0x67 + i, 0), hud_draw_view_frame); it stays until the
        /// next scene is captured.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/world/interact.c", "story_gather_relics_scene")]
        static void ShowClosingPicture(GameState g, int i)
        {
            var layers = g.Screen;
            int set = System.Math.Max(0, g.PaletteSet);
            layers.View.Fill(IndexedCanvas.Clear);
            var art = g.Art;
            if (art != null && art.HudBase >= 0)
            {
                layers.View.Draw(art.Sprite(0, art.HudBase + FirstPicture + i, 0), ViewPicture.Col, ViewPicture.Row);
                PlayScreen.DrawViewPieces(layers.View, art.Layout, set, art.Sheet);
            }
            layers.ShownViewPicture = ClosingPictureMark + i;
            layers.ShownViewSet = set;
            layers.Version++;
        }
    }
}
