using System;

namespace MergeTown.Core.Event
{
    public interface IEventBus
    {
        IDisposable Subscribe<T>(Action<T> handler) where T :struct;

        void Publish<T>(in T evt) where T:struct;

        int GetHandlerCount<T>() where T :struct;

        void Clear();
    }
}