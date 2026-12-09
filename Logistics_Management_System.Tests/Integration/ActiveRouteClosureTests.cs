using Logistics_Management_System.Domain.Entities;
using Logistics_Management_System.Domain.Enums;
using Logistics_Management_System.Services;

namespace Logistics_Management_System.Tests.Integration;

/// <summary>Un vehículo que ya salió conserva su hoja de ruta aunque después se cierre un tramo que recorre.</summary>
public class ActiveRouteClosureTests
{
    private const int PuntoA = 3, PuntoF = 9;

    private static DeliveryRoute DepartTo(LogisticsService service, int destination, string tracking = "R-1")
    {
        service.RegisterOrder("Cliente", "Calle", destination, tracking, "x", 1.0, ShipmentPriority.Standard);
        Vehicle vehicle = service.AssignNextOrder().Vehicle!;
        return service.DepartVehicle(vehicle.VehicleId).Route;
    }

    [Fact]
    public void SinTramosCerrados_LaRutaNoUsaNinguno()
    {
        LogisticsService service = DispatchHelpers.NewService();
        DeliveryRoute route = DepartTo(service, PuntoA);

        Assert.False(service.RouteUsesClosedRoad(route));
        Assert.Empty(service.GetClosedRoadsOnRoute(route));
    }

    [Fact]
    public void TramoCerradoDespuesDeLaSalida_SeDetectaYLaRutaNoCambia()
    {
        LogisticsService service = DispatchHelpers.NewService();
        DeliveryRoute route = DepartTo(service, PuntoA);   // 0 → 1 → 3
        int[] nodesBefore = (int[])route.Nodes.Clone();

        service.CloseRoad(0, 1);

        RoadSegment[] used = service.GetClosedRoadsOnRoute(route);
        Assert.Single(used);
        Assert.True(used[0].Connects(0, 1));
        Assert.True(service.RouteUsesClosedRoad(route));
        Assert.Equal(nodesBefore, route.Nodes);             // la hoja de ruta no cambia en camino
    }

    [Fact]
    public void ElSentidoEnQueSeCierraUnTramoDeDobleSentidoNoImporta()
    {
        LogisticsService service = DispatchHelpers.NewService();
        DeliveryRoute route = DepartTo(service, PuntoA);

        service.CloseRoad(1, 0);                            // se indica al revés de como la ruta lo recorre

        Assert.True(service.RouteUsesClosedRoad(route));
    }

    [Fact]
    public void TramoCerradoAjenoALaRuta_NoCuenta()
    {
        LogisticsService service = DispatchHelpers.NewService();
        DeliveryRoute route = DepartTo(service, PuntoA);

        service.CloseRoad(5, 8);                            // la ruta 0 → 1 → 3 no pasa por ahí

        Assert.False(service.RouteUsesClosedRoad(route));
    }

    [Fact]
    public void AlReabrirElTramo_YaNoSeReporta()
    {
        LogisticsService service = DispatchHelpers.NewService();
        DeliveryRoute route = DepartTo(service, PuntoA);
        service.CloseRoad(1, 3);
        Assert.True(service.RouteUsesClosedRoad(route));

        service.ReopenRoad(1, 3);

        Assert.False(service.RouteUsesClosedRoad(route));
    }

    [Fact]
    public void CallesDeUnSentido_SoloCuentaElSentidoQueLaRutaRecorre()
    {
        LogisticsService service = DispatchHelpers.NewService();
        DeliveryRoute route = DepartTo(service, PuntoF);    // 0 → 1 → 5 → 9 por la calle de un sentido 5 → 9
        Assert.Contains(5, route.Nodes);

        service.CloseRoad(5, 9);

        Assert.True(service.RouteUsesClosedRoad(route));
    }

    [Fact]
    public void VariosTramosCerrados_DevuelveSoloLosQueLaRutaUsa()
    {
        LogisticsService service = DispatchHelpers.NewService();
        DeliveryRoute route = DepartTo(service, PuntoA);
        service.CloseRoad(0, 1);
        service.CloseRoad(5, 8);
        service.CloseRoad(1, 3);

        Assert.Equal(2, service.GetClosedRoadsOnRoute(route).Length);
    }

    [Fact]
    public void RutaNula_Lanza()
    {
        Assert.Throws<ArgumentNullException>(() => DispatchHelpers.NewService().GetClosedRoadsOnRoute(null!));
    }
}
