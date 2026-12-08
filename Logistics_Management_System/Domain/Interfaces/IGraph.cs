using Logistics_Management_System.Domain.Entities;
namespace Logistics_Management_System.Domain.Interfaces;
public interface IGraph
{
    int VertexCount { get; }
    void AddNode(LogisticsNode node);

    /// <summary>
    /// Agrega un tramo ponderado entre dos vértices. Por omisión es bidireccional (no dirigido):
    /// se guardan las aristas de ida y de vuelta. Con <paramref name="bidirectional"/> en <c>false</c>
    /// solo se guarda <paramref name="from"/> → <paramref name="to"/> (calle de un sentido).
    /// </summary>
    /// <param name="from">Índice del vértice de origen.</param>
    /// <param name="to">Índice del vértice de destino.</param>
    /// <param name="weight">Peso (costo) del tramo.</param>
    /// <param name="bidirectional">Si el tramo se recorre en los dos sentidos.</param>
    void AddEdge(int from, int to, double weight, bool bidirectional = true);

    /// <summary>
    /// Elimina la arista <paramref name="from"/> → <paramref name="to"/> (cierre de un tramo).
    /// Si el tramo es bidireccional, elimina también el sentido contrario.
    /// </summary>
    /// <returns><c>true</c> si la arista existía y se eliminó.</returns>
    bool RemoveEdge(int from, int to);

    /// <summary>Indica si existe la arista dirigida <paramref name="from"/> → <paramref name="to"/>.</summary>
    bool HasEdge(int from, int to);

    /// <summary>
    /// Devuelve la primera arista de la lista de adyacencia del vértice indicado.
    /// </summary>
    RoadEdge? GetAdjacencyHead(int vertex);

    /// <summary>
    /// Obtiene el nodo logístico por su índice de vértice.
    /// </summary>
    LogisticsNode GetNode(int vertex);
}
