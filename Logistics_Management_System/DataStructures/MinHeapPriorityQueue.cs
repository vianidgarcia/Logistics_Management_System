using Logistics_Management_System.Domain.Interfaces;

namespace Logistics_Management_System.DataStructures;

/// <summary>
/// Cola de prioridad mínima implementada sobre un Min-Heap binario con arreglo dinámico propio.
/// NO usa System.Collections.Generic. El elemento con menor clave se extrae primero.
/// Es estable: ante igual prioridad sale primero el de menor número de secuencia (FIFO), que por
/// omisión es el orden de llegada.
/// </summary>
/// <typeparam name="T">Tipo de elemento almacenado.</typeparam>
public sealed class MinHeapPriorityQueue<T> : IPriorityQueue<T>
{
    private struct HeapNode
    {
        public T Item;
        public double Priority;
        public long Sequence;

        public HeapNode(T item, double priority, long sequence)
        {
            Item = item;
            Priority = priority;
            Sequence = sequence;
        }
    }

    private HeapNode[] _heap;
    private int _count;
    private long _nextSequence;

    /// <summary>
    /// Inicializa el heap con la capacidad inicial indicada (por defecto 16).
    /// </summary>
    public MinHeapPriorityQueue(int initialCapacity = 16)
    {
        if (initialCapacity < 1)
            throw new ArgumentOutOfRangeException(nameof(initialCapacity),
                "La capacidad inicial debe ser al menos 1.");
        _heap = new HeapNode[initialCapacity];
        _count = 0;
    }

    /// <inheritdoc/>
    public int Count => _count;

    /// <summary>Comparaciones entre nodos hechas por sift-up y sift-down desde la creación del montículo.</summary>
    public long Comparisons { get; private set; }

    /// <inheritdoc/>
    public bool IsEmpty => _count == 0;

    /// <summary>Copia los elementos en el orden interno del montículo (no ordenado). O(n).</summary>
    public T[] ToArray()
    {
        T[] result = new T[_count];
        for (int i = 0; i < _count; i++)
            result[i] = _heap[i].Item;
        return result;
    }

    /// <inheritdoc/>
    /// <remarks>Complejidad: O(log n) amortizado.</remarks>
    public void Enqueue(T item, double priority) =>
        Enqueue(item, priority, _nextSequence);

    /// <summary>
    /// Encola con un número de secuencia explícito. Sirve para reencolar un elemento con su posición
    /// original: ante igual prioridad sale antes que los de secuencia mayor.
    /// </summary>
    /// <param name="item">Elemento a encolar.</param>
    /// <param name="priority">Prioridad (menor = más urgente).</param>
    /// <param name="sequence">Desempate FIFO: menor secuencia, sale primero.</param>
    /// <remarks>Complejidad: O(log n) amortizado.</remarks>
    public void Enqueue(T item, double priority, long sequence)
    {
        if (_count == _heap.Length)
            Resize();

        if (sequence >= _nextSequence)
            _nextSequence = sequence + 1;

        _heap[_count] = new HeapNode(item, priority, sequence);
        SiftUp(_count);
        _count++;
    }

    /// <inheritdoc/>
    /// <remarks>Complejidad: O(log n).</remarks>
    public T Dequeue()
    {
        if (IsEmpty)
            throw new InvalidOperationException("La cola de prioridad está vacía.");

        T minItem = _heap[0].Item;

        // Mover la última hoja a la raíz y hacer sift-down
        _count--;
        _heap[0] = _heap[_count];

        // Nulificar la referencia huérfana para evitar retención en el Managed Heap
        _heap[_count] = default!;

        if (_count > 0)
            SiftDown(0);

        return minItem;
    }

    /// <inheritdoc/>
    public T Peek()
    {
        if (IsEmpty)
            throw new InvalidOperationException("La cola de prioridad está vacía.");
        return _heap[0].Item;
    }

    /// <summary>
    /// Comparación única del heap: primero la prioridad y, en empate, la menor secuencia (FIFO).
    /// </summary>
    private bool IsLess(int a, int b)
    {
        Comparisons++;
        if (_heap[a].Priority != _heap[b].Priority)
            return _heap[a].Priority < _heap[b].Priority;
        return _heap[a].Sequence < _heap[b].Sequence;
    }

    /// <summary>
    /// Flota el nodo en la posición <paramref name="index"/> hacia la raíz
    /// mientras su prioridad sea menor que la de su padre.
    /// </summary>
    private void SiftUp(int index)
    {
        while (index > 0)
        {
            int parent = (index - 1) / 2;
            if (IsLess(index, parent))
            {
                HeapNode temp = _heap[index];
                _heap[index] = _heap[parent];
                _heap[parent] = temp;
                index = parent;
            }
            else
            {
                break;
            }
        }
    }

    /// <summary>
    /// Hunde el nodo en la posición <paramref name="index"/> hacia las hojas
    /// mientras sea mayor que alguno de sus hijos.
    /// </summary>
    private void SiftDown(int index)
    {
        while (true)
        {
            int left = 2 * index + 1;
            int right = 2 * index + 2;
            int smallest = index;

            if (left < _count && IsLess(left, smallest)) smallest = left;
            if (right < _count && IsLess(right, smallest)) smallest = right;

            if (smallest == index) break;

            HeapNode temp = _heap[index];
            _heap[index] = _heap[smallest];
            _heap[smallest] = temp;
            index = smallest;
        }
    }

    /// <summary>
    /// Duplica la capacidad interna del arreglo del heap.
    /// </summary>
    private void Resize()
    {
        HeapNode[] expanded = new HeapNode[_heap.Length * 2];
        for (int i = 0; i < _count; i++)
            expanded[i] = _heap[i];
        _heap = expanded;
    }
}