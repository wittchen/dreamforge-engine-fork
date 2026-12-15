// SPDX-License-Identifier: GPL-3.0-only
using System.Collections.Generic;

namespace DreamForge.Simulation
{
    /// <summary>What the player carries; kept across levels. Item numbers are OBJECTS.DAT indices.</summary>
    public sealed class Inventory
    {
        readonly List<int> items = new List<int>();
        public IReadOnlyList<int> Items => items;
        public void Add(int item) => items.Add(item);
        public bool Has(int item) => items.Contains(item);
        public void RemoveAt(int index) => items.RemoveAt(index);
    }
}
