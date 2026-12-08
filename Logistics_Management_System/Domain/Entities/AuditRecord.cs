using Logistics_Management_System.Domain.Enums;

namespace Logistics_Management_System.Domain.Entities;

/// <summary>
/// Registro de la pila de auditoría. Guarda lo necesario para revertir el evento (Undo).
/// </summary>
public sealed class AuditRecord
{
    public DateTime Timestamp { get; }
    public string Description { get; }
    public int OrderId { get; }
    public AuditAction Action { get; }
    public Order? Order { get; }

    /// <summary>Estado del pedido antes del evento.</summary>
    public OrderStatus PreviousStatus { get; }

    /// <summary>Vehículo en el que se cargó el pedido al despacharlo, o <c>null</c> si no hubo cupo.</summary>
    public Vehicle? LoadedVehicle { get; }

    /// <summary>Pedidos afectados por un evento de vehículo (la salida a ruta); vacío en los demás eventos.</summary>
    public Order[] Orders { get; } = Array.Empty<Order>();

    /// <summary>
    /// Ruta activa que se borró del vehículo al entregar su último pedido en ruta, o <c>null</c> si no se borró.
    /// El Undo de la entrega la restaura.
    /// </summary>
    public DeliveryRoute? ClearedRoute { get; }

    /// <summary>
    /// Crea un registro informativo que no se revierte.
    /// </summary>
    public AuditRecord(int orderId, string description)
    {
        OrderId = orderId;
        Description = description;
        Timestamp = DateTime.Now;
        Action = AuditAction.Informational;
    }

    /// <summary>
    /// Crea un registro revertible asociado a un pedido.
    /// </summary>
    public AuditRecord(AuditAction action, Order order, string description,
                       OrderStatus previousStatus, Vehicle? loadedVehicle = null,
                       DeliveryRoute? clearedRoute = null)
        : this(order.OrderId, description)
    {
        ClearedRoute = clearedRoute;
        Action = action;
        Order = order;
        PreviousStatus = previousStatus;
        LoadedVehicle = loadedVehicle;
    }

    /// <summary>
    /// Crea un registro revertible de un evento de vehículo (salida a ruta) que afecta a varios pedidos.
    /// </summary>
    public AuditRecord(AuditAction action, Vehicle vehicle, Order[] orders, string description)
        : this(0, description)
    {
        Action = action;
        LoadedVehicle = vehicle;
        Orders = orders;
    }

    /// <summary>
    /// Explica en lenguaje claro qué se revirtió y en qué estado quedó el pedido (en pasado), por ejemplo:
    /// «Se deshizo la asignación del pedido #4 a VEH-003. El pedido volvió a Pendiente y recuperó su turno en la cola.»
    /// Complejidad: O(1).
    /// </summary>
    public string DescribeUndo() => Describe(future: false);

    /// <summary>
    /// Lo mismo que <see cref="DescribeUndo"/> pero en futuro, para anticipar el efecto (ToolTip de Deshacer):
    /// «Deshará la asignación del pedido #4 a VEH-003». Complejidad: O(1).
    /// </summary>
    public string DescribePendingUndo() => Describe(future: true);

    private string Describe(bool future)
    {
        string head(string what) => (future ? "Deshará " : "Se deshizo ") + what;
        string vehicle = LoadedVehicle?.VehicleId ?? "el vehículo";
        string order = $"pedido #{OrderId}";
        string back(string state) => future ? $" El pedido volverá a {state}" : $" El pedido volvió a {state}";

        switch (Action)
        {
            case AuditAction.OrderRegistered:
            {
                string tracking = Order is { PackageCount: > 0 } o ? o.Packages[0].TrackingNumber : "del pedido";
                return head($"el registro del {order}.") + (future
                    ? $" La guía {tracking} quedará libre."
                    : $" La guía {tracking} quedó libre.");
            }
            case AuditAction.OrderAssigned:
                return head($"la asignación del {order} a {vehicle}.") + back("Pendiente") +
                       (future ? " y recuperará su turno en la cola." : " y recuperó su turno en la cola.");

            case AuditAction.VehicleDeparted:
            {
                int n = Orders.Length;
                string pending = n == 1 ? "Su pedido" : $"Sus {n} pedidos";
                string verb = future ? (n == 1 ? "volverá" : "volverán") : (n == 1 ? "volvió" : "volvieron");
                return head($"la salida de {vehicle}.") + $" {pending} {verb} a Asignado.";
            }
            case AuditAction.OrderCancelled:
                return PreviousStatus == OrderStatus.Pending
                    ? head($"la cancelación del {order}.") + back("Pendiente") +
                      (future ? " y recuperará su turno en la cola." : " y recuperó su turno en la cola.")
                    : head($"la cancelación del {order}.") + back("Asignado") +
                      (future ? $" y se cargará de nuevo en {vehicle}." : $" y se cargó de nuevo en {vehicle}.");

            case AuditAction.OrderDelivered:
            {
                string text = head($"la entrega del {order}.") + back("En ruta") +
                              (future ? $" con {vehicle}." : $" con {vehicle}.");
                if (ClearedRoute is not null)
                    text += future ? $" La ruta de {vehicle} volverá a estar activa."
                                   : $" La ruta de {vehicle} volvió a estar activa.";
                return text;
            }
            default:
                return "Este registro es solo informativo: no hay nada que revertir.";
        }
    }

    public override string ToString() => Action == AuditAction.VehicleDeparted
        ? $"[{Timestamp:HH:mm:ss}] Vehículo {LoadedVehicle?.VehicleId}: {Description}"
        : $"[{Timestamp:HH:mm:ss}] Pedido #{OrderId}: {Description}";
}