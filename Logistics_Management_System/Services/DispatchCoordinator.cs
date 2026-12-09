using Logistics_Management_System.Config;
using Logistics_Management_System.Algorithms;
using Logistics_Management_System.DataStructures;
using Logistics_Management_System.Domain.Entities;
using Logistics_Management_System.Domain.Enums;
using Logistics_Management_System.Domain.Interfaces;

namespace Logistics_Management_System.Services;

/// <summary>
/// Todo lo que pasa entre recibir un pedido y cargarlo en un vehículo: un buffer de recepción y una cola de
/// prioridad por cada centro de distribución, el borrado perezoso, el turno de cada pedido y la carga de un
/// viaje con los pedidos que caen en el camino mínimo hacia el más urgente.
/// </summary>
internal sealed class DispatchCoordinator
{
    /// <summary>Buffer de recepción y cola de prioridad de un origen.</summary>
    private sealed class OriginQueue
    {
        public required int NodeId;
        public required IReceivingBuffer<Order> Buffer;
        public required IPriorityQueue<Order> Heap;
    }

    private OriginQueue[] _origins;
    private int _originCount;
    private ReceptionBufferKind _receptionKind;

    private readonly Fleet _fleet;
    private readonly RoutePlanner _planner;
    private readonly AuditTrail _audit;
    private readonly DispatchConfig _config;
    private readonly BufferMemoryConfig _bufferMemory;

    // Entradas de pedidos que ya no están pendientes pero siguen en un buffer o heap (borrado perezoso)
    private int _stale;

    /// <summary>
    /// El buffer y la cola recibidos son los del primer origen; para los demás se crean otros del mismo tipo.
    /// Sin <paramref name="originNodeIds"/> hay un solo origen: el depósito.
    /// </summary>
    public DispatchCoordinator(IReceivingBuffer<Order> receptionBuffer, IPriorityQueue<Order> dispatchQueue,
                               Fleet fleet, RoutePlanner planner, AuditTrail audit,
                               DispatchConfig? config = null, BufferMemoryConfig? bufferMemory = null,
                               int[]? originNodeIds = null)
    {
        ArgumentNullException.ThrowIfNull(receptionBuffer);
        _receptionKind = receptionBuffer is LinkedQueueBuffer<Order> ? ReceptionBufferKind.Dynamic : ReceptionBufferKind.Static;
        _fleet = fleet;
        _planner = planner;
        _audit = audit;
        _config = config ?? new DispatchConfig();
        _bufferMemory = bufferMemory ?? new BufferMemoryConfig();

        int[] ids = originNodeIds ?? new[] { planner.DepotNodeId };
        _origins = new OriginQueue[ids.Length];
        _originCount = ids.Length;
        for (int i = 0; i < ids.Length; i++)
            _origins[i] = new OriginQueue
            {
                NodeId = ids[i],
                Buffer = i == 0 ? receptionBuffer : CreateBuffer(_receptionKind),
                Heap = i == 0 ? dispatchQueue : new MinHeapPriorityQueue<Order>(_config.InitialHeapCapacity)
            };

        Order[] preloaded = receptionBuffer.ToArray();
        for (int i = 0; i < preloaded.Length; i++)
            preloaded[i].IsQueued = true;
    }

    /// <summary>
    /// Da de alta un nuevo centro de distribución como origen, con su propio buffer de recepción (del tipo en
    /// uso) y su propio montículo. El arreglo de orígenes crece por duplicación. O(1) amortizado.
    /// </summary>
    /// <exception cref="InvalidOperationException">Si el nodo ya es un origen.</exception>
    public void AddOrigin(int nodeId)
    {
        if (IsOrigin(nodeId))
            throw new InvalidOperationException($"El nodo {nodeId} ya es un centro de distribución.");

        if (_originCount == _origins.Length)
        {
            OriginQueue[] bigger = new OriginQueue[_origins.Length == 0 ? 1 : _origins.Length * 2];
            for (int i = 0; i < _originCount; i++) bigger[i] = _origins[i];
            _origins = bigger;
        }
        _origins[_originCount++] = new OriginQueue
        {
            NodeId = nodeId,
            Buffer = CreateBuffer(_receptionKind),
            Heap = new MinHeapPriorityQueue<Order>(_config.InitialHeapCapacity)
        };
    }

