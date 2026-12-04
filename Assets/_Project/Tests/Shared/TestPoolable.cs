using MergeTown.Core.Pool;
using UnityEngine;

namespace MergeTown.Tests.Core
{
    /// <summary>
    /// 测试专用：实现 IPoolable，记录回调次数。
    /// 必须单独一个文件、类名和文件名一致，Unity 才能正常 AddComponent。
    /// </summary>
    public sealed class TestPoolable : MonoBehaviour, IPoolable
    {
        public int SpawnCount;
        public int DespawnCount;

        public void OnSpawn() => SpawnCount++;
        public void OnDespawn() => DespawnCount++;
    }
}
