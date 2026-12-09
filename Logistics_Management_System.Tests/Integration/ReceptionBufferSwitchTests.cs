using Logistics_Management_System.DataStructures;
using Logistics_Management_System.Domain.Entities;
using Logistics_Management_System.Domain.Enums;
using Logistics_Management_System.Services;

namespace Logistics_Management_System.Tests.Integration;

/// <summary>Cambio del buffer de recepción entre la cola circular y la cola enlazada, y tiempo estimado de ruta.</summary>
public class ReceptionBufferSwitchTests
{
    private static Order Register(LogisticsService service, string tracking,
                                  ShipmentPriority priority = ShipmentPriority.Standard) =>
        service.RegisterOrder("Cliente Prueba", "Calle 1", 3, tracking, "Paquete", 1.0, priority);

    private static int[] Ids(Order[] orders)
    {
        int[] ids = new int[orders.Length];
        for (int i = 0; i < ids.Length; i++) ids[i] = orders[i].OrderId;
        return ids;
    }

    [Fact]
    public void PorOmision_ElBufferEsEstaticoDe64()
    {
        LogisticsService service = DispatchHelpers.NewService();

        Assert.Equal(ReceptionBufferKind.Static, service.ReceptionKind);
        Assert.Equal(64, service.ReceptionBufferCapacity);
        Assert.Equal(ReceptionBufferKind.Dynamic, new LogisticsService(new LinkedQueueBuffer<Order>()).ReceptionKind);
    }

    [Fact]
    public void EstaticoADinamico_MigraLosPedidosEnOrdenFifo()
    {
        LogisticsService service = DispatchHelpers.NewService();
        for (int i = 1; i <= 5; i++) Register(service, $"M-{i}");

        BufferSwitchResult result = service.SwitchReceptionBuffer(ReceptionBufferKind.Dynamic);

        Assert.True(result.Success);
        Assert.Equal(5, result.Moved);
        Assert.Equal(ReceptionBufferKind.Dynamic, service.ReceptionKind);
        Assert.Equal(int.MaxValue, service.ReceptionBufferCapacity);
        Assert.Equal(new[] { 1, 2, 3, 4, 5 }, Ids(service.GetReceptionSnapshot()));
        Assert.Equal(5, service.QueuedOrderCount);
    }

    [Fact]
    public void DinamicoAEstatico_ConCabida_MigraYConservaElOrden()
    {
        LogisticsService service = new(new LinkedQueueBuffer<Order>());
        for (int i = 1; i <= 64; i++) Register(service, $"N-{i:D2}");

        BufferSwitchResult result = service.SwitchReceptionBuffer(ReceptionBufferKind.Static);

        Assert.True(result.Success);
        Assert.Equal(64, result.Moved);
        Assert.Equal(64, service.ReceptionBufferCapacity);
        Assert.Equal(64, service.ReceptionBufferCount);
        Assert.Equal(1, service.GetReceptionSnapshot()[0].OrderId);
        Assert.Equal(64, service.GetReceptionSnapshot()[63].OrderId);
    }

    [Fact]
    public void DinamicoAEstatico_SiNoCaben_SeRechazaYTodoQuedaIgual()
    {
        LogisticsService service = new(new LinkedQueueBuffer<Order>());
        for (int i = 1; i <= 70; i++) Register(service, $"B-{i:D2}");

        BufferSwitchResult result = service.SwitchReceptionBuffer(ReceptionBufferKind.Static);

        Assert.False(result.Success);
        Assert.Equal(0, result.Moved);
        Assert.Contains("70", result.Message);
        Assert.Contains("64", result.Message);
        Assert.Equal(ReceptionBufferKind.Dynamic, service.ReceptionKind);
        Assert.Equal(70, service.ReceptionBufferCount);
        Assert.Equal(1, service.GetReceptionSnapshot()[0].OrderId);
    }

    [Fact]
    public void MismoBuffer_NoHaceNada()
    {
        LogisticsService service = DispatchHelpers.NewService();
        Register(service, "Z-1");

        BufferSwitchResult result = service.SwitchReceptionBuffer(ReceptionBufferKind.Static);

        Assert.True(result.Success);
        Assert.Equal(0, result.Moved);
        Assert.Equal(1, service.ReceptionBufferCount);
    }

