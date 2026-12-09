using Logistics_Management_System.Config;
using Logistics_Management_System.Algorithms;
using Logistics_Management_System.DataStructures;
using Logistics_Management_System.Domain.Entities;
using Logistics_Management_System.Domain.Enums;

namespace Logistics_Management_System.Services;

/// <summary>
/// Fachada de la capa de aplicación: la interfaz (MainForm) solo llama métodos de esta clase y nunca
/// manipula las estructuras de datos directamente. No contiene lógica propia salvo las operaciones que
/// tocan varias partes a la vez (registrar, entregar, cancelar), que coordina; todo lo demás se delega
/// en servicios internos de una sola responsabilidad:
/// <list type="bullet">
/// <item><see cref="OrderRegistry"/>: historial de pedidos e índice AVL de paquetes.</item>
/// <item><see cref="DispatchCoordinator"/>: buffer de recepción, cola de prioridad y asignación.</item>
/// <item><see cref="RoutePlanner"/>: red vial, Dijkstra, tramos cerrados y salida de vehículos.</item>
/// <item><see cref="FleetMonitor"/>: consultas sobre el estado de la flota.</item>
/// <item><see cref="AuditTrail"/>: pila de auditoría y Undo.</item>
/// </list>
/// </summary>
public sealed class LogisticsService
{
    private readonly AppConfig _config;
    private readonly Fleet _fleet = new();
    private readonly WeightedGraph _logisticsGraph;

    private readonly OrderRegistry _registry;
    private readonly AuditTrail _audit;
    private readonly RoutePlanner _planner;
    private readonly DispatchCoordinator _dispatch;
    private readonly FleetMonitor _fleetMonitor;

    private int _nextOrderId    = 1;
    private int _nextCustomerId = 1;

    /// <summary>Nodo desde donde salen los vehículos.</summary>
    public int DepotNodeId => _config.Routing.DepotNodeId;

    /// <summary>Capacidad del buffer de recepción estático que se usa por omisión.</summary>
    public int DefaultReceptionCapacity => _config.Dispatch.ReceptionCapacity;

    /// <summary>Velocidad media con la que se estima el tiempo de una hoja de ruta, en km/h.</summary>
    public double AverageSpeedKmh => _config.Routing.AverageSpeedKmh;

    /// <summary>Inicializa el sistema con la configuración por omisión.</summary>
    public LogisticsService()
        : this(new CircularArrayBuffer<Order>(new DispatchConfig().ReceptionCapacity)) { }

    /// <summary>Crea el sistema con un buffer de recepción estático según la configuración.</summary>
    public static LogisticsService Create(AppConfig config) =>
        new(new CircularArrayBuffer<Order>(config.Dispatch.ReceptionCapacity, config.BufferMemory), config);

    /// <summary>
    /// Inicializa el sistema con el buffer de recepción indicado (estático o dinámico).
    /// </summary>
    public LogisticsService(Domain.Interfaces.IReceivingBuffer<Order> receptionBuffer)
        : this(receptionBuffer, new AppConfig()) { }

    /// <summary>Inicializa el sistema con el buffer de recepción y la configuración indicados.</summary>
    public LogisticsService(Domain.Interfaces.IReceivingBuffer<Order> receptionBuffer, AppConfig config)
    {
        ArgumentNullException.ThrowIfNull(receptionBuffer);
        ArgumentNullException.ThrowIfNull(config);
        _config = config;

        // El orden de alta importa: la asignación de mejor ajuste desempata a favor del primero
        for (int i = 0; i < _config.Fleet.Length; i++)
        {
            VehicleConfig v = _config.Fleet[i];
            _fleet.Add(new Vehicle(v.VehicleId, v.LicensePlate, v.MaxWeightKg, v.MaxOrderCount));
        }

        _logisticsGraph = RoutePlanner.BuildSampleNetwork(_config.Network);
        _registry       = new OrderRegistry(new PackageBinarySearchTree());
        _audit          = new AuditTrail(new LinkedAuditStack<AuditRecord>());
        _planner        = new RoutePlanner(_logisticsGraph, _fleet, _audit, _config.Routing);
        _dispatch       = new DispatchCoordinator(receptionBuffer,
                                                  new MinHeapPriorityQueue<Order>(_config.Dispatch.InitialHeapCapacity),
                                                  _fleet, _planner, _audit, _config.Dispatch, _config.BufferMemory);
        _fleetMonitor   = new FleetMonitor(_fleet, _dispatch);
    }

