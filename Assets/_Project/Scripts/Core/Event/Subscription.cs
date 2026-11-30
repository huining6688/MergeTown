using System;

//这个类相当于订阅的小票，订阅成功之后返回，退订时拿者小片退订
namespace MergeTown.Core.Event
{
    public sealed class Subscription:IDisposable
    {
        private EventBus _bus;
        private IEventChannel _channel;
        private readonly int _slot;
        private readonly Delegate _handler;

        internal Subscription(EventBus bus,IEventChannel channel,int slot,Delegate handler)
        {
            _bus=bus;
            _channel=channel;
            _handler=handler;
            _slot=slot;
        }

        public bool IsDisposed=>_channel==null;

        public void Dispose()
        {
            if(_channel==null)return;

            _bus.RemoveSubscription(_channel,_slot,_handler);
            _channel=null;
            _bus=null;
        }

    }
}