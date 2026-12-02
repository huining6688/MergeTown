using System;
using System.Collections.Generic;
using MergeTown.Core.Pool;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MergeTown.Tests.Core
{
    public sealed class ObjectPoolTests
    {
        private GameObject _prefab;
        private GameObject _root;
        private ObjectPool _pool;
        private readonly List<GameObject> _extra = new List<GameObject>();

        [SetUp]
        public void SetUp()
        {
            _prefab = new GameObject("PoolPrefab");
            _prefab.AddComponent<TestPoolable>();

            _root = new GameObject("PoolRoot");
            _pool = null;
        }

        [TearDown]
        public void TearDown()
        {
            if (_pool != null)
            {
                _pool.Clear();
                _pool = null;
            }

            for (int i = 0; i < _extra.Count; i++)
            {
                if (_extra[i] != null) Object.DestroyImmediate(_extra[i]);
            }
            _extra.Clear();

            if (_prefab != null) Object.DestroyImmediate(_prefab);
            if (_root != null) Object.DestroyImmediate(_root);
        }

        private ObjectPool CreatePool(int maxSize = 100, Action<GameObject> destroy = null)
        {
            // EditMode 里必须用 DestroyImmediate，否则对象要等帧末才销毁，测试互相污染。
            _pool = new ObjectPool(_prefab, _root.transform, maxSize,
                destroy ?? (go => Object.DestroyImmediate(go)));
            return _pool;
        }

        // 1. Spawn 返回非 null，active +1
        [Test]
        public void Spawn_Increments_Active()
        {
            var pool = CreatePool();

            var go = pool.Spawn();

            Assert.IsNotNull(go);
            Assert.AreEqual(1, pool.CountActive);
            Assert.AreEqual(0, pool.CountInactive);
        }

        // 2. Despawn 后再 Spawn 复用同一个实例
        [Test]
        public void Despawn_Then_Spawn_Reuses_Same_Instance()
        {
            var pool = CreatePool();

            var first = pool.Spawn();
            int id = first.GetInstanceID();

            pool.Despawn(first);
            var second = pool.Spawn();

            Assert.AreEqual(id, second.GetInstanceID());
            Assert.AreEqual(1, pool.CountActive);
            Assert.AreEqual(0, pool.CountInactive);
        }

        // 3. Prewarm 创建 inactive，不增加 active
        [Test]
        public void Prewarm_Creates_Inactive_Instances()
        {
            var pool = CreatePool();

            pool.Prewarm(10);

            Assert.AreEqual(10, pool.CountInactive);
            Assert.AreEqual(0, pool.CountActive);
            Assert.AreEqual(10, pool.CountTotal);

            pool.Spawn();
            Assert.AreEqual(9, pool.CountInactive);
            Assert.AreEqual(1, pool.CountActive);
        }

        // 4. 超过 MaxSize 的归还直接销毁，inactive 不超上限
        [Test]
        public void Despawn_Over_MaxSize_Destroys_Instance()
        {
            int destroyed = 0;
            var pool = CreatePool(2, go =>
            {
                destroyed++;
                Object.DestroyImmediate(go);
            });

            var a = pool.Spawn();
            var b = pool.Spawn();
            var c = pool.Spawn();

            pool.Despawn(a);
            pool.Despawn(b);
            pool.Despawn(c);

            Assert.AreEqual(2, pool.CountInactive);
            Assert.AreEqual(0, pool.CountActive);
            Assert.AreEqual(1, destroyed);
            Assert.AreEqual(2, pool.CountTotal);
        }

        // 5. OnSpawn / OnDespawn 各调用一次，复用后再次调用 OnSpawn
        [Test]
        public void Spawn_And_Despawn_Invoke_Poolable_Callbacks()
        {
            var pool = CreatePool();

            var go = pool.Spawn();
            var poolable = go.GetComponent<TestPoolable>();

            Assert.AreEqual(1, poolable.SpawnCount);
            Assert.AreEqual(0, poolable.DespawnCount);

            pool.Despawn(go);
            Assert.AreEqual(1, poolable.DespawnCount);

            var again = pool.Spawn();
            Assert.AreSame(go, again);
            Assert.AreEqual(2, poolable.SpawnCount);
            Assert.AreEqual(1, poolable.DespawnCount);
        }

        // 6. 重复 Despawn 被忽略，不会被入栈两次
        [Test]
        public void Double_Despawn_Is_Ignored()
        {
            var pool = CreatePool();
            var go = pool.Spawn();

            pool.Despawn(go);
            pool.Despawn(go);

            Assert.AreEqual(1, pool.CountInactive);
            Assert.AreEqual(1, go.GetComponent<TestPoolable>().DespawnCount);
        }

        // 7. Spawn 会挂到调用方指定的父节点下
        [Test]
        public void Spawn_Sets_Parent()
        {
            var parent = new GameObject("Parent");
            _extra.Add(parent);

            var go = CreatePool().Spawn(parent.transform);

            Assert.AreSame(parent.transform, go.transform.parent);
        }

        // 8. Clear 销毁 active + inactive
        [Test]
        public void Clear_Destroys_All_Instances()
        {
            var pool = CreatePool();

            var active = pool.Spawn();
            pool.Prewarm(2);

            Assert.AreEqual(1, pool.CountActive);
            Assert.AreEqual(2, pool.CountInactive);

            pool.Clear();

            Assert.AreEqual(0, pool.CountActive);
            Assert.AreEqual(0, pool.CountInactive);
            Assert.AreEqual(0, pool.CountTotal);
            Assert.IsTrue(active == null, "active 对象应该已经被销毁");
        }

        // 9. PoolManager 对同一个 Prefab 复用同一个池
        [Test]
        public void PoolManager_Reuses_Pool_For_Same_Prefab()
        {
            using (var manager = new PoolManager(go => Object.DestroyImmediate(go)))
            {
                var first = manager.GetOrCreate(_prefab);
                var second = manager.GetOrCreate(_prefab);

                Assert.AreSame(first, second);
            }
        }

        // 10. 不同 Prefab 得到不同的池
        [Test]
        public void PoolManager_Creates_Separate_Pools_For_Different_Prefabs()
        {
            var other = new GameObject("OtherPrefab");
            _extra.Add(other);

            using (var manager = new PoolManager(go => Object.DestroyImmediate(go)))
            {
                var first = manager.GetOrCreate(_prefab);
                var second = manager.GetOrCreate(other);

                Assert.AreNotSame(first, second);
            }
        }

        // 11. PoolManager.ClearAll 清空所有池
        [Test]
        public void PoolManager_ClearAll_Resets_Pools()
        {
            using (var manager = new PoolManager(go => Object.DestroyImmediate(go)))
            {
                var pool = manager.GetOrCreate(_prefab);
                pool.Spawn();
                pool.Prewarm(2);

                manager.ClearAll();

                Assert.AreEqual(0, pool.CountActive);
                Assert.AreEqual(0, pool.CountInactive);
            }
        }

        // 12. 非法参数
        [Test]
        public void Constructor_Validates_Arguments()
        {
            Assert.Throws<ArgumentNullException>(() => new ObjectPool(null, _root.transform));
            Assert.Throws<ArgumentNullException>(() => new ObjectPool(_prefab, null));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ObjectPool(_prefab, _root.transform, 0));
        }
    }
}
