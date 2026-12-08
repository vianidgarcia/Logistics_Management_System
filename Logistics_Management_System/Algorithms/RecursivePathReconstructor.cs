using Logistics_Management_System.Domain.Interfaces;
using static Logistics_Management_System.Algorithms.DijkstraRouter;

namespace Logistics_Management_System.Algorithms;

/// <summary>
/// Reconstruye recursivamente la hoja de ruta (secuencia de vértices) a partir
/// del arreglo de predecesores generado por <see cref="DijkstraRouter"/>.
/// La reconstrucción opera en tiempo O(V) y no usa colecciones nativas.
/// </summary>
public sealed class RecursivePathReconstructor
{
    private readonly IGraph _graph;

    /// <summary>
    /// Inicializa el reconstructor con el grafo de referencia.
    /// </summary>
    public RecursivePathReconstructor(IGraph graph)
    {
        _graph = graph;
    }

    // ── Resultado de la reconstrucción ───────────────────────────────────────

    /// <summary>
    /// Resultado de la reconstrucción de una ruta entre dos vértices.
    /// </summary>
    public sealed class RouteResult
    {
        /// <summary>Arreglo de índices de vértices que forman la ruta (vacío si no hay ruta).</summary>
        public int[]   Path           { get; }

        /// <summary>Distancia total de la ruta.</summary>
        public double  TotalDistance  { get; }

        /// <summary>Indica si existe una ruta válida entre origen y destino.</summary>
        public bool    HasRoute       { get; }

        internal RouteResult(int[] path, double totalDistance, bool hasRoute)
        {
            Path          = path;
            TotalDistance = totalDistance;
            HasRoute      = hasRoute;
        }
    }

    // ── Método principal ─────────────────────────────────────────────────────

    /// <summary>
    /// Reconstruye la ruta desde el origen hasta <paramref name="destination"/>
    /// usando el <paramref name="result"/> de Dijkstra.
    /// </summary>
    /// <param name="result">Resultado de <see cref="DijkstraRouter.ComputeShortestPaths"/>.</param>
    /// <param name="destination">Vértice de destino.</param>
    /// <returns>Resultado con la secuencia de vértices y la distancia total.</returns>
    public RouteResult ReconstructPath(DijkstraResult result, int destination)
    {
        // Sin ruta: distancia infinita o sin predecesor (excepto la fuente)
        if (result.Distances[destination] == double.MaxValue)
            return new RouteResult(Array.Empty<int>(), 0, false);

        // Contar la profundidad de la ruta para dimensionar el arreglo
        int depth = CountDepth(result.Predecessors, destination, result.Source);

        int[] path  = new int[depth];
        int   index = 0;

        // La recursión llega primero al origen y escribe al regresar, así la ruta queda origen → destino
        FillPath(result.Predecessors, destination, result.Source, path, ref index);

        return new RouteResult(path, result.Distances[destination], true);
    }

    /// <summary>
    /// Genera una cadena de texto legible con los nombres de los nodos de la ruta.
    /// </summary>
    /// <param name="result">Resultado de <see cref="DijkstraRouter.ComputeShortestPaths"/>.</param>
    /// <param name="destination">Vértice de destino.</param>
    /// <returns>Cadena con la ruta en formato "A → B → C".</returns>
    public string BuildRouteDescription(DijkstraResult result, int destination)
    {
        RouteResult route = ReconstructPath(result, destination);

        if (!route.HasRoute)
            return "Sin ruta disponible entre los nodos seleccionados.";

        // Construir la cadena de descripción con los nombres de los nodos
        string description = "";
        for (int i = 0; i < route.Path.Length; i++)
        {
            description += _graph.GetNode(route.Path[i]).Name;
            if (i < route.Path.Length - 1)
                description += " → ";
        }

        return description;
    }

    // ── Métodos privados recursivos ──────────────────────────────────────────

    /// <summary>
    /// Cuenta recursivamente el número de vértices en la ruta desde la fuente al destino.
    /// </summary>
    private int CountDepth(int[] predecessors, int current, int source)
    {
        if (current == source) return 1;
        return 1 + CountDepth(predecessors, predecessors[current], source);
    }

    /// <summary>
    /// Llena el arreglo <paramref name="path"/> recursivamente,
    /// escribiendo los vértices desde el origen hasta el destino.
    /// </summary>
    private void FillPath(int[] predecessors, int current, int source, int[] path, ref int index)
    {
        if (current != source)
            FillPath(predecessors, predecessors[current], source, path, ref index);
        path[index++] = current;
    }
}