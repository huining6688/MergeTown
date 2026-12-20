#include "GeneratorModel.h"

#include <stdexcept>

namespace MergeTown::Domain
{
    GeneratorModel::GeneratorModel(int maxCharges)
        : maxCharges_(maxCharges),
          charges_(maxCharges)
    {
        if (maxCharges <= 0)
        {
            throw std::invalid_argument("GeneratorModel maxCharges must be positive");
        }
    }

    void GeneratorModel::Refresh(double now, double cooldownSec)
    {
        if (charges_ >= maxCharges_)
        {
            nextReadyAt_ = 0.0;
            return;
        }

        if (cooldownSec <= 0.0)
        {
            nextReadyAt_ = 0.0;
            return;
        }

        if (nextReadyAt_ <= 0.0)
        {
            nextReadyAt_ = now + cooldownSec;
        }

        if (now < nextReadyAt_)
        {
            return;
        }

        const int gained = static_cast<int>((now - nextReadyAt_) / cooldownSec) + 1;
        const int missing = maxCharges_ - charges_;

        if (gained > missing)
        {
            charges_ = maxCharges_;
            nextReadyAt_ = 0.0;
        }
        else
        {
            charges_ += gained;
            nextReadyAt_ += gained * cooldownSec;
        }
    }

    bool GeneratorModel::CanConsume(double now, double cooldownSec)
    {
        Refresh(now, cooldownSec);
        return charges_ > 0;
    }

    bool GeneratorModel::TryConsume(double now, double cooldownSec)
    {
        Refresh(now, cooldownSec);

        if (charges_ <= 0)
        {
            return false;
        }

        --charges_;
        if (charges_ < maxCharges_ && nextReadyAt_ <= 0.0)
        {
            nextReadyAt_ = now + cooldownSec;
        }
        return true;
    }
}
