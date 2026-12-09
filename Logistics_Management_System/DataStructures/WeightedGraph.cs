using Logistics_Management_System.Domain.Entities;
using Logistics_Management_System.Domain.Enums;
using Logistics_Management_System.Domain.Interfaces;

namespace Logistics_Management_System.DataStructures;

/// <summary>
/// Grafo ponderado, no dirigido por omisión, con arreglo de listas de adyacencia enlazadas.
/// Cada vértice mantiene una lista enlazada de <see cref="RoadEdge"/> como cabecera. Un tramo
/// bidireccional ocupa 2 entradas (una por sentido) y una calle de un sentido, 1: el espacio
/// total sigue siendo O(V + E).
/// NO usa System.Collections.Generic.
/// </summary>
public sealed class WeightedGraph : IGraph
{

    private LogisticsNode[] _nodes;
    private RoadEdge?[] _adjacencyList;


    /// <summary>
    /// Crea un grafo con <paramref name="vertexCount"/> vértices. Los nodos deben registrarse con
    /// <see cref="AddNode"/> antes de agregar aristas; después se pueden agregar más con <see cref="AddVertex"/>.
    /// </summary>
    /// <param name="vertexCount">Número de vértices iniciales del grafo.</param>
    /// <param name="initialCapacity">Capacidad inicial de los arreglos (si es menor que los vértices, se usan estos).</param>
    public WeightedGraph(int vertexCount, int initialCapacity = 0)
    {
        VertexCount = vertexCount;
        int capacity = Math.Max(vertexCount, initialCapacity);
        _nodes = new LogisticsNode[capacity];
        _adjacencyList = new RoadEdge?[capacity];
    }

    /// <summary>Número de vértices del grafo.</summary>
    public int VertexCount { get; private set; }

    /// <inheritdoc />
    public LogisticsNode AddVertex(string name, LogisticsNodeType type, string postalCode = "",
                                   double mapX = 0, double mapY = 0)
    {
        if (VertexCount == _nodes.Length) Grow();
        LogisticsNode node = new(VertexCount, name, type, postalCode, mapX, mapY);
        _nodes[VertexCount] = node;
        _adjacencyList[VertexCount] = null;
        VertexCount++;
        return node;
    }

    /// <summary>Duplica la capacidad de los arreglos (amortizado O(1) por vértice).</summary>
    private void Grow()
    {
        int capacity = _nodes.Length == 0 ? 1 : _nodes.Length * 2;
        LogisticsNode[] nodes = new LogisticsNode[capacity];
        RoadEdge?[] lists = new RoadEdge?[capacity];
        for (int i = 0; i < VertexCount; i++)
        {
            nodes[i] = _nodes[i];
            lists[i] = _adjacencyList[i];
        }
        _nodes = nodes;
        _adjacencyList = lists;
    }
    public void AddNode(LogisticsNode node)
    {
        if (node.NodeId < 0 || node.NodeId >= VertexCount)
            throw new ArgumentOutOfRangeException(nameof(node),
                $"El NodeId {node.NodeId} está fuera del rango [0, {VertexCount - 1}].");
        _nodes[node.NodeId] = node;
    }

    /// <summary>
    /// Agrega el tramo <paramref name="from"/> — <paramref name="to"/>. Inserta al inicio de cada lista: O(1).
    /// </summary>
    public void AddEdge(int from, int to, double weight, bool bidirectional = true)
    {
        ValidateVertex(from, nameof(from));
        ValidateVertex(to, nameof(to));

        Prepend(from, to, weight, bidirectional);
        if (bidirectional && from != to)
            Prepend(to, from, weight, bidirectional);
    }

    private void Prepend(int from, int to, double weight, bool bidirectional)
    {
        _adjacencyList[from] = new RoadEdge(to, weight, bidirectional) { Next = _adjacencyList[from] };
    }

    /// <summary>
    /// Elimina la primera arista <paramref name="from"/> → <paramref name="to"/> de la lista de adyacencia
    /// enlazada, reenlazando el nodo anterior con el siguiente. Si el tramo es bidireccional elimina
    /// también el sentido contrario. Complejidad: O(grado de <paramref name="from"/> + grado de <paramref name="to"/>).
    /// </summary>
    /// <returns><c>true</c> si la arista existía; <c>false</c> si no había tal arista.</returns>
    public bool RemoveEdge(int from, int to)
    {
        ValidateVertex(from, nameof(from));
        ValidateVertex(to, nameof(to));

        bool? wasBidirectional = Unlink(from, to);
        if (wasBidirectional is null) return false;
        if (wasBidirectional.Value && from != to) Unlink(to, from);
        return true;
    }

    /// <summary>Desenlaza la primera arista from → to; devuelve si era bidireccional, o null si no existía.</summary>
    private bool? Unlink(int from, int to)
    {
        RoadEdge? previous = null;
        for (RoadEdge? current = _adjacencyList[from]; current is not null; current = current.Next)
        {
            if (current.Destination == to)
            {
                if (previous is null) _adjacencyList[from] = current.Next;
                else previous.Next = current.Next;
                current.Next = null;
                return current.IsBidirectional;
            }
            previous = current;
        }
        return null;
    }

    /// <summary>Indica si existe la arista dirigida. Complejidad: O(grado de <paramref name="from"/>).</summary>
    public bool HasEdge(int from, int to)
    {
        ValidateVertex(from, nameof(from));
        ValidateVertex(to, nameof(to));

        for (RoadEdge? current = _adjacencyList[from]; current is not null; current = current.Next)
            if (current.Destination == to) return true;
        return false;
    }

    public RoadEdge? GetAdjacencyHead(int vertex)
    {
        ValidateVertex(vertex, nameof(vertex));
        return _adjacencyList[vertex];
    }
    public LogisticsNode GetNode(int vertex)
    {
        ValidateVertex(vertex, nameof(vertex));
        return _nodes[vertex];
    }
    private void ValidateVertex(int vertex, string paramName)
    {
        if (vertex < 0 || vertex >= VertexCount)
            throw new ArgumentOutOfRangeException(paramName,
                $"El vértice {vertex} está fuera del rango [0, {VertexCount - 1}].");
    }
}
