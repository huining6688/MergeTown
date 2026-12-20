#pragma once

#include <string>
#include <vector>

#include "BoardService.h"
#include "BoardSnapshot.h"
#include "BoardStateMachine.h"
#include "Config.h"

namespace MergeTown::Domain
{
    enum class BoardCommandKind : int
    {
        Merge = 0,
        Spawn = 1,
        Refill = 2,
    };

    struct BoardCommand
    {
        BoardCommandKind Kind = BoardCommandKind::Merge;
        int FromX = 0;
        int FromY = 0;
        int ToX = -1;
        int ToY = -1;

        BoardCommand() = default;

        BoardCommand(BoardCommandKind kind, int fromX, int fromY, int toX, int toY);

        static BoardCommand Merge(int fromX, int fromY, int toX, int toY);
        static BoardCommand Spawn(int x, int y);
        static BoardCommand Refill();

        bool operator==(const BoardCommand& other) const;

        bool operator!=(const BoardCommand& other) const
        {
            return !(*this == other);
        }

        std::string ToString() const;
    };

    struct BoardCommandEntry
    {
        BoardCommand Command;
        int Frame = 0;
        double ClockTime = 0.0;

        BoardCommandEntry() = default;

        BoardCommandEntry(const BoardCommand& command, int frame, double clockTime = 0.0);
    };

    class BoardReplay
    {
    public:
        BoardReplay(int seed, BoardSnapshot initialBoard, std::vector<BoardCommandEntry> entries);

        int Seed() const
        {
            return seed_;
        }

        const BoardSnapshot& InitialBoard() const
        {
            return initialBoard_;
        }

        const std::vector<BoardCommandEntry>& Entries() const
        {
            return entries_;
        }

        int Count() const
        {
            return static_cast<int>(entries_.size());
        }

        int Width() const
        {
            return initialBoard_.Width();
        }

        int Height() const
        {
            return initialBoard_.Height();
        }

    private:
        int seed_;
        BoardSnapshot initialBoard_;
        std::vector<BoardCommandEntry> entries_;
    };

    class ReplayRecorder
    {
    public:
        ReplayRecorder(int seed, BoardSnapshot initialBoard);

        int Count() const
        {
            return static_cast<int>(entries_.size());
        }

        ReplayRecorder& Record(const BoardCommand& command, int frame, double clockTime = 0.0);
        ReplayRecorder& RecordMerge(int fromX, int fromY, int toX, int toY, int frame);
        ReplayRecorder& RecordSpawn(int x, int y, int frame, double clockTime = 0.0);
        ReplayRecorder& RecordRefill(int frame);
        BoardReplay Build() const;

    private:
        int seed_;
        BoardSnapshot initialBoard_;
        std::vector<BoardCommandEntry> entries_;
    };

    class ReplayResult
    {
    public:
        bool IsSuccess() const
        {
            return isSuccess_;
        }

        int AppliedCount() const
        {
            return appliedCount_;
        }

        int FailureIndex() const
        {
            return failureIndex_;
        }

        const std::string& Error() const
        {
            return error_;
        }

        const BoardSnapshot& FinalSnapShot() const
        {
            return finalSnapShot_;
        }

        static ReplayResult Ok(int appliedCount, BoardSnapshot finalSnapshot);
        static ReplayResult Fail(int index, std::string error, BoardSnapshot finalSnapshot);

    private:
        ReplayResult(bool isSuccess,
                     int appliedCount,
                     int failureIndex,
                     std::string error,
                     BoardSnapshot finalSnapShot);

        bool isSuccess_;
        int appliedCount_;
        int failureIndex_;
        std::string error_;
        BoardSnapshot finalSnapShot_;
    };

    class ReplayPlayer
    {
    public:
        ReplayResult Play(const BoardReplay& replay,
                          BoardService::ItemConfigLookup itemConfigLookup,
                          BoardService::GeneratorConfigLookup generatorConfigLookup = {},
                          const RefillConfig* refillConfig = nullptr);
    };
}
