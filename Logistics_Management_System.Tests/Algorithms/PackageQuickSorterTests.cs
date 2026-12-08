using Logistics_Management_System.Algorithms;
using Logistics_Management_System.Domain.Entities;
using Logistics_Management_System.Domain.Enums;
using static Logistics_Management_System.Algorithms.PackageQuickSorter;
using static Logistics_Management_System.Tests.TestData;

namespace Logistics_Management_System.Tests.Algorithms;

public class PackageQuickSorterTests
{
    private readonly PackageQuickSorter _sorter = new();

    private static Package[] WithWeights(params double[] weights)
    {
        Package[] packages = new Package[weights.Length];
        for (int i = 0; i < weights.Length; i++)
            packages[i] = Pkg($"G{i}", weights[i]);
        return packages;
    }

    private static void AssertSortedByWeight(Package[] packages)
    {
        for (int i = 1; i < packages.Length; i++)
            Assert.True(packages[i - 1].WeightKg <= packages[i].WeightKg,
                $"Posición {i}: {packages[i - 1].WeightKg} > {packages[i].WeightKg}");
    }

    [Fact]
    public void Sort_ArregloNulo_NoLanzaExcepcion()
    {
        _sorter.Sort(null!, SortCriteria.WeightAscending);
    }

    [Fact]
    public void Sort_ArregloVacio_NoLanzaExcepcion()
    {
        Package[] packages = new Package[0];

        _sorter.Sort(packages, SortCriteria.WeightAscending);

        Assert.Empty(packages);
    }

    [Fact]
    public void Sort_UnSoloElemento_NoCambia()
    {
        Package[] packages = WithWeights(5);

        _sorter.Sort(packages, SortCriteria.WeightAscending);

        Assert.Equal(5, packages[0].WeightKg);
    }

    [Fact]
    public void Sort_ArregloDesordenado_QuedaOrdenadoPorPeso()
    {
        Package[] packages = WithWeights(7, 2, 9, 1, 5);

        _sorter.Sort(packages, SortCriteria.WeightAscending);

        AssertSortedByWeight(packages);
    }

    [Fact]
    public void Sort_ArregloYaOrdenado_PermaneceOrdenado()
    {
        Package[] packages = WithWeights(1, 2, 3, 4, 5);

        _sorter.Sort(packages, SortCriteria.WeightAscending);

        AssertSortedByWeight(packages);
    }

    [Fact]
    public void Sort_OrdenInverso_QuedaOrdenado()
    {
        Package[] packages = WithWeights(5, 4, 3, 2, 1);

        _sorter.Sort(packages, SortCriteria.WeightAscending);

        AssertSortedByWeight(packages);
    }

    [Fact]
    public void Sort_ConDuplicados_ConservaTodosLosElementos()
    {
        Package[] packages = WithWeights(3, 1, 3, 2, 1);

        _sorter.Sort(packages, SortCriteria.WeightAscending);

        AssertSortedByWeight(packages);
        Assert.Equal(5, packages.Length);
        Assert.Equal(10, packages[0].WeightKg + packages[1].WeightKg + packages[2].WeightKg
                        + packages[3].WeightKg + packages[4].WeightKg);
    }

    [Fact]
    public void Sort_PorCodigoPostal()
    {
        Package[] packages =
        {
            Pkg("A", postalCode: "64000"),
            Pkg("B", postalCode: "01000"),
            Pkg("C", postalCode: "44100")
        };

        _sorter.Sort(packages, SortCriteria.PostalCodeAscending);

        Assert.Equal("01000", packages[0].DestinationPostalCode);
        Assert.Equal("44100", packages[1].DestinationPostalCode);
        Assert.Equal("64000", packages[2].DestinationPostalCode);
    }

    [Fact]
    public void Sort_PorPrioridad_ExpressQuedaPrimero()
    {
        Package[] packages =
        {
            Pkg("A", priority: ShipmentPriority.Standard),
            Pkg("B", priority: ShipmentPriority.Express),
            Pkg("C", priority: ShipmentPriority.Standard),
            Pkg("D", priority: ShipmentPriority.Express)
        };

        _sorter.Sort(packages, SortCriteria.PriorityAscending);

        Assert.Equal(ShipmentPriority.Express,  packages[0].Priority);
        Assert.Equal(ShipmentPriority.Express,  packages[1].Priority);
        Assert.Equal(ShipmentPriority.Standard, packages[2].Priority);
        Assert.Equal(ShipmentPriority.Standard, packages[3].Priority);
    }

    [Fact]
    public void Sort_GranVolumenAleatorio_QuedaOrdenado()
    {
        Random random = new(42);
        double[] weights = new double[1_000];
        for (int i = 0; i < weights.Length; i++)
            weights[i] = 0.1 + random.NextDouble() * 100;
        Package[] packages = WithWeights(weights);

        _sorter.Sort(packages, SortCriteria.WeightAscending);

        AssertSortedByWeight(packages);
    }

    [Fact]
    public void Sort_100k_MuchosDuplicadosPorPrioridad_QuedaOrdenado()
    {
        const int count = 100_000;
        Package[] packages = new Package[count];
        for (int i = 0; i < count; i++)
            packages[i] = Pkg($"G{i:D6}", 1.0,
                priority: i % 2 == 0 ? ShipmentPriority.Standard : ShipmentPriority.Express);

        _sorter.Sort(packages, SortCriteria.PriorityAscending);

        for (int i = 1; i < count; i++)
            Assert.True((int)packages[i - 1].Priority <= (int)packages[i].Priority);
    }
}
