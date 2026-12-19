// SPDX-License-Identifier: GPL-3.0-only
// The engine's stand-in party inventory of M and P (Simulation.PartyItems): moves between backpacks and the shared list.
using System;
using DreamForge.Formats;
using DreamForge.Simulation;
using NUnit.Framework;

namespace DreamForge.Tests.Items
{
    public class PartyItemsTests
    {
        [Test]
        public void AMoveFromTheSharedInventoryToItIsRefused()
        {
            var l = new SaveLayout();   // M's layout, the default
            var save = SaveGame.Parse(new byte[l.PartyOffset + (SaveGame.PartySize + l.BuiltIns) * l.RecordSize + l.Tail]);
            var shared = new Inventory();
            shared.Add(7);
            bool moved = true;
            string error = null;
            Assert.That(() => moved = PartyItems.Move(save, shared, ItemPlace.InShared(0), ItemPlace.InShared(-1), out error), Throws.Nothing);
            Assert.That((moved, error, shared.Items.Count), Is.EqualTo((false, "the item is in the shared inventory already", 1)));
        }
    }
}
