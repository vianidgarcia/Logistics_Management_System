using Logistics_Management_System.Domain.Entities;
using Logistics_Management_System.Domain.Enums;
using Logistics_Management_System.Services;
using static Logistics_Management_System.Tests.TestData;

namespace Logistics_Management_System.Tests.Integration;

public class DeliveryTests
{
    private static Order Register(LogisticsService service, string tracking,
                                  ShipmentPriority priority = ShipmentPriority.Standard,
                                  double weightKg = 1.0, int destination = 3) =>
        service.RegisterOrder("Cliente Prueba", "Calle 1", destination,
                              tracking, "Paquete de prueba", weightKg, priority);

    /// <summary>Flujo real: asigna el siguiente pedido y saca a ruta el vehículo que lo recibió.</summary>
    private static Order AssignAndDepart(LogisticsService service)
    {
        AssignmentResult assignment = service.AssignNextOrder();
        service.DepartVehicle(assignment.Vehicle!.VehicleId);
        return assignment.Order!;
    }

    // ── Vehicle.Unload ───────────────────────────────────────────────────────

    [Fact]
    public void Vehicle_Unload_QuitaUnPedidoDelMedioYCompactaLaCarga()
    {
        Vehicle vehicle = new("V", "P", 100, 10);
        Order a = OrderWith(1, Pkg("A", 1)), b = OrderWith(2, Pkg("B", 2)), c = OrderWith(3, Pkg("C", 3));
        vehicle.TryLoadOrder(a); vehicle.TryLoadOrder(b); vehicle.TryLoadOrder(c);

        Assert.True(vehicle.Unload(b));

        Assert.Equal(2, vehicle.AssignedOrderCount);
        Assert.Same(a, vehicle.AssignedOrders[0]);
        Assert.Same(c, vehicle.AssignedOrders[1]);
        Assert.Null(vehicle.AssignedOrders[2]);
        Assert.Equal(4.0, vehicle.CurrentWeightKg());
    }

    [Fact]
    public void Vehicle_Unload_PedidoQueNoEstaCargado_DevuelveFalse()
    {
        Vehicle vehicle = new("V", "P", 100, 10);
        vehicle.TryLoadOrder(OrderWith(1, Pkg("A")));

        Assert.False(vehicle.Unload(OrderWith(2, Pkg("B"))));
        Assert.Equal(1, vehicle.AssignedOrderCount);
    }

    // ── ConfirmDelivery ──────────────────────────────────────────────────────

    [Fact]
    public void ConfirmDelivery_PedidoEnRuta_QuedaEntregadoYLiberaElVehiculo()
    {
        LogisticsService service = DispatchHelpers.NewService();
        Order order = Register(service, "G-1", weightKg: 40);
        Vehicle vehicle = AssignAndDepart(service).AssignedVehicle!;
        Assert.Equal(40, vehicle.CurrentWeightKg());
        Assert.Equal(OrderStatus.InTransit, order.Status);

        Order delivered = service.ConfirmDelivery(order.OrderId);

        Assert.Same(order, delivered);
        Assert.Equal(OrderStatus.Delivered, order.Status);
        Assert.Null(order.AssignedVehicle);
        Assert.Equal(0, vehicle.AssignedOrderCount);
        Assert.Equal(0, vehicle.CurrentWeightKg());
        Assert.Null(vehicle.ActiveRoute);   // era su último pedido en ruta
    }

    [Fact]
    public void ConfirmDelivery_PedidoPendiente_Lanza()
    {
        LogisticsService service = DispatchHelpers.NewService();
        Order order = Register(service, "G-1");

        Assert.Throws<InvalidOperationException>(() => service.ConfirmDelivery(order.OrderId));
        Assert.Equal(OrderStatus.Pending, order.Status);
    }

