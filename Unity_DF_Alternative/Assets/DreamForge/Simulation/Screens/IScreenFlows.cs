// SPDX-License-Identifier: GPL-3.0-only
// The screens the ported rules show while the world stands: a member's speech bubble, a text page, a picture on a
// wall, a panel for what is not ported yet, and the message line (docs/architecture.md, "Control flow"). They draw into
// the game's 2D picture and wait for a click; package 4.8 ports them.
using System.Collections.Generic;

namespace DreamForge.Simulation
{
    public interface IScreenFlows
    {
        /// <summary>Member <paramref name="member"/> says <paramref name="text"/> (hud_party_say, revenloft-re src/game/ui/hud.c:117).</summary>
        IEnumerable<Request> MemberSays(int member, string text);

        /// <summary>A page of text (trigger operation 7, src/game/script/trigger.c:153-169).</summary>
        IEnumerable<Request> TextPage(string text);

        /// <summary>A picture on the wall (ui_show_picture, src/game/world/interact.c:654).</summary>
        IEnumerable<Request> ShowPicture(int picture);

        /// <summary>A panel with one line standing in for a scene, a conversation or the defeat not ported yet.</summary>
        IEnumerable<Request> Panel(string text);

        /// <summary>Shows <paramref name="text"/> in the message line for <paramref name="ticks"/> ticks (hud_msg_draw, hud_msg_expire).</summary>
        void Message(string text, int ticks);
    }
}
