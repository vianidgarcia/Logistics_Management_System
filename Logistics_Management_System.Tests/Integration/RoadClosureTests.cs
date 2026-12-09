using Logistics_Management_System.Algorithms;
using Logistics_Management_System.Services;
using static Logistics_Management_System.Tests.TestData;

namespace Logistics_Management_System.Tests.Integration;

public class RoadClosureTests
{
    [Fact]
    public void CerrarElUnicoTramoHaciaUnNodo_DijkstraDevuelveInfinitoYRutaVacia()
    {
        var graph = SampleGraph();                       // al nodo 3 solo llega 1 → 3
        DijkstraRouter router = new(graph);
        RecursivePathReconstructor reconstructor = new(graph);
        Assert.Equal(15, router.ComputeShortestPaths(0).Distances[3]);

        Assert.True(graph.RemoveEdge(1, 3));

        var result = router.ComputeShortestPaths(0);
        Assert.Equal(double.MaxValue, result.Distances[3]);
        var route = reconstructor.ReconstructPath(result, 3);
        Assert.Empty(route.Path);
        Assert.False(route.HasRoute);
    }

    [Fact]
    public void CerrarUnTramoConAlternativa_LaRutaCambia()
    {
        LogisticsService service = DispatchHelpers.NewService();
        Assert.Equal(new[] { 0, 1, 4 }, service.GetOptimalRoutePath(0, 4));   // 22 km por Almacén Este
        Assert.Equal(22, service.CalculateOptimalRoute(0, 4).Distance);

        Assert.True(service.CloseRoad(1, 4));

        Assert.Equal(new[] { 0, 1, 3, 4 }, service.GetOptimalRoutePath(0, 4));   // 23 km pasando por el Punto A
        Assert.Equal(23, service.CalculateOptimalRoute(0, 4).Distance);
    }

    [Fact]
    public void CerrarUnTramoBidireccional_LoCierraEnAmbosSentidos()
    {
        LogisticsService service = DispatchHelpers.NewService();

        Assert.True(service.CloseRoad(1, 4));

        Assert.False(service.LogisticsGraph.HasEdge(1, 4));
        Assert.False(service.LogisticsGraph.HasEdge(4, 1));
    }

    [Fact]
    public void CerrarUnTramoIndicandoElOtroExtremo_TambienLoCierraEnAmbosSentidos()
    {
        LogisticsService service = DispatchHelpers.NewService();

        Assert.True(service.CloseRoad(4, 1));

        Assert.False(service.LogisticsGraph.HasEdge(1, 4));
        Assert.False(service.LogisticsGraph.HasEdge(4, 1));
    }

    [Fact]
    public void CerrarLaCalleDeUnSentido_SoloQuitaEseSentido()
    {
        LogisticsService service = DispatchHelpers.NewService();
        Assert.True(service.LogisticsGraph.HasEdge(5, 9));
        Assert.False(service.LogisticsGraph.HasEdge(9, 5));

        Assert.True(service.CloseRoad(5, 9));
        Assert.False(service.CloseRoad(9, 5));   // el sentido contrario nunca existió
        Assert.False(service.LogisticsGraph.HasEdge(5, 9));
    }

    [Fact]
    public void ReabrirElTramo_RestauraLaRutaOriginalConSuDistanciaGuardada()
    {
        LogisticsService service = DispatchHelpers.NewService();
        service.CloseRoad(1, 4);

        service.ReopenRoad(1, 4);

        Assert.Equal(new[] { 0, 1, 4 }, service.GetOptimalRoutePath(0, 4));
        Assert.Equal(22, service.CalculateOptimalRoute(0, 4).Distance);
        Assert.True(service.LogisticsGraph.HasEdge(4, 1));   // también el sentido contrario
        Assert.Empty(service.GetClosedRoads());
    }

    [Fact]
    public void ReabrirIndicandoLosExtremosAlReves_FuncionaEnTramosBidireccionales()
    {
        LogisticsService service = DispatchHelpers.NewService();
        service.CloseRoad(1, 4);

        service.ReopenRoad(4, 1);

        Assert.True(service.LogisticsGraph.HasEdge(1, 4));
        Assert.True(service.LogisticsGraph.HasEdge(4, 1));
    }

    [Fact]
    public void ReabrirLaCalleDeUnSentido_ConservaElSentidoUnico()
    {
        LogisticsService service = DispatchHelpers.NewService();
        service.CloseRoad(5, 9);

        service.ReopenRoad(5, 9);

        Assert.True(service.LogisticsGraph.HasEdge(5, 9));
        Assert.False(service.LogisticsGraph.HasEdge(9, 5));
    }

