using System.Collections.Generic;
using MergeTown.Config;
using MergeTown.Data.Events;
using MergeTown.Data.Models;
using MergeTown.Gameplay.Board;
using NUnit.Framework;

namespace MergeTown.Tests.Board
{
    public sealed class BoardRefillTests
    {
        private sealed class FakeClock : IClock
        {
            public double Now { get; set; }
        }

        private BoardModel _model;
        private BoardStateMachine _state;
        private Dictionary<int, ItemConfig> _items;
        private BoardService _service;

        [SetUp]
        public void SetUp()
        {
            _model = new BoardModel(7, 9);
            _state = new BoardStateMachine();
            _items = new Dictionary<int, ItemConfig>
            {
                { 1, Item(1, 1, 2) },
                { 2, Item(2, 2, 0) },
            };
            var refill = new RefillConfig
            {
                ItemIds = new[] { 1, 2 },
                Weights = new[] { 1, 1 },
            };
            _service = new BoardService(
                _model,
                id => _items.TryGetValue(id, out var item) ? item : null,
                null,
                new FakeClock(),
                new BufferedRandom(42),
                _state,
                refill);
        }

        private static ItemConfig Item(int id, int level, int nextId)
        {
            return new ItemConfig { Id = id, Level = level, NextId = nextId, NextCount = 1 };
        }

        private void EnterRefilling()
        {
            _state.EnterResolving();
            _state.CompleteResolve();
        }

        // 1. 所有空格被填满，补充后回 Idle
        [Test]
        public void Refill_Fills_All_Empty_Cells()
        {
            EnterRefilling();

            bool ok = _service.TryRefill(out int filled);

            Assert.IsTrue(ok);
            Assert.AreEqual(63, filled);
            Assert.AreEqual(BoardStateId.Idle, _state.State);
            for (int y = 0; y < _model.Height; y++)
            {
                for (int x = 0; x < _model.Width; x++)
                {
                    Assert.IsFalse(_service.GetCell(x, y).IsEmpty);
                }
            }
        }

        // 2. 非空格（Occupied/Locked/Generator）不被覆盖
        [Test]
        public void Refill_Only_Fills_Empty_Cells()
        {
            _model.SetCell(0, 0, new CellModel(1, 1, CellState.Occupied));
            _model.SetCell(1, 0, new CellModel(0, 0, CellState.Locked));
            _model.SetCell(2, 0, new CellModel(100, 0, CellState.Generator));
            EnterRefilling();

            bool ok = _service.TryRefill(out int filled);

            Assert.IsTrue(ok);
            Assert.AreEqual(60, filled);
            Assert.AreEqual(CellState.Occupied, _service.GetCell(0, 0).State);
            Assert.AreEqual(CellState.Locked, _service.GetCell(1, 0).State);
            Assert.AreEqual(CellState.Generator, _service.GetCell(2, 0).State);
        }

        // 3. 满棋盘：返回 true、filled=0、仍回 Idle
        [Test]
        public void Refill_Full_Board_Completes_With_Zero_Filled()
        {
            for (int y = 0; y < _model.Height; y++)
            {
                for (int x = 0; x < _model.Width; x++)
                {
                    _model.SetCell(x, y, new CellModel(1, 1, CellState.Occupied));
                }
            }
            EnterRefilling();

            bool ok = _service.TryRefill(out int filled);

            Assert.IsTrue(ok);
            Assert.AreEqual(0, filled);
            Assert.AreEqual(BoardStateId.Idle, _state.State);
        }

        // 4. 非 Refilling 状态调用：false、棋盘不变
        [Test]
        public void Refill_Outside_Refilling_Returns_False()
        {
            var before = _service.GetSnapshot();

            bool ok = _service.TryRefill(out int filled);

            Assert.IsFalse(ok);
            Assert.AreEqual(0, filled);
            Assert.AreEqual(BoardStateId.Idle, _state.State);
            Assert.IsTrue(before.Equals(_service.GetSnapshot()));
        }

        // 5. 补充顺序：顶部 → 底部、左 → 右
        [Test]
        public void Refill_Order_Is_Top_To_Bottom()
        {
            var changes = new List<CellChange>();
            _service.Changed += evt => changes.AddRange(evt.ChangedCells);
            EnterRefilling();

            _service.TryRefill(out int filled);

            Assert.AreEqual(63, filled);
            Assert.AreEqual(63, changes.Count);
            Assert.AreEqual(0, changes[0].X);
            Assert.AreEqual(0, changes[0].Y);
            Assert.AreEqual(6, changes[62].X);
            Assert.AreEqual(8, changes[62].Y);
        }

        // 6. 补充只使用配置里的 itemId
        [Test]
        public void Refill_Uses_Configured_ItemIds()
        {
            var oneConfig = new RefillConfig
            {
                ItemIds = new[] { 1 },
                Weights = new[] { 1 },
            };
            var service = new BoardService(
                _model,
                id => _items.TryGetValue(id, out var item) ? item : null,
                null,
                new FakeClock(),
                new BufferedRandom(1),
                _state,
                oneConfig);
            EnterRefilling();

            Assert.IsTrue(service.TryRefill(out int filled));

            for (int y = 0; y < _model.Height; y++)
            {
                for (int x = 0; x < _model.Width; x++)
                {
                    Assert.AreEqual(1, service.GetCell(x, y).ItemId);
                }
            }
        }

        // 7. 非法补充配置：false、棋盘不变、状态不变
        [Test]
        public void Refill_Invalid_Config_Does_Not_Change_Board()
        {
            var emptyConfig = new RefillConfig
            {
                ItemIds = new int[0],
                Weights = new int[0],
            };
            var service = new BoardService(
                _model,
                id => _items.TryGetValue(id, out var item) ? item : null,
                null,
                new FakeClock(),
                new BufferedRandom(1),
                _state,
                emptyConfig);
            EnterRefilling();
            var before = _service.GetSnapshot();

            bool ok = service.TryRefill(out int filled);

            Assert.IsFalse(ok);
            Assert.AreEqual(0, filled);
            Assert.AreEqual(BoardStateId.Refilling, _state.State);
            Assert.IsTrue(before.Equals(_service.GetSnapshot()));
        }

        // 8. 合并 → Resolving → Refilling → 补充 → Idle 全链路
        [Test]
        public void Merge_Then_Refill_Completes_Flow()
        {
            _model.SetCell(0, 0, new CellModel(1, 1, CellState.Occupied));
            _model.SetCell(1, 0, new CellModel(1, 1, CellState.Occupied));

            Assert.IsTrue(_service.TryMerge(0, 0, 1, 0, out _));
            Assert.AreEqual(BoardStateId.Resolving, _state.State);

            _state.CompleteResolve();
            Assert.AreEqual(BoardStateId.Refilling, _state.State);

            Assert.IsTrue(_service.TryRefill(out int filled));

            Assert.IsTrue(filled > 0);
            Assert.AreEqual(BoardStateId.Idle, _state.State);
            Assert.IsFalse(_service.GetCell(0, 0).IsEmpty, "源格应该已经被补充");
            Assert.AreEqual(2, _service.GetCell(1, 0).ItemId, "目标格保留合并结果");
        }
    }
}
