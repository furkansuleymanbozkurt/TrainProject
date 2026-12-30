using System;

namespace Game.Collections
{
    // Last in, first out. Used for undo and redo
    public sealed class ArrayStack<T>
    {
        private T[] _items;
        private int _count;

        public int Count => _count;

        // Creates an empty stack
        public ArrayStack(int capacity = 16)
        {
            if (capacity < 1) throw new ArgumentOutOfRangeException(nameof(capacity));
            _items = new T[capacity];
        }

        // Puts an item on top
        public void Push(T item)
        {
            if (_count == _items.Length) Grow();
            _items[_count++] = item;
        }

        // Takes the top item out
        public T Pop()
        {
            if (_count == 0) throw new InvalidOperationException("Stack is empty.");
            _count--;
            T item = _items[_count];
            _items[_count] = default;
            return item;
        }

        // Same as Pop, but returns false when empty (no error)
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

        // Looks at the top item without taking it
        public T Peek()
        {
            if (_count == 0) throw new InvalidOperationException("Stack is empty.");
            return _items[_count - 1];
        }

        // Removes everything
        public void Clear()
        {
            Array.Clear(_items, 0, _count);
            _count = 0;
        }

        // Makes the array 2x bigger when it is full
        private void Grow()
        {
            T[] bigger = new T[_items.Length * 2];
            Array.Copy(_items, bigger, _count);
            _items = bigger;
        }
    }
}
