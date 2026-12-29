using System;

namespace Game.Collections
{
    public sealed class LinkedNode<T>
    {
        public T Value;
        public LinkedNode<T> Next { get; internal set; }
        public LinkedNode<T> Prev { get; internal set; }

        internal LinkedNode(T value)
        {
            Value = value;
        }
    }

    /// <summary>The wagon chain. Add, insert and remove are O(1) once the node is known; Reverse is O(n).</summary>
    public sealed class DoublyLinkedList<T>
    {
        public LinkedNode<T> Head { get; private set; }
        public LinkedNode<T> Tail { get; private set; }
        public int Count { get; private set; }

        public LinkedNode<T> AddLast(T value)
        {
            var node = new LinkedNode<T>(value) { Prev = Tail };
            if (Tail == null) Head = node;
            else Tail.Next = node;
            Tail = node;
            Count++;
            return node;
        }

        public LinkedNode<T> InsertAfter(LinkedNode<T> anchor, T value)
        {
            if (anchor == null) throw new ArgumentNullException(nameof(anchor));
            if (anchor == Tail) return AddLast(value);

            var node = new LinkedNode<T>(value) { Prev = anchor, Next = anchor.Next };
            anchor.Next.Prev = node;
            anchor.Next = node;
            Count++;
            return node;
        }

        public void Remove(LinkedNode<T> node)
        {
            if (node == null) throw new ArgumentNullException(nameof(node));
            if (node.Prev == null) Head = node.Next;
            else node.Prev.Next = node.Next;
            if (node.Next == null) Tail = node.Prev;
            else node.Next.Prev = node.Prev;
            node.Next = node.Prev = null;
            Count--;
        }

        public void Reverse()
        {
            for (var n = Head; n != null;)
            {
                var next = n.Next;
                n.Next = n.Prev;
                n.Prev = next;
                n = next;
            }
            (Head, Tail) = (Tail, Head);
        }

        public Enumerator GetEnumerator() => new Enumerator(Head);

        /// <summary>Struct enumerator, so foreach does not allocate.</summary>
        public struct Enumerator
        {
            private LinkedNode<T> _next;
            public T Current { get; private set; }

            internal Enumerator(LinkedNode<T> head)
            {
                _next = head;
                Current = default;
            }

            public bool MoveNext()
            {
                if (_next == null) return false;
                Current = _next.Value;
                _next = _next.Next;
                return true;
            }
        }
    }
}
