using Logistics_Management_System.Domain.Enums;

namespace Logistics_Management_System.Domain.Entities;

/// <summary>
/// Regla única de transiciones del ciclo de vida de un pedido:
/// <c>Pending → Assigned → InTransit → Delivered</c>; <c>Cancelled</c> solo desde
/// <c>Pending</c> o <c>Assigned</c>. Delivered y Cancelled son estados finales.
/// </summary>
public static class OrderStatusRules
{
    /// <summary>Indica si el pedido puede pasar del estado <paramref name="from"/> a <paramref name="to"/>. O(1).</summary>
    public static bool IsValidTransition(OrderStatus from, OrderStatus to) => (from, to) switch
    {
        (OrderStatus.Pending,   OrderStatus.Assigned)  => true,
        (OrderStatus.Pending,   OrderStatus.Cancelled) => true,
        (OrderStatus.Assigned,  OrderStatus.InTransit) => true,
        (OrderStatus.Assigned,  OrderStatus.Cancelled) => true,
        (OrderStatus.InTransit, OrderStatus.Delivered) => true,
        _                                              => false
    };

    /// <summary>Nombre del estado en español, tal como se muestra al usuario y en los mensajes de error.</summary>
    public static string NameOf(OrderStatus status) => status switch
    {
        OrderStatus.Pending   => "Pendiente",
        OrderStatus.Assigned  => "Asignado",
        OrderStatus.InTransit => "En ruta",
        OrderStatus.Delivered => "Entregado",
        OrderStatus.Cancelled => "Cancelado",
        _                     => status.ToString()
    };
}
