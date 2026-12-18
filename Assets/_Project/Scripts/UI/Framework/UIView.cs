using System;
using UnityEngine;

namespace MergeTown.UI
{
    public abstract class UIView:MonoBehaviour
    {
        private UIPanel _panel;
        internal UIPanel Panel=>_panel;
        internal void Bind(UIPanel panel)
        {
            if(panel==null)throw new ArgumentNullException(nameof(panel));
            if(_panel!=null)throw new InvalidOperationException("UIView already bound");
            _panel=panel;
        }

        internal void Unbind()
        {
            _panel=null;
        }

        public virtual void OnShow()
        {
            gameObject.SetActive(true);
        }

        public virtual void OnHide()
        {
            gameObject.SetActive(false);
        }

        public virtual void OnRefresh(){ }

        protected virtual void OnDestroy()
        {
            _panel=null;    
        }
    }
}