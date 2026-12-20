#pragma once

#include <vector>

namespace MergeTown::Domain
{
    struct ItemConfig
    {
        int Id = 0;
        int Level = 0;
        int NextId = 0;
        int NextCount = 0;
    };

    struct GeneratorConfig
    {
        int Id = 0;
        std::vector<int> DropItemIds;
        std::vector<int> DropWeights;
        double CooldownSec = 0.0;
        int MaxCharges = 0;
    };

    struct RefillConfig
    {
        std::vector<int> ItemIds;
        std::vector<int> Weights;
    };
}