    /// <summary>Indica si el nodo es un origen desde el que se despacha. O(o).</summary>
    public bool IsOrigin(int nodeId)
    {
        for (int i = 0; i < _originCount; i++)
            if (_origins[i].NodeId == nodeId) return true;
        return false;
    }

    private OriginQueue QueueOf(int nodeId)
    {
        for (int i = 0; i < _originCount; i++)
            if (_origins[i].NodeId == nodeId) return _origins[i];
        throw new ArgumentException($"El nodo {nodeId} no es un centro de distribución.", nameof(nodeId));
    }

    /// <summary>Pedidos pendientes de asignación en todos los orígenes.</summary>
    public int QueuedOrderCount
    {
        get
        {
            int total = -_stale;
            for (int i = 0; i < _originCount; i++)
                total += _origins[i].Buffer.Count + _origins[i].Heap.Count;
            return total;
        }
    }

    /// <summary>Pedidos que esperan en los buffers de recepción (incluye los aún no descartados).</summary>
    public int ReceptionBufferCount
    {
        get
        {
            int total = 0;
            for (int i = 0; i < _originCount; i++) total += _origins[i].Buffer.Count;
            return total;
        }
    }

    /// <summary>Capacidad del buffer de recepción de cada origen (<see cref="int.MaxValue"/> si es ilimitado).</summary>
    public int ReceptionBufferCapacity => _origins[0].Buffer.Capacity;

    /// <summary>Memoria aproximada de los buffers de recepción, en bytes.</summary>
    public long ReceptionBufferMemoryBytes
    {
        get
        {
            long total = 0;
            for (int i = 0; i < _originCount; i++) total += _origins[i].Buffer.EstimatedMemoryBytes;
            return total;
        }
    }

    /// <summary>Implementación del buffer de recepción que está en uso.</summary>
    public ReceptionBufferKind ReceptionKind => _receptionKind;

    /// <summary>Pedidos en los buffers de recepción, del más antiguo al más reciente.</summary>
    public Order[] GetReceptionSnapshot()
    {
        Order[] all = new Order[ReceptionBufferCount];
        int count = 0;
        for (int o = 0; o < _originCount; o++)
        {
            Order[] items = LiveOnly(_origins[o].Buffer.ToArray());
            for (int i = 0; i < items.Length; i++)
            {
                int k = count++;
                for (; k > 0 && all[k - 1].OrderId > items[i].OrderId; k--) all[k] = all[k - 1];
                all[k] = items[i];
            }
        }
        Order[] result = new Order[count];
        for (int i = 0; i < count; i++) result[i] = all[i];
        return result;
    }

    /// <summary>Cuántos pedidos pendientes hay por prioridad.</summary>
    public (int Express, int Standard) GetPendingByPriority()
    {
        Order[] pending = GetDispatchOrder();
        int express = 0;
        for (int i = 0; i < pending.Length; i++)
            if (pending[i].Priority == ShipmentPriority.Express) express++;
        return (express, pending.Length - express);
    }

    /// <summary>Recibe un pedido en el buffer de su origen; si está lleno lo vacía antes hacia la cola.</summary>
    public void Receive(Order order)
    {
        OriginQueue queue = QueueOf(order.OriginNodeId);
        if (queue.Buffer.IsFull)
            Flush(queue);
        queue.Buffer.Enqueue(order);
        order.IsQueued = true;
    }

    /// <summary>Pasa los pedidos de los buffers a sus colas de prioridad, en orden de llegada.</summary>
    /// <returns>Cuántos pedidos vivos se movieron.</returns>
    public int FlushReceptionBuffer()
    {
        int moved = 0;
        for (int i = 0; i < _originCount; i++) moved += Flush(_origins[i]);
        return moved;
    }

