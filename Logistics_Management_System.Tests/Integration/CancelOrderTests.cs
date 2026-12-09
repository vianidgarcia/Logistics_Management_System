using Logistics_Management_System.Domain.Entities;
using Logistics_Management_System.Domain.Enums;
using Logistics_Management_System.Services;

namespace Logistics_Management_System.Tests.Integration;

public class CancelOrderTests
{
    private static Order Register(LogisticsService service, string tracking,
                                  ShipmentPriority priority = ShipmentPriority.Standard) =>
        service.RegisterOrder("Cliente Prueba", "Calle 1", 3, tracking, "Paquete de prueba", 1.0, priority);

    // ── Estados permitidos ───────────────────────────────────────────────────

    [Fact]
    public void Cancelar_PedidoPendiente_QuedaCanceladoYSaleDeLaCola()
    {
        LogisticsService service = DispatchHelpers.NewService();
        Order order = Register(service, "G-1");
        Order other = Register(service, "G-2");

        Order cancelled = service.CancelOrder(order.OrderId);

        Assert.Same(order, cancelled);
        Assert.Equal(OrderStatus.Cancelled, order.Status);
        Assert.Equal(1, service.QueuedOrderCount);
        Assert.Equal(AuditAction.OrderCancelled, service.GetAuditSnapshot()[0].Action);
        Assert.Same(other, service.AssignNextOrder().Order);                 // el cancelado se descarta
        Assert.Equal(AssignmentOutcome.NoPendingOrders, service.AssignNextOrder().Outcome);
        Assert.Equal(0, service.QueuedOrderCount);
    }

    [Fact]
    public void Cancelar_PedidoAsignado_SeDescargaDelVehiculo()
    {
        LogisticsService service = DispatchHelpers.NewService();
        Order order = Register(service, "G-1");
        Vehicle vehicle = service.AssignNextOrder().Vehicle!;

        service.CancelOrder(order.OrderId);

        Assert.Equal(OrderStatus.Cancelled, order.Status);
        Assert.Equal(0, vehicle.AssignedOrderCount);
        Assert.Equal(0, vehicle.CurrentWeightKg());
        Assert.Null(order.AssignedVehicle);
        Assert.Equal(0, service.QueuedOrderCount);
    }

    // ── Estados prohibidos ───────────────────────────────────────────────────

    [Fact]
    public void Cancelar_PedidoEnRuta_Lanza()
    {
        LogisticsService service = DispatchHelpers.NewService();
        Order order = Register(service, "G-1");
        Vehicle vehicle = service.AssignNextOrder().Vehicle!;
        service.DepartVehicle(vehicle.VehicleId);

        InvalidOperationException ex = Assert.Throws<InvalidOperationException>(() => service.CancelOrder(order.OrderId));

        Assert.Contains("en ruta", ex.Message);
        Assert.Equal(OrderStatus.InTransit, order.Status);
        Assert.Equal(1, vehicle.AssignedOrderCount);
    }

    [Fact]
    public void Cancelar_PedidoEntregado_Lanza()
    {
        LogisticsService service = DispatchHelpers.NewService();
        Order order = Register(service, "G-1");
        Vehicle vehicle = service.AssignNextOrder().Vehicle!;
        service.DepartVehicle(vehicle.VehicleId);
        service.ConfirmDelivery(order.OrderId);

        Assert.Throws<InvalidOperationException>(() => service.CancelOrder(order.OrderId));
        Assert.Equal(OrderStatus.Delivered, order.Status);
    }

    [Fact]
    public void Cancelar_PedidoYaCancelado_Lanza()
    {
        LogisticsService service = DispatchHelpers.NewService();
        Order order = Register(service, "G-1");
        service.CancelOrder(order.OrderId);

        Assert.Throws<InvalidOperationException>(() => service.CancelOrder(order.OrderId));
        Assert.Equal(0, service.QueuedOrderCount);   // el conteo no se descuenta dos veces
    }

    [Fact]
    public void Cancelar_PedidoInexistente_Lanza()
    {
        Assert.Throws<KeyNotFoundException>(() => DispatchHelpers.NewService().CancelOrder(7));
    }

