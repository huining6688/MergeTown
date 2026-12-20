#pragma once

#include <unordered_map>
#include <utility>
#include <vector>

#include "BoardService.h"
#include "Config.h"
#include "IClock.h"

namespace MergeTown::Domain::Testing
{
    class FakeClock final : public IClock
    {
    public:
        double Value = 0.0;

        double Now() const override
        {
            return Value;
        }
    };

    inline ItemConfig ItemConfigOf(int id, int level, int nextId, int nextCount = 1)
    {
        ItemConfig config;
        config.Id = id;
        config.Level = level;
        config.NextId = nextId;
        config.NextCount = nextCount;
        return config;
    }

    inline GeneratorConfig GeneratorConfigOf(int id,
                                             std::vector<int> dropItemIds,
                                             std::vector<int> dropWeights,
                                             double cooldownSec,
                                             int maxCharges)
    {
        GeneratorConfig config;
        config.Id = id;
        config.DropItemIds = std::move(dropItemIds);
        config.DropWeights = std::move(dropWeights);
        config.CooldownSec = cooldownSec;
        config.MaxCharges = maxCharges;
        return config;
    }

    inline RefillConfig RefillConfigOf(std::vector<int> itemIds)
    {
        RefillConfig config;
        config.ItemIds = itemIds;
        config.Weights.assign(itemIds.size(), 1);
        return config;
    }

    using ItemMap = std::unordered_map<int, ItemConfig>;
    using GeneratorMap = std::unordered_map<int, GeneratorConfig>;

    inline BoardService::ItemConfigLookup MakeItemLookup(const ItemMap& items)
    {
        return [&items](int id) -> const ItemConfig*
        {
            const auto it = items.find(id);
            return it == items.end() ? nullptr : &it->second;
        };
    }

    inline BoardService::GeneratorConfigLookup MakeGeneratorLookup(const GeneratorMap& generators)
    {
        return [&generators](int id) -> const GeneratorConfig*
        {
            const auto it = generators.find(id);
            return it == generators.end() ? nullptr : &it->second;
        };
    }
}
