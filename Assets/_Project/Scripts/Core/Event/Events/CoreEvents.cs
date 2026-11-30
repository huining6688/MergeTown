namespace MergeTown.Core.Event
{
    public readonly struct AppStartedEvent
    {
        public readonly double StartTime;
        public AppStartedEvent(double startTime)
        {
            StartTime=startTime;
        }
    }
}