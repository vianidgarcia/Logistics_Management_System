namespace Logistics_Management_System.Domain.Entities;

/// <summary>
/// Un tramo de la red vial tal como lo ve el usuario: extremos, distancia y si se recorre
/// en los dos sentidos. Un tramo bidireccional aparece una sola vez (no una por sentido).
/// También guarda los datos originales de un tramo cerrado para poder reabrirlo.
/// </summary>
public sealed class RoadSegment
{
    /// <summary>Nodo de origen (en un tramo de un solo sentido, desde donde se circula).</summary>
    public int From { get; }

    /// <summary>Nodo de destino.</summary>
    public int To { get; }

    /// <summary>Distancia del tramo en km.</summary>
    public double Weight { get; }

    /// <summary><c>true</c> si el tramo se recorre en ambos sentidos.</summary>
    public bool IsBidirectional { get; }

    public RoadSegment(int from, int to, double weight, bool isBidirectional)
    {
        From = from;
        To = to;
        Weight = weight;
        IsBidirectional = isBidirectional;
    }

    /// <summary>Indica si el tramo une los nodos indicados (en cualquier orden si es bidireccional).</summary>
    public bool Connects(int a, int b) =>
        (From == a && To == b) || (IsBidirectional && From == b && To == a);
}
