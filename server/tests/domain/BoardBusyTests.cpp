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

    class BoardBusyTests : public ::testing::Test
    {
    protected:
        BoardModel model{7, 9};
        BoardStateMachine state;
        FakeClock clock;
        DeterministicRandom random{42};
        ItemMap items;
        GeneratorMap generators;
        std::unique_ptr<BoardService> service;

        void SetUp() override
        {
            items.emplace(1, ItemConfigOf(1, 1, 2, 1));
            items.emplace(2, ItemConfigOf(2, 2, 0, 1));
            generators.emplace(100, GeneratorConfigOf(100, {1, 2}, {1, 1}, 5.0, 2));

            service = std::make_unique<BoardService>(model,
                                                     MakeItemLookup(items),
                                                     MakeGeneratorLookup(generators),
                                                     clock,
                                                     random,
                                                     state);
        }

        void Place(int x, int y, int id, int level)
        {
            model.SetCell(x, y, CellModel(id, level, CellState::Occupied));
        }
    };

    TEST_F(BoardBusyTests, TryMergeWhileResolvingReturnsBusyAndDoesNotChangeBoard)
    {
        Place(0, 0, 1, 1);
        Place(1, 0, 1, 1);
        state.EnterResolving();
        const BoardSnapshot before = service->GetSnapshot();

        MergeResult result;
        const bool success = service->TryMerge(0, 0, 1, 0, result);

        EXPECT_FALSE(success);
        EXPECT_TRUE(result.Error == MergeErrorCode::Busy);
        EXPECT_TRUE(before == service->GetSnapshot());
    }

    TEST_F(BoardBusyTests, TrySpawnWhileResolvingReturnsFalseAndDoesNotChangeBoard)
    {
        model.SetCell(3, 3, CellModel(100, 0, CellState::Generator));
        state.EnterResolving();
        const BoardSnapshot before = service->GetSnapshot();

        EXPECT_FALSE(service->TrySpawnFromGenerator(3, 3));
        EXPECT_TRUE(before == service->GetSnapshot());
    }

    TEST_F(BoardBusyTests, SuccessfulMergeEntersResolving)
    {
        Place(0, 0, 1, 1);
        Place(1, 0, 1, 1);

        MergeResult result;
        ASSERT_TRUE(service->TryMerge(0, 0, 1, 0, result));

        EXPECT_TRUE(state.State() == BoardStateId::Resolving);
        EXPECT_FALSE(service->CanMerge(0, 0, 1, 0));
    }

    TEST_F(BoardBusyTests, CompleteResolveRefillAllowsMergeAgain)
    {
        Place(0, 0, 1, 1);
        Place(1, 0, 1, 1);
        MergeResult result;
        ASSERT_TRUE(service->TryMerge(0, 0, 1, 0, result));

        state.CompleteResolve();
        state.CompleteRefill();

        Place(2, 0, 1, 1);
        Place(3, 0, 1, 1);
        EXPECT_TRUE(service->TryMerge(2, 0, 3, 0, result));
    }

    TEST_F(BoardBusyTests, PointerDownThenUpReturnsToIdle)
    {
        state.OnPointerDown(0, 0);
        EXPECT_TRUE(state.State() == BoardStateId::Dragging);

        state.OnPointerUp(0, 0);
        EXPECT_TRUE(state.State() == BoardStateId::Idle);
    }

    TEST_F(BoardBusyTests, FailedMergeDoesNotEnterResolving)
    {
        Place(0, 0, 1, 1);
        Place(2, 0, 1, 1);

        MergeResult result;
        EXPECT_FALSE(service->TryMerge(0, 0, 2, 0, result));

        EXPECT_TRUE(state.State() == BoardStateId::Idle);
    }
}
