using Logistics_Management_System.Config;
using Logistics_Management_System.Domain.Entities;
using Logistics_Management_System.Domain.Enums;
using Logistics_Management_System.Services;

namespace Logistics_Management_System.Tests;

internal enum AssignmentOutcome { Assigned, NoPendingOrders, NothingFits, AllVehiclesOnRoute, OnlyUnreachableOrders }

internal sealed record AssignmentResult(AssignmentOutcome Outcome, Order? Order = null, Vehicle? Vehicle = null,
                                        int SkippedCount = 0, int UnreachableCount = 0)
{
    public bool Success => Outcome == AssignmentOutcome.Assigned;
}

internal static class DispatchHelpers
{
    /// <summary>Configuración con toda la flota en el depósito.</summary>
    public static AppConfig SingleDepot()
    {
        VehicleConfig[] fleet = new AppConfig().Fleet;
        VehicleConfig[] moved = new VehicleConfig[fleet.Length];
        for (int i = 0; i < fleet.Length; i++) moved[i] = fleet[i] with { StartNodeId = 0 };
        return new AppConfig { Fleet = moved };
    }

    public static LogisticsService NewService() => LogisticsService.Create(SingleDepot());

    /// <summary>
    /// Carga un solo pedido: el más urgente que se pueda subir, en el vehículo disponible de su origen con
    /// menos peso libre.
    /// </summary>
    public static AssignmentResult AssignNextOrder(this LogisticsService service)
    {
        Order[] pending = service.GetDispatchOrder();
        if (pending.Length == 0) return new AssignmentResult(AssignmentOutcome.NoPendingOrders);
        if (service.AllVehiclesOnRoute) return new AssignmentResult(AssignmentOutcome.AllVehiclesOnRoute);

        int skipped = 0, unreachable = 0;
        foreach (Order order in pending)
        {
            if (!service.GetReachability(order.OriginNodeId)[order.DestinationNodeId]) { unreachable++; continue; }

            bool[] tried = new bool[service.Fleet.Count];
            while (true)
            {
                int best = -1;
                for (int i = 0; i < service.Fleet.Count; i++)
                {
                    Vehicle v = service.Fleet[i];
                    if (tried[i] || v.Status != VehicleStatus.Disponible || v.CurrentNodeId != order.OriginNodeId ||
                        !v.CanLoad(order)) continue;
                    if (best < 0 || v.RemainingWeightKg() < service.Fleet[best].RemainingWeightKg()) best = i;
                }
                if (best < 0) break;
                tried[best] = true;
                TripResult trip = service.LoadTrip(service.Fleet[best].VehicleId, new[] { order.OrderId });
                if (trip.Success)
                    return new AssignmentResult(AssignmentOutcome.Assigned, order, service.Fleet[best], skipped, unreachable);
            }
            skipped++;
        }

        AssignmentOutcome outcome = skipped == 0 ? AssignmentOutcome.OnlyUnreachableOrders : AssignmentOutcome.NothingFits;
        return new AssignmentResult(outcome, SkippedCount: skipped, UnreachableCount: unreachable);
    }
}
