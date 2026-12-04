using System;
using System.Collections.Generic;
using UnityEngine;

namespace MergeTown.Core.Pool
{
    public sealed class ObjectPool:IObjectPool
    {
        private readonly GameObject _prefab;
        private readonly Transform _poolRoot;
        private readonly Stack<GameObject> _inactive=new Stack<GameObject>(16);
        private readonly HashSet<GameObject> _active=new HashSet<GameObject>();
        private readonly Dictionary<GameObject,IPoolable[]>_poolableCache=
            new Dictionary<GameObject,IPoolable[]>();
        //一个GameObject可以挂多个IPoolable的组件，各自负责一部分，比如一个负责ui，一个负责动画，一个负责数值
        
        private readonly int _maxSize;

        private readonly Action<GameObject> _destroy;
        private int _peakActive;

        public ObjectPool(GameObject prefab,Transform poolRoot,int maxSize=100,Action<GameObject> destroy =null)
        {
            if(prefab==null)throw new ArgumentNullException(nameof(prefab));
            if(poolRoot==null)throw new ArgumentNullException(nameof(poolRoot));
            if(maxSize<=0)throw new ArgumentOutOfRangeException(nameof(maxSize));
            _prefab=prefab;
            _poolRoot=poolRoot;
            _maxSize=maxSize;
            _destroy=destroy??(go=>UnityEngine.Object.Destroy(go));
        }

        //暴露的公开属性
        public GameObject Prefab=> _prefab;
        public int CountActive=> _active.Count;
        public int CountInactive=> _inactive.Count;
        public int CountTotal=> _active.Count+_inactive.Count;
        public int PeakActive=>_peakActive;
        public int MaxSize=>_maxSize;


        //预热
        public void Prewarm(int count)
        {
            if(count<0) return;
            int target=Math.Min(count,_maxSize-_inactive.Count);
            for( int i=0;i<target;++i)
            {
                var go=UnityEngine.Object.Instantiate(_prefab,_poolRoot);
                go.SetActive(false);
                _inactive.Push(go);
            }
        }

        //取出对象
        public GameObject Spawn(Transform parent =null)
        {

            GameObject go;
            if(_inactive.Count>0)
            {
                go=_inactive.Pop();
            }
            else
            {
                go=UnityEngine.Object.Instantiate(_prefab,_poolRoot);
            }

            go.transform.SetParent(parent,false);
            go.SetActive(true);
            
            _active.Add(go);
            if(_active.Count>_peakActive)_peakActive=_active.Count;
            InvokeCallbacks(go,true);
            return go;
        }
        

        public void Despawn(GameObject instance)
        {
            if(instance==null)return;

            if(!_active.Remove(instance))return;//instance移除失败，说明已归还，或者不是本池对象

            InvokeCallbacks(instance,false);
            instance.SetActive(false);
            instance.transform.SetParent(_poolRoot,false);

            if(_maxSize<=_inactive.Count)
            {
                _poolableCache.Remove(instance);
                _destroy (instance);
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

            foreach(var go in _active)
            {
                _poolableCache.Remove(go);
                _destroy(go);
            }

            _inactive.Clear();
            _active.Clear();
            _poolableCache.Clear();
            _peakActive=0;
        }

        //获取GameObject上所有实现了IPoolable接口的数组，也就是__poolableCache字典中的值
        private IPoolable[] GetPoolables(GameObject instance)
        {
            //先从字典里查找，物件第一次被池处理时，字典里不会有，但是后续的所有查找，只走这一步就可以返回了
            if(_poolableCache.TryGetValue(instance,out var cached)) return cached;

            var behaviours=instance.GetComponents<MonoBehaviour>();
            var list=new List<IPoolable>(behaviours.Length);
            for(int i=0;i<behaviours.Length;++i)
            {
                if(behaviours[i]is IPoolable poolable)list.Add(poolable);
            }

            var result=list.Count==0?Array.Empty<IPoolable>():list.ToArray();
            _poolableCache[instance]=result;
            return result;
        }
        private void InvokeCallbacks(GameObject instance,bool onSpawn)
        {
            var poolables=GetPoolables(instance);
            for(int i=0;i<poolables.Length;i++)
            {
                if(onSpawn)poolables[i].OnSpawn();
                else poolables[i].OnDespawn();

            }
        }
    }
}
