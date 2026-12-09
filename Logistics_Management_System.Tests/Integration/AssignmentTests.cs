using Logistics_Management_System.Domain.Entities;
using Logistics_Management_System.Domain.Enums;
using Logistics_Management_System.Services;

namespace Logistics_Management_System.Tests.Integration;

public class AssignmentTests
{
    private static Order Register(LogisticsService service, string tracking,
                                  ShipmentPriority priority = ShipmentPriority.Standard,
                                  double weightKg = 1.0) =>
        service.RegisterOrder("Cliente Prueba", "Calle 1", 3,
                              tracking, "Paquete de prueba", weightKg, priority);

    [Fact]
    public void PedidoQueNoCabeEnNingunVehiculo_PermanecePendienteYEnLaCola()
    {
        LogisticsService service = DispatchHelpers.NewService();
        Order heavy = Register(service, "PESADO", weightKg: 600);

        AssignmentResult result = service.AssignNextOrder();

        Assert.Equal(AssignmentOutcome.NothingFits, result.Outcome);
        Assert.Equal(1, result.SkippedCount);
        Assert.Equal(OrderStatus.Pending, heavy.Status);
        Assert.Null(heavy.AssignedVehicle);
        Assert.Equal(1, service.QueuedOrderCount);
        Assert.Equal(1, service.AuditStackDepth);   // solo el registro: no hubo asignación
    }

    [Fact]
    public void PrimeroDeLaColaNoCabe_SeAsignaElSiguienteQueSi_YElOtroConservaSuLugar()
    {
        LogisticsService service = DispatchHelpers.NewService();
        Order heavyExpress = Register(service, "PESADO", ShipmentPriority.Express, 600);
        Order light1 = Register(service, "LIGERO-1", weightKg: 2);
        Order light2 = Register(service, "LIGERO-2", weightKg: 2);

        AssignmentResult result = service.AssignNextOrder();

        Assert.True(result.Success);
        Assert.Same(light1, result.Order);                    // el pesado (Express) no cupo; sigue el siguiente
        Assert.Equal(1, result.SkippedCount);
        Assert.Equal(OrderStatus.Pending, heavyExpress.Status);
        Assert.Equal(2, service.QueuedOrderCount);

        // El pesado sigue en la cola con su lugar (Express): cada intento lo revisa primero y lo reencola
        Assert.Same(light2, service.AssignNextOrder().Order);
        AssignmentResult last = service.AssignNextOrder();
        Assert.Equal(AssignmentOutcome.NothingFits, last.Outcome);
        Assert.Equal(1, service.QueuedOrderCount);
        Assert.Equal(OrderStatus.Pending, heavyExpress.Status);
    }

    [Fact]
    public void MejorAjuste_ElPedidoVaAlVehiculoMasAjustadoQueLoAcepta()
    {
        LogisticsService service = DispatchHelpers.NewService();
        Register(service, "MEDIANO", weightKg: 140);   // cabe en los tres; el más ajustado es VEH-003 (150 kg)
        Register(service, "GRANDE", weightKg: 200);    // solo cabe en VEH-001 y VEH-002; gana VEH-002 (300 kg)
        Register(service, "ENORME", weightKg: 400);    // solo cabe en VEH-001

        Assert.Equal("VEH-003", service.AssignNextOrder().Vehicle!.VehicleId);
        Assert.Equal("VEH-002", service.AssignNextOrder().Vehicle!.VehicleId);
        Assert.Equal("VEH-001", service.AssignNextOrder().Vehicle!.VehicleId);
    }

    [Fact]
    public void Undo_Asignacion_DejaElPedidoEnSuPosicionOriginalDeLaCola()
    {
        LogisticsService service = DispatchHelpers.NewService();
        Order first  = Register(service, "A-1");
        Order second = Register(service, "A-2");
        Order third  = Register(service, "A-3");

        Assert.Same(first, service.AssignNextOrder().Order);
        service.UndoLastAction();                           // first regresa a Pending con su secuencia original

        Assert.Equal(OrderStatus.Pending, first.Status);
        Assert.Equal(3, service.QueuedOrderCount);
        Assert.Same(first,  service.AssignNextOrder().Order);   // sigue siendo el primero, no se fue al final
        Assert.Same(second, service.AssignNextOrder().Order);
        Assert.Same(third,  service.AssignNextOrder().Order);
    }

    [Fact]
    public void ColaFifo_EntrePedidosDeLaMismaPrioridad()
    {
        LogisticsService service = DispatchHelpers.NewService();
        Order[] orders = new Order[5];
        for (int i = 0; i < orders.Length; i++)
            orders[i] = Register(service, $"E-{i}", ShipmentPriority.Express);

        for (int i = 0; i < orders.Length; i++)
            Assert.Same(orders[i], service.AssignNextOrder().Order);
    }

    [Fact]
    public void FlotaSinCupo_LaAsignacionNoVaciaLaCola()
    {
        LogisticsService service = DispatchHelpers.NewService();
        for (int i = 0; i < 100; i++) Register(service, $"G-{i:D3}");
        for (int i = 0; i < 95; i++) service.AssignNextOrder();

        AssignmentResult result = service.AssignNextOrder();

        Assert.Equal(AssignmentOutcome.NothingFits, result.Outcome);
        Assert.Equal(5, service.QueuedOrderCount);
    }
}
