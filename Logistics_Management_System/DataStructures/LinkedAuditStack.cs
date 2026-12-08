using Logistics_Management_System.Domain.Interfaces;

namespace Logistics_Management_System.DataStructures;

/// <summary>
/// Pila LIFO implementada con nodos enlazados (lista enlazada simple).
/// NO usa System.Collections.Generic. Las referencias huérfanas se nulifican
/// explícitamente al hacer <see cref="Pop"/> para evitar retención en el Managed Heap.
/// </summary>
/// <typeparam name="T">Tipo de elemento almacenado.</typeparam>
public sealed class LinkedAuditStack<T> : IStack<T>
{
    private sealed class StackNode
    {
        public T Value;
        public StackNode? Next;

        public StackNode(T value)
        {
            Value = value;
            Next = null;
        }
    }

    private StackNode? _top;
    private int _count;

    /// <inheritdoc/>
    public int Count => _count;

    /// <inheritdoc/>
    public bool IsEmpty => _count == 0;

    /// <inheritdoc/>
    /// <remarks>Complejidad: O(1).</remarks>
    public void Push(T item)
    {
        StackNode node = new(item);
        node.Next = _top;
        _top = node;
        _count++;
    }

    /// <inheritdoc/>
    /// <remarks>Complejidad: O(1).</remarks>
    public T Pop()
    {
        if (IsEmpty)
            throw new InvalidOperationException("La pila de auditoría está vacía.");

        T value = _top!.Value;

        // Avanzar la cima y nulificar el enlace del nodo extraído
        StackNode orphan = _top!;
        _top = _top.Next;
        orphan.Next = default!;
        orphan = default!;
        _count--;

        return value;
    }

    /// <summary>Copia el contenido, de la cima hacia el fondo, sin modificar la pila. O(n).</summary>
    public T[] ToArray()
    {
        T[] result = new T[_count];
        StackNode? node = _top;
        for (int i = 0; i < _count; i++)
        {
            result[i] = node!.Value;
            node = node.Next;
        }
        return result;
    }

    /// <inheritdoc/>
    /// <remarks>Complejidad: O(1).</remarks>
    public T Peek()
    {
        if (IsEmpty)
            throw new InvalidOperationException("La pila de auditoría está vacía.");
        return _top!.Value;
    }
}