    [Fact]
    public void GetClosedRoads_ListaLosTramosCerradosConSuDistanciaOriginal()
    {
        LogisticsService service = DispatchHelpers.NewService();
        service.CloseRoad(1, 4);
        service.CloseRoad(5, 9);

        var closed = service.GetClosedRoads();

        Assert.Equal(2, closed.Length);
        Assert.Equal((1, 4, 12.0, true), (closed[0].From, closed[0].To, closed[0].Weight, closed[0].IsBidirectional));
        Assert.Equal((5, 9, 13.0, false), (closed[1].From, closed[1].To, closed[1].Weight, closed[1].IsBidirectional));
    }

    [Fact]
    public void GetOpenRoads_ContabilizaCadaTramoUnaSolaVez()
    {
        LogisticsService service = DispatchHelpers.NewService();

        var roads = service.GetOpenRoads();

        Assert.Equal(16, roads.Length);   // 15 de doble sentido + 1 de un sentido
        int oneWay = 0;
        foreach (var r in roads) if (!r.IsBidirectional) oneWay++;
        Assert.Equal(1, oneWay);

        service.CloseRoad(1, 4);
        Assert.Equal(15, service.GetOpenRoads().Length);
    }

    [Fact]
    public void CerrarUnTramoInexistente_DevuelveFalse()
    {
        LogisticsService service = DispatchHelpers.NewService();

        Assert.False(service.CloseRoad(5, 0));   // no hay tramo directo Almacén Oeste — Centro Norte
        Assert.False(service.CloseRoad(3, 5));
        Assert.Equal(19, service.CalculateOptimalRoute(0, 5).Distance);
    }

    [Fact]
    public void ReabrirUnTramoQueNoEstaCerrado_Lanza()
    {
        LogisticsService service = DispatchHelpers.NewService();

        Assert.Throws<InvalidOperationException>(() => service.ReopenRoad(0, 1));
    }

    [Fact]
    public void CerrarElTramoHaciaUnDestino_ImpideLaSalidaConEsePedido()
    {
        LogisticsService service = DispatchHelpers.NewService();
        var order = service.RegisterOrder("Ana", "", 3, "G-1", "", 1, Logistics_Management_System.Domain.Enums.ShipmentPriority.Standard);
        string vehicle = service.AssignNextOrder().Vehicle!.VehicleId;
        service.CloseRoad(1, 3);   // al Punto A solo se llega por 1 — 3 y por 4 — 3
        service.CloseRoad(4, 3);

        Assert.Throws<InvalidOperationException>(() => service.DepartVehicle(vehicle));
        Assert.Equal(Logistics_Management_System.Domain.Enums.OrderStatus.Assigned, order.Status);

        service.ReopenRoad(1, 3);
        Assert.NotNull(service.DepartVehicle(vehicle).Route);
    }

    [Fact]
    public void ExplainNoRoute_NodoAislado_LoDice()
    {
        LogisticsService service = DispatchHelpers.NewService();

        string reason = service.ExplainNoRoute(0, 10);

        Assert.Contains("aislado", reason);
        Assert.Contains("Punto H", reason);
    }

    [Fact]
    public void ExplainNoRoute_TramosCerrados_LoDice()
    {
        LogisticsService service = DispatchHelpers.NewService();
        service.CloseRoad(1, 3);
        service.CloseRoad(4, 3);   // el Punto A queda sin tramos abiertos

        Assert.Contains("cerrados", service.ExplainNoRoute(0, 3));
        Assert.Equal(double.MaxValue, service.CalculateOptimalRoute(0, 3).Distance);
    }

    [Fact]
    public void ReabrirUnTramo_RestauraElCaminoYNoDejaTramosCerrados()
    {
        LogisticsService service = DispatchHelpers.NewService();
        service.CloseRoad(1, 3);
        service.CloseRoad(4, 3);

        service.ReopenRoad(4, 3);

        Assert.Equal(22 + 8, service.CalculateOptimalRoute(0, 3).Distance);   // 0 → 1 → 4 → 3
        Assert.Single(service.GetClosedRoads());
    }

    [Fact]
    public void CountOrders_YPeekLastAction_ReflejanElEstadoDelServicio()
    {
        LogisticsService service = DispatchHelpers.NewService();
        Assert.Null(service.PeekLastAction());

        service.RegisterOrder("Ana", "", 3, "G-1", "", 1, Logistics_Management_System.Domain.Enums.ShipmentPriority.Standard);
        Assert.Equal(1, service.CountOrders(Logistics_Management_System.Domain.Enums.OrderStatus.Pending));
        Assert.Equal(Logistics_Management_System.Domain.Enums.AuditAction.OrderRegistered, service.PeekLastAction()!.Action);

        service.AssignNextOrder();
        Assert.Equal(0, service.CountOrders(Logistics_Management_System.Domain.Enums.OrderStatus.Pending));
        Assert.Equal(1, service.CountOrders(Logistics_Management_System.Domain.Enums.OrderStatus.Assigned));
        Assert.Equal(2, service.AuditStackDepth);   // la consulta no extrae nada
    }
}
