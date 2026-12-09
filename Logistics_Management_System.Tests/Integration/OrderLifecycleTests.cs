using Logistics_Management_System.Domain.Entities;
using Logistics_Management_System.Domain.Enums;
using Logistics_Management_System.Services;

namespace Logistics_Management_System.Tests.Integration;

/// <summary>
/// Ciclo de vida completo de un pedido: registrar → asignar → salida del vehículo → entregar,
/// su Undo encadenado, el orden FIFO de la cola y un invariante verificado con operaciones aleatorias.
/// </summary>
public class OrderLifecycleTests
{
    private static Order Register(LogisticsService service, string tracking, int destination = 3,
                                  ShipmentPriority priority = ShipmentPriority.Standard, double weightKg = 1.0) =>
        service.RegisterOrder("Cliente Prueba", "Calle 1", destination, tracking, "Paquete de prueba", weightKg, priority);

    // ── Flujo feliz ──────────────────────────────────────────────────────────

    [Fact]
    public void FlujoFeliz_RegistrarAsignarSalirEntregar_VerificaEstadosYCargaEnCadaPaso()
    {
        LogisticsService service = DispatchHelpers.NewService();

        // 1. Registrar
        Order order = Register(service, "G-1", destination: 4, weightKg: 25);
        Assert.Equal(OrderStatus.Pending, order.Status);
        Assert.Equal(1, service.QueuedOrderCount);
        Assert.Equal(0, service.Fleet.TotalAssignedOrders());
        Assert.Null(order.AssignedVehicle);

        // 2. Asignar: carga el pedido pero todavía no sale
        AssignmentResult assignment = service.AssignNextOrder();
        Vehicle vehicle = assignment.Vehicle!;
        Assert.Equal(OrderStatus.Assigned, order.Status);
        Assert.Equal(0, service.QueuedOrderCount);
        Assert.Equal(1, vehicle.AssignedOrderCount);
        Assert.Equal(25, vehicle.CurrentWeightKg());
        Assert.Null(vehicle.ActiveRoute);
        Assert.Same(vehicle, order.AssignedVehicle);

        // 3. Salida del vehículo: pasa a ruta, sigue cargado
        DepartureResult departure = service.DepartVehicle(vehicle.VehicleId);
        Assert.Equal(OrderStatus.InTransit, order.Status);
        Assert.Equal(1, vehicle.AssignedOrderCount);
        Assert.Same(departure.Route, vehicle.ActiveRoute);
        Assert.Equal(22, departure.Route.TotalDistanceKm);   // Centro Norte → Almacén Este → Punto B

        // 4. Entregar: se descarga y el vehículo vuelve al depósito
        service.ConfirmDelivery(order.OrderId);
        Assert.Equal(OrderStatus.Delivered, order.Status);
        Assert.Equal(0, vehicle.AssignedOrderCount);
        Assert.Equal(0, vehicle.CurrentWeightKg());
        Assert.Null(vehicle.ActiveRoute);
        Assert.Null(order.AssignedVehicle);
        Assert.Equal(0, service.Fleet.TotalAssignedOrders());
        Assert.Equal(4, service.AuditStackDepth);
    }

    [Fact]
    public void UndoEncadenado_DelFlujoCompleto_EnOrdenInverso_DejaElSistemaVacio()
    {
        LogisticsService service = DispatchHelpers.NewService();
        Order order = Register(service, "G-1", destination: 6, weightKg: 10);
        Vehicle vehicle = service.AssignNextOrder().Vehicle!;
        service.DepartVehicle(vehicle.VehicleId);
        service.ConfirmDelivery(order.OrderId);

        // Entrega → Salida → Asignación → Registro, cada Undo deja el estado del paso anterior
        Assert.Equal(AuditAction.OrderDelivered, service.UndoLastAction()!.Action);
        Assert.Equal(OrderStatus.InTransit, order.Status);
        Assert.NotNull(vehicle.ActiveRoute);

        Assert.Equal(AuditAction.VehicleDeparted, service.UndoLastAction()!.Action);
        Assert.Equal(OrderStatus.Assigned, order.Status);
        Assert.Null(vehicle.ActiveRoute);

        Assert.Equal(AuditAction.OrderAssigned, service.UndoLastAction()!.Action);
        Assert.Equal(OrderStatus.Pending, order.Status);
        Assert.Equal(0, vehicle.AssignedOrderCount);
        Assert.Equal(1, service.QueuedOrderCount);

        Assert.Equal(AuditAction.OrderRegistered, service.UndoLastAction()!.Action);

        Assert.Null(service.UndoLastAction());
        Assert.Equal(0, service.AuditStackDepth);
        Assert.Equal(0, service.QueuedOrderCount);
        Assert.Equal(0, service.IndexedPackageCount);
        Assert.Equal(0, service.GetAllOrders().Count);
        Assert.Equal(0, service.Fleet.TotalAssignedOrders());
        for (int i = 0; i < service.Fleet.Count; i++)
            Assert.Null(service.Fleet[i].ActiveRoute);
    }

