using Logistics_Management_System.Algorithms;
using Logistics_Management_System.Config;
using Logistics_Management_System.Domain.Entities;
using Logistics_Management_System.Domain.Enums;
using Logistics_Management_System.Services;

namespace Logistics_Management_System.Tests.Integration;

public sealed class AddVertexTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "lms-vertex-" + Guid.NewGuid().ToString("N"));

    public AddVertexTests() => Directory.CreateDirectory(_folder);

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private static Order Register(LogisticsService service, int destination, string tracking, int? origin = null) =>
        service.RegisterOrder("Cliente", "Calle 1", destination, tracking, "Caja", 2.0, ShipmentPriority.Standard, origin);

    // ── Agregar ──────────────────────────────────────────────────────────────

    [Fact]
    public void AddVertex_RecibeElSiguienteIdLibreYNaceAislado()
    {
        LogisticsService service = DispatchHelpers.NewService();

        LogisticsNode node = service.AddVertex("Punto K", LogisticsNodeType.DeliveryPoint, 0.5, 0.6, "25800");

        Assert.Equal(11, node.NodeId);
        Assert.Equal(12, service.LogisticsGraph.VertexCount);
        Assert.Equal("Punto K", service.LogisticsGraph.GetNode(11).Name);
        Assert.Equal(0.5, node.MapX);
        Assert.Equal(0.6, node.MapY);
        Assert.Null(service.LogisticsGraph.GetAdjacencyHead(11));
        Assert.Contains(service.GetDeliveryPoints(), p => p.NodeId == 11);
    }

    [Fact]
    public void AddVertex_RecortaElNombre()
    {
        LogisticsService service = DispatchHelpers.NewService();

        Assert.Equal("Punto K", service.AddVertex("  Punto K  ", LogisticsNodeType.DeliveryPoint, 0.5, 0.5).Name);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void AddVertex_NombreVacio_Rechaza(string name)
    {
        LogisticsService service = DispatchHelpers.NewService();

        Assert.Throws<ArgumentException>(() => service.AddVertex(name, LogisticsNodeType.DeliveryPoint, 0.5, 0.5));
        Assert.Equal(11, service.LogisticsGraph.VertexCount);
    }

    [Theory]
    [InlineData("Punto A")]
    [InlineData("punto a")]
    [InlineData("  CENTRO NORTE ")]
    public void AddVertex_NombreRepetido_RechazaSinImportarMayusculas(string name)
    {
        LogisticsService service = DispatchHelpers.NewService();

        ArgumentException ex = Assert.Throws<ArgumentException>(
            () => service.AddVertex(name, LogisticsNodeType.DeliveryPoint, 0.5, 0.5));

        Assert.Contains("Ya existe", ex.Message);
        Assert.Equal(11, service.LogisticsGraph.VertexCount);
    }

    [Fact]
    public void AddVertex_NombreDemasiadoLargo_Rechaza()
    {
        LogisticsService service = DispatchHelpers.NewService();
        string name = new('X', service.MaxVertexNameLength + 1);

        Assert.Throws<ArgumentException>(() => service.AddVertex(name, LogisticsNodeType.DeliveryPoint, 0.5, 0.5));
    }

    [Theory]
    [InlineData(-0.1, 0.5)]
    [InlineData(0.5, 1.1)]
    [InlineData(double.NaN, 0.5)]
    public void AddVertex_PosicionFueraDelMapa_Rechaza(double x, double y)
    {
        LogisticsService service = DispatchHelpers.NewService();

        Assert.Throws<ArgumentException>(() => service.AddVertex("Punto K", LogisticsNodeType.DeliveryPoint, x, y));
    }

    [Fact]
    public void AddVertex_Almacen_NoSePermite()
    {
        LogisticsService service = DispatchHelpers.NewService();

        Assert.Throws<ArgumentException>(() => service.AddVertex("Almacén X", LogisticsNodeType.Warehouse, 0.5, 0.5));
    }

    [Fact]
    public void AddVertex_AlcanzarElLimite_DiceElMaximo()
    {
        int baseCount = new NetworkConfig().Nodes.Length;
        LogisticsService service = LogisticsService.Create(
            new AppConfig { Network = new NetworkConfig { MaxVertices = baseCount + 2 } });

        service.AddVertex("Punto K", LogisticsNodeType.DeliveryPoint, 0.5, 0.5);
        service.AddVertex("Punto L", LogisticsNodeType.DeliveryPoint, 0.6, 0.6);
        InvalidOperationException ex = Assert.Throws<InvalidOperationException>(
            () => service.AddVertex("Punto M", LogisticsNodeType.DeliveryPoint, 0.7, 0.7));

        Assert.Contains($"{baseCount + 2}", ex.Message);
        Assert.Equal(baseCount + 2, service.LogisticsGraph.VertexCount);
    }

    [Fact]
    public void AddVertex_MasQueLaCapacidadInicial_ConservaNodosYAristas()
    {
        LogisticsService service = LogisticsService.Create(new AppConfig
        {
            Network = new NetworkConfig { InitialVertexCapacity = 11, MaxVertices = 100 }
        });

        for (int i = 0; i < 40; i++)
            service.AddVertex($"Extra {i}", LogisticsNodeType.DeliveryPoint, 0.5, 0.5);
        service.AddRoad(1, 50, 4, bidirectional: true);

        Assert.Equal(51, service.LogisticsGraph.VertexCount);
        Assert.Equal("Extra 39", service.LogisticsGraph.GetNode(50).Name);
        Assert.True(service.LogisticsGraph.HasEdge(50, 1));
        Assert.True(service.LogisticsGraph.HasEdge(1, 3));   // las aristas originales siguen
    }

    // ── Ruteo ────────────────────────────────────────────────────────────────

    [Fact]
    public void Conectado_DijkstraLlegaAlVerticeNuevo()
    {
        LogisticsService service = DispatchHelpers.NewService();
        service.AddVertex("Punto K", LogisticsNodeType.DeliveryPoint, 0.5, 0.5);

        service.AddRoad(1, 11, 7, bidirectional: true);   // Almacén Este — Punto K

        var (distance, _) = service.CalculateOptimalRoute(0, 11);
        Assert.Equal(17, distance);
        Assert.Equal(new[] { 0, 1, 11 }, service.GetOptimalRoutePath(0, 11));
        Assert.Equal(new[] { 11, 1, 0 }, service.GetOptimalRoutePath(11, 0));
        Assert.True(service.GetReachability(0)[11]);
    }

    [Fact]
    public void Aislado_NoTieneCamino()
    {
        LogisticsService service = DispatchHelpers.NewService();
        service.AddVertex("Punto K", LogisticsNodeType.DeliveryPoint, 0.5, 0.5);

        var (distance, _) = service.CalculateOptimalRoute(0, 11);

        Assert.Equal(double.MaxValue, distance);
        Assert.Empty(service.GetOptimalRoutePath(0, 11));
        Assert.False(service.GetReachability(0)[11]);
        Assert.Contains("aislado", service.ExplainNoRoute(0, 11));
    }

    [Fact]
    public void Dijkstra_ConOnceVerticesOriginales_DaLosMismosResultados()
    {
        LogisticsService service = DispatchHelpers.NewService();
        DijkstraRouter router = new(service.LogisticsGraph);

        double[] distances = router.ComputeShortestPaths(0).Distances;

        Assert.Equal(11, service.LogisticsGraph.VertexCount);
        Assert.Equal(new double[] { 0, 10, 20, 15, 22, 19, 27, 25, 30, 32 }, distances[..10]);
        Assert.Equal(double.MaxValue, distances[10]);   // Punto H sigue aislado
    }

    [Fact]
    public void Dijkstra_ConVerticeNuevo_NoCambiaLasDistanciasDeLosOriginales()
    {
        LogisticsService service = DispatchHelpers.NewService();
        service.AddVertex("Punto K", LogisticsNodeType.DeliveryPoint, 0.5, 0.5);
        service.AddRoad(3, 11, 1, bidirectional: true);

        double[] distances = new DijkstraRouter(service.LogisticsGraph).ComputeShortestPaths(0).Distances;

        Assert.Equal(12, distances.Length);
        Assert.Equal(new double[] { 0, 10, 20, 15, 22, 19, 27, 25, 30, 32 }, distances[..10]);
        Assert.Equal(16, distances[11]);
    }

    [Fact]
    public void TrazaDeDijkstra_IncluyeElVerticeNuevo()
    {
        LogisticsService service = DispatchHelpers.NewService();
        service.AddVertex("Punto K", LogisticsNodeType.DeliveryPoint, 0.5, 0.5);
        service.AddRoad(1, 11, 7, bidirectional: true);

        DijkstraRouter.DijkstraTraceStep[] trace = service.GetDijkstraTrace(0);

        Assert.Equal(12, trace[^1].DistancesAfter.Length);
        Assert.Equal(17, trace[^1].DistancesAfter[11]);
    }

    // ── Pedidos y flota ──────────────────────────────────────────────────────

    [Fact]
    public void Pedido_HaciaElVerticeNuevo_SeRegistraYSePuedeCargar()
    {
        LogisticsService service = DispatchHelpers.NewService();
        LogisticsNode node = service.AddVertex("Punto K", LogisticsNodeType.DeliveryPoint, 0.5, 0.5, "25800");
        service.AddRoad(1, node.NodeId, 7, bidirectional: true);

        Order order = Register(service, node.NodeId, "K-1");
        TripResult trip = service.LoadTrip("VEH-001");

        Assert.Equal("25800", order.Customer.PostalCode);
        Assert.Equal(TripOutcome.Loaded, trip.Outcome);
        Assert.Equal(OrderStatus.Assigned, order.Status);
        Assert.Equal(node.NodeId, trip.Destination);
    }

    [Fact]
    public void Pedido_HaciaVerticeAislado_QuedaPendienteSinCamino()
    {
        LogisticsService service = DispatchHelpers.NewService();
        LogisticsNode node = service.AddVertex("Punto K", LogisticsNodeType.DeliveryPoint, 0.5, 0.5);

        Register(service, node.NodeId, "K-1");
        TripResult trip = service.LoadTrip("VEH-001");

        Assert.Equal(TripOutcome.OnlyUnreachableOrders, trip.Outcome);
        Assert.Equal(1, service.QueuedOrderCount);
    }

    [Fact]
    public void Pedido_HaciaUnCentroNuevo_NoSePermite()
    {
        LogisticsService service = DispatchHelpers.NewService();
        LogisticsNode center = service.AddVertex("Centro Este", LogisticsNodeType.DistributionCenter, 0.9, 0.1);

        Assert.Throws<ArgumentException>(() => Register(service, center.NodeId, "K-1"));
    }

    [Fact]
    public void Undo_DeUnPedidoAlVerticeNuevo_Funciona()
    {
        LogisticsService service = DispatchHelpers.NewService();
        LogisticsNode node = service.AddVertex("Punto K", LogisticsNodeType.DeliveryPoint, 0.5, 0.5);
        service.AddRoad(1, node.NodeId, 7, bidirectional: true);
        Order order = Register(service, node.NodeId, "K-1");
        service.LoadTrip("VEH-001");

        service.UndoLastAction();   // deshace la asignación
        Assert.Equal(OrderStatus.Pending, order.Status);
        service.UndoLastAction();   // deshace el registro
        Assert.Equal(0, service.QueuedOrderCount);
        Assert.Null(service.FindPackageByTracking("K-1"));
    }

    [Fact]
    public void CentroNuevo_EsOrigenConSuPropioBufferYHeap()
    {
        LogisticsService service = DispatchHelpers.NewService();
        LogisticsNode center = service.AddVertex("Centro Este", LogisticsNodeType.DistributionCenter, 0.9, 0.1);
        service.AddRoad(1, center.NodeId, 6, bidirectional: true);

        Order order = Register(service, 3, "E-1", origin: center.NodeId);

        Assert.Contains(center.NodeId, service.GetDistributionCenters());
        Assert.Equal(new[] { order }, service.GetDispatchOrder(center.NodeId));
        Assert.Empty(service.GetDispatchOrder(0));
        Assert.Equal(1, service.QueuedOrderCount);
        Assert.Equal(1, service.FlushReceptionBuffer());
        Assert.Equal(new[] { order }, service.GetDispatchOrder(center.NodeId));
    }

    [Fact]
    public void PuntoDeEntregaNuevo_NoPuedeSerOrigen()
    {
        LogisticsService service = DispatchHelpers.NewService();
        LogisticsNode node = service.AddVertex("Punto K", LogisticsNodeType.DeliveryPoint, 0.5, 0.5);

        Assert.DoesNotContain(node.NodeId, service.GetDistributionCenters());
        Assert.Throws<ArgumentException>(() => Register(service, 3, "E-1", origin: node.NodeId));
    }

    [Fact]
    public void CentroNuevo_RecibeVehiculosYDespachaDesdeAhi()
    {
        LogisticsService service = DispatchHelpers.NewService();
        LogisticsNode center = service.AddVertex("Centro Este", LogisticsNodeType.DistributionCenter, 0.9, 0.1);
        service.AddRoad(1, center.NodeId, 6, bidirectional: true);

        service.RelocateVehicle("VEH-001", center.NodeId);
        Order order = Register(service, 3, "E-1", origin: center.NodeId);
        TripResult trip = service.LoadTrip("VEH-001");

        Assert.Equal(center.NodeId, service.Fleet.FindById("VEH-001")!.CurrentNodeId);
        Assert.Equal(TripOutcome.Loaded, trip.Outcome);
        Assert.Equal(OrderStatus.Assigned, order.Status);
        Assert.Equal(new[] { center.NodeId, 1, 3 }, trip.Path);
    }

    [Fact]
    public void CentroNuevo_ConBufferDinamico_UsaElMismoTipoQueLosDemas()
    {
        LogisticsService service = DispatchHelpers.NewService();
        service.SwitchReceptionBuffer(ReceptionBufferKind.Dynamic);

        LogisticsNode center = service.AddVertex("Centro Este", LogisticsNodeType.DistributionCenter, 0.9, 0.1);
        Register(service, 3, "E-1", origin: center.NodeId);

        Assert.Equal(ReceptionBufferKind.Dynamic, service.ReceptionKind);
        Assert.Equal(1, service.ReceptionBufferCount);
    }

    // ── Persistencia ─────────────────────────────────────────────────────────

    [Fact]
    public void Respaldo_IncluyeLosVerticesNuevosYSeImportanAntesDeLosPedidos()
    {
        LogisticsService original = DispatchHelpers.NewService();
        LogisticsNode k = original.AddVertex("Punto K", LogisticsNodeType.DeliveryPoint, 0.25, 0.75, "25800");
        LogisticsNode c = original.AddVertex("Centro Este", LogisticsNodeType.DistributionCenter, 0.9, 0.1);
        Register(original, k.NodeId, "K-1", origin: c.NodeId);
        string path = Path.Combine(_folder, "respaldo.json");

        int written = OrderDataFile.Export(original, path);
        LogisticsService copy = DispatchHelpers.NewService();
        OrderDataFile.ImportResult result = OrderDataFile.Import(copy, path);

        Assert.Equal(1, written);
        Assert.Equal(2, result.NodesImported);
        Assert.Equal(1, result.Imported);
        Assert.Equal(0, result.Skipped);
        Assert.Empty(result.NodeReasons);
        Assert.Equal(13, copy.LogisticsGraph.VertexCount);
        LogisticsNode copied = copy.LogisticsGraph.GetNode(k.NodeId);
        Assert.Equal("Punto K", copied.Name);
        Assert.Equal(0.25, copied.MapX);
        Assert.Equal(0.75, copied.MapY);
        Assert.Equal("25800", copied.PostalCode);
        Assert.Contains(c.NodeId, copy.GetDistributionCenters());
        Assert.Single(copy.GetDispatchOrder(c.NodeId));
    }

    [Fact]
    public void Respaldo_ImportadoDosVeces_NoDuplicaVertices()
    {
        LogisticsService service = DispatchHelpers.NewService();
        service.AddVertex("Punto K", LogisticsNodeType.DeliveryPoint, 0.5, 0.5);
        string path = Path.Combine(_folder, "respaldo.json");
        OrderDataFile.Export(service, path);

        OrderDataFile.ImportResult result = OrderDataFile.Import(service, path);

        Assert.Equal(0, result.NodesImported);
        Assert.Empty(result.NodeReasons);
        Assert.Equal(12, service.LogisticsGraph.VertexCount);
    }

    [Fact]
    public void Importar_VerticeQueChocaConOtroNombre_SeOmiteConMotivo()
    {
        string path = Path.Combine(_folder, "choque.json");
        File.WriteAllText(path, """
            { "nodes": [ { "id": 11, "name": "Punto A", "type": "DeliveryPoint", "x": 0.5, "y": 0.5 },
                         { "id": 15, "name": "Punto Z", "type": "DeliveryPoint", "x": 0.5, "y": 0.5 },
                         { "id": 11, "name": "Punto K", "type": "Raro", "x": 0.5, "y": 0.5 } ],
              "orders": [] }
            """);
        LogisticsService service = DispatchHelpers.NewService();

        OrderDataFile.ImportResult result = OrderDataFile.Import(service, path);

        Assert.Equal(0, result.NodesImported);
        Assert.Equal(3, result.NodeReasons.Length);
        Assert.Equal(11, service.LogisticsGraph.VertexCount);
    }

    [Fact]
    public void Importar_ArchivoAntiguoSinVertices_SigueFuncionando()
    {
        LogisticsService service = DispatchHelpers.NewService();

        OrderDataFile.ImportResult result = OrderDataFile.Import(service, OrderDataFile.SampleFilePath);

        Assert.Equal(48, result.Imported);
        Assert.Equal(0, result.NodesImported);
    }
}
