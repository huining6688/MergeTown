#include "Replay.h"

#include <stdexcept>
#include <utility>

#include "BoardModel.h"
#include "DeterministicRandom.h"
#include "IClock.h"
#include "MergeResult.h"

namespace MergeTown::Domain
{
    namespace
    {
        class ReplayClock final : public IClock
        {
        public:
            double Value = 0.0;

            double Now() const override
            {
                return Value;
            }
        };

        std::string EntryPrefix(int index, const BoardCommandEntry& entry)
        {
            return "entry" + std::to_string(index) + " (frame " + std::to_string(entry.Frame) + ")";
        }
    }

    BoardCommand::BoardCommand(BoardCommandKind kind, int fromX, int fromY, int toX, int toY)
        : Kind(kind),
          FromX(fromX),
          FromY(fromY),
          ToX(toX),
          ToY(toY)
    {
    }

    BoardCommand BoardCommand::Merge(int fromX, int fromY, int toX, int toY)
    {
        return BoardCommand(BoardCommandKind::Merge, fromX, fromY, toX, toY);
    }

    BoardCommand BoardCommand::Spawn(int x, int y)
    {
        return BoardCommand(BoardCommandKind::Spawn, x, y, -1, -1);
    }

    BoardCommand BoardCommand::Refill()
    {
        return BoardCommand(BoardCommandKind::Refill, -1, -1, -1, -1);
    }

    bool BoardCommand::operator==(const BoardCommand& other) const
    {
        return Kind == other.Kind &&
               FromX == other.FromX &&
               FromY == other.FromY &&
               ToX == other.ToX &&
               ToY == other.ToY;
    }

    std::string BoardCommand::ToString() const
    {
        switch (Kind)
        {
        case BoardCommandKind::Merge:
            return "Merge(" + std::to_string(FromX) + "," + std::to_string(FromY) + "->" +
                   std::to_string(ToX) + "," + std::to_string(ToY) + ")";
        case BoardCommandKind::Spawn:
            return "Spawn(" + std::to_string(FromX) + "," + std::to_string(FromY) + ")";
        case BoardCommandKind::Refill:
            return "Refill";
        }
        return "Refill";
    }

    BoardCommandEntry::BoardCommandEntry(const BoardCommand& command, int frame, double clockTime)
        : Command(command),
          Frame(frame),
          ClockTime(clockTime)
    {
    }

    BoardReplay::BoardReplay(int seed,
                             BoardSnapshot initialBoard,
                             std::vector<BoardCommandEntry> entries)
        : seed_(seed),
          initialBoard_(std::move(initialBoard)),
          entries_(std::move(entries))
    {
    }

    ReplayRecorder::ReplayRecorder(int seed, BoardSnapshot initialBoard)
        : seed_(seed),
          initialBoard_(std::move(initialBoard))
    {
    }

    ReplayRecorder& ReplayRecorder::Record(const BoardCommand& command,
                                           int frame,
                                           double clockTime)
    {
        entries_.emplace_back(command, frame, clockTime);
        return *this;
    }

    ReplayRecorder& ReplayRecorder::RecordMerge(int fromX, int fromY, int toX, int toY, int frame)
    {
        return Record(BoardCommand::Merge(fromX, fromY, toX, toY), frame);
    }

    ReplayRecorder& ReplayRecorder::RecordSpawn(int x, int y, int frame, double clockTime)
    {
        return Record(BoardCommand::Spawn(x, y), frame, clockTime);
    }

    ReplayRecorder& ReplayRecorder::RecordRefill(int frame)
    {
        return Record(BoardCommand::Refill(), frame);
    }

    BoardReplay ReplayRecorder::Build() const
    {
        return BoardReplay(seed_, initialBoard_, entries_);
    }

    ReplayResult::ReplayResult(bool isSuccess,
                               int appliedCount,
                               int failureIndex,
                               std::string error,
                               BoardSnapshot finalSnapShot)
        : isSuccess_(isSuccess),
          appliedCount_(appliedCount),
          failureIndex_(failureIndex),
          error_(std::move(error)),
          finalSnapShot_(std::move(finalSnapShot))
    {
    }

    ReplayResult ReplayResult::Ok(int appliedCount, BoardSnapshot finalSnapshot)
    {
        return ReplayResult(true, appliedCount, -1, std::string(), std::move(finalSnapshot));
    }

    ReplayResult ReplayResult::Fail(int index, std::string error, BoardSnapshot finalSnapshot)
    {
        return ReplayResult(false, index, index, std::move(error), std::move(finalSnapshot));
    }

    ReplayResult ReplayPlayer::Play(const BoardReplay& replay,
                                    BoardService::ItemConfigLookup itemConfigLookup,
                                    BoardService::GeneratorConfigLookup generatorConfigLookup,
                                    const RefillConfig* refillConfig)
    {
        if (!itemConfigLookup)
        {
            throw std::invalid_argument("ReplayPlayer::Play requires an item config lookup");
        }

        BoardModel model(replay.Width(), replay.Height());
        const BoardSnapshot& initialBoard = replay.InitialBoard();
        for (int y = 0; y < model.Height(); ++y)
        {
            for (int x = 0; x < model.Width(); ++x)
            {
                model.SetCell(x, y, initialBoard.GetCellModel(x, y));
            }
        }

        ReplayClock clock;
        DeterministicRandom random(replay.Seed());
        BoardStateMachine stateMachine;
        BoardService service(model,
                             std::move(itemConfigLookup),
                             std::move(generatorConfigLookup),
                             clock,
                             random,
                             stateMachine,
                             refillConfig);

        for (int i = 0; i < replay.Count(); ++i)
        {
            const BoardCommandEntry& entry = replay.Entries()[static_cast<std::size_t>(i)];
            const BoardCommand& command = entry.Command;

            switch (command.Kind)
            {
            case BoardCommandKind::Merge:
            {
                MergeResult mergeResult;
                if (!service.TryMerge(command.FromX,
                                      command.FromY,
                                      command.ToX,
                                      command.ToY,
                                      mergeResult))
                {
                    return ReplayResult::Fail(
                        i,
                        EntryPrefix(i, entry) + " Merge failed: " +
                            MergeErrorCodeName(mergeResult.Error),
                        service.GetSnapshot());
                }
                break;
            }

            case BoardCommandKind::Spawn:
            {
                clock.Value = entry.ClockTime;
                if (!service.TrySpawnFromGenerator(command.FromX, command.FromY))
                {
                    return ReplayResult::Fail(
                        i, EntryPrefix(i, entry) + " Spawn failed", service.GetSnapshot());
                }
                break;
            }

            case BoardCommandKind::Refill:
            {
                if (stateMachine.State() == BoardStateId::Resolving)
                {
                    stateMachine.CompleteResolve();
                }

                if (stateMachine.State() != BoardStateId::Refilling)
                {
                    return ReplayResult::Fail(
                        i,
                        EntryPrefix(i, entry) + " Refill requires Refilling, current=" +
                            BoardStateIdName(stateMachine.State()),
                        service.GetSnapshot());
                }

                int filledCount = 0;
                if (!service.TryRefill(filledCount))
                {
                    return ReplayResult::Fail(
                        i, EntryPrefix(i, entry) + " Refill failed", service.GetSnapshot());
                }
                break;
            }

            default:
            {
                return ReplayResult::Fail(
                    i,
                    EntryPrefix(i, entry) + " Unknown command: " +
                        std::to_string(static_cast<int>(command.Kind)),
                    service.GetSnapshot());
            }
            }
        }

        return ReplayResult::Ok(replay.Count(), service.GetSnapshot());
    }
}
