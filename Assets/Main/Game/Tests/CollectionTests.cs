using Game.Collections;
using NUnit.Framework;

public class CollectionTests
{
    private static string Read(DoublyLinkedList<int> list)
    {
        string s = "";
        foreach (int v in list) s += v;
        string back = "";
        for (var n = list.Tail; n != null; n = n.Prev) back = n.Value + back;
        Assert.That(back, Is.EqualTo(s), "Prev links must mirror Next links.");
        return s;
    }

    [Test]
    public void LinkedList_InsertRemoveReverse_KeepsBothDirections()
    {
        var list = new DoublyLinkedList<int>();
        var one = list.AddLast(1);
        list.AddLast(3);
        list.InsertAfter(one, 2);
        Assert.That(Read(list), Is.EqualTo("123"));

        list.Reverse();
        Assert.That(Read(list), Is.EqualTo("321"));

        list.Remove(list.Head);
        list.Remove(list.Tail);
        Assert.That(Read(list), Is.EqualTo("2"));
        list.Remove(list.Head);
        Assert.That(list.Count, Is.EqualTo(0));
        Assert.That(list.Head, Is.Null);
        Assert.That(list.Tail, Is.Null);
    }

    [Test]
    public void MinHeap_PopsInOrder_TiesByArrival()
    {
        var heap = new MinHeap<string>(2);
        heap.Push("c", 3f);
        heap.Push("a1", 1f);
        heap.Push("b", 2f);
        heap.Push("a2", 1f);

        string order = "";
        while (heap.TryPop(out var item, out _)) order += item + " ";
        Assert.That(order, Is.EqualTo("a1 a2 b c "));
    }

    [Test]
    public void MergeSort_IsStable()
    {
        var items = new[] { 31, 12, 32, 11, 21, 13 };
        MergeSort.Sort(items, items.Length, new int[6], (a, b) => (a / 10).CompareTo(b / 10));
        Assert.That(items, Is.EqualTo(new[] { 12, 11, 13, 21, 31, 32 }));
    }
}
