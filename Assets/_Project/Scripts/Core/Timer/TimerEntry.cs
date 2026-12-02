using System;

namespace MergeTown.Core.Timer
{
    public struct TimerEntry
    {
        public int Id;
        public int Generation;
        public double DueTime;
        public double Interval;
        public Action Callback;
        public TimerFlags Flags;

    }
}