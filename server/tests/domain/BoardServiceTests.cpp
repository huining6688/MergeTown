#include <gtest/gtest.h>

#include <memory>
#include <vector>

#include "BoardModel.h"
#include "BoardService.h"
#include "BoardStateMachine.h"
#include "Config.h"
#include "DeterministicRandom.h"
#include "MergeResult.h"
#include "TestSupport.h"

namespace
{
    using namespace MergeTown::Domain;
    using namespace MergeTown::Domain::Testing;

    class BoardServiceTests : public ::testing::Test
    {
    protected:
        BoardModel model{7, 9};
        FakeClock clock;
        DeterministicRandom random{42};
        BoardStateMachine state;
        ItemMap configs;
        GeneratorMap generators;
        std::unique_ptr<BoardService> service;

        void SetUp() override
        {
            configs.emplace(1, ItemConfigOf(1, 1, 2, 1));
            configs.emplace(2, ItemConfigOf(2, 2, 3, 1));
            configs.emplace(3, ItemConfigOf(3, 3, 0, 0));
            service = std::make_unique<BoardService>(model,
                                                     MakeItemLookup(configs),
                                                     BoardService::GeneratorConfigLookup{},
                                                     clock,
                                                     random,
                                                     state);
        }

        void Place(int x, int y, int itemId, int level)
        {
            model.SetCell(x, y, CellModel(itemId, level, CellState::Occupied));
        }
    };

    TEST_F(BoardServiceTests, TryMergeAdjacentSameLevelSucceeds)
    {
        Place(0, 0, 1, 1);
        Place(1, 0, 1, 1);

        MergeResult result;
        const bool success = service->TryMerge(0, 0, 1, 0, result);

        EXPECT_TRUE(success);
        EXPECT_TRUE(result.Success);
        EXPECT_EQ(2, result.ResultItemId);
        EXPECT_EQ(1, result.ResultCount);
        EXPECT_TRUE(result.Error == MergeErrorCode::None);

        EXPECT_TRUE(service->GetCell(0, 0).IsEmpty());
        EXPECT_EQ(2, service->GetCell(1, 0).ItemId);
        EXPECT_EQ(2, service->GetCell(1, 0).Level);
        EXPECT_TRUE(service->GetCell(1, 0).State == CellState::Occupied);
    }

    TEST_F(BoardServiceTests, CanMergeReturnsTrueForAdjacentSameLevel)
    {
        Place(2, 2, 1, 1);
        Place(2, 3, 1, 1);

        EXPECT_TRUE(service->CanMerge(2, 2, 2, 3));
    }

    TEST_F(BoardServiceTests, CanMergeReturnsFalseForNonAdjacent)
    {
        Place(0, 0, 1, 1);
        Place(2, 0, 1, 1);

        EXPECT_FALSE(service->CanMerge(0, 0, 2, 0));
    }

    TEST_F(BoardServiceTests, TryMergeNonAdjacentFails)
    {
        Place(0, 0, 1, 1);
        Place(2, 0, 1, 1);

        MergeResult result;
        const bool success = service->TryMerge(0, 0, 2, 0, result);

        EXPECT_FALSE(success);
        EXPECT_TRUE(result.Error == MergeErrorCode::NotAdjacent);
        EXPECT_EQ(1, service->GetCell(0, 0).ItemId);
        EXPECT_EQ(1, service->GetCell(2, 0).ItemId);
    }

    TEST_F(BoardServiceTests, TryMergeDifferentLevelFails)
    {
        Place(0, 0, 1, 1);
        Place(1, 0, 2, 2);

        MergeResult result;
        const bool success = service->TryMerge(0, 0, 1, 0, result);

        EXPECT_FALSE(success);
        EXPECT_TRUE(result.Error == MergeErrorCode::NotMergeable);
    }

    TEST_F(BoardServiceTests, TryMergeDifferentItemFails)
    {
        Place(0, 0, 1, 1);
        Place(1, 0, 2, 1);

        MergeResult result;
        const bool success = service->TryMerge(0, 0, 1, 0, result);

        EXPECT_FALSE(success);
        EXPECT_TRUE(result.Error == MergeErrorCode::NotMergeable);
    }

    TEST_F(BoardServiceTests, TryMergeEmptyCellFails)
    {
        Place(0, 0, 1, 1);

        MergeResult result;
        EXPECT_FALSE(service->TryMerge(0, 0, 1, 0, result));
        EXPECT_TRUE(result.Error == MergeErrorCode::EmptyCell);
    }

    TEST_F(BoardServiceTests, TryMergeOutOfRangeFails)
    {
        Place(0, 0, 1, 1);

        MergeResult result;
        EXPECT_FALSE(service->TryMerge(-1, 0, 0, 0, result));
        EXPECT_TRUE(result.Error == MergeErrorCode::OutOfRange);
    }

    TEST_F(BoardServiceTests, TryMergeMissingConfigFails)
    {
        Place(0, 0, 99, 1);
        Place(1, 0, 99, 1);

        MergeResult result;
        EXPECT_FALSE(service->TryMerge(0, 0, 1, 0, result));
        EXPECT_TRUE(result.Error == MergeErrorCode::ConfigMissing);
    }

    TEST_F(BoardServiceTests, TryMergeMissingResultConfigFails)
    {
        configs.erase(2);
        Place(0, 0, 1, 1);
        Place(1, 0, 1, 1);

        MergeResult result;
        EXPECT_FALSE(service->TryMerge(0, 0, 1, 0, result));
        EXPECT_TRUE(result.Error == MergeErrorCode::ResultConfigMissing);
    }

    TEST_F(BoardServiceTests, TryMergeFailureDoesNotChangeBoard)
    {
        Place(0, 0, 1, 1);
        Place(2, 0, 1, 1);
        const BoardSnapshot before = service->GetSnapshot();

        MergeResult result;
        service->TryMerge(0, 0, 2, 0, result);
        const BoardSnapshot after = service->GetSnapshot();

        EXPECT_TRUE(before == after);
    }

    TEST_F(BoardServiceTests, TryMergeRaisesEventWithTwoChanges)
    {
        Place(0, 0, 1, 1);
        Place(1, 0, 1, 1);

        std::vector<CellChange> changes;
        service->SetChangedCallback(
            [&changes](const BoardChangedEvent& event)
            {
                changes.insert(changes.end(), event.ChangedCells.begin(), event.ChangedCells.end());
            });

        MergeResult result;
        service->TryMerge(0, 0, 1, 0, result);

        ASSERT_EQ(2u, changes.size());
        EXPECT_EQ(0, changes[0].X);
        EXPECT_EQ(0, changes[0].Y);
        EXPECT_TRUE(changes[0].Cell.IsEmpty());
        EXPECT_EQ(1, changes[1].X);
        EXPECT_EQ(0, changes[1].Y);
        EXPECT_EQ(2, changes[1].Cell.ItemId);
    }

    TEST_F(BoardServiceTests, GetSnapshotReflectsMergeResult)
    {
        Place(3, 4, 1, 1);
        Place(3, 5, 1, 1);

        MergeResult result;
        service->TryMerge(3, 4, 3, 5, result);
        const BoardSnapshot snapshot = service->GetSnapshot();

        EXPECT_TRUE(snapshot.GetCellModel(3, 4).IsEmpty());
        EXPECT_EQ(2, snapshot.GetCellModel(3, 5).ItemId);
    }
}
