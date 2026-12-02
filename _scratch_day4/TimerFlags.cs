using System;

namespace MergeTown.Core.Timer
{
    [Flags]
    public enum TimerFlags
    {
        None = 0,
        Repeat = 1 << 0,
        UnscaledTime = 1 << 1,
        SuspendInBackground = 1 << 2,
    }
}