    [Fact]
    public void ConfirmDelivery_PedidoAsignadoPeroElCamionNoHaSalido_Lanza()
    {
        LogisticsService service = DispatchHelpers.NewService();
        Order order = Register(service, "G-1");
        Vehicle vehicle = service.AssignNextOrder().Vehicle!;

        InvalidOperationException ex = Assert.Throws<InvalidOperationException>(() => service.ConfirmDelivery(order.OrderId));

        Assert.Contains("no va en ruta", ex.Message);
        Assert.Equal(OrderStatus.Assigned, order.Status);
        Assert.Same(vehicle, order.AssignedVehicle);
        Assert.Equal(1, vehicle.AssignedOrderCount);
    }

    [Fact]
    public void ConfirmDelivery_PedidoInexistente_Lanza()
    {
        LogisticsService service = DispatchHelpers.NewService();

        Assert.Throws<KeyNotFoundException>(() => service.ConfirmDelivery(99));
    }

    [Fact]
    public void ConfirmDelivery_DosVeces_LaSegundaLanza()
    {
        LogisticsService service = DispatchHelpers.NewService();
        Order order = Register(service, "G-1");
        AssignAndDepart(service);
        service.ConfirmDelivery(order.OrderId);

        Assert.Throws<InvalidOperationException>(() => service.ConfirmDelivery(order.OrderId));
    }

    [Fact]
    public void ConfirmDelivery_PedidoCancelado_Lanza()
    {
        LogisticsService service = DispatchHelpers.NewService();
        Order order = Register(service, "G-1");
        service.UndoLastAction();   // cancela el registro

        Assert.Throws<KeyNotFoundException>(() => service.ConfirmDelivery(order.OrderId));
    }

    [Fact]
    public void ConfirmDelivery_ElegidoEntreVarios_SoloBajaEseDelVehiculoYLaRutaSigueActiva()
    {
        LogisticsService service = DispatchHelpers.NewService();
        Order first  = Register(service, "G-1", ShipmentPriority.Express);
        Order second = Register(service, "G-2");
        Order third  = Register(service, "G-3");
        service.AssignNextOrder();
        service.AssignNextOrder();
        Vehicle vehicle = service.AssignNextOrder().Vehicle!;
        service.DepartVehicle(vehicle.VehicleId);

        service.ConfirmDelivery(second.OrderId);

        Assert.Equal(2, vehicle.AssignedOrderCount);
        Assert.Same(first, vehicle.AssignedOrders[0]);
        Assert.Same(third, vehicle.AssignedOrders[1]);
        Assert.NotNull(vehicle.ActiveRoute);            // aún le quedan pedidos en ruta

        service.ConfirmDelivery(first.OrderId);
        Assert.NotNull(vehicle.ActiveRoute);
        service.ConfirmDelivery(third.OrderId);
        Assert.Null(vehicle.ActiveRoute);               // entregó el último: vuelve al depósito
    }

    [Fact]
    public void ConfirmDelivery_VehiculoQueVuelveAlDeposito_VuelveARecibirCarga()
    {
        LogisticsService service = DispatchHelpers.NewService();
        Order first = Register(service, "G-1");
        Vehicle vehicle = AssignAndDepart(service).AssignedVehicle!;
        service.ConfirmDelivery(first.OrderId);
        service.RelocateVehicle(vehicle.VehicleId, 0);   // quedó en el punto de entrega
        Register(service, "G-2");

        Assert.Same(vehicle, service.AssignNextOrder().Vehicle);
    }

    [Fact]
    public void ConfirmDelivery_PedidoSinSalirYPedidoEnRutaEnElMismoVehiculo_SoloSeEntregaElQueSalio()
    {
        LogisticsService service = DispatchHelpers.NewService();
        service.CloseRoad(1, 4);   // el camino a B pasa por A
        Order stranded  = Register(service, "G-2", destination: 4);   // Punto B, que queda sin camino
        Order toDeliver = Register(service, "G-1", destination: 3);
        service.AssignNextOrder();
        Vehicle vehicle = service.AssignNextOrder().Vehicle!;
        DepartureTests.IsolatePuntoB(service);
        service.DepartVehicle(vehicle.VehicleId);

        Assert.Throws<InvalidOperationException>(() => service.ConfirmDelivery(stranded.OrderId));
        service.ConfirmDelivery(toDeliver.OrderId);

        Assert.Equal(OrderStatus.Pending, stranded.Status);   // volvió a la cola
        Assert.Null(vehicle.ActiveRoute);                // ya no queda nada en ruta
        Assert.Equal(0, vehicle.AssignedOrderCount);
    }

