using Logistics_Management_System.Domain.Entities;
using Logistics_Management_System.Domain.Enums;
using Logistics_Management_System.Services;

namespace Logistics_Management_System.Tests.Integration;

public class LogisticsServiceTests
{
    private static Order Register(LogisticsService service, string tracking,
                                  ShipmentPriority priority = ShipmentPriority.Standard,
                                  double weightKg = 1.0) =>
        service.RegisterOrder("Cliente Prueba", "Calle 1", 3,
                              tracking, "Paquete de prueba", weightKg, priority);

    [Fact]
    public void ServicioNuevo_SinPedidosNiRegistros()
    {
        LogisticsService service = DispatchHelpers.NewService();

        Assert.Equal(0, service.QueuedOrderCount);
        Assert.Equal(0, service.AuditStackDepth);
        Assert.Equal(0, service.IndexedPackageCount);
        Assert.Equal(0, service.GetAllOrders().Count);
    }

    [Fact]
    public void RegisterOrder_ActualizaTodasLasEstructuras()
    {
        LogisticsService service = DispatchHelpers.NewService();

        Order order = Register(service, "GUIA-001");

        Assert.Equal(1, service.QueuedOrderCount);
        Assert.Equal(1, service.AuditStackDepth);
        Assert.Equal(1, service.IndexedPackageCount);
        Assert.NotNull(service.FindPackageByTracking("GUIA-001"));
        Assert.Same(order, service.GetAllOrders().Orders[0]);
    }

    [Fact]
    public void RegisterOrder_GuiaDuplicada_LanzaExcepcionYNoModificaEstado()
    {
        LogisticsService service = DispatchHelpers.NewService();
        Register(service, "GUIA-001");

        Assert.Throws<InvalidOperationException>(() => Register(service, "GUIA-001"));

        Assert.Equal(1, service.QueuedOrderCount);
        Assert.Equal(1, service.AuditStackDepth);
        Assert.Equal(1, service.IndexedPackageCount);
        Assert.Equal(1, service.GetAllOrders().Count);
    }

    [Fact]
    public void RegisterOrder_DestinoValido_TomaElCodigoPostalDelNodo()
    {
        LogisticsService service = DispatchHelpers.NewService();

        Order order = service.RegisterOrder("Ana", "Calle 1", 4, "G-1", "x", 2, ShipmentPriority.Standard);

        Assert.Equal(4, order.DestinationNodeId);
        Assert.Equal("25710", order.Packages[0].DestinationPostalCode);
        Assert.Equal("25710", order.Customer.PostalCode);
    }

    [Theory]
    [InlineData(99)]    // no existe
    [InlineData(-1)]
    [InlineData(0)]     // centro de distribución
    [InlineData(1)]     // almacén
    public void RegisterOrder_DestinoInexistenteONoEsPuntoDeEntrega_LanzaYNoModificaEstado(int node)
    {
        LogisticsService service = DispatchHelpers.NewService();

        Assert.Throws<ArgumentException>(() =>
            service.RegisterOrder("Ana", "Calle 1", node, "G-1", "x", 2, ShipmentPriority.Standard));

        Assert.Equal(0, service.QueuedOrderCount);
        Assert.Equal(0, service.AuditStackDepth);
        Assert.Equal(0, service.IndexedPackageCount);
        Assert.Equal(0, service.GetAllOrders().Count);
    }

    [Fact]
    public void RedDeEjemplo_TieneAlMenosSeisDestinosYUnoInalcanzable()
    {
        LogisticsService service = DispatchHelpers.NewService();

        Assert.True(service.GetDeliveryPoints().Length >= 6);
        (double distance, _) = service.CalculateOptimalRoute(service.DepotNodeId, 10);
        Assert.Equal(double.MaxValue, distance);                        // Punto H: sin ninguna arista
        Assert.NotNull(service.FindDeliveryPoint(10));
    }

    [Fact]
    public void RedDeEjemplo_ElNodoInalcanzableDaDistanciaInfinitaDesdeCualquierOrigen()
    {
        LogisticsService service = DispatchHelpers.NewService();

        Assert.Null(service.LogisticsGraph.GetAdjacencyHead(10));       // ni de salida ni de llegada
        for (int origin = 0; origin < service.LogisticsGraph.VertexCount; origin++)
        {
            if (origin == 10) continue;
            (double distance, _) = service.CalculateOptimalRoute(origin, 10);
            Assert.Equal(double.MaxValue, distance);
        }
    }

