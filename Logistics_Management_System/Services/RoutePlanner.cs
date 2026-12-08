using Logistics_Management_System.Algorithms;
using Logistics_Management_System.DataStructures;
using Logistics_Management_System.Domain.Entities;
using Logistics_Management_System.Domain.Enums;
using Logistics_Management_System.Domain.Interfaces;

namespace Logistics_Management_System.Services;

/// <summary>
/// La red vial y todo lo que se hace con ella: la red de ejemplo, Dijkstra y la reconstrucción de caminos,
/// alcanzabilidad desde el depósito, cierre y reapertura de tramos, la salida de un vehículo con su hoja de
/// ruta (vecino más cercano) y el tiempo estimado de viaje.
/// </summary>
internal sealed class RoutePlanner
{
    /// <summary>Nodo de la red de ejemplo desde donde salen los vehículos (Centro Norte, centro de distribución).</summary>
    public const int DepotNodeId = 0;

    /// <summary>
    /// Velocidad media constante con la que se estima el tiempo de una hoja de ruta, en km/h.
    /// Es una simplificación: no considera tráfico, paradas ni descarga.
    /// </summary>
    public const double AverageSpeedKmh = 40;

    private readonly IGraph _graph;
    private readonly Fleet _fleet;
    private readonly AuditTrail _audit;
    private readonly DijkstraRouter _dijkstra;
    private readonly RecursivePathReconstructor _reconstructor;

    /// <summary>Tramos cerrados con su distancia original (arreglo propio con crecimiento por duplicación).</summary>
    private RoadSegment?[] _closedRoads = new RoadSegment?[4];
    private int _closedRoadCount;

    public RoutePlanner(IGraph graph, Fleet fleet, AuditTrail audit)
    {
        ArgumentNullException.ThrowIfNull(graph);
        _graph = graph;
        _fleet = fleet;
        _audit = audit;
        _dijkstra = new DijkstraRouter(graph);
        _reconstructor = new RecursivePathReconstructor(graph);
    }

    /// <summary>
    /// Construye la red de ejemplo: 11 nodos (centros, almacenes y 7 puntos de entrega) y 16 tramos
    /// (pesos en km): 15 de doble sentido y una calle de un solo sentido (Almacén Oeste → Punto F), es decir 31 aristas
    /// en las listas de adyacencia. El nodo 0 (<see cref="DepotNodeId"/>) es la salida de los vehículos.
    /// El nodo 10 (Punto H) no tiene ninguna arista: es inalcanzable y sirve para demostrar
    /// el caso de grafo no conexo.
    /// </summary>
    public static WeightedGraph BuildSampleNetwork()
    {
        WeightedGraph graph = new(11);

        graph.AddNode(new LogisticsNode(0,  "Centro Norte",  LogisticsNodeType.DistributionCenter, "25000"));
        graph.AddNode(new LogisticsNode(1,  "Almacén Este",  LogisticsNodeType.Warehouse,          "25100"));
        graph.AddNode(new LogisticsNode(2,  "Centro Sur",    LogisticsNodeType.DistributionCenter, "25200"));
        graph.AddNode(new LogisticsNode(3,  "Punto A",       LogisticsNodeType.DeliveryPoint,      "25700"));
        graph.AddNode(new LogisticsNode(4,  "Punto B",       LogisticsNodeType.DeliveryPoint,      "25710"));
        graph.AddNode(new LogisticsNode(5,  "Almacén Oeste", LogisticsNodeType.Warehouse,          "25300"));
        graph.AddNode(new LogisticsNode(6,  "Punto C",       LogisticsNodeType.DeliveryPoint,      "25720"));
        graph.AddNode(new LogisticsNode(7,  "Punto D",       LogisticsNodeType.DeliveryPoint,      "25730"));
        graph.AddNode(new LogisticsNode(8,  "Punto E",       LogisticsNodeType.DeliveryPoint,      "25740"));
        graph.AddNode(new LogisticsNode(9,  "Punto F",       LogisticsNodeType.DeliveryPoint,      "25750"));
        graph.AddNode(new LogisticsNode(10, "Punto H",       LogisticsNodeType.DeliveryPoint,      "25799"));

        // Capas de izquierda a derecha: centros -> almacenes -> puntos de entrega.
        // Los tramos son bidireccionales (doble sentido) salvo la calle Almacén Oeste -> Punto F, de un solo sentido.
        graph.AddEdge(0, 1, 10);
        graph.AddEdge(0, 2, 20);
        graph.AddEdge(2, 5, 12);
        graph.AddEdge(1, 5,  9);

        graph.AddEdge(1, 3,  5);
        graph.AddEdge(1, 4, 12);
        graph.AddEdge(1, 7, 15);
        graph.AddEdge(5, 7, 10);
        graph.AddEdge(5, 6,  8);
        graph.AddEdge(5, 8, 11);
        graph.AddEdge(5, 9, 13, bidirectional: false);   // única calle de un sentido: Almacén Oeste -> Punto F

        graph.AddEdge(3, 4,  8);
        graph.AddEdge(4, 7,  4);
        graph.AddEdge(7, 6,  5);
        graph.AddEdge(8, 9,  4);

        graph.AddEdge(6, 8,  6);

        // El Punto H (nodo 10) no tiene ninguna arista: ningún camino lo une con la red.

        return graph;
    }

