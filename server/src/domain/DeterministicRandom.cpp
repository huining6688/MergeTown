#include "DeterministicRandom.h"

#include <cstdint>
#include <stdexcept>

namespace MergeTown::Domain
{
    DeterministicRandom::DeterministicRandom(int seed)
        : seed_(seed),
          state_(static_cast<std::uint64_t>(static_cast<std::int64_t>(seed)))
    {
    }

    std::uint64_t DeterministicRandom::NextUInt64()
    {
        // SplitMix64: fixed algorithm, fixed seed => fixed sequence.
        state_ += 0x9E3779B97F4A7C15ULL;
        std::uint64_t z = state_;
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9ULL;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EBULL;
        return z ^ (z >> 31);
    }

    int DeterministicRandom::NextInt(int minInclusive, int maxExclusive)
    {
        if (minInclusive > maxExclusive)
        {
            throw std::invalid_argument("DeterministicRandom::NextInt requires minInclusive <= maxExclusive");
        }
        if (minInclusive == maxExclusive)
        {
            return minInclusive;
        }

        const std::uint64_t range = static_cast<std::uint64_t>(
            static_cast<std::int64_t>(maxExclusive) - static_cast<std::int64_t>(minInclusive));
        const std::uint64_t offset = NextUInt64() % range;
        return static_cast<int>(static_cast<std::int64_t>(minInclusive) +
                                static_cast<std::int64_t>(offset));
    }

    double DeterministicRandom::NextDouble()
    {
        return static_cast<double>(NextUInt64() >> 11) * (1.0 / 9007199254740992.0);
    }

    int DeterministicRandom::PickWeighted(const std::vector<int>& itemIds,
                                          const std::vector<int>& weights)
    {
        if (itemIds.empty() || weights.empty() || itemIds.size() != weights.size())
        {
            return -1;
        }

        std::int64_t total = 0;
        for (const int weight : weights)
        {
            if (weight > 0)
            {
                total += weight;
            }
        }
        if (total <= 0)
        {
            return -1;
        }

        const std::uint64_t roll = NextUInt64() % static_cast<std::uint64_t>(total);
        std::int64_t accumulated = 0;
        for (std::size_t i = 0; i < itemIds.size(); ++i)
        {
            const int weight = weights[i];
            if (weight <= 0)
            {
                continue;
            }
            accumulated += weight;
            if (roll < static_cast<std::uint64_t>(accumulated))
            {
                return itemIds[i];
            }
        }
        return -1;
    }
}
