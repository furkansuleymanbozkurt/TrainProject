using System;

namespace Game.Collections
{
    /// <summary>Priority queue for route search. Push and Pop are O(log n); equal priorities leave in arrival order.</summary>
    public sealed class MinHeap<T>
    {
        private struct Entry
        {
            public T Item;
            public float Priority;
            public int Order;
        }

        private Entry[] _items;
        private int _order;

        public int Count { get; private set; }

        // Creates an empty heap
        public MinHeap(int capacity = 16)
        {
            if (capacity < 1) throw new ArgumentOutOfRangeException(nameof(capacity));
            _items = new Entry[capacity];
        }

        // Adds an item and moves it up to its place
        public void Push(T item, float priority)
        {
            // Full: make the array 2x bigger
            if (Count == _items.Length)
            {
                var bigger = new Entry[_items.Length * 2];
                Array.Copy(_items, bigger, Count);
                _items = bigger;
            }

            var entry = new Entry { Item = item, Priority = priority, Order = _order++ };
            int i = Count++;
            // Go up while it is smaller than its parent
            while (i > 0)
            {
                int parent = (i - 1) / 2;
                if (!Before(entry, _items[parent])) break;
                _items[i] = _items[parent];
                i = parent;
            }
            _items[i] = entry;
        }

        // Takes the smallest item out, returns false when empty
        public bool TryPop(out T item, out float priority)
        {
            if (Count == 0)
            {
                item = default;
                priority = 0f;
                return false;
            }

            item = _items[0].Item;
            priority = _items[0].Priority;
            var last = _items[--Count];
            _items[Count] = default;
            if (Count == 0) return true;

            int i = 0;
            // Move the last item down to its place
            while (true)
            {
                int child = i * 2 + 1;
                if (child >= Count) break;
                if (child + 1 < Count && Before(_items[child + 1], _items[child])) child++;
                if (!Before(_items[child], last)) break;
                _items[i] = _items[child];
                i = child;
            }
            _items[i] = last;
            return true;
        }

        // Removes everything
        public void Clear()
        {
            Array.Clear(_items, 0, Count);
            Count = 0;
            _order = 0;
        }

        // True if a must come out before b
        private static bool Before(in Entry a, in Entry b) =>
            a.Priority < b.Priority || (a.Priority == b.Priority && a.Order < b.Order);
    }
}
