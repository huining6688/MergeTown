#include "SystemClock.h"

namespace MergeTown::Domain
{
    SystemClock::SystemClock()
        : start_(std::chrono::steady_clock::now())
    {
    }

    double SystemClock::Now() const
    {
        const auto elapsed = std::chrono::steady_clock::now() - start_;
        return std::chrono::duration<double>(elapsed).count();
    }
}
