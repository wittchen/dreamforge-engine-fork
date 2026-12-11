// SPDX-License-Identifier: GPL-3.0-only
// Strahd's rules for what is clicked or pointed at in the 3D view once the sprite is found: which figures talk, greet or
// fight, which fixtures show a picture, and what picking up the relics and the pieces starts (revenloft-re
// src/game/monster/kinds.c, src/game/world/interact.c). The sprite itself is Unity's hit until the draw list ports.
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public static class StrahdSprites
    {
        /// <summary>The picture shown for each fixture type that takes a click (fixture_show_picture).</summary>
        static readonly Dictionary<int, int> FixturePictures = new Dictionary<int, int> { { 0x52, 1 }, { 0x71, 2 }, { 0x6e, 8 }, { 0x91, 9 } };

        /// <summary>The figure types that greet: each with the party's remark (interact_greet_npc).</summary>
        static readonly Dictionary<int, int> Greetings = new Dictionary<int, int> { { 0x48, 0x34 }, { 0x49, 0x33 }, { 0x4a, 0x31 }, { 0x4d, 0x32 }, { 0x4f, 0x35 } };

        /// <summary>The four relics; the last one picked up while the party holds the other three starts the closing scene.</summary>
        static readonly int[] Relics = { 0x87, 0x88, 0x74, 0xe9 };

        /// <summary>The placard standing in for the closing scene after the relics.</summary>
        public const string RelicsPlacard = "The relics";

        /// <summary>Fixture types that take a click in the view: those with a picture.</summary>
        [PortedFrom("revenloft-re", "src/game/monster/kinds.c", "fixture_type_is_clickable")]
        public static bool IsClickableFixture(int type) => FixturePictures.ContainsKey(type);

        /// <summary>Figure types the party talks to: 0x22 to 0x46 but 0x3a, and 0x52; 0x3b and 0x3c only while their quest flag is set and 0x48 is not.</summary>
        [PortedFrom("revenloft-re", "src/game/monster/kinds.c", "mon_type_is_talk_target")]
        public static bool IsTalkTarget(GameState g, int type)
        {
            if (type == 0x3b) return g.TestQuestFlag(0x48) == 0 && g.TestQuestFlag(0x35) != 0;
            if (type == 0x3c) return g.TestQuestFlag(0x48) == 0 && g.TestQuestFlag(0x36) != 0;
            if (type == 0x3a) return false;
            return type >= 0x22 && type <= 0x46 || type == 0x52;
        }

        /// <summary>The harmless bystanders, who greet.</summary>
        [PortedFrom("revenloft-re", "src/game/monster/kinds.c", "mon_type_is_bystander")]
        public static bool IsBystander(int type) => Greetings.ContainsKey(type);

        /// <summary>
        /// What the pointer over figure (<paramref name="kind"/> 1) or fixture (2) <paramref name="index"/> shows: 2 for
        /// one to talk to, a bystander or a fixture with a picture, 1 for a hostile figure, else 0.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/monster/kinds.c", "view_target_at_cursor")]
        public static int PointerTarget(GameState g, int kind, int index)
        {
            if (kind == WorldClicks.SightFigure && index >= 0 && index < g.Here.Monsters.Count)
            {
                int type = g.Here.Monsters[index].Type;
                if (IsTalkTarget(g, type) || IsBystander(type)) return 2;
                if (StrahdHooks.IsHostileType(type)) return 1;
            }
            else if (kind == WorldClicks.SightFixture && index >= 0 && index < g.Here.Fixtures.Count && IsClickableFixture(g.Here.Fixtures[index].Type))
                return 2;
            return 0;
        }

        /// <summary>
        /// A click on figure (<paramref name="kind"/> 1) or fixture (2) <paramref name="index"/>: with the main button one
        /// to talk to starts its conversation (type 0x52 conversation 0x25, otherwise the type less 0x22), a bystander
        /// greets with the party's remark; a hostile figure that is there takes the click; a fixture with a picture shows
        /// it. <paramref name="handled"/> gets 1 when the click was taken.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/world/interact.c", "interact_click_sprites")]
        [PortedFrom("revenloft-re", "src/game/world/interact.c", "interact_talk_npc")]
        [PortedFrom("revenloft-re", "src/game/world/interact.c", "interact_greet_npc")]
        [NotOriginal(NotOriginalKind.Placeholder, "a hostile figure: the attack with the active hand (item_use_hand) and party_select_next_hand come with combat " +
                                                  "and items, the size check (ATTACK_MIN_SCALE) with the draw list; the click is taken")]
        public static IEnumerable<Request> SpriteClicked(GameState g, int kind, int index, int fl, Out<int> handled)
        {
            handled.Value = 0;
            if (kind == WorldClicks.SightFixture)
            {
                if (index < 0 || index >= g.Here.Fixtures.Count || !IsClickableFixture(g.Here.Fixtures[index].Type)) yield break;
                yield return Request.Call(ShowFixturePicture(g, g.Here.Fixtures[index].Type));
                handled.Value = 1;
                yield break;
            }
            if (kind != WorldClicks.SightFigure || index < 0 || index >= g.Here.Monsters.Count) yield break;
            var m = g.Here.Monsters[index];
            if (IsTalkTarget(g, m.Type) && (fl & 1) != 0)
            {
                yield return Request.Call(StrahdStory.Conversation(g, m.Type == 0x52 ? 0x25 : m.Type - 0x22));
                handled.Value = 1;
                yield break;
            }
            if (IsBystander(m.Type) && (fl & 1) != 0)
            {
                yield return Request.Call(StrahdStory.Remark(g, -1, 0x21, Greetings[m.Type]));
                handled.Value = 1;
                yield break;
            }
            if (!StrahdHooks.IsHostileType(m.Type) || m.Absent) yield break;
            handled.Value = 1;
        }

        /// <summary>A fixture's picture: 0x52 picture 1, 0x71 picture 2, 0x6e picture 8 (and quest flag 0x53), 0x91 picture 9.</summary>
        [PortedFrom("revenloft-re", "src/game/world/interact.c", "fixture_show_picture")]
        public static IEnumerable<Request> ShowFixturePicture(GameState g, int type)
        {
            if (!FixturePictures.TryGetValue(type, out int picture)) yield break;
            yield return Request.Call(PicturePage.Show(g, picture));
            if (type == 0x6e) g.SetQuestFlag(0x53);
        }

        /// <summary>
        /// Item <paramref name="type"/> was picked up: the last of the four relics starts the closing scene; piece 0x61 or
        /// 0x62 while the party holds item 0x35 raises story event 0xf.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/world/interact.c", "interact_click_sprites")]
        [NotOriginal(NotOriginalKind.Placeholder, "story_gather_relics_scene (the party walks to the exit, the closing animation, level 0x17) is a placard until it is ported")]
        public static IEnumerable<Request> ItemPickedUp(GameState g, int type)
        {
            if (System.Array.IndexOf(Relics, type) >= 0)
            {
                bool others = true;
                foreach (int r in Relics) if (r != type && !StrahdParty.HasItem(g, r)) others = false;
                if (others) yield return Request.Call(Placard.Show(g, RelicsPlacard));
            }
            if (g.TestQuestFlag(0x8f) == 0 && type >= 0x61 && type <= 0x62 && StrahdParty.HasItem(g, 0x35)) g.PendingStoryEvent = 0xf;
        }
    }
}
