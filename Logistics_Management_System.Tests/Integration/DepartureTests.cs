using Logistics_Management_System.Domain.Entities;
using Logistics_Management_System.Domain.Enums;
using Logistics_Management_System.Services;

namespace Logistics_Management_System.Tests.Integration;

public class DepartureTests
{
    private const int PuntoA = 3, PuntoB = 4, PuntoC = 6, PuntoH = 10;   // H no tiene aristas de llegada

    private static Order Register(LogisticsService service, string tracking, int destination = PuntoA,
                                  ShipmentPriority priority = ShipmentPriority.Standard, double weightKg = 1.0) =>
        service.RegisterOrder("Cliente Prueba", "Calle 1", destination,
                              tracking, "Paquete de prueba", weightKg, priority);

    /// <summary>
    /// Aísla el Punto B cerrando sus tres tramos. La asignación ya no admite pedidos a destinos sin camino,
    /// así que un pedido queda sin camino al salir solo si la red se corta después de asignarlo.
    /// </summary>
    internal static void IsolatePuntoB(LogisticsService service)
    {
        service.CloseRoad(1, PuntoB);
        service.CloseRoad(PuntoA, PuntoB);
        service.CloseRoad(PuntoB, 7);
    }

    [Fact]
    public void Salida_ConPedidosAsignados_PasaAEnRutaYGuardaLaHojaDeRuta()
    {
        LogisticsService service = DispatchHelpers.NewService();
        service.CloseRoad(1, PuntoB);   // el camino a B pasa por A
        Order toB = Register(service, "B-1", PuntoB);
        Order toA = Register(service, "A-1", PuntoA);
        service.AssignNextOrder();
        Vehicle vehicle = service.AssignNextOrder().Vehicle!;   // best-fit: ambos van al mismo vehículo

        DepartureResult result = service.DepartVehicle(vehicle.VehicleId);

        Assert.Equal(OrderStatus.InTransit, toA.Status);
        Assert.Equal(OrderStatus.InTransit, toB.Status);
        Assert.Empty(result.Returned);
        Assert.Same(result.Route, vehicle.ActiveRoute);
        // Vecino más cercano: A (15 km) y luego B directo desde A (3 — 4 = 8 km, tramo de doble sentido)
        Assert.Equal(new[] { 0, 1, 3, 4 }, result.Route.Nodes);
        Assert.Equal(new[] { PuntoA, PuntoB }, result.Route.Stops);
        Assert.Equal(new[] { 15.0, 8.0 }, result.Route.LegDistancesKm);
        Assert.Equal(23, result.Route.TotalDistanceKm);
        Assert.Equal(2, result.Route.Orders.Length);
        Assert.Equal(AuditAction.VehicleDeparted, service.GetAuditSnapshot()[0].Action);
    }

    [Fact]
    public void Salida_VariosPedidosAlMismoDestino_SeAgrupanEnUnaParada()
    {
        LogisticsService service = DispatchHelpers.NewService();
        Register(service, "A-1", PuntoA);
        Register(service, "A-2", PuntoA);
        service.AssignNextOrder();
        Vehicle vehicle = service.AssignNextOrder().Vehicle!;

        DepartureResult result = service.DepartVehicle(vehicle.VehicleId);

        Assert.Single(result.Route.Stops);
        Assert.Equal(2, result.Route.Orders.Length);
        Assert.Contains("pedidos #1, #2", service.BuildRouteSheet(result.Route));
    }

    [Fact]
    public void Salida_VehiculoSinPedidosAsignados_Lanza()
    {
        LogisticsService service = DispatchHelpers.NewService();

        Assert.Throws<InvalidOperationException>(() => service.DepartVehicle("VEH-001"));
        Assert.Null(service.Fleet[0].ActiveRoute);
        Assert.Equal(0, service.AuditStackDepth);
    }

    [Fact]
    public void Salida_VehiculoInexistente_Lanza()
    {
        Assert.Throws<KeyNotFoundException>(() => DispatchHelpers.NewService().DepartVehicle("NO-EXISTE"));
    }

    [Fact]
    public void Salida_VehiculoQueYaVaEnRuta_Lanza()
    {
        LogisticsService service = DispatchHelpers.NewService();
        Register(service, "A-1");
        Vehicle vehicle = service.AssignNextOrder().Vehicle!;
        service.DepartVehicle(vehicle.VehicleId);

        Assert.Throws<InvalidOperationException>(() => service.DepartVehicle(vehicle.VehicleId));
    }