    // ───────────────────────── Operaciones que coordinan varias partes ─────────────────────────

    /// <summary>
    /// Registra un pedido: lo indexa en el AVL, lo recibe en el buffer de recepción
    /// (que se vacía hacia la cola de prioridad al llenarse o al asignar) y apila el
    /// evento en auditoría.
    /// </summary>
    /// <param name="customerName">Nombre del cliente.</param>
    /// <param name="address">Dirección de entrega.</param>
    /// <param name="destinationNodeId">Nodo del grafo al que va el pedido; debe ser un punto de entrega.
    /// De él se toma el código postal del paquete y del cliente.</param>
    /// <param name="trackingNumber">Número de guía del paquete.</param>
    /// <param name="description">Descripción del contenido.</param>
    /// <param name="weightKg">Peso en kilogramos.</param>
    /// <param name="priority">Prioridad de envío.</param>
    /// <returns>El pedido recién creado.</returns>
    /// <exception cref="ArgumentException">Si el nodo no existe o no es un punto de entrega.</exception>
    /// <exception cref="InvalidOperationException">Si la guía ya existe en el AVL.</exception>
    public Order RegisterOrder(string customerName, string address, int destinationNodeId,
                               string trackingNumber, string description,
                               double weightKg, ShipmentPriority priority)
    {
        LogisticsNode destination = FindDeliveryPoint(destinationNodeId)
            ?? throw new ArgumentException(
                $"El nodo {destinationNodeId} no existe o no es un punto de entrega.", nameof(destinationNodeId));
        string postalCode = destination.PostalCode;

        if (_registry.ContainsTracking(trackingNumber))
            throw new InvalidOperationException(
                $"El número de guía '{trackingNumber}' ya está registrado en el sistema.");

        Customer customer = new(_nextCustomerId++, customerName, address, postalCode,
                                 $"{customerName.Replace(" ", "").ToLower()}@email.com");

        Package package = new(trackingNumber, description, weightKg, postalCode, priority);

        Order order = new(_nextOrderId++, customer, destinationNodeId);
        order.AddPackage(package);

        _registry.Add(order, package);
        _dispatch.Receive(order);

        _audit.Push(new AuditRecord(AuditAction.OrderRegistered, order,
            $"Pedido registrado. Paquete: {trackingNumber} | Prioridad: {priority}",
            OrderStatus.Pending));

        return order;
    }

    /// <summary>
    /// Confirma la entrega de un pedido que va en ruta: lo marca como <see cref="OrderStatus.Delivered"/>,
    /// lo descarga del vehículo que lo llevaba (liberando su peso y su cupo) y lo apila en auditoría para
    /// poder revertirlo. Cuando el vehículo entrega su último pedido en ruta, su ruta activa se limpia y
    /// vuelve al depósito.
    /// </summary>
    /// <param name="orderId">Número del pedido.</param>
    /// <returns>El pedido entregado.</returns>
    /// <exception cref="KeyNotFoundException">Si no existe un pedido con ese número.</exception>
    /// <exception cref="InvalidOperationException">
    /// Si el pedido no va en ruta (solo se entrega lo que ya salió) o no tiene vehículo asignado.
    /// </exception>
    public Order ConfirmDelivery(int orderId)
    {
        Order order = FindOrderById(orderId)
            ?? throw new KeyNotFoundException($"No existe el pedido #{orderId}.");

        if (order.Status != OrderStatus.InTransit)
            throw new InvalidOperationException(
                $"El pedido #{orderId} no va en ruta (estado: {OrderStatusRules.NameOf(order.Status)}); solo se entrega lo que ya salió. Dé salida al vehículo que lo lleva primero.");

        // Defensa: con el ciclo Pending → Assigned → InTransit un pedido en ruta siempre tiene vehículo
        Vehicle vehicle = order.AssignedVehicle
            ?? throw new InvalidOperationException($"El pedido #{orderId} no tiene un vehículo asignado.");

        vehicle.Unload(order);
        order.ChangeStatus(OrderStatus.Delivered);

        DeliveryRoute? cleared = null;
        if (vehicle.CountByStatus(OrderStatus.InTransit) == 0)
        {
            cleared = vehicle.ActiveRoute;
            vehicle.ActiveRoute = null;
        }

        _audit.Push(new AuditRecord(AuditAction.OrderDelivered, order, $"Entregado por {vehicle.VehicleId}",
                                    OrderStatus.InTransit, vehicle, cleared));
        return order;
    }

