namespace Logistics_Management_System.Domain.Interfaces;

/// <summary>
/// Buffer de recepción FIFO donde se almacenan los pedidos que llegan al almacén antes
/// de pasar a la cola de prioridad. Tiene dos implementaciones con compromisos de memoria
/// distintos: estática (arreglo circular) y dinámica (nodos enlazados).
/// </summary>
/// <typeparam name="T">Tipo de elemento almacenado.</typeparam>
public interface IReceivingBuffer<T>
{
    /// <summary>Número de elementos almacenados.</summary>
    int Count { get; }

    /// <summary>Capacidad máxima, o <see cref="int.MaxValue"/> si el buffer no tiene límite.</summary>
    int Capacity { get; }

    bool IsEmpty { get; }

    /// <summary>Indica si ya no admite más elementos (siempre <c>false</c> en el buffer dinámico).</summary>
    bool IsFull { get; }

    /// <summary>Memoria aproximada, en bytes, que ocupa la estructura con su contenido actual.</summary>
    long EstimatedMemoryBytes { get; }

    /// <summary>Agrega un elemento al final. Lanza una excepción de desbordamiento si el buffer está lleno.</summary>
    void Enqueue(T item);

    /// <summary>Intenta agregar un elemento; devuelve <c>false</c> si el buffer está lleno.</summary>
    bool TryEnqueue(T item);

    /// <summary>Extrae el elemento más antiguo. Lanza una excepción si el buffer está vacío.</summary>
    T Dequeue();

    /// <summary>Copia el contenido, del más antiguo al más reciente, sin modificar el buffer. O(n).</summary>
    T[] ToArray();

    /// <summary>Consulta el elemento más antiguo sin extraerlo. Lanza una excepción si está vacío.</summary>
    T Peek();
}
