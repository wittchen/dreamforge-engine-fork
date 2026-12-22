// SPDX-License-Identifier: GPL-3.0-only
// How a game stores its life records (figures, fixtures, floor items, missiles) in a save: SAVE.DAT's missiles and the work
// files' figures, fixtures and floor items. S stores one struct for all four (PlacedObject); another game brings its own.
using System.Collections.Generic;
using DreamForge.Formats;

namespace DreamForge.Simulation
{
    /// <summary>What a life record is of.</summary>
    public enum LifeKind { Figure, Fixture, FloorItem, Missile }

    /// <summary>S's life records, the four kinds alike; a game with others overrides (<see cref="WorldNumbers.Records"/>).</summary>
    public class LifeRecords
    {
        public virtual int SizeOf(LifeKind kind) => PlacedObject.Size;

        /// <summary>The object stored at <paramref name="o"/> of <paramref name="b"/>.</summary>
        public virtual PlacedObject Read(LifeKind kind, byte[] b, int o) => PlacedObject.Parse(b, o);

        /// <summary><paramref name="p"/> as stored, <see cref="SizeOf"/> bytes at <paramref name="o"/> of <paramref name="b"/>.</summary>
        public virtual void Write(LifeKind kind, PlacedObject p, byte[] b, int o) => p.Write(b, o);

        /// <summary><paramref name="p"/> was just placed from its level record <paramref name="s"/>: what the game's record holds beyond the object's own fields.</summary>
        public virtual void Placed(GameState g, LifeKind kind, PlacedObject p, Spawn s) { }

        /// <summary>The records of <paramref name="list"/> one after the other, at most <paramref name="count"/> of them.</summary>
        public byte[] ToBytes(LifeKind kind, IReadOnlyList<PlacedObject> list, int count = int.MaxValue)
        {
            int n = count < list.Count ? count : list.Count, size = SizeOf(kind);
            var b = new byte[n * size];
            for (int i = 0; i < n; i++) Write(kind, list[i], b, i * size);
            return b;
        }

        /// <summary>The objects of a stored table.</summary>
        public List<PlacedObject> ListOf(LifeKind kind, byte[] b)
        {
            int size = SizeOf(kind);
            var list = new List<PlacedObject>(b.Length / size);
            for (int o = 0; o + size <= b.Length; o += size) list.Add(Read(kind, b, o));
            return list;
        }
    }
}
