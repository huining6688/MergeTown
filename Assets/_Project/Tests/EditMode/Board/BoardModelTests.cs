using System;
using System.Collections.Generic;
using MergeTown.Data.Events;
using MergeTown.Data.Models;
using NUnit.Framework;

namespace MergeTown.Tests.Board
{
    public sealed class BoardModelTests
    {
        private static BoardModel NewBoard() => new BoardModel(7, 9);

        // 1. 7×9，初始全空，IsDirty = false
        [Test]
        public void New_Board_Has_Dimensions_And_Empty_Cells()
        {
            var board = NewBoard();

            Assert.AreEqual(7, board.Width);
            Assert.AreEqual(9, board.Height);
            Assert.AreEqual(63, board.CellCount);
            Assert.IsFalse(board.IsDirty);

            for (int y = 0; y < board.Height; y++)
            {
                for (int x = 0; x < board.Width; x++)
                {
                    Assert.IsTrue(board.TryGetCell(x, y, out var cell));
                    Assert.AreEqual(CellState.Empty, cell.State);
                    Assert.IsTrue(cell.IsEmpty);
                }
            }
        }

        // 2. 越界读返回 false，out 是 default
        [Test]
        public void TryGetCell_Out_Of_Range_Returns_False()
        {
            var board = NewBoard();

            Assert.IsFalse(board.TryGetCell(-1, 0, out var a));
            Assert.AreEqual(CellState.Empty, a.State);

            Assert.IsFalse(board.TryGetCell(0, -1, out _));
            Assert.IsFalse(board.TryGetCell(7, 0, out _));
            Assert.IsFalse(board.TryGetCell(0, 9, out _));
        }

        // 3. 越界写返回 false，棋盘不变
        [Test]
        public void TrySetCell_Out_Of_Range_Returns_False()
        {
            var board = NewBoard();
            var cell = new CellModel(1, 2, CellState.Occupied);

            Assert.IsFalse(board.TrySetCell(7, 0, cell));
            Assert.IsFalse(board.TrySetCell(0, 9, cell));
            Assert.IsFalse(board.IsDirty);
        }

        // 4. 读写格子，字段完整保留
        [Test]
        public void Set_And_Get_Cell_RoundTrips()
        {
            var board = NewBoard();
            var cell = new CellModel(1001, 3, CellState.Occupied, 12.5);

            Assert.IsTrue(board.TrySetCell(6, 8, cell));
            var actual = board.GetCell(6, 8);

            Assert.AreEqual(1001, actual.ItemId);
            Assert.AreEqual(3, actual.Level);
            Assert.AreEqual(CellState.Occupied, actual.State);
            Assert.AreEqual(12.5, actual.GeneratorReadyAt);
        }

        // 5. 行优先索引：四个角都能正确读写（防止 x*Height+y 写反）
        [Test]
        public void Index_Uses_Row_Major_Order()
        {
            var board = NewBoard();

            board.SetCell(0, 0, new CellModel(1, 1, CellState.Occupied));
            board.SetCell(6, 0, new CellModel(2, 1, CellState.Occupied));
            board.SetCell(0, 8, new CellModel(3, 1, CellState.Occupied));
            board.SetCell(6, 8, new CellModel(4, 1, CellState.Occupied));

            Assert.AreEqual(1, board.GetCell(0, 0).ItemId);
            Assert.AreEqual(2, board.GetCell(6, 0).ItemId);
            Assert.AreEqual(3, board.GetCell(0, 8).ItemId);
            Assert.AreEqual(4, board.GetCell(6, 8).ItemId);
        }

        // 6. 格子之间互不影响
        [Test]
        public void Cells_Are_Independent()
        {
            var board = NewBoard();
            board.SetCell(2, 3, new CellModel(10, 2, CellState.Occupied));

            Assert.AreEqual(10, board.GetCell(2, 3).ItemId);
            Assert.IsTrue(board.GetCell(1, 3).IsEmpty);
            Assert.IsTrue(board.GetCell(3, 3).IsEmpty);
            Assert.IsTrue(board.GetCell(2, 2).IsEmpty);
            Assert.IsTrue(board.GetCell(2, 4).IsEmpty);
        }