    [Fact]
    public void LosCanceladosDelBufferNoSeMigran_YLaCuentaDeLaColaSigueCuadrando()
    {
        LogisticsService service = DispatchHelpers.NewService();
        Order a = Register(service, "C-1");
        Order b = Register(service, "C-2");
        Order c = Register(service, "C-3");
        service.CancelOrder(b.OrderId);
        Assert.Equal(2, service.QueuedOrderCount);

        BufferSwitchResult result = service.SwitchReceptionBuffer(ReceptionBufferKind.Dynamic);

        Assert.Equal(2, result.Moved);
        Assert.Equal(2, service.ReceptionBufferCount);
        Assert.Equal(2, service.QueuedOrderCount);
        Assert.Same(a, service.AssignNextOrder().Order);
        Assert.Same(c, service.AssignNextOrder().Order);
        Assert.Equal(AssignmentOutcome.NoPendingOrders, service.AssignNextOrder().Outcome);
    }

    [Fact]
    public void DeshacerLaCancelacionDeUnPedidoQueNoSeMigro_LoDevuelveALaCola()
    {
        LogisticsService service = DispatchHelpers.NewService();
        Register(service, "D-1");
        Order b = Register(service, "D-2");
        service.CancelOrder(b.OrderId);
        service.SwitchReceptionBuffer(ReceptionBufferKind.Dynamic);   // D-2 se descarta del buffer

        service.UndoLastAction();                                      // revierte la cancelación

        Assert.Equal(2, service.QueuedOrderCount);
        Assert.Equal(OrderStatus.Pending, b.Status);
        service.AssignNextOrder();
        Assert.Same(b, service.AssignNextOrder().Order);
    }

    [Fact]
    public void ElServicioSigueFuncionandoTrasElCambio()
    {
        LogisticsService service = DispatchHelpers.NewService();
        Register(service, "F-1");
        service.SwitchReceptionBuffer(ReceptionBufferKind.Dynamic);
        Order second = Register(service, "F-2", ShipmentPriority.Express);

        Assert.Same(second, service.AssignNextOrder().Order);   // el Express del buffer nuevo sale primero
        Assert.Equal(1, service.QueuedOrderCount);
    }

    [Fact]
    public void MemoriaEstimada_EstaticoReservaTodo_DinamicoPagaPorPedido()
    {
        LogisticsService service = DispatchHelpers.NewService();
        for (int i = 1; i <= 3; i++) Register(service, $"E-{i}");

        long staticBytes = service.EstimateReceptionMemoryBytes(ReceptionBufferKind.Static);
        long dynamicBytes = service.EstimateReceptionMemoryBytes(ReceptionBufferKind.Dynamic);

        LinkedQueueBuffer<Order> sample = new();
        for (int i = 0; i < 3; i++) sample.Enqueue(service.GetReceptionSnapshot()[i]);
        // Hay un buffer por centro de distribución
        Assert.Equal(2 * new CircularArrayBuffer<Order>(64).EstimatedMemoryBytes, staticBytes);
        Assert.Equal(sample.EstimatedMemoryBytes + new LinkedQueueBuffer<Order>().EstimatedMemoryBytes, dynamicBytes);
        Assert.True(dynamicBytes < staticBytes);                         // con 3 pedidos el enlazado ocupa menos
        Assert.Equal(service.ReceptionBufferMemoryBytes, staticBytes);   // y el del tipo en uso coincide con el real
    }

    // ── Tiempo estimado de la hoja de ruta ───────────────────────────────────

    [Theory]
    [InlineData(0, 0)]
    [InlineData(31, 47)]     // 46.5 min, redondeado hacia arriba
    [InlineData(40, 60)]
    [InlineData(15, 23)]     // 22.5 min
    public void EstimateTravelMinutes_ALaVelocidadConstante(double km, int minutes)
    {
        Assert.Equal(40, DispatchHelpers.NewService().AverageSpeedKmh);
        Assert.Equal(minutes, DispatchHelpers.NewService().EstimateTravelMinutes(km));
    }

    [Fact]
    public void HojaDeRuta_IncluyeDistanciaTotalYTiempoEstimado()
    {
        LogisticsService service = DispatchHelpers.NewService();
        Register(service, "R-1");
        service.AssignNextOrder();
        DepartureResult result = service.DepartVehicle("VEH-003");

        string sheet = service.BuildRouteSheet(result.Route);

        Assert.Contains("Distancia total: 15 km · Tiempo estimado: 23 min", sheet);
    }
}
