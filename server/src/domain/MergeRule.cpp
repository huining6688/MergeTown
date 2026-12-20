#include "MergeRule.h"

#include <stdexcept>

namespace MergeTown::Domain
{
    bool MergeRule::CanMerge(const ItemConfig* a, const ItemConfig* b)
    {
        if (a == nullptr || b == nullptr)
        {
            return false;
        }
        if (a->Id != b->Id)
        {
            return false;
        }
        if (a->Level != b->Level)
        {
            return false;
        }
        if (a->NextId <= 0)
        {
            return false;
        }
        if (a->NextCount <= 0)
        {
            return false;
        }
        return true;
    }

    int MergeRule::GetResultId(const ItemConfig* a)
    {
        if (a == nullptr)
        {
            throw std::invalid_argument("MergeRule::GetResultId requires a non-null ItemConfig");
        }
        return a->NextId;
    }

    int MergeRule::GetResultCount(const ItemConfig* a)
    {
        if (a == nullptr)
        {
            throw std::invalid_argument("MergeRule::GetResultCount requires a non-null ItemConfig");
        }
        return a->NextCount;
    }
}
