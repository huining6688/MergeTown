using System;
using System.Collections.Generic;
using System.Diagnostics;
using MergeTown.Core.Timer;
using NUnit.Framework;

namespace MergeTown.Tests.Core
{
    public sealed class TimerServiceTests
    {
        // 所有测试都注入一个空错误处理器，避免默认 Debug.LogException 刷屏。
        private static TimerService NewService()
        {
            return new TimerService(_ => { });
        }

        // 1. 一次性计时器：到点触发一次，之后不再触发
        [Test]
        public void Schedule_Fires_Once_When_Time_Reaches_Due()
        {
            var svc = NewService();
            int fired = 0;

            svc.Schedule(1.0, () => fired++);

            svc.Tick(0, 0.5);
            Assert.AreEqual(0, fired, "0.5 秒时不应该触发");

            svc.Tick(0, 0.6);
            Assert.AreEqual(1, fired, "1.1 秒时应该触发一次");

            svc.Tick(0, 1.0);
            Assert.AreEqual(1, fired, "一次性计时器不应该再触发");
            Assert.AreEqual(0, svc.ActiveCount);
        }

        // 2. Cancel：取消后不触发，重复取消返回 false
        [Test]
        public void Cancel_Prevents_Firing()
        {
            var svc = NewService();
            int fired = 0;

            TimerHandle handle = svc.Schedule(1.0, () => fired++);

            Assert.IsTrue(svc.Cancel(handle));
            Assert.IsFalse(svc.Cancel(handle), "重复取消应该返回 false");

            svc.Tick(0, 2.0);
            Assert.AreEqual(0, fired);
            Assert.AreEqual(0, svc.ActiveCount);
        }

        // 3. Repeat：每 1 秒触发一次
        [Test]
        public void Repeat_Fires_At_Each_Interval()
        {
            var svc = NewService();
            int fired = 0;

            svc.Schedule(1.0, () => fired++, TimerFlags.Repeat, 1.0);

            svc.Tick(0, 3.5);
            Assert.AreEqual(3, fired, "1s/2s/3s 各触发一次");
            Assert.AreEqual(1, svc.ActiveCount, "还剩一个 4s 的条目");

            svc.Tick(0, 0.6);
            Assert.AreEqual(4, fired);
        }

        // 4. Repeat 回调里 Cancel 自己：只触发一次，且堆清空
        [Test]
        public void Repeat_Can_Cancel_Itself_Inside_Callback()
        {
            var svc = NewService();
            int fired = 0;
            TimerHandle handle = default;

            handle = svc.Schedule(1.0, () =>
            {
                fired++;
                svc.Cancel(handle);
            }, TimerFlags.Repeat, 1.0);

            svc.Tick(0, 10.0);

            Assert.AreEqual(1, fired, "第一次回调里取消后，不应该再触发");
            Assert.AreEqual(0, svc.ActiveCount);
        }

        // 5. 回调里 Schedule 新计时器：本轮不触发，下一轮触发
        [Test]
        public void Schedule_Inside_Callback_Takes_Effect_Next_Tick()
        {
            var svc = NewService();
            int secondFired = 0;

            svc.Schedule(1.0, () => svc.Schedule(0.5, () => secondFired++));

            svc.Tick(0, 1.0);
            Assert.AreEqual(0, secondFired, "新计时器到期时间是 1.5s，本轮还没到");

            svc.Tick(0, 0.6);
            Assert.AreEqual(1, secondFired);
        }

        // 6. 回调里取消另一个计时器：被取消的不会触发
        [Test]
        public void Cancel_Another_Timer_Inside_Callback()
        {
            var svc = NewService();
            int victimFired = 0;
            TimerHandle victim = default;

            svc.Schedule(1.0, () => svc.Cancel(victim));
            victim = svc.Schedule(2.0, () => victimFired++);

            svc.Tick(0, 3.0);

            Assert.AreEqual(0, victimFired, "1s 时被取消，2s 不应该触发");
        }

        // 7. 回调抛异常：异常被收集，后面的计时器仍然触发
        [Test]
        public void Callback_Exception_Does_Not_Stop_Other_Timers()
        {
            var errors = new List<Exception>();
            var svc = new TimerService(errors.Add);
            int secondFired = 0;

            svc.Schedule(1.0, () => throw new InvalidOperationException("boom"));
            svc.Schedule(1.0, () => secondFired++);

            Assert.DoesNotThrow(() => svc.Tick(0, 1.0));

            Assert.AreEqual(1, errors.Count);
            Assert.AreEqual(1, secondFired, "第一个回调抛异常，第二个仍应触发");
        }

        // 8. 参数校验：null 回调、Repeat 间隔 <= 0
        [Test]
        public void Schedule_Validates_Arguments()
        {
            var svc = NewService();

            Assert.Throws<ArgumentNullException>(() => svc.Schedule(1.0, null));
            Assert.Throws<ArgumentException>(() =>
                svc.Schedule(1.0, () => { }, TimerFlags.Repeat, 0));
        }

        // 9. FastForward：一次性计时器按离线时间补偿
        [Test]
        public void FastForward_Fires_Overdue_Timer()
        {
            var svc = NewService();
            int fired = 0;

            svc.Schedule(10.0, () => fired++);

            svc.FastForward(5.0);
            Assert.AreEqual(0, fired);

            svc.FastForward(6.0);
            Assert.AreEqual(1, fired);
            Assert.AreEqual(11.0, svc.Now, 1e-9);
        }

        // 10. 离线 3 小时恢复体力：业务在回调里截断到上限
        [Test]
        public void FastForward_Repeat_With_Business_Cap()
        {
            var svc = NewService();
            int stamina = 0;
            const int cap = 20;
            TimerHandle handle = default;

            handle = svc.Schedule(1.0, () =>
            {
                stamina++;
                if (stamina >= cap) svc.Cancel(handle);
            }, TimerFlags.Repeat, 1.0);

            svc.FastForward(3 * 3600);

            Assert.AreEqual(cap, stamina, "每秒恢复 1 点，3 小时应该刚好到上限 20");
            Assert.AreEqual(0, svc.ActiveCount);
        }

        // 11. 性能 sanity：1000 个计时器，每帧只 Peek
        [Test]
        public void Tick_With_1000_Timers_Is_Fast_Enough()
        {
            var svc = NewService();
            for (int i = 0; i < 1000; i++) svc.Schedule(10.0, () => { });

            // 热身，让 JIT 和堆扩容就绪
            svc.Tick(0, 0.016);

            const int ticks = 100;
            var sw = Stopwatch.StartNew();
            for (int i = 0; i < ticks; i++) svc.Tick(0, 0.001);
            sw.Stop();

            double avgMs = sw.Elapsed.TotalMilliseconds / ticks;
            TestContext.WriteLine(
                $"[TimerService] 1000 个计时器，平均每 Tick {avgMs:F4} ms（目标 < 0.5ms）");

            Assert.Less(avgMs, 1.0,
                "平均每 Tick 超过 1ms，检查 Tick 里是不是遍历了所有计时器");
        }
    }
}
