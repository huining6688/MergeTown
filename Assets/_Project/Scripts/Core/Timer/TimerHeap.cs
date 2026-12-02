using System;
using System.Collections.Generic;
using Codice.CM.WorkspaceServer.Lock;

namespace MergeTown.Core.Timer
{
    public sealed class TimerHeap
    {
        private readonly List<TimerEntry> _items = new List<TimerEntry>(64);
        private readonly Dictionary<int,int> _indexById=new Dictionary<int,int>(64);

        public int Count=>_items.Count;
        public bool IsEmpty=>_items.Count==0;

        public TimerEntry Peek()
        {
            if(Count==0)
            {
                throw new InvalidOperationException("TimerHeap is Empty!");
            }
             return _items[0];
        }

        public void Push(TimerEntry entry)
        {
            if(_indexById.ContainsKey(entry.Id))
                throw new InvalidOperationException($"Duplicate Timer Id!");

            _indexById.Add(entry.Id,_items.Count);
            _items.Add(entry);
            SiftUp(_items.Count-1);
        }

        public TimerEntry Pop()
        {
            if(_items.Count==0)
            {
                throw new InvalidOperationException("TimerHeap is empty!");
            }

            var root=_items[0];
            RemoveAt(0);
            return root;
        }
        //删除指定id的计时器：先根据_indexById和id找到在堆中的具体下标，调用removeAt方法删除
        public bool Remove(int id)
        {
            return _indexById.TryGetValue(id,out int index)&&RemoveAt(index);
        }

        public bool Contains(int id)=>_indexById.ContainsKey(id);

        //根据堆下标删除堆中的元素
        public bool RemoveAt(int index)
        {
            if((uint)index>=(uint)_items.Count)return false;

            int last=_items.Count-1;
            _indexById.Remove(_items[index].Id);//Remove函数是Dictionary中的，不上面自己编写的那个
            if(last!=index)//如果删除的不是最后一个元素
            {
                _items[index]=_items[last];
                _indexById[_items[index].Id]=index;
            }
            _items.RemoveAt(last);

            if(index<_items.Count)
            {
                if(index>0&&Less(index,Parent(index))) SiftUp(index);
                else SiftDown(index);
            }

            return true;
        }

        private void SiftUp(int i)
        {
            while(i>0)//只要比父节点小就和父节点交换
            {
                int parent=Parent(i);
                if(!Less(i,parent))break;
                Swap(i,parent);
                i=parent;
            }
        }

         private void SiftDown(int i)
        {
            int last=_items.Count;
            while(true)
            {
                int left=i*2+1;
                int right=left+1;
                int smallest=i;

                if(left<last&&Less(left,smallest)) smallest=left;
                if(right<last&&Less(right,smallest)) smallest=right;
                if(smallest==i)break;

                Swap(i,smallest);
                i=smallest;
            }
        }

          private bool Less(int a,int b)
        {
            double ta=_items[a].DueTime;
            double tb=_items[b].DueTime;

            if(ta!=tb)return ta<tb;
            return _items[a].Id<_items[b].Id;//一样大的id小的先走
        }

          private void Swap(int a,int b)
        {
            (_items[a],_items[b])=(_items[b],_items[a]);
            _indexById[_items[a].Id]=a;
            _indexById[_items[b].Id]=b;
        }

        private static int Parent(int i)=>(i-1)>>1;

         internal bool ValidateInvariant()
        {
            if (_items.Count != _indexById.Count) return false;

            for (int i = 0; i < _items.Count; i++)
            {
                if (!_indexById.TryGetValue(_items[i].Id, out int mapped) || mapped != i)
                    return false;

                if (i > 0 && Less(i, Parent(i))) return false;
            }

            return true;
        }
    }
}