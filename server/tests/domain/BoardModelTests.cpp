#include <gtest/gtest.h>

#include <stdexcept>
#include <vector>

#include "BoardEvent.h"
#include "BoardModel.h"

namespace
{
    using namespace MergeTown::Domain;

    TEST(BoardModelTests, NewBoardHasDimensionsAndEmptyCells)
    {
        BoardModel board(7, 9);

        EXPECT_EQ(7, board.Width());
        EXPECT_EQ(9, board.Height());
        EXPECT_EQ(63, board.CellCount());
        EXPECT_FALSE(board.IsDirty());

        for (int y = 0; y < board.Height(); ++y)
        {
            for (int x = 0; x < board.Width(); ++x)
            {
                CellModel cell;
                ASSERT_TRUE(board.TryGetCell(x, y, cell));
                EXPECT_TRUE(cell.State == CellState::Empty);
                EXPECT_TRUE(cell.IsEmpty());
            }
        }
    }

    TEST(BoardModelTests, TryGetCellOutOfRangeReturnsFalseAndDefaultCell)
    {
        BoardModel board(7, 9);
        CellModel cell(9, 9, CellState::Occupied, 1.0);

        EXPECT_FALSE(board.TryGetCell(-1, 0, cell));
        EXPECT_TRUE(cell == CellModel());
        EXPECT_FALSE(board.TryGetCell(0, -1, cell));
        EXPECT_FALSE(board.TryGetCell(7, 0, cell));
        EXPECT_FALSE(board.TryGetCell(0, 9, cell));
    }

    TEST(BoardModelTests, GetCellOutOfRangeThrows)
    {
        BoardModel board(7, 9);
        EXPECT_THROW((void)board.GetCell(-1, 0), std::out_of_range);
        EXPECT_THROW((void)board.GetCell(7, 0), std::out_of_range);
        EXPECT_THROW(board.SetCell(0, 9, CellModel()), std::out_of_range);
    }

    TEST(BoardModelTests, TrySetCellOutOfRangeReturnsFalseAndKeepsBoardClean)
    {
        BoardModel board(7, 9);
        const CellModel cell(1, 2, CellState::Occupied);

        EXPECT_FALSE(board.TrySetCell(7, 0, cell));
        EXPECT_FALSE(board.TrySetCell(0, 9, cell));
        EXPECT_FALSE(board.IsDirty());
    }

    TEST(BoardModelTests, SetAndGetCellRoundTrips)
    {
        BoardModel board(7, 9);
        const CellModel cell(1001, 3, CellState::Occupied, 12.5);

        ASSERT_TRUE(board.TrySetCell(6, 8, cell));
        const CellModel actual = board.GetCell(6, 8);

        EXPECT_EQ(1001, actual.ItemId);
        EXPECT_EQ(3, actual.Level);
        EXPECT_TRUE(actual.State == CellState::Occupied);
        EXPECT_DOUBLE_EQ(12.5, actual.GeneratorReadyAt);
    }

    TEST(BoardModelTests, IndexUsesRowMajorOrder)
    {
        BoardModel board(7, 9);

        board.SetCell(0, 0, CellModel(1, 1, CellState::Occupied));
        board.SetCell(6, 0, CellModel(2, 1, CellState::Occupied));
        board.SetCell(0, 8, CellModel(3, 1, CellState::Occupied));
        board.SetCell(6, 8, CellModel(4, 1, CellState::Occupied));

        EXPECT_EQ(1, board.GetCell(0, 0).ItemId);
        EXPECT_EQ(2, board.GetCell(6, 0).ItemId);
        EXPECT_EQ(3, board.GetCell(0, 8).ItemId);
        EXPECT_EQ(4, board.GetCell(6, 8).ItemId);
        EXPECT_EQ(0, board.IndexOf(0, 0));
        EXPECT_EQ(6, board.IndexOf(6, 0));
        EXPECT_EQ(56, board.IndexOf(0, 8));
        EXPECT_EQ(62, board.IndexOf(6, 8));
    }

