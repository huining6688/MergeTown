#include <array>
#include <cstdint>
#include <iomanip>
#include <iostream>
#include <vector>

#include "BoardModel.h"
#include "BoardService.h"
#include "BoardStateMachine.h"
#include "Config.h"
#include "DeterministicRandom.h"
#include "MergeResult.h"
#include "Replay.h"
#include "SystemClock.h"

using namespace MergeTown::Domain;

namespace
{
    constexpr int kWidth = 7;
    constexpr int kHeight = 9;
    constexpr int kSeed = 12345;

    struct MergePair
    {
        int FromX;
        int FromY;
        int ToX;
        int ToY;
    };

    std::uint64_t Fnv1a(std::uint64_t hash, std::uint64_t value)
    {
        hash ^= value;
        hash *= 0x100000001B3ULL;
        return hash;
    }

    std::uint64_t HashSnapshot(const BoardSnapshot& snapshot)
    {
        std::uint64_t hash = 0xCBF29CE484222325ULL;
        hash = Fnv1a(hash, static_cast<std::uint64_t>(snapshot.Width()));
        hash = Fnv1a(hash, static_cast<std::uint64_t>(snapshot.Height()));
        for (int y = 0; y < snapshot.Height(); ++y)
        {
            for (int x = 0; x < snapshot.Width(); ++x)
            {
                const CellModel cell = snapshot.GetCellModel(x, y);
                hash = Fnv1a(hash, static_cast<std::uint64_t>(cell.ItemId));
                hash = Fnv1a(hash, static_cast<std::uint64_t>(cell.Level));
                hash = Fnv1a(hash, static_cast<std::uint64_t>(cell.State));
                hash = Fnv1a(hash, static_cast<std::uint64_t>(cell.GeneratorReadyAt));
            }
        }
        return hash;
    }
}

int main()
{
    const std::array<ItemConfig, 2> items = {{
        {1, 1, 2, 1},
        {2, 2, 0, 0},
    }};
    const auto itemLookup = [&items](int id) -> const ItemConfig*
    {
        for (const ItemConfig& item : items)
        {
            if (item.Id == id)
            {
                return &item;
            }
        }
        return nullptr;
    };

    RefillConfig refill;
    refill.ItemIds = {1};
    refill.Weights = {1};

    BoardModel model(kWidth, kHeight);
    for (int y = 0; y < kHeight; ++y)
    {
        for (int x = 0; x < kWidth; ++x)
        {
            model.SetCell(x, y, CellModel(1, 1, CellState::Occupied));
        }
    }

    SystemClock clock;
    DeterministicRandom random(kSeed);
    BoardStateMachine stateMachine;
    BoardService service(model,
                         itemLookup,
                         BoardService::GeneratorConfigLookup{},
                         clock,
                         random,
                         stateMachine,
                         &refill);

    const BoardSnapshot initial = service.GetSnapshot();
    ReplayRecorder recorder(kSeed, initial);

    std::vector<MergePair> pairs;
    for (int y = 0; y < 8; ++y)
    {
        for (int x = 0; x < 6; x += 2)
        {
            pairs.push_back({x, y, x + 1, y});
        }
    }
    pairs.push_back({0, 8, 1, 8});

    int step = 0;
    int frame = 0;
    for (const MergePair& pair : pairs)
    {
        MergeResult mergeResult;
        if (!service.TryMerge(pair.FromX, pair.FromY, pair.ToX, pair.ToY, mergeResult))
        {
            std::cerr << "step " << (step + 1) << " merge failed: "
                      << MergeErrorCodeName(mergeResult.Error) << '\n';
            return 1;
        }
        recorder.RecordMerge(pair.FromX, pair.FromY, pair.ToX, pair.ToY, frame++);
        std::cout << "step " << (++step) << ": Merge(" << pair.FromX << ',' << pair.FromY << "->"
                  << pair.ToX << ',' << pair.ToY << ")\n";

        stateMachine.CompleteResolve();
        int filled = 0;
        if (!service.TryRefill(filled))
        {
            std::cerr << "step " << (step + 1) << " refill failed\n";
            return 1;
        }
        recorder.RecordRefill(frame++);
        std::cout << "step " << (++step) << ": Refill (filled=" << filled << ")\n";
    }

    const BoardSnapshot liveFinal = service.GetSnapshot();
    const ReplayResult replay = ReplayPlayer().Play(
        recorder.Build(),
        itemLookup,
        BoardService::GeneratorConfigLookup{},
        &refill);

    std::cout << "steps executed: " << step << '\n';
    std::cout << "final snapshot hash: 0x" << std::hex << HashSnapshot(liveFinal) << std::dec << '\n';
    std::cout << "replay matched: " << (replay.IsSuccess() && replay.FinalSnapShot() == liveFinal ? "yes" : "no")
              << '\n';

    return replay.IsSuccess() && replay.FinalSnapShot() == liveFinal ? 0 : 1;
}
