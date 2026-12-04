using UnityEngine;

namespace MergeTown.Core.Pool
{
    public interface IObjectPool
    {
        GameObject Prefab{get;}

        int CountActive{get;}
        int CountInactive{get;}
        int CountTotal{get;}
        int PeakActive{get;}
        int MaxSize{get;}

        void Prewarm(int count);
        GameObject Spawn(Transform parent=null);
        void Despawn(GameObject instance);
        void Clear();
    }
}