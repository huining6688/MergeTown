using System;

namespace MergeTown.Core.Save
{
    public interface ISaveService
    {
        T Load<T>()where T:class,ISaveData,new ();

        void Save(ISaveData data);
        void Delete();
        event Action<ISaveData> Saved;
    }
}