using System;
using Game.Collections;
using NUnit.Framework;

public class ArrayStackTests
{
    [Test]
    public void Push_ThenPop_ReturnsLastIn()
    {
        var stack = new ArrayStack<int>(4);
        stack.Push(1);
        stack.Push(2);
        stack.Push(3);

        Assert.That(stack.Pop(), Is.EqualTo(3));
        Assert.That(stack.Pop(), Is.EqualTo(2));
        Assert.That(stack.Pop(), Is.EqualTo(1));
        Assert.That(stack.Count, Is.EqualTo(0));
    }

    [Test]
    public void Pop_Empty_Throws()
    {
        var stack = new ArrayStack<int>();
        Assert.Throws<InvalidOperationException>(() => stack.Pop());
    }

    [Test]
    public void TryPop_Empty_ReturnsFalse()
    {
        var stack = new ArrayStack<int>();
        Assert.That(stack.TryPop(out _), Is.False);
    }

    [Test]
    public void Peek_DoesNotRemove()
    {
        var stack = new ArrayStack<int>();
        stack.Push(7);

        Assert.That(stack.Peek(), Is.EqualTo(7));
        Assert.That(stack.Count, Is.EqualTo(1));
    }

    [Test]
    public void Push_BeyondCapacity_GrowsAndKeepsOrder()
    {
        var stack = new ArrayStack<int>(2);
        for (int i = 1; i <= 5; i++)
            stack.Push(i);

        Assert.That(stack.Count, Is.EqualTo(5));
        for (int i = 5; i >= 1; i--)
            Assert.That(stack.Pop(), Is.EqualTo(i));
    }

    [Test]
    public void Clear_ResetsCount()
    {
        var stack = new ArrayStack<int>();
        stack.Push(1);
        stack.Push(2);
        stack.Clear();

        Assert.That(stack.Count, Is.EqualTo(0));
        Assert.That(stack.TryPop(out _), Is.False);
    }

    [Test]
    public void Constructor_ZeroCapacity_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ArrayStack<int>(0));
    }
}
