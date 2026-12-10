using Logistics_Management_System.Domain.Enums;

namespace Logistics_Management_System.Domain.Entities;


public sealed class Vehicle
{
    public string VehicleId { get; }
    public string LicensePlate { get; set; }
    public double MaxWeightKg { get; }
    /// <summary>Máximo de pedidos (no de paquetes) que puede llevar el vehículo a la vez.</summary>
    public int MaxOrderCount { get; }
    public Order[] AssignedOrders { get; private set; }

    public int AssignedOrderCount { get; private set; }

    /// <summary>
    /// Hoja de ruta con la que el vehículo salió, o <c>null</c> si no va en ruta.
    /// Se fija en la salida y se limpia al entregar su último pedido en ruta.
    /// </summary>
    public DeliveryRoute? ActiveRoute { get; internal set; }

    /// <summary>Estado actual del vehículo.</summary>
    public VehicleStatus Status { get; private set; } = VehicleStatus.Disponible;

    /// <summary>Nodo donde está el vehículo; mientras va en ruta, el nodo del que salió.</summary>
    public int CurrentNodeId { get; internal set; }

    /// <summary>Destino de referencia del viaje que se está cargando, o -1 si no hay carga.</summary>
    internal int TripDestinationNodeId { get; set; } = -1;

    /// <summary>Cambia el estado validando la transición con <see cref="VehicleStatusRules"/>. O(1).</summary>
    /// <exception cref="InvalidOperationException">Si la transición no es válida.</exception>
    public void ChangeStatus(VehicleStatus next)
    {
        if (!VehicleStatusRules.IsValidTransition(Status, next))
            throw new InvalidOperationException(
                $"{VehicleId} no puede pasar de «{VehicleStatusRules.NameOf(Status)}» a «{VehicleStatusRules.NameOf(next)}».");
        Status = next;
    }

    /// <summary>Sale a ruta con la hoja indicada. O(1).</summary>
    internal void Depart(DeliveryRoute route)
    {
        ChangeStatus(VehicleStatus.EnRuta);
        ActiveRoute = route;
        TripDestinationNodeId = -1;
    }

    /// <summary>Termina la ruta: regresa al nodo de salida y queda disponible. No simula el recorrido de vuelta. O(1).</summary>
    internal void CompleteRoute()
    {
        if (ActiveRoute is null) return;
        CurrentNodeId = ActiveRoute.OriginNodeId;
        ActiveRoute = null;
        ChangeStatus(VehicleStatus.Disponible);
    }

    /// <summary>Reversión de <see cref="CompleteRoute"/>, de uso exclusivo del Undo. O(1).</summary>
    internal void RestoreRoute(DeliveryRoute route)
    {
        ActiveRoute = route;
        CurrentNodeId = route.OriginNodeId;
        Status = VehicleStatus.EnRuta;
    }

    /// <summary>Reversión de <see cref="Depart"/>, de uso exclusivo del Undo. O(1).</summary>
    internal void CancelDeparture(int tripDestinationNodeId)
    {
        ActiveRoute = null;
        TripDestinationNodeId = tripDestinationNodeId;
        Status = VehicleStatus.Disponible;
    }

    public Vehicle(string vehicleId, string licensePlate, double maxWeightKg, int maxOrderCount, int startNodeId = 0)
    {
        CurrentNodeId = startNodeId;
        VehicleId = vehicleId;
        LicensePlate = licensePlate;
        MaxWeightKg = maxWeightKg;
        MaxOrderCount = maxOrderCount;
        AssignedOrders = new Order[maxOrderCount];
        AssignedOrderCount = 0;
    }
    public double CurrentWeightKg()
    {
        double total = 0;
        for (int i = 0; i < AssignedOrderCount; i++)
            total += AssignedOrders[i].TotalWeightKg();
        return total;
    }

    /// <summary>Cuántos de los pedidos cargados están en el estado indicado. O(p).</summary>
    public int CountByStatus(OrderStatus status)
    {
        int count = 0;
        for (int i = 0; i < AssignedOrderCount; i++)
            if (AssignedOrders[i].Status == status) count++;
        return count;
    }

    /// <summary>Capacidad de peso que le queda al vehículo, en kg. O(p).</summary>
    public double RemainingWeightKg() => MaxWeightKg - CurrentWeightKg();

    /// <summary>Indica si el pedido cabe por cupo de pedidos y por peso. O(p).</summary>
    public bool CanLoad(Order order) =>
        AssignedOrderCount < MaxOrderCount &&
        CurrentWeightKg() + order.TotalWeightKg() <= MaxWeightKg;

    public bool TryLoadOrder(Order order)
    {
        if (!CanLoad(order))
            return false;
        if (AssignedOrderCount == AssignedOrders.Length)
        {
            Order[] expanded = new Order[AssignedOrders.Length * 2];
            for (int i = 0; i < AssignedOrderCount; i++)
                expanded[i] = AssignedOrders[i];
            AssignedOrders = expanded;
        }

        AssignedOrders[AssignedOrderCount++] = order;
        order.AssignedVehicle = this;
        return true;
    }

    /// <summary>
    /// Baja el último pedido cargado (LIFO), para revertir un despacho.
    /// </summary>
    /// <returns>El pedido retirado, o <c>null</c> si el vehículo está vacío.</returns>
    public Order? UnloadLastOrder()
    {
        if (AssignedOrderCount == 0)
            return null;

        Order order = AssignedOrders[--AssignedOrderCount];
        AssignedOrders[AssignedOrderCount] = default!;
        order.AssignedVehicle = null;
        if (AssignedOrderCount == 0) TripDestinationNodeId = -1;
        return order;
    }

    /// <summary>
    /// Baja un pedido concreto de la carga (por ejemplo, al entregarlo) y compacta el arreglo.
    /// Complejidad: O(p), con p pedidos cargados.
    /// </summary>
    /// <returns><c>true</c> si el pedido estaba cargado en este vehículo.</returns>
    public bool Unload(Order order)
    {
        int index = -1;
        for (int i = 0; i < AssignedOrderCount; i++)
            if (ReferenceEquals(AssignedOrders[i], order)) { index = i; break; }

        if (index < 0)
            return false;

        for (int i = index; i < AssignedOrderCount - 1; i++)
            AssignedOrders[i] = AssignedOrders[i + 1];

        AssignedOrders[--AssignedOrderCount] = default!;
        order.AssignedVehicle = null;
        if (AssignedOrderCount == 0) TripDestinationNodeId = -1;
        return true;
    }

    public override string ToString() =>
        $"{VehicleId} ({LicensePlate}) — Carga: {CurrentWeightKg():F2}/{MaxWeightKg} kg " +
        $"| Pedidos: {AssignedOrderCount}/{MaxOrderCount}";
}