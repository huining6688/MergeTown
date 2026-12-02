using System;
using System.Data;

namespace MergeTown.Core.Timer
{
    public struct TimerEntry
    {
        public int Id;
        public int Generation;
        public double DueTime;
        public double Interval;
        public Action CallBack;
        public TimerFlags Flags;

    }
}