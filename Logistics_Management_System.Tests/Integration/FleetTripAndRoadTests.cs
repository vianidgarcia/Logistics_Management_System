using Logistics_Management_System.Domain.Entities;
using Logistics_Management_System.Domain.Enums;
using Logistics_Management_System.Services;

namespace Logistics_Management_System.Tests.Integration;

/// <summary>Estados del vehículo, viajes por origen, acciones por lote y alta/baja de aristas.</summary>
public class FleetTripAndRoadTests
{
    private const int Norte = 0, Sur = 2, PuntoA = 3, PuntoB = 4, PuntoC = 6, PuntoH = 10;

    private static Order Register(LogisticsService service, string tracking, int destination = PuntoA,
                                  ShipmentPriority priority = ShipmentPriority.Standard, double weightKg = 1,
                                  int origin = Norte) =>
        service.RegisterOrder("Cliente", "Calle 1", destination, tracking, "Caja", weightKg, priority, origin);

    [Theory]
    [InlineData(VehicleStatus.Disponible, VehicleStatus.EnRuta, true)]
    [InlineData(VehicleStatus.EnRuta, VehicleStatus.Disponible, true)]
    [InlineData(VehicleStatus.Disponible, VehicleStatus.EnReparacion, true)]
    [InlineData(VehicleStatus.EnReparacion, VehicleStatus.Disponible, true)]
    [InlineData(VehicleStatus.EnRuta, VehicleStatus.EnReparacion, false)]
    [InlineData(VehicleStatus.EnReparacion, VehicleStatus.EnRuta, false)]
    public void TransicionesDelVehiculo(VehicleStatus from, VehicleStatus to, bool valid) =>
        Assert.Equal(valid, VehicleStatusRules.IsValidTransition(from, to));

    [Fact]
    public void Flota_EmpiezaRepartidaSegunLaConfiguracion()
    {
        LogisticsService service = new();

        Assert.Equal(2, service.Fleet.CountAvailableAt(Norte));
        Assert.Equal(1, service.Fleet.CountAvailableAt(Sur));
    }

    [Fact]
    public void Viaje_SoloSubenLosPedidosDelCaminoAlMasUrgente()
    {
        LogisticsService service = new();
        service.CloseRoad(1, PuntoB);   // el camino a B es 0-1-3-4
        Order onWay = Register(service, "A", PuntoA);
        Order urgent = Register(service, "B", PuntoB, ShipmentPriority.Express);
        Order other = Register(service, "C", PuntoC);

        TripResult trip = service.LoadTrip("VEH-001");

        Assert.Equal(new[] { urgent, onWay }, trip.Loaded);
        Assert.Equal(new[] { Norte, 1, PuntoA, PuntoB }, trip.Path);
        Assert.Equal(1, trip.OffPath);
        Assert.Equal(OrderStatus.Pending, other.Status);
        Assert.Equal(1, service.QueuedOrderCount);
    }

    [Fact]
    public void Viaje_SoloUsaPedidosYVehiculosDelMismoOrigen()
    {
        LogisticsService service = new();
        Order south = Register(service, "S", PuntoC, origin: Sur);

        Assert.Equal(TripOutcome.NoPendingOrders, service.LoadTrip("VEH-001").Outcome);
        Assert.Same(south, Assert.Single(service.LoadTrip("VEH-002").Loaded));
    }

    [Fact]
    public void Viaje_NuncaSaleVacio()
    {
        LogisticsService service = new();
        Register(service, "PESADO", weightKg: 900);

        Assert.Equal(TripOutcome.NothingFits, service.LoadTrip("VEH-001").Outcome);
        Assert.Throws<InvalidOperationException>(() => service.DepartVehicle("VEH-001"));
    }

    [Fact]
    public void Viaje_DestinoAisladoYSeleccionVacia()
    {
        LogisticsService service = new();
        Register(service, "H", PuntoH);

        Assert.Equal(TripOutcome.OnlyUnreachableOrders, service.LoadTrip("VEH-001").Outcome);
        Assert.Equal(TripOutcome.NothingSelected, service.LoadTrip("VEH-001", Array.Empty<int>()).Outcome);
    }