    /// <summary>
    /// Cancela un pedido que todavía no salió a ruta. Desde <see cref="OrderStatus.Pending"/> usa borrado
    /// perezoso (el pedido queda marcado y se descarta al salir de la cola); desde
    /// <see cref="OrderStatus.Assigned"/> lo descarga del vehículo. Se puede revertir con Undo.
    /// </summary>
    /// <param name="orderId">Número del pedido.</param>
    /// <returns>El pedido cancelado.</returns>
    /// <exception cref="KeyNotFoundException">Si no existe un pedido con ese número.</exception>
    /// <exception cref="InvalidOperationException">Si el pedido va en ruta, ya se entregó o ya está cancelado.</exception>
    public Order CancelOrder(int orderId)
    {
        Order order = FindOrderById(orderId)
            ?? throw new KeyNotFoundException($"No existe el pedido #{orderId}.");

        OrderStatus previousStatus = order.Status;
        Vehicle? vehicle = null;

        switch (previousStatus)
        {
            case OrderStatus.Pending:
                _dispatch.MarkPendingCancelled();   // sigue dentro del buffer o del heap hasta que se descarte
                break;
            case OrderStatus.Assigned:
                vehicle = order.AssignedVehicle;
                vehicle?.Unload(order);
                break;
            default:
                throw new InvalidOperationException(
                    $"El pedido #{orderId} no se puede cancelar: está {OrderStatusRules.NameOf(previousStatus).ToLowerInvariant()}. " +
                    "Solo se cancela lo pendiente o asignado.");
        }

        order.ChangeStatus(OrderStatus.Cancelled);

        string note = vehicle is not null
            ? $"Cancelado (estaba asignado a {vehicle.VehicleId})"
            : "Cancelado (estaba pendiente)";
        _audit.Push(new AuditRecord(AuditAction.OrderCancelled, order, note, previousStatus, vehicle));
        return order;
    }

    /// <summary>
    /// Devuelve una copia del catálogo filtrada por estado y prioridad y ordenada con QuickSort propio.
    /// El arreglo interno de pedidos no se modifica.
    /// </summary>
    public (Order[] Orders, int Count) GetOrdersView(OrderStatus? status, ShipmentPriority? priority,
                                                     OrderSortCriteria criteria, bool descending)
    {
        RefreshDispatchTurns();   // la columna «Turno» y su ordenamiento dependen del orden actual de la cola
        return _registry.GetOrdersView(status, priority, criteria, descending);
    }

    /// <summary>Recalcula el turno de cada pedido (1, 2, 3… para los de la cola; 0 para los demás). O(n + q log q).</summary>
    private void RefreshDispatchTurns()
    {
        _registry.ResetDispatchTurns();
        _dispatch.AssignDispatchTurns();
    }

    /// <summary>
    /// Revierte el último evento de la pila de auditoría (Undo, LIFO): registro, asignación, cancelación,
    /// salida de vehículo o entrega.
    /// </summary>
    /// <returns>El registro revertido, o <c>null</c> si la pila está vacía.</returns>
    public AuditRecord? UndoLastAction() => _audit.UndoLastAction(_registry, _dispatch);

    // ───────────────────────── Pedidos e índice (OrderRegistry) ─────────────────────────

    /// <summary>Búsqueda binaria por número de pedido. Complejidad: O(log n).</summary>
    public Order? FindOrderById(int orderId) => _registry.FindOrderById(orderId);

    /// <summary>Busca un paquete por número de guía en el AVL (O(log n) en el peor caso).</summary>
    public Package? FindPackageByTracking(string trackingNumber) => _registry.FindPackageByTracking(trackingNumber);

