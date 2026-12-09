using Logistics_Management_System.Domain.Entities;

namespace Logistics_Management_System.Services;

/// <summary>Posibles desenlaces de cargar un viaje.</summary>
public enum TripOutcome
{
    Loaded,

    /// <summary>El vehículo va en ruta o está en reparación.</summary>
    VehicleNotAvailable,

    /// <summary>El vehículo no está en un centro de distribución: hay que reubicarlo.</summary>
    VehicleNotAtCenter,

    /// <summary>Se pidió cargar una selección vacía.</summary>
    NothingSelected,

    NoPendingOrders,
    OnlyUnreachableOrders,

    /// <summary>Los pedidos del camino no caben por peso o por número.</summary>
    NothingFits,

    /// <summary>Ninguno de los pedidos considerados está en el camino del viaje.</summary>
    NoneOnPath
}

/// <summary>Resultado de cargar un viaje en un vehículo.</summary>
/// <param name="Destination">Destino de referencia del viaje, o -1 si no se llegó a calcular.</param>
/// <param name="OffPath">Pedidos considerados cuyo destino no está en el camino.</param>
/// <param name="NotFitting">Pedidos del camino que no cupieron.</param>
/// <param name="Unreachable">Pedidos sin camino desde el origen.</param>
public sealed record TripResult(TripOutcome Outcome, Vehicle Vehicle, Order[]? Orders = null, int Destination = -1,
                                int[]? Route = null, int OffPath = 0, int NotFitting = 0, int Unreachable = 0)
{
    public Order[] Loaded => Orders ?? Array.Empty<Order>();
    public int[] Path => Route ?? Array.Empty<int>();
    public bool Success => Outcome == TripOutcome.Loaded;
}
