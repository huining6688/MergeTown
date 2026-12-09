using System;
using System.Collections.Generic;
using MergeTown.Gameplay.Board;
using NUnit.Framework;

namespace MergeTown.Tests.Board
{
    public sealed class BufferedRandomTests
    {
        [Test]
        public void Same_Seed_Produces_Same_Int_Sequence()
        {
            var a = new BufferedRandom(123);
            var b = new BufferedRandom(123);

            for (int i = 0; i < 20; i++)
            {
                Assert.AreEqual(a.NextInt(0, 1000), b.NextInt(0, 1000));
            }
        }

        [Test]
        public void Weighted_Pick_Returns_Configured_Items()
        {
            var random = new BufferedRandom(42);
            int[] ids = { 1, 2 };

            for (int i = 0; i < 100; i++)
            {
                int id = random.PickWeighted(ids, new[] { 1, 1 });
                Assert.IsTrue(id == 1 || id == 2);
            }
        }

        [Test]
        public void Zero_Weight_Is_Ignored()
        {
            var random = new BufferedRandom(42);
            int[] ids = { 1, 2 };
            int[] weights = { 0, 1 };

            for (int i = 0; i < 50; i++)
            {
                Assert.AreEqual(2, random.PickWeighted(ids, weights));
            }
        }

        [Test]
        public void Empty_Or_Zero_Total_Returns_Minus_One()
        {
            var random = new BufferedRandom(42);

            Assert.AreEqual(-1, random.PickWeighted(Array.Empty<int>(), Array.Empty<int>()));
            Assert.AreEqual(-1, random.PickWeighted(new[] { 1 }, new[] { 0 }));
        }

        [Test]
        public void Same_Seed_Produces_Same_Weighted_Sequence()
        {
            var a = new BufferedRandom(7);
            var b = new BufferedRandom(7);
            int[] ids = { 1, 2, 3 };
            int[] weights = { 1, 2, 3 };

            for (int i = 0; i < 30; i++)
            {
                Assert.AreEqual(a.PickWeighted(ids, weights), b.PickWeighted(ids, weights));
            }
        }
    }
}