    /// <summary>Devuelve todos los paquetes ordenados por número de guía (In-Order).</summary>
    public Package[] GetAllPackagesOrdered() => _registry.GetAllPackagesOrdered();

    /// <summary>
    /// Busca una guía en el AVL y devuelve el camino de claves visitadas desde la raíz, para mostrar cuántas
    /// comparaciones costó. Complejidad: O(log n).
    /// </summary>
    public (Package? Package, string[] Visited) SearchPackageWithTrace(string trackingNumber) =>
        _registry.SearchPackageWithTrace(trackingNumber);

    /// <summary>
    /// Busca la guía de forma secuencial, en el orden en que se registraron los pedidos, y cuenta las
    /// comparaciones. Sirve para contrastar con el AVL. Complejidad: O(n).
    /// </summary>
    public (long Comparisons, bool Found) CountSequentialSearchComparisons(string trackingNumber) =>
        _registry.CountSequentialSearchComparisons(trackingNumber);

    /// <summary>Cuántos pedidos registrados están en el estado indicado. Complejidad: O(n).</summary>
    public int CountOrders(OrderStatus status) => _registry.CountOrders(status);

    /// <summary>Devuelve el arreglo de pedidos registrados y su cantidad.</summary>
    public (Order[] Orders, int Count) GetAllOrders() => _registry.GetAllOrders();

    /// <summary>Altura actual del índice AVL (0 si está vacío).</summary>
    public int IndexHeight => _registry.IndexHeight;

    /// <summary>Altura mínima posible para los paquetes indexados: ⌈log₂(n + 1)⌉.</summary>
    public int IndexMinimumHeight => _registry.IndexMinimumHeight;

    /// <summary>Total de paquetes indexados en el AVL.</summary>
    public int IndexedPackageCount => _registry.IndexedPackageCount;

    // ───────────────────────── Recepción y asignación (DispatchCoordinator) ─────────────────────────

    /// <summary>
    /// Pedidos pendientes de asignación (en el buffer de recepción o en la cola de prioridad),
    /// sin contar los cancelados.
    /// </summary>
    public int QueuedOrderCount => _dispatch.QueuedOrderCount;

    /// <summary>Pedidos que esperan en el buffer de recepción (incluye cancelados aún no descartados).</summary>
    public int ReceptionBufferCount => _dispatch.ReceptionBufferCount;

    /// <summary>Capacidad del buffer de recepción (<see cref="int.MaxValue"/> si es ilimitado).</summary>
    public int ReceptionBufferCapacity => _dispatch.ReceptionBufferCapacity;

    /// <summary>Memoria aproximada del buffer de recepción, en bytes.</summary>
    public long ReceptionBufferMemoryBytes => _dispatch.ReceptionBufferMemoryBytes;

    /// <summary>Pedidos en el buffer de recepción, del más antiguo al más reciente (sin cancelados).</summary>
    public Order[] GetReceptionSnapshot() => _dispatch.GetReceptionSnapshot();

    /// <summary>Implementación del buffer de recepción que está en uso.</summary>
    public ReceptionBufferKind ReceptionKind => _dispatch.ReceptionKind;

    /// <summary>
    /// Cambia el buffer de recepción por otro de la implementación indicada, migrando en orden FIFO los pedidos
    /// que esperan. Si los pedidos vivos no caben en el buffer estático, se rechaza el cambio. Complejidad: O(n).
    /// </summary>
    public BufferSwitchResult SwitchReceptionBuffer(ReceptionBufferKind kind) => _dispatch.SwitchReceptionBuffer(kind);

    /// <summary>Memoria estimada, en bytes, que ocuparía el buffer de la implementación indicada. O(n).</summary>
    public long EstimateReceptionMemoryBytes(ReceptionBufferKind kind) => _dispatch.EstimateReceptionMemoryBytes(kind);

    /// <summary>Cuántos pedidos esperan en la cola de prioridad y en el buffer, por prioridad (sin cancelados).</summary>
    public (int Express, int Standard) GetPendingByPriority() => _dispatch.GetPendingByPriority();

