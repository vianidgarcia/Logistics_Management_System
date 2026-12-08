namespace Logistics_Management_System.Domain.Interfaces;
public interface IStack<T>
{
    int Count { get; }
    void Push(T item);
    T Pop();
    T Peek();

    /// <summary>Copia de los elementos, de la cima al fondo.</summary>
    T[] ToArray();
    bool IsEmpty { get; }
}
