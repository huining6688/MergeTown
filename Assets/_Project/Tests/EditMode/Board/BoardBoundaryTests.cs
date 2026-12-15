using System.Collections.Generic;
using MergeTown.Config;
using MergeTown.Data.Models;
using MergeTown.Gameplay.Board;
using NUnit.Framework;

namespace MergeTown.Tests.Board
{
    public sealed class BoardBoundaryTests
    {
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
                { 1, new ItemConfig { Id = 1, Level = 1, NextId = 2, NextCount = 1 } },
                { 2, new ItemConfig { Id = 2, Level = 2, NextId = 0, NextCount = 0 } },
            };
            var refill = new RefillConfig
            {
                ItemIds = new[] { 1 },
                Weights = new[] { 1 },
            };
            _service = new BoardService(
                _model,
                id => items.TryGetValue(id, out var item) ? item : null,
                null,
                null,
                null,
                _state,
                refill);
        }

        // 1. 锁定格不能作为合并源
        [Test]
        public void Locked_Source_Cannot_Merge()
        {
            _model.SetCell(0, 0, new CellModel(0, 0, CellState.Locked));
            _model.SetCell(1, 0, new CellModel(1, 1, CellState.Occupied));

            Assert.IsFalse(_service.CanMerge(0, 0, 1, 0));
            Assert.IsFalse(_service.TryMerge(0, 0, 1, 0, out var result));
            Assert.AreEqual(MergeErrorCode.LockedCell, result.Error);
            Assert.AreEqual(CellState.Locked, _service.GetCell(0, 0).State);
        }

        // 2. 锁定格不能作为合并目标
        [Test]
        public void Locked_Target_Cannot_Merge()
        {
            _model.SetCell(0, 0, new CellModel(1, 1, CellState.Occupied));
            _model.SetCell(1, 0, new CellModel(0, 0, CellState.Locked));

            Assert.IsFalse(_service.TryMerge(0, 0, 1, 0, out var result));
            Assert.AreEqual(MergeErrorCode.LockedCell, result.Error);
            Assert.AreEqual(CellState.Locked, _service.GetCell(1, 0).State);
        }

        // 3. 越界合并：OutOfRange，不改变棋盘
        [Test]
        public void OutOfRange_Cannot_Merge()
        {
            _model.SetCell(0, 0, new CellModel(1, 1, CellState.Occupied));
            var before = _service.GetSnapshot();

            Assert.IsFalse(_service.TryMerge(-1, 0, 0, 0, out var result));
            Assert.AreEqual(MergeErrorCode.OutOfRange, result.Error);
            Assert.IsTrue(before.Equals(_service.GetSnapshot()));
        }

        // 4. 满棋盘不补充（TryRefill 在 Refilling 下返回 filled=0）
        [Test]
        public void Full_Board_Refill_Fills_Nothing()
        {
            for (int y = 0; y < _model.Height; y++)
            {
                for (int x = 0; x < _model.Width; x++)
                {
                    _model.SetCell(x, y, new CellModel(1, 1, CellState.Occupied));
                }
            }
            _state.EnterResolving();
            _state.CompleteResolve();
            var before = _service.GetSnapshot();

            Assert.IsTrue(_service.TryRefill(out int filled));

            Assert.AreEqual(0, filled);
            Assert.AreEqual(BoardStateId.Idle, _state.State);
            Assert.IsTrue(before.Equals(_service.GetSnapshot()));
        }
    }
}
