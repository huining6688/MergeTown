using System;
using System.Collections.Generic;
using MergeTown.Config;
using MergeTown.Data.Events;
using MergeTown.Data.Models;
using MergeTown.Gameplay.Board;
using NUnit.Framework;

namespace MergeTown.Tests.Board
{
    public sealed class BoardServiceTests
    {
        private BoardModel _model;
        private Dictionary<int, ItemConfig> _configs;
        private BoardService _service;

        [SetUp]
        public void SetUp()
        {
            _model = new BoardModel(7, 9);
            _configs = new Dictionary<int, ItemConfig>
            {
                { 1, Config(1, 1, 2, 1) },
                { 2, Config(2, 2, 3, 1) },
                { 3, Config(3, 3, 0, 0) },
            };
            _service = new BoardService(_model, id =>
                _configs.TryGetValue(id, out var config) ? config : null);
        }

        private static ItemConfig Config(int id, int level, int nextId, int nextCount)
        {
            return new ItemConfig
            {
                Id = id,
                Level = level,
                NextId = nextId,
                NextCount = nextCount,
            };
        }

        private void Place(int x, int y, int itemId, int level)
        {
            _model.SetCell(x, y, new CellModel(itemId, level, CellState.Occupied));
        }

        // 1. 相邻、同级、同物品 → 合并成功
        [Test]
        public void TryMerge_Adjacent_Same_Level_Succeeds()
        {
            Place(0, 0, 1, 1);
            Place(1, 0, 1, 1);

            bool success = _service.TryMerge(0, 0, 1, 0, out var result);

            Assert.IsTrue(success);
            Assert.IsTrue(result.Success);
            Assert.AreEqual(2, result.ResultItemId);
            Assert.AreEqual(1, result.ResultCount);
            Assert.AreEqual(MergeErrorCode.None, result.Error);

            Assert.IsTrue(_service.GetCell(0, 0).IsEmpty);
            Assert.AreEqual(2, _service.GetCell(1, 0).ItemId);
            Assert.AreEqual(2, _service.GetCell(1, 0).Level);
            Assert.AreEqual(CellState.Occupied, _service.GetCell(1, 0).State);
        }

        // 2. CanMerge 对相邻同级返回 true
        [Test]
        public void CanMerge_Returns_True_For_Adjacent_Same_Level()
        {
            Place(2, 2, 1, 1);
            Place(2, 3, 1, 1);

            Assert.IsTrue(_service.CanMerge(2, 2, 2, 3));
        }

        // 3. 不相邻 → CanMerge false
        [Test]
        public void CanMerge_Returns_False_For_NonAdjacent()
        {
            Place(0, 0, 1, 1);
            Place(2, 0, 1, 1);

            Assert.IsFalse(_service.CanMerge(0, 0, 2, 0));
        }

        // 4. 不相邻 → TryMerge 返回 NotAdjacent，棋盘不变
        [Test]
        public void TryMerge_NonAdjacent_Fails()
        {
            Place(0, 0, 1, 1);
            Place(2, 0, 1, 1);

            bool success = _service.TryMerge(0, 0, 2, 0, out var result);

            Assert.IsFalse(success);
            Assert.AreEqual(MergeErrorCode.NotAdjacent, result.Error);
            Assert.AreEqual(1, _service.GetCell(0, 0).ItemId);
            Assert.AreEqual(1, _service.GetCell(2, 0).ItemId);
        }

        // 5. 不同等级 → NotMergeable
        [Test]
        public void TryMerge_DifferentLevel_Fails()
        {
            Place(0, 0, 1, 1);
            Place(1, 0, 2, 2);

            bool success = _service.TryMerge(0, 0, 1, 0, out var result);

            Assert.IsFalse(success);
            Assert.AreEqual(MergeErrorCode.NotMergeable, result.Error);
        }

        // 6. 不同物品 → NotMergeable
        [Test]
        public void TryMerge_DifferentItem_Fails()
        {
            Place(0, 0, 1, 1);
            Place(1, 0, 2, 1);

            bool success = _service.TryMerge(0, 0, 1, 0, out var result);

            Assert.IsFalse(success);
            Assert.AreEqual(MergeErrorCode.NotMergeable, result.Error);
        }

        // 7. 空格 → EmptyCell
        [Test]
        public void TryMerge_EmptyCell_Fails()
        {
            Place(0, 0, 1, 1);

            Assert.IsFalse(_service.TryMerge(0, 0, 1, 0, out var result));
            Assert.AreEqual(MergeErrorCode.EmptyCell, result.Error);
        }

        // 8. 越界 → OutOfRange
        [Test]
        public void TryMerge_OutOfRange_Fails()
        {
            Place(0, 0, 1, 1);

            Assert.IsFalse(_service.TryMerge(-1, 0, 0, 0, out var result));
            Assert.AreEqual(MergeErrorCode.OutOfRange, result.Error);
        }

        // 9. 配置缺失 → ConfigMissing
        [Test]
        public void TryMerge_MissingConfig_Fails()
        {
            Place(0, 0, 99, 1);
            Place(1, 0, 99, 1);

            Assert.IsFalse(_service.TryMerge(0, 0, 1, 0, out var result));
            Assert.AreEqual(MergeErrorCode.ConfigMissing, result.Error);
        }

        // 10. 结果配置缺失 → ResultConfigMissing
        [Test]
        public void TryMerge_MissingResultConfig_Fails()
        {
            _configs.Remove(2);
            Place(0, 0, 1, 1);
            Place(1, 0, 1, 1);

            Assert.IsFalse(_service.TryMerge(0, 0, 1, 0, out var result));
            Assert.AreEqual(MergeErrorCode.ResultConfigMissing, result.Error);
        }

        // 11. 失败时棋盘完全不变
        [Test]
        public void TryMerge_Failure_Does_Not_Change_Board()
        {
            Place(0, 0, 1, 1);
            Place(2, 0, 1, 1);
            var before = _service.GetSnapshot();

            _service.TryMerge(0, 0, 2, 0, out _);
            var after = _service.GetSnapshot();

            Assert.IsTrue(before.Equals(after));
        }

        // 12. 成功事件恰好带源格/目标格两个变化
        [Test]
        public void TryMerge_Raises_Event_With_Two_Changes()
        {
            Place(0, 0, 1, 1);
            Place(1, 0, 1, 1);

            var changes = new List<CellChange>();
            _service.Changed += evt => changes.AddRange(evt.ChangedCells);

            _service.TryMerge(0, 0, 1, 0, out _);

            Assert.AreEqual(2, changes.Count);
            Assert.AreEqual(0, changes[0].X);
            Assert.AreEqual(0, changes[0].Y);
            Assert.IsTrue(changes[0].Cell.IsEmpty);
            Assert.AreEqual(1, changes[1].X);
            Assert.AreEqual(0, changes[1].Y);
            Assert.AreEqual(2, changes[1].Cell.ItemId);
        }

        // 13. 快照反映合并后的状态
        [Test]
        public void GetSnapshot_Reflects_Merge_Result()
        {
            Place(3, 4, 1, 1);
            Place(3, 5, 1, 1);

            _service.TryMerge(3, 4, 3, 5, out _);
            var snapshot = _service.GetSnapshot();

            Assert.IsTrue(snapshot.GetCellModel(3, 4).IsEmpty);
            Assert.AreEqual(2, snapshot.GetCellModel(3, 5).ItemId);
        }
    }
}
