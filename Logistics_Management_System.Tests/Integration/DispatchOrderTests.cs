using Logistics_Management_System.Algorithms;
using Logistics_Management_System.Domain.Entities;
using Logistics_Management_System.Domain.Enums;
using Logistics_Management_System.Services;

namespace Logistics_Management_System.Tests.Integration;

/// <summary>Quién sigue en la cola (<c>PeekNextPending</c>) y el orden de salida (<c>GetDispatchOrder</c>, turnos).</summary>
public class DispatchOrderTests
{
    private static Order Register(LogisticsService service, string tracking,
                                  ShipmentPriority priority = ShipmentPriority.Standard, double weightKg = 1.0) =>
        service.RegisterOrder("Cliente Prueba", "Calle 1", 3, tracking, "Paquete de prueba", weightKg, priority);

    // ── PeekNextPending ──────────────────────────────────────────────────────

    [Fact]
    public void PeekNextPending_ColaVacia_DevuelveNull()
    {
        Assert.Null(DispatchHelpers.NewService().PeekNextPending());
    }

    [Fact]
    public void PeekNextPending_NoSacaElPedidoDeLaCola()
    {
        LogisticsService service = DispatchHelpers.NewService();
        Order first = Register(service, "P-1");
        Register(service, "P-2");

        Assert.Same(first, service.PeekNextPending());
        Assert.Same(first, service.PeekNextPending());
        Assert.Equal(2, service.QueuedOrderCount);
        Assert.Same(first, service.AssignNextOrder().Order);   // y es el que Asignar toma de verdad
    }

    [Fact]
    public void PeekNextPending_ExpressDelBufferVaAntesQueUnEstandarYaEnElHeap()
    {
        LogisticsService service = DispatchHelpers.NewService();
        Order standard = Register(service, "S-1");
        service.FlushReceptionBuffer();                      // S-1 ya está en el heap
        Order express = Register(service, "E-2", ShipmentPriority.Express);   // sigue en el buffer

        Assert.Same(express, service.PeekNextPending());
        Assert.Same(express, service.AssignNextOrder().Order);
        Assert.Same(standard, service.PeekNextPending());
    }

    [Fact]
    public void PeekNextPending_DescartaLosCanceladosDelFrente_SinPerderLaCuenta()
    {
        LogisticsService service = DispatchHelpers.NewService();
        Order first = Register(service, "C-1");
        Order second = Register(service, "C-2");
        service.FlushReceptionBuffer();
        service.CancelOrder(first.OrderId);

        Assert.Same(second, service.PeekNextPending());
        Assert.Equal(1, service.QueuedOrderCount);
        Assert.Same(second, service.AssignNextOrder().Order);
        Assert.Equal(0, service.QueuedOrderCount);
        Assert.Null(service.PeekNextPending());
    }

    [Fact]
    public void PeekNextPending_ConUndoDeCancelacionTrasDescartarlo_ElPedidoRecuperaSuLugar()
    {
        LogisticsService service = DispatchHelpers.NewService();
        Order first = Register(service, "U-1");
        Register(service, "U-2");
        service.FlushReceptionBuffer();
        service.CancelOrder(first.OrderId);
        service.PeekNextPending();                           // descarta U-1 del frente del heap

        service.UndoLastAction();                            // revierte la cancelación

        Assert.Equal(2, service.QueuedOrderCount);
        Assert.Same(first, service.PeekNextPending());
    }

    // ── GetDispatchOrder y turnos ────────────────────────────────────────────

    [Fact]
    public void GetDispatchOrder_ExpressPrimeroYFifoEntreIguales_IncluyendoElBuffer()
    {
        LogisticsService service = DispatchHelpers.NewService();
        Order s1 = Register(service, "O-1");
        Order e2 = Register(service, "O-2", ShipmentPriority.Express);
        service.FlushReceptionBuffer();
        Order s3 = Register(service, "O-3");                                   // en el buffer
        Order e4 = Register(service, "O-4", ShipmentPriority.Express);         // en el buffer

        Order[] order = service.GetDispatchOrder();

        Assert.Equal(new[] { e2, e4, s1, s3 }, order);
    }

    [Fact]
    public void GetDispatchOrder_NoModificaLaColaReal_YCoincideConLasAsignaciones()
    {
        LogisticsService service = DispatchHelpers.NewService();
        for (int i = 0; i < 12; i++)
            Register(service, $"D-{i:D2}", i % 3 == 0 ? ShipmentPriority.Express : ShipmentPriority.Standard);
        Order[] expected = service.GetDispatchOrder();

        Assert.Equal(12, service.QueuedOrderCount);          // la consulta no sacó nada
        Assert.Equal(expected, service.GetDispatchOrder());  // y es repetible

        for (int i = 0; i < expected.Length; i++)
            Assert.Same(expected[i], service.AssignNextOrder().Order);
    }

    [Fact]
    public void GetDispatchOrder_NoIncluyeCanceladosNiAsignados()
    {
        LogisticsService service = DispatchHelpers.NewService();
        Order a = Register(service, "X-1");
        Order b = Register(service, "X-2");
        Order c = Register(service, "X-3");
        service.CancelOrder(b.OrderId);
        service.AssignNextOrder();                           // a

        Assert.Equal(new[] { c }, service.GetDispatchOrder());
        Assert.Equal(OrderStatus.Assigned, a.Status);
    }

    [Fact]
    public void GetOrdersView_AsignaTurnosAPendientes_YCeroALosDemas()
    {
        LogisticsService service = DispatchHelpers.NewService();
        Order a = Register(service, "T-1");
        Order b = Register(service, "T-2", ShipmentPriority.Express);
        Order c = Register(service, "T-3");
        service.AssignNextOrder();                           // sale b (Express)

        service.GetOrdersView(null, null, OrderSortCriteria.OrderId, false);

        Assert.Equal(1, a.DispatchTurn);
        Assert.Equal(0, b.DispatchTurn);                     // ya asignado
        Assert.Equal(2, c.DispatchTurn);
    }

    [Fact]
    public void GetOrdersView_OrdenarPorTurno_PendientesPrimeroYLosDemasAlFinal()
    {
        LogisticsService service = DispatchHelpers.NewService();
        Order a = Register(service, "R-1");
        Order b = Register(service, "R-2", ShipmentPriority.Express);
        Order c = Register(service, "R-3");
        service.AssignNextOrder();                           // b queda asignado (turno 0)

        var (asc, count) = service.GetOrdersView(null, null, OrderSortCriteria.DispatchTurn, false);
        Assert.Equal(3, count);
        Assert.Same(a, asc[0]);
        Assert.Same(c, asc[1]);
        Assert.Same(b, asc[2]);

        var (desc, _) = service.GetOrdersView(null, null, OrderSortCriteria.DispatchTurn, true);
        Assert.Same(b, desc[0]);
        Assert.Same(c, desc[1]);
        Assert.Same(a, desc[2]);
    }

    [Fact]
    public void Turno_AlDeshacerUnaAsignacion_ElPedidoRecuperaSuTurno()
    {
        LogisticsService service = DispatchHelpers.NewService();
        Order a = Register(service, "V-1");
        Register(service, "V-2");
        service.AssignNextOrder();
        service.UndoLastAction();

        service.GetOrdersView(null, null, OrderSortCriteria.OrderId, false);

        Assert.Equal(1, a.DispatchTurn);
    }
}
