using System;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace MergeTown.UI
{
    public abstract class UIPanel
    {
        protected UIPanelContext Ctx{get;private set;}

        internal void Attach(UIPanelContext ctx)
        {
            if(ctx==null)throw new ArgumentNullException(nameof(ctx));
            if(Ctx!=null)throw new InvalidOperationException("UIPanel already attached");
            Ctx=ctx;
        }

        public virtual UniTask OnCreateAsync(CancellationToken ct)=>UniTask.CompletedTask;
        public virtual void OnShow(object args){}
        public virtual void OnHide(){}
        public virtual void OnDestroy(){}
        public virtual void OnRefresh(){}
    }
}