    // ───────────────────────── Dijkstra y alcanzabilidad ─────────────────────────

    /// <summary>Dijkstra desde el depósito con la red actual (tramos cerrados incluidos).</summary>
    public DijkstraRouter.DijkstraResult ComputeFromDepot() => _dijkstra.ComputeShortestPaths(DepotNodeId);

    /// <summary>Indica si el nodo tiene camino desde el depósito según un Dijkstra ya calculado. O(1).</summary>
    public static bool IsReachable(DijkstraRouter.DijkstraResult fromDepot, int nodeId) =>
        nodeId >= 0 && nodeId < fromDepot.Distances.Length && fromDepot.Distances[nodeId] != double.MaxValue;

    /// <summary>Indica si hay camino desde el depósito hasta el nodo con la red actual. O((V + E) log V).</summary>
    public bool IsReachableFromDepot(int nodeId) => IsReachable(ComputeFromDepot(), nodeId);

    /// <summary>
    /// Para cada nodo de la red, si tiene camino desde el depósito con los tramos abiertos ahora.
    /// Un solo Dijkstra para toda la consulta. Complejidad: O((V + E) log V).
    /// </summary>
    public bool[] GetReachabilityFromDepot()
    {
        DijkstraRouter.DijkstraResult fromDepot = ComputeFromDepot();
        bool[] reachable = new bool[_graph.VertexCount];
        for (int i = 0; i < reachable.Length; i++)
            reachable[i] = IsReachable(fromDepot, i);
        return reachable;
    }

    /// <summary>Ruta óptima entre dos nodos: distancia mínima y descripción textual.</summary>
    public (double Distance, string RouteDescription) CalculateOptimalRoute(int sourceNode, int destNode)
    {
        DijkstraRouter.DijkstraResult result = _dijkstra.ComputeShortestPaths(sourceNode);
        double  distance    = result.Distances[destNode];
        string  description = _reconstructor.BuildRouteDescription(result, destNode);
        return (distance, description);
    }

    /// <summary>Traza paso a paso de Dijkstra desde el nodo de origen.</summary>
    public DijkstraRouter.DijkstraTraceStep[] GetDijkstraTrace(int sourceNode)
    {
        _dijkstra.ComputeShortestPathsWithTrace(sourceNode, out var trace);
        return trace;
    }

    /// <summary>Secuencia de nodos de la ruta óptima (vacía si no hay ruta).</summary>
    public int[] GetOptimalRoutePath(int sourceNode, int destNode)
    {
        DijkstraRouter.DijkstraResult result = _dijkstra.ComputeShortestPaths(sourceNode);
        return _reconstructor.ReconstructPath(result, destNode).Path;
    }

    // ───────────────────────── Puntos de entrega ─────────────────────────

    /// <summary>Puntos de entrega de la red (los destinos válidos de un pedido), en orden de nodo. O(V).</summary>
    public LogisticsNode[] GetDeliveryPoints()
    {
        int count = 0;
        for (int i = 0; i < _graph.VertexCount; i++)
            if (_graph.GetNode(i).NodeType == LogisticsNodeType.DeliveryPoint) count++;

        LogisticsNode[] points = new LogisticsNode[count];
        int index = 0;
        for (int i = 0; i < _graph.VertexCount; i++)
        {
            LogisticsNode node = _graph.GetNode(i);
            if (node.NodeType == LogisticsNodeType.DeliveryPoint) points[index++] = node;
        }
        return points;
    }

    /// <summary>Devuelve el nodo si existe y es un punto de entrega; si no, <c>null</c>. O(1).</summary>
    public LogisticsNode? FindDeliveryPoint(int nodeId)
    {
        if (nodeId < 0 || nodeId >= _graph.VertexCount) return null;
        LogisticsNode node = _graph.GetNode(nodeId);
        return node.NodeType == LogisticsNodeType.DeliveryPoint ? node : null;
    }

