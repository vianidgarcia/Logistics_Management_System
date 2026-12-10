namespace Logistics_Management_System.Domain.Entities;

/// <summary>
/// Hoja de ruta activa de un vehículo: el recorrido calculado con Dijkstra al salir del depósito,
/// con los nodos visitados, las paradas de entrega, la distancia total y los pedidos que lleva.
/// Es una fotografía de la salida: no cambia mientras el vehículo hace sus entregas.
/// </summary>
public sealed class DeliveryRoute
{
    /// <summary>Nodos recorridos en orden, empezando por el nodo de salida (incluye los intermedios de cada tramo).</summary>
    public int[] Nodes { get; }

    /// <summary>Nodo desde donde salió el vehículo; a él regresa al completar la ruta.</summary>
    public int OriginNodeId => Nodes[0];

    /// <summary>Nodos de entrega en el orden en que se visitan (vecino más cercano).</summary>
    public int[] Stops { get; }

    /// <summary>Distancia en km del tramo que lleva a cada parada, en el mismo orden que <see cref="Stops"/>.</summary>
    public double[] LegDistancesKm { get; }

    /// <summary>Distancia total del recorrido, en km.</summary>
    public double TotalDistanceKm { get; }

    /// <summary>Pedidos que salieron en esta ruta.</summary>
    public Order[] Orders { get; }

    public DeliveryRoute(int[] nodes, int[] stops, double[] legDistancesKm, double totalDistanceKm, Order[] orders)
    {
        Nodes = nodes;
        Stops = stops;
        LegDistancesKm = legDistancesKm;
        TotalDistanceKm = totalDistanceKm;
        Orders = orders;
    }
}
