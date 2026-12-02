using System;
using System.Collections.Generic;

namespace MergeTown.Core.Timer
{
    public sealed class TimerHeap
    {
        private readonly List<TimerEntry> _items = new List<TimerEntry>(64);
        private readonly Dictionary<int, int> _indexById = new Dictionary<int, int>(64);

        public int Count => _items.Count;
        public bool IsEmpty => _items.Count == 0;

        public TimerEntry Peek()
        {
            if (_items.Count == 0) throw new InvalidOperationException("TimerHeap is empty.");
            return _items[0];
        }

        public void Push(TimerEntry entry)
        {
            if (_indexById.ContainsKey(entry.Id))
                throw new InvalidOperationException($"Duplicate timer id: {entry.Id}");

            _indexById.Add(entry.Id, _items.Count);
            _items.Add(entry);
            SiftUp(_items.Count - 1);
        }

        public TimerEntry Pop()
        {
            if (_items.Count == 0) throw new InvalidOperationException("TimerHeap is empty.");
            var root = _items[0];
            RemoveAt(0);
            return root;
        }

        public bool Remove(int id)
        {
            return _indexById.TryGetValue(id, out int index) && RemoveAt(index);
        }

        public bool Contains(int id) => _indexById.ContainsKey(id);

        public bool RemoveAt(int index)
        {
            if ((uint)index >= (uint)_items.Count) return false;

            int last = _items.Count - 1;
            _indexById.Remove(_items[index].Id);

            if (index != last)
            {
                _items[index] = _items[last];
                _indexById[_items[index].Id] = index;
            }

            _items.RemoveAt(last);

            if (index < _items.Count)
            {
                if (index > 0 && Less(index, Parent(index))) SiftUp(index);
                else SiftDown(index);
            }

            return true;
        }

        private void SiftUp(int i)
        {
            while (i > 0)
            {
                int parent = Parent(i);
                if (!Less(i, parent)) break;
                Swap(i, parent);
                i = parent;
            }
        }

        private void SiftDown(int i)
        {
            int n = _items.Count;
            while (true)
            {
                int left = i * 2 + 1;
                int right = left + 1;
                int smallest = i;

                if (left < n && Less(left, smallest)) smallest = left;
                if (right < n && Less(right, smallest)) smallest = right;
                if (smallest == i) break;

                Swap(i, smallest);
                i = smallest;
            }
        }

        private bool Less(int a, int b)
        {
            double ta = _items[a].DueTime;
            double tb = _items[b].DueTime;
            if (ta != tb) return ta < tb;
            return _items[a].Id < _items[b].Id;
        }

        private void Swap(int a, int b)
        {
            (_items[a], _items[b]) = (_items[b], _items[a]);
            _indexById[_items[a].Id] = a;
            _indexById[_items[b].Id] = b;
        }

        private static int Parent(int i) => (i - 1) >> 1;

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
