using Logistics_Management_System.Domain.Entities;
using Logistics_Management_System.Domain.Enums;
using static Logistics_Management_System.Tests.TestData;

namespace Logistics_Management_System.Tests.Domain;

public class OrderStatusTests
{
    [Theory]
    [InlineData(OrderStatus.Pending,   OrderStatus.Assigned)]
    [InlineData(OrderStatus.Pending,   OrderStatus.Cancelled)]
    [InlineData(OrderStatus.Assigned,  OrderStatus.InTransit)]
    [InlineData(OrderStatus.Assigned,  OrderStatus.Cancelled)]
    [InlineData(OrderStatus.InTransit, OrderStatus.Delivered)]
    public void TransicionValida_CambiaElEstado(OrderStatus from, OrderStatus to)
    {
        Order order = OrderIn(from);

        order.ChangeStatus(to);

        Assert.Equal(to, order.Status);
        Assert.True(OrderStatusRules.IsValidTransition(from, to));
    }

    [Theory]
    [InlineData(OrderStatus.Pending,   OrderStatus.Delivered)]
    [InlineData(OrderStatus.Pending,   OrderStatus.InTransit)]
    [InlineData(OrderStatus.Pending,   OrderStatus.Pending)]
    [InlineData(OrderStatus.Assigned,  OrderStatus.Pending)]
    [InlineData(OrderStatus.Assigned,  OrderStatus.Delivered)]
    [InlineData(OrderStatus.InTransit, OrderStatus.Cancelled)]
    [InlineData(OrderStatus.InTransit, OrderStatus.Assigned)]
    [InlineData(OrderStatus.Delivered, OrderStatus.Cancelled)]
    [InlineData(OrderStatus.Delivered, OrderStatus.InTransit)]
    [InlineData(OrderStatus.Cancelled, OrderStatus.Pending)]
    [InlineData(OrderStatus.Cancelled, OrderStatus.Assigned)]
    public void TransicionInvalida_LanzaYNoCambiaElEstado(OrderStatus from, OrderStatus to)
    {
        Order order = OrderIn(from);

        InvalidOperationException ex = Assert.Throws<InvalidOperationException>(() => order.ChangeStatus(to));

        Assert.Equal(from, order.Status);
        Assert.Contains($"#{order.OrderId}", ex.Message);
        Assert.False(OrderStatusRules.IsValidTransition(from, to));
    }

    [Fact]
    public void RestoreStatus_NoValida_RegresaAUnEstadoAnterior()
    {
        Order order = OrderIn(OrderStatus.Assigned);

        order.RestoreStatus(OrderStatus.Pending);

        Assert.Equal(OrderStatus.Pending, order.Status);
    }

    [Fact]
    public void AssignedVehicle_SeFijaAlCargarYSeLimpiaAlDescargar()
    {
        Vehicle vehicle = new("V", "P", 100, 5);
        Order a = OrderWith(1, Pkg("A")), b = OrderWith(2, Pkg("B"));
        vehicle.TryLoadOrder(a);
        vehicle.TryLoadOrder(b);

        Assert.Same(vehicle, a.AssignedVehicle);

        vehicle.Unload(a);
        vehicle.UnloadLastOrder();

        Assert.Null(a.AssignedVehicle);
        Assert.Null(b.AssignedVehicle);
    }

    /// <summary>Lleva un pedido nuevo al estado pedido por la ruta válida del ciclo de vida.</summary>
    private static Order OrderIn(OrderStatus target)
    {
        Order order = OrderWith(1, Pkg("A"));
        switch (target)
        {
            case OrderStatus.Assigned:  order.ChangeStatus(OrderStatus.Assigned); break;
            case OrderStatus.InTransit: order.ChangeStatus(OrderStatus.Assigned); order.ChangeStatus(OrderStatus.InTransit); break;
            case OrderStatus.Delivered: order.ChangeStatus(OrderStatus.Assigned); order.ChangeStatus(OrderStatus.InTransit); order.ChangeStatus(OrderStatus.Delivered); break;
            case OrderStatus.Cancelled: order.ChangeStatus(OrderStatus.Cancelled); break;
        }
        return order;
    }
}
