using System;
using System.Collections.Generic;
using UnityEngine;

namespace MergeTown.Core.Pool
{
    /// <summary>
    /// 单个 Prefab 的对象池。
    /// 只使用 GameObject / Transform / Object，不继承 MonoBehaviour——
    /// Core 的架构测试会拒绝任何 MonoBehaviour。
    /// </summary>
    public sealed class ObjectPool : IObjectPool
    {
        private readonly GameObject _prefab;
        private readonly Transform _poolRoot;
        private readonly Stack<GameObject> _inactive = new Stack<GameObject>(16);
        private readonly HashSet<GameObject> _active = new HashSet<GameObject>();
        private readonly Dictionary<GameObject, IPoolable[]> _poolableCache =
            new Dictionary<GameObject, IPoolable[]>();

        private readonly int _maxSize;
        private readonly Action<GameObject> _destroy;

        private int _peakActive;

        /// <param name="destroy">
        /// 销毁策略。Play 模式默认 Object.Destroy；
        /// EditMode 测试必须注入 Object.DestroyImmediate，否则对象会残留到帧末。
        /// </param>
        public ObjectPool(GameObject prefab, Transform poolRoot, int maxSize = 100,
                          Action<GameObject> destroy = null)
        {
            if (prefab == null) throw new ArgumentNullException(nameof(prefab));
            if (poolRoot == null) throw new ArgumentNullException(nameof(poolRoot));
            if (maxSize <= 0) throw new ArgumentOutOfRangeException(nameof(maxSize));

            _prefab = prefab;
            _poolRoot = poolRoot;
            _maxSize = maxSize;
            _destroy = destroy ?? (go => UnityEngine.Object.Destroy(go));
        }

        public GameObject Prefab => _prefab;
        public int CountActive => _active.Count;
        public int CountInactive => _inactive.Count;
        public int CountTotal => _active.Count + _inactive.Count;
        public int PeakActive => _peakActive;
        public int MaxSize => _maxSize;

        public void Prewarm(int count)
        {
            if (count <= 0) return;

            // MaxSize 限制的是 inactive 缓存；预热不能把它撑爆。
            int target = Math.Min(count, _maxSize - _inactive.Count);
            for (int i = 0; i < target; i++)
            {
                var go = UnityEngine.Object.Instantiate(_prefab, _poolRoot);
                go.SetActive(false);
                _inactive.Push(go);
            }
        }

        public GameObject Spawn(Transform parent = null)
        {
            GameObject go;

            if (_inactive.Count > 0)
            {
                go = _inactive.Pop();
            }
            else
            {
                go = UnityEngine.Object.Instantiate(_prefab, _poolRoot);
            }

            // false：保持 localScale / localPosition，不被父节点缩放影响。
            go.transform.SetParent(parent, false);
            go.SetActive(true);

            _active.Add(go);
            if (_active.Count > _peakActive) _peakActive = _active.Count;

            InvokeCallbacks(go, true);
            return go;
        }

        public void Despawn(GameObject instance)
        {
            if (instance == null) return;

            // Remove 失败 = 重复归还，或者这个对象不是本池 Spawn 出来的。
            if (!_active.Remove(instance)) return;

            // 先回调：此时对象还是 active 的，组件可以正常访问。
            InvokeCallbacks(instance, false);

            instance.SetActive(false);
            instance.transform.SetParent(_poolRoot, false);

            if (_inactive.Count >= _maxSize)
            {
                _poolableCache.Remove(instance);
                _destroy(instance);
                return;
            }

            _inactive.Push(instance);
        }

        public void Clear()
        {
            foreach (var go in _inactive)
            {
                _poolableCache.Remove(go);
                _destroy(go);
            }

            foreach (var go in _active)
            {
                _poolableCache.Remove(go);
                _destroy(go);
            }

            _inactive.Clear();
            _active.Clear();
            _poolableCache.Clear();
            _peakActive = 0;
        }

        private void InvokeCallbacks(GameObject instance, bool onSpawn)
        {
            var poolables = GetPoolables(instance);
            for (int i = 0; i < poolables.Length; i++)
            {
                if (onSpawn) poolables[i].OnSpawn();
                else poolables[i].OnDespawn();
            }
        }

        /// <summary>
        /// 每个实例只查一次组件，结果缓存。
        /// 不在每次 Spawn/Despawn 调 GetComponents，是为了避免每次分配一个数组——
        /// 对象池本身不能成为新的 GC 来源。
        /// </summary>
        private IPoolable[] GetPoolables(GameObject instance)
        {
            if (_poolableCache.TryGetValue(instance, out var cached)) return cached;

            var behaviours = instance.GetComponents<MonoBehaviour>();
            var list = new List<IPoolable>(behaviours.Length);
            for (int i = 0; i < behaviours.Length; i++)
            {
                if (behaviours[i] is IPoolable poolable) list.Add(poolable);
            }

            var result = list.Count == 0 ? Array.Empty<IPoolable>() : list.ToArray();
            _poolableCache[instance] = result;
            return result;
        }
    }
}