    TEST(BoardModelTests, CellsAreIndependent)
    {
        BoardModel board(7, 9);
        board.SetCell(2, 3, CellModel(10, 2, CellState::Occupied));

        EXPECT_EQ(10, board.GetCell(2, 3).ItemId);
        EXPECT_TRUE(board.GetCell(1, 3).IsEmpty());
        EXPECT_TRUE(board.GetCell(3, 3).IsEmpty());
        EXPECT_TRUE(board.GetCell(2, 2).IsEmpty());
        EXPECT_TRUE(board.GetCell(2, 4).IsEmpty());
    }

    TEST(BoardModelTests, GetCellReturnsCopy)
    {
        BoardModel board(7, 9);

        CellModel copy = board.GetCell(0, 0);
        copy.Level = 99;
        copy.State = CellState::Occupied;
        EXPECT_EQ(99, copy.Level);

        EXPECT_EQ(0, board.GetCell(0, 0).Level);
        EXPECT_TRUE(board.GetCell(0, 0).State == CellState::Empty);
    }

    TEST(BoardModelTests, IsDirtyTracksChanges)
    {
        BoardModel board(7, 9);
        EXPECT_FALSE(board.IsDirty());

        board.SetCell(1, 1, CellModel(1, 1, CellState::Occupied));
        EXPECT_TRUE(board.IsDirty());

        board.MarkClean();
        EXPECT_FALSE(board.IsDirty());

        EXPECT_TRUE(board.TrySetCell(2, 2, CellModel(2, 1, CellState::Occupied)));
        EXPECT_TRUE(board.IsDirty());
    }

    TEST(BoardModelTests, ClearEmptiesAllCellsAndMarksDirty)
    {
        BoardModel board(7, 9);
        board.SetCell(0, 0, CellModel(1, 1, CellState::Occupied));
        board.SetCell(6, 8, CellModel(2, 1, CellState::Occupied));
        board.MarkClean();

        board.Clear();

        EXPECT_TRUE(board.IsDirty());
        for (int y = 0; y < board.Height(); ++y)
        {
            for (int x = 0; x < board.Width(); ++x)
            {
                EXPECT_TRUE(board.GetCell(x, y).IsEmpty());
            }
        }
    }

    TEST(BoardModelTests, SnapshotIsDeepCopy)
    {
        BoardModel board(7, 9);
        board.SetCell(0, 0, CellModel(1, 1, CellState::Occupied));

        const BoardSnapshot snapshot = board.CreateSnapshot();
        board.SetCell(0, 0, CellModel(2, 2, CellState::Occupied));

        EXPECT_EQ(1, snapshot.GetCellModel(0, 0).ItemId);
        EXPECT_EQ(2, board.GetCell(0, 0).ItemId);
    }

    TEST(BoardModelTests, SnapshotsCompareByValue)
    {
        BoardModel board(7, 9);
        board.SetCell(1, 2, CellModel(3, 1, CellState::Occupied));

        const BoardSnapshot a = board.CreateSnapshot();
        const BoardSnapshot b = board.CreateSnapshot();

        EXPECT_TRUE(a == b);
        EXPECT_FALSE(a != b);

        board.SetCell(1, 2, CellModel(4, 1, CellState::Occupied));
        const BoardSnapshot c = board.CreateSnapshot();
        EXPECT_FALSE(a == c);
    }

    TEST(BoardModelTests, ConstructorRejectsInvalidSize)
    {
        EXPECT_THROW(BoardModel(0, 9), std::invalid_argument);
        EXPECT_THROW(BoardModel(7, 0), std::invalid_argument);
        EXPECT_THROW(BoardModel(-1, -1), std::invalid_argument);
    }

    TEST(BoardModelTests, BoardChangedEventHoldsChangedCells)
    {
        std::vector<CellChange> changes;
        changes.emplace_back(1, 2, CellModel(10, 2, CellState::Occupied));
        changes.emplace_back(1, 3, CellModel::Empty());

        const BoardChangedEvent event(std::move(changes));

        ASSERT_EQ(2u, event.ChangedCells.size());
        EXPECT_EQ(1, event.ChangedCells[0].X);
        EXPECT_EQ(2, event.ChangedCells[0].Y);
        EXPECT_EQ(10, event.ChangedCells[0].Cell.ItemId);
        EXPECT_TRUE(event.ChangedCells[1].Cell.IsEmpty());
    }
}
