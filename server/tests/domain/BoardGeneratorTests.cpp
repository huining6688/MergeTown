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

    class BoardGeneratorTests : public ::testing::Test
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

            model.SetCell(3, 3, CellModel(100, 0, CellState::Generator));
        }
    };

    TEST_F(BoardGeneratorTests, SpawnWhenReadyCreatesItemAndStartsCooldown)
    {
        EXPECT_TRUE(service->TrySpawnFromGenerator(3, 3));
        EXPECT_DOUBLE_EQ(5.0, service->GetCell(3, 3).GeneratorReadyAt);

        int spawnedCount = 0;
        for (int y = 0; y < model.Height(); ++y)
        {
            for (int x = 0; x < model.Width(); ++x)
            {
                if (x == 3 && y == 3)
                {
                    continue;
                }
                if (!service->GetCell(x, y).IsEmpty())
                {
                    ++spawnedCount;
                }
            }
        }
        EXPECT_EQ(1, spawnedCount);
    }

    TEST_F(BoardGeneratorTests, SpawnRespectsChargesAndCooldown)
    {
        EXPECT_TRUE(service->TrySpawnFromGenerator(3, 3));
        EXPECT_TRUE(service->TrySpawnFromGenerator(3, 3));
        EXPECT_FALSE(service->TrySpawnFromGenerator(3, 3));

        clock.Value = 5.0;
        EXPECT_TRUE(service->TrySpawnFromGenerator(3, 3));
    }

    TEST_F(BoardGeneratorTests, SpawnFailsWhenNoEmptyNeighbor)
    {
        model.SetCell(4, 3, CellModel(1, 1, CellState::Occupied));
        model.SetCell(3, 4, CellModel(1, 1, CellState::Occupied));
        model.SetCell(2, 3, CellModel(1, 1, CellState::Occupied));
        model.SetCell(3, 2, CellModel(1, 1, CellState::Occupied));

        EXPECT_FALSE(service->TrySpawnFromGenerator(3, 3));
    }

    TEST_F(BoardGeneratorTests, SpawnFailsWhenCellIsNotGenerator)
    {
        model.SetCell(0, 0, CellModel(1, 1, CellState::Occupied));

        EXPECT_FALSE(service->TrySpawnFromGenerator(0, 0));
    }

    TEST_F(BoardGeneratorTests, SpawnFailsWhenGeneratorConfigMissing)
    {
        generators.clear();

        EXPECT_FALSE(service->TrySpawnFromGenerator(3, 3));
    }

    TEST_F(BoardGeneratorTests, SpawnFailsWhenItemConfigMissing)
    {
        items.clear();

        const BoardSnapshot before = service->GetSnapshot();
        EXPECT_FALSE(service->TrySpawnFromGenerator(3, 3));
        EXPECT_TRUE(before == service->GetSnapshot());
    }

    TEST_F(BoardGeneratorTests, SpawnRaisesEventWithTwoChanges)
    {
        std::vector<CellChange> changes;
        service->SetChangedCallback(
            [&changes](const BoardChangedEvent& event)
            {
                changes.insert(changes.end(), event.ChangedCells.begin(), event.ChangedCells.end());
            });

        service->TrySpawnFromGenerator(3, 3);

        ASSERT_EQ(2u, changes.size());
        EXPECT_EQ(3, changes[0].X);
        EXPECT_EQ(3, changes[0].Y);
        EXPECT_TRUE(changes[0].Cell.State == CellState::Generator);
    }

    TEST_F(BoardGeneratorTests, SameSeedProducesSameBoard)
    {
        BoardModel modelA(7, 9);
        BoardModel modelB(7, 9);
        modelA.SetCell(3, 3, CellModel(100, 0, CellState::Generator));
        modelB.SetCell(3, 3, CellModel(100, 0, CellState::Generator));

        FakeClock clockA;
        FakeClock clockB;
        DeterministicRandom randomA(42);
        DeterministicRandom randomB(42);
        BoardStateMachine stateA;
        BoardStateMachine stateB;

        BoardService a(modelA,
                       MakeItemLookup(items),
                       MakeGeneratorLookup(generators),
                       clockA,
                       randomA,
                       stateA);
        BoardService b(modelB,
                       MakeItemLookup(items),
                       MakeGeneratorLookup(generators),
                       clockB,
                       randomB,
                       stateB);

        a.TrySpawnFromGenerator(3, 3);
        b.TrySpawnFromGenerator(3, 3);

        EXPECT_TRUE(a.GetSnapshot() == b.GetSnapshot());
    }
}
