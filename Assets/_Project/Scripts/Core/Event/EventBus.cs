using System;
using System.Collections.Generic;
using UnityEngine;

namespace MergeTown.Core.Event
{
    public sealed class EventBus:IEventBus
    {
        private readonly Dictionary<Type,IEventChannel> _channels=
            new Dictionary<Type,IEventChannel>(16);
        private int _dispatchDepth;//判断是否处于派发中

        public bool WarnOnDispatchMutation{get;set;}=true;

        public IDisposable Subscribe<T>(Action<T> handler)where T: struct
        {
            if(handler==null) throw new ArgumentNullException(nameof(handler));

            var channel=GetOrCreateChannel<T>();

            if(WarnOnDispatchMutation&&_dispatchDepth>0)
            {
                Debug.LogWarning($"[EventBus]在派发过程中订阅{typeof(T).Name}；新订阅者本轮不会收到，下一轮生效。");
            }

            int slot=channel.Add(handler);
            return new Subscription(this,channel,slot,handler);
        }

        public void Publish<T>(in T evt)where T : struct
        {
            if(!_channels.TryGetValue(typeof(T),out var raw)) return;

            var channel=(EventChannel<T>)raw;
            _dispatchDepth++;
            try
            {
                channel.Invoke(in evt);
            }
            finally
            {
                --_dispatchDepth;
            }
        }

        public int GetHandlerCount<T>()where T : struct
        {
            return _channels.TryGetValue(typeof(T),out var channel)?
                channel.HandlerCount:0;
        }

        public void Clear()
        {
            foreach(var channel in _channels.Values)
            {
                channel.Clear();
            }
        }

        internal bool RemoveSubscription(IEventChannel channel,int slot,Delegate handler)
        {
            if(WarnOnDispatchMutation&&_dispatchDepth>0)
            {
                Debug.LogWarning("[EventBus]在派发过程退订；该handler本轮还可能用到");
            }

            return channel.Remove(slot,handler);
        }

        private EventChannel<T> GetOrCreateChannel<T>() where T:struct
        {
            if(_channels.TryGetValue(typeof(T),out var raw))
            {
                return (EventChannel<T>)raw;
            }

            var created =new EventChannel<T>();
            _channels[typeof(T)]=created;
            return created;
        }
    }
}