    [Fact]
    public void UndoEncadenado_DeVariosPedidosYCancelaciones_DejaElSistemaVacio()
    {
        LogisticsService service = DispatchHelpers.NewService();
        Order a = Register(service, "G-A", 3, ShipmentPriority.Express);
        Order b = Register(service, "G-B", 4);
        Order c = Register(service, "G-C", 6);
        Vehicle vehicle = service.AssignNextOrder().Vehicle!;   // a
        service.AssignNextOrder();                              // b
        service.DepartVehicle(vehicle.VehicleId);
        service.ConfirmDelivery(a.OrderId);
        service.CancelOrder(c.OrderId);
        int actions = service.AuditStackDepth;

        for (int i = 0; i < actions; i++)
            Assert.NotNull(service.UndoLastAction());

        Assert.Null(service.UndoLastAction());
        Assert.Equal(0, service.QueuedOrderCount);
        Assert.Equal(0, service.Fleet.TotalAssignedOrders());
        Assert.Equal(0, service.GetAllOrders().Count);
        Assert.Equal(0, service.IndexedPackageCount);
        Assert.Null(vehicle.ActiveRoute);
    }

    // ── Orden de la cola ─────────────────────────────────────────────────────

    [Fact]
    public void Fifo_EntrePedidosExpress()
    {
        LogisticsService service = DispatchHelpers.NewService();
        Order[] orders = new Order[6];
        for (int i = 0; i < orders.Length; i++)
            orders[i] = Register(service, $"E-{i}", priority: ShipmentPriority.Express);

        for (int i = 0; i < orders.Length; i++)
            Assert.Same(orders[i], service.AssignNextOrder().Order);
    }

    [Fact]
    public void Fifo_EntrePedidosEstandar()
    {
        LogisticsService service = DispatchHelpers.NewService();
        Order[] orders = new Order[6];
        for (int i = 0; i < orders.Length; i++)
            orders[i] = Register(service, $"S-{i}");

        for (int i = 0; i < orders.Length; i++)
            Assert.Same(orders[i], service.AssignNextOrder().Order);
    }

    [Fact]
    public void ExpressSaleAntesQueEstandar_YCadaGrupoEnOrdenDeLlegada()
    {
        LogisticsService service = DispatchHelpers.NewService();
        Order s1 = Register(service, "S-1");
        Order e1 = Register(service, "E-1", priority: ShipmentPriority.Express);
        Order s2 = Register(service, "S-2");
        Order e2 = Register(service, "E-2", priority: ShipmentPriority.Express);
        Order e3 = Register(service, "E-3", priority: ShipmentPriority.Express);
        Order s3 = Register(service, "S-3");

        Order[] expected = { e1, e2, e3, s1, s2, s3 };
        foreach (Order order in expected)
            Assert.Same(order, service.AssignNextOrder().Order);
    }

    [Fact]
    public void Fifo_SeConservaAunConElBufferDeRecepcionLlenoYVariasAsignaciones()
    {
        LogisticsService service = DispatchHelpers.NewService();
        int total = DispatchHelpers.NewService().DefaultReceptionCapacity + 40;   // fuerza el vaciado del buffer a la cola
        Order[] orders = new Order[total];
        for (int i = 0; i < total; i++)
            orders[i] = Register(service, $"E-{i:D3}", priority: ShipmentPriority.Express);

        for (int i = 0; i < 95; i++)   // lo que cabe en la flota de ejemplo
            Assert.Same(orders[i], service.AssignNextOrder().Order);
    }

    // ── Invariante con operaciones aleatorias ────────────────────────────────

