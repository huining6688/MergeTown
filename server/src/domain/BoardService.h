#pragma once

#include <functional>
#include <unordered_map>

#include "BoardEvent.h"
#include "BoardModel.h"
#include "BoardSnapshot.h"
#include "BoardStateMachine.h"
#include "Config.h"
#include "DeterministicRandom.h"
#include "GeneratorModel.h"
#include "IClock.h"
#include "MergeResult.h"

namespace MergeTown::Domain
{
    class BoardService
    {
    public:
        using ItemConfigLookup = std::function<const ItemConfig*(int)>;
        using GeneratorConfigLookup = std::function<const GeneratorConfig*(int)>;
        using ChangedCallback = std::function<void(const BoardChangedEvent&)>;

        BoardService(BoardModel& model,
                     ItemConfigLookup itemConfigLookup,
                     GeneratorConfigLookup generatorConfigLookup,
                     IClock& clock,
                     DeterministicRandom& random,
                     BoardStateMachine& stateMachine,
                     const RefillConfig* refillConfig = nullptr);

        int Width() const;
        int Height() const;
        CellModel GetCell(int x, int y) const;
        BoardSnapshot GetSnapshot() const;

        bool CanMerge(int fromX, int fromY, int toX, int toY) const;
        bool TryMerge(int fromX, int fromY, int toX, int toY, MergeResult& result);
        bool TrySpawnFromGenerator(int x, int y);
        bool TryRefill(int& filledCount);

        void SetChangedCallback(ChangedCallback callback);

    private:
        bool TryFindEmptyNeighbor(int x, int y, int& targetX, int& targetY) const;
        MergeErrorCode CheckMerge(int fromX,
                                  int fromY,
                                  int toX,
                                  int toY,
                                  CellModel& from,
                                  CellModel& to,
                                  const ItemConfig*& fromConfig,
                                  const ItemConfig*& resultConfig) const;

        BoardModel& model_;
        ItemConfigLookup itemConfigLookup_;
        GeneratorConfigLookup generatorConfigLookup_;
        IClock& clock_;
        DeterministicRandom& random_;
        BoardStateMachine& stateMachine_;
        const RefillConfig* refillConfig_;
        std::unordered_map<int, GeneratorModel> generators_;
        ChangedCallback changedCallback_;
    };
}
