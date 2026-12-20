#include <gtest/gtest.h>

#include <stdexcept>
#include <vector>

#include "BoardSnapshot.h"

namespace
{
    using namespace MergeTown::Domain;

    std::vector<CellModel> EmptyCells(int count)
    {
        return std::vector<CellModel>(static_cast<std::size_t>(count));
    }

    TEST(BoardSnapshotTests, StoresDimensionsAndCells)
    {
        std::vector<CellModel> cells = EmptyCells(63);
        cells[5] = CellModel(7, 2, CellState::Occupied, 3.0);

        const BoardSnapshot snapshot(7, 9, cells);

        EXPECT_EQ(7, snapshot.Width());
        EXPECT_EQ(9, snapshot.Height());
        EXPECT_EQ(63, snapshot.CellCount());
        EXPECT_EQ(7, snapshot.GetCellModel(5, 0).ItemId);
        EXPECT_TRUE(snapshot.IsValid(6, 8));
        EXPECT_FALSE(snapshot.IsValid(7, 8));
        EXPECT_EQ(5, snapshot.IndexOf(5, 0));
    }

    TEST(BoardSnapshotTests, OutOfRangeReadThrowsOrReturnsFalse)
    {
        const BoardSnapshot snapshot(2, 2, EmptyCells(4));

        EXPECT_THROW((void)snapshot.GetCellModel(2, 0), std::out_of_range);
        EXPECT_THROW((void)snapshot.GetCellModel(0, -1), std::out_of_range);

        CellModel cell(1, 1, CellState::Occupied);
        EXPECT_FALSE(snapshot.TryGetCellModel(2, 2, cell));
        EXPECT_TRUE(cell == CellModel());
    }

    TEST(BoardSnapshotTests, EqualityComparesWidthHeightAndCells)
    {
        std::vector<CellModel> a = EmptyCells(4);
        a[1] = CellModel(1, 1, CellState::Occupied);
        std::vector<CellModel> b = a;

        const BoardSnapshot first(2, 2, a);
        const BoardSnapshot second(2, 2, b);
        EXPECT_TRUE(first == second);

        b[1] = CellModel(2, 1, CellState::Occupied);
        const BoardSnapshot third(2, 2, b);
        EXPECT_FALSE(first == third);

        const BoardSnapshot differentSize(1, 4, EmptyCells(4));
        EXPECT_FALSE(first == differentSize);
    }

    TEST(BoardSnapshotTests, ConstructorRejectsInvalidArguments)
    {
        EXPECT_THROW(BoardSnapshot(0, 2, EmptyCells(0)), std::invalid_argument);
        EXPECT_THROW(BoardSnapshot(2, 0, EmptyCells(0)), std::invalid_argument);
        EXPECT_THROW(BoardSnapshot(2, 2, EmptyCells(3)), std::invalid_argument);
    }
}
