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

    /// <summary>Pedidos afectados por una salida o por un lote; vacío en los demás eventos.</summary>
    public Order[] Orders { get; } = Array.Empty<Order>();

    /// <summary>Eventos que componen un lote; se deshacen juntos. Vacío si no es un lote.</summary>
    public AuditRecord[] Items { get; } = Array.Empty<AuditRecord>();

    /// <summary>Pedidos que la salida devolvió a la cola.</summary>
    internal Order[] ReturnedOrders { get; init; } = Array.Empty<Order>();

    /// <summary>Destino de referencia que tenía el viaje antes del evento.</summary>
    internal int TripDestinationNodeId { get; init; } = -1;

    /// <summary>Nodo donde estaba el vehículo antes de reubicarlo.</summary>
    internal int PreviousNodeId { get; init; }

    /// <summary>Estado del vehículo antes de entrar o salir de reparación.</summary>
    internal VehicleStatus PreviousVehicleStatus { get; init; }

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

    /// <summary>Evento manual sobre un vehículo (reubicación o reparación).</summary>
    public AuditRecord(AuditAction action, Vehicle vehicle, string description)
        : this(action, vehicle, Array.Empty<Order>(), description) { }

    private AuditRecord(AuditRecord[] items, Vehicle? vehicle)
        : this(0, $"Lote de {items.Length} pedidos")
    {
        Action = items[0].Action;
        PreviousStatus = items[0].PreviousStatus;
        LoadedVehicle = vehicle;
        Items = items;
        Orders = new Order[items.Length];
        for (int i = 0; i < items.Length; i++) Orders[i] = items[i].Order!;
    }

    /// <summary>Agrupa eventos del mismo tipo en un solo registro; con uno solo devuelve ese mismo.</summary>
    internal static AuditRecord Batch(AuditRecord[] items, Vehicle? vehicle = null) =>
        items.Length == 1 ? items[0] : new AuditRecord(items, vehicle);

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

        if (Items.Length > 0)
        {
            string many = $"{Items.Length} pedidos";
            return Action switch
            {
                AuditAction.OrderAssigned => head($"la asignación de {many} a {vehicle}.") +
                    (future ? " Volverán a Pendiente y recuperarán su turno." : " Volvieron a Pendiente y recuperaron su turno."),
                AuditAction.OrderCancelled => head($"la cancelación de {many}.") +
                    (future ? " Volverán a su estado anterior." : " Volvieron a su estado anterior."),
                _ => head($"la entrega de {many}.") + (future ? " Volverán a En ruta." : " Volvieron a En ruta.")
            };
        }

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
            case AuditAction.VehicleRelocated:
                return head($"la reubicación de {vehicle}.");
            case AuditAction.VehicleRepairChanged:
                return head($"el cambio de reparación de {vehicle}.") +
                       (future ? " Volverá a " : " Volvió a ") + VehicleStatusRules.NameOf(PreviousVehicleStatus) + ".";
            default:
                return "Este registro es solo informativo: no hay nada que revertir.";
        }
    }

    public override string ToString() =>
        Action is AuditAction.VehicleDeparted or AuditAction.VehicleRelocated or AuditAction.VehicleRepairChanged
        ? $"[{Timestamp:HH:mm:ss}] Vehículo {LoadedVehicle?.VehicleId}: {Description}"
        : $"[{Timestamp:HH:mm:ss}] Pedido #{OrderId}: {Description}";
}