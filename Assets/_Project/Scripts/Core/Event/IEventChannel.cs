using System;

namespace MergeTown.Core.Event
{
    public interface IEventChannel
    {
        //当前活着的订阅者数量
        int HandlerCount{get;}//只读的一个属性

        //按照槽位退订
        bool Remove(int slot,Delegate handler);

        //清空所有订阅
        void Clear();
    }
}