    private int Flush(OriginQueue queue)
    {
        int moved = 0;
        while (!queue.Buffer.IsEmpty)
        {
            Order order = queue.Buffer.Dequeue();
            order.IsQueued = false;
            if (order.Status != OrderStatus.Pending)
            {
                _stale--;
                continue;
            }

            Requeue(order);
            moved++;
        }
        return moved;
    }

    /// <summary>Encola en el heap de su origen, con el número de pedido como desempate FIFO.</summary>
    private void Requeue(Order order)
    {
        DispatchOrderKey.EnqueueInto(QueueOf(order.OriginNodeId).Heap, order);
        order.IsQueued = true;
    }

    /// <summary>Marca que un pedido dejó de estar pendiente pero su entrada sigue en un buffer o heap.</summary>
    public void MarkStale() => _stale++;

    /// <summary>
    /// Devuelve a la cola un pedido que volvió a Pendiente: si su entrada sigue dentro basta quitar la marca;
    /// si ya salió, se reencola con su secuencia original. O(1) u O(log n).
    /// </summary>
    public void ReturnToQueue(Order order)
    {
        if (order.IsQueued) _stale--;
        else Requeue(order);
    }

    private static Order[] LiveOnly(Order[] orders)
    {
        int live = 0;
        for (int i = 0; i < orders.Length; i++)
            if (orders[i].Status == OrderStatus.Pending) live++;

        Order[] result = new Order[live];
        int index = 0;
        for (int i = 0; i < orders.Length; i++)
            if (orders[i].Status == OrderStatus.Pending) result[index++] = orders[i];
        return result;
    }

    /// <summary>
    /// Cambia los buffers de recepción por otros de la implementación indicada, migrando en orden FIFO los
    /// pedidos que esperan. Si los de algún origen no caben en el estático, se rechaza el cambio. O(n).
    /// </summary>
    public BufferSwitchResult SwitchReceptionBuffer(ReceptionBufferKind kind)
    {
        if (kind == _receptionKind)
            return new BufferSwitchResult(true, 0, "Ese buffer ya está en uso.");

        for (int o = 0; o < _originCount; o++)
        {
            int waiting = LiveOnly(_origins[o].Buffer.ToArray()).Length;
            int capacity = CreateBuffer(kind).Capacity;
            if (waiting > capacity)
                return new BufferSwitchResult(false, 0,
                    $"No se puede pasar al buffer estático: hay {waiting} pedidos esperando y solo caben " +
                    $"{capacity}. Asigne pedidos para vaciar el buffer o conserve el dinámico.");
        }

        int moved = 0;
        for (int o = 0; o < _originCount; o++)
        {
            Order[] previous = _origins[o].Buffer.ToArray();
            Order[] waiting = LiveOnly(previous);
            IReceivingBuffer<Order> replacement = CreateBuffer(kind);
            for (int i = 0; i < previous.Length; i++)
                previous[i].IsQueued = false;
            for (int i = 0; i < waiting.Length; i++)
            {
                replacement.Enqueue(waiting[i]);
                waiting[i].IsQueued = true;
            }
            _stale -= previous.Length - waiting.Length;
            _origins[o].Buffer = replacement;
            moved += waiting.Length;
        }
        _receptionKind = kind;

        string name = kind == ReceptionBufferKind.Static ? "estático (cola circular)" : "dinámico (cola enlazada)";
        return new BufferSwitchResult(true, moved,
            $"Buffer {name} en uso. Se migraron {moved} pedido(s) en orden FIFO.");
    }

