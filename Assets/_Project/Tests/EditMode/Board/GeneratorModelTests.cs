using MergeTown.Gameplay.Board;
using NUnit.Framework;

namespace MergeTown.Tests.Board
{
    public sealed class GeneratorModelTests
    {
        [Test]
        public void New_Generator_Starts_Full()
        {
            var model = new GeneratorModel(3);

            Assert.AreEqual(3, model.MaxCharges);
            Assert.AreEqual(3, model.Charges);
            Assert.AreEqual(0.0, model.NextReadyAt);
        }

        [Test]
        public void Consume_Reduces_Charges_And_Starts_Cooldown()
        {
            var model = new GeneratorModel(2);

            Assert.IsTrue(model.TryConsume(0, 5));
            Assert.AreEqual(1, model.Charges);
            Assert.AreEqual(5.0, model.NextReadyAt);
        }

        [Test]
        public void Consume_From_Partial_Does_Not_Reset_Cooldown()
        {
            var model = new GeneratorModel(2);
            model.TryConsume(0, 5);   // charges=1, next=5

            model.TryConsume(0, 5);   // charges=0, next 仍是 5

            Assert.AreEqual(0, model.Charges);
            Assert.AreEqual(5.0, model.NextReadyAt);
        }

        [Test]
        public void Cannot_Consume_When_Empty()
        {
            var model = new GeneratorModel(1);
            Assert.IsTrue(model.TryConsume(0, 5));
            Assert.IsFalse(model.TryConsume(0, 5));
        }

        [Test]
        public void Refresh_Adds_One_Charge_After_Cooldown()
        {
            var model = new GeneratorModel(2);
            model.TryConsume(0, 5);
            model.TryConsume(0, 5);

            model.Refresh(5, 5);

            Assert.AreEqual(1, model.Charges);
            Assert.AreEqual(10.0, model.NextReadyAt);
        }

        [Test]
        public void Refresh_Adds_Multiple_Charges_After_Long_Elapsed()
        {
            var model = new GeneratorModel(3);
            model.TryConsume(0, 5);
            model.TryConsume(0, 5);
            model.TryConsume(0, 5);

            model.Refresh(100, 5);

            Assert.AreEqual(3, model.Charges);
            Assert.AreEqual(0.0, model.NextReadyAt);
        }

        [Test]
        public void Refresh_Caps_At_Max_Charges()
        {
            var model = new GeneratorModel(2);
            model.TryConsume(0, 5);

            model.Refresh(1000, 5);

            Assert.AreEqual(2, model.Charges);
            Assert.AreEqual(0.0, model.NextReadyAt);
        }

        [Test]
        public void CanConsume_Refreshes_By_Time()
        {
            var model = new GeneratorModel(1);
            model.TryConsume(0, 5);

            Assert.IsFalse(model.CanConsume(0, 5));
            Assert.IsTrue(model.CanConsume(5, 5));
        }
    }
}
