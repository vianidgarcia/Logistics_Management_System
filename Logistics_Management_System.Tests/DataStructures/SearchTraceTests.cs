using Logistics_Management_System.DataStructures;
using Logistics_Management_System.Domain.Entities;
using Logistics_Management_System.Domain.Enums;
using Logistics_Management_System.Services;

namespace Logistics_Management_System.Tests.DataStructures;

/// <summary>Traza de búsqueda del AVL y su comparación con la búsqueda secuencial.</summary>
public class SearchTraceTests
{
    private static PackageBinarySearchTree SevenKeys()
    {
        PackageBinarySearchTree tree = new();
        foreach (string key in new[] { "A", "B", "C", "D", "E", "F", "G" })
            tree.Insert(TestData.Pkg(key));
        return tree;   // el AVL queda perfecto: raíz D; hijos B y F; hojas A, C, E, G
    }

    [Fact]
    public void ArbolVacio_NoVisitaNada()
    {
        PackageBinarySearchTree tree = new();

        Package? found = tree.SearchWithTrace("X", out string[] visited);

        Assert.Null(found);
        Assert.Empty(visited);
    }

    [Theory]
    [InlineData("D", new[] { "D" })]
    [InlineData("B", new[] { "D", "B" })]
    [InlineData("A", new[] { "D", "B", "A" })]
    [InlineData("E", new[] { "D", "F", "E" })]
    [InlineData("G", new[] { "D", "F", "G" })]
    public void GuiaExistente_RecorreDeLaRaizAlNodo(string key, string[] expected)
    {
        PackageBinarySearchTree tree = SevenKeys();

        Package? found = tree.SearchWithTrace(key, out string[] visited);

        Assert.NotNull(found);
        Assert.Equal(key, found!.TrackingNumber);
        Assert.Equal(expected, visited);
    }

    [Fact]
    public void GuiaInexistente_LaTrazaLlegaHastaDondeSeAcabaElCamino()
    {
        PackageBinarySearchTree tree = SevenKeys();

        Package? found = tree.SearchWithTrace("H", out string[] visited);

        Assert.Null(found);
        Assert.Equal(new[] { "D", "F", "G" }, visited);
    }

    [Fact]
    public void LasComparacionesNuncaPasanDeLaAltura_AunConGuiasConsecutivas()
    {
        PackageBinarySearchTree tree = new();
        for (int i = 0; i < 1000; i++) tree.Insert(TestData.Pkg($"GU-{i:D5}"));

        for (int i = 0; i < 1000; i += 37)
        {
            tree.SearchWithTrace($"GU-{i:D5}", out string[] visited);
            Assert.InRange(visited.Length, 1, tree.Height);
            Assert.Equal($"GU-{i:D5}", visited[^1]);
        }
    }

    [Fact]
    public void LaTrazaNoAlteraElContadorDeBusquedas()
    {
        PackageBinarySearchTree tree = SevenKeys();
        tree.ResetSearchComparisons();

        tree.SearchWithTrace("A", out _);

        Assert.Equal(0, tree.SearchComparisons);
        tree.Search("A");
        Assert.Equal(3, tree.SearchComparisons);   // Search sí cuenta, y coincide con la longitud de la traza
    }

    // ── Servicio ─────────────────────────────────────────────────────────────

    private static LogisticsService WithOrders(int count)
    {
        LogisticsService service = new();
        for (int i = 1; i <= count; i++)
            service.RegisterOrder("Cliente", "Calle", 3, $"GU-{i:D4}", "x", 1.0, ShipmentPriority.Standard);
        return service;
    }

    [Fact]
    public void Servicio_TrazaDelAvl_TerminaEnLaGuiaBuscada()
    {
        LogisticsService service = WithOrders(20);

        var (package, visited) = service.SearchPackageWithTrace("GU-0016");

        Assert.NotNull(package);
        Assert.Equal("GU-0016", visited[^1]);
        Assert.InRange(visited.Length, 1, service.IndexHeight);
    }

    [Fact]
    public void Servicio_BusquedaSecuencial_CuentaPorPosicionDeRegistro()
    {
        LogisticsService service = WithOrders(20);

        Assert.Equal((16L, true), service.CountSequentialSearchComparisons("GU-0016"));
        Assert.Equal((1L, true), service.CountSequentialSearchComparisons("GU-0001"));
        Assert.Equal((20L, false), service.CountSequentialSearchComparisons("NO-EXISTE"));
    }

    [Fact]
    public void Servicio_ConMuchasGuias_ElAvlGanaPorMucho()
    {
        LogisticsService service = WithOrders(500);

        var (_, visited) = service.SearchPackageWithTrace("GU-0500");
        var (sequential, found) = service.CountSequentialSearchComparisons("GU-0500");

        Assert.True(found);
        Assert.Equal(500, sequential);
        Assert.True(visited.Length <= 12);
    }

    [Fact]
    public void Servicio_SinPedidos_AmbasBusquedasNoComparanNada()
    {
        LogisticsService service = new();

        Assert.Empty(service.SearchPackageWithTrace("X").Visited);
        Assert.Equal((0L, false), service.CountSequentialSearchComparisons("X"));
    }
}
