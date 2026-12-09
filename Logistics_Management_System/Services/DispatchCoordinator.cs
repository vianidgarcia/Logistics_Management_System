using Logistics_Management_System.Config;
using Logistics_Management_System.Algorithms;
using Logistics_Management_System.DataStructures;
using Logistics_Management_System.Domain.Entities;
using Logistics_Management_System.Domain.Enums;
using Logistics_Management_System.Domain.Interfaces;

namespace Logistics_Management_System.Services;

/// <summary>
/// Todo lo que pasa entre recibir un pedido y cargarlo en un vehículo: el buffer de recepción (con su cambio
/// de implementación), la cola de prioridad, el borrado perezoso de cancelados, el turno de cada pedido y la
/// asignación del siguiente pedido al vehículo de mejor ajuste.
/// </summary>
internal sealed class DispatchCoordinator
{
    private IReceivingBuffer<Order> _receptionBuffer;
    private ReceptionBufferKind _receptionKind;
    private readonly IPriorityQueue<Order> _dispatchQueue;

    private readonly Fleet _fleet;
    private readonly RoutePlanner _planner;
    private readonly AuditTrail _audit;
    private readonly FleetLoadAssigner _loadAssigner = new();
    private readonly DispatchConfig _config;
    private readonly BufferMemoryConfig _bufferMemory;

    // Pedidos cancelados por Undo que siguen dentro del buffer o del heap (borrado perezoso)
    private int _cancelledPending;

    public DispatchCoordinator(IReceivingBuffer<Order> receptionBuffer, IPriorityQueue<Order> dispatchQueue,
                               Fleet fleet, RoutePlanner planner, AuditTrail audit,
                               DispatchConfig? config = null, BufferMemoryConfig? bufferMemory = null)
    {
        ArgumentNullException.ThrowIfNull(receptionBuffer);
        _receptionBuffer = receptionBuffer;
        _receptionKind = receptionBuffer is LinkedQueueBuffer<Order> ? ReceptionBufferKind.Dynamic : ReceptionBufferKind.Static;
        _dispatchQueue = dispatchQueue;
        _fleet = fleet;
        _planner = planner;
        _audit = audit;
        _config = config ?? new DispatchConfig();
        _bufferMemory = bufferMemory ?? new BufferMemoryConfig();

        Order[] preloaded = receptionBuffer.ToArray();
        for (int i = 0; i < preloaded.Length; i++)
            preloaded[i].IsQueued = true;
    }

    // ───────────────────────── Estado del buffer y de la cola ─────────────────────────

    /// <summary>Pedidos pendientes de asignación (buffer o cola de prioridad), sin contar los cancelados.</summary>
    public int QueuedOrderCount => _receptionBuffer.Count + _dispatchQueue.Count - _cancelledPending;

    /// <summary>Pedidos que esperan en el buffer de recepción (incluye cancelados aún no descartados).</summary>
    public int ReceptionBufferCount => _receptionBuffer.Count;

    /// <summary>Capacidad del buffer de recepción (<see cref="int.MaxValue"/> si es ilimitado).</summary>
    public int ReceptionBufferCapacity => _receptionBuffer.Capacity;

    /// <summary>Memoria aproximada del buffer de recepción, en bytes.</summary>
    public long ReceptionBufferMemoryBytes => _receptionBuffer.EstimatedMemoryBytes;

    /// <summary>Implementación del buffer de recepción que está en uso.</summary>
    public ReceptionBufferKind ReceptionKind => _receptionKind;

    /// <summary>Pedidos en el buffer de recepción, del más antiguo al más reciente (sin cancelados).</summary>
    public Order[] GetReceptionSnapshot() => LiveOnly(_receptionBuffer.ToArray());

    /// <summary>Cuántos pedidos esperan en la cola de prioridad y en el buffer, por prioridad (sin cancelados).</summary>
    public (int Express, int Standard) GetPendingByPriority()
    {
        int express = 0, standard = 0;
        Order[] heap = LiveOnly(_dispatchQueue.ToArray());
        Order[] buffer = LiveOnly(_receptionBuffer.ToArray());
        for (int i = 0; i < heap.Length; i++)   Count(heap[i]);
        for (int i = 0; i < buffer.Length; i++) Count(buffer[i]);
        return (express, standard);

        void Count(Order o)
        {
            if (o.Priority == ShipmentPriority.Express) express++; else standard++;
        }
    }

    // ───────────────────────── Recepción y borrado perezoso ─────────────────────────

    /// <summary>Recibe un pedido; si el buffer estático está lleno lo vacía antes hacia la cola de prioridad.</summary>
    public void Receive(Order order)
    {
        if (_receptionBuffer.IsFull)
            FlushReceptionBuffer();
        _receptionBuffer.Enqueue(order);
        order.IsQueued = true;
    }

