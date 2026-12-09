using Logistics_Management_System.Domain.Entities;
using Logistics_Management_System.Domain.Enums;
using Logistics_Management_System.Services;

namespace Logistics_Management_System.Tests.Integration;

public class AllVehiclesOnRouteTests
{
    private static Order Register(LogisticsService service, string tracking, double weightKg = 1.0) =>
        service.RegisterOrder("Cliente Prueba", "Calle 1", 3, tracking, "Paquete", weightKg, ShipmentPriority.Standard);

    /// <summary>Llena la flota con pedidos de 1 kg y da salida a todos los vehículos.</summary>
    private static LogisticsService FleetAllOnRoute()
    {
        LogisticsService service = DispatchHelpers.NewService();
        for (int i = 0; i < 95; i++) Register(service, $"G-{i:D3}");
        while (service.AssignNextOrder().Success) { }
        for (int i = 0; i < service.Fleet.Count; i++)
            if (service.Fleet[i].AssignedOrderCount > 0) service.DepartVehicle(service.Fleet[i].VehicleId);
        return service;
    }

    [Fact]
    public void TodosLosVehiculosEnRuta_DevuelveAllVehiclesOnRoute()
    {
        LogisticsService service = FleetAllOnRoute();
        Order waiting = Register(service, "ESPERA");

        AssignmentResult result = service.AssignNextOrder();

        Assert.Equal(AssignmentOutcome.AllVehiclesOnRoute, result.Outcome);
        Assert.True(service.AllVehiclesOnRoute);
        Assert.True(service.DeliveriesToFreeFirstVehicle > 0);
        Assert.Equal(OrderStatus.Pending, waiting.Status);
        Assert.Equal(1, service.QueuedOrderCount);   // conserva su lugar
    }

    [Fact]
    public void VehiculosEnElDepositoPeroNingunPedidoCabe_DevuelveNothingFits()
    {
        LogisticsService service = DispatchHelpers.NewService();
        Register(service, "ENORME", 501);

        AssignmentResult result = service.AssignNextOrder();

        Assert.Equal(AssignmentOutcome.NothingFits, result.Outcome);
        Assert.False(service.AllVehiclesOnRoute);
        Assert.Equal(1, result.SkippedCount);
    }

    [Fact]
    public void FlotaLlenaPeroEnElDeposito_EsNothingFitsYNoAllVehiclesOnRoute()
    {
        LogisticsService service = DispatchHelpers.NewService();
        for (int i = 0; i < 95; i++) Register(service, $"G-{i:D3}");
        while (service.AssignNextOrder().Success) { }
        Register(service, "EXTRA");

        AssignmentResult result = service.AssignNextOrder();

        Assert.Equal(AssignmentOutcome.NothingFits, result.Outcome);
        Assert.Equal(1, result.SkippedCount);
    }

    [Fact]
    public void AlEntregarTodosLosPedidosDeUnVehiculo_VuelveAEstarDisponible()
    {
        LogisticsService service = FleetAllOnRoute();
        Register(service, "ESPERA", 1);
        Vehicle first = service.Fleet[0];
        int before = service.DeliveriesToFreeFirstVehicle;
        Assert.True(before > 0);

        var (orders, count) = service.GetAllOrders();
        for (int i = 0; i < count; i++)
            if (orders[i].AssignedVehicle == first && orders[i].Status == OrderStatus.InTransit)
                service.ConfirmDelivery(orders[i].OrderId);

        Assert.Null(first.ActiveRoute);
        Assert.False(service.AllVehiclesOnRoute);
        Assert.NotEqual(AssignmentOutcome.AllVehiclesOnRoute, service.AssignNextOrder().Outcome);
    }
}