    [Fact]
    public void AlEntregarElUltimo_RegresaAlOrigen_YPuedeVolverACargarSinReubicar()
    {
        LogisticsService service = new();
        Order order = Register(service, "A");
        service.LoadTrip("VEH-001");
        service.DepartVehicle("VEH-001");
        Vehicle vehicle = service.Fleet[0];
        Assert.Equal(VehicleStatus.EnRuta, vehicle.Status);
        Assert.Throws<InvalidOperationException>(() => service.SetVehicleRepair("VEH-001", true));

        service.ConfirmDelivery(order.OrderId);

        Assert.Equal(VehicleStatus.Disponible, vehicle.Status);
        Assert.Equal(Norte, vehicle.CurrentNodeId);
        Register(service, "A2");
        Assert.Equal(TripOutcome.Loaded, service.LoadTrip("VEH-001").Outcome);
    }

    [Theory]
    [InlineData("VEH-001", Norte, PuntoA)]
    [InlineData("VEH-002", Sur, PuntoC)]
    public void TrasLaUltimaEntrega_QuedaDisponibleEnSuCentroDeOrigen(string vehicleId, int origin, int destination)
    {
        LogisticsService service = new();
        Order order = Register(service, "A", destination, origin: origin);
        service.LoadTrip(vehicleId);
        service.DepartVehicle(vehicleId);
        Vehicle vehicle = service.Fleet.FindById(vehicleId)!;

        service.ConfirmDelivery(order.OrderId);

        Assert.Equal(origin, vehicle.CurrentNodeId);
        Assert.Equal(VehicleStatus.Disponible, vehicle.Status);
        Assert.Null(vehicle.ActiveRoute);
    }

    [Theory]
    [InlineData("VEH-001", Norte, PuntoA)]
    [InlineData("VEH-002", Sur, PuntoC)]
    public void DeshacerLaUltimaEntrega_RestauraPosicionYRuta(string vehicleId, int origin, int destination)
    {
        LogisticsService service = new();
        Order order = Register(service, "A", destination, origin: origin);
        service.LoadTrip(vehicleId);
        service.DepartVehicle(vehicleId);
        Vehicle vehicle = service.Fleet.FindById(vehicleId)!;
        DeliveryRoute route = vehicle.ActiveRoute!;
        int before = vehicle.CurrentNodeId;
        service.ConfirmDelivery(order.OrderId);

        service.UndoLastAction();

        Assert.Equal(before, vehicle.CurrentNodeId);
        Assert.Equal(VehicleStatus.EnRuta, vehicle.Status);
        Assert.Same(route, vehicle.ActiveRoute);
        Assert.Equal(OrderStatus.InTransit, order.Status);
    }

    [Fact]
    public void TrasElRegreso_ReubicarSigueFuncionandoYSePuedeDeshacer()
    {
        LogisticsService service = new();
        Order order = Register(service, "A");
        service.LoadTrip("VEH-001");
        service.DepartVehicle("VEH-001");
        service.ConfirmDelivery(order.OrderId);
        Vehicle vehicle = service.Fleet[0];

        service.RelocateVehicle("VEH-001", Sur);
        Assert.Equal(Sur, vehicle.CurrentNodeId);

        service.UndoLastAction();   // reubicación
        Assert.Equal(Norte, vehicle.CurrentNodeId);
        service.UndoLastAction();   // entrega
        Assert.Equal(VehicleStatus.EnRuta, vehicle.Status);
        Assert.NotNull(vehicle.ActiveRoute);
    }

    [Fact]
    public void Deshacer_AsignacionSalidaYEntrega()
    {
        LogisticsService service = new();
        Order order = Register(service, "A");
        service.LoadTrip("VEH-001");
        service.DepartVehicle("VEH-001");
        service.ConfirmDelivery(order.OrderId);
        Vehicle vehicle = service.Fleet[0];

        service.UndoLastAction();
        Assert.Equal(VehicleStatus.EnRuta, vehicle.Status);
        Assert.Equal(Norte, vehicle.CurrentNodeId);
        service.UndoLastAction();
        Assert.Equal(VehicleStatus.Disponible, vehicle.Status);
        Assert.Equal(OrderStatus.Assigned, order.Status);
        service.UndoLastAction();
        Assert.Equal(OrderStatus.Pending, order.Status);
        Assert.Equal(1, service.QueuedOrderCount);
    }