    /// <summary>
    /// Pasa los pedidos del buffer de recepción a la cola de prioridad, en orden de llegada.
    /// Los pedidos cancelados por Undo se descartan en el trayecto.
    /// </summary>
    /// <returns>Cuántos pedidos vivos se movieron a la cola de prioridad.</returns>
    public int FlushReceptionBuffer()
    {
        int moved = 0;
        while (!_receptionBuffer.IsEmpty)
        {
            Order order = _receptionBuffer.Dequeue();
            order.IsQueued = false;
            if (order.Status == OrderStatus.Cancelled)
            {
                _cancelledPending--;
                continue;
            }

            Requeue(order);
            moved++;
        }
        return moved;
    }

    /// <summary>Encola en el heap con su prioridad y el número de pedido como desempate FIFO.</summary>
    public void Requeue(Order order)
    {
        DispatchOrderKey.EnqueueInto(_dispatchQueue, order);
        order.IsQueued = true;
    }

    private Order DequeueFromHeap()
    {
        Order order = _dispatchQueue.Dequeue();
        order.IsQueued = false;
        return order;
    }

    /// <summary>Marca que un pedido pendiente se canceló y sigue dentro del buffer o del heap (borrado perezoso).</summary>
    public void MarkPendingCancelled() => _cancelledPending++;

    /// <summary>
    /// Restaura un pedido pendiente cuya cancelación se deshace: si su entrada marcada sigue en el buffer o en
    /// el heap basta quitar la marca; si ya se había descartado, se reencola con su secuencia original.
    /// O(1) en el primer caso y O(log n) en el segundo.
    /// </summary>
    public void RestoreCancelledPending(Order order)
    {
        if (order.IsQueued) _cancelledPending--;
        else Requeue(order);
    }

    private static Order[] LiveOnly(Order[] orders)
    {
        int live = 0;
        for (int i = 0; i < orders.Length; i++)
            if (orders[i].Status != OrderStatus.Cancelled) live++;

        Order[] result = new Order[live];
        int index = 0;
        for (int i = 0; i < orders.Length; i++)
            if (orders[i].Status != OrderStatus.Cancelled) result[index++] = orders[i];
        return result;
    }

    // ───────────────────────── Cambio de buffer ─────────────────────────

    /// <summary>
    /// Cambia el buffer de recepción por otro de la implementación indicada, migrando en orden FIFO los pedidos
    /// que esperan. Los pedidos cancelados que seguían dentro se descartan en el trayecto. Si los pedidos vivos no
    /// caben en el buffer estático, se rechaza el cambio y todo queda como estaba. Complejidad: O(n).
    /// </summary>
    public BufferSwitchResult SwitchReceptionBuffer(ReceptionBufferKind kind)
    {
        if (kind == _receptionKind)
            return new BufferSwitchResult(true, 0, "Ese buffer ya está en uso.");

        Order[] waiting = LiveOnly(_receptionBuffer.ToArray());
        IReceivingBuffer<Order> replacement = CreateBuffer(kind);

        if (waiting.Length > replacement.Capacity)
            return new BufferSwitchResult(false, 0,
                $"No se puede pasar al buffer estático: hay {waiting.Length} pedidos esperando y solo caben " +
                $"{replacement.Capacity}. Asigne pedidos para vaciar el buffer o conserve el dinámico.");

        // Se desmarca todo el buffer viejo y se vuelve a marcar solo lo que migra
        Order[] previous = _receptionBuffer.ToArray();
        for (int i = 0; i < previous.Length; i++)
            previous[i].IsQueued = false;
        for (int i = 0; i < waiting.Length; i++)
        {
            replacement.Enqueue(waiting[i]);
            waiting[i].IsQueued = true;
        }

        // Los cancelados que seguían en el buffer viejo ya no ocupan lugar: se descuentan del borrado perezoso
        _cancelledPending -= _receptionBuffer.Count - waiting.Length;
        _receptionBuffer = replacement;
        _receptionKind = kind;

        string name = kind == ReceptionBufferKind.Static ? "estático (cola circular)" : "dinámico (cola enlazada)";
        return new BufferSwitchResult(true, waiting.Length,
            $"Buffer {name} en uso. Se migraron {waiting.Length} pedido(s) en orden FIFO.");
    }

    /// <summary>
    /// Memoria estimada, en bytes, que ocuparía el buffer de la implementación indicada con los pedidos que
    /// esperan ahora. El estático reserva su capacidad completa; el dinámico paga un nodo por pedido. O(n).
    /// </summary>
    public long EstimateReceptionMemoryBytes(ReceptionBufferKind kind)
    {
        if (kind == _receptionKind)
            return _receptionBuffer.EstimatedMemoryBytes;

        Order[] waiting = LiveOnly(_receptionBuffer.ToArray());
        IReceivingBuffer<Order> sample = CreateBuffer(kind);
        for (int i = 0; i < waiting.Length && !sample.IsFull; i++)
            sample.Enqueue(waiting[i]);
        return sample.EstimatedMemoryBytes;
    }

