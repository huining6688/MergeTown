#include "BoardService.h"

#include <cstdlib>
#include <stdexcept>
#include <utility>
#include <vector>

#include "MergeRule.h"

namespace MergeTown::Domain
{
    namespace
    {
        constexpr int NeighborDx[] = {1, 0, -1, 0};
        constexpr int NeighborDy[] = {0, 1, 0, -1};
    }

    BoardService::BoardService(BoardModel& model,
                               ItemConfigLookup itemConfigLookup,
                               GeneratorConfigLookup generatorConfigLookup,
                               IClock& clock,
                               DeterministicRandom& random,
                               BoardStateMachine& stateMachine,
                               const RefillConfig* refillConfig)
        : model_(model),
          itemConfigLookup_(std::move(itemConfigLookup)),
          generatorConfigLookup_(std::move(generatorConfigLookup)),
          clock_(clock),
          random_(random),
          stateMachine_(stateMachine),
          refillConfig_(refillConfig)
    {
        if (!itemConfigLookup_)
        {
            throw std::invalid_argument("BoardService requires an item config lookup");
        }
    }

    int BoardService::Width() const
    {
        return model_.Width();
    }

    int BoardService::Height() const
    {
        return model_.Height();
    }

    CellModel BoardService::GetCell(int x, int y) const
    {
        return model_.GetCell(x, y);
    }

    BoardSnapshot BoardService::GetSnapshot() const
    {
        return model_.CreateSnapshot();
    }

    void BoardService::SetChangedCallback(ChangedCallback callback)
    {
        changedCallback_ = std::move(callback);
    }

    bool BoardService::CanMerge(int fromX, int fromY, int toX, int toY) const
    {
        if (!stateMachine_.CanMerge())
        {
            return false;
        }

        CellModel from;
        CellModel to;
        const ItemConfig* fromConfig = nullptr;
        const ItemConfig* resultConfig = nullptr;
        return CheckMerge(fromX, fromY, toX, toY, from, to, fromConfig, resultConfig) ==
               MergeErrorCode::None;
    }

    bool BoardService::TryMerge(int fromX, int fromY, int toX, int toY, MergeResult& result)
    {
        if (!stateMachine_.CanMerge())
        {
            result = MergeResult::Fail(MergeErrorCode::Busy);
            return false;
        }

        CellModel from;
        CellModel to;
        const ItemConfig* fromConfig = nullptr;
        const ItemConfig* resultConfig = nullptr;
        const MergeErrorCode error =
            CheckMerge(fromX, fromY, toX, toY, from, to, fromConfig, resultConfig);
        if (error != MergeErrorCode::None)
        {
            result = MergeResult::Fail(error);
            return false;
        }

        const CellModel empty = CellModel::Empty();
        const CellModel merged(resultConfig->Id, resultConfig->Level, CellState::Occupied);

        model_.SetCell(fromX, fromY, empty);
        model_.SetCell(toX, toY, merged);

        stateMachine_.EnterResolving();

        std::vector<CellChange> changes;
        changes.reserve(2);
        changes.emplace_back(fromX, fromY, empty);
        changes.emplace_back(toX, toY, merged);
        if (changedCallback_)
        {
            changedCallback_(BoardChangedEvent(std::move(changes)));
        }

        result = MergeResult::Ok(resultConfig->Id, fromConfig->NextCount);
        return true;
    }

    bool BoardService::TrySpawnFromGenerator(int x, int y)
    {
        if (!stateMachine_.CanSpawn())
        {
            return false;
        }
        if (!generatorConfigLookup_)
        {
            return false;
        }

        CellModel generatorCell;
        if (!model_.TryGetCell(x, y, generatorCell))
        {
            return false;
        }
        if (generatorCell.State != CellState::Generator)
        {
            return false;
        }

        const GeneratorConfig* config = generatorConfigLookup_(generatorCell.ItemId);
        if (config == nullptr || config->MaxCharges <= 0 || config->CooldownSec <= 0.0)
        {
            return false;
        }

        int targetX = -1;
        int targetY = -1;
        if (!TryFindEmptyNeighbor(x, y, targetX, targetY))
        {
            return false;
        }

        const int key = y * model_.Width() + x;
        auto it = generators_.find(key);
        if (it == generators_.end())
        {
            it = generators_.emplace(key, GeneratorModel(config->MaxCharges)).first;
        }
        GeneratorModel& generator = it->second;

        const double now = clock_.Now();
        if (!generator.CanConsume(now, config->CooldownSec))
        {
            return false;
        }

        const int itemId = random_.PickWeighted(config->DropItemIds, config->DropWeights);
        if (itemId <= 0)
        {
            return false;
        }

        const ItemConfig* itemConfig = itemConfigLookup_(itemId);
        if (itemConfig == nullptr)
        {
            return false;
        }

        if (!generator.TryConsume(now, config->CooldownSec))
        {
            return false;
        }

        generatorCell.GeneratorReadyAt = generator.NextReadyAt();
        const CellModel spawned(itemId, itemConfig->Level, CellState::Occupied);

        model_.SetCell(x, y, generatorCell);
        model_.SetCell(targetX, targetY, spawned);

        std::vector<CellChange> changes;
        changes.reserve(2);
        changes.emplace_back(x, y, generatorCell);
        changes.emplace_back(targetX, targetY, spawned);
        if (changedCallback_)
        {
            changedCallback_(BoardChangedEvent(std::move(changes)));
        }
        return true;
    }

