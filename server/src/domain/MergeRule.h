#pragma once

#include "Config.h"

namespace MergeTown::Domain
{
    class MergeRule
    {
    public:
        static bool CanMerge(const ItemConfig* a, const ItemConfig* b);
        static int GetResultId(const ItemConfig* a);
        static int GetResultCount(const ItemConfig* a);
    };
}
