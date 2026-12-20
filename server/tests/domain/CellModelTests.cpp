#include <gtest/gtest.h>

#include "CellModel.h"

namespace
{
    using namespace MergeTown::Domain;

    TEST(CellModelTests, DefaultCellIsEmpty)
    {
        const CellModel cell;
        EXPECT_EQ(0, cell.ItemId);
        EXPECT_EQ(0, cell.Level);
        EXPECT_TRUE(cell.State == CellState::Empty);
        EXPECT_DOUBLE_EQ(0.0, cell.GeneratorReadyAt);
        EXPECT_TRUE(cell.IsEmpty());
    }

    TEST(CellModelTests, EmptyFactoryReturnsDefaultCell)
    {
        const CellModel cell = CellModel::Empty();
        EXPECT_TRUE(cell == CellModel());
        EXPECT_TRUE(cell.IsEmpty());
    }

    TEST(CellModelTests, ConstructorRoundTripsAllFields)
    {
        const CellModel cell(1001, 3, CellState::Occupied, 12.5);
        EXPECT_EQ(1001, cell.ItemId);
        EXPECT_EQ(3, cell.Level);
        EXPECT_TRUE(cell.State == CellState::Occupied);
        EXPECT_DOUBLE_EQ(12.5, cell.GeneratorReadyAt);
        EXPECT_FALSE(cell.IsEmpty());
    }

    TEST(CellModelTests, NonEmptyStatesAreNotReportedAsEmpty)
    {
        EXPECT_FALSE(CellModel(1, 1, CellState::Occupied).IsEmpty());
        EXPECT_FALSE(CellModel(0, 0, CellState::Locked).IsEmpty());
        EXPECT_FALSE(CellModel(100, 0, CellState::Generator).IsEmpty());
    }

    TEST(CellModelTests, StateIntegerValuesMatchCSharp)
    {
        EXPECT_EQ(0, static_cast<int>(CellState::Empty));
        EXPECT_EQ(1, static_cast<int>(CellState::Occupied));
        EXPECT_EQ(2, static_cast<int>(CellState::Locked));
        EXPECT_EQ(3, static_cast<int>(CellState::Generator));
    }

    TEST(CellModelTests, EqualityComparesAllFourFields)
    {
        const CellModel base(1, 2, CellState::Occupied, 3.5);
        EXPECT_TRUE(base == CellModel(1, 2, CellState::Occupied, 3.5));
        EXPECT_TRUE(base != CellModel(2, 2, CellState::Occupied, 3.5));
        EXPECT_TRUE(base != CellModel(1, 3, CellState::Occupied, 3.5));
        EXPECT_TRUE(base != CellModel(1, 2, CellState::Locked, 3.5));
        EXPECT_TRUE(base != CellModel(1, 2, CellState::Occupied, 4.5));
    }
}
