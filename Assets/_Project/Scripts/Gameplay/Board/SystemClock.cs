using System.Diagnostics;

namespace MergeTown.Gameplay.Board
{
    public sealed class SystemClock : IClock
    {
        private readonly Stopwatch _watch=Stopwatch.StartNew();

        public double Now=>_watch.Elapsed.TotalSeconds;
    }
}