    // ───────────────────────── Cierre y reapertura de tramos ─────────────────────────

    /// <summary>
    /// Cierra un tramo de la red (por obras o accidente): elimina la arista <paramref name="from"/> → <paramref name="to"/>
    /// y, si el tramo es bidireccional, también el sentido contrario. Guarda la distancia original en la lista
    /// de tramos cerrados para reabrirlo después. No se registra en la pila de auditoría. Complejidad: O(grado).
    /// </summary>
    /// <returns><c>true</c> si el tramo estaba abierto y se cerró; <c>false</c> si no existía.</returns>
    public bool CloseRoad(int from, int to)
    {
        RoadEdge? edge = FindEdge(from, to);
        if (edge is null) return false;

        RoadSegment segment = new(from, to, edge.Weight, edge.IsBidirectional);
        _graph.RemoveEdge(from, to);

        if (_closedRoadCount == _closedRoads.Length)
        {
            RoadSegment?[] bigger = new RoadSegment?[_closedRoads.Length * 2];
            for (int i = 0; i < _closedRoadCount; i++) bigger[i] = _closedRoads[i];
            _closedRoads = bigger;
        }
        _closedRoads[_closedRoadCount++] = segment;
        return true;
    }

    /// <summary>
    /// Reabre un tramo cerrado con su distancia y sentido originales. Si el tramo es bidireccional se reabre en
    /// ambos sentidos y se puede indicar cualquiera de los extremos primero. Complejidad: O(tramos cerrados + grado).
    /// </summary>
    /// <exception cref="InvalidOperationException">Si ese tramo no está cerrado.</exception>
    public void ReopenRoad(int from, int to)
    {
        int index = -1;
        for (int i = 0; i < _closedRoadCount && index < 0; i++)
            if (_closedRoads[i]!.Connects(from, to)) index = i;
        if (index < 0)
            throw new InvalidOperationException("Ese tramo no está cerrado.");

        RoadSegment segment = _closedRoads[index]!;
        _graph.AddEdge(segment.From, segment.To, segment.Weight, segment.IsBidirectional);

        for (int i = index; i < _closedRoadCount - 1; i++) _closedRoads[i] = _closedRoads[i + 1];
        _closedRoads[--_closedRoadCount] = null;   // Nulificar la referencia huérfana
    }

    /// <summary>Tramos cerrados actualmente, en el orden en que se cerraron. O(c).</summary>
    public RoadSegment[] GetClosedRoads()
    {
        RoadSegment[] closed = new RoadSegment[_closedRoadCount];
        for (int i = 0; i < _closedRoadCount; i++) closed[i] = _closedRoads[i]!;
        return closed;
    }

    /// <summary>
    /// Tramos cerrados que la hoja de ruta de un vehículo recorre: el vehículo salió antes del cierre y su ruta
    /// no cambia en camino. Complejidad: O(c · m), con c tramos cerrados y m nodos de la ruta.
    /// </summary>
    /// <exception cref="ArgumentNullException">Si la ruta es <c>null</c>.</exception>
    public RoadSegment[] GetClosedRoadsOnRoute(DeliveryRoute route)
    {
        ArgumentNullException.ThrowIfNull(route);

        RoadSegment[] used = new RoadSegment[_closedRoadCount];
        int usedCount = 0;
        for (int c = 0; c < _closedRoadCount; c++)
        {
            RoadSegment segment = _closedRoads[c]!;
            bool onRoute = false;
            for (int k = 0; k + 1 < route.Nodes.Length && !onRoute; k++)
                onRoute = segment.Connects(route.Nodes[k], route.Nodes[k + 1]);
            if (onRoute) used[usedCount++] = segment;
        }
        return Trim(used, usedCount);
    }

    /// <summary>Indica si la hoja de ruta pasa por algún tramo que se cerró después de la salida. O(c · m).</summary>
    public bool RouteUsesClosedRoad(DeliveryRoute route) => GetClosedRoadsOnRoute(route).Length > 0;

