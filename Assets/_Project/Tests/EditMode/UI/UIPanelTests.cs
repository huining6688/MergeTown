using System;
using System.Reflection;
using System.Threading;
using Cysharp.Threading.Tasks;
using MergeTown.Core.Event;
using MergeTown.UI;
using NUnit.Framework;
using UnityEngine;

namespace MergeTown.Tests.UI
{
    public sealed class UIPanelTests
    {
        private sealed class FakeUIService : IUIService
        {
            public UIPanel LastClosed { get; private set; }

            public UniTask<T> OpenAsync<T>(
                object args = null,
                UILayer? layer = null,
                int priority = 0,
                bool queueIfBusy = false) where T : UIPanel, new()
            {
                throw new NotSupportedException();
            }

            public void Close<T>() where T : UIPanel => throw new NotSupportedException();
            public void Close(UIPanel panel) => LastClosed = panel;
            public void CloseAll(UILayer layer) => throw new NotSupportedException();
            public bool IsOpen<T>() where T : UIPanel => false;
            public T GetPanel<T>() where T : UIPanel => throw new NotSupportedException();
            public void Prewarm<T>(int count = 1) where T : UIPanel { }
        }

        private sealed class TestPanel : UIPanel
        {
            public UIPanelContext ExposedContext => Ctx;
            public int CreateCalls { get; private set; }
            public int ShowCalls { get; private set; }
            public int HideCalls { get; private set; }
            public int RefreshCalls { get; private set; }
            public int DestroyCalls { get; private set; }
            public object LastShowArgs { get; private set; }

            public override UniTask OnCreateAsync(CancellationToken ct)
            {
                CreateCalls++;
                return UniTask.CompletedTask;
            }

            public override void OnShow(object args)
            {
                ShowCalls++;
                LastShowArgs = args;
            }

            public override void OnHide() => HideCalls++;
            public override void OnRefresh() => RefreshCalls++;
            public override void OnDestroy() => DestroyCalls++;

            public void CloseSelf() => Ctx.UI.Close(this);
        }

        private sealed class BarePanel : UIPanel { }

        private static UIPanelContext NewContext(FakeUIService ui = null)
        {
            return new UIPanelContext(ui ?? new FakeUIService(), new EventBus());
        }

        // 1. Attach 只能成功一次
        [Test]
        public void Attach_Requires_Context_And_Rejects_Second_Attach()
        {
            var panel = new TestPanel();
            var ctx = NewContext();

            Assert.Throws<ArgumentNullException>(() => panel.Attach(null));
            panel.Attach(ctx);
            Assert.AreSame(ctx, panel.ExposedContext);
            Assert.Throws<InvalidOperationException>(() => panel.Attach(ctx));
        }

        // 2. 生命周期钩子都是 virtual；默认创建完成、重写创建会执行
        [Test]
        public void Lifecycle_Hooks_Are_Virtual_And_Calls_Run()
        {
            foreach (string name in new[]
            {
                "OnCreateAsync", "OnShow", "OnHide", "OnDestroy", "OnRefresh"
            })
            {
                MethodInfo method = typeof(UIPanel).GetMethod(name);
                Assert.IsNotNull(method, name);
                Assert.IsTrue(method.IsVirtual, name);
            }

            var bare = new BarePanel();
            bare.OnCreateAsync(CancellationToken.None).GetAwaiter().GetResult();

            var panel = new TestPanel();
            panel.OnCreateAsync(CancellationToken.None).GetAwaiter().GetResult();
            panel.OnShow("args");
            panel.OnHide();
            panel.OnRefresh();
            panel.OnDestroy();

            Assert.AreEqual(1, panel.CreateCalls);
            Assert.AreEqual(1, panel.ShowCalls);
            Assert.AreEqual("args", panel.LastShowArgs);
            Assert.AreEqual(1, panel.HideCalls);
            Assert.AreEqual(1, panel.RefreshCalls);
            Assert.AreEqual(1, panel.DestroyCalls);
        }

        // 3. 面板通过 Ctx.UI 关闭自己
        [Test]
        public void Panel_Close_Uses_Context_UIService()
        {
            var ui = new FakeUIService();
            var panel = new TestPanel();
            panel.Attach(NewContext(ui));

            panel.CloseSelf();

            Assert.AreSame(panel, ui.LastClosed);
        }

        // 4. Context 必须注入 UI 和 Events
        [Test]
        public void PanelContext_Requires_UI_And_Events()
        {
            var ui = new FakeUIService();

            Assert.Throws<ArgumentNullException>(
                () => new UIPanelContext(null, new EventBus()));
            Assert.Throws<ArgumentNullException>(
                () => new UIPanelContext(ui, null));
        }

        // 5. Ctx.View 只能绑定一次
        [Test]
        public void PanelContext_BindView_Only_Once()
        {
            var go = new GameObject("BindViewTest");
            try
            {
                var view = go.AddComponent<TestView>();
                var ctx = NewContext();

                Assert.Throws<ArgumentNullException>(() => ctx.BindView(null));
                ctx.BindView(view);
                Assert.AreSame(view, ctx.View);
                Assert.Throws<InvalidOperationException>(() => ctx.BindView(view));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        // 6. UIView 的 Bind/Unbind 必须成对，Unbind 后可以复用
        [Test]
        public void UIView_Bind_Is_One_To_One_And_Unbind_Allows_Rebind()
        {
            var go = new GameObject("BindTest");
            try
            {
                var view = go.AddComponent<TestView>();
                var panelA = new TestPanel();
                var panelB = new TestPanel();

                view.Bind(panelA);
                Assert.AreSame(panelA, view.Panel);
                Assert.Throws<InvalidOperationException>(() => view.Bind(panelB));

                view.Unbind();
                Assert.IsNull(view.Panel);
                view.Bind(panelB);
                Assert.AreSame(panelB, view.Panel);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        // 7. View 只负责显隐根物体
        [Test]
        public void UIView_OnShow_Hide_Toggles_GameObject_Active()
        {
            var go = new GameObject("ShowHideTest");
            try
            {
                go.SetActive(false);
                var view = go.AddComponent<TestView>();

                view.OnShow();
                Assert.IsTrue(go.activeSelf);

                view.OnHide();
                Assert.IsFalse(go.activeSelf);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        // 8. 六层枚举值与设计一致
        [Test]
        public void UILayer_Values_Match_Layer_Design()
        {
            Assert.AreEqual(0, (int)UILayer.Scene);
            Assert.AreEqual(100, (int)UILayer.Normal);
            Assert.AreEqual(200, (int)UILayer.Popup);
            Assert.AreEqual(300, (int)UILayer.Toast);
            Assert.AreEqual(400, (int)UILayer.Loading);
            Assert.AreEqual(500, (int)UILayer.Guide);
        }
    }
}