    // ── Undo ─────────────────────────────────────────────────────────────────

    [Fact]
    public void Undo_Entrega_RegresaElPedidoAEnRutaAlMismoVehiculoYRestauraLaRuta()
    {
        LogisticsService service = DispatchHelpers.NewService();
        Order order = Register(service, "G-1", weightKg: 30);
        Vehicle vehicle = AssignAndDepart(service).AssignedVehicle!;
        DeliveryRoute route = vehicle.ActiveRoute!;
        service.ConfirmDelivery(order.OrderId);
        Assert.Null(vehicle.ActiveRoute);

        AuditRecord? undone = service.UndoLastAction();

        Assert.Equal(AuditAction.OrderDelivered, undone!.Action);
        Assert.Equal(OrderStatus.InTransit, order.Status);
        Assert.Same(vehicle, order.AssignedVehicle);
        Assert.Equal(1, vehicle.AssignedOrderCount);
        Assert.Equal(30, vehicle.CurrentWeightKg());
        Assert.Same(route, vehicle.ActiveRoute);
    }

    [Fact]
    public void Undo_EntregaYLuegoSalidaYAsignacion_NoBajaElPedidoEquivocado()
    {
        LogisticsService service = DispatchHelpers.NewService();
        Order a = Register(service, "G-A", ShipmentPriority.Express);
        Order b = Register(service, "G-B");
        service.AssignNextOrder();                          // a
        Vehicle vehicle = service.AssignNextOrder().Vehicle!;   // b, mismo vehículo
        service.DepartVehicle(vehicle.VehicleId);
        service.ConfirmDelivery(a.OrderId);
        service.UndoLastAction();                           // a regresa a la carga, ahora al final: [b, a]
        Assert.Same(b, vehicle.AssignedOrders[0]);

        service.UndoLastAction();                           // deshace la salida
        service.UndoLastAction();                           // deshace la asignación de b

        Assert.Equal(1, vehicle.AssignedOrderCount);
        Assert.Same(a, vehicle.AssignedOrders[0]);
        Assert.Equal(OrderStatus.Assigned, a.Status);
        Assert.Equal(OrderStatus.Pending, b.Status);
        Assert.Null(vehicle.ActiveRoute);
    }

    [Fact]
    public void Undo_Secuencia_RegistroAsignacionSalidaEntrega_RegresaAlEstadoInicial()
    {
        LogisticsService service = DispatchHelpers.NewService();
        Order order = Register(service, "G-1");
        AssignAndDepart(service);
        service.ConfirmDelivery(order.OrderId);

        for (int i = 0; i < 4; i++)
            Assert.NotNull(service.UndoLastAction());

        Assert.Equal(0, service.AuditStackDepth);
        Assert.Equal(0, service.Fleet.TotalAssignedOrders());
        Assert.Equal(0, service.IndexedPackageCount);
        Assert.Equal(0, service.QueuedOrderCount);
        Assert.Null(service.UndoLastAction());
    }

    // ── Búsqueda por número de pedido ────────────────────────────────────────

    [Fact]
    public void FindOrderById_EncuentraCualquierPedidoYDevuelveNullSiNoExiste()
    {
        LogisticsService service = DispatchHelpers.NewService();
        Order[] orders = new Order[40];
        for (int i = 0; i < orders.Length; i++)
            orders[i] = Register(service, $"G-{i:D3}");

        foreach (Order o in orders)
            Assert.Same(o, service.FindOrderById(o.OrderId));

        Assert.Null(service.FindOrderById(0));
        Assert.Null(service.FindOrderById(41));
        Assert.Null(DispatchHelpers.NewService().FindOrderById(1));
    }
}
