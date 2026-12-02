using System;
using System.Collections.Generic;
using Game.Collections;
using NUnit.Framework;

public class RingQueueTests
{
    private static int[] Drain(RingQueue<int> queue)
    {
        var result = new List<int>();
        while (queue.TryDequeue(out int value))
            result.Add(value);
        return result.ToArray();
    }

    [Test]
    public void Enqueue_ThenDequeue_ReturnsFirstIn()
    {
        var queue = new RingQueue<int>(4);
        queue.Enqueue(1);
        queue.Enqueue(2);
        queue.Enqueue(3);

        Assert.That(Drain(queue), Is.EqualTo(new[] { 1, 2, 3 }));
    }

    [Test]
    public void Dequeue_Empty_Throws()
    {
        var queue = new RingQueue<int>();
        Assert.Throws<InvalidOperationException>(() => queue.Dequeue());
    }

    [Test]
    public void TryDequeue_Empty_ReturnsFalse()
    {
        var queue = new RingQueue<int>();
        Assert.That(queue.TryDequeue(out _), Is.False);
    }

    [Test]
    public void Peek_DoesNotRemove()
    {
        var queue = new RingQueue<int>();
        queue.Enqueue(5);
        queue.Enqueue(6);

        Assert.That(queue.Peek(), Is.EqualTo(5));
        Assert.That(queue.Count, Is.EqualTo(2));
    }

    [Test]
    public void Enqueue_AfterWrap_KeepsOrder()
    {
        var queue = new RingQueue<int>(4);
        queue.Enqueue(1);
        queue.Enqueue(2);
        queue.Enqueue(3);
        queue.Dequeue();
        queue.Dequeue();
        queue.Enqueue(4);
        queue.Enqueue(5);

        Assert.That(Drain(queue), Is.EqualTo(new[] { 3, 4, 5 }));
    }

    [Test]
    public void Enqueue_AfterWrap_GrowKeepsOrder()
    {
        var queue = new RingQueue<int>(4);
        queue.Enqueue(1);
        queue.Enqueue(2);
        queue.Enqueue(3);
        queue.Dequeue();
        queue.Dequeue();
        for (int i = 4; i <= 7; i++)
            queue.Enqueue(i);

        Assert.That(Drain(queue), Is.EqualTo(new[] { 3, 4, 5, 6, 7 }));
    }

    [Test]
    public void Clear_ResetsQueue()
    {
        var queue = new RingQueue<int>(4);
        queue.Enqueue(1);
        queue.Enqueue(2);
        queue.Clear();
        queue.Enqueue(9);

        Assert.That(queue.Count, Is.EqualTo(1));
        Assert.That(queue.Dequeue(), Is.EqualTo(9));
    }

    [Test]
    public void Constructor_ZeroCapacity_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new RingQueue<int>(0));
    }
}
