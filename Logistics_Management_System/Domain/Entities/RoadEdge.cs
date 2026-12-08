namespace Logistics_Management_System.Domain.Entities;
/// <summary>
/// Arista de la lista de adyacencia: un sentido de un tramo de carretera.
/// Un tramo bidireccional ocupa dos aristas (una por sentido); una calle de un sentido, una sola.
/// </summary>
public sealed class RoadEdge
{
    public int Destination { get; }
    public double Weight { get; }

    /// <summary>
    /// <c>true</c> si el tramo se recorre en los dos sentidos (hay otra arista en sentido contrario).
    /// El mapa lo usa para dibujar línea simple o flecha.
    /// </summary>
    public bool IsBidirectional { get; }

    public RoadEdge? Next { get; set; }
    public RoadEdge(int destination, double weight, bool isBidirectional = false)
    {
        Destination = destination;
        Weight = weight;
        IsBidirectional = isBidirectional;
        Next = null;
    }
}
