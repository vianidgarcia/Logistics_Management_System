using Logistics_Management_System.Config;
using Logistics_Management_System.Domain.Interfaces;

namespace Logistics_Management_System.DataStructures;

/// <summary>
/// Buffer de recepción DINÁMICO: cola FIFO sobre nodos enlazados (memoria dinámica).
/// • Memoria: crece y decrece con el contenido (sin reservar de más), pero cada elemento paga un
///   nodo propio (encabezado + valor + enlace) y los nodos quedan dispersos en el heap.
/// • Con referencias a la cabeza y a la cola, Enqueue y Dequeue son O(1).
/// • Sin límite de capacidad por diseño (solo lo limita la memoria disponible); un tope opcional
///   permite probar el mismo contrato de desbordamiento que el buffer estático.
/// Al extraer, el nodo se desenlaza para que el recolector pueda liberarlo.
/// NO usa System.Collections.Generic.
/// </summary>
/// <typeparam name="T">Tipo de elemento almacenado.</typeparam>
public sealed class LinkedQueueBuffer<T> : IReceivingBuffer<T>
{
    private sealed class QueueNode
    {
        public T Value;
        public QueueNode? Next;

        public QueueNode(T value)
        {
            Value = value;
            Next  = null;
        }
    }

    private readonly int _limit;
    private readonly BufferMemoryConfig _memory;
    private QueueNode? _head;
    private QueueNode? _tail;
    private int _count;

    /// <param name="limit">Tope opcional de elementos; por omisión, sin límite.</param>
    /// <param name="memory">Estimaciones de memoria; por omisión, las de la configuración.</param>
    public LinkedQueueBuffer(int limit = int.MaxValue, BufferMemoryConfig? memory = null)
    {
        if (limit <= 0)
            throw new ArgumentOutOfRangeException(nameof(limit), "El límite debe ser mayor que cero.");

        _limit = limit;
        _memory = memory ?? new BufferMemoryConfig();
    }

    public int  Count    => _count;
    public int  Capacity => _limit;
    public bool IsEmpty  => _count == 0;
    public bool IsFull   => _count >= _limit;

    /// <inheritdoc/>
    /// <remarks>Cada nodo ocupa encabezado + referencia al valor + referencia al siguiente.</remarks>
    public long EstimatedMemoryBytes =>
        _memory.LinkedOverheadBytes + (long)_count * (_memory.LinkedNodeHeaderBytes + 2 * IntPtr.Size);

    /// <inheritdoc/>
    /// <remarks>Complejidad: O(1).</remarks>
    public void Enqueue(T item)
    {
        if (!TryEnqueue(item))
            throw new BufferOverflowException(_limit);
    }

    /// <inheritdoc/>
    /// <remarks>Complejidad: O(1).</remarks>
    public bool TryEnqueue(T item)
    {
        if (IsFull)
            return false;

        QueueNode node = new(item);
        if (_tail is null)
            _head = node;
        else
            _tail.Next = node;

        _tail = node;
        _count++;
        return true;
    }

    /// <inheritdoc/>
    /// <remarks>Complejidad: O(1). El nodo extraído se desenlaza para liberar la memoria.</remarks>
    public T Dequeue()
    {
        if (_head is null)
            throw new InvalidOperationException("El buffer de recepción está vacío.");

        QueueNode node = _head;
        _head = node.Next;
        if (_head is null)
            _tail = null;

        node.Next = null;
        _count--;
        return node.Value;
    }

    /// <inheritdoc/>
    public T[] ToArray()
    {
        T[] result = new T[_count];
        QueueNode? node = _head;
        for (int i = 0; i < _count; i++)
        {
            result[i] = node!.Value;
            node = node.Next;
        }
        return result;
    }

    /// <inheritdoc/>
    public T Peek()
    {
        if (_head is null)
            throw new InvalidOperationException("El buffer de recepción está vacío.");

        return _head.Value;
    }
}
