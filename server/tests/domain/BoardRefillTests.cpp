#include <gtest/gtest.h>

#include <memory>
#include <vector>

#include "BoardModel.h"
#include "BoardService.h"
#include "BoardStateMachine.h"
#include "Config.h"
#include "DeterministicRandom.h"
#include "TestSupport.h"

namespace
{
    using namespace MergeTown::Domain;
    using namespace MergeTown::Domain::Testing;

    class BoardRefillTests : public ::testing::Test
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
            items.emplace(2, ItemConfigOf(2, 2, 0, 1));
            refill = RefillConfigOf({1, 2});
            service = std::make_unique<BoardService>(model,
                                                     MakeItemLookup(items),
                                                     BoardService::GeneratorConfigLookup{},
                                                     clock,
                                                     random,
                                                     state,
                                                     &refill);
        }

        void EnterRefilling()
        {
            state.EnterResolving();
            state.CompleteResolve();
        }
    };

    TEST_F(BoardRefillTests, RefillFillsAllEmptyCells)
    {
        EnterRefilling();

        int filled = 0;
        const bool ok = service->TryRefill(filled);

        EXPECT_TRUE(ok);
        EXPECT_EQ(63, filled);
        EXPECT_TRUE(state.State() == BoardStateId::Idle);
        for (int y = 0; y < model.Height(); ++y)
        {
            for (int x = 0; x < model.Width(); ++x)
            {
                EXPECT_FALSE(service->GetCell(x, y).IsEmpty());
            }
        }
    }

    TEST_F(BoardRefillTests, RefillOnlyFillsEmptyCells)
    {
        model.SetCell(0, 0, CellModel(1, 1, CellState::Occupied));
        model.SetCell(1, 0, CellModel(0, 0, CellState::Locked));
        model.SetCell(2, 0, CellModel(100, 0, CellState::Generator));
        EnterRefilling();

        int filled = 0;
        const bool ok = service->TryRefill(filled);

        EXPECT_TRUE(ok);
        EXPECT_EQ(60, filled);
        EXPECT_TRUE(service->GetCell(0, 0).State == CellState::Occupied);
        EXPECT_TRUE(service->GetCell(1, 0).State == CellState::Locked);
        EXPECT_TRUE(service->GetCell(2, 0).State == CellState::Generator);
    }

    TEST_F(BoardRefillTests, RefillFullBoardCompletesWithZeroFilled)
    {
        for (int y = 0; y < model.Height(); ++y)
        {
            for (int x = 0; x < model.Width(); ++x)
            {
                model.SetCell(x, y, CellModel(1, 1, CellState::Occupied));
            }
        }
        EnterRefilling();

        int filled = -1;
        const bool ok = service->TryRefill(filled);

        EXPECT_TRUE(ok);
        EXPECT_EQ(0, filled);
        EXPECT_TRUE(state.State() == BoardStateId::Idle);
    }

    TEST_F(BoardRefillTests, RefillOutsideRefillingReturnsFalse)
    {
        const BoardSnapshot before = service->GetSnapshot();

        int filled = -1;
        const bool ok = service->TryRefill(filled);

        EXPECT_FALSE(ok);
        EXPECT_EQ(0, filled);
        EXPECT_TRUE(state.State() == BoardStateId::Idle);
        EXPECT_TRUE(before == service->GetSnapshot());
    }

    TEST_F(BoardRefillTests, RefillOrderIsTopToBottom)
    {
        std::vector<CellChange> changes;
        service->SetChangedCallback(
            [&changes](const BoardChangedEvent& event)
            {
                changes.insert(changes.end(), event.ChangedCells.begin(), event.ChangedCells.end());
            });
        EnterRefilling();

        int filled = 0;
        service->TryRefill(filled);

        EXPECT_EQ(63, filled);
        ASSERT_EQ(63u, changes.size());
        EXPECT_EQ(0, changes[0].X);
        EXPECT_EQ(0, changes[0].Y);
        EXPECT_EQ(6, changes[62].X);
        EXPECT_EQ(8, changes[62].Y);
    }

    TEST_F(BoardRefillTests, RefillUsesConfiguredItemIds)
    {
        RefillConfig oneConfig = RefillConfigOf({1});
        BoardService oneItemService(model,
                                    MakeItemLookup(items),
                                    BoardService::GeneratorConfigLookup{},
                                    clock,
                                    random,
                                    state,
                                    &oneConfig);
        EnterRefilling();

        int filled = 0;
        ASSERT_TRUE(oneItemService.TryRefill(filled));
        EXPECT_EQ(63, filled);

        for (int y = 0; y < model.Height(); ++y)
        {
            for (int x = 0; x < model.Width(); ++x)
            {
                EXPECT_EQ(1, oneItemService.GetCell(x, y).ItemId);
            }
        }
    }

    TEST_F(BoardRefillTests, RefillInvalidConfigDoesNotChangeBoard)
    {
        RefillConfig emptyConfig;
        BoardService emptyConfigService(model,
                                        MakeItemLookup(items),
                                        BoardService::GeneratorConfigLookup{},
                                        clock,
                                        random,
                                        state,
                                        &emptyConfig);
        EnterRefilling();
        const BoardSnapshot before = service->GetSnapshot();

        int filled = -1;
        const bool ok = emptyConfigService.TryRefill(filled);

        EXPECT_FALSE(ok);
        EXPECT_EQ(0, filled);
        EXPECT_TRUE(state.State() == BoardStateId::Refilling);
        EXPECT_TRUE(before == service->GetSnapshot());
    }

    TEST_F(BoardRefillTests, MergeThenRefillCompletesFlow)
    {
        model.SetCell(0, 0, CellModel(1, 1, CellState::Occupied));
        model.SetCell(1, 0, CellModel(1, 1, CellState::Occupied));

        MergeResult mergeResult;
        ASSERT_TRUE(service->TryMerge(0, 0, 1, 0, mergeResult));
        EXPECT_TRUE(state.State() == BoardStateId::Resolving);

        state.CompleteResolve();
        EXPECT_TRUE(state.State() == BoardStateId::Refilling);

        int filled = 0;
        ASSERT_TRUE(service->TryRefill(filled));

        EXPECT_GT(filled, 0);
        EXPECT_TRUE(state.State() == BoardStateId::Idle);
        EXPECT_FALSE(service->GetCell(0, 0).IsEmpty());
        EXPECT_EQ(2, service->GetCell(1, 0).ItemId);
    }
}
