using Cysharp.Threading.Tasks;

namespace MergeTown.UI
{
    public interface IUIService
    {
        UniTask<T> OpenAsync<T>
        (
            object args =null,
            UILayer? layer=null,
            int priority=0,
            bool queueIfBusy=false
        )
        where T:UIPanel,new();

        void Close<T>() where T:UIPanel;
        void Close(UIPanel panel);
        void CloseAll(UILayer layer);
        bool IsOpen<T>() where T:UIPanel;
        T GetPanel<T>() where T :UIPanel;
        void Prewarm<T>(int count=1)where T :UIPanel;
    }
}