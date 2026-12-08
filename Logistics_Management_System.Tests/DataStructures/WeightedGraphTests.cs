using Logistics_Management_System.DataStructures;
using Logistics_Management_System.Domain.Entities;
using Logistics_Management_System.Domain.Enums;

namespace Logistics_Management_System.Tests.DataStructures;

public class WeightedGraphTests
{
    [Theory]
    [InlineData(-1)]
    [InlineData(3)]
    public void AddNode_IdFueraDeRango_LanzaArgumentOutOfRangeException(int nodeId)
    {
        WeightedGraph graph = new(3);
        LogisticsNode node = new(nodeId, "Nodo", LogisticsNodeType.Warehouse);

        Assert.Throws<ArgumentOutOfRangeException>(() => graph.AddNode(node));
    }

    [Theory]
    [InlineData(-1, 0)]
    [InlineData(0, 3)]
    public void AddEdge_VerticeInvalido_LanzaArgumentOutOfRangeException(int from, int to)
    {
        WeightedGraph graph = new(3);

        Assert.Throws<ArgumentOutOfRangeException>(() => graph.AddEdge(from, to, 1));
    }

    [Fact]
    public void GetNode_VerticeInvalido_LanzaArgumentOutOfRangeException()
    {
        WeightedGraph graph = new(3);

        Assert.Throws<ArgumentOutOfRangeException>(() => graph.GetNode(5));
    }

    [Fact]
    public void GetAdjacencyHead_VerticeSinAristas_DevuelveNull()
    {
        WeightedGraph graph = new(3);

        Assert.Null(graph.GetAdjacencyHead(0));
    }

    [Fact]
    public void AddEdge_PorOmision_EsBidireccionalYSeRecorreEnAmbosSentidos()
    {
        WeightedGraph graph = new(2);
        graph.AddEdge(0, 1, 5);

        Assert.True(graph.HasEdge(0, 1));
        Assert.True(graph.HasEdge(1, 0));
        Assert.True(graph.GetAdjacencyHead(0)!.IsBidirectional);
        Assert.True(graph.GetAdjacencyHead(1)!.IsBidirectional);
        Assert.Equal(5, graph.GetAdjacencyHead(1)!.Weight);
    }

    [Fact]
    public void AddEdge_DeUnSentido_SoloSeRecorreDeOrigenADestino()
    {
        WeightedGraph graph = new(2);
        graph.AddEdge(0, 1, 5, bidirectional: false);

        Assert.True(graph.HasEdge(0, 1));
        Assert.False(graph.HasEdge(1, 0));
        Assert.False(graph.GetAdjacencyHead(0)!.IsBidirectional);
        Assert.Null(graph.GetAdjacencyHead(1));
    }

    [Fact]
    public void RemoveEdge_DeUnTramoBidireccional_QuitaAmbosSentidos()
    {
        WeightedGraph graph = new(3);
        graph.AddEdge(0, 1, 5);
        graph.AddEdge(1, 2, 4);

        Assert.True(graph.RemoveEdge(1, 0));   // se puede indicar cualquiera de los extremos

        Assert.False(graph.HasEdge(0, 1));
        Assert.False(graph.HasEdge(1, 0));
        Assert.True(graph.HasEdge(1, 2));      // los demás tramos no se tocan
        Assert.True(graph.HasEdge(2, 1));
    }

    [Fact]
    public void RemoveEdge_DeUnaCalleDeUnSentido_NoQuitaNadaEnElSentidoContrario()
    {
        WeightedGraph graph = new(2);
        graph.AddEdge(0, 1, 5, bidirectional: false);
        graph.AddEdge(1, 0, 9, bidirectional: false);   // otra calle de un sentido, en sentido contrario

        Assert.True(graph.RemoveEdge(0, 1));

        Assert.False(graph.HasEdge(0, 1));
        Assert.True(graph.HasEdge(1, 0));
    }

    [Fact]
    public void AddEdge_LaUltimaAristaQuedaAlInicioDeLaLista()
    {
        WeightedGraph graph = new(3);
        graph.AddEdge(0, 1, 5);
        graph.AddEdge(0, 2, 7);

        RoadEdge? head = graph.GetAdjacencyHead(0);

        Assert.NotNull(head);
        Assert.Equal(2, head!.Destination);
        Assert.Equal(7, head.Weight);
        Assert.Equal(1, head.Next!.Destination);
        Assert.Null(head.Next.Next);
    }

    [Fact]
    public void GetNode_DevuelveElNodoRegistrado()
    {
        WeightedGraph graph = new(2);
        LogisticsNode node = new(1, "Punto A", LogisticsNodeType.DeliveryPoint);
        graph.AddNode(node);

        Assert.Same(node, graph.GetNode(1));
        Assert.Equal(2, graph.VertexCount);
    }

    // ── Cierre de tramos ─────────────────────────────────────────────────────

    [Fact]
    public void RemoveEdge_AristaInexistente_DevuelveFalse()
    {
        WeightedGraph graph = TestData.SampleGraph();

        Assert.False(graph.RemoveEdge(5, 0));
        Assert.False(graph.RemoveEdge(0, 3));
        Assert.True(graph.HasEdge(0, 1));   // nada cambió
    }

    [Fact]
    public void RemoveEdge_AristaExistente_LaQuitaDeLaListaYDevuelveTrue()
    {
        WeightedGraph graph = TestData.SampleGraph();   // 0 → {2, 1} (la lista enlaza al revés: la última agregada va primero)

        Assert.True(graph.RemoveEdge(0, 1));

        Assert.False(graph.HasEdge(0, 1));
        Assert.True(graph.HasEdge(0, 2));
        Assert.False(graph.RemoveEdge(0, 1));   // ya no existe
    }

    [Fact]
    public void RemoveEdge_PrimeroMedioYUltimoDeLaLista_ReenlazaCorrectamente()
    {
        WeightedGraph graph = new(5);
        for (int i = 0; i < 5; i++) graph.AddNode(new LogisticsNode(i, $"N{i}", LogisticsNodeType.Warehouse));
        graph.AddEdge(0, 1, 1); graph.AddEdge(0, 2, 2); graph.AddEdge(0, 3, 3); graph.AddEdge(0, 4, 4);
        // Lista de 0: 4 → 3 → 2 → 1

        Assert.True(graph.RemoveEdge(0, 3));   // en medio
        Assert.True(graph.RemoveEdge(0, 4));   // cabeza
        Assert.True(graph.RemoveEdge(0, 1));   // cola

        RoadEdge? only = graph.GetAdjacencyHead(0);
        Assert.NotNull(only);
        Assert.Equal(2, only!.Destination);
        Assert.Null(only.Next);
    }

    [Theory]
    [InlineData(-1, 0)]
    [InlineData(0, 9)]
    public void RemoveEdgeYHasEdge_VerticeInvalido_LanzaArgumentOutOfRangeException(int from, int to)
    {
        WeightedGraph graph = TestData.SampleGraph();

        Assert.Throws<ArgumentOutOfRangeException>(() => graph.RemoveEdge(from, to));
        Assert.Throws<ArgumentOutOfRangeException>(() => graph.HasEdge(from, to));
    }
}