    bool BoardService::TryRefill(int& filledCount)
    {
        filledCount = 0;
        if (stateMachine_.State() != BoardStateId::Refilling)
        {
            return false;
        }
        if (refillConfig_ == nullptr)
        {
            return false;
        }

        const std::vector<int>& itemIds = refillConfig_->ItemIds;
        const std::vector<int>& weights = refillConfig_->Weights;
        if (itemIds.empty() || weights.empty() || itemIds.size() != weights.size())
        {
            return false;
        }

        std::int64_t totalWeight = 0;
        for (const int weight : weights)
        {
            if (weight > 0)
            {
                totalWeight += weight;
            }
        }
        if (totalWeight <= 0)
        {
            return false;
        }

        for (std::size_t i = 0; i < itemIds.size(); ++i)
        {
            if (weights[i] > 0 && itemConfigLookup_(itemIds[i]) == nullptr)
            {
                return false;
            }
        }

        std::vector<CellChange> changes;
        for (int y = 0; y < Height(); ++y)
        {
            for (int x = 0; x < Width(); ++x)
            {
                if (model_.GetCell(x, y).State != CellState::Empty)
                {
                    continue;
                }

                const int itemId = random_.PickWeighted(itemIds, weights);
                if (itemId <= 0)
                {
                    return false;
                }

                const ItemConfig* itemConfig = itemConfigLookup_(itemId);
                if (itemConfig == nullptr)
                {
                    return false;
                }

                changes.emplace_back(
                    x, y, CellModel(itemId, itemConfig->Level, CellState::Occupied));
            }
        }

        for (const CellChange& change : changes)
        {
            model_.SetCell(change.X, change.Y, change.Cell);
        }

        if (!changes.empty() && changedCallback_)
        {
            changedCallback_(BoardChangedEvent(changes));
        }

        stateMachine_.CompleteRefill();
        filledCount = static_cast<int>(changes.size());
        return true;
    }

    bool BoardService::TryFindEmptyNeighbor(int x, int y, int& targetX, int& targetY) const
    {
        constexpr int kNeighborCount = sizeof(NeighborDx) / sizeof(NeighborDx[0]);
        for (int i = 0; i < kNeighborCount; ++i)
        {
            const int nx = x + NeighborDx[i];
            const int ny = y + NeighborDy[i];
            if (!model_.IsValid(nx, ny))
            {
                continue;
            }
            if (!model_.GetCell(nx, ny).IsEmpty())
            {
                continue;
            }
            targetX = nx;
            targetY = ny;
            return true;
        }

        targetX = -1;
        targetY = -1;
        return false;
    }

    MergeErrorCode BoardService::CheckMerge(int fromX,
                                            int fromY,
                                            int toX,
                                            int toY,
                                            CellModel& from,
                                            CellModel& to,
                                            const ItemConfig*& fromConfig,
                                            const ItemConfig*& resultConfig) const
    {
        from = CellModel();
        to = CellModel();
        fromConfig = nullptr;
        resultConfig = nullptr;

        if (!model_.IsValid(fromX, fromY) || !model_.IsValid(toX, toY))
        {
            return MergeErrorCode::OutOfRange;
        }

        from = model_.GetCell(fromX, fromY);
        to = model_.GetCell(toX, toY);

        if (from.State == CellState::Locked || to.State == CellState::Locked)
        {
            return MergeErrorCode::LockedCell;
        }

        if (from.State != CellState::Occupied || to.State != CellState::Occupied)
        {
            return MergeErrorCode::EmptyCell;
        }

        const int distance = std::abs(fromX - toX) + std::abs(fromY - toY);
        if (distance != 1)
        {
            return MergeErrorCode::NotAdjacent;
        }

        fromConfig = itemConfigLookup_(from.ItemId);
        const ItemConfig* toConfig = itemConfigLookup_(to.ItemId);
        if (fromConfig == nullptr || toConfig == nullptr)
        {
            return MergeErrorCode::ConfigMissing;
        }

        if (!MergeRule::CanMerge(fromConfig, toConfig))
        {
            return MergeErrorCode::NotMergeable;
        }

        resultConfig = itemConfigLookup_(fromConfig->NextId);
        if (resultConfig == nullptr)
        {
            return MergeErrorCode::ResultConfigMissing;
        }

        return MergeErrorCode::None;
    }
}
