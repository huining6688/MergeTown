#pragma once

namespace MergeTown::Domain
{
    class GeneratorModel
    {
    public:
        explicit GeneratorModel(int maxCharges);

        int MaxCharges() const
        {
            return maxCharges_;
        }

        int Charges() const
        {
            return charges_;
        }

        double NextReadyAt() const
        {
            return nextReadyAt_;
        }

        void Refresh(double now, double cooldownSec);
        bool CanConsume(double now, double cooldownSec);
        bool TryConsume(double now, double cooldownSec);

    private:
        int maxCharges_;
        int charges_;
        double nextReadyAt_ = 0.0;
    };
}
