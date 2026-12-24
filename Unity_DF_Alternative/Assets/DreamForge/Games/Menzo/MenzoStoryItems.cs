// SPDX-License-Identifier: GPL-3.0-only
// Menzoberranzan: the items of the story that do something where they are used.
using System;
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public static class MenzoStoryItems
    {
        /// <summary>The music box, silent and playing, and its music group.</summary>
        const int MusicBox = 0x70, MusicBoxPlays = 0x71;
        internal const int BoxMusic = 0x30;

        /// <summary>The tool that takes a stone out of the wall: its level, the kind a wall record becomes, and what it holds by its number.</summary>
        const int StoneLevel = 0x1b, EmptiedKind = 0x0b;
        static readonly (int Stone, int Item)[] Stones = { (0x18, 0x12), (0x19, 0x15f), (0x1a, 0x13), (0x1b, 0x160) };

        /// <summary>
        /// Member <paramref name="member"/> uses <paramref name="item"/>, held in hand <paramref name="hand"/> (-1: on the
        /// cursor): <paramref name="handled"/> gets 1 when it is one of the story's items, also when it finds nothing to do.
        /// </summary>
        [PortedFrom("menzo-code2", "0x0003b72c")]
        [OriginalBugKept("DF-E283", "owner, 22 December 2026: the music box heals every second time it is used, as often as one likes and without a pause", "0x0003b72c")]
        public static IEnumerable<Request> Use(GameState g, int member, int hand, int item, Out<int> handled)
        {
            handled.Value = 1;
            switch (item)
            {
                case 0x18:
                    TakeStone(g);
                    break;
                case 0x50:
                    if (InSight(g, Shut)) OpenFixture(g);
                    break;
                case MusicBox:
                    HandRules.Heal(g, member, Dice.Roll(g.Random, 2, 6, 0, 0));
                    MusicPlayer.Play(g, BoxMusic, MusicPlayer.LevelSong);
                    HandUse.BecomesItem(g, member, hand, MusicBoxPlays);
                    break;
                case MusicBoxPlays:
                    HandUse.BecomesItem(g, member, hand, MusicBox);
                    if (g.Music.Group == BoxMusic) MusicPlayer.Stop(g);
                    break;
                case 0x72:   // filled at the fixture, it is another, unknown item
                    if (!InSight(g, 0xa3)) break;
                    HandUse.BecomesItem(g, member, hand, 0x73);
                    if (hand == -1) g.SetHeldItem(0x73, 0);
                    else PartyInventory.SetSlotIdentified(g, member, PartyInventory.SlotHand0 + hand, 0);
                    break;
                case MenzoStory.Figurine:
                    yield return Request.Call(MenzoStory.UseFigurine(g, member, hand));
                    break;
                case 0x8b:
                    if (InSight(g, 0xa2)) yield return Request.Call(HealAll(g));
                    break;
                case 0x73:
                    PutOut(g, member, hand);
                    break;
                case 0x12:   // given to who stands at the fixture
                    if (!InSight(g, 0xa2)) break;
                    PartyInventory.RemoveItem(g, 0x12);
                    yield return Request.Call(Conversation.Start(g, MenzoConversations.OfUsedItem));
                    break;
                default:
                    handled.Value = 0;
                    break;
            }
            yield break;
        }

        /// <summary>The scroll that starts a film, and where: the level and the cell that must be in sight.</summary>
        internal const int FilmScroll = 0x108;
        const int ScrollLevel = 0x23, ScrollCol = 6, ScrollRow = 0x20, ScrollFilm = 3;

        /// <summary>The scroll read: with its cell in sight it is used up, with a sound, and its film starts; elsewhere it stays.</summary>
        [PortedFrom("menzo-code2", "0x0001bbc0")]
        internal static IEnumerable<Request> ReadFilmScroll(GameState g, int member, int hand) => CastFilmSpell(g, member, new Out<int>());

        /// <summary>The same spell from the book; <paramref name="result"/> as <see cref="SpellCast"/>'s.</summary>
        [PortedFrom("menzo-code2", "0x0001bbc0")]
        internal static IEnumerable<Request> CastFilmSpell(GameState g, int caster, Out<int> result)
        {
            result.Value = SpellCast.Failed;
            int cell = g.Here.Data.Width * ScrollRow + ScrollCol;
            if (g.Level != ScrollLevel || g.Rays.Level != g.Level || !Array.Exists(g.Rays.Columns, c => c.Cell == cell))
            {
                g.PendingStoryEvent = 10;
                yield break;
            }
            result.Value = SpellCast.Cast;
            PartyInventory.RemoveItem(g, FilmScroll);
            SoundQueue.Play(g, g.CombatSoundBase + 0x62);
            yield return Request.Call(MenzoStory.Play(g, ScrollFilm));
        }

        /// <summary>Whether a fixture of type <paramref name="type"/> was drawn in the last frame, at whatever distance: the original asks for a size, but every drawn entry passes.</summary>
        [PortedFrom("menzo-code2", "0x00039544")]
        static bool InSight(GameState g, int type)
        {
            var fixtures = g.Here.Fixtures;
            for (int k = 0; k < fixtures.Count; k++)
                if (fixtures[k].Type == type && g.DrawList.ScaleOf(SpriteKind.Fixture, k) != -1) return true;
            return false;
        }

        /// <summary>In its level, the first wall in sight that holds one of the stones gives it: it falls at the party's feet, and the wall holds nothing more.</summary>
        [PortedFrom("menzo-code2", "0x0003b47c")]
        static void TakeStone(GameState g)
        {
            if (g.Level != StoneLevel || g.Rays.Level != g.Level) return;
            var lv = g.Here.Data;
            foreach (var column in g.Rays.Columns)
            {
                if (column.Height == 0 || (lv.WordAt(column.Cell) & 0x1000) == 0) continue;
                var wall = g.Here.Objects.Find(column.Cell % lv.Width, column.Cell / lv.Width);
                if (wall == null || wall.Kind != CellObjects.KindSwitch && wall.Kind != CellObjects.KindLock) continue;
                foreach (var (stone, item) in Stones)
                    if ((wall.Overlay & 0xff) == stone)
                    {
                        FloorItems.Drop(g, g.Numbers.AheadColumn, item, 0, g.PartyX, g.PartyY, false, false);
                        wall.Overlay = 0;
                        wall.Kind = EmptiedKind;
                        g.WallsChanged++;
                        return;
                    }
            }
        }

        /// <summary>The fixture an item opens, and it open.</summary>
        internal const int Shut = 0x91, Open = 0x92;

        /// <summary>The first such fixture of the level opens, and an item lies beside it.</summary>
        [PortedFrom("menzo-code2", "0x0003b0c8")]
        static void OpenFixture(GameState g)
        {
            var f = g.Here.Fixtures.Find(x => x.Type == Shut);
            f.Type = Open;
            int col = f.Col & ~0xFFFF | f.Col + 0x5000 & 0xFFFF, row = f.Row;      // it stays in the fixture's cell
            if (!FloorItems.MissileFits(g, row, col)) (col, row) = (g.PartyX, g.PartyY);
            FloorItems.Drop(g, g.Numbers.AheadColumn, 0x8b, 0, col, row, false, false);
        }

        /// <summary>All four are healed and freed of poison, disease and what holds them; the dwarf, when he is held, has something to say first.</summary>
        [PortedFrom("menzo-code2", "0x0003b058")]
        static IEnumerable<Request> HealAll(GameState g)
        {
            const int healedFlag = 0x3b;
            for (int m = 0; m < GameState.PartySize; m++)
            {
                var c = g.Party[m];
                if (c == null) continue;
                if (c.Name == MenzoConversations.Dwarf && (c.Status & MenzoConversations.StatusHeld) != 0)
                {
                    g.SetQuestFlag(healedFlag);
                    yield return Request.Call(Conversation.Start(g, MenzoConversations.Healed));
                }
                c.HitPoints = c.MaxHitPoints;
                c.Status &= ~(CombatRules.StatusPoisoned | CombatRules.StatusDiseased | MenzoConversations.StatusHeld);
            }
        }

        /// <summary>
        /// The filled item puts the fires out: in level 0 every near wall in sight whose type burns shows its embers from now
        /// on, and the first flame before it goes. With all of them out a quest flag is set and someone says so. The item is
        /// empty again, whatever it met.
        /// </summary>
        [PortedFrom("menzo-code2", "0x0003b328, 0x0003b21c")]
        static void PutOut(GameState g, int member, int hand)
        {
            const int nearHeight = 0xc0, flame = 0x56, allOutFlag = 0x16, empty = 0x72;
            if (g.Level == BurningLevel && g.Rays.Level == g.Level)
            {
                var lv = g.Here.Data;
                foreach (var column in g.Rays.Columns)
                {
                    int type = lv.WordAt(column.Cell) & 0x3f;
                    if (type < FirstBurning || type > LastBurning || column.Height < nearHeight) continue;
                    ShowEmbers(lv, type);
                    SoundQueue.Queue(g, g.UiSoundBase + 0x18, SoundQueue.FullVolume, 0, 0);
                    int at = g.Here.Fixtures.FindIndex(x => x.Type == flame && x.Cell == column.Cell);
                    if (at >= 0) g.Here.Fixtures.RemoveAt(at);
                    g.WallsChanged++;
                    g.FiguresChanged++;
                }
                if (!Array.Exists(lv.Header.WallTypes, w => Array.Exists(w.Faces, f => Burns(f.LowerLeft) || Burns(f.LowerRight) || Burns(f.UpperLeft) || Burns(f.UpperRight))))
                {
                    g.SetQuestFlag(allOutFlag);
                    g.PendingStoryEvent = 4;
                }
            }
            HandUse.BecomesItem(g, member, hand, empty);
            if (hand == -1) g.SetHeldItem(empty, 0);
            else PartyInventory.SetSlotIdentified(g, member, PartyInventory.SlotHand0 + hand, 0);
        }

        /// <summary>The level with the fires and its wall types that burn.</summary>
        const int BurningLevel = 0, FirstBurning = 0x33, LastBurning = 0x3e;

        /// <summary>All the fires out (<see cref="WorldRules.StoryWalls"/>).</summary>
        public static void AllOut(GameState g)
        {
            if (g.Level != BurningLevel) return;
            for (int type = FirstBurning; type <= LastBurning && type < g.Here.Data.Header.WallTypes.Length; type++) ShowEmbers(g.Here.Data, type);
        }

        static void ShowEmbers(Level lv, int type)
        {
            var faces = lv.Header.WallTypes[type].Faces;
            for (int f = 0; f < faces.Length; f++)
                faces[f] = new WallFace
                {
                    LowerLeft = Out(faces[f].LowerLeft), LowerRight = Out(faces[f].LowerRight),
                    UpperLeft = Out(faces[f].UpperLeft), UpperRight = Out(faces[f].UpperRight),
                };
        }

        /// <summary>A wall picture that burns, four of each five from 90 on; the fifth shows the embers.</summary>
        static bool Burns(int picture) => picture >= 90 && picture % 5 != 4;
        static short Out(short picture) => (short)(Burns(picture) ? picture - picture % 5 + 4 : picture);
    }
}