    /// <summary>
    /// Tramos abiertos de la red: los bidireccionales aparecen una sola vez (con origen menor que destino)
    /// y las calles de un sentido, en su sentido. Complejidad: O(V + E).
    /// </summary>
    public RoadSegment[] GetOpenRoads()
    {
        int count = 0;
        for (int v = 0; v < _graph.VertexCount; v++)
            for (RoadEdge? e = _graph.GetAdjacencyHead(v); e is not null; e = e.Next)
                if (!e.IsBidirectional || v < e.Destination) count++;

        RoadSegment[] roads = new RoadSegment[count];
        int index = 0;
        for (int v = 0; v < _graph.VertexCount; v++)
            for (RoadEdge? e = _graph.GetAdjacencyHead(v); e is not null; e = e.Next)
                if (!e.IsBidirectional || v < e.Destination)
                    roads[index++] = new RoadSegment(v, e.Destination, e.Weight, e.IsBidirectional);
        return roads;
    }

    /// <summary>
    /// Explica por qué no hay camino entre dos nodos: nodo aislado de la red, tramos cerrados que lo cortan
    /// o calles de un solo sentido. Complejidad: O(c + grado).
    /// </summary>
    public string ExplainNoRoute(int source, int destination)
    {
        string? isolated = DescribeIsolation(destination) ?? DescribeIsolation(source);
        if (isolated is not null) return isolated;

        if (_closedRoadCount > 0)
            return $"Hay {_closedRoadCount} tramo(s) cerrado(s) que desconectan esos puntos. Reábralos para recuperar el camino.";
        return "Ningún conjunto de tramos une esos puntos en ese sentido (revise las calles de un solo sentido).";
    }

    /// <summary>Texto si el nodo no tiene tramos abiertos (aislado o con todos sus tramos cerrados); si no, null.</summary>
    private string? DescribeIsolation(int node)
    {
        if (node < 0 || node >= _graph.VertexCount) return null;
        if (_graph.GetAdjacencyHead(node) is not null) return null;

        string name = _graph.GetNode(node).Name;
        for (int i = 0; i < _closedRoadCount; i++)
            if (_closedRoads[i]!.From == node || _closedRoads[i]!.To == node)
                return $"Todos los tramos de «{name}» están cerrados. Reabra alguno para conectarlo.";
        return $"«{name}» no tiene ningún tramo: es un nodo aislado de la red.";
    }

    private RoadEdge? FindEdge(int from, int to)
    {
        for (RoadEdge? e = _graph.GetAdjacencyHead(from); e is not null; e = e.Next)
            if (e.Destination == to) return e;
        return null;
    }

    // ───────────────────────── Salida de un vehículo ─────────────────────────

    /// <summary>Recorrido por vecino más cercano: nodos de la ruta, paradas visitadas en orden y distancia de cada tramo.</summary>
    private sealed record Tour(int[] Nodes, int[] VisitedStops, double[] Legs, double TotalKm);

    /// <summary>Pedidos de un vehículo separados según si su destino quedó dentro de la ruta.</summary>
    private sealed record OrderSplit(Order[] Departing, Order[] Unreachable);

    /// <summary>
    /// Saca un vehículo a ruta con sus pedidos <see cref="OrderStatus.Assigned"/>. Calcula la hoja de ruta
    /// desde el nodo de salida (<see cref="DepotNodeId"/>) visitando los destinos por vecino más cercano:
    /// en cada paso corre Dijkstra desde la posición actual y reconstruye el tramo de forma recursiva.
    /// Los pedidos con destino inalcanzable se quedan <c>Assigned</c> a bordo y se reportan; el resto pasa a
    /// <see cref="OrderStatus.InTransit"/> y la ruta queda en <see cref="Vehicle.ActiveRoute"/>.
    /// </summary>
    /// <remarks>Complejidad: O(s · (V + E) log V) para s paradas distintas, más O(p) para clasificar los pedidos.</remarks>
    /// <exception cref="KeyNotFoundException">Si no existe el vehículo.</exception>
    /// <exception cref="InvalidOperationException">
    /// Si el vehículo ya va en ruta, no tiene pedidos asignados o ninguno tiene destino alcanzable (no cambia nada).
    /// </exception>
    public DepartureResult DepartVehicle(string vehicleId)
    {
        Vehicle vehicle = FindIdleVehicle(vehicleId);
        Order[] waiting = CollectWaitingOrders(vehicle);
        int[] stops = DistinctDestinations(waiting);

        Tour tour = PlanNearestNeighbourTour(stops, vehicleId);
        OrderSplit split = ClassifyOrders(waiting, tour.VisitedStops);

        if (split.Departing.Length == 0)   // las paradas inalcanzables desde la última posición no dejan nada que repartir
            throw NoReachableDestination(vehicleId);

        DeliveryRoute route = new(tour.Nodes, tour.VisitedStops, tour.Legs, tour.TotalKm, split.Departing);
        for (int i = 0; i < split.Departing.Length; i++)
            split.Departing[i].ChangeStatus(OrderStatus.InTransit);
        vehicle.ActiveRoute = route;

        string note = $"Salió con {split.Departing.Length} pedido(s), {tour.VisitedStops.Length} parada(s), {tour.TotalKm:0.#} km" +
                      (split.Unreachable.Length > 0 ? $"; {split.Unreachable.Length} sin camino quedan asignados" : "");
        _audit.Push(new AuditRecord(AuditAction.VehicleDeparted, vehicle, split.Departing, note));
        return new DepartureResult(vehicle, route, split.Unreachable);
    }

