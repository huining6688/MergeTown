namespace MergeTown.Core.Event.Events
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