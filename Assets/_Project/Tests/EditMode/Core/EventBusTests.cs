using System;
using System.Collections.Generic;
using MergeTown.Core.Event;
using NUnit.Framework;

namespace MergeTown.Tests.Core
{
    public sealed class EventBusTests
    {
        /// <summary>测试专用事件：只带一个整数值。</summary>
        private readonly struct PingEvent
        {
            public readonly int Value;

            public PingEvent(int value)
            {
                Value = value;
            }
        }

        // ─────────────────────────────────────────────────────────────
        // 1. 订阅后 Publish，能收到
        // ─────────────────────────────────────────────────────────────
        [Test]
        public void Publish_Reaches_Subscriber()
        {
            var bus = new EventBus();
            int received = 0;

            bus.Subscribe<PingEvent>(e => received = e.Value);
            bus.Publish(new PingEvent(42));

            Assert.AreEqual(42, received);
        }

        // ─────────────────────────────────────────────────────────────
        // 2. 3 个订阅者都收到，且顺序 = 订阅顺序
        //    （用从未退订过的订阅者，避开槽位复用导致的顺序变化）
        // ─────────────────────────────────────────────────────────────
        [Test]
        public void Three_Subscribers_Receive_In_Subscription_Order()
        {
            var bus = new EventBus();
            var order = new List<int>();

            bus.Subscribe<PingEvent>(_ => order.Add(1));
            bus.Subscribe<PingEvent>(_ => order.Add(2));
            bus.Subscribe<PingEvent>(_ => order.Add(3));

            bus.Publish(new PingEvent(0));

            CollectionAssert.AreEqual(new[] { 1, 2, 3 }, order);
        }

        // ─────────────────────────────────────────────────────────────
        // 3. Dispose 之后收不到
        // ─────────────────────────────────────────────────────────────
        [Test]
        public void Dispose_Stops_Receiving()
        {
            var bus = new EventBus();
            int received = 0;

            var sub = bus.Subscribe<PingEvent>(_ => received++);
            sub.Dispose();

            bus.Publish(new PingEvent(0));

            Assert.AreEqual(0, received);
            Assert.AreEqual(0, bus.GetHandlerCount<PingEvent>());
        }

        // ─────────────────────────────────────────────────────────────
        // 4. 派发中订阅新 handler：本轮不触发，下一轮才触发
        // ─────────────────────────────────────────────────────────────
        [Test]
        public void Subscribe_During_Dispatch_Takes_Effect_Next_Publish()
        {
            var bus = new EventBus();
            bus.WarnOnDispatchMutation = false;   // 本条会触发告警，测试里关掉免得刷屏
            int lateReceived = 0;
            bool alreadySubscribed = false;

            bus.Subscribe<PingEvent>(_ =>
            {
                if (alreadySubscribed) return;
                alreadySubscribed = true;

                // 在回调里订阅"第二个" handler
                bus.Subscribe<PingEvent>(__ => lateReceived++);
            });

            bus.Publish(new PingEvent(1));
            Assert.AreEqual(0, lateReceived, "本轮不应该收到");

            bus.Publish(new PingEvent(2));
            Assert.AreEqual(1, lateReceived, "下一轮应该收到");
        }

        // ─────────────────────────────────────────────────────────────
        // 5. 派发中退订：不崩；之后不再收到
        // ─────────────────────────────────────────────────────────────
        [Test]
        public void Dispose_During_Dispatch_Does_Not_Throw()
        {
            var bus = new EventBus();
            bus.WarnOnDispatchMutation = false;
            int received = 0;
            IDisposable victim = null;

            // 第一个订阅者负责退订第二个
            bus.Subscribe<PingEvent>(_ => victim.Dispose());
            victim = bus.Subscribe<PingEvent>(_ => received++);

            Assert.DoesNotThrow(() => bus.Publish(new PingEvent(1)));

            // 注意：本轮 victim 可能已经收到了（它还在快照里）——这是文档 §5③ 说明的语义。
            int afterFirstDispatch = received;

            bus.Publish(new PingEvent(2));
            Assert.AreEqual(afterFirstDispatch, received, "退订之后不应该再收到");
        }