    /// <summary>Memoria estimada, en bytes, que ocuparían los buffers de la implementación indicada. O(n).</summary>
    public long EstimateReceptionMemoryBytes(ReceptionBufferKind kind)
    {
        if (kind == _receptionKind)
            return ReceptionBufferMemoryBytes;

        long total = 0;
        for (int o = 0; o < _originCount; o++)
        {
            Order[] waiting = LiveOnly(_origins[o].Buffer.ToArray());
            IReceivingBuffer<Order> sample = CreateBuffer(kind);
            for (int i = 0; i < waiting.Length && !sample.IsFull; i++)
                sample.Enqueue(waiting[i]);
            total += sample.EstimatedMemoryBytes;
        }
        return total;
    }

    private IReceivingBuffer<Order> CreateBuffer(ReceptionBufferKind kind) =>
        kind == ReceptionBufferKind.Static
            ? new CircularArrayBuffer<Order>(_config.ReceptionCapacity, _bufferMemory)
            : new LinkedQueueBuffer<Order>(memory: _bufferMemory);

    /// <summary>
    /// Pedidos pendientes en el orden real de salida, de un origen o de todos; las colas no se modifican.
    /// Complejidad: O(n log n).
    /// </summary>
    public Order[] GetDispatchOrder(int? originNodeId = null)
    {
        MinHeapPriorityQueue<Order> copy = new(Math.Max(1, _config.InitialHeapCapacity));
        for (int o = 0; o < _originCount; o++)
        {
            if (originNodeId is { } wanted && _origins[o].NodeId != wanted) continue;
            EnqueueCopy(_origins[o].Heap.ToArray());
            EnqueueCopy(_origins[o].Buffer.ToArray());
        }

        Order[] ordered = new Order[copy.Count];
        for (int i = 0; i < ordered.Length; i++)
            ordered[i] = copy.Dequeue();
        return ordered;

        void EnqueueCopy(Order[] orders)
        {
            Order[] live = LiveOnly(orders);
            for (int i = 0; i < live.Length; i++) DispatchOrderKey.EnqueueInto(copy, live[i]);
        }
    }

    /// <summary>Siguiente pedido en salir, de un origen o de todos, o <c>null</c> si no hay.</summary>
    public Order? PeekNextPending(int? originNodeId = null)
    {
        Order[] pending = GetDispatchOrder(originNodeId);
        return pending.Length == 0 ? null : pending[0];
    }

    /// <summary>Asigna el turno 1, 2, 3… a los pedidos de cada origen en su orden de salida. O(q log q).</summary>
    public void AssignDispatchTurns()
    {
        for (int o = 0; o < _originCount; o++)
        {
            Order[] ordered = GetDispatchOrder(_origins[o].NodeId);
            for (int i = 0; i < ordered.Length; i++)
                ordered[i].DispatchTurn = i + 1;
        }
    }

    /// <summary>Peso del pedido pendiente más ligero (de un origen o de todos), o <c>null</c> si no hay.</summary>
    public double? GetLightestPendingWeightKg(int? originNodeId = null)
    {
        Order[] pending = GetDispatchOrder(originNodeId);
        double? lightest = null;
        for (int i = 0; i < pending.Length; i++)
        {
            double w = pending[i].TotalWeightKg();
            if (lightest is null || w < lightest) lightest = w;
        }
        return lightest;
    }

