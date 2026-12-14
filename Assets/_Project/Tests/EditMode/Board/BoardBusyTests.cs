using System.Collections.Generic;
using MergeTown.Config;
using MergeTown.Data.Models;
using MergeTown.Gameplay.Board;
using NUnit.Framework;

namespace MergeTown.Tests.Board
{
    public sealed class BoardBusyTests
    {
        private sealed class FakeClock : IClock
        {
            public double Now { get; set; }
        }

        private BoardModel _model;
        private BoardStateMachine _state;
        private BoardService _service;

        [SetUp]
        public void SetUp()
        {
            _model = new BoardModel(7, 9);
            _state = new BoardStateMachine();

            var items = new Dictionary<int, ItemConfig>
            {
                { 1, Item(1, 1, 2) },
                { 2, Item(2, 2, 0) },
            };
            var generators = new Dictionary<int, GeneratorConfig>
            {
                {
                    100,
                    new GeneratorConfig
                    {
                        Id = 100,
                        DropItemIds = new[] { 1, 2 },
                        DropWeights = new[] { 1, 1 },
                        CooldownSec = 5,
                        MaxCharges = 2,
                    }
                },
            };

            _service = new BoardService(
                _model,
                id => items.TryGetValue(id, out var item) ? item : null,
                id => generators.TryGetValue(id, out var gen) ? gen : null,
                new FakeClock(),
                new BufferedRandom(42),
                _state);
        }

        private static ItemConfig Item(int id, int level, int nextId)
        {
            return new ItemConfig { Id = id, Level = level, NextId = nextId, NextCount = 1 };
        }

        private void Place(int x, int y, int id, int level)
        {
            _model.SetCell(x, y, new CellModel(id, level, CellState.Occupied));
        }

        [Test]
        public void TryMerge_While_Resolving_Returns_Busy_And_Does_Not_Change_Board()
        {
            Place(0, 0, 1, 1);
            Place(1, 0, 1, 1);
            _state.EnterResolving();
            var before = _service.GetSnapshot();

            bool success = _service.TryMerge(0, 0, 1, 0, out var result);

            Assert.IsFalse(success);
            Assert.AreEqual(MergeErrorCode.Busy, result.Error);
            Assert.IsTrue(before.Equals(_service.GetSnapshot()));
        }

        [Test]
        public void TrySpawn_While_Resolving_Returns_False_And_Does_Not_Change_Board()
        {
            _model.SetCell(3, 3, new CellModel(100, 0, CellState.Generator));
            _state.EnterResolving();
            var before = _service.GetSnapshot();

            Assert.IsFalse(_service.TrySpawnFromGenerator(3, 3));
            Assert.IsTrue(before.Equals(_service.GetSnapshot()));
        }

        [Test]
        public void Successful_Merge_Enters_Resolving()
        {
            Place(0, 0, 1, 1);
            Place(1, 0, 1, 1);

            Assert.IsTrue(_service.TryMerge(0, 0, 1, 0, out _));

            Assert.AreEqual(BoardStateId.Resolving, _state.State);
            Assert.IsFalse(_service.CanMerge(0, 0, 1, 0));
        }

        [Test]
        public void Complete_Resolve_Refill_Allows_Merge_Again()
        {
            Place(0, 0, 1, 1);
            Place(1, 0, 1, 1);
            _service.TryMerge(0, 0, 1, 0, out _);

            _state.CompleteResolve();
            _state.CompleteRefill();

            Place(2, 0, 1, 1);
            Place(3, 0, 1, 1);
            Assert.IsTrue(_service.TryMerge(2, 0, 3, 0, out _));
        }

        [Test]
        public void PointerDown_Then_Up_Returns_To_Idle()
        {
            _state.OnPointerDown(0, 0);
            Assert.AreEqual(BoardStateId.Dragging, _state.State);

            _state.OnPointerUp(0, 0);
            Assert.AreEqual(BoardStateId.Idle, _state.State);
        }

        [Test]
        public void Failed_Merge_Does_Not_Enter_Resolving()
        {
            Place(0, 0, 1, 1);
            Place(2, 0, 1, 1);

            Assert.IsFalse(_service.TryMerge(0, 0, 2, 0, out _));

            Assert.AreEqual(BoardStateId.Idle, _state.State);
        }
    }
}
