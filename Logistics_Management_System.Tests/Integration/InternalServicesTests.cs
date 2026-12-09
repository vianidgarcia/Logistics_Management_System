using Logistics_Management_System.DataStructures;
using Logistics_Management_System.Domain.Entities;
using Logistics_Management_System.Domain.Enums;
using Logistics_Management_System.Services;

namespace Logistics_Management_System.Tests.Integration;

/// <summary>Pruebas unitarias de los servicios internos que <see cref="LogisticsService"/> coordina.</summary>
public class InternalServicesTests
{
    private static (Order Order, Package Package) NewOrder(int id, string tracking,
                                                          ShipmentPriority priority = ShipmentPriority.Standard)
    {
        Customer customer = new(id, "Cliente", "Calle 1", "25700", "c@email.com");
        Package package = new(tracking, "Caja", 2.0, "25700", priority);
        Order order = new(id, customer, 3);
        order.AddPackage(package);
        return (order, package);
    }

    // ── OrderRegistry ────────────────────────────────────────────────────────

    [Fact]
    public void OrderRegistry_AddYBuscar_EncuentraPorNumeroYPorGuia()
    {
        OrderRegistry registry = new(new PackageBinarySearchTree());
        for (int i = 1; i <= 40; i++)   // más de 16 para forzar el crecimiento del arreglo
        {
            var (order, package) = NewOrder(i, $"G-{i:000}");
            registry.Add(order, package);
        }

        Assert.Equal(7, registry.FindOrderById(7)!.OrderId);
        Assert.Null(registry.FindOrderById(41));
        Assert.True(registry.ContainsTracking("G-040"));
        Assert.Equal(40, registry.IndexedPackageCount);
        Assert.Equal(40, registry.CountOrders(OrderStatus.Pending));
    }

    [Fact]
    public void OrderRegistry_RemoveLast_QuitaPedidoYPaqueteDelIndice()
    {
        OrderRegistry registry = new(new PackageBinarySearchTree());
        var (order, package) = NewOrder(1, "G-001");
        registry.Add(order, package);

        registry.RemoveLast(order);

        Assert.Null(registry.FindOrderById(1));
        Assert.False(registry.ContainsTracking("G-001"));
        Assert.Equal(0, registry.IndexedPackageCount);
    }

    // ── AuditTrail ───────────────────────────────────────────────────────────

    [Fact]
    public void AuditTrail_PilaVacia_UndoDevuelveNull()
    {
        AuditTrail audit = new(new LinkedAuditStack<AuditRecord>());

        Assert.Equal(0, audit.Depth);
        Assert.Null(audit.PeekLast());
    }

    [Fact]
    public void AuditTrail_Push_LaCimaEsElUltimoRegistro()
    {
        AuditTrail audit = new(new LinkedAuditStack<AuditRecord>());
        var (first, _) = NewOrder(1, "G-001");
        var (second, _) = NewOrder(2, "G-002");
        audit.Push(new AuditRecord(AuditAction.OrderRegistered, first, "uno", OrderStatus.Pending));
        audit.Push(new AuditRecord(AuditAction.OrderRegistered, second, "dos", OrderStatus.Pending));

        Assert.Equal(2, audit.Depth);
        Assert.Same(second, audit.PeekLast()!.Order);
        Assert.Same(second, audit.ToArray()[0].Order);
    }

    // ── RoutePlanner ─────────────────────────────────────────────────────────

    [Fact]
    public void RoutePlanner_RedDeEjemplo_TieneOnceNodosYElPuntoHAislado()
    {
        WeightedGraph graph = RoutePlanner.BuildSampleNetwork();
        RoutePlanner planner = new(graph, new Fleet(), new AuditTrail(new LinkedAuditStack<AuditRecord>()));

        Assert.Equal(11, graph.VertexCount);
        bool[] reachable = planner.GetReachabilityFromDepot();
        Assert.True(reachable[3]);
        Assert.False(reachable[10]);
    }

    [Fact]
    public void RoutePlanner_CerrarYReabrirTramo_RestauraLaRed()
    {
        WeightedGraph graph = RoutePlanner.BuildSampleNetwork();
        RoutePlanner planner = new(graph, new Fleet(), new AuditTrail(new LinkedAuditStack<AuditRecord>()));

        Assert.True(planner.CloseRoad(0, 1));
        Assert.Single(planner.GetClosedRoads());
        planner.ReopenRoad(1, 0);   // cualquiera de los extremos sirve

        Assert.Empty(planner.GetClosedRoads());
        Assert.True(graph.HasEdge(0, 1));
    }

    [Fact]
    public void RoutePlanner_TiempoEstimado_UsaLaVelocidadMedia()
    {
        Assert.Equal(60, new LogisticsService().EstimateTravelMinutes(new LogisticsService().AverageSpeedKmh));
    }

    // ── DispatchCoordinator ──────────────────────────────────────────────────

    private static DispatchCoordinator NewCoordinator()
    {
        Fleet fleet = new();
        fleet.Add(new Vehicle("V-1", "AAA-111", 100.0, 5));
        AuditTrail audit = new(new LinkedAuditStack<AuditRecord>());
        RoutePlanner planner = new(RoutePlanner.BuildSampleNetwork(), fleet, audit);
        return new DispatchCoordinator(new CircularArrayBuffer<Order>(4), new MinHeapPriorityQueue<Order>(4),
                                       fleet, planner, audit);
    }

    [Fact]
    public void DispatchCoordinator_ExpressSaleAntesQueEstandar()
    {
        DispatchCoordinator dispatch = NewCoordinator();
        var (standard, _) = NewOrder(1, "G-001");
        var (express, _) = NewOrder(2, "G-002", ShipmentPriority.Express);
        dispatch.Receive(standard);
        dispatch.Receive(express);

        Assert.Equal(2, dispatch.QueuedOrderCount);
        Assert.Same(express, dispatch.PeekNextPending());
        Assert.Same(express, dispatch.GetDispatchOrder()[0]);
    }

    [Fact]
    public void DispatchCoordinator_CancelarPendiente_NoCuentaYSeDescartaAlVaciar()
    {
        DispatchCoordinator dispatch = NewCoordinator();
        var (order, _) = NewOrder(1, "G-001");
        dispatch.Receive(order);

        order.ChangeStatus(OrderStatus.Cancelled);
        dispatch.MarkPendingCancelled();

        Assert.Equal(0, dispatch.QueuedOrderCount);
        Assert.Equal(0, dispatch.FlushReceptionBuffer());
        Assert.Equal(0, dispatch.ReceptionBufferCount);
    }

    [Fact]
    public void DispatchCoordinator_SinPedidos_AsignarDevuelveNoPendientes()
    {
        Assert.Equal(AssignmentOutcome.NoPendingOrders, NewCoordinator().AssignNextOrder().Outcome);
    }

    // ── FleetMonitor ─────────────────────────────────────────────────────────

    [Fact]
    public void FleetMonitor_FlotaEnElDeposito_NingunoEnRuta()
    {
        Fleet fleet = new();
        fleet.Add(new Vehicle("V-1", "AAA-111", 100.0, 5));
        FleetMonitor monitor = new(fleet, NewCoordinator());

        VehicleSituation[] situation = monitor.GetFleetSituation();

        Assert.Single(situation);
        Assert.False(situation[0].OnRoute);
        Assert.False(monitor.AllVehiclesOnRoute);
        Assert.Null(monitor.GetVehicleReadyToDepart());
    }
}
