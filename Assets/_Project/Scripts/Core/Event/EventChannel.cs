using System;
using System.Collections.Generic;

namespace MergeTown.Core.Event
{
    internal sealed class EventChannel<T>:IEventChannel where T : struct
    {
        private readonly List<Action<T>>_handlers=new List<Action<T>>(8);
        private readonly Stack<List<Action<T>>> _bufferPool = new Stack<List<Action<T>>>(4);
        private readonly Stack<int>_freeSlots=new Stack<int>();

        //记录有效的活着的订阅者数量
        private int _liveCount;

        //提供给外界一个调用只读变量的方法
        public int HandlerCount=>_liveCount;

        //订阅一个handler，返回它占用的槽位下标
        public int Add(Action<T> handler)
        {
            int slot;
            //还有空闲槽
            if(_freeSlots.Count>0)
            {
                slot=_freeSlots.Pop();
                _handlers[slot]=handler;
            }
            else
            {
                slot=_handlers.Count;
                _handlers.Add(handler);
            }

            _liveCount++;
            return slot;
        }

        //按槽位退订
        public bool Remove(int slot,Delegate handler)
        {
            if((uint)slot>=(uint)_handlers.Count) return false;
            var current=_handlers[slot];
            if(current==null||!ReferenceEquals(current,handler))return false;

            _handlers[slot]=null;
            _freeSlots.Push(slot);
            _liveCount--;
            return true;
        }

        //派发事件
        public void Invoke(in T evt)
        {
            List<Action<T>> buffer=_bufferPool.Count>0?_bufferPool.Pop():new List<Action<T>>(8);

            try
            {
                buffer.Clear();
                for(int i=0;i<_handlers.Count;i++)
                {
                    var h=_handlers[i];
                    if(h!=null)buffer.Add(h);
                }

                for(int i=0;i<buffer.Count;i++)
                {
                    buffer[i].Invoke(evt);
                }
            }
            finally
            {
                buffer.Clear();
                _bufferPool.Push(buffer);
            }

        }

        public void Clear()
        {
            _handlers.Clear();
            _freeSlots.Clear();
            _liveCount=0;
        }

    }
}
