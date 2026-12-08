using Logistics_Management_System.Domain.Entities;
using Logistics_Management_System.Domain.Enums;

namespace Logistics_Management_System.Algorithms;

/// <summary>
/// Filtra pedidos por estado y prioridad con un recorrido lineal O(n).
/// Devuelve un arreglo nuevo; no modifica el original ni usa colecciones nativas.
/// </summary>
public static class OrderFilter
{
    /// <param name="source">Arreglo de origen (puede tener posiciones sin usar al final).</param>
    /// <param name="count">Cantidad de posiciones válidas de <paramref name="source"/>.</param>
    /// <param name="status">Estado requerido, o null para no filtrar por estado.</param>
    /// <param name="priority">Prioridad requerida, o null para no filtrar por prioridad.</param>
    /// <param name="matched">Cantidad de pedidos que cumplen el filtro.</param>
    public static Order[] Apply(Order[] source, int count, OrderStatus? status,
                                ShipmentPriority? priority, out int matched)
    {
        if (source is null) throw new ArgumentNullException(nameof(source));
        if (count < 0 || count > source.Length) throw new ArgumentOutOfRangeException(nameof(count));

        Order[] result = new Order[count];
        matched = 0;

        for (int i = 0; i < count; i++)
        {
            Order order = source[i];
            if (status.HasValue   && order.Status   != status.Value)   continue;
            if (priority.HasValue && order.Priority != priority.Value) continue;
            result[matched++] = order;
        }
        return result;
    }
}