    private Vehicle FindIdleVehicle(string vehicleId)
    {
        Vehicle vehicle = _fleet.FindById(vehicleId)
            ?? throw new KeyNotFoundException($"No existe el vehículo {vehicleId}.");

        if (vehicle.ActiveRoute is not null)
            throw new InvalidOperationException(
                $"El vehículo {vehicleId} ya va en ruta; debe terminar sus entregas antes de una nueva salida.");
        return vehicle;
    }

    /// <summary>Pedidos asignados que esperan salir.</summary>
    private static Order[] CollectWaitingOrders(Vehicle vehicle)
    {
        Order[] waiting = new Order[vehicle.AssignedOrderCount];
        int waitingCount = 0;
        for (int i = 0; i < vehicle.AssignedOrderCount; i++)
            if (vehicle.AssignedOrders[i].Status == OrderStatus.Assigned)
                waiting[waitingCount++] = vehicle.AssignedOrders[i];

        if (waitingCount == 0)
            throw new InvalidOperationException(
                $"El vehículo {vehicle.VehicleId} no tiene pedidos asignados para salir. Use “Asignar siguiente” primero.");
        return Trim(waiting, waitingCount);
    }

    /// <summary>Destinos distintos: varios pedidos pueden ir al mismo punto.</summary>
    private static int[] DistinctDestinations(Order[] orders)
    {
        int[] stops = new int[orders.Length];
        int stopCount = 0;
        for (int i = 0; i < orders.Length; i++)
        {
            int node = orders[i].DestinationNodeId;
            bool known = false;
            for (int k = 0; k < stopCount && !known; k++)
                known = stops[k] == node;
            if (!known) stops[stopCount++] = node;
        }
        return Trim(stops, stopCount);
    }

    /// <summary>
    /// Vecino más cercano: siempre a la parada pendiente más cercana a la posición actual, con un Dijkstra desde
    /// ahí y el tramo reconstruido de forma recursiva. Una parada es alcanzable si hay camino desde el depósito.
    /// </summary>
    /// <exception cref="InvalidOperationException">Si ninguna parada tiene camino desde el depósito.</exception>
    private Tour PlanNearestNeighbourTour(int[] stops, string vehicleId)
    {
        int stopCount = stops.Length;
        DijkstraRouter.DijkstraResult from = ComputeFromDepot();
        bool[] pending = new bool[stopCount];
        int remaining = 0;
        for (int k = 0; k < stopCount; k++)
        {
            pending[k] = from.Distances[stops[k]] != double.MaxValue;
            if (pending[k]) remaining++;
        }

        if (remaining == 0)
            throw NoReachableDestination(vehicleId);

        int[] nodes = new int[stopCount * 4 + 1];
        int nodeCount = 0;
        nodes[nodeCount++] = DepotNodeId;
        int[] visitedStops = new int[remaining];
        double[] legs = new double[remaining];
        int visitedCount = 0;
        double total = 0;

        while (remaining > 0)
        {
            int best = NearestPendingStop(stops, pending, from);
            if (best < 0) break;   // las paradas que quedan no tienen camino desde aquí

            RecursivePathReconstructor.RouteResult leg = _reconstructor.ReconstructPath(from, stops[best]);
            for (int i = 1; i < leg.Path.Length; i++)   // el primer nodo del tramo es la posición actual
            {
                if (nodeCount == nodes.Length)
                    nodes = Grow(nodes, nodeCount);
                nodes[nodeCount++] = leg.Path[i];
            }

            total += leg.TotalDistance;
            visitedStops[visitedCount] = stops[best];
            legs[visitedCount] = leg.TotalDistance;
            visitedCount++;
            pending[best] = false;
            remaining--;

            if (remaining > 0)
                from = _dijkstra.ComputeShortestPaths(stops[best]);
        }

        return new Tour(Trim(nodes, nodeCount), Trim(visitedStops, visitedCount), Trim(legs, visitedCount), total);
    }

