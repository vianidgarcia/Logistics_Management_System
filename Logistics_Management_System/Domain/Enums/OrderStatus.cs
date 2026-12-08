namespace Logistics_Management_System.Domain.Enums;

/// <summary>
/// Representa los posibles estados del ciclo de vida de un pedido:
/// <c>Pending → Assigned → InTransit → Delivered</c>, con <c>Cancelled</c> solo desde
/// <c>Pending</c> o <c>Assigned</c>. El orden numérico sigue el ciclo de vida (se usa al ordenar por estado).
/// </summary>
public enum OrderStatus
{
    /// <summary>Pedido registrado en el sistema, esperando en la cola de prioridad.</summary>
    Pending,

    /// <summary>Pedido cargado en un vehículo que todavía no sale a ruta.</summary>
    Assigned,

    /// <summary>Pedido en ruta: el vehículo que lo lleva ya salió.</summary>
    InTransit,

    /// <summary>Pedido entregado satisfactoriamente al cliente.</summary>
    Delivered,

    /// <summary>Pedido cancelado antes de salir a ruta.</summary>
    Cancelled
}
