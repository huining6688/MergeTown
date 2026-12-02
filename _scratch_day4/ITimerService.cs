using System;

namespace MergeTown.Core.Timer
{
    public interface ITimerService
    {
        double Now { get; }
        int ActiveCount { get; }

        TimerHandle Schedule(double delaySeconds, Action onComplete,
                             TimerFlags flags = TimerFlags.None,
                             double intervalSeconds = 0);

        bool Cancel(TimerHandle handle);
        void Tick(double unscaledDelta, double scaledDelta);
        void FastForward(double elapsedSeconds);
    }
}
