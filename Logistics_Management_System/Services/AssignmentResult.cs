using Logistics_Management_System.Domain.Entities;

namespace Logistics_Management_System.Services;

/// <summary>Posibles desenlaces de <see cref="LogisticsService.AssignNextOrder"/>.</summary>
public enum AssignmentOutcome
{
    /// <summary>Se cargó un pedido en un vehículo.</summary>
    Assigned,

    /// <summary>No había pedidos pendientes.</summary>
    NoPendingOrders,

    /// <summary>Había pedidos pendientes y vehículos en el depósito, pero ningún pedido cabe por peso o cupo.</summary>
    NothingFits,

    /// <summary>Todos los vehículos tienen una ruta activa: ninguno está en el depósito para recibir pedidos.</summary>
    AllVehiclesOnRoute,

    /// <summary>Solo quedaban pedidos cuyo destino no tiene camino desde el depósito.</summary>
    OnlyUnreachableOrders
}

/// <summary>
/// Resultado de asignar el siguiente pedido: qué pasó, qué pedido se asignó y a qué vehículo.
/// </summary>
/// <param name="Outcome">Desenlace de la asignación.</param>
/// <param name="Order">Pedido asignado (solo si <see cref="AssignmentOutcome.Assigned"/>).</param>
/// <param name="Vehicle">Vehículo que lo recibió (solo si <see cref="AssignmentOutcome.Assigned"/>).</param>
/// <param name="SkippedCount">Pedidos que se revisaron y no cupieron; conservan su lugar en la cola.</param>
/// <param name="UnreachableCount">Pedidos que se saltaron porque su destino no tiene camino desde el depósito;
/// conservan su turno y se cuentan aparte de los que no cupieron.</param>
public sealed record AssignmentResult(AssignmentOutcome Outcome, Order? Order = null,
                                      Vehicle? Vehicle = null, int SkippedCount = 0, int UnreachableCount = 0)
{
    /// <summary>Indica si se asignó un pedido.</summary>
    public bool Success => Outcome == AssignmentOutcome.Assigned;
}
