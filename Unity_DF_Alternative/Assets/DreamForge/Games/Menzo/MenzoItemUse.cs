// SPDX-License-Identifier: GPL-3.0-only
// Menzoberranzan: what its own item numbers do when they are used. The general part (busy hands, thrown items, weapons) is
// HandUse.UseHand's; the items of the story are MenzoStoryItems'.
using System;
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public static class MenzoItemUse
    {
        /// <summary>A potion that lifts lasts 1d4 + 4 times this many ticks (ten hours), the way through the walls once.</summary>
        const int TenHours = CombatRules.TicksPerTenHours;

        /// <summary>The effects that let a member read the old writing: the spell's and the scroll's.</summary>
        const int ReadsWriting = 0x38, ReadsWritingScroll = 0x39;

        /// <summary>A document (<see cref="DocumentPage.Show"/>): whether a member who reads the old writing sees it in plain letters.</summary>
        readonly struct Document
        {
            public readonly int Picture, Caption, Font, Row, Col, Music;
            public readonly bool OldWriting;
            public Document(int picture, int caption, int font, int row, int col, int music, bool oldWriting = false)
            { Picture = picture; Caption = caption; Font = font; Row = row; Col = col; Music = music; OldWriting = oldWriting; }
        }

        /// <summary>The columns of every document's writing, and the font of the old writing in plain letters.</summary>
        const int WritingWidth = 0xeb, PlainFont = 4;

        [PortedFrom("menzo-code2", "0x0003b72c")]
        static readonly Dictionary<int, Document> Documents = new Dictionary<int, Document>
        {
            [0x140] = new Document(0, 1, 3, 0x4f, 0x23, 0x2e, true), [0x141] = new Document(1, 2, 3, 0x4f, 0x33, 0x2e, true),
            [0x144] = new Document(5, 9, 6, 0x29, 0x33, 0x2e), [0x145] = new Document(6, 7, 5, 0x31, 0x33, 0x2d),
            [0x146] = new Document(7, 10, 4, 0x0f, 0x33, 0x2e), [0x148] = new Document(6, 8, 5, 0x31, 0x33, 0x2d),
        };

        /// <summary>The figures the slings that aim shoot at: the hostile types, standing.</summary>
        [PortedFrom("menzo-code2", "0x00038c74")]
        static bool SlingAimsAt(PlacedObject figure) => figure.Type < 0x20 && !figure.Dead;

        /// <summary>The figures that hover.</summary>
        [PortedFrom("menzo-code2", "0x00038bf0")]
        static bool Hovers(int type) => type == 9 || type == 0x19 || type >= 0x1b && type <= 0x1e;

        /// <summary>
        /// Member <paramref name="member"/> uses the item in hand <paramref name="hand"/> (-1: the one on the cursor);
        /// <paramref name="target"/> and <paramref name="handled"/> as in <see cref="IStoryHooks.UseItem"/>.
        /// </summary>
        [PortedFrom("menzo-code2", "0x0003b72c")]
        public static IEnumerable<Request> Use(GameState g, int member, int hand, int target, Out<int> handled)
        {
            handled.Value = 1;
            var c = g.Party[member];
            var t = g.Items;
            int id = HandUse.ItemIn(g, member, hand);
            var type = id == -1 ? null : g.ItemTypes?[id];
            if (id == MenzoStoryItems.FilmScroll) { yield return Request.Call(MenzoStoryItems.ReadFilmScroll(g, member, hand)); yield break; }
            if (type?.Kind == ItemClass.Scroll) { Scroll(g, member, hand, id); yield break; }
            if (Array.IndexOf(t.Bows, id) >= 0 || Array.IndexOf(t.Slings, id) >= 0)
            {
                yield return Request.Call(Array.IndexOf(t.Bows, id) >= 0 ? HandUse.ShootBow(g, member, id) : HandUse.FireSling(g, member, id, hand ^ 1, SlingAimsAt));
                HandUse.SetHandCooldown(g, member, hand, type.SpeedByte * 9);
                yield break;
            }
            if (SwitchedItems.Switch(g, member, hand)) yield break;
            if (Documents.TryGetValue(id, out var d))
            {
                bool plain = d.OldWriting && (c.HasEffect(ReadsWriting) || c.HasEffect(ReadsWritingScroll));
                yield return Request.Call(DocumentPage.Show(g, d.Picture, d.Caption, d.Row, d.Col, d.Music, WritingWidth, d.Font, plain ? PlainFont : -1));
                if (plain) c.Effects2 &= ~(Bit(ReadsWriting) | Bit(ReadsWritingScroll));
                yield break;
            }
            switch (id)
            {
                case 0x3b:   // levitating
                    Drink(g, member, hand, MenzoHeight.LevitateEffect, Dice.Roll(g.Random, 1, 4, 0, 4) * TenHours);
                    break;
                case 0x49:   // flying: not under the open sky, where the potion is kept
                    if (g.Here.Data.Header.Sky == ViewLayout.NoSky) Drink(g, member, hand, MenzoHeight.FlyEffect, Dice.Roll(g.Random, 1, 4, 0, 4) * TenHours);
                    break;
                case 0x156:  // the way through certain walls
                    Drink(g, member, hand, MenzoHeight.PasswebEffect, TenHours);
                    break;
                case TimedPotions.FireResistance: case TimedPotions.GiantStrength: case TimedPotions.Speed:
                    SoundQueue.Queue(g, g.WorldSoundBase + 2, SoundQueue.FullVolume, 1, 1);
                    TimedPotions.Drink(g, member, id);
                    HandUse.UseUp(g, member, hand);
                    break;
                case 0x3f:   // healing
                    HandUse.PotionHeal(g, member, hand, Dice.Roll(g.Random, 2, 4, 2, 0));
                    break;
                case 0x3c:   // extra healing
                    HandUse.PotionHeal(g, member, hand, Dice.Roll(g.Random, 3, 8, 3, 0));
                    break;
                case 0x42:   // the ointment: cures when it helps (ItemRules.OintmentHelps, B083)
                {
                    bool cured = ItemRules.OintmentHelps(g, member);
                    if (cured)
                    {
                        HandUse.UseUp(g, member, hand);
                        SpellCures.ApplyCure(g, SpellCures.Potion, member, member);
                    }
                    g.PostMessage(string.Format(cured ? t.Texts.FeelsBetter : t.Texts.NoOintmentNeeded, c.Name));
                    break;
                }
                case 0x77:   // the antidote: used up whether it is needed or not; with the ailment 8 the face changes back
                    if ((c.Status & 8) != 0) c.Portrait--;
                    c.Status &= ~(CombatRules.StatusPoisoned | 8);
                    HandUse.UseUp(g, member, hand);
                    if (hand != -1) HandUse.SetHandCooldown(g, member, hand, 1);
                    break;
                case 0x4b: case 0x1a6: case 0x1a7:   // detect enemies
                case 0x4a: case 0x1a4: case 0x1a5:   // hovering figures come down
                    bool detects = id == 0x4b || id == 0x1a6 || id == 0x1a7;
                    if (ItemRules.ChargeLeft(g, id))
                    {
                        if (detects) ItemRules.DetectEnemies(g, member);
                        else BringDown(g);
                        if (ItemRules.SpendCharge(g, id)) HandUse.UseUp(g, member, hand);
                        if (detects) yield return Request.Call(AutomapScreen.Screen(g));
                    }
                    if (hand != -1) HandUse.SetHandCooldown(g, member, hand, HandUse.ChargedCooldown);
                    break;
                case 0x142:
                    yield return Request.Call(PicturePage.Show(g, 4));
                    break;
                case MenzoStory.FigurineAwake:
                    if (hand != -1 && g.Story is MenzoHooks hooks) MenzoCombat.SendFigurine(g, hooks, member, hand);
                    break;
                case 0x7c: case 0x7e: case 0x7f: case 0x80: case 0x81: case 0x82: case 0x83: case 0x84: case 0x85: case 0x86:   // the spells that strike
                    if (hand != -1) yield return Request.Call(CombatFlow.PartyAttack(g, member, hand, id, target, m => FigureCombat.PickTarget(g, m)));
                    if (hand != -1 && id != 0x80 && id < 0x85) HandUse.ClearHand(g, member, hand);    // spent; the three others stay
                    break;
                default:
                    handled.Value = 0;
                    yield return Request.Call(MenzoStoryItems.Use(g, member, hand, id, handled));
                    if (handled.Value == 0 && Array.IndexOf(Later, id) >= 0) UsedLater(handled);
                    break;
            }
        }

        static int Bit(int effect) => 1 << effect - Formats.Character.FirstWordEffects;

        // The drinking sound, an effect of the second word for `ticks`, the potion used up.
        static void Drink(GameState g, int member, int hand, int effect, int ticks)
        {
            var c = g.Party[member];
            SoundQueue.Queue(g, g.WorldSoundBase + 2, SoundQueue.FullVolume, 1, 1);
            c.Effects2 |= Bit(effect);
            c.EffectTimer[effect] = g.Clock.GameClock + ticks;
            HandUse.UseUp(g, member, hand);
        }

        /// <summary>The hovering figures at most 1d6 cells away in both directions come down to the floor and stay there until the next full hour.</summary>
        [PortedFrom("menzo-code2", "0x0003b680")]
        static void BringDown(GameState g)
        {
            int cells = Dice.Roll(g.Random, 1, 6, 0, 0);
            foreach (var m in g.Here.Monsters)
                if (Hovers(m.Type) && Math.Abs((m.Col >> 16) - (g.PartyX >> 16)) <= cells && Math.Abs((m.Row >> 16) - (g.PartyY >> 16)) <= cells)
                {
                    m.Raise = 0;
                    m.Flags |= FigureWalk.KeptDownBit;
                }
            g.FiguresChanged++;
        }

        /// <summary>The scroll that fails, which stays, and the one that lets its reader read the old writing until it has been used.</summary>
        [PortedFrom("menzo-code2", "0x0003af64")]
        [NotOriginal(NotOriginalKind.Placeholder, "the scrolls that cast a spell come with the spells: they do nothing and stay")]
        [NotOriginal(NotOriginalKind.Addition, "the wording of the message is the engine's own")]
        static void Scroll(GameState g, int member, int hand, int id)
        {
            if (id == 0x13e) g.PostMessage("The words die away without effect.");
            else if (id == 0x13f)
            {
                var c = g.Party[member];
                SoundQueue.Queue(g, g.CombatSoundBase + 0x10, SoundQueue.FullVolume, 1, 1);
                c.Effects2 |= Bit(ReadsWritingScroll);
                c.EffectTimer[ReadsWritingScroll] = 0;   // no end of its own
                HandUse.UseUp(g, member, hand);
            }
        }

        /// <summary>
        /// The items whose use comes with a later stage. The spells': the missile and the wands, the stone of Stoneskin, the
        /// charms, the spell items that cast, the book. The staff that holds and the masks.
        /// </summary>
        static readonly int[] Later =
        {
            0x0a, 0x0b, 0x4c, 0x4d, 0x4e, 0x1a8, 0x1a9, 0x1aa, 0x1ab, 0x1ac, 0x1ad, 0x64, 0x66, 0x68, 0x6a, 0x6c, 0x6e, 0x7b, 0x7d, 0x147,
            0x4f, 0x1ae, 0x1af,
        };

        [NotOriginal(NotOriginalKind.Placeholder, "these items do nothing yet and are not used up: they come with the spells")]
        static void UsedLater(Out<int> handled) => handled.Value = 1;
    }
}