    /// <summary>Índice de la parada pendiente más cercana según el Dijkstra desde la posición actual, o -1 si ninguna es alcanzable.</summary>
    private static int NearestPendingStop(int[] stops, bool[] pending, DijkstraRouter.DijkstraResult from)
    {
        int best = -1;
        double bestDistance = double.MaxValue;
        for (int k = 0; k < stops.Length; k++)
        {
            if (!pending[k]) continue;
            double distance = from.Distances[stops[k]];
            if (distance < bestDistance) { bestDistance = distance; best = k; }
        }
        return best;
    }

    /// <summary>Clasifica los pedidos según si su destino quedó en la ruta.</summary>
    private static OrderSplit ClassifyOrders(Order[] waiting, int[] visitedStops)
    {
        Order[] departing = new Order[waiting.Length];
        Order[] unreachable = new Order[waiting.Length];
        int departingCount = 0, unreachableCount = 0;
        for (int i = 0; i < waiting.Length; i++)
        {
            bool onRoute = false;
            for (int k = 0; k < visitedStops.Length && !onRoute; k++)
                onRoute = visitedStops[k] == waiting[i].DestinationNodeId;
            if (onRoute) departing[departingCount++] = waiting[i];
            else unreachable[unreachableCount++] = waiting[i];
        }
        return new OrderSplit(Trim(departing, departingCount), Trim(unreachable, unreachableCount));
    }

    private InvalidOperationException NoReachableDestination(string vehicleId) =>
        new($"Ningún pedido del vehículo {vehicleId} tiene un destino alcanzable desde {_graph.GetNode(DepotNodeId).Name}.");

    // ───────────────────────── Hoja de ruta y tiempo ─────────────────────────

    /// <summary>
    /// Texto de la hoja de ruta de un vehículo: salida, paradas con su tramo y los pedidos de cada una,
    /// y distancia total.
    /// </summary>
    public string BuildRouteSheet(DeliveryRoute route)
    {
        ArgumentNullException.ThrowIfNull(route);

        string sheet = $"Salida: {_graph.GetNode(DepotNodeId).Name}";
        for (int k = 0; k < route.Stops.Length; k++)
        {
            LogisticsNode node = _graph.GetNode(route.Stops[k]);
            string ids = "";
            for (int i = 0; i < route.Orders.Length; i++)
                if (route.Orders[i].DestinationNodeId == node.NodeId)
                    ids += (ids.Length == 0 ? "" : ", ") + "#" + route.Orders[i].OrderId;
            sheet += $"{Environment.NewLine}{k + 1}. {node.Name} (CP {node.PostalCode}) · +{route.LegDistancesKm[k]:0.#} km · pedidos {ids}";
        }
        sheet += $"{Environment.NewLine}Distancia total: {route.TotalDistanceKm:0.#} km · " +
                 $"Tiempo estimado: {EstimateTravelMinutes(route.TotalDistanceKm)} min";
        return sheet;
    }

    /// <summary>
    /// Tiempo estimado de viaje en minutos, redondeado, a la velocidad constante <see cref="AverageSpeedKmh"/>.
    /// Complejidad: O(1).
    /// </summary>
    public static int EstimateTravelMinutes(double distanceKm) =>
        (int)Math.Round(distanceKm / AverageSpeedKmh * 60, MidpointRounding.AwayFromZero);

    // ───────────────────────── Utilidades de arreglos ─────────────────────────

    private static int[] Grow(int[] source, int count)
    {
        int[] expanded = new int[source.Length * 2];
        for (int i = 0; i < count; i++) expanded[i] = source[i];
        return expanded;
    }

    private static int[] Trim(int[] source, int count)
    {
        int[] result = new int[count];
        for (int i = 0; i < count; i++) result[i] = source[i];
        return result;
    }

    private static double[] Trim(double[] source, int count)
    {
        double[] result = new double[count];
        for (int i = 0; i < count; i++) result[i] = source[i];
        return result;
    }

    private static RoadSegment[] Trim(RoadSegment[] source, int count)
    {
        RoadSegment[] result = new RoadSegment[count];
        for (int i = 0; i < count; i++) result[i] = source[i];
        return result;
    }

    private static Order[] Trim(Order[] source, int count)
    {
        Order[] result = new Order[count];
        for (int i = 0; i < count; i++) result[i] = source[i];
        return result;
    }
}
