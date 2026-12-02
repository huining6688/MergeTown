using System;
using System.Collections.Generic;
using UnityEngine;

namespace MergeTown.Core.Pool
{
    /// <summary>
    /// 多池管理器：一个 Prefab 一个池。
    /// 不是 MonoBehaviour，由 GameBootstrap 创建并注册到 GameContext。
    /// </summary>
    public sealed class PoolManager : IDisposable
    {
        private readonly Dictionary<int, IObjectPool> _pools =
            new Dictionary<int, IObjectPool>();
        private readonly Action<GameObject> _destroy;

        private Transform _root;

        public PoolManager(Action<GameObject> destroy = null, string rootName = "__PoolRoot")
        {
            _destroy = destroy ?? (go => UnityEngine.Object.Destroy(go));

            var rootGo = new GameObject(rootName);
            rootGo.hideFlags = HideFlags.DontSave;   // 不写进场景文件
            _root = rootGo.transform;
        }

        public Transform Root => _root;

        public IObjectPool GetOrCreate(GameObject prefab, int maxSize = 100)
        {
            if (prefab == null) throw new ArgumentNullException(nameof(prefab));

            int key = prefab.GetInstanceID();
            if (_pools.TryGetValue(key, out var existing)) return existing;

            var created = new ObjectPool(prefab, _root, maxSize, _destroy);
            _pools.Add(key, created);
            return created;
        }

        public void ClearAll()
        {
            foreach (var pool in _pools.Values) pool.Clear();
            _pools.Clear();
        }

        public void Dispose()
        {
            ClearAll();

            if (_root != null)
            {
                _destroy(_root.gameObject);
                _root = null;
            }
        }
    }
}