        // 7. GetCell 返回副本，改副本不影响棋盘
        [Test]
        public void GetCell_Returns_Copy()
        {
            var board = NewBoard();

            var copy = board.GetCell(0, 0);
            copy.Level = 99;
            copy.State = CellState.Occupied;

            Assert.AreEqual(0, board.GetCell(0, 0).Level);
            Assert.AreEqual(CellState.Empty, board.GetCell(0, 0).State);
        }

        // 8. IsDirty：修改置 true，MarkClean 归零
        [Test]
        public void IsDirty_Tracks_Changes()
        {
            var board = NewBoard();
            Assert.IsFalse(board.IsDirty);

            board.SetCell(1, 1, new CellModel(1, 1, CellState.Occupied));
            Assert.IsTrue(board.IsDirty);

            board.MarkClean();
            Assert.IsFalse(board.IsDirty);

            board.TrySetCell(2, 2, new CellModel(2, 1, CellState.Occupied));
            Assert.IsTrue(board.IsDirty);
        }

        // 9. Clear 清空全部，并置 dirty
        [Test]
        public void Clear_Empties_All_Cells()
        {
            var board = NewBoard();
            board.SetCell(0, 0, new CellModel(1, 1, CellState.Occupied));
            board.SetCell(6, 8, new CellModel(2, 1, CellState.Occupied));

            board.Clear();

            Assert.IsTrue(board.IsDirty);
            for (int y = 0; y < board.Height; y++)
            {
                for (int x = 0; x < board.Width; x++)
                {
                    Assert.IsTrue(board.GetCell(x, y).IsEmpty);
                }
            }
        }

        // 10. 快照是深拷贝：之后改棋盘不影响快照
        [Test]
        public void Snapshot_Is_Deep_Copy()
        {
            var board = NewBoard();
            board.SetCell(0, 0, new CellModel(1, 1, CellState.Occupied));

            var snapshot = board.CreateSnapshot();
            board.SetCell(0, 0, new CellModel(2, 2, CellState.Occupied));

            Assert.AreEqual(1, snapshot.GetCellModel(0, 0).ItemId);
            Assert.AreEqual(2, board.GetCell(0, 0).ItemId);
        }

        // 11. 同状态快照相等，不同状态不等
        [Test]
        public void Snapshots_Compare_By_Value()
        {
            var board = NewBoard();
            board.SetCell(1, 2, new CellModel(3, 1, CellState.Occupied));

            var a = board.CreateSnapshot();
            var b = board.CreateSnapshot();

            Assert.IsTrue(a.Equals(b));
            Assert.AreEqual(a.GetHashCode(), b.GetHashCode());

            board.SetCell(1, 2, new CellModel(4, 1, CellState.Occupied));
            var c = board.CreateSnapshot();

            Assert.IsFalse(a.Equals(c));
        }

        // 12. 非法参数
        [Test]
        public void Constructor_Rejects_Invalid_Size()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new BoardModel(0, 9));
            Assert.Throws<ArgumentOutOfRangeException>(() => new BoardModel(7, 0));
        }

        // 13. 事件只携带变化格子
        [Test]
        public void BoardChangedEvent_Holds_Changed_Cells()
        {
            var changes = new List<CellChange>
            {
                new CellChange(1, 2, new CellModel(10, 2, CellState.Occupied)),
                new CellChange(1, 3, CellModel.Empty),
            };

            var evt = new BoardChangedEvent(changes);

            Assert.AreEqual(2, evt.ChangedCells.Count);
            Assert.AreEqual(1, evt.ChangedCells[0].X);
            Assert.AreEqual(2, evt.ChangedCells[0].Y);
            Assert.AreEqual(10, evt.ChangedCells[0].Cell.ItemId);
            Assert.IsTrue(evt.ChangedCells[1].Cell.IsEmpty);
        }
    }
}
