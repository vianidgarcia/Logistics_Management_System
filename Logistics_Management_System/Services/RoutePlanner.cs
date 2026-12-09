using Logistics_Management_System.Config;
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
    private readonly RoutingConfig _config;

    private readonly IGraph _graph;
    private readonly Fleet _fleet;
    private readonly AuditTrail _audit;
    private readonly DijkstraRouter _dijkstra;
    private readonly RecursivePathReconstructor _reconstructor;

    /// <summary>Tramos cerrados con su distancia original (arreglo propio con crecimiento por duplicación).</summary>
    private RoadSegment?[] _closedRoads = new RoadSegment?[4];
    private int _closedRoadCount;

    public RoutePlanner(IGraph graph, Fleet fleet, AuditTrail audit, RoutingConfig? config = null)
    {
        ArgumentNullException.ThrowIfNull(graph);
        _graph = graph;
        _fleet = fleet;
        _audit = audit;
        _config = config ?? new RoutingConfig();
        _dijkstra = new DijkstraRouter(graph);
        _reconstructor = new RecursivePathReconstructor(graph);
    }

    /// <summary>Nodo desde donde salen los vehículos.</summary>
    public int DepotNodeId => _config.DepotNodeId;

    /// <summary>Velocidad media con la que se estima el tiempo de viaje, en km/h.</summary>
    public double AverageSpeedKmh => _config.AverageSpeedKmh;

    /// <summary>
    /// Construye la red descrita en la configuración (por omisión, la red de ejemplo de
    /// <see cref="NetworkConfig"/>). Complejidad: O(V + E).
    /// </summary>
    public static WeightedGraph BuildSampleNetwork(NetworkConfig? network = null)
    {
        network ??= new NetworkConfig();
        WeightedGraph graph = new(network.Nodes.Length, network.InitialVertexCapacity);

        for (int i = 0; i < network.Nodes.Length; i++)
        {
            NodeConfig node = network.Nodes[i];
            graph.AddNode(new LogisticsNode(i, node.Name, node.Type, node.PostalCode, node.X, node.Y));
        }

        for (int i = 0; i < network.Roads.Length; i++)
        {
            RoadConfig road = network.Roads[i];
            graph.AddEdge(road.From, road.To, road.DistanceKm, road.Bidirectional);
        }

        return graph;
    }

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

    /// <summary>Camino mínimo entre dos nodos, o un arreglo vacío si no hay. O((V + E) log V).</summary>
    public int[] PathBetween(int source, int destination)
    {
        if (destination < 0 || destination >= _graph.VertexCount) return Array.Empty<int>();
        DijkstraRouter.DijkstraResult result = _dijkstra.ComputeShortestPaths(source);
        return IsReachable(result, destination)
            ? _reconstructor.ReconstructPath(result, destination).Path : Array.Empty<int>();
    }

    /// <summary>Para cada nodo, si tiene camino desde <paramref name="source"/>. O((V + E) log V).</summary>
    public bool[] GetReachability(int source)
    {
        DijkstraRouter.DijkstraResult from = _dijkstra.ComputeShortestPaths(source);
        bool[] reachable = new bool[_graph.VertexCount];
        for (int i = 0; i < reachable.Length; i++)
            reachable[i] = IsReachable(from, i);
        return reachable;
    }

    /// <summary>Centros de distribución de la red, en orden de nodo. O(V).</summary>
    public int[] GetDistributionCenters()
    {
        int[] found = new int[_graph.VertexCount];
        int count = 0;
        for (int i = 0; i < _graph.VertexCount; i++)
            if (_graph.GetNode(i).NodeType == LogisticsNodeType.DistributionCenter) found[count++] = i;
        return Trim(found, count);
    }

    /// <summary>Agrega una arista nueva. No se registra en la auditoría. O(grado + c).</summary>
    /// <exception cref="ArgumentException">Nodo inexistente, autoarista o peso no positivo.</exception>
    /// <exception cref="InvalidOperationException">Si ya existe una arista en alguno de esos sentidos.</exception>
    public void AddRoad(int from, int to, double weight, bool bidirectional)
    {
        if (from < 0 || from >= _graph.VertexCount || to < 0 || to >= _graph.VertexCount)
            throw new ArgumentException("Elija dos nodos que existan en la red.");
        if (from == to)
            throw new ArgumentException("Una arista debe unir dos nodos distintos.");
        if (!(weight > 0) || double.IsInfinity(weight))
            throw new ArgumentException("El peso debe ser un número mayor que cero.");

        string names = $"{_graph.GetNode(from).Name} y {_graph.GetNode(to).Name}";
        if (FindEdge(from, to) is not null || (bidirectional && FindEdge(to, from) is not null))
            throw new InvalidOperationException($"Ya existe una arista entre {names}. Elimínela antes de crear otra.");
        for (int i = 0; i < _closedRoadCount; i++)
            if (_closedRoads[i]!.Connects(from, to) || (bidirectional && _closedRoads[i]!.Connects(to, from)))
                throw new InvalidOperationException($"Ya existe una arista cerrada entre {names}. Reábrala o elimínela.");

        _graph.AddEdge(from, to, weight, bidirectional);
    }

    /// <summary>Elimina definitivamente una arista, abierta o cerrada. No se registra en la auditoría.</summary>
    /// <exception cref="InvalidOperationException">Si no existe o la recorre un vehículo en ruta.</exception>
    public void RemoveRoad(int from, int to)
    {
        RoadEdge? edge = from >= 0 && from < _graph.VertexCount ? FindEdge(from, to) : null;
        int closed = -1;
        for (int i = 0; edge is null && i < _closedRoadCount && closed < 0; i++)
            if (_closedRoads[i]!.Connects(from, to)) closed = i;
        if (edge is null && closed < 0)
            throw new InvalidOperationException("Esa arista no existe.");

        RoadSegment segment = edge is not null
            ? new RoadSegment(from, to, edge.Weight, edge.IsBidirectional) : _closedRoads[closed]!;
        for (int v = 0; v < _fleet.Count; v++)
        {
            Vehicle vehicle = _fleet[v];
            if (vehicle.ActiveRoute is not { } route) continue;
            for (int k = 0; k + 1 < route.Nodes.Length; k++)
                if (segment.Connects(route.Nodes[k], route.Nodes[k + 1]))
                    throw new InvalidOperationException(
                        $"No se puede eliminar: forma parte de la ruta activa de {vehicle.VehicleId}. " +
                        "Confirme sus entregas primero.");
        }

        if (edge is not null) _graph.RemoveEdge(from, to);
        else RemoveClosedAt(closed);
    }

    private void RemoveClosedAt(int index)
    {
        for (int i = index; i < _closedRoadCount - 1; i++) _closedRoads[i] = _closedRoads[i + 1];
        _closedRoads[--_closedRoadCount] = null;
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

        RemoveClosedAt(index);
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

    /// <summary>
    /// Saca un vehículo a ruta con sus pedidos <see cref="OrderStatus.Assigned"/>: recorre el camino mínimo
    /// desde donde está hasta el destino de referencia del viaje y entrega en las paradas de ese camino. Los
    /// pedidos que ya no caen en él (la red cambió) se descargan y vuelven a Pendiente.
    /// </summary>
    /// <remarks>Complejidad: O(p · (V + E) log V).</remarks>
    /// <exception cref="KeyNotFoundException">Si no existe el vehículo.</exception>
    /// <exception cref="InvalidOperationException">
    /// Si no está disponible, no tiene pedidos o ninguno tiene destino alcanzable (no cambia nada).
    /// </exception>
    public DepartureResult DepartVehicle(string vehicleId)
    {
        Vehicle vehicle = _fleet.FindById(vehicleId)
            ?? throw new KeyNotFoundException($"No existe el vehículo {vehicleId}.");
        if (vehicle.Status != VehicleStatus.Disponible)
            throw new InvalidOperationException(
                $"{vehicleId} no puede salir: está {VehicleStatusRules.NameOf(vehicle.Status).ToLowerInvariant()}.");

        Order[] waiting = CollectWaitingOrders(vehicle);
        int origin = vehicle.CurrentNodeId;
        int tripDestination = vehicle.TripDestinationNodeId;

        int[] path = PathBetween(origin, tripDestination);
        if (!AnyOnPath(waiting, path))
        {
            path = Array.Empty<int>();
            for (int i = 0; i < waiting.Length && path.Length == 0; i++)
                path = PathBetween(origin, waiting[i].DestinationNodeId);
        }
        if (path.Length == 0)
            throw new InvalidOperationException(
                $"Ningún pedido del vehículo {vehicleId} tiene un destino alcanzable desde {_graph.GetNode(origin).Name}.");

        Order[] departing = new Order[waiting.Length];
        Order[] returned = new Order[waiting.Length];
        int departingCount = 0, returnedCount = 0;
        for (int i = 0; i < waiting.Length; i++)
            if (Array.IndexOf(path, waiting[i].DestinationNodeId) >= 0) departing[departingCount++] = waiting[i];
            else returned[returnedCount++] = waiting[i];
        departing = Trim(departing, departingCount);
        returned = Trim(returned, returnedCount);

        DeliveryRoute route = BuildRoute(path, departing);
        for (int i = 0; i < returned.Length; i++)
        {
            vehicle.Unload(returned[i]);
            returned[i].RestoreStatus(OrderStatus.Pending);
        }
        for (int i = 0; i < departing.Length; i++)
            departing[i].ChangeStatus(OrderStatus.InTransit);
        vehicle.Depart(route);

        string note = $"Salió con {departing.Length} pedido(s), {route.Stops.Length} parada(s), {route.TotalDistanceKm:0.#} km" +
                      (returned.Length > 0 ? $"; {returned.Length} volvieron a la cola" : "");
        _audit.Push(new AuditRecord(AuditAction.VehicleDeparted, vehicle, departing, note)
                    { ReturnedOrders = returned, TripDestinationNodeId = tripDestination });
        return new DepartureResult(vehicle, route, returned);
    }

    /// <summary>Pedidos asignados que esperan salir, en orden de prioridad.</summary>
    private static Order[] CollectWaitingOrders(Vehicle vehicle)
    {
        Order[] waiting = new Order[vehicle.AssignedOrderCount];
        int count = 0;
        for (int i = 0; i < vehicle.AssignedOrderCount; i++)
        {
            Order order = vehicle.AssignedOrders[i];
            if (order.Status != OrderStatus.Assigned) continue;
            int k = count++;
            for (; k > 0 && DispatchOrderKey.LeavesBefore(order, waiting[k - 1]); k--) waiting[k] = waiting[k - 1];
            waiting[k] = order;
        }

        if (count == 0)
            throw new InvalidOperationException(
                $"El vehículo {vehicle.VehicleId} no tiene pedidos asignados para salir. Asigne pedidos primero.");
        return Trim(waiting, count);
    }

    private static bool AnyOnPath(Order[] orders, int[] path)
    {
        for (int i = 0; i < orders.Length; i++)
            if (Array.IndexOf(path, orders[i].DestinationNodeId) >= 0) return true;
        return false;
    }

    /// <summary>Hoja de ruta sobre el camino, que termina en la última parada con entrega.</summary>
    private DeliveryRoute BuildRoute(int[] path, Order[] orders)
    {
        int[] stops = new int[path.Length];
        double[] legs = new double[path.Length];
        int count = 0, last = 0;
        double leg = 0, total = 0;
        for (int k = 0; k < path.Length; k++)
        {
            if (k > 0) leg += FindEdge(path[k - 1], path[k])!.Weight;
            bool delivers = false;
            for (int i = 0; i < orders.Length && !delivers; i++)
                delivers = orders[i].DestinationNodeId == path[k];
            if (!delivers) continue;
            stops[count] = path[k];
            legs[count++] = leg;
            total += leg;
            leg = 0;
            last = k;
        }
        int[] nodes = new int[last + 1];
        for (int k = 0; k <= last; k++) nodes[k] = path[k];
        return new DeliveryRoute(nodes, Trim(stops, count), Trim(legs, count), total, orders);
    }

    /// <summary>
    /// Texto de la hoja de ruta de un vehículo: salida, paradas con su tramo y los pedidos de cada una,
    /// y distancia total.
    /// </summary>
    public string BuildRouteSheet(DeliveryRoute route)
    {
        ArgumentNullException.ThrowIfNull(route);

        string sheet = $"Salida: {_graph.GetNode(route.Nodes[0]).Name}";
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
    public int EstimateTravelMinutes(double distanceKm) =>
        (int)Math.Round(distanceKm / AverageSpeedKmh * 60, MidpointRounding.AwayFromZero);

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
