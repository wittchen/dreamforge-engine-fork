// SPDX-License-Identifier: GPL-3.0-only
// Strahd's Possession's own item numbers in item_use_hand (revenloft-re src/game/items/use.c): the scrolls, spell items,
// wands, potions, the bow and slings, documents, letter halves and the magnifying glass, the story items and the ending.
// The general part (busy hands, thrown items, weapons) is HandUse.UseHand's.
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public static class StrahdItemUse
    {
        /// <summary>The magnifying glass (ITEM_MAGNIFYING_GLASS) and the two letter halves read through it.</summary>
        public const int MagnifyingGlass = 0x7A, LetterHalfA = 0xE6, LetterHalfB = 0xE7;

        /// <summary>Scroll item -> spell number (mage scrolls 0xa7 .. 0xc9 give spells below 0x50, priest scrolls from 0x50).</summary>
        static readonly Dictionary<int, int> ScrollSpells = new Dictionary<int, int>
        {
            [0xa7] = 0, [0xa8] = 0x1, [0xa9] = 0x2, [0xaa] = 0x3, [0xab] = 0x4, [0xac] = 0x5, [0xad] = 0x6, [0xae] = 0xa, [0xaf] = 0xb,
            [0xb0] = 0xc, [0xb1] = 0xd, [0xb2] = 0xe, [0xb3] = 0xf, [0xb4] = 0x14, [0xb5] = 0x15, [0xb6] = 0x16, [0xb7] = 0x17, [0xb8] = 0x18,
            [0xb9] = 0x19, [0xd3] = 0x19, [0xba] = 0x1a, [0xbb] = 0x1b, [0xbc] = 0x1c, [0xbd] = 0x1d, [0xbe] = 0x1e, [0xbf] = 0x1f, [0xc0] = 0x20,
            [0xc1] = 0x21, [0xc2] = 0x28, [0xc3] = 0x29, [0xc4] = 0x32, [0xc5] = 0x33, [0xc6] = 0x34, [0xc7] = 0x35, [0xc8] = 0x36, [0xc9] = 0x37,
            [0xca] = 0x50, [0xcb] = 0x51, [0xcc] = 0x52, [0xcd] = 0x53, [0xce] = 0x54, [0xcf] = 0x55, [0xd0] = 0x56, [0xd1] = 0x5a, [0xd2] = 0x5b,
            [0xd4] = 0x5d, [0xd5] = 0x5e, [0xd6] = 0x5f, [0xd7] = 0x64, [0xd8] = 0x65, [0xd9] = 0x66, [0xda] = 0x67, [0xdb] = 0x68, [0xdc] = 0x6e,
            [0xdd] = 0x6f, [0xde] = 0x70, [0xdf] = 0x71, [0xe0] = 0x78, [0xe1] = 0x79, [0xe2] = 0x7a, [0xe3] = 0x82, [0xe4] = 0x83, [0x12d] = 0x7b,
        };

        /// <summary>The three special scrolls and the quest flag each passes to the story.</summary>
        static readonly Dictionary<int, int> SpecialScrolls = new Dictionary<int, int> { [0x114] = 0x32, [0x115] = 0x33, [0x128] = 0x34 };

        /// <summary>The figure types the aiming slings shoot at: those below 0x22 (the hostile types but 0x50).</summary>
        [PortedFrom("revenloft-re", "src/game/items/use.c", "item_fire_sling")]
        public static bool SlingAimsAt(int type) => type < 0x22;

        /// <summary>
        /// The leaving after the ending's film (game_exit(0xc)): posts <see cref="GameEventKind.GameEnd"/> and never returns,
        /// as the defeat does (<see cref="CombatFlow.Defeat"/>), so the main loop does not go on.
        /// </summary>
        [PortedFrom("revenloft-re", "src/app/code2/main.c", "game_exit")]
        [NotOriginal(NotOriginalKind.Addition, "game_exit(0xc) after the ending becomes the GameEnd event and a sequence that stands for good: the presentation starts the game again from its start save, " +
                                               "as after the defeat, where the original left the program to its starter")]
        internal static IEnumerable<Request> ExitAfterEnding(GameState g)
        {
            g.Events.Post(GameEventKind.GameEnd);
            for (;;) yield return Request.Frame(StrahdMainLoop.FrameTicks);
        }

        /// <summary>
        /// Member <paramref name="member"/> uses the item in hand <paramref name="hand"/>, a scroll or an item that is no
        /// weapon (the rest of item_use_hand after the thrown items and weapons). <paramref name="handled"/> gets 1.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/items/use.c", "item_use_hand")]
        [NotOriginal(NotOriginalKind.Placeholder, "come with the spells, nothing happens and nothing is used up: casting from scrolls (spell_cast_from_scroll), " +
                                                  "the wands and the staff (spell_pick_direction, spell_pick_monster, missile_launch, " +
                                                  "item_staff_hold), the fan of rays (spell_ray_fan) and keoghtom's ointment (spell_apply_cure)")]
        [NotOriginal(NotOriginalKind.Placeholder, "the map after detect enemies (automap_screen) comes with the map screen; the sound queue's flush before the ending film is the presentation's")]
        [NotOriginal(NotOriginalKind.Addition, "the ending's last frame of the world before the film stands one frame of the main loop (StrahdMainLoop.FrameTicks), " +
                                               "so the presentation shows it; the original went on as fast as the machine drew")]
        public static IEnumerable<Request> Use(GameState g, int member, int hand, int target, Out<int> handled)
        {
            handled.Value = 1;
            var c = g.Party[member];
            int id = c.Items[PartyInventory.SlotHand0 + hand];
            int other = c.Items[PartyInventory.SlotHand0 + (hand ^ 1)];
            var t = g.Items;
            if (id != -1 && g.ItemTypes?[id]?.Kind == ItemClass.Scroll)
            {
                if (SpecialScrolls.TryGetValue(id, out int flag)) yield return Request.Call(StrahdStoryItems.SpecialScroll(g, flag, member, hand));
                else if (ScrollSpells.ContainsKey(id)) { }   // spell_cast_from_scroll(ScrollSpells[id], member, hand)
                yield break;
            }
            int speedCooldown = id != -1 ? (g.ItemTypes?[id]?.Speed ?? 0) * 9 : 0;
            if (id == t.Bow)
            {
                yield return Request.Call(HandUse.ShootBow(g, member));
                HandUse.SetHandCooldown(g, member, hand, speedCooldown);
                yield break;
            }
            if (id == t.Sling || id == 0x5b)
            {
                yield return Request.Call(HandUse.FireSling(g, member, id, hand ^ 1, SlingAimsAt));
                HandUse.SetHandCooldown(g, member, hand, speedCooldown);
                yield break;
            }
            switch (id)
            {
                case 0x7f: case 0x81: case 0x82: case 0x83: case 0x84:   // spell items used up by one attack
                    yield return Request.Call(CombatFlow.PartyAttack(g, member, hand, id, target, m => g.DrawList.PickTarget(g.Here.Monsters, m)));
                    HandUse.ClearHand(g, member, hand);
                    break;
                case 0x7e: case 0x80: case 0x85: case 0x86:              // spell items that survive it
                    yield return Request.Call(CombatFlow.PartyAttack(g, member, hand, id, target, m => g.DrawList.PickTarget(g.Here.Monsters, m)));
                    break;
                case 0x4c: case 0x14a: case 0x14b: case 0x14c: case 0x14d: case 0x4e: case 0x4d: case 0x14e: case 0x14f:
                case 0x4f:
                case 0x73:
                    break;                                               // the wands, the staff, the fan of rays
                case 0x61: case 0x62: case 0x63: case 0x64:
                    g.PendingStoryEvent = 0x1a;
                    break;
                case 0x49:
                    yield return Request.Call(StrahdStoryItems.RodOfRebirth(g));
                    break;
                case 0x35:
                    yield return Request.Call(StrahdStoryItems.TomeOfEvil(g));
                    break;
                case 0x38:
                    yield return Request.Call(DocumentPage.Show(g, 2, 1, 0x20, 0x1e, 0xe));
                    g.SetQuestFlag(0x53);
                    break;
                case 0x126:
                    yield return Request.Call(PicturePage.Show(g, 0x1f));
                    break;
                case 0x78:
                    yield return Request.Call(DocumentPage.Show(g, 3, 2, 0x34, 0xf, 0xe));
                    break;
                case 0x79:
                    if (StrahdItems.RelicsComplete(g))
                    {
                        g.WorldActive = 0;   // story_end_game, in line in the original
                        yield return Request.Call(StrahdMainLoop.WorldStepAndRender(g));
                        yield return Request.Frame(StrahdMainLoop.FrameTicks);     // gfx_present_page
                        yield return Request.Call(StrahdStory.PlayScene(g, 0xa));
                        yield return Request.Call(ExitAfterEnding(g));                 // game_exit(0xc)
                    }
                    break;
                case 0x113:
                    yield return Request.Call(DocumentPage.Show(g, 0xe, 0xf, 0x20, 0x1e, 0xe));
                    g.SetQuestFlag(0x4a);
                    g.PendingStoryEvent = 0x6b;
                    break;
                case 0x8c:
                    yield return Request.Call(DocumentPage.Show(g, 0xa, 0xa, 0x20, 0x1e, 0xf));
                    break;
                case 0x8d:
                    yield return Request.Call(DocumentPage.Show(g, 0xb, 0xb, 0x20, 0x1e, 0xf));
                    break;
                case 0x8e:
                    yield return Request.Call(DocumentPage.Show(g, 0xc, 0xd, 0x20, 0x1e, 0xf));
                    g.SetQuestFlag(0x49);
                    break;
                case 0x8f:
                    yield return Request.Call(DocumentPage.Show(g, 7, 7, 0x10, 0x1e, 0xf));
                    break;
                case 0xe5:
                    yield return Request.Call(DocumentPage.Show(g, 8, 8, 0x66, 0x1e, 0xe));
                    break;
                case LetterHalfA:
                    if (other == MagnifyingGlass) yield return Request.Call(ReadWithGlass(g, 6, 6, 0x40, 0x1e, 0xf));
                    else yield return Request.Call(DocumentPage.Show(g, 6, 6, 0x40, 0x1e, 0xe));
                    break;
                case LetterHalfB:
                    if (other == MagnifyingGlass) yield return Request.Call(ReadWithGlass(g, 4, 3, 0x40, 0x1e, 0xf));
                    else yield return Request.Call(DocumentPage.Show(g, 4, 3, 0x40, 0x1e, 0xe));
                    break;
                case MagnifyingGlass:
                    if (other == LetterHalfA) yield return Request.Call(ReadWithGlass(g, 6, 6, 0x40, 0x1e, 0xf));
                    if (other == LetterHalfB)
                    {
                        yield return Request.Call(ReadWithGlass(g, 4, 3, 0x40, 0x1e, 0xf));
                        g.SetQuestFlag(0x4f);
                    }
                    break;
                case 0xe8:
                    yield return Request.Call(DocumentPage.Show(g, 0, 5, 0x20, 0x1e, 0xe));
                    break;
                case 0xe9:
                    yield return Request.Call(DocumentPage.Show(g, 9, 9, 0x20, 0x1e, 0xe));
                    break;
                case 0xea:
                    yield return Request.Call(DocumentPage.Show(g, 8, 0xc, 0x3e, 0x1e, 0xe));
                    break;
                case 0xeb:
                    yield return Request.Call(DocumentPage.Show(g, 0xd, 0xe, 0x34, 0x1e, 0xe));
                    break;
                case 0x4b:   // detect enemies
                    if (ItemRules.ChargeLeft(g, id))
                    {
                        ItemRules.DetectEnemies(g, member);
                        if (ItemRules.SpendCharge(g, id)) HandUse.ClearHand(g, member, hand);
                    }
                    HandUse.SetHandCooldown(g, member, hand, HandUse.ChargedCooldown);
                    break;
                case StrahdItems.PotionFireResistance: case StrahdItems.PotionGiantStrength: case StrahdItems.PotionSpeed:
                    g.Events.Post(GameEventKind.Sound, g.WorldSoundBase + 2, 0xff);
                    StrahdItems.PotionDrink(g, member, id);
                    HandUse.ClearHand(g, member, hand);
                    break;
                case 0x3f:   // potion of healing
                    HandUse.PotionHeal(g, member, hand, Dice.Roll(g.Random, 2, 4, 2, 0));
                    break;
                case 0x3c:   // potion of extra healing
                    HandUse.PotionHeal(g, member, hand, Dice.Roll(g.Random, 3, 8, 3, 0));
                    break;
                case 0x42:   // keoghtom's ointment
                    break;
                case 0x7c:
                    yield return Request.Call(StrahdStoryItems.GoldenDust(g, member, hand));
                    break;
                case 0x7b:
                    g.Events.Post(GameEventKind.Sound, g.WorldSoundBase + 2, 0xff);
                    HandUse.ClearHand(g, member, hand);
                    g.SetQuestFlag(0x3e);
                    yield return Request.Call(PartySay.Say(g, member, 0x31e));
                    break;
                case 0x65:
                    yield return Request.Call(StrahdStoryItems.DigWithPick(g));
                    break;
            }
        }

        /// <summary>A letter half read through the magnifying glass (<see cref="DocumentPage.ReadWithGlass"/>).</summary>
        static IEnumerable<Request> ReadWithGlass(GameState g, int picture, int caption, int textDx, int textDy, int music) =>
            DocumentPage.ReadWithGlass(g, picture, caption, textDx, textDy, music);
    }
}
