using Logistics_Management_System.Algorithms;
using Logistics_Management_System.DataStructures;
using Logistics_Management_System.Domain.Entities;
using Logistics_Management_System.Domain.Enums;
using static Logistics_Management_System.Tests.TestData;

namespace Logistics_Management_System.Tests.Algorithms;

public class DijkstraTraceTests
{
    [Fact]
    public void Trace_RedDeEjemplo_FijaUnVerticePorPasoEnOrdenDeDistancia()
    {
        DijkstraRouter router = new(SampleGraph());

        router.ComputeShortestPathsWithTrace(0, out var trace);

        Assert.Equal(6, trace.Length);
        int[] expectedOrder = { 0, 1, 3, 2, 4, 5 };
        double[] expectedDistance = { 0, 10, 15, 20, 25, 31 };
        for (int i = 0; i < trace.Length; i++)
        {
            Assert.Equal(i + 1, trace[i].StepNumber);
            Assert.Equal(expectedOrder[i], trace[i].Vertex);
            Assert.Equal(expectedDistance[i], trace[i].Distance);
        }
    }

    [Fact]
    public void Trace_PrimerPaso_RelajaLosVecinosDelOrigen()
    {
        DijkstraRouter router = new(SampleGraph());

        router.ComputeShortestPathsWithTrace(0, out var trace);

        Assert.Equal(2, trace[0].RelaxedVertices.Length);
        Assert.Contains(1, trace[0].RelaxedVertices);
        Assert.Contains(2, trace[0].RelaxedVertices);
        Assert.Equal(double.MaxValue, trace[0].DistancesAfter[5]);
        Assert.Equal(10, trace[0].DistancesAfter[1]);
    }

    [Fact]
    public void Trace_UltimoPaso_CoincideConElResultadoFinal()
    {
        DijkstraRouter router = new(SampleGraph());

        var result = router.ComputeShortestPathsWithTrace(0, out var trace);

        double[] last = trace[^1].DistancesAfter;
        for (int i = 0; i < last.Length; i++)
            Assert.Equal(result.Distances[i], last[i]);
    }

    [Fact]
    public void Trace_NoCambiaLosResultadosDeComputeShortestPaths()
    {
        DijkstraRouter router = new(SampleGraph());

        var plain  = router.ComputeShortestPaths(0);
        var traced = router.ComputeShortestPathsWithTrace(0, out _);

        Assert.Equal(plain.Distances, traced.Distances);
        Assert.Equal(plain.Predecessors, traced.Predecessors);
    }

    [Fact]
    public void Trace_GrafoNoConexo_SoloIncluyeVerticesAlcanzables()
    {
        WeightedGraph graph = new(3);
        graph.AddNode(new LogisticsNode(0, "A", LogisticsNodeType.DistributionCenter));
        graph.AddNode(new LogisticsNode(1, "B", LogisticsNodeType.Warehouse));
        graph.AddNode(new LogisticsNode(2, "C", LogisticsNodeType.DeliveryPoint));
        graph.AddEdge(0, 1, 4);
        DijkstraRouter router = new(graph);

        router.ComputeShortestPathsWithTrace(0, out var trace);

        Assert.Equal(2, trace.Length);
        Assert.Equal(double.MaxValue, trace[^1].DistancesAfter[2]);
    }
}
