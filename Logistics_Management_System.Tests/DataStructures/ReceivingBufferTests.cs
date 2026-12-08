using Logistics_Management_System.DataStructures;
using Logistics_Management_System.Domain.Interfaces;

namespace Logistics_Management_System.Tests.DataStructures;

/// <summary>Contrato común de los dos buffers de recepción (estático y dinámico).</summary>
public class ReceivingBufferTests
{
    public static TheoryData<string> Kinds => new() { "circular", "enlazado" };

    private static IReceivingBuffer<int> Create(string kind, int capacity = 4) =>
        kind == "circular" ? new CircularArrayBuffer<int>(capacity)
                           : new LinkedQueueBuffer<int>(capacity);

    [Theory, MemberData(nameof(Kinds))]
    public void BufferVacio_DequeueYPeek_LanzanExcepcion(string kind)
    {
        IReceivingBuffer<int> buffer = Create(kind);

        Assert.True(buffer.IsEmpty);
        Assert.Throws<InvalidOperationException>(() => buffer.Dequeue());
        Assert.Throws<InvalidOperationException>(() => buffer.Peek());
    }

    [Theory, MemberData(nameof(Kinds))]
    public void Enqueue_Dequeue_RespetaOrdenFifo(string kind)
    {
        IReceivingBuffer<int> buffer = Create(kind);
        buffer.Enqueue(1);
        buffer.Enqueue(2);
        buffer.Enqueue(3);

        Assert.Equal(1, buffer.Peek());
        Assert.Equal(1, buffer.Dequeue());
        Assert.Equal(2, buffer.Dequeue());
        Assert.Equal(3, buffer.Dequeue());
        Assert.True(buffer.IsEmpty);
    }

    [Theory, MemberData(nameof(Kinds))]
    public void BufferLleno_Enqueue_LanzaDesbordamientoYTryEnqueueDevuelveFalse(string kind)
    {
        IReceivingBuffer<int> buffer = Create(kind, capacity: 2);
        buffer.Enqueue(1);
        buffer.Enqueue(2);

        Assert.True(buffer.IsFull);
        Assert.False(buffer.TryEnqueue(3));
        Assert.Throws<BufferOverflowException>(() => buffer.Enqueue(3));
        Assert.Equal(2, buffer.Count);
    }

    [Theory, MemberData(nameof(Kinds))]
    public void LiberarEspacio_PermiteAgregarDeNuevo(string kind)
    {
        IReceivingBuffer<int> buffer = Create(kind, capacity: 2);
        buffer.Enqueue(1);
        buffer.Enqueue(2);

        Assert.Equal(1, buffer.Dequeue());
        Assert.False(buffer.IsFull);
        Assert.True(buffer.TryEnqueue(3));
        Assert.Equal(2, buffer.Dequeue());
        Assert.Equal(3, buffer.Dequeue());
    }

    [Theory, MemberData(nameof(Kinds))]
    public void CapacidadInvalida_LanzaExcepcion(string kind)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Create(kind, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => Create(kind, -5));
    }

    [Fact]
    public void Circular_DaLaVueltaAlArreglo_ManteniendoOrden()
    {
        CircularArrayBuffer<int> buffer = new(3);
        int next = 0, expected = 0;

        for (int round = 0; round < 50; round++)         // recorre el arreglo muchas veces
        {
            buffer.Enqueue(next++);
            buffer.Enqueue(next++);
            Assert.Equal(expected++, buffer.Dequeue());
            Assert.Equal(expected++, buffer.Dequeue());
        }

        Assert.True(buffer.IsEmpty);
    }

    [Fact]
    public void Enlazado_SinLimite_AceptaCientosDeMilesDeElementos()
    {
        LinkedQueueBuffer<int> buffer = new();
        for (int i = 0; i < 100_000; i++)
            buffer.Enqueue(i);

        Assert.False(buffer.IsFull);
        Assert.Equal(int.MaxValue, buffer.Capacity);
        Assert.Equal(100_000, buffer.Count);
        for (int i = 0; i < 100_000; i++)
            Assert.Equal(i, buffer.Dequeue());
        Assert.True(buffer.IsEmpty);
    }

    [Fact]
    public void Enlazado_VaciarYVolverALlenar_NoDejaNodosColgados()
    {
        LinkedQueueBuffer<int> buffer = new();
        buffer.Enqueue(1);
        buffer.Dequeue();

        buffer.Enqueue(2);       // la cola se reinició al quedar vacío
        Assert.Equal(2, buffer.Peek());
        Assert.Equal(1, buffer.Count);
    }

    [Fact]
    public void Memoria_EstaticaEsConstante_DinamicaCreceConElContenido()
    {
        CircularArrayBuffer<object> estatico = new(1_000);
        LinkedQueueBuffer<object>   dinamico = new();

        long estaticoVacio = estatico.EstimatedMemoryBytes;
        long dinamicoVacio = dinamico.EstimatedMemoryBytes;
        for (int i = 0; i < 10; i++)
        {
            estatico.Enqueue(new object());
            dinamico.Enqueue(new object());
        }

        Assert.Equal(estaticoVacio, estatico.EstimatedMemoryBytes);   // ya estaba reservada
        Assert.True(dinamico.EstimatedMemoryBytes > dinamicoVacio);   // crece con los nodos
        Assert.True(dinamicoVacio < estaticoVacio);                   // vacío, el dinámico ocupa menos
    }
}