    [Fact]
    public void RedDeEjemplo_Tiene32Aristas_YCadaUnaTieneSuInversa()
    {
        LogisticsService service = DispatchHelpers.NewService();
        var graph = service.LogisticsGraph;
        int edges = 0;
        for (int from = 0; from < graph.VertexCount; from++)
            for (var edge = graph.GetAdjacencyHead(from); edge is not null; edge = edge.Next)
            {
                edges++;
                Assert.True(graph.HasEdge(edge.Destination, from));
            }

        Assert.Equal(32, edges);
    }

    [Fact]
    public void RegisterOrder_PesoInvalido_LanzaExcepcionYNoModificaEstado()
    {
        LogisticsService service = DispatchHelpers.NewService();

        Assert.Throws<ArgumentException>(() => Register(service, "GUIA-001", weightKg: 0));

        Assert.Equal(0, service.QueuedOrderCount);
        Assert.Equal(0, service.IndexedPackageCount);
        Assert.Null(service.FindPackageByTracking("GUIA-001"));
    }

    [Fact]
    public void AssignNextOrder_ColaVacia_NoHayPedidos()
    {
        LogisticsService service = DispatchHelpers.NewService();

        AssignmentResult result = service.AssignNextOrder();

        Assert.Equal(AssignmentOutcome.NoPendingOrders, result.Outcome);
        Assert.Null(result.Order);
        Assert.False(result.Success);
    }

    [Fact]
    public void AssignNextOrder_ExpressSaleAntesQueStandard()
    {
        LogisticsService service = DispatchHelpers.NewService();
        Register(service, "STD-1", ShipmentPriority.Standard);
        Order express = Register(service, "EXP-1", ShipmentPriority.Express);

        Assert.Same(express, service.AssignNextOrder().Order);
    }

    [Fact]
    public void AssignNextOrder_CambiaEstadoACargadoYRegistraAuditoria()
    {
        LogisticsService service = DispatchHelpers.NewService();
        Register(service, "GUIA-001");

        AssignmentResult result = service.AssignNextOrder();

        Assert.True(result.Success);
        Assert.Equal(OrderStatus.Assigned, result.Order!.Status);
        Assert.Same(result.Vehicle, result.Order.AssignedVehicle);
        Assert.Equal(0, service.QueuedOrderCount);
        Assert.Equal(2, service.AuditStackDepth);
        Assert.Equal(1, service.Fleet.TotalAssignedOrders());
    }

    [Fact]
    public void UndoLastAction_PilaVacia_DevuelveNull()
    {
        LogisticsService service = DispatchHelpers.NewService();

        Assert.Null(service.UndoLastAction());
    }

    [Fact]
    public void UndoLastAction_DevuelveElUltimoEvento()
    {
        LogisticsService service = DispatchHelpers.NewService();
        Register(service, "GUIA-001");
        Order second = Register(service, "GUIA-002");

        AuditRecord? record = service.UndoLastAction();

        Assert.Equal(second.OrderId, record!.OrderId);
        Assert.Equal(1, service.AuditStackDepth);
    }

    [Fact]
    public void FindPackageByTracking_GuiaInexistente_DevuelveNull()
    {
        LogisticsService service = DispatchHelpers.NewService();
        Register(service, "GUIA-001");

        Assert.Null(service.FindPackageByTracking("NO-EXISTE"));
    }

    [Fact]
    public void GetAllPackagesOrdered_DevuelveGuiasEnOrden()
    {
        LogisticsService service = DispatchHelpers.NewService();
        Register(service, "C-3");
        Register(service, "A-1");
        Register(service, "B-2");

        Package[] packages = service.GetAllPackagesOrdered();

        Assert.Equal("A-1", packages[0].TrackingNumber);
        Assert.Equal("B-2", packages[1].TrackingNumber);
        Assert.Equal("C-3", packages[2].TrackingNumber);
    }

