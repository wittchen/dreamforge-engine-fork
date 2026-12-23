// SPDX-License-Identifier: GPL-3.0-only
// Stone Prophet: its missiles' own ways: which fly and which burn on their place for a time, the fire that sets webs alight,
// and the will-o'-the-wisp that never stops. Their harm comes with the combat. The addresses are the original program's.
using System;
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public static class ProphetMissiles
    {
        /// <summary>The fire that burns on its place, and the light that wanders about.</summary>
        public const int Fire = 8, Wisp = 0x1a;
        const int SlowBolt = 5, Bolt = 1;
        /// <summary>How far above the floor's zero a trap's or figure's missile is (<see cref="PlacedObject.Raise"/>).</summary>
        const int TrapRaise = -0x40;
        /// <summary>More of them than this, and one that meets a wall is gone.</summary>
        const int WispsStay = 75;
        const int WebBit = 0x4000;

        [PortedFrom("prophet-code2", "0x00043d98")]
        public static bool Flies(int type) => type <= 6 || type == 0xc || type == 0xd || type == 0x14 || type >= 0x16 && type <= 0x1a;

        [PortedFrom("prophet-code2", "0x00043e54")]
        static bool Timed(int type) => type == 5 || type >= 7 && type <= 0xb || type >= 0xe && type <= 0x10 || type == 0x12 || type == 0x13 || type == 0x15;

        /// <summary>How many cells round a flying missile the webs catch fire; 0: it is not hot.</summary>
        [PortedFrom("prophet-code2", "0x0003da98")]
        static int Heat(int type) => type switch { 4 => 1, 8 => 2, 0xc => 3, 0 => 4, 0xa => 5, 0x14 => 6, _ => 0 };

        /// <summary>
        /// A missile of a trap or figure stands at (<paramref name="row"/>, <paramref name="col"/>), heading
        /// <paramref name="angle"/> degrees; one that lasts a time ends after <paramref name="ticks"/> of the game clock. None
        /// when as many as the game holds are there.
        /// </summary>
        [PortedFrom("prophet-code2", "0x00042f70")]
        [NotOriginal(NotOriginalKind.Placeholder, "a member's missiles and the harm done on the way out of a figure's place come with the spells and the combat")]
        public static PlacedObject Place(GameState g, int type, int angle, int ticks, int row, int col)
        {
            if (g.Missiles.Count >= Missiles.Max) return null;
            var m = new PlacedObject { Row = row, Col = col, Type = type, Owner = Missiles.CasterTrap, Raise = TrapRaise };
            Turn(m, angle);
            m.Cell = CellOf(g, row, col);
            if (Timed(type)) m.Count = g.Clock.GameClock + ticks;
            g.Missiles.Add(m);
            g.MissileCount = g.Missiles.Count;
            g.FiguresChanged++;
            return m;
        }

        /// <summary>One world step of a missile; whether it is done (<see cref="WorldNumbers.MissileStep"/>).</summary>
        [PortedFrom("prophet-code2", "0x00042dcc")]
        [NotOriginal(NotOriginalKind.Placeholder, "what a missile does to the party and the figures it meets comes with the combat")]
        public static bool Step(GameState g, PlacedObject m)
        {
            if (g.WorldActive != 0)
            {
                if (Flies(m.Type) && Fly(g, m)) return true;
                if (Timed(m.Type) && m.Count < g.Clock.GameClock) return true;
            }
            int frames = m.Type >= 0 && m.Type < g.MissileTypes.Length ? g.MissileTypes[m.Type].Frames : 0;
            if (frames != 0) m.Frame = (m.Frame + 1) % frames;
            return false;
        }

        // A flying missile's step: three quarters of a cell, one type slower and the wisp a sixth of a cell in a new random
        // direction each time. What bars the way ends it, a wall also the ones that fly through figures.
        [PortedFrom("prophet-code2", "0x000427b0, 0x0003dbec")]
        [NotOriginal(NotOriginalKind.Placeholder, "the thrown weapon that turns back (0x0d) comes with the items, the bolts that bounce in level 0x37 with the combat")]
        static bool Fly(GameState g, PlacedObject m)
        {
            int length = m.Type == SlowBolt ? 0x5555 : m.Type == Wisp ? 0x28b6 : Missiles.StepDistance;
            if (m.Type == Wisp) Turn(m, Monsters.Below(g, 80) * 45 / 10);
            int row = m.Row, col = m.Col;
            PartyMotion.StepVector(g, length, m.Direction, out int dCol, out int dRow);
            m.Row += dRow;
            m.Col += dCol;
            m.Cell = CellOf(g, m.Row, m.Col);
            if (Heat(m.Type) > 0) Ignite(g, m.Type, m.Col >> 16, m.Row >> 16);
            if (FloorItems.MissileFits(g, m.Row, m.Col)) return false;
            bool wall = !InMap(g, m.Col >> 16, m.Row >> 16) || (g.Here.Data.WordAt(m.Cell) & 0x3F) != 0;
            if (!wall) return m.Type != Bolt && m.Type != SlowBolt && m.Type != Wisp;
            if (m.Type != Wisp || g.Missiles.Count > WispsStay) return true;
            m.Row = row;
            m.Col = col;
            m.Cell = CellOf(g, row, col);
            return false;
        }

        /// <summary>The party has moved into a wisp: it is heard and gone, and the first time a companion has a word for it.</summary>
        [PortedFrom("prophet-code2", "0x0004e51c")]
        [NotOriginal(NotOriginalKind.Placeholder, "the harm it does (0x0001ac34), and all the other missiles the party meets, come with the combat")]
        public static IEnumerable<Request> Met(GameState g)
        {
            const int sound = 0x58, met = 0x79, margin = 1000;
            int reach = (Wisp < g.MissileTypes.Length ? g.MissileTypes[Wisp].BlockRadius : 0) + margin;
            if (g.Missiles.RemoveAll(m => m.Type == Wisp && Math.Abs(m.Col - g.PartyX) <= reach && Math.Abs(m.Row - g.PartyY) <= reach) == 0) yield break;
            g.MissileCount = g.Missiles.Count;
            g.FiguresChanged++;
            SoundQueue.Queue(g, g.WorldSoundBase + sound, SoundQueue.FullVolume, 0, 1);
            SoundQueue.Flush(g);
            if (g.TestQuestFlag(met) != 0) yield break;
            yield return Request.Call(ProphetCompanions.Says(g, 3, 0x2ba, 0xd7, 0x10));
            g.SetQuestFlag(met);
        }

        static void Turn(PlacedObject m, int angle)
        {
            m.Direction = angle;
            m.Face = 8 - (angle + 22) % 360 / 45;
        }

        static int CellOf(GameState g, int row, int col) => unchecked((ushort)((row >> 16) * g.Here.Data.Width + (col >> 16)));

        static bool InMap(GameState g, int col, int row) => col >= 0 && row >= 0 && col < g.Here.Data.Width && row < g.Here.Data.Height;

        /// <summary>The webs round a hot missile of <paramref name="type"/> at a cell catch fire; the last column and row of the square are left out, as in the original.</summary>
        [PortedFrom("prophet-code2", "0x0003da98")]
        public static void Ignite(GameState g, int type, int col, int row)
        {
            int r = Heat(type);
            var lv = g.Here.Data;
            for (int x = col - r; x < col + r; x++)
                for (int y = row - r; y < row + r; y++)
                {
                    if (!InMap(g, x, y)) continue;
                    int cell = lv.Width * y + x;
                    if ((lv.WordAt(cell) & WebBit) == 0) continue;
                    PlaceFire(g, x, y);
                    lv.SetWordAt(cell, lv.WordAt(cell) & ~WebBit);
                    g.WallsChanged++;
                }
        }

        static void PlaceFire(GameState g, int col, int row) =>
            Place(g, Fire, 0, (Dice.Roll(g.Random, 1, 6, 0, 0) + 4) * 18, row << 16 | PartyMotion.CellCentre, col << 16 | PartyMotion.CellCentre);

        static readonly (int Col, int Row)[] Around = { (0, 0), (0, 1), (1, 0), (0, -1), (-1, 0), (1, 1), (-1, -1), (-1, 1), (1, -1) };

        /// <summary>A burning figure sets its cell and the eight around it on fire, each that does not burn yet.</summary>
        [PortedFrom("prophet-code2", "0x0003d768")]
        [NotOriginal(NotOriginalKind.Addition, "cells past the end of the map do not burn (the original put its fires there too)")]
        public static void Burn(GameState g, PlacedObject figure)
        {
            foreach (var (dCol, dRow) in Around)
            {
                int col = (figure.Col >> 16) + dCol, row = (figure.Row >> 16) + dRow;
                if (InMap(g, col, row) && !Burns(g, col, row)) PlaceFire(g, col, row);
            }
        }

        static bool Burns(GameState g, int col, int row)
        {
            foreach (var m in g.Missiles)
                if (m.Type == Fire && m.Col >> 16 == col && m.Row >> 16 == row) return true;
            return false;
        }
    }
}
