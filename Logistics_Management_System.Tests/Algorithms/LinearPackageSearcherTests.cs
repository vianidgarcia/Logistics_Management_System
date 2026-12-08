using Logistics_Management_System.Algorithms;
using Logistics_Management_System.Domain.Entities;
using static Logistics_Management_System.Tests.TestData;

namespace Logistics_Management_System.Tests.Algorithms;

public class LinearPackageSearcherTests
{
    private readonly LinearPackageSearcher _searcher = new();

    [Fact]
    public void FindPackage_ArregloVacio_DevuelveNull()
    {
        Assert.Null(_searcher.FindPackage(new Package[0], 0, "X"));
    }

    [Fact]
    public void FindPackage_EncuentraPrimeraYUltimaPosicion()
    {
        Package[] packages = { Pkg("A"), Pkg("B"), Pkg("C") };

        Assert.Same(packages[0], _searcher.FindPackage(packages, 3, "A"));
        Assert.Same(packages[2], _searcher.FindPackage(packages, 3, "C"));
    }

    [Fact]
    public void FindPackage_GuiaInexistente_DevuelveNull()
    {
        Package[] packages = { Pkg("A"), Pkg("B") };

        Assert.Null(_searcher.FindPackage(packages, 2, "Z"));
    }

    [Fact]
    public void FindPackage_SoloBuscaDentroDeCount()
    {
        Package[] packages = { Pkg("A"), Pkg("B"), Pkg("C") };

        Assert.Null(_searcher.FindPackage(packages, 2, "C"));
    }

    [Fact]
    public void FindOrderByTrackingNumber_SinPedidos_DevuelveNull()
    {
        Assert.Null(_searcher.FindOrderByTrackingNumber(new Order[0], 0, "X"));
    }

    [Fact]
    public void FindOrderByTrackingNumber_DevuelveElPedidoQueContieneLaGuia()
    {
        Order first  = OrderWith(1, Pkg("A1"), Pkg("A2"));
        Order second = OrderWith(2, Pkg("B1"), Pkg("B2"), Pkg("B3"));
        Order[] orders = { first, second };

        Assert.Same(first,  _searcher.FindOrderByTrackingNumber(orders, 2, "A2"));
        Assert.Same(second, _searcher.FindOrderByTrackingNumber(orders, 2, "B3"));
    }

    [Fact]
    public void FindOrderByTrackingNumber_GuiaInexistente_DevuelveNull()
    {
        Order[] orders = { OrderWith(1, Pkg("A1")) };

        Assert.Null(_searcher.FindOrderByTrackingNumber(orders, 1, "Z9"));
    }
}
