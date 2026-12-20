#include <gtest/gtest.h>

#include <string>
#include <utility>
#include <vector>

#include "BoardModel.h"
#include "BoardService.h"
#include "BoardStateMachine.h"
#include "Config.h"
#include "DeterministicRandom.h"
#include "MergeResult.h"
#include "Replay.h"
#include "TestSupport.h"

namespace
{
    using namespace MergeTown::Domain;
    using namespace MergeTown::Domain::Testing;

    ItemMap Items()
    {
        ItemMap items;
        items.emplace(1, ItemConfigOf(1, 1, 2, 1));
        items.emplace(2, ItemConfigOf(2, 2, 0, 0));
        return items;
    }

    GeneratorMap Generators()
    {
        GeneratorMap generators;
        generators.emplace(100, GeneratorConfigOf(100, {1}, {1}, 5.0, 2));
        return generators;
    }

    RefillConfig Refill(std::vector<int> itemIds)
    {
        return RefillConfigOf(std::move(itemIds));
    }

    ReplayResult Play(const BoardReplay& replay,
                      const ItemMap& items,
                      const GeneratorMap* generators = nullptr,
                      const RefillConfig* refill = nullptr)
    {
        BoardService::GeneratorConfigLookup generatorLookup;
        if (generators != nullptr)
        {
            generatorLookup = MakeGeneratorLookup(*generators);
        }
        return ReplayPlayer().Play(replay, MakeItemLookup(items), generatorLookup, refill);
    }

    void Place(BoardModel& model, int x, int y, int itemId, int level)
    {
        model.SetCell(x, y, CellModel(itemId, level, CellState::Occupied));
    }

    TEST(ReplayTests, ReplayFiftyCommandsReproduceFinalSnapshot)
    {
        BoardModel model(7, 9);
        for (int y = 0; y < model.Height(); ++y)
        {
            for (int x = 0; x < model.Width(); ++x)
            {
                Place(model, x, y, 1, 1);
            }
        }

        const ItemMap items = Items();
        RefillConfig refill = Refill({1});
        BoardStateMachine stateMachine;
        FakeClock clock;
        DeterministicRandom random(12345);
        BoardService service(model,
                             MakeItemLookup(items),
                             BoardService::GeneratorConfigLookup{},
                             clock,
                             random,
                             stateMachine,
                             &refill);
        const BoardSnapshot initial = service.GetSnapshot();
        ReplayRecorder recorder(12345, initial);

        struct MergePair
        {
            int FromX;
            int FromY;
            int ToX;
            int ToY;
        };

        std::vector<MergePair> pairs;
        for (int y = 0; y < 8; ++y)
        {
            for (int x = 0; x < 6; x += 2)
            {
                pairs.push_back({x, y, x + 1, y});
            }
        }
        pairs.push_back({0, 8, 1, 8});
        ASSERT_EQ(25u, pairs.size());

        int frame = 0;
        for (const MergePair& pair : pairs)
        {
            MergeResult mergeResult;
            ASSERT_TRUE(service.TryMerge(pair.FromX, pair.FromY, pair.ToX, pair.ToY, mergeResult))
                << MergeErrorCodeName(mergeResult.Error);
            recorder.RecordMerge(pair.FromX, pair.FromY, pair.ToX, pair.ToY, frame++);

            stateMachine.CompleteResolve();
            int filled = 0;
            ASSERT_TRUE(service.TryRefill(filled));
            ASSERT_EQ(1, filled);
            recorder.RecordRefill(frame++);
        }

        ASSERT_EQ(50, recorder.Count());
        const BoardSnapshot liveFinal = service.GetSnapshot();

        const ReplayResult result = Play(recorder.Build(), items, nullptr, &refill);

        EXPECT_TRUE(result.IsSuccess()) << result.Error();
        EXPECT_EQ(50, result.AppliedCount());
        EXPECT_TRUE(liveFinal == result.FinalSnapShot());
        EXPECT_FALSE(initial == liveFinal);
    }

    TEST(ReplayTests, ReplaySpawnReproducesGeneratorCooldown)
    {
        BoardModel model(7, 9);
        model.SetCell(3, 3, CellModel(100, 0, CellState::Generator));

        const ItemMap items = Items();
        const GeneratorMap generators = Generators();
        FakeClock clock;
        DeterministicRandom random(7);
        BoardStateMachine stateMachine;
        BoardService service(model,
                             MakeItemLookup(items),
                             MakeGeneratorLookup(generators),
                             clock,
                             random,
                             stateMachine);
        ReplayRecorder recorder(7, service.GetSnapshot());

        clock.Value = 0.0;
        ASSERT_TRUE(service.TrySpawnFromGenerator(3, 3));
        recorder.RecordSpawn(3, 3, 0, clock.Value);

        clock.Value = 1.0;
        ASSERT_TRUE(service.TrySpawnFromGenerator(3, 3));
        recorder.RecordSpawn(3, 3, 1, clock.Value);

        clock.Value = 5.0;
        ASSERT_TRUE(service.TrySpawnFromGenerator(3, 3));
        recorder.RecordSpawn(3, 3, 2, clock.Value);

        clock.Value = 6.0;
        EXPECT_FALSE(service.TrySpawnFromGenerator(3, 3));
        EXPECT_EQ(3, recorder.Count());

        const BoardSnapshot liveFinal = service.GetSnapshot();
        const ReplayResult result = Play(recorder.Build(), items, &generators);

        EXPECT_TRUE(result.IsSuccess()) << result.Error();
        EXPECT_EQ(3, result.AppliedCount());
        EXPECT_TRUE(liveFinal == result.FinalSnapShot());
        EXPECT_NEAR(10.0, result.FinalSnapShot().GetCellModel(3, 3).GeneratorReadyAt, 1e-9);
    }