    /// <summary>
    /// Carga en el vehículo un viaje desde el centro donde está. El destino de referencia es el del pedido
    /// pendiente más urgente de ese origen con camino (o el que ya traía el vehículo); se calcula el camino
    /// mínimo con Dijkstra y suben, en orden de prioridad y mientras quepan, solo los pedidos cuyo destino está
    /// en él. Con <paramref name="selectedOrderIds"/> solo se consideran esos. Todo lo cargado queda como una
    /// sola acción en la auditoría. Complejidad: O((V + E) log V + n log n).
    /// </summary>
    /// <exception cref="KeyNotFoundException">Si no existe el vehículo.</exception>
    public TripResult LoadTrip(string vehicleId, int[]? selectedOrderIds = null)
    {
        Vehicle vehicle = _fleet.FindById(vehicleId)
            ?? throw new KeyNotFoundException($"No existe el vehículo {vehicleId}.");

        if (vehicle.Status != VehicleStatus.Disponible)
            return new TripResult(TripOutcome.VehicleNotAvailable, vehicle);
        int origin = vehicle.CurrentNodeId;
        if (!IsOrigin(origin))
            return new TripResult(TripOutcome.VehicleNotAtCenter, vehicle);
        if (selectedOrderIds is { Length: 0 })
            return new TripResult(TripOutcome.NothingSelected, vehicle);

        Order[] pending = GetDispatchOrder(origin);
        if (pending.Length == 0)
            return new TripResult(TripOutcome.NoPendingOrders, vehicle);

        int destination = vehicle.TripDestinationNodeId;
        if (destination >= 0 && _planner.PathBetween(origin, destination).Length == 0) destination = -1;
        for (int i = 0; destination < 0 && i < pending.Length; i++)
            if (_planner.PathBetween(origin, pending[i].DestinationNodeId).Length > 0)
                destination = pending[i].DestinationNodeId;
        if (destination < 0)
            return new TripResult(TripOutcome.OnlyUnreachableOrders, vehicle, Unreachable: pending.Length);

        int[] path = _planner.PathBetween(origin, destination);
        bool[] reachable = _planner.GetReachability(origin);

        Order[] loaded = new Order[pending.Length];
        int count = 0, offPath = 0, notFitting = 0, unreachable = 0;
        for (int i = 0; i < pending.Length; i++)
        {
            Order order = pending[i];
            if (selectedOrderIds is not null && Array.IndexOf(selectedOrderIds, order.OrderId) < 0) continue;
            if (order.DestinationNodeId < 0 || order.DestinationNodeId >= reachable.Length || !reachable[order.DestinationNodeId])
                unreachable++;
            else if (Array.IndexOf(path, order.DestinationNodeId) < 0)
                offPath++;
            else if (!vehicle.TryLoadOrder(order))
                notFitting++;
            else
                loaded[count++] = order;
        }

        if (count == 0)
        {
            TripOutcome outcome = notFitting > 0 ? TripOutcome.NothingFits
                                : offPath > 0 ? TripOutcome.NoneOnPath
                                : unreachable > 0 ? TripOutcome.OnlyUnreachableOrders
                                : TripOutcome.NoPendingOrders;
            return new TripResult(outcome, vehicle, null, destination, path, offPath, notFitting, unreachable);
        }

        Order[] taken = new Order[count];
        AuditRecord[] records = new AuditRecord[count];
        int previousDestination = vehicle.TripDestinationNodeId;
        vehicle.TripDestinationNodeId = destination;
        for (int i = 0; i < count; i++)
        {
            taken[i] = loaded[i];
            taken[i].ChangeStatus(OrderStatus.Assigned);
            records[i] = new AuditRecord(AuditAction.OrderAssigned, taken[i], $"Asignado → {vehicle.VehicleId}",
                                         OrderStatus.Pending, vehicle)
                         { TripDestinationNodeId = previousDestination };
        }
        RemoveFromQueue(QueueOf(origin), taken);
        _audit.Push(AuditRecord.Batch(records, vehicle));

        return new TripResult(TripOutcome.Loaded, vehicle, taken, destination, path, offPath, notFitting, unreachable);
    }

    /// <summary>Saca del buffer y del heap del origen los pedidos recién cargados. O(n log n).</summary>
    private void RemoveFromQueue(OriginQueue queue, Order[] taken)
    {
        // Los recién cargados ya no están pendientes: se retiran sin tocar la cuenta del borrado perezoso
        _stale += taken.Length;
        Flush(queue);
        Order[] keep = new Order[queue.Heap.Count];
        int count = 0;
        while (!queue.Heap.IsEmpty)
        {
            Order order = queue.Heap.Dequeue();
            order.IsQueued = false;
            if (order.Status == OrderStatus.Pending) keep[count++] = order;
            else _stale--;
        }
        for (int i = 0; i < count; i++) Requeue(keep[i]);
    }
}
