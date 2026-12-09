using Logistics_Management_System.Domain.Entities;
using Logistics_Management_System.Domain.Enums;

namespace Logistics_Management_System.Services;

/// <summary>
/// Consultas de solo lectura sobre el estado de la flota: situación de cada vehículo, qué vehículo conviene
/// despachar y cuántas entregas faltan para liberar uno.
/// </summary>
internal sealed class FleetMonitor
{
    private readonly Fleet _fleet;
    private readonly DispatchCoordinator _dispatch;

    public FleetMonitor(Fleet fleet, DispatchCoordinator dispatch)
    {
        _fleet = fleet;
        _dispatch = dispatch;
    }

    /// <summary>Indica si todos los vehículos están en ruta, así que no se puede asignar. O(v).</summary>
    public bool AllVehiclesOnRoute => _fleet.AllOnRoute();

    /// <summary>Entregas que faltan para que el primer vehículo en ruta vuelva al depósito (0 si ninguno está en ruta). O(v).</summary>
    public int DeliveriesToFreeFirstVehicle => _fleet.FewestDeliveriesToFreeAVehicle();

    /// <summary>
    /// Situación actual de cada vehículo (en ruta o en el depósito, peso y cupo libres, entregas que faltan).
    /// Complejidad: O(v · p).
    /// </summary>
    public VehicleSituation[] GetFleetSituation()
    {
        VehicleSituation[] result = new VehicleSituation[_fleet.Count];
        for (int i = 0; i < result.Length; i++)
        {
            Vehicle v = _fleet[i];
            bool onRoute = v.Status == VehicleStatus.EnRuta;
            result[i] = new VehicleSituation(v.VehicleId, onRoute, v.RemainingWeightKg(),
                                             v.MaxOrderCount - v.AssignedOrderCount, v.AssignedOrderCount,
                                             onRoute ? v.CountByStatus(OrderStatus.InTransit) : 0,
                                             v.Status, v.CurrentNodeId);
        }
        return result;
    }

    /// <summary>
    /// Vehículo en el depósito con pedidos asignados al que no le cabe ningún pedido pendiente: lo único útil
    /// que se puede hacer con él es darle salida. <c>null</c> si no hay ninguno. Complejidad: O(n log n + n · v).
    /// </summary>
    public Vehicle? GetVehicleReadyToDepart()
    {
        for (int i = 0; i < _fleet.Count; i++)
        {
            Vehicle v = _fleet[i];
            if (v.Status != VehicleStatus.Disponible || v.AssignedOrderCount == 0) continue;
            Order[] pending = _dispatch.GetDispatchOrder(v.CurrentNodeId);
            bool fitsAny = false;
            for (int k = 0; k < pending.Length && !fitsAny; k++)
                fitsAny = v.CanLoad(pending[k]);
            if (!fitsAny) return v;
        }
        return null;
    }
}
