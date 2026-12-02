namespace MergeTown.Core.Pool
{
    /// <summary>
    /// 池对象的生命周期回调。
    /// 由挂在对象根节点上的 MonoBehaviour 实现；池不关心具体类型。
    /// </summary>
    public interface IPoolable
    {
        /// <summary>从池里取出、激活之后调用。在这里重置状态。</summary>
        void OnSpawn();

        /// <summary>归还、停用之前调用。在这里清理状态/退订。</summary>
        void OnDespawn();
    }
}
