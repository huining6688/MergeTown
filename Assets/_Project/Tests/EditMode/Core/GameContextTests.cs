using System;
using MergeTown.Core.DI;
using MergeTown.Core.Event;
using NUnit.Framework;

namespace MergeTown.Tests.Core
{
    public sealed class GameContextTests
    {
        private sealed class DummyService { }

        // 1. 注册后能按同一类型取回同一个实例
        [Test]
        public void Register_And_Get_Returns_Same_Instance()
        {
            var context = new GameContext();
            var service = new DummyService();

            context.Register(service);

            Assert.AreSame(service, context.Get<DummyService>());
            Assert.AreEqual(1, context.Count);
        }

        // 2. 未注册时 Get 抛带类型名的异常
        [Test]
        public void Get_Unregistered_Throws_With_Type_Name()
        {
            var context = new GameContext();

            var ex = Assert.Throws<InvalidOperationException>(
                () => context.Get<DummyService>());

            StringAssert.Contains("DummyService", ex.Message);
        }

        // 3. TryGet 不抛异常
        [Test]
        public void TryGet_Returns_False_For_Missing()
        {
            var context = new GameContext();

            Assert.IsFalse(context.TryGet<DummyService>(out var service));
            Assert.IsNull(service);
        }

        // 4. 重复注册抛异常，避免静默覆盖
        [Test]
        public void Duplicate_Registration_Throws()
        {
            var context = new GameContext();
            var service = new DummyService();
            context.Register(service);

            Assert.Throws<InvalidOperationException>(
                () => context.Register(service));
        }

        // 5. 注册 null 抛 ArgumentNullException
        [Test]
        public void Register_Null_Throws()
        {
            var context = new GameContext();

            Assert.Throws<ArgumentNullException>(
                () => context.Register<DummyService>(null));
        }

        // 6. Clear 后取不到，Count 归零
        [Test]
        public void Clear_Removes_All_Services()
        {
            var context = new GameContext();
            context.Register(new DummyService());

            context.Clear();

            Assert.AreEqual(0, context.Count);
            Assert.IsFalse(context.TryGet<DummyService>(out _));
        }

        // 7. 按接口注册，按接口解析
        [Test]
        public void Register_By_Interface_Resolves_By_Interface()
        {
            var context = new GameContext();
            var bus = new EventBus();

            context.Register<IEventBus>(bus);

            Assert.AreSame(bus, context.Get<IEventBus>());
        }
    }
}