    /// <summary>
    /// Asigna el siguiente pedido (Express primero, FIFO entre iguales) al vehículo de mejor ajuste que lo
    /// admita, saltando los que no caben o no tienen camino. Ver <see cref="DispatchCoordinator.AssignNextOrder"/>.
    /// </summary>
    public AssignmentResult AssignNextOrder() => _dispatch.AssignNextOrder();

    /// <summary>Siguiente pedido vivo en salir, sin sacarlo de las estructuras, o <c>null</c> si no hay.</summary>
    public Order? PeekNextPending() => _dispatch.PeekNextPending();

    /// <summary>Pedidos vivos de la cola en el orden real de salida; la cola real no se modifica. O(n log n).</summary>
    public Order[] GetDispatchOrder() => _dispatch.GetDispatchOrder();

    /// <summary>Peso del pedido pendiente más ligero, o <c>null</c> si no hay pendientes. O(n log n).</summary>
    public double? GetLightestPendingWeightKg() => _dispatch.GetLightestPendingWeightKg();

    /// <summary>
    /// Pasa los pedidos del buffer de recepción a la cola de prioridad, en orden de llegada.
    /// Los pedidos cancelados por Undo se descartan en el trayecto.
    /// </summary>
    /// <returns>Cuántos pedidos vivos se movieron a la cola de prioridad.</returns>
    public int FlushReceptionBuffer() => _dispatch.FlushReceptionBuffer();

    // ───────────────────────── Flota (FleetMonitor) ─────────────────────────

    /// <summary>Flota vehicular del sistema.</summary>
    public Fleet Fleet => _fleet;

    /// <summary>Primer vehículo de la flota (el de mayor capacidad).</summary>
    public Vehicle DefaultVehicle => _fleet[0];

    /// <summary>Situación actual de cada vehículo. Complejidad: O(v · p).</summary>
    public VehicleSituation[] GetFleetSituation() => _fleetMonitor.GetFleetSituation();

    /// <summary>Vehículo en el depósito al que no le cabe ningún pedido pendiente y conviene despachar, o <c>null</c>.</summary>
    public Vehicle? GetVehicleReadyToDepart() => _fleetMonitor.GetVehicleReadyToDepart();

    /// <summary>Indica si todos los vehículos están en ruta, así que no se puede asignar. O(v).</summary>
    public bool AllVehiclesOnRoute => _fleetMonitor.AllVehiclesOnRoute;

    /// <summary>Entregas que faltan para que el primer vehículo en ruta vuelva al depósito (0 si ninguno está en ruta). O(v).</summary>
    public int DeliveriesToFreeFirstVehicle => _fleetMonitor.DeliveriesToFreeFirstVehicle;

    // ───────────────────────── Auditoría (AuditTrail) ─────────────────────────

    /// <summary>Registros de la pila de auditoría, de la cima al fondo.</summary>
    public AuditRecord[] GetAuditSnapshot() => _audit.ToArray();

    /// <summary>Número de registros en la pila de auditoría.</summary>
    public int AuditStackDepth => _audit.Depth;

    /// <summary>Registro en la cima de la pila de auditoría (la acción que revertiría Undo), o <c>null</c>. O(1).</summary>
    public AuditRecord? PeekLastAction() => _audit.PeekLast();

    // ───────────────────────── Red vial y rutas (RoutePlanner) ─────────────────────────

    /// <summary>Grafo de la red logística.</summary>
    public WeightedGraph LogisticsGraph => _logisticsGraph;

    /// <summary>Saca un vehículo a ruta con sus pedidos asignados. Ver <see cref="RoutePlanner.DepartVehicle"/>.</summary>
    /// <exception cref="KeyNotFoundException">Si no existe el vehículo.</exception>
    /// <exception cref="InvalidOperationException">
    /// Si el vehículo ya va en ruta, no tiene pedidos asignados o ninguno tiene destino alcanzable (no cambia nada).
    /// </exception>
    public DepartureResult DepartVehicle(string vehicleId) => _planner.DepartVehicle(vehicleId);

    /// <summary>Texto de la hoja de ruta de un vehículo: salida, paradas con su tramo y pedidos, y distancia total.</summary>
    public string BuildRouteSheet(DeliveryRoute route) => _planner.BuildRouteSheet(route);

