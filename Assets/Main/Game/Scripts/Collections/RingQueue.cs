using System;

namespace Game.Collections
{
    // First in, first out. Used for waiting passengers and BFS
    public sealed class RingQueue<T>
    {
        private T[] _buffer;
        private int _head;
        private int _tail;
        private int _count;

        public int Count => _count;

        // Creates an empty queue
        public RingQueue(int capacity = 16)
        {
            if (capacity < 1) throw new ArgumentOutOfRangeException(nameof(capacity));
            _buffer = new T[capacity];
        }

        // Adds an item to the end of the line
        public void Enqueue(T item)
        {
            if (_count == _buffer.Length) Grow();
            _buffer[_tail] = item;
            // % goes back to 0 at the end of the array, like a ring
            _tail = (_tail + 1) % _buffer.Length;
            _count++;
        }

        // Takes the first item out
        public T Dequeue()
        {
            if (_count == 0) throw new InvalidOperationException("Queue is empty.");
            T item = _buffer[_head];
            _buffer[_head] = default;
            _head = (_head + 1) % _buffer.Length;
            _count--;
            return item;
        }

        // Same as Dequeue, but returns false when empty (no error)
        public bool TryDequeue(out T item)
        {
            if (_count == 0)
            {
                item = default;
                return false;
            }
            item = Dequeue();
            return true;
        }

        // Looks at the first item without taking it
        public T Peek()
        {
            if (_count == 0) throw new InvalidOperationException("Queue is empty.");
            return _buffer[_head];
        }

        // Removes everything
        public void Clear()
        {
            Array.Clear(_buffer, 0, _buffer.Length);
            _head = 0;
            _tail = 0;
            _count = 0;
        }

        // Makes the array 2x bigger when it is full, keeps the order
        private void Grow()
        {
            T[] bigger = new T[_buffer.Length * 2];
            for (int i = 0; i < _count; i++)
                bigger[i] = _buffer[(_head + i) % _buffer.Length];
            _buffer = bigger;
            _head = 0;
            _tail = _count;
        }
    }
}
