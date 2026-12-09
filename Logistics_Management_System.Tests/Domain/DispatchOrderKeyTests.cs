using Logistics_Management_System.DataStructures;
using Logistics_Management_System.Domain.Entities;
using Logistics_Management_System.Domain.Enums;
using Logistics_Management_System.Services;
using static Logistics_Management_System.Tests.TestData;

namespace Logistics_Management_System.Tests.Domain;

public class DispatchOrderKeyTests
{
    [Fact]
    public void ExpressSaleAntesYEntreIgualesElPedidoMasAntiguo()
    {
        Order standard = OrderWith(1, Pkg("A"));
        Order express = OrderWith(2, Pkg("B", priority: ShipmentPriority.Express));
        Order later = OrderWith(3, Pkg("C", priority: ShipmentPriority.Express));

        Assert.True(DispatchOrderKey.LeavesBefore(express, standard));
        Assert.True(DispatchOrderKey.LeavesBefore(express, later));
        Assert.False(DispatchOrderKey.LeavesBefore(standard, later));
    }

    [Fact]
    public void IsQueued_SigueAlPedidoPorElBufferElHeapYElVehiculo()
    {
        LogisticsService service = new();
        Order order = service.RegisterOrder("Ana", "", 3, "G1", "", 1, ShipmentPriority.Standard);
        Assert.True(order.IsQueued);

        service.FlushReceptionBuffer();
        Assert.True(order.IsQueued);

        service.AssignNextOrder();
        Assert.False(order.IsQueued);

        service.UndoLastAction();
        Assert.True(order.IsQueued);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DeshacerCancelacion_NoDuplicaElPedido_SigaOYaNoEnLaCola(bool discardedBeforeUndo)
    {
        LogisticsService service = new();
        Order order = service.RegisterOrder("Ana", "", 3, "G1", "", 1, ShipmentPriority.Standard);
        service.CancelOrder(order.OrderId);
        if (discardedBeforeUndo)
        {
            service.FlushReceptionBuffer();
            Assert.False(order.IsQueued);
        }

        service.UndoLastAction();

        Assert.True(order.IsQueued);
        Assert.Equal(1, service.QueuedOrderCount);
        Assert.Single(service.GetDispatchOrder());
    }

    [Fact]
    public void CambiarDeBuffer_DesmarcaLosCanceladosDescartados()
    {
        LogisticsService service = new();
        Order order = service.RegisterOrder("Ana", "", 3, "G1", "", 1, ShipmentPriority.Standard);
        service.CancelOrder(order.OrderId);

        service.SwitchReceptionBuffer(ReceptionBufferKind.Dynamic);
        Assert.False(order.IsQueued);

        service.UndoLastAction();
        Assert.Equal(1, service.QueuedOrderCount);
    }
}
