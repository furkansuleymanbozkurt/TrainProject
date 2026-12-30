using System;

namespace Game.Collections
{
    // One link of the chain: a value and links to the next and previous node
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

        // Adds a new item to the end
        public LinkedNode<T> AddLast(T value)
        {
            var node = new LinkedNode<T>(value) { Prev = Tail };
            if (Tail == null) Head = node;
            else Tail.Next = node;
            Tail = node;
            Count++;
            return node;
        }

        // Adds a new item right after another one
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

        // Takes a node out: its two neighbours link to each other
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

        // Turns the list around: every node swaps Next and Prev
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

        // Lets us use foreach on the list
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

            // Goes to the next node, returns false at the end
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
