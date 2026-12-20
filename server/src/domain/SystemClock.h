#pragma once

#include <chrono>

#include "IClock.h"

namespace MergeTown::Domain
{
    class SystemClock final : public IClock
    {
    public:
        SystemClock();
        double Now() const override;

    private:
        std::chrono::steady_clock::time_point start_;
    };
}
