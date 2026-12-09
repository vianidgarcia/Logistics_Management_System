using Logistics_Management_System.Domain.Entities;
using Logistics_Management_System.Domain.Enums;
using Logistics_Management_System.Services;

namespace Logistics_Management_System.Tests.Integration;

public class FleetSituationTests
{
    private static Order Register(LogisticsService service, string tracking, double weightKg = 1.0) =>
        service.RegisterOrder("Cliente Prueba", "Calle 1", 3, tracking, "Paquete", weightKg, ShipmentPriority.Standard);

    [Fact]
    public void FlotaNueva_TodosEnElDepositoConTodaSuCapacidadLibre()
    {
        LogisticsService service = DispatchHelpers.NewService();

        VehicleSituation[] fleet = service.GetFleetSituation();

        Assert.Equal(service.Fleet.Count, fleet.Length);
        for (int i = 0; i < fleet.Length; i++)
        {
            Assert.False(fleet[i].OnRoute);
            Assert.Equal(service.Fleet[i].MaxWeightKg, fleet[i].FreeKg);
            Assert.Equal(service.Fleet[i].MaxOrderCount, fleet[i].FreeSlots);
            Assert.Equal(0, fleet[i].DeliveriesLeft);
        }
    }

    [Fact]
    public void VehiculoCargado_ReduceSuPesoYCupoLibres()
    {
        LogisticsService service = DispatchHelpers.NewService();
        Register(service, "A", 20);
        Vehicle v = service.AssignNextOrder().Vehicle!;

        VehicleSituation s = Array.Find(service.GetFleetSituation(), x => x.VehicleId == v.VehicleId)!;

        Assert.Equal(v.MaxWeightKg - 20, s.FreeKg, 3);
        Assert.Equal(v.MaxOrderCount - 1, s.FreeSlots);
        Assert.Equal(1, s.AssignedCount);
    }

    [Fact]
    public void VehiculoEnRuta_ReportaLasEntregasQueLeFaltan_YSeVaBajandoAlEntregar()
    {
        LogisticsService service = DispatchHelpers.NewService();
        Order a = Register(service, "A"), b = Register(service, "B");
        Vehicle v = service.AssignNextOrder().Vehicle!;
        service.AssignNextOrder();
        service.DepartVehicle(v.VehicleId);

        VehicleSituation s = Array.Find(service.GetFleetSituation(), x => x.VehicleId == v.VehicleId)!;
        Assert.True(s.OnRoute);
        Assert.Equal(2, s.DeliveriesLeft);

        service.ConfirmDelivery(a.OrderId);
        s = Array.Find(service.GetFleetSituation(), x => x.VehicleId == v.VehicleId)!;
        Assert.Equal(1, s.DeliveriesLeft);
        Assert.Equal(OrderStatus.InTransit, b.Status);
    }

    [Fact]
    public void PesoMinimoPendiente_SinPendientes_EsNull()
    {
        Assert.Null(DispatchHelpers.NewService().GetLightestPendingWeightKg());
    }

    [Fact]
    public void PesoMinimoPendiente_DevuelveElMasLigero_IgnorandoCanceladosYAsignados()
    {
        LogisticsService service = DispatchHelpers.NewService();
        Register(service, "PESADO", 600);
        Order light = Register(service, "LIGERO", 3);
        Order cancelled = Register(service, "CANCELADO", 0.5);
        service.CancelOrder(cancelled.OrderId);
        Assert.Equal(3, service.GetLightestPendingWeightKg());

        service.AssignNextOrder();   // asigna LIGERO (el pesado no cabe)
        Assert.Equal(OrderStatus.Assigned, light.Status);
        Assert.Equal(600, service.GetLightestPendingWeightKg());
    }

    [Fact]
    public void VehiculoListoParaSalida_ConAsignadosYNingunPendienteLeCabe()
    {
        LogisticsService service = DispatchHelpers.NewService();
        Register(service, "A", 10);
        Vehicle v = service.AssignNextOrder().Vehicle!;
        Register(service, "ENORME", 501);   // no cabe en ningún vehículo

        Assert.Same(v, service.GetVehicleReadyToDepart());
    }

    [Fact]
    public void VehiculoListoParaSalida_SiAunLeCabeUnPendiente_EsNull()
    {
        LogisticsService service = DispatchHelpers.NewService();
        Register(service, "A", 10);
        service.AssignNextOrder();
        Register(service, "B", 1);

        Assert.Null(service.GetVehicleReadyToDepart());
    }

    [Fact]
    public void VehiculoListoParaSalida_SinAsignadosOEnRuta_EsNull()
    {
        LogisticsService service = DispatchHelpers.NewService();
        Register(service, "ENORME", 501);
        Assert.Null(service.GetVehicleReadyToDepart());   // nadie tiene pedidos asignados

        Register(service, "A", 10);
        Vehicle v = service.AssignNextOrder().Vehicle!;
        service.DepartVehicle(v.VehicleId);
        Assert.Null(service.GetVehicleReadyToDepart());   // el único con carga ya va en ruta
    }
}