    [Fact]
    public void GetAllOrders_MasPedidosQueLaCapacidadInicial_CreceArreglo()
    {
        LogisticsService service = DispatchHelpers.NewService();
        for (int i = 0; i < 20; i++)
            Register(service, $"GUIA-{i:D2}");

        (Order[] orders, int count) = service.GetAllOrders();

        Assert.Equal(20, count);
        Assert.Equal("GUIA-19", orders[19].Packages[0].TrackingNumber);
    }

    [Fact]
    public void CalculateOptimalRoute_DevuelveDistanciaYDescripcion()
    {
        LogisticsService service = DispatchHelpers.NewService();

        (double distance, string description) = service.CalculateOptimalRoute(0, 5);

        Assert.Equal(19, distance);
        Assert.Equal("Centro Norte → Almacén Este → Almacén Oeste", description);
    }

    [Fact]
    public void CalculateOptimalRoute_SinRuta_DevuelveMensaje()
    {
        LogisticsService service = DispatchHelpers.NewService();

        (double distance, string description) = service.CalculateOptimalRoute(0, 10);   // el Punto H no tiene aristas

        Assert.Equal(double.MaxValue, distance);
        Assert.Equal("Sin ruta disponible entre los nodos seleccionados.", description);
    }

    [Fact]
    public void Undo_Registro_QuitaPedidoDelIndiceHistorialYCola()
    {
        LogisticsService service = DispatchHelpers.NewService();
        Order order = Register(service, "GUIA-001");

        service.UndoLastAction();

        Assert.Equal(OrderStatus.Cancelled, order.Status);
        Assert.Null(service.FindPackageByTracking("GUIA-001"));
        Assert.Equal(0, service.IndexedPackageCount);
        Assert.Equal(0, service.GetAllOrders().Count);
        Assert.Equal(0, service.QueuedOrderCount);
        Assert.Equal(AssignmentOutcome.NoPendingOrders, service.AssignNextOrder().Outcome);
    }

    [Fact]
    public void Undo_Registro_PermiteRegistrarLaMismaGuiaDeNuevo()
    {
        LogisticsService service = DispatchHelpers.NewService();
        Register(service, "GUIA-001");
        service.UndoLastAction();

        Order again = Register(service, "GUIA-001");

        Assert.Same(again, service.AssignNextOrder().Order);
    }

    [Fact]
    public void Undo_Asignacion_RegresaPedidoAPendienteYALaCola()
    {
        LogisticsService service = DispatchHelpers.NewService();
        Order order = Register(service, "GUIA-001");
        service.AssignNextOrder();

        service.UndoLastAction();

        Assert.Equal(OrderStatus.Pending, order.Status);
        Assert.Equal(1, service.QueuedOrderCount);
        Assert.Equal(0, service.Fleet.TotalAssignedOrders());
        Assert.Null(order.AssignedVehicle);
        Assert.Same(order, service.AssignNextOrder().Order);
    }

    [Fact]
    public void Undo_SecuenciaCompleta_RegresaAlEstadoInicial()
    {
        LogisticsService service = DispatchHelpers.NewService();
        Register(service, "GUIA-001");
        Register(service, "GUIA-002");
        service.AssignNextOrder();

        service.UndoLastAction();
        service.UndoLastAction();
        service.UndoLastAction();

        Assert.Equal(0, service.AuditStackDepth);
        Assert.Equal(0, service.QueuedOrderCount);
        Assert.Equal(0, service.IndexedPackageCount);
        Assert.Equal(0, service.GetAllOrders().Count);
        Assert.Equal(0, service.Fleet.TotalAssignedOrders());
        Assert.Null(service.UndoLastAction());
    }

    [Fact]
    public void PedidoCanceladoConMayorPrioridad_SeDescartaAlDespachar()
    {
        LogisticsService service = DispatchHelpers.NewService();
        Order standard = Register(service, "STD-1", ShipmentPriority.Standard);
        Register(service, "EXP-1", ShipmentPriority.Express);
        service.UndoLastAction();

        Assert.Equal(1, service.QueuedOrderCount);
        Assert.Same(standard, service.AssignNextOrder().Order);
        Assert.Equal(0, service.QueuedOrderCount);
        Assert.Equal(AssignmentOutcome.NoPendingOrders, service.AssignNextOrder().Outcome);
    }
}
