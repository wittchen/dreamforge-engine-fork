// SPDX-License-Identifier: GPL-3.0-only
// Stone Prophet: the scenes without a film (0x0002b148): the party is led, a door opens, a wall changes, pictures over the view.
using System;
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public static class ProphetFilmsScenes
    {
        /// <summary>Scene <paramref name="number"/>.</summary>
        [PortedFrom("prophet-code2", "0x0002b148")]
        internal static IEnumerable<Request> Run(GameState g, int number)
        {
            var hooks = (ProphetHooks)g.Story;
            switch (number)
            {
                case 0x14: return Scene14(g);
                case 0x15: OpenDoorNear(g, hooks.SpeakerCol, hooks.SpeakerRow); break;
                case 0x16: return Scene16(g);
                case 0x17: return Scene17(g);
                case 0x18: return hooks.Speak(3);
                case 0x19: return Scene19(g);
                case 0x1a: return hooks.Speak(4);
                case 0x1b: Insert(g, 0x1ed, 0x68, (0x28, 0xe, 0x2d), (0x28, 0xf, 0x2b)); break;
                case 0x1c: Insert(g, 0x1f1, 0x69, (1, 0x13, 0x2f), (1, 0x14, 0x30)); break;
            }
            return Array.Empty<Request>();
        }

        internal static void SetWall(GameState g, int col, int row, int type)
        {
            if (col >= g.Here.Data.Width || row >= g.Here.Data.Height) return;
            g.Here.Data.SetWallType(col, row, type);
            g.WallsChanged++;
        }

        /// <summary>The fixture that lacks a part, whole, and open; the two of film 10 and what they are after it; the desert's and what it is later.</summary>
        internal const int Broken = 0xe9, Whole = 0xea, Opened = 0xeb, FilmFirst = 0x8a, FilmSecond = 0x8c, Desert = 0x52, DesertLater = 0x53;

        /// <summary>What fixtures of type <paramref name="type"/> turn into (<see cref="WorldRules.Becomes"/>), and the figure that leaves one behind.</summary>
        public static IEnumerable<StoryShape> Becomes(GameState g, SpriteKind kind, int type)
        {
            if (kind == SpriteKind.Monster && type == ProphetFigures.ShapeChanger) yield return new StoryShape(SpriteKind.Fixture, ProphetFigures.ShapeFixture);
            if (kind != SpriteKind.Fixture) yield break;
            if (type == Broken) yield return new StoryShape(kind, Whole);
            if (type == Broken || type == Whole) yield return new StoryShape(kind, Opened);
            if (type == FilmFirst || type == FilmSecond) yield return new StoryShape(kind, type + 1);
            if (type == Desert && g.Level == ProphetDesert.Level) yield return new StoryShape(kind, DesertLater);
        }

        /// <summary>Every fixture of type <paramref name="from"/> becomes one of type <paramref name="to"/>.</summary>
        internal static void Change(GameState g, int from, int to)
        {
            foreach (var f in g.Here.Fixtures) if (f.Type == from) f.Type = to;
            g.FiguresChanged++;
        }

        // The item on the pointer goes into the wall, which shows it from then on.
        static void Insert(GameState g, int item, int flag, params (int Col, int Row, int Type)[] walls)
        {
            if (g.HeldItem != item) return;
            PartyInventory.RemoveItem(g, item);
            foreach (var (col, row, type) in walls) SetWall(g, col, row, type);
            g.SetQuestFlag(flag);
        }

        [NotOriginal(NotOriginalKind.Addition, "the frame stands the main loop's ticks; the original showed it as long as the machine took for the next")]
        internal static IEnumerable<Request> Frame(GameState g, int ticks = ProphetMainLoop.FrameTicks)
        {
            Ticks.FrameMark(g);
            yield return Request.Call(ProphetMainLoop.WorldStepAndRender(g));
            SoundQueue.Flush(g);
            yield return Request.Frame(ticks);
        }

        const int TurnStep = 0x12;

        // The party turns the way the original turns it: down to 0, or up to a larger angle; also in step mode by these small steps.
        static IEnumerable<Request> Turn(GameState g, int to)
        {
            while (g.Facing != to)
            {
                if (to == 0) g.Facing = g.Facing <= TurnStep ? 0 : g.Facing - TurnStep;
                else g.Facing = g.Facing > to - TurnStep ? to : g.Facing + TurnStep;
                yield return Request.Call(Frame(g));
            }
        }

        static IEnumerable<Request> WalkToRow(GameState g, int row)
        {
            while (g.PartyY >> 16 != row)
            {
                g.PartyY += Math.Sign(row - (g.PartyY >> 16)) << 16;
                yield return Request.Call(Frame(g));
            }
        }

        static IEnumerable<Request> WalkToCol(GameState g, int col)
        {
            while (g.PartyX >> 16 != col)
            {
                g.PartyX += Math.Sign(col - (g.PartyX >> 16)) << 16;
                yield return Request.Call(Frame(g));
            }
        }

        internal static void Centre(GameState g)
        {
            g.PartyX = g.PartyX & ~0xFFFF | PartyMotion.CellCentre;
            g.PartyY = g.PartyY & ~0xFFFF | PartyMotion.CellCentre;
        }

        /// <summary>Where the pictures of scene 0x14 stand on the screen, and the ticks of each.</summary>
        [PortedFrom("prophet-code2", "0x00084c20")]
        static readonly (int Row, int Col)[] PictureAt =
        {
            (0x94, 0x81), (0x94, 0x81), (0x88, 0x7a), (0x85, 0x78), (0x5c, 0x76), (0x5a, 0x73), (0x56, 0x71), (0x54, 0x6a), (0x50, 0x68), (0x50, 0x68),
        };
        const int PictureTicks = 5;

        /// <summary>Scene 0x14: the party is led to row 0x23, ten pictures stand over the view, a figure of type 0x4d is added.</summary>
        [PortedFrom("prophet-code2", "0x0002a93c")]
        [NotOriginal(NotOriginalKind.Addition, "the original first widens a view the player has made smaller; here it always has its full size")]
        static IEnumerable<Request> Scene14(GameState g)
        {
            const int figure = 0x4d, col = 0x22, row = 0x23;
            int active = g.WorldActive;
            g.WorldActive = 0;
            Centre(g);
            yield return Request.Call(Turn(g, 0));
            yield return Request.Call(WalkToRow(g, row));
            for (int n = 0; n < PictureAt.Length; n++)
            {
                Ticks.FrameMark(g);
                ViewPicture.Show(g, n, PictureAt[n].Row, PictureAt[n].Col);
                yield return Request.Frame(PictureTicks);
            }
            ProphetHooks.Create(g, figure, col << 16 | PartyMotion.CellCentre, row << 16 | PartyMotion.CellCentre);
            ViewPicture.Show(g, -1);
            yield return Request.Call(WalkToRow(g, row - 1));
            g.WorldActive = active;
        }

        /// <summary>The door starts to move, whether or not it may otherwise.</summary>
        static bool Toggle(GameState g, int col, int row)
        {
            var door = g.Here.Objects.Find(col, row);
            if (door == null) return false;
            const int enabled = 4;
            byte saved = door.Flags;
            door.Flags |= enabled;
            WorldClicks.ToggleDoor(g, col, row, door);
            door.Flags = (byte)(door.Flags & ~enabled | saved & enabled);
            return true;
        }

        /// <summary>The first door around the cell of who speaks moves: one beside it, else one two cells away.</summary>
        [PortedFrom("prophet-code2", "0x0002ab58")]
        internal static void OpenDoorNear(GameState g, int col, int row)
        {
            var map = g.Here.Data;
            for (int reach = 1; reach <= 2; reach++)
                for (int x = col - reach; x <= col + reach; x++)
                    for (int y = row - reach; y <= row + reach; y++)
                        if (x >= 0 && y >= 0 && x < map.Width && y < map.Height && map.At(x, y).HasBlockingRecord && Toggle(g, x, y)) return;
        }

        /// <summary>Scene 0x16: one wall of the desert goes through six pictures in the play screen, which hides the conversation meanwhile.</summary>
        [PortedFrom("prophet-code2", "0x0002ac74")]
        static IEnumerable<Request> Scene16(GameState g)
        {
            const int col = 0xd, row = 0xe0, first = 0x1e, last = 0x23, enabled = 4;
            bool open = g.Screen.FullOpen;
            int active = g.WorldActive;
            g.Screen.FullOpen = false;
            g.Screen.Version++;
            g.WorldActive = 0;
            var before = g.Here.Objects.Find(col, row - 1);
            if (before != null) before.Flags = (byte)(before.Flags & ~enabled);
            for (int type = first; type <= last; type++)
            {
                SetWall(g, col, row, type);
                yield return Request.Call(Frame(g));
            }
            g.WorldActive = active;
            g.Screen.FullOpen = open;
            g.Screen.Version++;
            g.SetQuestFlag(0x5b);
        }

        /// <summary>Scene 0x17, once: film 2, the party is led, a door opens, a figure of type 1 is added.</summary>
        [PortedFrom("prophet-code2", "0x0002adcc")]
        static IEnumerable<Request> Scene17(GameState g)
        {
            const int once = 0x77, figure = 1, row = 0xf, doorCol = 3, doorSteps = 8, figureSteps = 6, figureStep = 0x4000;
            if (g.TestQuestFlag(once) != 0) yield break;
            g.SetQuestFlag(once);
            yield return Request.Call(ProphetFilmsRun.Play(g, ProphetFilms.Second));
            int active = g.WorldActive;
            Centre(g);
            g.WorldActive = 0;
            yield return Request.Call(Turn(g, 0));
            yield return Request.Call(WalkToRow(g, row));
            yield return Request.Call(Turn(g, 90));
            yield return Request.Call(WalkToCol(g, doorCol + 1));
            Toggle(g, doorCol, row);
            var m = ProphetHooks.Create(g, figure, doorCol - 1 << 16 | PartyMotion.CellCentre, row << 16 | PartyMotion.CellCentre);
            for (int i = 0; i < doorSteps; i++)
            {
                g.Here.Doors.Step();
                yield return Request.Call(Frame(g));
            }
            if (m != null) m.Walk.State = 0;
            for (int i = 0; m != null && i < figureSteps; i++)
            {
                m.Col += figureStep;
                m.Cell = (m.Row >> 16) * g.Here.Data.Width + (m.Col >> 16);
                m.Walk.Frame = (m.Walk.Frame + 1) % 4;
                g.FiguresChanged++;
                yield return Request.Call(Frame(g));
            }
            yield return Request.Call(WalkToCol(g, 7));
            g.WorldActive = active;
        }

        /// <summary>Scene 0x19: a remark by two flags, and film 5 once.</summary>
        [PortedFrom("prophet-code2", "0x0002afd8")]
        static IEnumerable<Request> Scene19(GameState g)
        {
            const int known = 0x73, inserted = 0x74, once = 0x78;
            if (g.TestQuestFlag(known) == 0) yield break;
            g.PendingStoryEvent = g.TestQuestFlag(inserted) == 0 ? 0x52 : 0x51;
            if (g.TestQuestFlag(inserted) == 0) yield break;
            yield return Request.Call(g.Story.DispatchEvent());
            if (g.TestQuestFlag(once) != 0) yield break;
            g.SetQuestFlag(once);
            yield return Request.Call(ProphetFilmsRun.Play(g, ProphetFilms.Fifth));
            Change(g, Whole, Opened);
        }
    }
}
