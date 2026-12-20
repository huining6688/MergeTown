#pragma once

namespace MergeTown::Domain
{
    class IClock
    {
    public:
        virtual ~IClock() = default;
        virtual double Now() const = 0;
    };
}