    /// <summary>
    /// Secuencias aleatorias (semilla fija) de operaciones válidas e inválidas. Después de cada una:
    /// ningún pedido en ruta ni entregado queda sin vehículo coherente, las cargas respetan los límites
    /// y los conteos de la cola coinciden con los pedidos pendientes.
    /// </summary>
    [Theory]
    [InlineData(20260101)]
    [InlineData(7)]
    [InlineData(123456789)]
    public void Propiedad_NingunCaminoDejaUnPedidoEnRutaOEntregadoSinVehiculoCoherente(int seed)
    {
        Random random = new(seed);
        LogisticsService service = DispatchHelpers.NewService();
        int[] destinations = { 3, 4, 6, 7, 8, 9, 10 };   // incluye el inalcanzable
        int tracking = 0, departures = 0, deliveries = 0, cancellations = 0, undos = 0;

        for (int step = 0; step < 1500; step++)
        {
            try
            {
                switch (random.Next(10))
                {
                    case 0:
                    case 1:
                        Register(service, $"P-{tracking++:D5}", destinations[random.Next(destinations.Length)],
                                 random.Next(3) == 0 ? ShipmentPriority.Express : ShipmentPriority.Standard,
                                 random.Next(1, 4) == 1 ? random.Next(100, 520) : random.Next(1, 20));
                        break;
                    case 2:
                    case 3:
                        service.AssignNextOrder();
                        break;
                    case 4:
                        service.DepartVehicle(service.Fleet[random.Next(service.Fleet.Count)].VehicleId);
                        departures++;
                        break;
                    case 5:
                        service.ConfirmDelivery(random.Next(1, tracking + 3));   // a veces un id que no existe
                        deliveries++;
                        break;
                    case 6:
                        service.CancelOrder(random.Next(1, tracking + 3));
                        cancellations++;
                        break;
                    case 7:
                    case 8:
                        if (service.UndoLastAction() is not null) undos++;
                        break;
                    default:
                        int from = random.Next(service.LogisticsGraph.VertexCount);
                        int to = random.Next(service.LogisticsGraph.VertexCount);
                        if (random.Next(2) == 0) service.CloseRoad(from, to);
                        else service.ReopenRoad(from, to);
                        break;
                }
            }
            catch (Exception ex) when (ex is InvalidOperationException or KeyNotFoundException or ArgumentException)
            {
                // Operación inválida en ese momento: es parte de la prueba; solo importa que el estado siga sano.
            }

            AssertInvariants(service, step);
        }

        // La secuencia ejercitó de verdad cada operación (no solo operaciones rechazadas)
        Assert.True(departures > 0 && deliveries > 0 && cancellations > 0 && undos > 0,
                    $"salidas={departures}, entregas={deliveries}, cancelaciones={cancellations}, undos={undos}");
    }

    private static void AssertInvariants(LogisticsService service, int step)
    {
        string at = $"(paso {step})";
        var (orders, count) = service.GetAllOrders();

        int pending = 0, withVehicle = 0;
        for (int i = 0; i < count; i++)
        {
            Order o = orders[i];
            switch (o.Status)
            {
                case OrderStatus.Pending:
                    pending++;
                    Assert.True(o.AssignedVehicle is null, $"Pendiente con vehículo {at}");
                    break;
                case OrderStatus.Assigned:
                    Assert.True(o.AssignedVehicle is not null, $"Asignado sin vehículo {at}");
                    break;
                case OrderStatus.InTransit:
                    Assert.True(o.AssignedVehicle is not null, $"En ruta sin vehículo {at}");
                    Assert.True(o.AssignedVehicle!.ActiveRoute is not null, $"En ruta en un vehículo sin ruta activa {at}");
                    break;
                case OrderStatus.Delivered:
                case OrderStatus.Cancelled:
                    Assert.True(o.AssignedVehicle is null, $"Entregado o cancelado aún cargado {at}");
                    break;
            }

            if (o.AssignedVehicle is not null)
            {
                withVehicle++;
                bool found = false;
                for (int k = 0; k < o.AssignedVehicle.AssignedOrderCount; k++)
                    found |= ReferenceEquals(o.AssignedVehicle.AssignedOrders[k], o);
                Assert.True(found, $"El pedido dice estar en un vehículo que no lo carga {at}");
            }
        }

        Assert.Equal(withVehicle, service.Fleet.TotalAssignedOrders());
        Assert.Equal(pending, service.QueuedOrderCount);

        for (int v = 0; v < service.Fleet.Count; v++)
        {
            Vehicle vehicle = service.Fleet[v];
            Assert.True(vehicle.AssignedOrderCount <= vehicle.MaxOrderCount, $"Cupo excedido {at}");
            Assert.True(vehicle.CurrentWeightKg() <= vehicle.MaxWeightKg + 1e-9, $"Peso excedido {at}");
            Assert.Equal(vehicle.ActiveRoute is not null, vehicle.CountByStatus(OrderStatus.InTransit) > 0);
            for (int k = vehicle.AssignedOrderCount; k < vehicle.AssignedOrders.Length; k++)
                Assert.Null(vehicle.AssignedOrders[k]);   // referencias huérfanas anuladas
        }
    }
}