    /// <summary>Tiempo estimado de viaje en minutos a la velocidad constante <see cref="AverageSpeedKmh"/>. O(1).</summary>
    public int EstimateTravelMinutes(double distanceKm) => _planner.EstimateTravelMinutes(distanceKm);

    /// <summary>Indica si hay camino desde el depósito hasta el nodo con la red actual. O((V + E) log V).</summary>
    public bool IsReachableFromDepot(int nodeId) => _planner.IsReachableFromDepot(nodeId);

    /// <summary>Para cada nodo de la red, si tiene camino desde el depósito. O((V + E) log V).</summary>
    public bool[] GetReachabilityFromDepot() => _planner.GetReachabilityFromDepot();

    /// <summary>Calcula la ruta óptima entre dos nodos de la red usando Dijkstra.</summary>
    /// <param name="sourceNode">Índice del nodo de origen.</param>
    /// <param name="destNode">Índice del nodo de destino.</param>
    /// <returns>Distancia mínima y descripción textual de la ruta.</returns>
    public (double Distance, string RouteDescription) CalculateOptimalRoute(int sourceNode, int destNode) =>
        _planner.CalculateOptimalRoute(sourceNode, destNode);

    /// <summary>Devuelve la traza paso a paso de Dijkstra desde <paramref name="sourceNode"/>.</summary>
    public DijkstraRouter.DijkstraTraceStep[] GetDijkstraTrace(int sourceNode) => _planner.GetDijkstraTrace(sourceNode);

    /// <summary>Devuelve la secuencia de nodos de la ruta óptima (vacía si no hay ruta).</summary>
    public int[] GetOptimalRoutePath(int sourceNode, int destNode) => _planner.GetOptimalRoutePath(sourceNode, destNode);

    /// <summary>Puntos de entrega de la red (los destinos válidos de un pedido), en orden de nodo. O(V).</summary>
    public LogisticsNode[] GetDeliveryPoints() => _planner.GetDeliveryPoints();

    /// <summary>Devuelve el nodo si existe y es un punto de entrega; si no, <c>null</c>. O(1).</summary>
    public LogisticsNode? FindDeliveryPoint(int nodeId) => _planner.FindDeliveryPoint(nodeId);

    /// <summary>
    /// Cierra un tramo de la red (por obras o accidente) guardando su distancia original para reabrirlo.
    /// No se registra en la pila de auditoría (no es revertible con Undo). Complejidad: O(grado).
    /// </summary>
    /// <returns><c>true</c> si el tramo estaba abierto y se cerró; <c>false</c> si no existía.</returns>
    public bool CloseRoad(int from, int to) => _planner.CloseRoad(from, to);

    /// <summary>Reabre un tramo cerrado con su distancia y sentido originales. No se registra en auditoría.</summary>
    /// <exception cref="InvalidOperationException">Si ese tramo no está cerrado.</exception>
    public void ReopenRoad(int from, int to) => _planner.ReopenRoad(from, to);

    /// <summary>Tramos cerrados actualmente, en el orden en que se cerraron. O(c).</summary>
    public RoadSegment[] GetClosedRoads() => _planner.GetClosedRoads();

    /// <summary>Tramos cerrados que la hoja de ruta de un vehículo recorre. O(c · m).</summary>
    /// <exception cref="ArgumentNullException">Si la ruta es <c>null</c>.</exception>
    public RoadSegment[] GetClosedRoadsOnRoute(DeliveryRoute route) => _planner.GetClosedRoadsOnRoute(route);

    /// <summary>Indica si la hoja de ruta pasa por algún tramo que se cerró después de la salida. O(c · m).</summary>
    public bool RouteUsesClosedRoad(DeliveryRoute route) => _planner.RouteUsesClosedRoad(route);

    /// <summary>Tramos abiertos de la red (los bidireccionales una sola vez). Complejidad: O(V + E).</summary>
    public RoadSegment[] GetOpenRoads() => _planner.GetOpenRoads();

    /// <summary>Explica por qué no hay camino entre dos nodos. Complejidad: O(c + grado).</summary>
    public string ExplainNoRoute(int source, int destination) => _planner.ExplainNoRoute(source, destination);
}
