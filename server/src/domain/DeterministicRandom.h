#pragma once

#include <cstdint>
#include <vector>

namespace MergeTown::Domain
{
    class DeterministicRandom
    {
    public:
        explicit DeterministicRandom(int seed);

        int Seed() const
        {
            return seed_;
        }

        int NextInt(int minInclusive, int maxExclusive);
        double NextDouble();
        int PickWeighted(const std::vector<int>& itemIds, const std::vector<int>& weights);

    private:
        std::uint64_t NextUInt64();

        int seed_;
        std::uint64_t state_;
    };
}
