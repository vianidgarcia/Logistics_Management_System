using Logistics_Management_System.Domain.Interfaces;

namespace Logistics_Management_System.DataStructures;

/// <summary>Se lanza al intentar agregar un elemento a un buffer de capacidad fija que ya está lleno.</summary>
public sealed class BufferOverflowException : InvalidOperationException
{
    public BufferOverflowException(int capacity)
        : base($"El buffer de recepción está lleno (capacidad: {capacity}).") { }
}

/// <summary>
/// Buffer de recepción ESTÁTICO: cola circular sobre un arreglo de tamaño fijo.
/// • Memoria: se reserva de una vez Capacity × tamaño de referencia (contigua, sin asignaciones
///   por elemento ni presión sobre el recolector), pero se paga aunque el buffer esté vacío.
/// • Los índices avanzan con aritmética modular, por lo que Enqueue y Dequeue son O(1) sin
///   desplazar elementos.
/// • Si se llena, rechaza nuevos elementos (desbordamiento controlado).
/// NO usa System.Collections.Generic.
/// </summary>
/// <typeparam name="T">Tipo de elemento almacenado.</typeparam>
public sealed class CircularArrayBuffer<T> : IReceivingBuffer<T>
{
    private const int ObjectOverheadBytes = 32; // encabezado del objeto, campos y del arreglo

    private readonly T[] _items;
    private int _head;   // índice del elemento más antiguo
    private int _tail;   // índice donde se escribirá el siguiente
    private int _count;

    /// <param name="capacity">Capacidad fija (mayor que cero).</param>
    public CircularArrayBuffer(int capacity)
    {
        if (capacity <= 0)
            throw new ArgumentOutOfRangeException(nameof(capacity), "La capacidad debe ser mayor que cero.");

        _items = new T[capacity];
    }

    public int  Count    => _count;
    public int  Capacity => _items.Length;
    public bool IsEmpty  => _count == 0;
    public bool IsFull   => _count == _items.Length;

    /// <inheritdoc/>
    /// <remarks>Se reserva el arreglo completo desde la construcción: Capacity × tamaño de referencia.</remarks>
    public long EstimatedMemoryBytes => ObjectOverheadBytes + (long)_items.Length * IntPtr.Size;

    /// <inheritdoc/>
    /// <remarks>Complejidad: O(1).</remarks>
    public void Enqueue(T item)
    {
        if (!TryEnqueue(item))
            throw new BufferOverflowException(_items.Length);
    }

    /// <inheritdoc/>
    /// <remarks>Complejidad: O(1).</remarks>
    public bool TryEnqueue(T item)
    {
        if (IsFull)
            return false;

        _items[_tail] = item;
        _tail = (_tail + 1) % _items.Length;
        _count++;
        return true;
    }

    /// <inheritdoc/>
    /// <remarks>Complejidad: O(1). La posición liberada se nulifica para no retener el objeto.</remarks>
    public T Dequeue()
    {
        if (IsEmpty)
            throw new InvalidOperationException("El buffer de recepción está vacío.");

        T item = _items[_head];
        _items[_head] = default!;
        _head = (_head + 1) % _items.Length;
        _count--;
        return item;
    }

    /// <inheritdoc/>
    public T[] ToArray()
    {
        T[] result = new T[_count];
        for (int i = 0; i < _count; i++)
            result[i] = _items[(_head + i) % _items.Length];
        return result;
    }

    /// <inheritdoc/>
    public T Peek()
    {
        if (IsEmpty)
            throw new InvalidOperationException("El buffer de recepción está vacío.");

        return _items[_head];
    }
}
