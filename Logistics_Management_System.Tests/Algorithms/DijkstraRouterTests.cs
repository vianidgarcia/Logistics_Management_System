using Logistics_Management_System.Algorithms;
using Logistics_Management_System.DataStructures;
using static Logistics_Management_System.Algorithms.DijkstraRouter;
using static Logistics_Management_System.Algorithms.RecursivePathReconstructor;
using static Logistics_Management_System.Tests.TestData;

namespace Logistics_Management_System.Tests.Algorithms;

public class DijkstraRouterTests
{
    private readonly WeightedGraph _graph = SampleGraph();

    [Fact]
    public void DistanciaAlOrigen_EsCeroYSinPredecesor()
    {
        DijkstraResult result = new DijkstraRouter(_graph).ComputeShortestPaths(0);

        Assert.Equal(0, result.Distances[0]);
        Assert.Equal(-1, result.Predecessors[0]);
        Assert.Equal(0, result.Source);
    }

    [Fact]
    public void RedDeEjemplo_CalculaDistanciasMinimas()
    {
        DijkstraResult result = new DijkstraRouter(_graph).ComputeShortestPaths(0);

        Assert.Equal(10, result.Distances[1]);
        Assert.Equal(20, result.Distances[2]);
        Assert.Equal(15, result.Distances[3]);
        Assert.Equal(25, result.Distances[4]);
        Assert.Equal(31, result.Distances[5]);
    }

    [Fact]
    public void NodoInalcanzable_DistanciaInfinitaYPredecesorMenosUno()
    {
        DijkstraResult result = new DijkstraRouter(_graph).ComputeShortestPaths(5);

        Assert.Equal(double.MaxValue, result.Distances[0]);
        Assert.Equal(-1, result.Predecessors[0]);
    }

    [Fact]
    public void ReconstructPath_DevuelveSecuenciaDeLaRutaOptima()
    {
        DijkstraResult result = new DijkstraRouter(_graph).ComputeShortestPaths(0);

        RouteResult route = new RecursivePathReconstructor(_graph).ReconstructPath(result, 5);

        Assert.True(route.HasRoute);
        Assert.Equal(new[] { 0, 1, 4, 5 }, route.Path);
        Assert.Equal(31, route.TotalDistance);
    }

    [Fact]
    public void ReconstructPath_MismoOrigenYDestino_RutaDeUnNodo()
    {
        DijkstraResult result = new DijkstraRouter(_graph).ComputeShortestPaths(2);

        RouteResult route = new RecursivePathReconstructor(_graph).ReconstructPath(result, 2);

        Assert.True(route.HasRoute);
        Assert.Equal(new[] { 2 }, route.Path);
        Assert.Equal(0, route.TotalDistance);
    }

    [Fact]
    public void ReconstructPath_SinRuta_DevuelveRutaVacia()
    {
        DijkstraResult result = new DijkstraRouter(_graph).ComputeShortestPaths(5);

        RouteResult route = new RecursivePathReconstructor(_graph).ReconstructPath(result, 0);

        Assert.False(route.HasRoute);
        Assert.Empty(route.Path);
    }

    [Fact]
    public void BuildRouteDescription_MuestraNombresDeLosNodos()
    {
        DijkstraResult result = new DijkstraRouter(_graph).ComputeShortestPaths(0);

        string description = new RecursivePathReconstructor(_graph).BuildRouteDescription(result, 5);

        Assert.Equal("Centro Norte → Almacén Este → Punto B → Almacén Oeste", description);
    }

    [Fact]
    public void BuildRouteDescription_SinRuta_DevuelveMensaje()
    {
        DijkstraResult result = new DijkstraRouter(_graph).ComputeShortestPaths(5);

        string description = new RecursivePathReconstructor(_graph).BuildRouteDescription(result, 0);

        Assert.Equal("Sin ruta disponible entre los nodos seleccionados.", description);
    }
}