    [Fact]
    public void Reubicar_SinCaminoOEnReparacion_Lanza()
    {
        LogisticsService service = new();
        service.SetVehicleRepair("VEH-001", true);
        Assert.Throws<InvalidOperationException>(() => service.RelocateVehicle("VEH-001", Sur));
        Assert.Equal(TripOutcome.VehicleNotAvailable, service.LoadTrip("VEH-001").Outcome);

        service.CloseRoad(Norte, Sur);
        service.CloseRoad(Sur, 5);
        Assert.Throws<InvalidOperationException>(() => service.RelocateVehicle("VEH-003", Sur));
    }

    [Fact]
    public void LoteMixto_CambiaSoloLoPosibleYSeDeshaceCompleto()
    {
        LogisticsService service = new();
        Order a = Register(service, "A");
        Order b = Register(service, "B");
        Order c = Register(service, "C");
        service.CancelOrder(c.OrderId);
        int depth = service.AuditStackDepth;

        BatchResult result = service.CancelOrders(new[] { a.OrderId, b.OrderId, c.OrderId });

        Assert.Equal(2, result.Changed.Length);
        Assert.Equal(1, result.SkippedCount);
        Assert.Contains("Cancelado", result.SkippedReason);
        Assert.Equal(depth + 1, service.AuditStackDepth);
        service.UndoLastAction();
        Assert.Equal(OrderStatus.Pending, a.Status);
        Assert.Equal(OrderStatus.Pending, b.Status);
        Assert.Equal(OrderStatus.Cancelled, c.Status);
        Assert.Equal(2, service.QueuedOrderCount);
    }

    [Fact]
    public void Lote_SeleccionVaciaONadaPosible_NoApilaNada()
    {
        LogisticsService service = new();
        Order a = Register(service, "A");
        int depth = service.AuditStackDepth;

        Assert.Empty(service.ConfirmDeliveries(Array.Empty<int>()).Changed);
        Assert.Equal(1, service.ConfirmDeliveries(new[] { a.OrderId }).SkippedCount);
        Assert.Equal(depth, service.AuditStackDepth);
    }

    [Fact]
    public void LoteDeEntregas_DeshacerDevuelveElVehiculoARuta()
    {
        LogisticsService service = new();
        Order a = Register(service, "A1");
        Order b = Register(service, "A2");
        service.LoadTrip("VEH-001");
        service.DepartVehicle("VEH-001");

        service.ConfirmDeliveries(new[] { a.OrderId, b.OrderId });
        Assert.Equal(VehicleStatus.Disponible, service.Fleet[0].Status);
        service.UndoLastAction();

        Assert.Equal(VehicleStatus.EnRuta, service.Fleet[0].Status);
        Assert.Equal(OrderStatus.InTransit, a.Status);
        Assert.Equal(OrderStatus.InTransit, b.Status);
    }

    [Fact]
    public void Arista_AltaConectaElNodoAislado_YBajaLoVuelveAAislar()
    {
        LogisticsService service = new();

        service.AddRoad(PuntoC, PuntoH, 3, bidirectional: true);
        Assert.True(service.GetReachability(Norte)[PuntoH]);
        service.RemoveRoad(PuntoH, PuntoC);

        Assert.False(service.GetReachability(Norte)[PuntoH]);
        Assert.Null(service.LogisticsGraph.GetAdjacencyHead(PuntoH));
    }

    [Theory]
    [InlineData(0, 0, 5)]
    [InlineData(0, 99, 5)]
    [InlineData(0, 10, 0)]
    [InlineData(0, 10, -1)]
    [InlineData(0, 10, double.NaN)]
    public void Arista_DatosInvalidos_Lanza(int from, int to, double weight) =>
        Assert.Throws<ArgumentException>(() => new LogisticsService().AddRoad(from, to, weight, true));

    [Fact]
    public void Arista_Duplicada_AbiertaOCerrada_Lanza()
    {
        LogisticsService service = new();
        Assert.Throws<InvalidOperationException>(() => service.AddRoad(1, 0, 5, true));
        service.CloseRoad(0, 1);
        Assert.Throws<InvalidOperationException>(() => service.AddRoad(0, 1, 5, true));
        Assert.Throws<InvalidOperationException>(() => service.RemoveRoad(0, PuntoH));
    }

    [Fact]
    public void Arista_DeUnaRutaActiva_NoSeElimina()
    {
        LogisticsService service = new();
        Register(service, "A");
        service.LoadTrip("VEH-001");
        service.DepartVehicle("VEH-001");

        Assert.Throws<InvalidOperationException>(() => service.RemoveRoad(Norte, 1));
        service.RemoveRoad(Norte, Sur);
    }
}
