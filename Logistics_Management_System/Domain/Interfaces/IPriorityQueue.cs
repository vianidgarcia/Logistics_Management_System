namespace Logistics_Management_System.Domain.Interfaces;

public interface IPriorityQueue<T>
{
    int Count { get; }
    bool IsEmpty { get; }
    void Enqueue(T item, double priority);
    /// <summary>Encola con una secuencia explícita como desempate FIFO entre prioridades iguales.</summary>
    void Enqueue(T item, double priority, long sequence);
    T Dequeue();

    /// <summary>Copia del contenido en el orden interno de la estructura (no en orden de salida).</summary>
    T[] ToArray();
    T Peek();
}
