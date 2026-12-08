using Logistics_Management_System.Domain.Entities;
using Logistics_Management_System.Domain.Enums;
using static Logistics_Management_System.Tests.TestData;

namespace Logistics_Management_System.Tests.Domain;

public class DomainEntitiesTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void Package_PesoCeroONegativo_LanzaArgumentException(double weightKg)
    {
        Assert.Throws<ArgumentException>(() => Pkg("X", weightKg));
    }

    [Fact]
    public void Order_Nuevo_EstaPendienteConPrioridadStandard()
    {
        Order order = new(1, Client());

        Assert.Equal(OrderStatus.Pending, order.Status);
        Assert.Equal(ShipmentPriority.Standard, order.Priority);
        Assert.Equal(0, order.PackageCount);
    }

    [Fact]
    public void Order_AddPackage_SuperaCapacidadInicial_CreceArreglo()
    {
        Order order = OrderWith(1, Pkg("A"), Pkg("B"), Pkg("C"), Pkg("D"), Pkg("E"));

        Assert.Equal(5, order.PackageCount);
        Assert.Equal("E", order.Packages[4].TrackingNumber);
    }

    [Fact]
    public void Order_AddPackageExpress_ElPedidoPasaAExpress()
    {
        Order order = OrderWith(1,
            Pkg("A", priority: ShipmentPriority.Standard),
            Pkg("B", priority: ShipmentPriority.Express));

        Assert.Equal(ShipmentPriority.Express, order.Priority);
    }

    [Fact]
    public void Order_TotalWeightKg_SumaTodosLosPaquetes()
    {
        Order order = OrderWith(1, Pkg("A", 1.5), Pkg("B", 2.5), Pkg("C", 6));

        Assert.Equal(10, order.TotalWeightKg());
    }

    [Fact]
    public void Vehicle_TryLoadOrder_ExcedePeso_DevuelveFalse()
    {
        Vehicle vehicle = new("V1", "AAA-000", 10, 5);

        Assert.False(vehicle.TryLoadOrder(OrderWith(1, Pkg("A", 11))));
        Assert.Equal(0, vehicle.AssignedOrderCount);
    }

    [Fact]
    public void Vehicle_TryLoadOrder_PesoExactoAlLimite_DevuelveTrue()
    {
        Vehicle vehicle = new("V1", "AAA-000", 10, 5);

        Assert.True(vehicle.TryLoadOrder(OrderWith(1, Pkg("A", 10))));
        Assert.Equal(10, vehicle.CurrentWeightKg());
    }

    [Fact]
    public void Vehicle_TryLoadOrder_ExcedeCantidadDePedidos_DevuelveFalse()
    {
        Vehicle vehicle = new("V1", "AAA-000", 100, 1);
        vehicle.TryLoadOrder(OrderWith(1, Pkg("A")));

        Assert.False(vehicle.TryLoadOrder(OrderWith(2, Pkg("B"))));
        Assert.Equal(1, vehicle.AssignedOrderCount);
    }

    [Fact]
    public void Vehicle_UnloadLastOrder_VehiculoVacio_DevuelveNull()
    {
        Vehicle vehicle = new("V1", "AAA-000", 100, 5);

        Assert.Null(vehicle.UnloadLastOrder());
    }

    [Fact]
    public void Vehicle_UnloadLastOrder_BajaElUltimoPedidoCargado()
    {
        Vehicle vehicle = new("V1", "AAA-000", 100, 5);
        Order first  = OrderWith(1, Pkg("A", 2));
        Order second = OrderWith(2, Pkg("B", 3));
        vehicle.TryLoadOrder(first);
        vehicle.TryLoadOrder(second);

        Assert.Same(second, vehicle.UnloadLastOrder());
        Assert.Equal(1, vehicle.AssignedOrderCount);
        Assert.Equal(2, vehicle.CurrentWeightKg());
    }
}
