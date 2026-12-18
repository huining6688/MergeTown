using System;
using MergeTown.Core.Event;

namespace MergeTown.UI
{
    public sealed class UIPanelContext
    {
        public IUIService UI{get;}
        public IEventBus Events{get;}
        public UIView View{get;private set;}

        public UIPanelContext(IUIService ui,IEventBus events)
        {
            UI=ui??throw new ArgumentNullException(nameof(ui));
            Events=events??throw new ArgumentNullException(nameof(events));
        }

        internal void BindView(UIView view)
        {
            if(view==null)throw new ArgumentNullException(nameof(view));
            if(View!=null)throw new InvalidOperationException("UIView already bound");
            View=view;
        }
    }
}