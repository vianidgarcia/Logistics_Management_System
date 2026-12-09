using Logistics_Management_System.Benchmarks;
using Logistics_Management_System.Algorithms;
using Logistics_Management_System.Domain.Entities;
using Logistics_Management_System.Domain.Enums;
using Logistics_Management_System.Services;
using static Logistics_Management_System.Tests.TestData;

namespace Logistics_Management_System.Tests.Algorithms;

public class OrderQuickSorterTests
{
    private readonly OrderQuickSorter _sorter = new();

    private static Order[] WithWeights(params double[] weights)
    {
        Order[] orders = new Order[weights.Length];
        for (int i = 0; i < weights.Length; i++)
            orders[i] = OrderWith(i + 1, Pkg($"G{i}", weights[i]));
        return orders;
    }

    [Fact]
    public void Sort_PorPesoAscendente_OrdenaCorrectamente()
    {
        Order[] orders = WithWeights(5, 1, 9, 3, 7);

        _sorter.Sort(orders, orders.Length, OrderSortCriteria.TotalWeight, descending: false);

        for (int i = 1; i < orders.Length; i++)
            Assert.True(orders[i - 1].TotalWeightKg() <= orders[i].TotalWeightKg());
    }

    [Fact]
    public void Sort_PorPesoDescendente_OrdenaCorrectamente()
    {
        Order[] orders = WithWeights(5, 1, 9, 3, 7);

        _sorter.Sort(orders, orders.Length, OrderSortCriteria.TotalWeight, descending: true);

        for (int i = 1; i < orders.Length; i++)
            Assert.True(orders[i - 1].TotalWeightKg() >= orders[i].TotalWeightKg());
    }

    [Fact]
    public void Sort_ConEmpates_DesempataPorNumeroDePedido()
    {
        Order[] orders = WithWeights(2, 2, 2, 2);
        (orders[0], orders[3]) = (orders[3], orders[0]);

        _sorter.Sort(orders, orders.Length, OrderSortCriteria.TotalWeight, descending: true);

        for (int i = 0; i < orders.Length; i++)
            Assert.Equal(i + 1, orders[i].OrderId);
    }

    [Fact]
    public void Sort_SoloOrdenaLasPrimerasCountPosiciones()
    {
        Order[] orders = new Order[4];
        orders[0] = OrderWith(1, Pkg("A", 9));
        orders[1] = OrderWith(2, Pkg("B", 1));

        _sorter.Sort(orders, 2, OrderSortCriteria.TotalWeight, descending: false);

        Assert.Equal(2, orders[0].OrderId);
        Assert.Equal(1, orders[1].OrderId);
        Assert.Null(orders[2]);
    }

    [Fact]
    public void Sort_ArregloVacioOUnElemento_NoLanzaExcepcion()
    {
        _sorter.Sort(new Order[0], 0, OrderSortCriteria.OrderId, false);
        _sorter.Sort(WithWeights(1), 1, OrderSortCriteria.OrderId, false);
    }

    [Fact]
    public void Sort_ArregloNulo_LanzaArgumentNullException() =>
        Assert.Throws<ArgumentNullException>(() => _sorter.Sort(null!, 0, OrderSortCriteria.OrderId, false));

    [Fact]
    public void Sort_CountFueraDeRango_LanzaArgumentOutOfRangeException() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => _sorter.Sort(WithWeights(1), 5, OrderSortCriteria.OrderId, false));

    [Fact]
    public void Sort_GranVolumenAleatorio_QuedaOrdenado()
    {
        Package[] generated = new RandomPackageGenerator().Generate(5_000);
        double[] weights = new double[generated.Length];
        for (int i = 0; i < weights.Length; i++) weights[i] = generated[i].WeightKg;
        Order[] orders = WithWeights(weights);

        _sorter.Sort(orders, orders.Length, OrderSortCriteria.TotalWeight, false);

        for (int i = 1; i < orders.Length; i++)
            Assert.True(orders[i - 1].TotalWeightKg() <= orders[i].TotalWeightKg());
    }
}

public class OrderFilterTests
{
    private static LogisticsService ServiceWithOrders()
    {
        LogisticsService s = new();
        s.RegisterOrder("Ana", "", 3, "G1", "", 3, ShipmentPriority.Standard);
        s.RegisterOrder("Luis", "", 3, "G2", "", 8, ShipmentPriority.Express);
        s.RegisterOrder("Carla", "", 3, "G3", "", 1, ShipmentPriority.Standard);
        s.AssignNextOrder(); // asigna el Express (Luis)
        return s;
    }

    [Fact]
    public void Apply_SinFiltros_DevuelveTodos()
    {
        var (orders, count) = ServiceWithOrders().GetOrdersView(null, null, OrderSortCriteria.OrderId, false);
        Assert.Equal(3, count);
        Assert.Equal(1, orders[0].OrderId);
    }

    [Fact]
    public void Apply_PorEstado_DevuelveSoloCoincidencias()
    {
        var (orders, count) = ServiceWithOrders().GetOrdersView(OrderStatus.Assigned, null, OrderSortCriteria.OrderId, false);
        Assert.Equal(1, count);
        Assert.Equal("Luis", orders[0].Customer.FullName);
    }

    [Fact]
    public void Apply_PorPrioridadYEstado_CombinaFiltros()
    {
        var (_, count) = ServiceWithOrders().GetOrdersView(OrderStatus.Pending, ShipmentPriority.Standard, OrderSortCriteria.OrderId, false);
        Assert.Equal(2, count);
        var (_, none) = ServiceWithOrders().GetOrdersView(OrderStatus.Pending, ShipmentPriority.Express, OrderSortCriteria.OrderId, false);
        Assert.Equal(0, none);
    }

    [Fact]
    public void GetOrdersView_NoAlteraElOrdenOriginal()
    {
        LogisticsService s = ServiceWithOrders();
        s.GetOrdersView(null, null, OrderSortCriteria.CustomerName, true);

        var (orders, count) = s.GetAllOrders();
        for (int i = 0; i < count; i++)
            Assert.Equal(i + 1, orders[i].OrderId);
    }

    [Fact]
    public void Apply_CountFueraDeRango_LanzaArgumentOutOfRangeException() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => OrderFilter.Apply(new Order[2], 5, null, null, out _));
}