    private IReceivingBuffer<Order> CreateBuffer(ReceptionBufferKind kind) =>
        kind == ReceptionBufferKind.Static
            ? new CircularArrayBuffer<Order>(_config.ReceptionCapacity, _bufferMemory)
            : new LinkedQueueBuffer<Order>(memory: _bufferMemory);

    // ───────────────────────── Orden de salida y turnos ─────────────────────────

    /// <summary>
    /// Siguiente pedido vivo en salir, sin sacarlo de las estructuras. Descarta los cancelados del frente del
    /// heap y también mira el buffer de recepción, porque se vacía hacia la cola antes de cada asignación.
    /// Complejidad: O(b) con b pedidos en el buffer, más O(log n) amortizado por cada cancelado descartado.
    /// </summary>
    /// <returns>El pedido, o <c>null</c> si la cola está vacía.</returns>
    public Order? PeekNextPending()
    {
        while (!_dispatchQueue.IsEmpty && _dispatchQueue.Peek().Status == OrderStatus.Cancelled)
        {
            DequeueFromHeap();
            _cancelledPending--;
        }

        Order? best = _dispatchQueue.IsEmpty ? null : _dispatchQueue.Peek();
        Order[] buffered = _receptionBuffer.ToArray();
        for (int i = 0; i < buffered.Length; i++)
        {
            Order candidate = buffered[i];
            if (candidate.Status == OrderStatus.Cancelled) continue;
            if (best is null || DispatchOrderKey.LeavesBefore(candidate, best)) best = candidate;
            buffered[i] = default!;   // Nulificar referencia huérfana
        }
        return best;
    }

    /// <summary>
    /// Pedidos vivos de la cola en el orden real de salida. Copia el arreglo del heap (más los pedidos que
    /// siguen en el buffer de recepción) en un heap temporal y los extrae en orden; la cola real no se
    /// modifica. Complejidad: O(n log n).
    /// </summary>
    public Order[] GetDispatchOrder()
    {
        Order[] heap = LiveOnly(_dispatchQueue.ToArray());
        Order[] buffer = LiveOnly(_receptionBuffer.ToArray());

        MinHeapPriorityQueue<Order> copy = new(Math.Max(1, heap.Length + buffer.Length));
        for (int i = 0; i < heap.Length; i++)   EnqueueCopy(heap[i]);
        for (int i = 0; i < buffer.Length; i++) EnqueueCopy(buffer[i]);

        Order[] ordered = new Order[copy.Count];
        for (int i = 0; i < ordered.Length; i++)
            ordered[i] = copy.Dequeue();
        return ordered;

        void EnqueueCopy(Order order) => DispatchOrderKey.EnqueueInto(copy, order);
    }

    /// <summary>Asigna el turno 1, 2, 3… a los pedidos de la cola en su orden de salida. O(q log q).</summary>
    public void AssignDispatchTurns()
    {
        Order[] ordered = GetDispatchOrder();
        for (int i = 0; i < ordered.Length; i++)
            ordered[i].DispatchTurn = i + 1;
    }

    /// <summary>
    /// Peso del pedido pendiente más ligero, o <c>null</c> si no hay pendientes. Complejidad: O(n log n)
    /// por el orden de salida.
    /// </summary>
    public double? GetLightestPendingWeightKg()
    {
        Order[] pending = GetDispatchOrder();
        double? lightest = null;
        for (int i = 0; i < pending.Length; i++)
        {
            double w = pending[i].TotalWeightKg();
            if (lightest is null || w < lightest) lightest = w;
        }
        return lightest;
    }

    // ───────────────────────── Asignación ─────────────────────────

    /// <summary>Lo que dejó la revisión de candidatos de la cola en una llamada a <see cref="AssignNextOrder"/>.</summary>
    private sealed class CandidateScan
    {
        public Order[] Skipped = new Order[4];   // no cupieron o no tienen camino: regresan a la cola
        public int SkippedCount;
        public int UnreachableCount;             // de los saltados, los que no tienen camino
        public Order? Assigned;
        public Vehicle? Vehicle;
        public bool SawLiveOrder;
        public bool SawReachableOrder;

        public int NotFittingCount => SkippedCount - UnreachableCount;