        // ─────────────────────────────────────────────────────────────
        // 6. Clear 之后全部收不到，HandlerCount == 0
        // ─────────────────────────────────────────────────────────────
        [Test]
        public void Clear_Removes_All_Subscriptions()
        {
            var bus = new EventBus();
            int received = 0;

            bus.Subscribe<PingEvent>(_ => received++);
            bus.Subscribe<PingEvent>(_ => received++);

            Assert.AreEqual(2, bus.GetHandlerCount<PingEvent>());

            bus.Clear();

            Assert.AreEqual(0, bus.GetHandlerCount<PingEvent>());

            bus.Publish(new PingEvent(0));
            Assert.AreEqual(0, received);
        }

        // ─────────────────────────────────────────────────────────────
        // 7. 同一个 handler 订阅两次 → 收到两次；退掉其中一个 → 只收到一次
        // ─────────────────────────────────────────────────────────────
        [Test]
        public void Same_Handler_Subscribed_Twice_Receives_Twice()
        {
            var bus = new EventBus();
            int received = 0;
            Action<PingEvent> handler = _ => received++;

            var first = bus.Subscribe(handler);
            bus.Subscribe(handler);

            bus.Publish(new PingEvent(0));
            Assert.AreEqual(2, received, "订阅两次应该收到两次");

            first.Dispose();

            bus.Publish(new PingEvent(0));
            Assert.AreEqual(3, received, "退掉其中一个后只应该再收到一次");
        }

        // ─────────────────────────────────────────────────────────────
        // 8. 连续 Publish 10000 次，GC 分配 < 1KB
        // ─────────────────────────────────────────────────────────────
        [Test]
        public void Publish_Does_Not_Allocate()
        {
            var bus = new EventBus();
            int sum = 0;
            bus.Subscribe<PingEvent>(e => sum += e.Value);

            // 热身：让 List 扩容、JIT、委托缓存都就绪，别把一次性开销算进结果
            bus.Publish(new PingEvent(1));

            long before = GC.GetAllocatedBytesForCurrentThread();

            for (int i = 0; i < 10000; i++)
            {
                bus.Publish(new PingEvent(i));
            }

            long after = GC.GetAllocatedBytesForCurrentThread();
            long allocated = after - before;

            UnityEngine.Debug.Log($"[EventBus] 10000 次 Publish 分配 {allocated} 字节");

            Assert.Less(allocated, 1024, $"Publish 热路径产生了 {allocated} 字节分配，检查是否在派发里 new 了对象");
        }

        // ─────────────────────────────────────────────────────────────
        // 9. 重入派发：回调里再次 Publish 同类事件，不能破坏外层快照
        //    旧实现（单缓冲字段）在这里会让 C 永远收不到。
        // ─────────────────────────────────────────────────────────────
        [Test]
        public void Reentrant_Publish_Does_Not_Break_Outer_Snapshot()
        {
            var bus = new EventBus();
            bus.WarnOnDispatchMutation = false;   // 本条会在派发中退订，关掉告警
            var order = new List<string>();
            bool reentered = false;
            IDisposable victim = null;

            // 槽位 0：A —— 第一次收到时先退订 C，再重入 Publish 一次
            bus.Subscribe<PingEvent>(_ =>
            {
                order.Add("A");
                if (reentered) return;
                reentered = true;

                victim.Dispose();                    // 内层快照里不会再有 C
                bus.Publish(new PingEvent(1));       // ← 重入同一个通道
            });
            bus.Subscribe<PingEvent>(_ => order.Add("B"));
            victim = bus.Subscribe<PingEvent>(_ => order.Add("C"));

            bus.Publish(new PingEvent(0));

            // 外层快照是 [A, B, C]：即使 C 在派发中被退订，本轮仍应收到。
            // 正确顺序：A(外层) → A,B(内层) → B,C(外层继续)
            CollectionAssert.AreEqual(new[] { "A", "A", "B", "B", "C" }, order);
        }
    }
}