    TEST(ReplayTests, ReplayReportsFirstIllegalCommand)
    {
        BoardModel model(7, 9);
        Place(model, 0, 0, 1, 1);
        Place(model, 1, 0, 1, 1);
        const ItemMap items = Items();

        ReplayRecorder recorder(42, model.CreateSnapshot());
        recorder.RecordMerge(0, 0, 1, 0, 0);
        recorder.RecordMerge(0, 0, 1, 0, 1);

        const ReplayResult result = Play(recorder.Build(), items);

        EXPECT_FALSE(result.IsSuccess());
        EXPECT_EQ(1, result.AppliedCount());
        EXPECT_EQ(1, result.FailureIndex());
        EXPECT_NE(std::string::npos, result.Error().find("Busy")) << result.Error();
        EXPECT_TRUE(result.FinalSnapShot().GetCellModel(0, 0).IsEmpty());
        EXPECT_EQ(2, result.FinalSnapShot().GetCellModel(1, 0).ItemId);
    }

    TEST(ReplayTests, EmptyReplayRestoresInitialBoard)
    {
        BoardModel model(7, 9);
        model.SetCell(0, 0, CellModel(0, 0, CellState::Locked));
        Place(model, 1, 0, 2, 2);
        model.SetCell(3, 3, CellModel(100, 0, CellState::Generator));
        const BoardSnapshot initial = model.CreateSnapshot();

        ReplayRecorder recorder(5, initial);
        const ReplayResult result = Play(recorder.Build(), Items());

        EXPECT_TRUE(result.IsSuccess()) << result.Error();
        EXPECT_EQ(0, result.AppliedCount());
        EXPECT_TRUE(initial == result.FinalSnapShot());
        EXPECT_TRUE(result.FinalSnapShot().GetCellModel(0, 0).State == CellState::Locked);
        EXPECT_TRUE(result.FinalSnapShot().GetCellModel(3, 3).State == CellState::Generator);
    }

    TEST(ReplayTests, SameReplayPlayedTwiceProducesIdenticalSnapshot)
    {
        BoardModel model(7, 9);
        Place(model, 0, 0, 1, 1);
        Place(model, 1, 0, 1, 1);

        const ItemMap items = Items();
        RefillConfig refill = Refill({1, 2});
        BoardStateMachine stateMachine;
        FakeClock clock;
        DeterministicRandom random(77);
        BoardService service(model,
                             MakeItemLookup(items),
                             BoardService::GeneratorConfigLookup{},
                             clock,
                             random,
                             stateMachine,
                             &refill);
        ReplayRecorder recorder(77, service.GetSnapshot());

        MergeResult mergeResult;
        ASSERT_TRUE(service.TryMerge(0, 0, 1, 0, mergeResult));
        recorder.RecordMerge(0, 0, 1, 0, 0);

        stateMachine.CompleteResolve();
        int filled = 0;
        ASSERT_TRUE(service.TryRefill(filled));
        recorder.RecordRefill(1);
        EXPECT_EQ(62, filled);

        const BoardSnapshot liveFinal = service.GetSnapshot();
        const BoardReplay replay = recorder.Build();

        const ReplayResult first = Play(replay, items, nullptr, &refill);
        const ReplayResult second = Play(replay, items, nullptr, &refill);

        EXPECT_TRUE(first.IsSuccess()) << first.Error();
        EXPECT_TRUE(second.IsSuccess()) << second.Error();
        EXPECT_TRUE(liveFinal == first.FinalSnapShot());
        EXPECT_TRUE(first.FinalSnapShot() == second.FinalSnapShot());
    }

    TEST(ReplayTests, RecorderBuildIsIsolatedFromLaterRecords)
    {
        BoardModel model(7, 9);
        ReplayRecorder recorder(1, model.CreateSnapshot());
        recorder.RecordMerge(0, 0, 1, 0, 0).RecordRefill(1);

        const BoardReplay first = recorder.Build();
        recorder.RecordSpawn(3, 3, 2, 0.0);
        const BoardReplay second = recorder.Build();

        EXPECT_EQ(2, first.Count());
        EXPECT_EQ(2u, first.Entries().size());
        EXPECT_EQ(3, second.Count());
        EXPECT_TRUE(second.Entries()[2].Command.Kind == BoardCommandKind::Spawn);
    }

