#include <gtest/gtest.h>

#include <stdexcept>

#include "GeneratorModel.h"

namespace
{
    using namespace MergeTown::Domain;

    TEST(GeneratorModelTests, NewGeneratorStartsFull)
    {
        const GeneratorModel model(3);
        EXPECT_EQ(3, model.MaxCharges());
        EXPECT_EQ(3, model.Charges());
        EXPECT_DOUBLE_EQ(0.0, model.NextReadyAt());
    }

    TEST(GeneratorModelTests, ConstructorRejectsNonPositiveMaxCharges)
    {
        EXPECT_THROW(GeneratorModel(0), std::invalid_argument);
        EXPECT_THROW(GeneratorModel(-1), std::invalid_argument);
    }

    TEST(GeneratorModelTests, ConsumeReducesChargesAndStartsCooldown)
    {
        GeneratorModel model(2);

        EXPECT_TRUE(model.TryConsume(0.0, 5.0));
        EXPECT_EQ(1, model.Charges());
        EXPECT_DOUBLE_EQ(5.0, model.NextReadyAt());
    }

    TEST(GeneratorModelTests, ConsumeFromPartialDoesNotResetCooldown)
    {
        GeneratorModel model(2);
        EXPECT_TRUE(model.TryConsume(0.0, 5.0));
        EXPECT_TRUE(model.TryConsume(0.0, 5.0));

        EXPECT_EQ(0, model.Charges());
        EXPECT_DOUBLE_EQ(5.0, model.NextReadyAt());
    }

    TEST(GeneratorModelTests, CanConsumeWhileChargesRemainDuringCooldown)
    {
        GeneratorModel model(3);
        EXPECT_TRUE(model.TryConsume(0.0, 5.0));
        EXPECT_TRUE(model.CanConsume(1.0, 5.0));
        EXPECT_EQ(2, model.Charges());
        EXPECT_DOUBLE_EQ(5.0, model.NextReadyAt());
    }

    TEST(GeneratorModelTests, CannotConsumeWhenEmpty)
    {
        GeneratorModel model(1);
        EXPECT_TRUE(model.TryConsume(0.0, 5.0));
        EXPECT_FALSE(model.TryConsume(0.0, 5.0));
    }

    TEST(GeneratorModelTests, RefreshAddsOneChargeAfterCooldown)
    {
        GeneratorModel model(2);
        EXPECT_TRUE(model.TryConsume(0.0, 5.0));
        EXPECT_TRUE(model.TryConsume(0.0, 5.0));

        model.Refresh(5.0, 5.0);

        EXPECT_EQ(1, model.Charges());
        EXPECT_DOUBLE_EQ(10.0, model.NextReadyAt());
    }

    TEST(GeneratorModelTests, RefreshAddsMultipleChargesAfterLongElapsed)
    {
        GeneratorModel model(3);
        EXPECT_TRUE(model.TryConsume(0.0, 5.0));
        EXPECT_TRUE(model.TryConsume(0.0, 5.0));
        EXPECT_TRUE(model.TryConsume(0.0, 5.0));

        model.Refresh(100.0, 5.0);

        EXPECT_EQ(3, model.Charges());
        EXPECT_DOUBLE_EQ(0.0, model.NextReadyAt());
    }

    TEST(GeneratorModelTests, RefreshCapsAtMaxCharges)
    {
        GeneratorModel model(2);
        EXPECT_TRUE(model.TryConsume(0.0, 5.0));

        model.Refresh(1000.0, 5.0);

        EXPECT_EQ(2, model.Charges());
        EXPECT_DOUBLE_EQ(0.0, model.NextReadyAt());
    }

    TEST(GeneratorModelTests, CanConsumeRefreshesByTime)
    {
        GeneratorModel model(1);
        EXPECT_TRUE(model.TryConsume(0.0, 5.0));

        EXPECT_FALSE(model.CanConsume(0.0, 5.0));
        EXPECT_TRUE(model.CanConsume(5.0, 5.0));
    }

    TEST(GeneratorModelTests, RefreshWithNonPositiveCooldownClearsReadyTime)
    {
        GeneratorModel model(2);
        EXPECT_TRUE(model.TryConsume(0.0, 5.0));
        model.Refresh(1.0, 0.0);
        EXPECT_EQ(1, model.Charges());
        EXPECT_DOUBLE_EQ(0.0, model.NextReadyAt());
    }
}
