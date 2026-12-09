namespace Logistics_Management_System.Domain.Enums;

/// <summary>
/// Tipo de evento registrado en la pila de auditoría. Determina cómo se revierte.
/// </summary>
public enum AuditAction
{
    /// <summary>Evento solo informativo; no se revierte nada.</summary>
    Informational,

    /// <summary>Registro de un pedido nuevo.</summary>
    OrderRegistered,

    /// <summary>Asignación de un pedido de la cola de prioridad a un vehículo.</summary>
    OrderAssigned,

    /// <summary>Salida de un vehículo a ruta con sus pedidos asignados.</summary>
    VehicleDeparted,

    /// <summary>Cancelación de un pedido pendiente o asignado.</summary>
    OrderCancelled,

    /// <summary>Confirmación de entrega de un pedido que iba en ruta.</summary>
    OrderDelivered,

    /// <summary>Traslado manual de un vehículo a otro centro.</summary>
    VehicleRelocated,

    /// <summary>Entrada o salida manual de reparación.</summary>
    VehicleRepairChanged
}