    // ── Undo ─────────────────────────────────────────────────────────────────

    [Fact]
    public void Undo_CancelacionDePendienteQueSigueEnLaCola_LoRestauraEnSuLugar()
    {
        LogisticsService service = DispatchHelpers.NewService();
        Order first  = Register(service, "G-1");
        Order second = Register(service, "G-2");
        service.CancelOrder(first.OrderId);

        service.UndoLastAction();

        Assert.Equal(OrderStatus.Pending, first.Status);
        Assert.Equal(2, service.QueuedOrderCount);
        Assert.Same(first,  service.AssignNextOrder().Order);   // conserva su lugar
        Assert.Same(second, service.AssignNextOrder().Order);
        Assert.Equal(0, service.QueuedOrderCount);
    }

    [Fact]
    public void Undo_CancelacionDePendienteQueYaSeDescartoDeLaCola_LoReencolaEnSuLugar()
    {
        LogisticsService service = DispatchHelpers.NewService();
        Order first  = Register(service, "G-1");
        Order second = Register(service, "G-2");
        service.CancelOrder(first.OrderId);
        service.AssignNextOrder();                               // descarta el cancelado y asigna el segundo
        service.UndoLastAction();                                // deshace la asignación
        Assert.Equal(1, service.QueuedOrderCount);

        service.UndoLastAction();                                // deshace la cancelación

        Assert.Equal(2, service.QueuedOrderCount);
        Assert.Same(first,  service.AssignNextOrder().Order);
        Assert.Same(second, service.AssignNextOrder().Order);
    }

    [Fact]
    public void Undo_CancelacionDeAsignado_LoVuelveACargarEnElMismoVehiculo()
    {
        LogisticsService service = DispatchHelpers.NewService();
        Order order = Register(service, "G-1");
        Vehicle vehicle = service.AssignNextOrder().Vehicle!;
        service.CancelOrder(order.OrderId);

        service.UndoLastAction();

        Assert.Equal(OrderStatus.Assigned, order.Status);
        Assert.Same(vehicle, order.AssignedVehicle);
        Assert.Equal(1, vehicle.AssignedOrderCount);
        Assert.Equal(1.0, vehicle.CurrentWeightKg());
        Assert.Equal(0, service.QueuedOrderCount);
    }

    [Fact]
    public void Undo_CancelacionYLuegoRegistro_QuedaTodoEnCero()
    {
        LogisticsService service = DispatchHelpers.NewService();
        Order order = Register(service, "G-1");
        service.CancelOrder(order.OrderId);

        service.UndoLastAction();   // cancelación
        service.UndoLastAction();   // registro

        Assert.Equal(OrderStatus.Cancelled, order.Status);
        Assert.Equal(0, service.QueuedOrderCount);
        Assert.Equal(0, service.AuditStackDepth);
        Assert.Equal(0, service.GetAllOrders().Count);
        Assert.Equal(AssignmentOutcome.NoPendingOrders, service.AssignNextOrder().Outcome);
    }

    [Fact]
    public void Conteos_TrasCancelarYRevertirVariosPedidos_SonCoherentes()
    {
        LogisticsService service = DispatchHelpers.NewService();
        Order[] orders = new Order[6];
        for (int i = 0; i < orders.Length; i++)
            orders[i] = Register(service, $"G-{i}", i % 2 == 0 ? ShipmentPriority.Express : ShipmentPriority.Standard);
        Vehicle vehicle = service.AssignNextOrder().Vehicle!;   // asigna el pedido 0

        service.CancelOrder(orders[0].OrderId);                  // asignado
        service.CancelOrder(orders[3].OrderId);                  // pendiente
        service.CancelOrder(orders[4].OrderId);                  // pendiente
        Assert.Equal(3, service.QueuedOrderCount);
        Assert.Equal(0, vehicle.AssignedOrderCount);

        service.UndoLastAction();
        service.UndoLastAction();
        service.UndoLastAction();

        Assert.Equal(5, service.QueuedOrderCount);
        Assert.Equal(1, vehicle.AssignedOrderCount);
        Assert.Equal(OrderStatus.Assigned, orders[0].Status);
    }
}
