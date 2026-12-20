#include <gtest/gtest.h>

#include <stdexcept>
#include <vector>

#include "DeterministicRandom.h"

namespace
{
    using namespace MergeTown::Domain;

    TEST(DeterministicRandomTests, SameSeedProducesSameIntSequence)
    {
        DeterministicRandom a(123);
        DeterministicRandom b(123);

        for (int i = 0; i < 100; ++i)
        {
            EXPECT_EQ(a.NextInt(0, 1000), b.NextInt(0, 1000));
        }
    }

    TEST(DeterministicRandomTests, NextIntStaysInRange)
    {
        DeterministicRandom random(42);
        for (int i = 0; i < 1000; ++i)
        {
            const int value = random.NextInt(-5, 7);
            EXPECT_GE(value, -5);
            EXPECT_LT(value, 7);
        }
    }

    TEST(DeterministicRandomTests, NextIntEdgeCases)
    {
        DeterministicRandom random(42);
        EXPECT_EQ(5, random.NextInt(5, 5));
        EXPECT_THROW(random.NextInt(6, 5), std::invalid_argument);
    }

    TEST(DeterministicRandomTests, NextDoubleStaysInUnitRange)
    {
        DeterministicRandom random(42);
        for (int i = 0; i < 1000; ++i)
        {
            const double value = random.NextDouble();
            EXPECT_GE(value, 0.0);
            EXPECT_LT(value, 1.0);
        }
    }

    TEST(DeterministicRandomTests, WeightedPickReturnsConfiguredItems)
    {
        DeterministicRandom random(42);
        const std::vector<int> ids = {1, 2};
        const std::vector<int> weights = {1, 1};

        for (int i = 0; i < 100; ++i)
        {
            const int id = random.PickWeighted(ids, weights);
            EXPECT_TRUE(id == 1 || id == 2);
        }
    }

    TEST(DeterministicRandomTests, ZeroWeightIsIgnored)
    {
        DeterministicRandom random(42);
        const std::vector<int> ids = {1, 2};
        const std::vector<int> weights = {0, 1};

        for (int i = 0; i < 50; ++i)
        {
            EXPECT_EQ(2, random.PickWeighted(ids, weights));
        }
    }

    TEST(DeterministicRandomTests, InvalidWeightedConfigsReturnMinusOne)
    {
        DeterministicRandom random(42);

        EXPECT_EQ(-1, random.PickWeighted({}, {}));
        EXPECT_EQ(-1, random.PickWeighted({1}, {0}));
        EXPECT_EQ(-1, random.PickWeighted({1}, {-3}));
        EXPECT_EQ(-1, random.PickWeighted({1, 2}, {1}));
        EXPECT_EQ(-1, random.PickWeighted({1}, {1, 2}));
        EXPECT_EQ(-1, random.PickWeighted({}, {1}));
        EXPECT_EQ(-1, random.PickWeighted({1}, {}));
    }

    TEST(DeterministicRandomTests, SameSeedProducesSameWeightedSequence)
    {
        DeterministicRandom a(7);
        DeterministicRandom b(7);
        const std::vector<int> ids = {1, 2, 3};
        const std::vector<int> weights = {1, 2, 3};

        for (int i = 0; i < 100; ++i)
        {
            EXPECT_EQ(a.PickWeighted(ids, weights), b.PickWeighted(ids, weights));
        }
    }

    TEST(DeterministicRandomTests, SeedAccessorReturnsConstructorSeed)
    {
        EXPECT_EQ(123, DeterministicRandom(123).Seed());
        EXPECT_EQ(-7, DeterministicRandom(-7).Seed());
    }
}
