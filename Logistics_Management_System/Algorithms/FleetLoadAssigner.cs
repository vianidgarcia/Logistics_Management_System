using Logistics_Management_System.Domain.Entities;

namespace Logistics_Management_System.Algorithms;

/// <summary>
/// Asignación de carga: recibe el pedido que salió de la cola de prioridad y lo carga en el vehículo
/// de menor capacidad de peso restante en el que sí cabe (mejor ajuste, best-fit). Así los vehículos
/// pequeños se aprovechan y los grandes quedan libres para pedidos pesados. Los vehículos que ya
/// salieron a ruta no reciben carga.
/// Complejidad: O(v · p), con v vehículos y p pedidos por vehículo (el peso cargado se recalcula).
/// </summary>
public sealed class FleetLoadAssigner
{
    /// <summary>Carga el pedido en el vehículo donde cabe con menos holgura de peso.</summary>
    /// <returns>El vehículo que lo recibió, o <c>null</c> si ninguno tiene capacidad.</returns>
    public Vehicle? Assign(Fleet fleet, Order order)
    {
        ArgumentNullException.ThrowIfNull(fleet);
        ArgumentNullException.ThrowIfNull(order);

        Vehicle? best = null;
        double bestRemaining = double.MaxValue;

        for (int i = 0; i < fleet.Count; i++)
        {
            Vehicle vehicle = fleet[i];
            // Un vehículo que ya salió a ruta no recibe carga hasta volver al depósito
            if (vehicle.ActiveRoute is not null || !vehicle.CanLoad(order))
                continue;

            // Estrictamente menor: en empate gana el primero de la flota
            double remaining = vehicle.RemainingWeightKg();
            if (remaining < bestRemaining)
            {
                best = vehicle;
                bestRemaining = remaining;
            }
        }

        if (best is not null)
            best.TryLoadOrder(order);
        return best;
    }
}
