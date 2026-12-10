using Logistics_Management_System.Config;
using Logistics_Management_System.Domain.Enums;
using Logistics_Management_System.Domain.Interfaces;

namespace Logistics_Management_System.Domain.Entities;

/// <summary>
/// Único lugar que define el orden de salida de los pedidos: primero Express; a igual prioridad, la carga
/// especial; y entre iguales, el menor número de pedido (FIFO). No depende de los valores numéricos de <see cref="ShipmentPriority"/>.
/// </summary>
public static class DispatchOrderKey
{
    /// <summary>Posición de la prioridad en la cola (menor = más urgente). O(1).</summary>
    public static int RankOf(ShipmentPriority priority) => priority switch
    {
        ShipmentPriority.Express  => 0,
        ShipmentPriority.Standard => 1,
        _ => throw new ArgumentOutOfRangeException(nameof(priority))
    };

    /// <summary>
    /// Indica si el pedido pesa en total <see cref="AppConfig.SpecialLoadMinWeightKg"/> o más. O(p).
    /// </summary>
    public static bool IsSpecialLoad(Order order) => order.TotalWeightKg() >= AppConfig.SpecialLoadMinWeightKg;

    /// <summary>
    /// Clave del pedido en el montículo de despacho: 0 Express especial, 1 Express, 2 Estándar especial,
    /// 3 Estándar. O(p).
    /// </summary>
    public static double PriorityKeyOf(Order order) => RankOf(order.Priority) * 2 + (IsSpecialLoad(order) ? 0 : 1);

    /// <summary>Indica si <paramref name="a"/> sale antes que <paramref name="b"/>. O(p).</summary>
    public static bool LeavesBefore(Order a, Order b)
    {
        double keyA = PriorityKeyOf(a), keyB = PriorityKeyOf(b);
        return keyA != keyB ? keyA < keyB : a.OrderId < b.OrderId;
    }

    /// <summary>Encola el pedido con su clave y su número como desempate FIFO. O(log n).</summary>
    public static void EnqueueInto(IPriorityQueue<Order> queue, Order order) =>
        queue.Enqueue(order, PriorityKeyOf(order), order.OrderId);
}
