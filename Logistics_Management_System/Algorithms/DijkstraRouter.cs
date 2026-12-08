using Logistics_Management_System.DataStructures;
using Logistics_Management_System.Domain.Interfaces;

namespace Logistics_Management_System.Algorithms;

/// <summary>
/// Implementa el algoritmo de Dijkstra para calcular los caminos mínimos
/// desde un vértice fuente hacia todos los demás vértices del grafo.
/// Usa <see cref="MinHeapPriorityQueue{T}"/> como cola de prioridad propia.
/// NO usa System.Collections.Generic ni System.Linq.
/// </summary>
public sealed class DijkstraRouter
{
    private readonly IGraph _graph;
    public DijkstraRouter(IGraph graph)
    {
        _graph = graph;
    }
    public sealed class DijkstraResult
    {
        /// <summary>
        /// Distancias mínimas desde el vértice fuente.
        /// <c>distances[v]</c> contiene la distancia mínima al vértice v.
        /// </summary>
        public double[] Distances { get; }

        /// <summary>
        /// Arreglo de predecesores para reconstruir la ruta.
        /// <c>predecessors[v]</c> contiene el vértice anterior en la ruta mínima hacia v,
        /// o -1 si no hay ruta.
        /// </summary>
        public int[] Predecessors { get; }

        public int Source { get; }

        internal DijkstraResult(double[] distances, int[] predecessors, int source)
        {
            Distances    = distances;
            Predecessors = predecessors;
            Source       = source;
        }
    }

    /// <summary>
    /// Un paso de la ejecución de Dijkstra: el vértice cuya distancia queda fijada
    /// y las distancias tentativas que se actualizaron al relajar sus aristas.
    /// </summary>
    public sealed class DijkstraTraceStep
    {
        /// <summary>Número de paso, empezando en 1.</summary>
        public int StepNumber { get; }

        /// <summary>Vértice extraído de la cola cuya distancia queda definitiva.</summary>
        public int Vertex { get; }

        /// <summary>Distancia mínima definitiva del vértice.</summary>
        public double Distance { get; }

        /// <summary>Vértices cuya distancia tentativa mejoró en este paso.</summary>
        public int[] RelaxedVertices { get; }

        /// <summary>Distancias de todos los vértices al terminar el paso (double.MaxValue = infinito).</summary>
        public double[] DistancesAfter { get; }

        internal DijkstraTraceStep(int stepNumber, int vertex, double distance,
                                   int[] relaxedVertices, double[] distancesAfter)
        {
            StepNumber      = stepNumber;
            Vertex          = vertex;
            Distance        = distance;
            RelaxedVertices = relaxedVertices;
            DistancesAfter  = distancesAfter;
        }
    }

    /// <summary>
    /// Ejecuta Dijkstra desde el vértice <paramref name="source"/> y devuelve
    /// las distancias mínimas y el arreglo de predecesores.
    /// Complejidad: O((V + E) log V) con la cola de prioridad de Min-Heap.
    /// </summary>
    /// <param name="source">Índice del vértice de origen.</param>
    /// <returns>Resultado con distancias y predecesores.</returns>
    public DijkstraResult ComputeShortestPaths(int source) =>
        Run(source, recordTrace: false, out _);

    /// <summary>
    /// Igual que <see cref="ComputeShortestPaths(int)"/>, pero además devuelve la traza paso a paso
    /// (un elemento por vértice fijado), útil para mostrar o demostrar la ejecución del algoritmo.
    /// </summary>
    public DijkstraResult ComputeShortestPathsWithTrace(int source, out DijkstraTraceStep[] trace) =>
        Run(source, recordTrace: true, out trace);

    private DijkstraResult Run(int source, bool recordTrace, out DijkstraTraceStep[] trace)
    {
        int      n            = _graph.VertexCount;
        DijkstraTraceStep[] steps = recordTrace ? new DijkstraTraceStep[n] : Array.Empty<DijkstraTraceStep>();
        int      stepCount    = 0;
        double[] distances    = new double[n];
        int[]    predecessors = new int[n];
        bool[]   visited      = new bool[n];

        // Inicialización: distancias en infinito, predecesores en -1
        for (int i = 0; i < n; i++)
        {
            distances[i]    = double.MaxValue;
            predecessors[i] = -1;              
            visited[i]      = false;
        }

        distances[source] = 0;

        // Cola de prioridad: (distancia, vértice)
        MinHeapPriorityQueue<int> pq = new(n);
        pq.Enqueue(source, 0);

        while (!pq.IsEmpty)
        {
            int u = pq.Dequeue(); // Extraer el vértice con menor distancia tentativa

            if (visited[u]) continue; // Saltear si ya fue procesado definitivamente
            visited[u] = true;

            int[] relaxed      = recordTrace ? new int[n] : Array.Empty<int>();
            int   relaxedCount = 0;

            var edge = _graph.GetAdjacencyHead(u);
            while (edge is not null)
            {
                int    v         = edge.Destination;
                double newDist   = distances[u] + edge.Weight;

                if (!visited[v] && newDist < distances[v])
                {
                    distances[v]    = newDist;
                    predecessors[v] = u;
                    pq.Enqueue(v, newDist); // Encolar con la distancia actualizada
                    if (recordTrace) relaxed[relaxedCount++] = v;
                }

                edge = edge.Next; // Avanzar por la lista de adyacencia
            }

            if (recordTrace)
            {
                int[] relaxedCopy = new int[relaxedCount];
                for (int i = 0; i < relaxedCount; i++) relaxedCopy[i] = relaxed[i];

                double[] snapshot = new double[n];
                for (int i = 0; i < n; i++) snapshot[i] = distances[i];

                steps[stepCount] = new DijkstraTraceStep(stepCount + 1, u, distances[u], relaxedCopy, snapshot);
                stepCount++;
            }
        }

        // Se entrega la traza con el tamaño exacto (un paso por vértice alcanzado).
        trace = new DijkstraTraceStep[stepCount];
        for (int i = 0; i < stepCount; i++) trace[i] = steps[i];

        return new DijkstraResult(distances, predecessors, source);
    }
}
