using Logistics_Management_System.DataStructures;

namespace Logistics_Management_System.Tests.DataStructures;

public class LinkedAuditStackTests
{
    [Fact]
    public void NuevaPila_EstaVacia()
    {
        LinkedAuditStack<int> stack = new();

        Assert.True(stack.IsEmpty);
        Assert.Equal(0, stack.Count);
    }

    [Fact]
    public void Pop_PilaVacia_LanzaInvalidOperationException()
    {
        LinkedAuditStack<int> stack = new();

        Assert.Throws<InvalidOperationException>(() => stack.Pop());
    }

    [Fact]
    public void Peek_PilaVacia_LanzaInvalidOperationException()
    {
        LinkedAuditStack<int> stack = new();

        Assert.Throws<InvalidOperationException>(() => stack.Peek());
    }

    [Fact]
    public void PushYPop_RespetaOrdenLifo()
    {
        LinkedAuditStack<int> stack = new();
        stack.Push(1);
        stack.Push(2);
        stack.Push(3);

        Assert.Equal(3, stack.Pop());
        Assert.Equal(2, stack.Pop());
        Assert.Equal(1, stack.Pop());
        Assert.True(stack.IsEmpty);
    }

    [Fact]
    public void Peek_NoRemueveElemento()
    {
        LinkedAuditStack<string> stack = new();
        stack.Push("A");

        Assert.Equal("A", stack.Peek());
        Assert.Equal("A", stack.Peek());
        Assert.Equal(1, stack.Count);
    }

    [Fact]
    public void Pop_HastaVaciar_LaPilaSePuedeReutilizar()
    {
        LinkedAuditStack<int> stack = new();
        stack.Push(1);
        stack.Pop();

        Assert.Throws<InvalidOperationException>(() => stack.Pop());

        stack.Push(2);
        Assert.Equal(2, stack.Peek());
        Assert.Equal(1, stack.Count);
    }

    [Fact]
    public void Push_GranVolumen_ConteoCorrecto()
    {
        LinkedAuditStack<int> stack = new();
        for (int i = 0; i < 10_000; i++)
            stack.Push(i);

        Assert.Equal(10_000, stack.Count);
        Assert.Equal(9_999, stack.Peek());
    }

    [Fact]
    public void Push_ValorNulo_SeAlmacenaYDevuelve()
    {
        LinkedAuditStack<string?> stack = new();
        stack.Push(null);

        Assert.Null(stack.Pop());
        Assert.True(stack.IsEmpty);
    }
}
