#include <gtest/gtest.h>

#include <stdexcept>

#include "Config.h"
#include "MergeResult.h"
#include "MergeRule.h"

namespace
{
    using namespace MergeTown::Domain;

    ItemConfig Item(int id, int level, int nextId, int nextCount = 1)
    {
        return ItemConfig{id, level, nextId, nextCount};
    }

    TEST(MergeRuleTests, SameItemSameLevelCanMerge)
    {
        const ItemConfig a = Item(1, 1, 2);
        const ItemConfig b = Item(1, 1, 2);
        EXPECT_TRUE(MergeRule::CanMerge(&a, &b));
    }

    TEST(MergeRuleTests, DifferentLevelCannotMerge)
    {
        const ItemConfig a = Item(1, 1, 2);
        const ItemConfig b = Item(1, 2, 3);
        EXPECT_FALSE(MergeRule::CanMerge(&a, &b));
    }

    TEST(MergeRuleTests, DifferentItemCannotMerge)
    {
        const ItemConfig a = Item(1, 1, 2);
        const ItemConfig b = Item(2, 1, 3);
        EXPECT_FALSE(MergeRule::CanMerge(&a, &b));
    }

    TEST(MergeRuleTests, InvalidNextIdOrCountCannotMerge)
    {
        const ItemConfig maxLevel = Item(5, 5, 0, 0);
        const ItemConfig zeroNextId = Item(1, 1, 0);
        const ItemConfig negativeNextId = Item(1, 1, -1);
        const ItemConfig zeroNextCount = Item(1, 1, 2, 0);
        const ItemConfig negativeNextCount = Item(1, 1, 2, -1);

        EXPECT_FALSE(MergeRule::CanMerge(&maxLevel, &maxLevel));
        EXPECT_FALSE(MergeRule::CanMerge(&zeroNextId, &zeroNextId));
        EXPECT_FALSE(MergeRule::CanMerge(&negativeNextId, &negativeNextId));
        EXPECT_FALSE(MergeRule::CanMerge(&zeroNextCount, &zeroNextCount));
        EXPECT_FALSE(MergeRule::CanMerge(&negativeNextCount, &negativeNextCount));
    }

    TEST(MergeRuleTests, NullConfigsCannotMerge)
    {
        const ItemConfig a = Item(1, 1, 2);
        EXPECT_FALSE(MergeRule::CanMerge(nullptr, &a));
        EXPECT_FALSE(MergeRule::CanMerge(&a, nullptr));
        EXPECT_FALSE(MergeRule::CanMerge(nullptr, nullptr));
    }

    TEST(MergeRuleTests, ResultIdAndCountComeFromConfig)
    {
        const ItemConfig a = Item(1, 1, 7, 3);
        EXPECT_EQ(7, MergeRule::GetResultId(&a));
        EXPECT_EQ(3, MergeRule::GetResultCount(&a));
    }

    TEST(MergeRuleTests, ChainAtoBtoC)
    {
        const ItemConfig a = Item(1, 1, 2);
        const ItemConfig b = Item(2, 2, 3);
        const ItemConfig c = Item(3, 3, 0, 0);

        EXPECT_TRUE(MergeRule::CanMerge(&a, &a));
        EXPECT_EQ(2, MergeRule::GetResultId(&a));
        EXPECT_TRUE(MergeRule::CanMerge(&b, &b));
        EXPECT_EQ(3, MergeRule::GetResultId(&b));
        EXPECT_FALSE(MergeRule::CanMerge(&c, &c));
    }

    TEST(MergeRuleTests, NextCountOneIsValid)
    {
        const ItemConfig a = Item(1, 1, 2, 1);
        EXPECT_TRUE(MergeRule::CanMerge(&a, &a));
        EXPECT_EQ(1, MergeRule::GetResultCount(&a));
    }

    TEST(MergeRuleTests, GetResultWithNullConfigThrows)
    {
        EXPECT_THROW((void)MergeRule::GetResultId(nullptr), std::invalid_argument);
        EXPECT_THROW((void)MergeRule::GetResultCount(nullptr), std::invalid_argument);
    }

    TEST(MergeResultTests, ErrorCodeValuesMatchCSharp)
    {
        EXPECT_EQ(0, static_cast<int>(MergeErrorCode::None));
        EXPECT_EQ(1, static_cast<int>(MergeErrorCode::OutOfRange));
        EXPECT_EQ(2, static_cast<int>(MergeErrorCode::EmptyCell));
        EXPECT_EQ(3, static_cast<int>(MergeErrorCode::NotAdjacent));
        EXPECT_EQ(4, static_cast<int>(MergeErrorCode::NotMergeable));
        EXPECT_EQ(5, static_cast<int>(MergeErrorCode::ConfigMissing));
        EXPECT_EQ(6, static_cast<int>(MergeErrorCode::ResultConfigMissing));
        EXPECT_EQ(7, static_cast<int>(MergeErrorCode::Busy));
        EXPECT_EQ(8, static_cast<int>(MergeErrorCode::LockedCell));
    }

    TEST(MergeResultTests, OkAndFailPopulateFields)
    {
        const MergeResult ok = MergeResult::Ok(2, 3);
        EXPECT_TRUE(ok.Success);
        EXPECT_EQ(2, ok.ResultItemId);
        EXPECT_EQ(3, ok.ResultCount);
        EXPECT_TRUE(ok.Error == MergeErrorCode::None);

        const MergeResult fail = MergeResult::Fail(MergeErrorCode::Busy);
        EXPECT_FALSE(fail.Success);
        EXPECT_EQ(0, fail.ResultItemId);
        EXPECT_EQ(0, fail.ResultCount);
        EXPECT_TRUE(fail.Error == MergeErrorCode::Busy);
    }
}
