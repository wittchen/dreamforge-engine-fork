// SPDX-License-Identifier: GPL-3.0-only
// The play screen drawn again after a whole screen or a film (revenloft-re src/app/code2/main.c view_redraw_screen):
// the world steps once and its frame is captured (world_step_and_render, through the game's rules), the picture of an
// overlay mode stands over the view, the frame is shown, the queued clicks dropped, the view is the screen again and the
// last key is restored. Called where the original calls it: the end of a conversation and of a film, a palette change
// on entering a level, leaving the inventory and the magnifying glass.
using System.Collections.Generic;
using DreamForge.Core;

namespace DreamForge.Simulation
{
    public static class ViewRedraw
    {
        /// <summary>
        /// Redraws the play screen: one world step with its frame (<see cref="IStoryHooks.WorldStepAndRender"/>; with
        /// <see cref="GameState.WorldActive"/> 0 the figures and missiles stand), the overlay picture of
        /// <see cref="GameState.RedrawOverlayGroup"/> over the view, the frame shown, the clicks dropped, the view the
        /// screen, the last key back.
        /// </summary>
        [PortedFrom("revenloft-re", "src/app/code2/main.c", "view_redraw_screen")]
        [NotOriginal(NotOriginalKind.Addition, "drawing the frame, the side strips, the portraits, the compass and the palette is the presentation's; " +
                                               "the frame the original only shows waits one frame of the main loop (GameState.FrameTicks), so the presentation sees it")]
        [NotOriginal(NotOriginalKind.Placeholder, "the ambient sound (snd_update_ambient) comes with the sound")]
        public static IEnumerable<Request> Redraw(GameState g)
        {
            if (g.Story != null) yield return Request.Call(g.Story.WorldStepAndRender());
            if (g.RedrawOverlayGroup == ViewPicture.HudGroup) ViewPicture.ShowHud(g, g.RedrawOverlayPicture);
            else if (g.RedrawOverlayGroup == ViewPicture.Group) ViewPicture.Show(g, g.RedrawOverlayPicture);
            yield return Request.Frame(g.FrameTicks);       // gfx_page_show_with_item
            WorldClicks.Flush(g);
            g.UiScreen = WorldClicks.ScreenView;
            Keyboard.Drain(g);                              // sys_poll_quit: the quit prompt itself is not ported
            Keyboard.RestoreLast(g);
        }
    }
}