    TEST(ReplayTests, MergeWithoutRefillReplaysToSameSnapshot)
    {
        BoardModel model(7, 9);
        Place(model, 0, 0, 1, 1);
        Place(model, 1, 0, 1, 1);
        const ItemMap items = Items();
        BoardStateMachine stateMachine;
        FakeClock clock;
        DeterministicRandom random(42);
        BoardService service(model,
                             MakeItemLookup(items),
                             BoardService::GeneratorConfigLookup{},
                             clock,
                             random,
                             stateMachine);
        ReplayRecorder recorder(42, service.GetSnapshot());

        MergeResult mergeResult;
        ASSERT_TRUE(service.TryMerge(0, 0, 1, 0, mergeResult));
        recorder.RecordMerge(0, 0, 1, 0, 0);

        const BoardSnapshot liveFinal = service.GetSnapshot();
        const ReplayResult result = Play(recorder.Build(), items);

        EXPECT_TRUE(result.IsSuccess()) << result.Error();
        EXPECT_EQ(1, result.AppliedCount());
        EXPECT_TRUE(liveFinal == result.FinalSnapShot());
        EXPECT_TRUE(result.FinalSnapShot().GetCellModel(0, 0).IsEmpty());
        EXPECT_EQ(2, result.FinalSnapShot().GetCellModel(1, 0).ItemId);
    }

    TEST(ReplayTests, ReplayWithoutRefillConfigFailsAtRefillEntry)
    {
        BoardModel model(7, 9);
        Place(model, 0, 0, 1, 1);
        Place(model, 1, 0, 1, 1);
        const ItemMap items = Items();
        RefillConfig refill = Refill({1});
        BoardStateMachine stateMachine;
        FakeClock clock;
        DeterministicRandom random(42);
        BoardService service(model,
                             MakeItemLookup(items),
                             BoardService::GeneratorConfigLookup{},
                             clock,
                             random,
                             stateMachine,
                             &refill);
        ReplayRecorder recorder(42, service.GetSnapshot());

        MergeResult mergeResult;
        ASSERT_TRUE(service.TryMerge(0, 0, 1, 0, mergeResult));
        recorder.RecordMerge(0, 0, 1, 0, 0);

        stateMachine.CompleteResolve();
        int filled = 0;
        ASSERT_TRUE(service.TryRefill(filled));
        recorder.RecordRefill(1);

        const ReplayResult result = Play(recorder.Build(), items);

        EXPECT_FALSE(result.IsSuccess());
        EXPECT_EQ(1, result.AppliedCount());
        EXPECT_EQ(1, result.FailureIndex());
        EXPECT_NE(std::string::npos, result.Error().find("Refill")) << result.Error();
    }

    TEST(ReplayTests, ReplayCapturesSeedInitialBoardAndEntries)
    {
        BoardModel model(7, 9);
        Place(model, 0, 0, 1, 1);
        const BoardSnapshot initial = model.CreateSnapshot();
        ReplayRecorder recorder(2024, initial);

        recorder.RecordMerge(0, 0, 1, 0, 7).RecordSpawn(3, 3, 8, 12.5).RecordRefill(9);
        const BoardReplay replay = recorder.Build();

        EXPECT_EQ(2024, replay.Seed());
        EXPECT_EQ(7, replay.Width());
        EXPECT_EQ(9, replay.Height());
        EXPECT_TRUE(replay.InitialBoard() == initial);
        EXPECT_EQ(3, replay.Count());

        const std::vector<BoardCommandEntry>& entries = replay.Entries();
        const BoardCommandEntry& merge = entries[0];
        EXPECT_TRUE(merge.Command.Kind == BoardCommandKind::Merge);
        EXPECT_EQ(0, merge.Command.FromX);
        EXPECT_EQ(0, merge.Command.FromY);
        EXPECT_EQ(1, merge.Command.ToX);
        EXPECT_EQ(0, merge.Command.ToY);
        EXPECT_EQ(7, merge.Frame);
        EXPECT_DOUBLE_EQ(0.0, merge.ClockTime);

        const BoardCommandEntry& spawn = entries[1];
        EXPECT_TRUE(spawn.Command.Kind == BoardCommandKind::Spawn);
        EXPECT_EQ(3, spawn.Command.FromX);
        EXPECT_EQ(3, spawn.Command.FromY);
        EXPECT_EQ(8, spawn.Frame);
        EXPECT_DOUBLE_EQ(12.5, spawn.ClockTime);

        const BoardCommandEntry& refillEntry = entries[2];
        EXPECT_TRUE(refillEntry.Command.Kind == BoardCommandKind::Refill);
        EXPECT_EQ(9, refillEntry.Frame);
    }
}