        public void Skip(Order candidate)
        {
            if (SkippedCount == Skipped.Length)
            {
                Order[] expanded = new Order[Skipped.Length * 2];
                for (int i = 0; i < SkippedCount; i++) expanded[i] = Skipped[i];
                Skipped = expanded;
            }
            Skipped[SkippedCount++] = candidate;
        }
    }

    /// <summary>
    /// Asigna el siguiente pedido a un vehículo: saca candidatos de la cola de prioridad (Express primero,
    /// y FIFO entre iguales) y carga en el vehículo de mejor ajuste al primero que quepa, pasándolo a
    /// <see cref="OrderStatus.Assigned"/>. Salta los pedidos cuyo destino no tiene camino desde el depósito en
    /// ese momento (Dijkstra, una sola vez por llamada). Los candidatos que no cupieron o no tienen camino
    /// regresan a la cola con su secuencia original, así que conservan su turno. Los pedidos cancelados se
    /// descartan al salir del heap. El pedido asignado todavía no va en ruta: eso ocurre al dar salida al vehículo.
    /// </summary>
    /// <remarks>Complejidad: O((V + E) log V + k · (log n + v · p)), con k candidatos revisados.</remarks>
    /// <returns>Qué pedido se asignó y a qué vehículo, o el motivo por el que no se asignó nada.</returns>
    public AssignmentResult AssignNextOrder()
    {
        FlushReceptionBuffer();

        // Atajos O(v): sin pedidos, o con la flota sin cupo, no hace falta vaciar la cola para probar
        if (QueuedOrderCount == 0)
            return new AssignmentResult(AssignmentOutcome.NoPendingOrders);
        if (_fleet.AllOnRoute())
            return new AssignmentResult(AssignmentOutcome.AllVehiclesOnRoute);
        if (!_fleet.HasFreeSlot())
            return new AssignmentResult(AssignmentOutcome.NothingFits, SkippedCount: QueuedOrderCount);

        // Un solo Dijkstra desde el depósito sirve para todos los candidatos de esta llamada
        DijkstraRouter.DijkstraResult fromDepot = _planner.ComputeFromDepot();

        CandidateScan scan = ScanCandidates(fromDepot);
        RestoreSkipped(scan);

        if (scan.Assigned is null || scan.Vehicle is null)
            return NothingAssigned(scan);
        return CommitAssignment(scan.Assigned, scan.Vehicle, scan);
    }

    /// <summary>Saca candidatos del heap hasta que uno quepa en algún vehículo; descarta los cancelados.</summary>
    private CandidateScan ScanCandidates(DijkstraRouter.DijkstraResult fromDepot)
    {
        CandidateScan scan = new();

        while (!_dispatchQueue.IsEmpty)
        {
            Order candidate = DequeueFromHeap();
            if (candidate.Status == OrderStatus.Cancelled)
            {
                _cancelledPending--;
                continue;
            }

            scan.SawLiveOrder = true;
            if (RoutePlanner.IsReachable(fromDepot, candidate.DestinationNodeId))
            {
                scan.SawReachableOrder = true;
                Vehicle? vehicle = _loadAssigner.Assign(_fleet, candidate);
                if (vehicle is not null)
                {
                    scan.Assigned = candidate;
                    scan.Vehicle = vehicle;
                    break;
                }
            }
            else
            {
                scan.UnreachableCount++;
            }

            scan.Skip(candidate);
        }
        return scan;
    }

    /// <summary>Los que no cupieron o no tienen camino recuperan su lugar original (la secuencia es el número de pedido).</summary>
    private void RestoreSkipped(CandidateScan scan)
    {
        for (int i = 0; i < scan.SkippedCount; i++)
        {
            Requeue(scan.Skipped[i]);
            scan.Skipped[i] = default!;   // Nulificar referencia huérfana
        }
    }

    private static AssignmentResult NothingAssigned(CandidateScan scan)
    {
        AssignmentOutcome outcome = !scan.SawLiveOrder ? AssignmentOutcome.NoPendingOrders
                                  : !scan.SawReachableOrder ? AssignmentOutcome.OnlyUnreachableOrders
                                  : AssignmentOutcome.NothingFits;
        return new AssignmentResult(outcome, SkippedCount: scan.NotFittingCount, UnreachableCount: scan.UnreachableCount);
    }

    private AssignmentResult CommitAssignment(Order assigned, Vehicle vehicle, CandidateScan scan)
    {
        OrderStatus previousStatus = assigned.Status;
        assigned.ChangeStatus(OrderStatus.Assigned);

        _audit.Push(new AuditRecord(AuditAction.OrderAssigned, assigned,
                                    $"Asignado → {vehicle.VehicleId}", previousStatus, vehicle));
        return new AssignmentResult(AssignmentOutcome.Assigned, assigned, vehicle,
                                    scan.NotFittingCount, scan.UnreachableCount);
    }
}
