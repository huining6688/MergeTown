using UnityEngine;

namespace MergeTown.Core.Pool
{
    /// <summary>
    /// 单个 Prefab 的对象池。
    /// 约定：Spawn/Despawn 只在主线程调用；Despawn 必须归还本池 Spawn 出来的实例。
    /// </summary>
    public interface IObjectPool
    {
        GameObject Prefab { get; }

        int CountActive { get; }
        int CountInactive { get; }
        int CountTotal { get; }
        int PeakActive { get; }
        int MaxSize { get; }

        /// <summary>预热 count 个，放到 inactive 栈里；不会超过 MaxSize。</summary>
        void Prewarm(int count);

        /// <summary>取一个实例；池空则 Instantiate。parent 可为 null。</summary>
        GameObject Spawn(Transform parent = null);

        /// <summary>归还一个实例；重复归还/非本池实例会被忽略。</summary>
        void Despawn(GameObject instance);

        /// <summary>销毁池里所有对象（包括 active），只在场景切换/退出时调用。</summary>
        void Clear();
    }
}