    [Fact]
    public void Salida_PedidoFueraDelCamino_VuelveALaColaYSeReporta()
    {
        LogisticsService service = DispatchHelpers.NewService();
        service.CloseRoad(1, PuntoB);   // el camino a B pasa por A
        Order stranded = Register(service, "G-1", PuntoB);
        Order reachable = Register(service, "A-1", PuntoA);
        service.AssignNextOrder();
        Vehicle vehicle = service.AssignNextOrder().Vehicle!;
        IsolatePuntoB(service);   // el camino al Punto B se corta después de asignar

        DepartureResult result = service.DepartVehicle(vehicle.VehicleId);

        Assert.Equal(OrderStatus.InTransit, reachable.Status);
        Assert.Equal(OrderStatus.Pending, stranded.Status);
        Assert.Single(result.Returned);
        Assert.Same(stranded, result.Returned[0]);
        Assert.Null(stranded.AssignedVehicle);
        Assert.Equal(1, service.QueuedOrderCount);
        Assert.Equal(new[] { PuntoA }, result.Route.Stops);
    }

    [Fact]
    public void Salida_SoloDestinosInalcanzables_LanzaYNoCambiaNada()
    {
        LogisticsService service = DispatchHelpers.NewService();
        Order stranded = Register(service, "G-1", PuntoB);
        Vehicle vehicle = service.AssignNextOrder().Vehicle!;
        IsolatePuntoB(service);
        int audit = service.AuditStackDepth;

        Assert.Throws<InvalidOperationException>(() => service.DepartVehicle(vehicle.VehicleId));

        Assert.Equal(OrderStatus.Assigned, stranded.Status);
        Assert.Null(vehicle.ActiveRoute);
        Assert.Equal(audit, service.AuditStackDepth);
    }

    [Fact]
    public void Undo_Salida_RegresaLosPedidosAAsignadosYBorraLaRuta()
    {
        LogisticsService service = DispatchHelpers.NewService();
        service.CloseRoad(1, PuntoB);   // el camino a B pasa por A
        Order b = Register(service, "B-1", PuntoB);
        Order a = Register(service, "A-1", PuntoA);
        service.AssignNextOrder();
        Vehicle vehicle = service.AssignNextOrder().Vehicle!;
        service.DepartVehicle(vehicle.VehicleId);
        int audit = service.AuditStackDepth;

        AuditRecord? undone = service.UndoLastAction();

        Assert.Equal(AuditAction.VehicleDeparted, undone!.Action);
        Assert.Equal(OrderStatus.Assigned, a.Status);
        Assert.Equal(OrderStatus.Assigned, b.Status);
        Assert.Null(vehicle.ActiveRoute);
        Assert.Equal(audit - 1, service.AuditStackDepth);
        Assert.Equal(2, vehicle.AssignedOrderCount);
        // Se puede volver a salir después del Undo
        Assert.NotNull(service.DepartVehicle(vehicle.VehicleId).Route);
    }

    [Fact]
    public void VehiculoEnRuta_NoRecibeNuevasAsignaciones()
    {
        LogisticsService service = DispatchHelpers.NewService();
        Register(service, "A-1", PuntoA);
        Vehicle first = service.AssignNextOrder().Vehicle!;
        service.DepartVehicle(first.VehicleId);
        Register(service, "A-2", PuntoC);

        Vehicle second = service.AssignNextOrder().Vehicle!;

        Assert.NotSame(first, second);
        Assert.Equal(1, first.AssignedOrderCount);
    }

    [Fact]
    public void HojaDeRuta_ListaLasParadasYElTotal()
    {
        LogisticsService service = DispatchHelpers.NewService();
        Register(service, "A-1", PuntoA);
        Vehicle vehicle = service.AssignNextOrder().Vehicle!;
        DepartureResult result = service.DepartVehicle(vehicle.VehicleId);

        string sheet = service.BuildRouteSheet(result.Route);

        Assert.Contains("Salida: Centro Norte", sheet);
        Assert.Contains("1. Punto A (CP 25700)", sheet);
        Assert.Contains("Distancia total: 15 km", sheet);
        Assert.Contains("Tiempo estimado: 23 min", sheet);   // 15 km a 40 km/h = 22.5 min, redondeado
    }
}
