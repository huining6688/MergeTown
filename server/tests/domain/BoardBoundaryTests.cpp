#include <gtest/gtest.h>

#include <memory>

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

    class BoardBoundaryTests : public ::testing::Test
    {
    protected:
        BoardModel model{7, 9};
        BoardStateMachine state;
        FakeClock clock;
        DeterministicRandom random{42};
        ItemMap items;
        RefillConfig refill;
        std::unique_ptr<BoardService> service;

        void SetUp() override
        {
            items.emplace(1, ItemConfigOf(1, 1, 2, 1));
            items.emplace(2, ItemConfigOf(2, 2, 0, 0));
            refill = RefillConfigOf({1});
            service = std::make_unique<BoardService>(model,
                                                     MakeItemLookup(items),
                                                     BoardService::GeneratorConfigLookup{},
                                                     clock,
                                                     random,
                                                     state,
                                                     &refill);
        }
    };

    TEST_F(BoardBoundaryTests, LockedSourceCannotMerge)
    {
        model.SetCell(0, 0, CellModel(0, 0, CellState::Locked));
        model.SetCell(1, 0, CellModel(1, 1, CellState::Occupied));

        EXPECT_FALSE(service->CanMerge(0, 0, 1, 0));
        MergeResult result;
        EXPECT_FALSE(service->TryMerge(0, 0, 1, 0, result));
        EXPECT_TRUE(result.Error == MergeErrorCode::LockedCell);
        EXPECT_TRUE(service->GetCell(0, 0).State == CellState::Locked);
    }

    TEST_F(BoardBoundaryTests, LockedTargetCannotMerge)
    {
        model.SetCell(0, 0, CellModel(1, 1, CellState::Occupied));
        model.SetCell(1, 0, CellModel(0, 0, CellState::Locked));

        MergeResult result;
        EXPECT_FALSE(service->TryMerge(0, 0, 1, 0, result));
        EXPECT_TRUE(result.Error == MergeErrorCode::LockedCell);
        EXPECT_TRUE(service->GetCell(1, 0).State == CellState::Locked);
    }

    TEST_F(BoardBoundaryTests, OutOfRangeCannotMerge)
    {
        model.SetCell(0, 0, CellModel(1, 1, CellState::Occupied));
        const BoardSnapshot before = service->GetSnapshot();

        MergeResult result;
        EXPECT_FALSE(service->TryMerge(-1, 0, 0, 0, result));
        EXPECT_TRUE(result.Error == MergeErrorCode::OutOfRange);
        EXPECT_TRUE(before == service->GetSnapshot());
    }

    TEST_F(BoardBoundaryTests, FullBoardRefillFillsNothing)
    {
        for (int y = 0; y < model.Height(); ++y)
        {
            for (int x = 0; x < model.Width(); ++x)
            {
                model.SetCell(x, y, CellModel(1, 1, CellState::Occupied));
            }
        }
        state.EnterResolving();
        state.CompleteResolve();
        const BoardSnapshot before = service->GetSnapshot();

        int filled = -1;
        ASSERT_TRUE(service->TryRefill(filled));

        EXPECT_EQ(0, filled);
        EXPECT_TRUE(state.State() == BoardStateId::Idle);
        EXPECT_TRUE(before == service->GetSnapshot());
    }
}
