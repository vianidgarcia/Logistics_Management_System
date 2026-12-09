using Logistics_Management_System.Domain.Entities;
using Logistics_Management_System.Domain.Enums;
using Logistics_Management_System.Domain.Interfaces;

namespace Logistics_Management_System.Services;

/// <summary>
/// Pila de auditoría del sistema y reversión (Undo) de cada tipo de acción. Una sola responsabilidad:
/// guardar el historial LIFO de eventos y deshacerlos. Para revertir necesita tocar el historial de pedidos
/// y la cola de despacho, así que <see cref="UndoLastAction"/> los recibe como parámetros (no los posee).
/// </summary>
internal sealed class AuditTrail
{
    private readonly IStack<AuditRecord> _stack;

    public AuditTrail(IStack<AuditRecord> stack)
    {
        ArgumentNullException.ThrowIfNull(stack);
        _stack = stack;
    }

    /// <summary>Número de registros en la pila.</summary>
    public int Depth => _stack.Count;

    /// <summary>Apila un evento.</summary>
    public void Push(AuditRecord record) => _stack.Push(record);

    /// <summary>Registros de la pila, de la cima al fondo.</summary>
    public AuditRecord[] ToArray() => _stack.ToArray();

    /// <summary>Registro de la cima sin extraerlo, o <c>null</c> si no hay historial. O(1).</summary>
    public AuditRecord? PeekLast() => _stack.IsEmpty ? null : _stack.Peek();

    /// <summary>
    /// Revierte el último evento (Undo, LIFO):
    /// • Registro: quita el paquete del índice y del historial, y cancela el pedido en la cola.
    /// • Asignación: regresa el pedido a Pending, lo baja del vehículo y lo reencola en su lugar original.
    /// • Cancelación: restaura el estado anterior (reencola en su lugar o recarga en su vehículo).
    /// • Salida del vehículo: sus pedidos vuelven a Assigned y se borra la ruta activa.
    /// • Entrega: lo regresa a en ruta y lo recarga en su vehículo.
    /// </summary>
    /// <returns>El registro revertido, o <c>null</c> si la pila está vacía.</returns>
    public AuditRecord? UndoLastAction(OrderRegistry registry, DispatchCoordinator dispatch)
    {
        if (_stack.IsEmpty) return null;

        AuditRecord record = _stack.Pop();

        if (record.Items.Length > 0)
            for (int i = record.Items.Length - 1; i >= 0; i--)
                Revert(record.Items[i], registry, dispatch);
        else
            Revert(record, registry, dispatch);

        return record;
    }

    private static void Revert(AuditRecord record, OrderRegistry registry, DispatchCoordinator dispatch)
    {
        switch (record.Action)
        {
            case AuditAction.OrderRegistered:
                RevertRegistration(record.Order!, registry, dispatch);
                break;
            case AuditAction.OrderAssigned:
                RevertAssignment(record, dispatch);
                break;
            case AuditAction.VehicleDeparted:
                RevertDeparture(record, dispatch);
                break;
            case AuditAction.OrderCancelled:
                RevertCancellation(record, dispatch);
                break;
            case AuditAction.OrderDelivered:
                RevertDelivery(record);
                break;
            case AuditAction.VehicleRelocated:
                record.LoadedVehicle!.CurrentNodeId = record.PreviousNodeId;
                break;
            case AuditAction.VehicleRepairChanged:
                record.LoadedVehicle!.ChangeStatus(record.PreviousVehicleStatus);
                break;
        }
    }

    /// <summary>
    /// Como la pila es LIFO, el pedido a revertir siempre es el último del historial
    /// y sigue pendiente dentro del buffer de recepción o del heap.
    /// </summary>
    private static void RevertRegistration(Order order, OrderRegistry registry, DispatchCoordinator dispatch)
    {
        registry.RemoveLast(order);
        order.ChangeStatus(OrderStatus.Cancelled);
        dispatch.MarkStale();
    }

    /// <summary>
    /// Deshace una asignación: descarga el pedido del vehículo, lo regresa a Pending y lo reencola
    /// con su secuencia original (recupera su lugar en la cola).
    /// </summary>
    private static void RevertAssignment(AuditRecord record, DispatchCoordinator dispatch)
    {
        Order order = record.Order!;

        record.LoadedVehicle?.Unload(order);
        if (record.LoadedVehicle is { AssignedOrderCount: > 0 } vehicle && record.TripDestinationNodeId >= 0)
            vehicle.TripDestinationNodeId = record.TripDestinationNodeId;
        order.RestoreStatus(record.PreviousStatus);
        dispatch.ReturnToQueue(order);
    }

    /// <summary>
    /// Deshace una cancelación. Si estaba pendiente y su entrada marcada sigue en el buffer o en el heap,
    /// basta quitar la marca (descuenta el borrado perezoso); si ya se había descartado, se reencola con su
    /// secuencia original. Si estaba asignado, se recarga en el mismo vehículo. Complejidad: O(n) por la
    /// búsqueda de la entrada marcada.
    /// </summary>
    private static void RevertCancellation(AuditRecord record, DispatchCoordinator dispatch)
    {
        Order order = record.Order!;
        order.RestoreStatus(record.PreviousStatus);

        if (record.PreviousStatus == OrderStatus.Pending)
        {
            dispatch.ReturnToQueue(order);
        }
        else if (record.LoadedVehicle is null || !record.LoadedVehicle.TryLoadOrder(order))
        {
            throw new InvalidOperationException(
                $"No se pudo recargar el pedido #{order.OrderId}: el estado no coincide con la auditoría.");
        }
        else
        {
            record.LoadedVehicle.TripDestinationNodeId = record.TripDestinationNodeId;
        }
    }

    /// <summary>
    /// Deshace una salida: los pedidos que salieron vuelven a <c>Assigned</c>, los que la salida devolvió a la
    /// cola se cargan otra vez y el vehículo queda disponible donde estaba.
    /// </summary>
    private static void RevertDeparture(AuditRecord record, DispatchCoordinator dispatch)
    {
        Vehicle vehicle = record.LoadedVehicle!;
        for (int i = 0; i < record.Orders.Length; i++)
            record.Orders[i].RestoreStatus(OrderStatus.Assigned);

        for (int i = 0; i < record.ReturnedOrders.Length; i++)
        {
            Order order = record.ReturnedOrders[i];
            if (!vehicle.TryLoadOrder(order))
                throw new InvalidOperationException(
                    $"No se pudo recargar el pedido #{order.OrderId}: el estado no coincide con la auditoría.");
            order.RestoreStatus(OrderStatus.Assigned);
            if (order.IsQueued) dispatch.MarkStale();
        }
        vehicle.CancelDeparture(record.TripDestinationNodeId);
    }

    /// <summary>
    /// Deshace una entrega: el pedido vuelve a ir en ruta, se recarga en el vehículo que lo llevaba y,
    /// si se había limpiado, se restaura la ruta activa. Como la pila es LIFO, el vehículo está igual que
    /// cuando se entregó y el pedido cabe.
    /// </summary>
    private static void RevertDelivery(AuditRecord record)
    {
        Order order = record.Order!;
        Vehicle vehicle = record.LoadedVehicle!;

        if (!vehicle.TryLoadOrder(order))
            throw new InvalidOperationException(
                $"No se pudo recargar el pedido #{order.OrderId} en {vehicle.VehicleId}: el estado no coincide con la auditoría.");

        order.RestoreStatus(record.PreviousStatus);
        if (record.ClearedRoute is not null)
            vehicle.RestoreRoute(record.ClearedRoute);
    }
}
