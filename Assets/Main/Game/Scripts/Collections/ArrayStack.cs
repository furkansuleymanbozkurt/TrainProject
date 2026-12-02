using System;

namespace Game.Collections
{
    public sealed class ArrayStack<T>
    {
        private T[] _items;
        private int _count;

        public int Count => _count;

        public ArrayStack(int capacity = 16)
        {
            if (capacity < 1) throw new ArgumentOutOfRangeException(nameof(capacity));
            _items = new T[capacity];
        }

        public void Push(T item)
        {
            if (_count == _items.Length) Grow();
            _items[_count++] = item;
        }

        public T Pop()
        {
            if (_count == 0) throw new InvalidOperationException("Stack is empty.");
            _count--;
            T item = _items[_count];
            _items[_count] = default;
            return item;
        }

        public bool TryPop(out T item)
        {
            if (_count == 0)
            {
                item = default;
                return false;
            }
            _count--;
            item = _items[_count];
            _items[_count] = default;
            return true;
        }

        public T Peek()
        {
            if (_count == 0) throw new InvalidOperationException("Stack is empty.");
            return _items[_count - 1];
        }

        public void Clear()
        {
            Array.Clear(_items, 0, _count);
            _count = 0;
        }

        private void Grow()
        {
            T[] bigger = new T[_items.Length * 2];
            Array.Copy(_items, bigger, _count);
            _items = bigger;
        }
    }
}
